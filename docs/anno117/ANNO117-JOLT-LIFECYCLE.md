# Anno 117 — Jolt Physics scheduler: complete lifecycle

Game: 117        Topic: audit
Status: current
Last verified: 2026-11-13 (doc)
Supersedes: -        Superseded by: -

**Date:** 2026-11-13. **Game:** Anno 117 (*Pax Romana*), `Anno117.exe` (396,163,064 B, image base
`0x140000000`, sha256 `7a95636a…493e6f`) plus `Jolt.dll` (2,497,536 B, image base `0x180000000`,
sha256 `72241454…20ea874`).
**Projects:** `ghproj_117` (`Anno117.exe`, 208,384 functions, **0 instructions** — see §0) and
`ghproj_jolt` (`Jolt.dll`, import + full auto-analysis, 5,407 functions, **335,244 instructions**).

Every claim below carries `MODULE!RVA (VA)` and the instruction or the shipped symbol that proves
it. Classification: **PROVEN** (instructions / pointer provenance), **CORROBORATED** (independent
second source, e.g. the DLL's own export names or shipped data), **INFERRED**, **UNKNOWN**,
**CONTRADICTED** (a previously recorded reading disproved here).

---

## 0. Method, and why `Jolt.dll` got its own project

`ghproj_117` was imported without analysis: `ghidra.ps1 info` reports
`instructions 0`, `analysis none`, and every function body is one byte. Anything read out of it is
therefore obtained with **force-disassembly inside the same session** (`tools\annore\fn_inspect.py`,
which decodes from the *function entry* — a real instruction boundary — and reads the listing
before the transient transaction ends). A standalone `disasm` from a made-up start address is not
evidence: the three previously recorded bad decodes (`0x1406eee40`, `0x14242b0a1`, `0x143cf24e0`)
came from exactly that.

`Jolt.dll` is small enough to analyse properly, so it was imported with `analyzeHeadless … -import`
(46 s, `Analysis succeeded`). Its own C++ mangled names are shipped in its export directory, so
Ghidra labels `StartThreads`, `ThreadMain`, `StopThreads`, `SetNumThreads`, `GetMaxConcurrency`,
`CreateJob`, `QueueJob(s)`, `FreeJob`, `WaitForJobs`, `CreateBarrier`, `DestroyBarrier` and the
constructors directly. Those names are still checked against instructions before use.

New helper tools written for this investigation (all read-only):

| tool | purpose |
|---|---|
| `tools\annore\fn_inspect.py` | recover + disassemble a whole function in one transaction, from its entry |
| `tools\annore\ptr_range.py` | every code/data site that materialises an address in a 64 KiB page (`lea rip`, `mov r64,imm64`, data qword) with the owning function |
| `tools\annore\iat_callsites.py` | join the above against `imports-*-by-dll.tsv`, so a call site is attributed to the **provider DLL** and symbol |
| `tools\annore\pe_unwind.py` | PE exception directory + `UNWIND_INFO` decode without Ghidra (proves whether a function has an exception handler) |

---

## 1. Who owns the Jolt world

### 1.1 The construction site

`Anno117.exe!0x0242af80 (0x14242af80)` is the **only** code in the image that calls into the Jolt
world constructors. Its `.pdata` extent is `0x242af80..0x242b1f5` (`pe_unwind.py`, 0x275 bytes,
`UNW_FLAG_TERMINATION` — **no exception handler**, see §6).

`refs 14242af80` → exactly one call site: `0x143cf228e`, inside
`Anno117.exe!0x03cf2280 (0x143cf2280)`:

```
143cf2287  MOV RDI,RCX
143cf228a  ADD RCX,0x70
143cf228e  CALL 0x14242af80          ; RCX = this+0x70
```

`.pdata` for `FUN_143cf2280` is `0x3cf2280..0x3cf2350` (0xd0 B). So every Jolt object of this world
lives in an **embedded helper at `this+0x70`** of a larger engine object. `FUN_143cf2280` is slot
[0] of vtable `0x1457e3500` (§1.3).

### 1.2 What the helper contains — instruction-level field map

`FUN_14242af80` first installs the engine's own allocator/trace hooks over Jolt's global function
pointers, then builds the world. Every store, with the IAT slot that names the constructor:

| store | allocation | imported constructor | object |
|---|---:|---|---|
| `global JPH::Allocate` ← `0x14072d6f0` (`14242af9c MOV RDX,[0x1453ac7f8]; MOV [RDX],RBP`) | — | `?Allocate@JPH@@3P6APEAX_K@ZEA` `0x1453ac7f8` | engine allocator hook |
| `global JPH::Reallocate` ← `0x14242b200` (`14242afa6 LEA RCX,[0x14242b200]` → `[0x1453ac6f0]`) | — | `?Reallocate@JPH@@…` `0x1453ac6f0` | hook |
| `global JPH::Free` ← `0x14072d700` (`14242afb7` → `[0x1453ac7f0]`) | — | `?Free@JPH@@…` `0x1453ac7f0` | hook |
| `global JPH::AlignedAllocate` ← `0x14242b210` (`14242afc8 LEA R14,[0x14242b210]` → `[0x1453ac7e8]`) | — | `?AlignedAllocate@JPH@@3P6APEAX_K0@ZEA` `0x1453ac7e8` | hook |
| `global JPH::AlignedFree` ← `0x14059d980` (`14242afd9 LEA RCX,[0x14059d980]` → `[0x1453ac7e0]`) | — | `?AlignedFree@JPH@@3P6AXPEAX@ZEA` `0x1453ac7e0` | hook |
| `global JPH::Trace` ← `0x14242ae60` (`14242afea` → `[0x1453ac7d8]`) | — | `?Trace@JPH@@3P6AXPEBDZZEA` `0x1453ac7d8` | hook |
| `JPH::Factory::sInstance` ← new Factory (`14242b039 MOV RAX,[0x1453ac6e8]; MOV [RAX],RCX`) | `0x40` via the hook above (`14242affe MOV ECX,0x40`) | `??0Factory@JPH@@QEAA@XZ` `0x1453ac458` | `Factory` |
| `JPH::RegisterTypesInternal(0x428050400)` | — | `?RegisterTypesInternal@JPH@@YAX_K@Z` `0x1453ac790` | type registration |
| `helper+0x00` | `0x30` | `??0TempAllocatorImplWithMallocFallback@JPH@@QEAA@I@Z` `0x1453ac210`, arg `0x100000` | `TempAllocatorImplWithMallocFallback` (vptr `0x1455e73e0`) |
| `helper+0x10` | `0x2280`, align `0x40` | `??0JobSystemThreadPool@JPH@@QEAA@IIH@Z` `0x1453ac6e0` | **`JobSystemThreadPool`** (vptr `0x1455e7390`) |
| `helper+0x18` | `0x10` | `??0BroadPhaseLayerInterface@JPH@@QEAA@XZ` `0x1453ac450`; `MOV word ptr [rbx+8],0x100` | layer interface (vptr `0x1455e74a8`) |
| `helper+0x20` | `0x8` | `??0ObjectVsBroadPhaseLayerFilter@JPH@@QEAA@XZ` `0x1453ac460` | filter (vptr `0x1455e7360`) |
| `helper+0x28` | `0x8` | `??0ObjectLayerPairFilter@JPH@@QEAA@XZ` `0x1453ac468` | filter (vptr `0x1455e7378`) |
| `helper+0x08` | `0x520` | `??0PhysicsSystem@JPH@@QEAA@XZ` `0x1453ac2f8` | **`PhysicsSystem`** |
| — | — | `?Init@PhysicsSystem@JPH@@QEAAXIIII…@Z` `0x1453ac6d8` with `EDX=0x10000`, `R8D=0x400`, `R9D=0x400`, stack `0x400`, and the three filters | world init: 65,536 max bodies, 1024 body pairs, 1024 contact constraints |

Absolute (owner-relative) addresses are `owner+0x70 … owner+0x98`:

```
+0x70 TempAllocator      +0x78 PhysicsSystem      +0x80 JobSystemThreadPool
+0x88 BroadPhaseLayer    +0x90 ObjectVsBroadPhase +0x98 ObjectLayerPair
```

> **CONTRADICTED — earlier record.** A previous pass recorded `helper+0x18/+0x20/+0x28` as four
> aliases of the Jolt pool pointer and `helper+0x08` as a "companion allocation". The stores above
> disprove that: `+0x18/+0x20/+0x28` are three *separate* 0x10/8/8-byte allocations made with three
> *different* imported constructors, each with its own vtable. They are not the pool. This is the
> "a pointer appearing in four fields does not establish four owners" rule violated in the
> opposite direction — four different pointers were read as one.

### 1.3 The vtable at `0x1457e3500` and the "no static reference" problem

`vtable 0x1457e3500` (14 slots): `[0] FUN_143cf2280` (init), `[1] FUN_143cf2430` (destroy),
`[2] FUN_143cf27e0` (physics tick), `[3] FUN_143cf31a0`, `[4] 0x143cd8690`, `[5] 0x143cd86a0`,
`[6] FUN_143cf2ad0`, `[7] 0x143cf3160`, `[8] 0x143cf3180`, `[9] FUN_143cf2b90`,
`[10] FUN_143cf35b0`, `[11] FUN_143cf2ff0`, `[12] FUN_143cf3cf0`, `[13] FUN_143cf3a60`.

- `refs 1457e3500` → **0** sites. `ptr_range 1457e3400 1457e3800` → **0** sites (code `lea`/imm64
  and data qword). The tool is verified: the same query on `0x1455e7300..0x1455e7400` returns the
  eight known `lea rax,[0x1455e73xx]` in `FUN_14242af80`/`FUN_14242b300`/…, and on
  `0x1457e0000..0x1457e1000` returns 180 data qwords.
- `refs 143cf27e0` (slot [2]) → only the vtable slot. `refs 143cf2280` (slot [0]) → only the
  vtable slot plus two `.idata` entries that `pe_unwind.py` shows are `RUNTIME_FUNCTION` records.
- RTTI: the qword at `0x1457e34f8` is `0x1403da010`; that address holds `0xCCCCCCCC` filler, not a
  `CompleteObjectLocator`. **No class name is available and none is invented here.**

**Conclusion (PROVEN for the negative, UNKNOWN for the mechanism):** the physics-world object is
reached *only* through virtual dispatch — its vtable base is never materialised as a static
operand anywhere in `Anno117.exe`'s executable or data blocks, while neighbouring vtables in the
same 4 KiB page are referenced normally from data. Either the installing code path is not present
in the analysed image (protected/unmapped code), or installation happens through a runtime-computed
value. Everything about the object's *behaviour* below is nevertheless established from its
methods, which are ordinary analysed code.

Consequence for the rest of this document: **one world instance at a time is an inference from
behaviour, not a measured count.** The strongest support is §1.2's unconditional
`JPH::Factory::sInstance = new Factory()` (no read-check) together with
`JPH::UnregisterTypes()` + `Factory::sInstance = nullptr` in the destructor (§6): a second
concurrent world would replace and later tear down the first one's global factory.

---

## 2. Constructor arguments — what the engine actually asked for

`Anno117.exe!0x0242b0cd (0x14242b0cd)`, immediately before the call at `0x14242b0e1`:

```
14242b0cd  MOV EDX,0x800        ; inMaxJobs      = 2048
14242b0d2  MOV R9D,0x2          ; inNumThreads   = 2      <-- 4th argument
14242b0d8  MOV R8D,0x8          ; inMaxBarriers  = 8      <-- 3rd argument
14242b0de  MOV RCX,RAX          ; this  = JPH::AlignedAllocate(0x2280, 0x40) result
14242b0e1  CALL qword ptr [0x1453ac6e0]
```

`Jolt.dll!0x005740 (0x180005740) = JPH::JobSystemThreadPool::JobSystemThreadPool(uint,uint,int)`
(CORROBORATED by the export name `??0JobSystemThreadPool@JPH@@QEAA@IIH@Z`) runs those three values
through `Init`:

`Jolt.dll!0x005670 (0x180005670) JPH::JobSystemThreadPool::Init`:

```
JobSystemWithBarrier::Init(this, inMaxBarriers);   // 8 barrier slots, 8*0x4100 bytes
this+0xc0 = inMaxJobs;                             // 2048
this+0xc4 = ctz(2048) = 11;  this+0xc8 = 2047;     // job-index bit bookkeeping
this+0xd8 = JPH::Allocate(8);                      // job free list
…
StartThreads(this, inNumThreads);                  // 2
```

So the object is **2048 jobs / 8 barriers / 2 background workers**.

### 2.1 The vtable the object ends up with is a *forwarding* table, not a subclass

`Anno117.exe!0x0242b0e7 (0x14242b0e7)` overwrites the vptr Jolt's constructor just installed:

```
14242b0e7  LEA RAX,[0x1455e7390]
14242b0ee  MOV qword ptr [RBX],RAX
```

`0x1455e7390` is a 9-slot table whose every slot is a 6-byte `jmp qword ptr [rip+disp32]` thunk.
Hand-decoded (`ff 25 disp32`, target = next-ip + disp):

| slot | thunk | `jmp` target | Jolt export reached |
|---:|---|---|---|
| 0 | — | `0x14242b220` | scalar deleting destructor (§6) |
| 1 | `0x145224bf4` | `0x1453ac200` | `GetMaxConcurrency` |
| 2 | `0x145224948` | `0x1453ac6a8` | `CreateJob` |
| 3 | `0x14522494e` | `0x1453ac6a0` | `CreateBarrier` |
| 4 | `0x145224954` | `0x1453ac698` | `DestroyBarrier` |
| 5 | `0x14522495a` | `0x1453ac690` | `WaitForJobs` |
| 6 | `0x145224960` | `0x1453ac688` | `QueueJob` |
| 7 | `0x145224966` | `0x1453ac680` | `QueueJobs` |
| 8 | `0x14522496c` | `0x1453ac678` | `FreeJob` |

and the slot order is **identical** to `Jolt.dll!0x01752e8 (0x1801752e8)`, the real
`_vftable_` of `JPH::JobSystemThreadPool`
(`[1] GetMaxConcurrency, [2] CreateJob, [3] CreateBarrier, [4] DestroyBarrier, [5] WaitForJobs,
[6] QueueJob, [7] QueueJobs, [8] FreeJob`).

**PROVEN:** there is **no engine override** of any job-system virtual. The exe-side table is a
linker-generated forwarding `vftable` for an *imported* class, so every virtual call on the pool
lands in `Jolt.dll`'s own implementation through the IAT. An earlier phrasing ("Jolt's own concrete
vtable, 0x1455e7390") is imprecise: the table lives in `Anno117.exe` and is a thunk table; the
*implementation* is Jolt's. Ghidra's `funcs` output labels the whole thunk block
`DelayLoad_GFSDK_Aftermath_GetShaderHash` (`0x145224924`) — that symbol is a stale label on
unrelated thunk bytes, not a function that creates threads.

---

## 3. Worker creation — `_beginthreadex` directly, not `std::thread`

`Jolt.dll!0x0058b0 (0x1800058b0) JPH::JobSystemThreadPool::StartThreads(int)`:

```
1800058b0 …  if (inNumThreads < 0) inNumThreads = _Thrd_hardware_concurrency() - 1;
              if (inNumThreads == 0) return;
              mQuit (this+0x2240) = 0;                       // LOCK XCHG
              mThreadOffsets = JPH::Allocate(inNumThreads*4);  // per-worker cursor array
              <zero each cursor>
              mThreads.reserve/grow(inNumThreads)             // vector<thread> at this+0x180
              for (i = 0; i < inNumThreads; ++i) {
                  arg = CRT_alloc(0x10);   // 0x180005994 CALL 0x1801702d8
                  arg[0] = this;  arg[1].dword0 = i;
                  handle = _beginthreadex(NULL, 0, 0x180007150, arg, 0, &slot.threadId);
                  slot.handle = handle;
                  if (!handle) { slot.id = 0; _Throw_Cpp_error(6); }
              }
```

Instruction evidence for the one and only creation call in the DLL:

```
1800059ab  LEA R8,[0x180007150]       ; start routine
1800059b2  XOR EDX,EDX                ; stack size 0
1800059b9  XOR ECX,ECX                ; security NULL
1800059bb  VMOVUPS xmmword ptr [RAX],XMM0   ; arg[0]=this, arg[1]=i
1800059bf  CALL qword ptr [0x1801724b0]     ; _beginthreadex  (api-ms-win-crt-runtime-l1-1-0)
1800059c5  MOV qword ptr [RBX],RAX          ; std::thread::_Hnd
```

`refs 0x1801724b0` → **exactly one** site, `0x1800059bf`. `refs 0x180172328` (`_Thrd_join`) →
**exactly one** site, `0x180005ba5`. `Jolt.dll` imports **no** `CreateThread`,
`CreateThreadpool*`, `SetThreadPriority`, `SetThreadAffinityMask`, `SuspendThread`,
`_Thrd_start`, or `CreateProcess`. The only thread-related imports are `_beginthreadex`,
`_Thrd_join`, `_Thrd_id`, `_Thrd_yield`, `_Thrd_hardware_concurrency`,
`_Cnd_do_broadcast_at_thread_exit`, `WaitForSingleObject`, `CreateSemaphoreA`,
`GetCurrentThread`, `GetCurrentThreadId`, `DisableThreadLibraryCalls`.

**Therefore Path A, not Path B:** Jolt's pool does **not** go through `std::thread`'s own
constructor. It calls `_beginthreadex` directly and stores the resulting `{HANDLE, unsigned id}`
pair into `std::thread`-shaped 16-byte slots, which is why `StopThreads` can hand those slots to
MSVC's `_Thrd_join`. (`std::vector<std::thread>`-layout storage: `+0x178` begin / `+0x180` size /
`+0x188` capacity / `+0x190` data — `StartThreads` reads `*(this+0x180)+1`, `*(this+0x188)*2`,
`*(this+0x190)`.)

