# Anno 1800 / RD3D — what the job worker threads actually run

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Scope: job system (DAT_1462bc210) -> worker thread -> `rd3d::CRenderEngine` (DAT_1462d7748).
All addresses are image-virtual addresses in `Anno1800.exe` (Ghidra project `ghproj_dev12`).

---

## 0. Correction to the inherited notes (important)

The inherited statement

> "FUN_1400ca250 ... calls (*(arg1->vtable + 0x20))() which is a 3-byte stub (notify)"

is **wrong about the meaning**. That virtual call is a *queue-class predicate*, not a notify:

- `FUN_1400ca250` @ `0x1400ca250`, body `0x1400ca250..0x1400ca3f9`
  - `0x1400ca286  MOV RCX,[R14+0x10]` (R14 = descriptor, so `RCX = descriptor->arg1`)
  - `0x1400ca28a  MOV RAX,[RCX]` (vtable)
  - `0x1400ca28d  CALL [RAX+0x20]` — **no arguments, return value in RAX**
  - `0x1400ca290  TEST RAX,RAX` / `0x1400ca293 JNZ 0x1400ca2a5`
  - `0x1400ca29e  CALL 0x1400cb2b0` = push descriptor into the container at `jobObj+0x28`
  - `0x1400ca2af/0x1400ca2c2` = push descriptor into the `std::vector<desc*>` at `jobObj+0x50`

So `vtable+0x20` decides **which of the job object's two pending containers** the descriptor goes into.
For `rd3d::CRenderEngine` the slot is a hardcoded "return 0":

- `CRenderEngine` vtable = `0x1451f18c0` (set at `0x141c376e0`, `0x141c376e0..0x141c37a67`, which also stores `DAT_1462d7748 = param_1`)
- slot `+0x20` is at `0x1451f18e0` -> `0x140068c00`
- `0x140068c00: XOR EAX,EAX` / `0x140068c02: RET` (2 instructions, 3 bytes) — **always returns 0**

Therefore every render job descriptor goes into the container at `jobObj+0x28`; the `jobObj+0x50` vector is never used by the renderer.

---

## 1. Worker thread procedure (the pop loop)

Chain, all inside the job-manager module (`0x1400c....`):

```
FUN_1400ca400  (per pool-entry: start one OS thread)     0x1400ca400..0x1400ca5ee
   -> thread body  FUN_1400caca0                         0x1400caca0..0x1400cad09
        -> work loop FUN_1400cbca0                       0x1400cbca0..0x1400cc0fb
             -> execute  FUN_1400ca810                   0x1400ca810..0x1400ca9f7
                  -> arg1->vtable[0x10](arg1, arg2)
```

Evidence:

1. **Thread creation.** `FUN_1400ca400(pool, prioIndex, entryIndex, poolEntry)`:
   - `0x1400ca482  pcStack_a0 = FUN_1400caca0` (thread entry point stored into the std::thread wrapper allocated at `0x1400ca47x`, size 0x80)
   - `0x1400ca4xx` stores `poolEntry+0x18 = wrapper`
   - `FUN_1400b0c20(wrapper, name)` starts it
   - `poolEntry+0x10 = *(wrapper+0x8)` (thread id)
   - `SetThreadPriority` via `DAT_144ec9468(thread, DAT_14504d2b0[pool+0x10])`
   - `SetThreadAffinityMask` via `DAT_144ec9478(thread, pool+0x8 << entryIndex)` (with `pool+0x8 == -1` short-circuit to `-1`)

2. **Thread body** `FUN_1400caca0(jobMgr, poolEntry)`:
   ```
   while (*(char*)(jobMgr + 0x1374) == '\0')          // 0x1400caca0..0x1400cacb0
       FUN_1400cbca0(jobMgr, poolEntry, 1, ..., jobMgr+0x1374);
   ```
   `jobMgr+0x1374` is the "shut down" byte set by `FUN_1400c93b0` (`0x1400c93b0..0x1400c95d7`, `LOCK; param_1[0x1374]=1`).