**Per-worker context is distinct:** `arg[1] = i` for `i = 0..1`, so worker 0 and worker 1 receive
different indices; `this` is shared (PROVEN).

**Priority / affinity: none.** No priority or affinity API is imported by `Jolt.dll`; no such call
exists in `StartThreads`, `ThreadMain`, `Init` or the constructors. The two workers run at the
creating thread's base priority and inherit its affinity mask. (PROVEN for the imports; INFERRED
for the inherited values, which Windows guarantees for `_beginthreadex`.)

**How many workers on a successful init:** `StartThreads(2)` ⇒ loop `i < 2` ⇒ **two threads
started**, `mThreads.size() == 2`. Configured 2 = started 2 here because the only way to reach a
lower number is a failing `_beginthreadex`, which throws (and then the ctor never returns a usable
object).

---

## 4. Worker behaviour — `ThreadMain`

`Jolt.dll!0x006720 (0x180006720) JPH::JobSystemThreadPool::ThreadMain(int inThreadIndex)`:

1. **Names the thread.** `snprintf(buf, 0x40, "Worker %d", index + 1)`; resolves
   `SetThreadDescription` from `kernel32` at first use (`GetModuleHandleW(L"Kernel32.dll")` +
   `GetProcAddress`, cached in `DAT_18025b458`), converts with `MultiByteToWideChar(0xfde9,…)` and
   calls `SetThreadDescription(GetCurrentThread(), L"Worker N")`. Without the API it falls back to
   `IsDebuggerPresent()` + an output-debug-string helper (`FUN_1800066e0`).
   → the runtime thread names to look for are **`Worker 1`** and **`Worker 2`**.
2. **Profiler hook.** If `JPH::Profiler::sInstance` is non-null it allocates a `ProfileThread`
   (`0x200030` B), `Profiler::AddThread`, stores it in TLS (`[TLS+0x10]`).
3. **Init callback.** Calls the registered thread-init `std::function` (`this+0x18`, dispatch ptr
   `this+0x50`) with `&index`. Default is empty (`PTR_LAB_1801752b8`).
4. **Loop.**
```
   cursor = mThreadOffsets[inThreadIndex]           // this+0x2198 + index*4
   for (;;) {
       if (mQuit) { threadExitCallback(&index); remove profiler thread; return; }
       if (--mSemaphoreValue < 0)                   // this+0x2200, LOCK
           WaitForSingleObject(mSemaphore, INFINITE);   // this+0x2208
       while (*cursor != mJobIndex) {               // this+0x21c0, atomic load
           Job **slot = &mJobs[(*cursor) & 0x3ff];  // this+0x198, 1024 entries
           Job *job = LOCK xchg(slot, NULL);        // claim
           if (job) { run job->callback(); decrement refcount; }
           LOCK; *cursor += 1;
       }
   }
```
   Job state is guarded by the magic values `0x1f1f1f20` (executing) / `0x2f2f2f30` (free) at
   `job+100`, refcount at `job+0x60`/`job+0x64`, and `job[0xb]` is the `std::function` body.