3. **Pop loop** `FUN_1400cbca0(jobMgr, poolEntry, 1, ...)`:
   - `poolEntry+0x00` = priority (rejected if `> 7`, `0x1400cbcb2`), `poolEntry+0x08` = this worker's logical mask bit
   - `lVar11 = jobMgr + 0x340 + prio*0x1f0` (pool base)
   - `uStack_50 = pool+0x1d0` (number of job ids in the pool); for each id `uVar6 = pool+0x40[idx*4]`
   - `lVar10 = *(jobMgr + 0x20 + id*8)` = job object; skip unless `(job->mask(+0x8) & ownBit) != 0` (`0x1400cbcbf`)
   - lock `job+0x20`, then either pop the `job+0x50` vector (`FUN_1400cb160`) or take the next element of the ring at `job+0x28` (`job+0x30` table, `job+0x38` mask, `job+0x40` cursor, `job+0x48` count)
   - `0x1400cc0af  CALL 0x1400ca810` (RCX=jobMgr, RDX=descriptor, R8=job) — **this is the execution**
   - `0x1400cc0b4  MOV RDX,[R13+0x40]` then `0x1400cc0c9  CALL 0x1400d2090` (signal global barrier)
   - idle path: `0x1400cc08c  CALL 0x1400d2100(poolEvent = pool+0x1d8, ownBit | 1<<62)` and `0x1400cc098 CALL 0x1400d2100(jobMgr+0x10, ownBit | 1<<62)` — see §3.

4. **The sleep/wake primitive** (both used by the loop):
   - `FUN_1400d2100(event, mask)` `0x1400d2100..0x1400d217b` = **wait**: loop `while ((event->bits(+0x40) & mask) == 0) cv_wait(event+0x30, event+0x8, 10ms);` then clear the waited bits if `event+0x38 == 0`.
   - `FUN_1400d2090(event, mask)` `0x1400d2090..0x1400d20f9` = **signal**: `event->bits |= mask; cv_notify_all(event+0x30)`.
   - `DAT_144ec9650` = condition-variable notify (referenced from `0x1400ca39c`, `0x1400cc0xx`, `0x1400c905c`, ...); `DAT_144ec95d0/0x144ec95e0` = lock/unlock; `DAT_144ec9648` = cv wait with timeout.

---

## 2. What the worker calls with (arg1, arg2) — proof

`FUN_1400ca810(jobMgr, descriptor, jobObj)`:

```
0x1400ca810  plVar1 = descriptor[2]              // descriptor+0x10 = arg1
             if (plVar1 != 0)
                 (**(code**)(*plVar1 + 0x10))(plVar1, descriptor[3]);   // arg1->vtable[0x10](arg1, arg2=descriptor+0x18)
             if (descriptor+0x20 != 0)  ...delete arg1...
```

(Decompiled at `0x1400ca810`, first statement; the call is `(**(code **)(*plVar1 + 0x10))(plVar1,param_2[3])`.)

`arg1` is the object submitted by `FUN_1400ca070` (`0x1400ca070..0x1400ca1bb`):

- `0x1400ca167  lVar5 = FUN_1400cc820(jobMgr+0x1310)` (descriptor allocator)
- `*(descriptor+0x20) = param_5` (flag), `*(descriptor+0x08) = 0` (state), `*(descriptor+0x10) = param_3` (arg1), `*(descriptor+0x18) = param_4` (arg2)
- `0x1400ca184  FUN_1400ca250(jobMgr, jobObj, descriptor)`

`arg1` for the render jobs is `DAT_1462d7748` (see `0x141c42017  MOV R8,RBX` with RBX = engine, and `0x141c4202c  CALL 0x1400ca070`).
`DAT_1462d7748` is the `rd3d::CRenderEngine` singleton:

- set at `0x141c376e0` (`DAT_1462d7748 = param_1`, body `0x141c376e0..0x141c37a67`)
- vtable `0x1451f18c0` (`*param_1 = &PTR_FUN_1451f18c0` at `0x141c376e0`+)
- string evidence: `rd3d::CRenderEngine::Create` @ `0x1451e48b0`, `rd3d::CRenderEngine::BeginFrame` @ `0x1451e4a40`, `rd3d::CRenderEngine::DefineRenderPassIO` @ `0x1451e3d70`

Vtable `0x1451f18c0` contents (read as bytes at `0x1451f18c0`):

| slot | value | note |
|---|---|---|
| +0x00 | `0x141c37a70` | deleting dtor (pairs with `FUN_141c37ab0`) |
| +0x08 | `0x14004ee00` | |
| **+0x10** | **`0x141c42170`** | **ExecutePassList** |
| +0x18 | `0x1443d7da0` | |
| +0x20 | `0x140068c00` | `xor eax,eax; ret` (queue class, see §0) |
| +0x28 | `0x141c3e920` | |
| +0x30 | `0x141c3dd70` | |

**Answer to Q2: the worker calls `arg1->vtable[0x10](arg1, arg2)`, and for the renderer that slot *is* `ExecutePassList` 0x141c42170.**
Cross-check: `ExecutePassList` is never called directly anywhere — `xref 141c42170` returns only data references (`0x1451f18d0` = this vtable slot, plus `0x1451f3fc8`, `0x1451f5648`, `0x145b00e1c/2c/48`). So the only ways it can run are via `vtable+0x10`.

The same slot is also invoked by the **main thread**, directly, at `0x141c4204f` (`CALL [RAX+0x10]`, `RAX = *(RBX)` = engine vtable, `RDX = *(*[RBX+0x330])` = pass context 0) inside `FUN_141c41f80` (see §4).

What `ExecutePassList` does (`FUN_141c42170`, `0x141c42170..0x141c423ce`):

- `0x141c42170+` `lVar11 = TLS; *(TLS+0x1560) = param_2` (current pass context per thread)
- iterate `[ctx+0x10, ctx+0x18)` = `std::vector<pass*>`
- per pass `p`: skip if `p == 0` or `p+0xd == 0` (enabled flag)
  - `TLS+0x28 = p->[0x18]` (render target), `TLS+0x30 = p`, `TLS+0x38 = 0`
  - `(*(*target + 0x248))(target, p->[0x08])` — bind target / begin pass
  - `(*(*p + 0x28))(p)` — "should this pass run" query
  - if true: walk the engine's per-pass batch vector `(*(engine+0x318))[p->[0x08]]` of 0x20-byte items; per item: `obj = *(engine + 0x230 + item[0]*8)`; if `obj && obj->vtable[8]() != 0` then `(*(item+8))(*(item+0x10))` — i.e. replay the recorded draw call
  - `if (p->index == 1) { FUN_141db83c0(...); FUN_141db83c0(...); }` (profiling markers)
  - `(*(*TLS+0x30 + 0x30))()` — end pass
- `FUN_141c423d0` (`0x141c423d0..0x141c425f1`) is the identical single-pass body, used for the main-thread-only passes (see §4).

---

## 3. Why `vtable+0x20` is called, and where the real wake-up is