**Work distribution is a shared scan, not per-queue stealing:** one global ring of 1024 job
pointers plus one monotonically increasing `mJobIndex`; each worker keeps a private cursor and
claims slots by atomic exchange. `QueueJobs` (`0x180006420`) reads the *minimum* of all worker
cursors to know the oldest unconsumed index and stalls the producer while
`mJobIndex - min(cursor) >= 0x400` (ring full), waking workers with `ReleaseSemaphore` and calling
`FUN_180006c20(100)`. `QueueJobs` takes a **contiguous array + count** (`Job **inJobs, uint
inNumJobs`), pushes them one by one, and finally releases `min(count, nThreads)` semaphore counts
at `0x1800065xx`–`0x1800066xx`. `QueueJob` is the single-job form.

---

## 5. Idle wait, wake-up and the submitter's wait

- Worker idle: `WaitForSingleObject(mSemaphore, INFINITE)` on the per-pool semaphore created in the
  constructor (`CreateSemaphoreA(NULL, 0, 0x7fffffff, NULL)` at `0x1800057xx`, stored at
  `this+0x2208`; a NULL handle is fatal — `Trace("Failed to create semaphore")` + `abort()`).
- Wake-up accounting: the pair (`mSemaphoreValue` at `+0x2200`, `ReleaseSemaphore`) is Jolt's
  "only release the negative part" idiom: producers add N, release `max(0, …)`; consumers subtract 1
  and wait when the result goes below zero.
- Submitter-side wait: the barrier. `JobSystemWithBarrier::Init(maxBarriers=8)` allocates
  `8 * 0x4100` bytes (`Jolt.dll!0x007be0 CreateBarrier` walks that array, claims a slot with an
  atomic `inUse` byte at `+8`). `WaitForJobs` (`0x180007dc0`) → `FUN_1800076f0`, which is the third
  and last `WaitForSingleObject` user in the DLL (`0x1800078dc`), waiting on the barrier's own
  `+0x40c8` semaphore until `+0x4084` (outstanding job count) reaches zero. So the physics step's
  own thread blocks on a barrier, not on the job-system semaphore.
- `refs 0x180172048` (`WaitForSingleObject`) → `0x18000695c` (ThreadMain idle), `0x1800078dc`
  (`FUN_1800076f0`, barrier), `0x18000db09` (`Acquire`, a `JPH::Semaphore`-style helper used by
  other Jolt subsystems). No other waits exist.

---

## 6. Shutdown, join and the two destruction paths

### 6.1 `~JobSystemThreadPool` — the normal path

`Jolt.dll!0x005a30 (0x180005a30)`:

```
*(this) = &_vftable_;      StopThreads(this);
CloseHandle(this+0x2208);  destroy vector<thread>;   destroy barriers;
free the init/exit std::function objects;
JobSystemWithBarrier dtor: if (mJobFreeList) { if (owns) operator delete; else AlignedFree }
```

`StopThreads` (`0x180005b00`), in order:

```
if (mThreads.size() != 0) {
    mQuit = 1;                                  // LOCK; this+0x2240
    mSemaphoreValue += nThreads;                // LOCK
    if (previous < 0) ReleaseSemaphore(mSemaphore, …);   // wakes the blocked workers
    for each slot in mThreads:
        if (slot.id != 0) {
            if (slot.id == _Thrd_id()) _Throw_Cpp_error(5);   // self-join guard
            _Thrd_join(&slot, NULL);            // 0x180005ba5
            slot = {0,0};
        }
    assert every id is 0        (FUN_180007210 = abort)
    mThreads.clear();                            // this+0x180 = 0
    drain remaining jobs synchronously: for each non-null mJobs[i], run its callback on the calling
        thread, then release its dependencies and recycle it
    JPH::Free(mThreadOffsets); mThreadOffsets = 0; mJobIndex = 0;
}
```

Instruction evidence:

```
180005ba5  CALL qword ptr [0x180172328]     ; _Thrd_join(&local{handle,id}, NULL)
180005bab  TEST EAX,EAX / JNZ <throw>
180005bb3  VPXOR XMM0,XMM0,XMM0
180005bb7  VMOVUPS xmmword ptr [RBX],XMM0   ; zero the 16-byte std::thread slot
180005bc4  MOV RCX,qword ptr [RDI + 0x180]  ; mThreads.size()
```