- It is **not** a pre/post notify and **not** the dispatch itself. It is a virtual "queue class / priority" query whose return value only routes the descriptor between `job+0x28` (ring) and `job+0x50` (vector). For `CRenderEngine` it is the constant `0x140068c00` (`xor eax,eax; ret`) => always the ring.
- The same predicate is consulted by the worker when both containers are non-empty: `0x1400cbe..` calls `(**(code**)(**(longlong**)(**(longlong**)(job+0x50) + 0x10) + 0x20))()` and prefers the vector when the result is `> 0`. With the constant 0 stub, the vector path is dead for render jobs.
- The **real notify** is at the tail of `FUN_1400ca250`:
  - `0x1400ca2f5..`: if `vector.size + *(job+0x48) != 1` -> return (someone already signalled)
  - lock `pool+0x1e0` (the pool mutex; `jobMgr + prio*0x1f0 + 0x520`)
  - `lVar5 = *(jobMgr + prio*0x1f0 + 0x518)` = `pool+0x1d8` = the per-pool **"Process Event"** created in `FUN_1400c8aa0` (`0x1400c8aa0..0x1400c8b2a`, `FUN_1443f16a0(name,"Process Event")`)
  - `event->bits(+0x40) |= job->mask(+0x8)`; then `DAT_144ec9650(event+0x30)` (cv notify) unless `event+0x38 != 0`
  - unlock; then, if `job+0x18` (the job's completion event) has `+0x38 != 0`, clear its bit 0 (`& ~1`) so the waiter will block again for the next batch
- A worker sleeping in `FUN_1400d2100(pool+0x1d8, ownBit|1<<62)` wakes **only** if its own logical bit was OR-ed in, i.e. only the worker whose bit matches `job->mask` wakes. `1<<62` is the shutdown/wake-all bit (`FUN_1400c93b0` ORs `0x4000000000000000` into all pool events and the global barrier, `0x1400c9419`, `0x1400c9460`).
- The main thread's completion wait is a different event: `FUN_1400c9fe0(jobMgr, id)` (`0x1400c9fe0..0x1400ca061`) spins on `job->[0x18]` bit 0 with 10 ms cv waits, then clears bit 0. Bit 0 is set by `FUN_1400ca810` at `0x1400ca957..` when `job+0x14 == 0 && job+0x48 == 0 && job+0x50 == job+0x58` (nothing in flight, nothing queued).

So: enqueue+notify happens on the submitting thread; **all payload execution happens on the worker thread inside `FUN_1400ca810`**. `FUN_1400ca070` never executes the payload inline.

One caveat path: `FUN_1400ca810` can forward a descriptor instead of running it, if `DAT_1462bc230 != 0 && *DAT_1462bc230 == 0` and the descriptor's owning thread id (from `FUN_1400d2c10`) differs from `GetCurrentThreadId()` — then `FUN_1400cc100(jobMgr, descriptor)` is called (`0x1400ca8xx`). This "run on owner thread" feature is only active when that global is configured; the renderer never sets it.

---

## 4. Concurrency: are the 4 render jobs really 4 threads?

### Pool layout
`FUN_1400c8fb0` (`0x1400c8fb0..0x1400c93a5`, job-manager init) builds 8 pools of `0x1f0` bytes at `jobMgr+0x340+i*0x1f0` (array destructor at `0x1400c8f2a` proves stride 0x1f0, count 8).

Pool fields:
- `+0x00` configured worker count, `+0x08` affinity mask (init `-1`), `+0x10` thread-priority class index, `+0x18` OR of all worker bits, `+0x20` index of the pool's first worker (shift), `+0x28/+0x30` `std::vector<poolEntry>` of 0x20-byte entries, `+0x40` array of 100 job ids (init to 100 = invalid, `FUN_1400cad60`), `+0x1d0` id count, `+0x1d8` "Process Event", `+0x1e0` mutex, `+0x1e8` counter, `+0x1f0`... (next pool)
- entry: `+0x00` priority, `+0x08` logical mask bit `1<<globalWorkerIndex`, `+0x10` thread id, `+0x18` thread wrapper

Worker counts, from the actual call sites in `FUN_1400c8fb0` (`CALL 0x1400c8aa0`, args EDX=count, R9=priority class):

| pool | base | count | prio class | site |
|---|---|---|---|---|
| 0 | +0x340 | `min(3, hw)` | 3 | `0x1400c90dc..0x1400c90eb` |
| 1 | +0x530 | 4 | 2 | `0x1400c90f0..0x1400c9100` |
| 2 | +0x720 | 1 | 4 | `0x1400c9105..0x1400c9115` |
| 3 | +0x910 | 1 | 3 | `0x1400c911a..0x1400c912a` |
| 4 | +0xb00 | 1 | 3 | `0x1400c912f..0x1400c913f` |
| 5 | +0xcf0 | `max(3, hw-4)` | 3 | `0x1400c9144..0x1400c9153` |
| 6 | +0xee0 | 1 | 6 | `0x1400c9158..0x1400c9168` |
| **7** | **+0x10d0** | **4** | **5** | **`0x1400c916d..0x1400c917d`** |

(`hw` = logical processors, from the SYSTEM_INFO at `0x1400c908a`/`0x1400c90bb`, field `+0x20`.)
`FUN_1400ca5f0` (`0x1400ca5f0..0x1400ca80c`) only *raises* a pool whose configured count is <1 to `hw` and then trims the largest pool until the total is <= 62 — pool 7 is never touched because it is configured to 4.

=> **priority 7 has exactly 4 OS worker threads** (spawned by `FUN_1400ca400` from `FUN_1400c8fb0`'s per-entry loop at `0x1400c91a5..`, the "adopt current thread" branch is taken only for priority 6, entry 0).

### Job -> worker binding
- Job object (`0x70` bytes, `FUN_1400c9920` `0x1400c9920..0x1400c9b34`): `+0x00` id, `+0x04` priority, `+0x08` mask, `+0x10` owner thread id (prio 6 only), `+0x18` completion event, `+0x20` mutex, `+0x28` ring, `+0x50` vector.
- Job mask computed in `FUN_1400c9920`: `mask = (requestedMask << pool+0x20) & pool+0x18`.
- Worker takes a job only if `(job->mask & workerBit) != 0` (`0x1400cbcbf`).
- `pool+0x18` is the OR of all `1<<globalIndex` bits and `pool+0x20` is the pool's first global index (`0x1400c8fb0`, `plVar9[-3] |= 1<<uVar15`, `plVar9[-2] = uVar15`).

=> the four jobs created with masks 1/2/4/8 land on bits `shift+0..shift+3`, i.e. **job i is bound to worker i of pool 7** — 4 distinct threads, running 4 pass contexts simultaneously.

Note: these masks are *logical* worker ids, not CPU affinities. The actual affinity call uses `pool+0x8`, which `FUN_1400c8aa0` initialises to `-1`, so `SetThreadAffinityMask(thread, -1)` = all cores (`0x1400ca4xx`, the `if (pool+0x8 == -1) mask = -1` branch). No CPU pinning is provable.

### Main thread
- `FUN_141c41f80` (`0x141c41f80..0x141c42162`) is the parallel frame path, called from `FUN_141c412f0` at `0x141c41520` (only when `*(engine+0x300) & 1 != 0`, else the frame is not rendered / passes go through the per-pass path).
- `0x141c41fdb  CMP dword [RBX+0x378],-1` / `0x141c41fe8  TEST byte [RBX+0xe4],0x40` — bail out of the parallel path if no job ids or if the "no MT rendering" flag is set.
- `0x141c42010..0x141c4202c`: 4x `FUN_1400ca070(jobMgr, id[i], engine, ctx[i+2], 0)`; `R14` starts at `0x10` and `R9 = *(RBX+0x330)` (ctx vector data), so arg2 = **ctx[2], ctx[3], ctx[4], ctx[5]**.
- `0x141c4203f..0x141c4204f`: the **main thread executes ctx[0] itself** via `CALL [RAX+0x10]` = `ExecutePassList(engine, ctx[0])`.
- `0x141c42060..0x141c42069`: 4x `FUN_1400c9fe0(jobMgr, id[i])` — the main thread blocks until each job's completion event fires.
- Afterwards (`0x141c42078..`): passes listed in `engine+0x360/+0x368` (`vector<int>`) are run **sequentially on the main thread** by `FUN_141c423d0` (`0x141c423d0`) when the parallel path was skipped.

=> the main thread is **not** a pool-7 worker. It participates as a worker only for priority 6 (entry 0), and only when the `jobMgr+0` config byte is non-zero (`FUN_1400c8fb0`, the `(iVar5 != 6) || (uVar10 != 0)` branch at `0x1400c919x`).

Job-id creation (given, re-confirmed): `0x141c3f7b0`, loop calling `FUN_1400c9920(DAT_1462bc210, 7, uVar12)` with `uVar12` shifted left each iteration from 1 (=> 1,2,4,8), storing 4 ints at `engine+0x378`; guarded by `(engine+0x8) in {1,2}` and `(engine+0xe4 & 0x40) == 0`.

---

## 5. Who runs passes 2,3,4,5,6,7,11,13,14,16,18?

They are in pass contexts 2..5, and contexts 2..5 are exactly what the 4 pool-7 workers execute:

```
main thread:  ctx[0] -> ExecutePassList  (0x141c4204f)
worker 0..3:  ctx[2..5] -> FUN_1400ca810 -> engine->vtable[0x10] = ExecutePassList (0x141c42170)
              (dispatched at 0x141c4202c, executed at 0x1400cc0af, 4 threads, pool 7)
main thread:  wait for all 4 job events (0x141c42069)
```

So the "worker does not run ExecutePassList" premise is false — it does, via `vtable+0x10`.

---

## UNKNOWN (not provable from what I examined)

1. **Pass context index 1** — never dispatched (`0x141c42010` starts at ctx[2]) and never executed inline (`0x141c4204f` uses ctx[0]). `FUN_141c412f0` (`0x141c412f0..0x141c41ac5`) only calls `vtable+0x30` on every element of the ctx vector near the end of its body. Nothing I found executes ctx[1]. UNKNOWN who does.
2. **`descriptor+0x40`** read at `0x1400cc0b4` (`MOV RDX,[R13+0x40]`) and used as the mask for signalling the global barrier `jobMgr+0x10`. The descriptor pool `FUN_1400cc820` (`0x1400cc820..0x1400cc8e3`) allocates **0x28-byte** nodes (stride 5 qwords: `puVar4 + 5`), and `FUN_1400ca070` only initialises `+0x00/+0x08/+0x10/+0x18/+0x20`. So `+0x40` lies outside the descriptor layout — its origin/meaning is UNKNOWN (possibly a benign over-read of the next node's `arg2`).
3. **Purpose of the global barrier** `jobMgr+0x10` ("Scheduler Job Queues Barrier Event", created `0x1400c8fb0`, bits pre-set to `0x3fffffffffffffff` at `0x1400c9045`). Workers wait on it (`0x1400cc098`) and signal it after each job (`0x1400cc0c9`). The rendezvous semantics beyond "wait for bit set" are UNKNOWN.
4. **Meaning of `jobMgr+0x0` / `jobMgr+0x1`** config bytes (`*(undefined2*)DAT_1462bc210 = *param_2` at `0x1400c8fb0` start): `+0` gates "main thread becomes priority-6 worker 0", `+1` selects the pool-size formula. Exact source of the config UNKNOWN.
5. **Pass number -> context mapping** (2,3,4,5,6,7,11,13,14,16,18 in ctx 2..5) is taken from the parent session's data; I did not re-derive it.
6. **`0x1451f3fc8` and `0x1451f5648`** also contain `ExecutePassList` at `+0x10` (other classes implementing the same interface). Their identities/roles are UNKNOWN.
7. **`FUN_1400cc100`** (cross-thread descriptor forwarding used at `0x1400ca8xx` when `DAT_1462bc230` is configured) was not analysed.
8. Whether the `xor eax,eax; ret` at `0x140068c00` is a `CRenderEngine` override or an inherited base stub — the vtable slot is proven to be that function, but which class declares it is UNKNOWN.
9. Whether anything later rewrites `pool+0x8` (affinity mask) from `-1` to a real CPU mask. Only the `-1` initialisation in `FUN_1400c8aa0` was observed.