**Shutdown cannot be self-initiated by a worker** (`_Thrd_id` comparison + `_Throw_Cpp_error(5)`),
and any job still queued at shutdown is executed by the calling thread — so `QueueJob` during
teardown is not lost, it is run inline. Whether the *engine* can submit during teardown is UNKNOWN;
no engine call site exists at all (§7).

### 6.2 `SetNumThreads` cannot silently change the count

`0x180005410 SetNumThreads(int)` is exactly `StopThreads(this); StartThreads(this, n);`
(40 bytes, PROVEN). It is **exported** by `Jolt.dll` (`refs` → `EXTERNAL` + `.edata` RVA entry at
`0x18019defc`) but **not imported** by `Anno117.exe` (`imports-117-by-dll.tsv` has no
`SetNumThreads` row), and nothing in `Jolt.dll` calls it internally. The configured two workers
therefore stay two for the object's whole life (PROVEN for the absence of a caller; a runtime call
through `GetProcAddress` is not excluded and is not claimed).

### 6.3 The two `??1JobSystemThreadPool` reference sites (Phase A)

`refs 0x1453ac6d0` gives exactly two sites.

**(a) `0x143cf2524`, inside `FUN_143cf2430` (vtable slot [1], the world destructor).** Full
instruction-level sequence (`fn_inspect 143cf2430`, `.pdata 0x3cf2430..0x3cf26c4`, 0x294 B):

```
143cf2445  ADD RCX,0x70 ; CALL 0x14242b670      ; delete helper-owned extras at +0xB8/+0xC0/+0xC8
            … loop: RemoveBody/DestroyBody on every body id in [this+0x28..0x30] via
                 [RCX=PhysicsSystem+0x1d0] (IAT 0x1453ac728 / 0x1453ac720)
143cf24aa  LEA RCX,[RSI+0x70] ; CALL 0x14242b670
143cf24b3  CALL [0x1453ac6c8]                   ; JPH::UnregisterTypes()
143cf24b3..24e3  Factory::sInstance → ??1Factory ([0x1453ac480]) → JPH::Free → sInstance = 0
143cf2515  MOV RBX,[RSI+0x80]                   ; the JobSystemThreadPool
143cf251c  TEST RBX,RBX / JZ
143cf2521  MOV RCX,RBX
143cf2524  CALL [0x1453ac6d0]                   ; ??1JobSystemThreadPool
143cf252b  MOV RAX,[0x1453ac7e0] ; MOV RDX,[RAX]
143cf2535  MOV RCX,RBX ; CALL RDX               ; JPH::AlignedFree
143cf253b  MOV [RSI+0x80],RBP                   ; RBP = 0  → field cleared
143cf2542  MOV RCX,[RSI+0x70] ; TEST/JZ
143cf254b  MOV RAX,[RCX] ; MOV EDX,1 ; CALL [RAX]   ; virtual delete of the TempAllocator
143cf2555  MOV [RSI+0x70],RBP
```

`[RSI+0x78]` (the `PhysicsSystem`) is destroyed just before, at `0x143cf24f7..0x143cf250e`
(`??1PhysicsSystem` `[0x1453ac6c0]` + `JPH::Free` `[0x1453ac7f0]`), and its field is cleared at
`0x143cf2511`. **The destructor clears every field it frees** (`+0x70`, `+0x78`, `+0x80`) — so the
normal path is idempotent, and `+0x88/+0x90/+0x98` (the three filters) are freed by
`FUN_14242b670`, which handles `helper+0x48/+0x50/+0x58` = `owner+0xB8/+0xC0/+0xC8`. Whether the
`+0x88/+0x90/+0x98` filters are deleted at all is UNKNOWN — no store of `+0x88..+0x98` exists in
`FUN_143cf2430`, and no other cleanup of them was found; that is a leak-shaped observation, recorded
as such and not repaired here.

**(b) `0x14242b22f`, inside `FUN_14242b220` — the scalar deleting destructor.** `.pdata`
`0x242b220..0x242b280` (0x60 B, `UNW_FLAG_EXCEPTION|TERMINATION`). Whole body:

```
14242b220  MOV [RSP+8],RBX ; PUSH RDI ; SUB RSP,0x20
14242b22a  MOV EDI,EDX              ; flags
14242b22c  MOV RBX,RCX              ; this = the pool
14242b22f  CALL [0x1453ac6d0]       ; ??1JobSystemThreadPool(this)
14242b235  TEST DIL,0x1             ; bit0 = delete the storage
14242b239  JZ 0x14242b272           ;   no  -> return this
14242b23b  TEST DIL,0x4             ; bit2 = use the size/alignment-aware delete
14242b23f  JNZ 0x14242b25f
14242b241  MOV RAX,[0x1453ac7e0] ; MOV RDX,[RAX] ; MOV RCX,RBX ; CALL RDX   ; JPH::AlignedFree
14242b25f  MOV EDX,0x2280 ; MOV R8D,0x40 ; MOV RCX,RBX ; CALL 0x140399e40   ; operator delete(p,0x2280,0x40)
14242b272  MOV RAX,RBX ; epilogue ; RET
```

Classification, therefore:

| question | answer |
|---|---|
| containing function | `Anno117.exe!0x0242b220 (0x14242b220)`, `.pdata 0x242b220..0x242b280` |
| why it calls the Jolt destructor | it *is* the compiler-generated scalar deleting destructor (`??_G`) of the imported `JPH::JobSystemThreadPool`; slot [0] of the forwarding vftable `0x1455e7390` |
| RCX argument | the pool instance itself (forwarded from `this`) |
| allocation identity | the `JPH::AlignedAllocate(0x2280, 0x40)` result from `FUN_14242af80` `0x14242b0bd` — identical size (0x2280) and alignment (0x40) are re-stated in the delete path |
| also `AlignedFree`? | yes, on the `flags & 4 == 0` arm; the `flags & 4` arm uses the engine's aligned `operator delete` at `0x140399e40` |
| clears an owning field? | no — it frees `this` and cannot touch the owner |
| rollback, alternate cleanup, or another object? | **the same object**, not another object's destructor; it is reachable only through **virtual slot [0]**, and no direct call site exists |
| can it run alongside `FUN_143cf2430`? | not on the same live object: `FUN_143cf2430` calls the *destructor* directly (`[0x1453ac6d0]`), never slot [0]; the deleting destructor frees storage without nulling `owner+0x80`, so if both ran, `FUN_143cf2430` would free an already-freed pointer |

**Which path is real, in one sentence:** the engine's cleanup is `FUN_143cf2430`
(dtor + `AlignedFree`, field cleared) — the deleting destructor `FUN_14242b220` exists because the
class is imported by value and the compiler must be able to emit a virtual `delete`; no site in the
image performs that virtual `delete`, and `FUN_14242af80`'s own unwind record has no exception
handler, so the "constructor rollback" reading is not supported either. **UNKNOWN:** whether some
protected/undisassembled path issues the virtual delete. What is proven is that *image-wide static
destruction uniqueness holds for the path the engine uses* — `FUN_143cf2430`, once per world.

---

## 7. Who uses the pool — the complete consumer map

Because `ghproj_117` has no instructions, listing xrefs are empty; the IAT is the reliable anchor.
`ptr_range 1453a0000 1453b0000` returned **12,502** sites that materialise an import slot in that
64 KiB page, and `iat_callsites.py` joined them against the provider-aware import inventory
(828 slots, 223 of them Jolt). Result for the job subsystem:

| Jolt export | code sites in `Anno117.exe` |
|---|---|
| `CreateJob`, `QueueJob`, `QueueJobs`, `FreeJob`, `GetMaxConcurrency`, `CreateBarrier`, `DestroyBarrier`, `WaitForJobs` | **exactly one each** — the forwarding thunk in `0x1455e7390` (slots 1–8). No engine call site. |
| `??0JobSystemThreadPool` | 1 — `0x14242b0e1` in `FUN_14242af80` |
| `??1JobSystemThreadPool` | 2 — `0x14242b22f` (§6.3b) and `0x143cf2524` (§6.3a) |
| `??3JobSystemThreadPool(void*,std::align_val_t)` | 1 — `0x1452ae3b2` in `0x1452ae3a0`, which forwards to `operator delete(p, 0x40, *(owner+0x60))` |
| `PhysicsSystem::Update` | 1 — `0x143cf28f1` (`FUN_143cf27e0`, slot [2] of the world vtable) |
| `PhysicsSystem::Init`, `??0PhysicsSystem`, `??0TempAllocator*`, `??0Factory`, `RegisterTypesInternal`, `UnregisterTypes`, `??1Factory`, the allocator hooks | 1 each — all in `FUN_14242af80` / `FUN_143cf2430` |

**Conclusion (PROVEN):** the Jolt job system has **no direct engine consumer**. Engine code never
calls `CreateJob`/`QueueJob(s)`/`FreeJob`/`GetMaxConcurrency`; the pool is used only *inside* Jolt,
by `PhysicsSystem::Update`, through the virtual interface. Consequently:

- Physics is the only subsystem that shares the Jolt scheduler. Terrain, streaming, props, water,
  audio and the rest do not use it (they use the nine-slot pool, §other doc).
- **`GetMaxConcurrency` never reaches an engine arithmetic decision.** Its only reference in the
  whole image is the thunk `0x145224bf4`; inside `Jolt.dll` its only references are its own vtable
  slot (`0x1801752f0`) and the export entry. The value 3 therefore exists and is correct, but no
  evidence supports the earlier framing that any engine system "sizes work with 3". Where Jolt
  itself needs concurrency it queries the interface virtually, which is not resolvable statically
  and is not claimed.

### 7.1 The physics tick and the pointer provenance of the pool

`FUN_143cf27e0` (world vtable slot [2]) is the physics step. It is reached **only** virtually
(`refs` → vtable slot `0x1457e3510`). Its body:

```
143cf280f  MOV RSI,RCX                    ; this = the world object
143cf2815  CALL [RAX+0x40]                ; virtual: per-frame pre-step on *this
143cf281c  VCVTSI2SS XMM0,XMM0,RBX          ; delta from an integer millisecond argument
143cf2821  VMOVSS XMM10,[0x14638cdd4]       ; = 1000.0f   (const, decoded by `const`)
143cf2829  VDIVSS XMM1,XMM0,XMM10           ; deltaSeconds = ms / 1000
…          for each float in a small array collected by FUN_143cf26d0:
143cf2850  VMOVSS XMM6,[0x14638ffb0]        ; = -0.0f    (sign mask)
143cf2858  VMOVSS XMM7,[0x14638f240]        ; = 0.5f     (round half)
143cf2860  VMOVSS XMM8,[0x14638fbd0]        ; = 1.0f
143cf2868  VMOVSS XMM9,[0x14638c04c]        ; = 0.016666668f  (= 1/60 fixed step)
143cf2895  MOV RCX,[RSI+0x78]             ; PhysicsSystem*      -> this
143cf28e1  MOV RAX,[RSI+0x80]             ; JobSystemThreadPool* -> arg4
143cf28e8  MOV [RSP+0x20],RAX
143cf28ed  MOV R9,[RSI+0x70]              ; TempAllocator*     -> arg3
143cf28d4  MOV R8D,1 ; CMP EAX,R8D ; CMOVG R8D,EAX   ; collisionSteps = max(1, steps)
143cf28f1  CALL [0x1453ac6b8]             ; JPH::PhysicsSystem::Update(dt, steps, tempAlloc, jobSystem)
```

So the object passed as the job system *is* `owner+0x80`, i.e. the exact pointer the destructor
frees, i.e. the object whose two workers are described in §3–§5. The fixed step is 1/60 s; the
accumulated-time array is produced per frame (`FUN_143cf26d0`) and each entry runs
`max(1, round(t / (1/60)))` collision steps. (PROVEN; the constants are shipped literals decoded by
`ghidra.ps1 const`, not typed in.)

### 7.2 Other Jolt consumers (not the job system)

From the joined IAT map, the engine's own Jolt-facing code lives in one cluster:

| engine function | Jolt entry points it uses | reading |
|---|---|---|
| `FUN_14242af80` | world build (§1.2) | world construction |
| `FUN_14242b300` | `??0CapsuleShapeSettings`, `??0CharacterVirtualSettings`, `??0CharacterVirtual` | character controller setup |
| `FUN_142427f30` | `??0MeshShapeSettings`, `??0MeshShape`, `??0PhysicsMaterial` | static mesh colliders |
| `FUN_14242a540` | `??0HeightFieldShapeSettings`, `??0HeightFieldShape` | terrain collider |
| `FUN_1424292f0`, `FUN_142429ed0` | `??0BodyCreationSettings`, `??0EmptyShape(Settings)` | body creation |
| `FUN_1425aec10` | `??0PlaneShapeSettings`, `??0BodyCreationSettings` | plane collider |
| `FUN_143cf2d90`, `FUN_143cf2ff0`, `FUN_143cf35b0` | `??0BodyFilter`, `??0BroadPhaseLayerFilter`, `??0ObjectLayerFilter`, `??0BoxShapeSettings`, `??0SphereShape` | query filters / primitives |
| `FUN_143cf3a60` | `??0BodyCreationSettings`, `??0BoxShapeSettings` | box bodies |
| `FUN_143cdbd70` | `??0CharacterContactListener` | character contacts |
| `FUN_142427650` | `??0BodyDrawFilter`, `??0DebugRenderer` | physics debug draw |
| `FUN_143cf27e0` | `PhysicsSystem::Update` | the tick |

So the Jolt subsystem in Anno 117 is a **physics world with a 2-worker job pool**, fed by terrain
height fields, mesh shapes, boxes, spheres, planes and a character controller.

---

## 8. Remaining unknowns (exact, with the observation that would close each)

1. **Who installs vtable `0x1457e3500`.** No static operand materialises it; no RTTI. Closing it
   needs either the protection layer's decryptor to be located, or a live read of the object's
   first qword (`ReadProcessMemory` of the `PhysicsWorld*`), which is only possible after the object
   is located at runtime.
2. **How many world instances exist at runtime.** No static count is possible (constructor is
   called once statically, but slot [0] is virtual). Closing it: breakpoint-free live scan for
   `JobSystemThreadPool` objects (0x2280 B, vptr `0x1455e7390`) or for threads named `Worker 1`/
   `Worker 2` via ETW/`GetThreadDescription`.
3. **Whether the virtual `delete` of the pool (`FUN_14242b220`) ever executes.** Closing it: an
   ETW/`VirtualFree` observation at the pool address, or a hardware watchpoint (forbidden in this
   project inside the render loop).
4. **Whether the three filters at `owner+0x88/+0x90/+0x98` are freed anywhere.** Search of the
   destructor's 0x294 bytes shows no such store; a wider search for stores to those offsets was not
   exhaustive.
5. **Jolt library version.** Not established. Corroborating source: `GetMaxConcurrency` returning
   `mThreads.size() + 1` at `0x180005400` (`MOV EAX,[RCX+0x180]; INC EAX; RET`) matches the
   upstream `JobSystemThreadPool` of the 4.x/5.x line, as does the `mSemaphoreValue` /
   `ReleaseSemaphore` idiom and the 1024-slot job ring with per-worker cursors. No version string
   was found in the DLL; the doc therefore cites *behaviour*, not a release tag.
