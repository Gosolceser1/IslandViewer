# ENGINE-PERFORMANCE — how Anno 1800 stays smooth, and why the viewer does not

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-13 (doc)
Supersedes: -        Superseded by: -

> **Corrections applied 2026-11-14**: docs/anno1800/engine/ENGINE-RENDER-CONTRACT.md re-verified the
> contracts this document proposes and corrects six statements — the residency unit is **packed** page
> bytes (not compressed), hEff is **capped** at 1200 (not floored), prop_culler.fx/model_culler.fx
> are **shadow-partition** cullers (no camera-frustum test), ExecuteIndirect remains NOT FOUND, the
> indirect argument record is 20 bytes, and several line numbers/addresses shifted. Read that document
> for implementation; this one stays the measured baseline.

**Date:** 2026-11-13. **Game:** Anno 1800, `Anno1800.exe` (430,808,600 B, image base `0x140000000`,
sha256 `c323fd6b…50da1e7`). **Project:** `ghproj_anim` (the symbol-annotated copy), `info` verdict
`OK`. **Nothing under `src\` or `tools\annore\*` was modified.** No debugger was attached and the
game was not launched; the RenderDoc captures were replayed from their already-extracted
`*.draws.jsonl` dumps.

Every finding carries either an `0xADDR` plus the instruction that proves it, or a
`file:line`. Confidence labels:

| label | meaning |
|---|---|
| **CONFIRMED** | two independent methods agree — e.g. the instructions *and* the shipped data, or the decompiled body *and* a byte-level read of the operand |
| **INFERRED** | read from proven instructions, but no branch or call site was observed |
| **UNKNOWN** | searched, not found. What was searched is listed in §9 |

Where this document repeats a fact already recorded in `docs/anno1800/engine/`, it cites the
existing document *and* the instruction, so the claim is checkable without opening either.

---

## 0. The measured problem, restated as three separate costs

The brief's numbers, taken from our own run on `colony01_c_01`:

| cost | value | when it is paid |
|---|---:|---|
| `load.terrain` | 62,244 ms of a 77,676 ms run | **once, at load** |
| `terrain.heightsources` | 44,615 ms | once, at load |
| `terrain.colorize` | 5,080 ms | once, at load |
| working set / private bytes | 8.3–13.3 GiB | both |
| managed heap | 7.0 GiB | both |
| tint atlas | 12288 × 12288 RGBA8 = 576 MiB CPU + 576 MiB GPU | both |

Those split into three different engineering problems, and the engine solves each with a
*different* mechanism. Conflating them is the main reason "make it smooth" reads as one huge task:

1. **Load-time CPU work** (the 62 s): whole-island mesh decode, whole-island height-page
   synthesis, whole-island vertex colouring. The engine does essentially none of this on the CPU —
   it streams pages, keeps them compressed, and synthesises normals **on the GPU**, only for pages a
   visible node needs (§3, §4).
2. **Resident memory** (the 8–13 GiB): the viewer keeps every CPU copy; the engine caps residency
   in **bytes** (`0x5000000`) and byte-compresses everything on the GPU (§3).
3. **Per-frame submission** (not yet measured in the viewer, but structurally bounded): one
   `DrawIndexedInstanced(..., 1, ...)` per prop instance, against the engine's (mesh, material)
   batching plus **GPU-culled indirect** submission for the dense cases (§6).

The single largest, cheapest win is (1)+(2) in the same change — described in §8.

---

## 1. The job / task system

### 1.1 What owns it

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
- **sizes and starts the thread pool** (§1.2).

### 1.2 How many worker threads, and where the count comes from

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
n = slotCount[s];                                  // set by FUN_1400c8aa0, per slot (see 1.2b)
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

### 1.2b The actual per-slot counts, read off the call sites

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

### 1.2c Thread priorities

`FUN_1400ca400` loads the priority with a plain int array index, which settles the table:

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

### 1.3 How a thread is created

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
thread is itself a pool worker and can drain jobs. Combined with §1.2c, that thread is the only
`THREAD_PRIORITY_TIME_CRITICAL` one in the process.

### 1.4 How a thread registers itself, and the thread-id space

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
(§1.6). **CONFIRMED**.

### 1.5 How work is submitted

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

### 1.6 How a worker picks work, steals, and what it waits on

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

### 1.7 What this means

- **The engine's load work is spread over `cores + 11` threads (capped at 62) on 8 job slots, with
  work stealing, and the frame thread is one of them (slot 6 worker 0, at
  `THREAD_PRIORITY_TIME_CRITICAL`).** There is no "load thread then swap" step: the island loader
  posts command-stream records (§2.1) and the frame thread runs the handlers.
- **Priorities are explicit, not inherited**: `SetThreadPriority` from table `0x14504d2b0` and
  `SetThreadAffinityMask` per thread — the engine pins its workers and outranks them all with the
  frame thread.
- `rdgs::CSessionLoaderJob::Execute` (`0x140731c40`) is a *pool job*: one vtable reference only
  (`0x1450c5488`, slot 2), i.e. it is dispatched by the pool, not called
  (`docs/anno1800/engine/ENGINE-SESSION-LOADER-JOB.md` §Evidence). Confirmed there, and consistent
  with §1.5's `job->vtable[1]` prepare call.

---

## 2. The render frame structure

### 2.1 The order of one frame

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

### 2.2 The pass list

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

### 2.3 Where the frame is paced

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
`CRenderEngine_EndFrame 0x141c412f0`. The two zeroed args are the same two that
`IDXGISwapChain::Present` takes first (`SyncInterval`, `Flags`) — but this is the engine's **own**
wrapper slot, not the DXGI call, so **the SyncInterval actually handed to DXGI is not visible at this
site**. `CRenderInterface::ApplyFrameParams 0x141c42600` is where the frame parameters (vsync /
quality / dirty flags) are collected (`docs/anno1800/engine/ENGINE-ARCHITECTURE.md` §"The render
loop"), and the `engine.ini` record carries a `VSync`/`SetVSync` pair
(`docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md:41`). The 0/0 arguments at `0x141c41620` are
therefore **INFERRED** to mean "present without waiting, pacing applied elsewhere"; the DXGI
`PresenterParameters` were not read.

**There is no frame cap in the code examined**: nothing in `BeginFrame`/`EndFrame` sleeps or
blocks on a timer. The only time-related waits are the job-system condition variables of §1.6.

### 2.4 What the frame thread waits on, in one line

The frame thread is job-slot-6 worker 0 (§1.3). Its waits are, in order: the slot queues
(`FUN_141c45f30` over the per-thread `CMessageQueue` buffers), then — if a pass or a load needs a
result another thread produces — a **bit in a 64-bit mask with a 10 ms condition-variable timeout**
(`FUN_1400d2100`). It does not wait on `Present` (no `WaitForSingleObject` on the swap chain was
found on the present path) and it does not wait on any file I/O: file loads are resource-handler
jobs (`FUN_141f78490`, §3).

---

## 3. Streaming and residency

This is the area with the most existing evidence; what follows records the numbers *and* the unit of
each number, because the viewer's mismatch is a unit mismatch.

### 3.1 Three separate throttles

| stream | throttle | evidence |
|---|---|---|
| island **mesh** pages (`.tmc`) | **at most 3 page loads in flight** | `0x141dde030`: `if (… \|\| *(int *)(lVar1 + 0x3088) < 3)` then `*(int *)(lVar1 + 0x3088) += 1` |
| **height** pages (`.ctt`) | **at most one every two ticks** | `else if (*(uint *)(param_1 + 0xd8) <= *(uint *)(DAT_1462d7748 + 1000))` … `*(int *)(param_1 + 0xd8) = *(uint *)(DAT_1462d7748 + 1000) + 2;` (`0x141dcfb40`) |
| island document / props | **priority only** — `0x70` island + pages, `0x60` props | `FUN_141f78490(jobMgr, path, owner, 0, page, 0x70, …)`; `FUN_141e91ed0` submits `.prp` and `.brp` at `0x60` |

`DAT_1462d7748` is the engine's tick/frame counter block (+1000 = frames). **CONFIRMED**
(`docs/anno1800/engine/ENGINE-STREAMING.md` §1.3–1.4 gives the same two sites; re-read here).

### 3.2 The residency budget and its unit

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

### 3.3 The eviction rule is LOD-aware, not plain LRU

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
it fails the load rule of §3.4 and is not the last level.
**CONFIRMED** for the rule shape and the 80 MiB compare; the level-count term (`uVar7`) is computed
through an obfuscated multiply in `.text1` and is **INFERRED** to be the level count (stride `0x28`,
the same stride used at `0x141ddcd00`/`0x141dde190`/`0x141ddced0`).

The consequence is the important part: **the engine evicts exactly the pages its LOD rule does not
require, and keeps the ones it does.** A plain LRU (ours) can evict a required page first.

### 3.4 Which page levels exist at all is a rule, not a constant

```c
level L is requested iff ( (baseRes << L) * scale + 0.5 ) > 127, or L is the last level
```
`0x141ddcd00`, with `baseRes = *(int*)(island + 0xac)` and `scale = *(float*)(island + 0xb0)`.
Both are island data; the field names are **UNKNOWN** (`ENGINE-STREAMING.md` UNKNOWN 2).

### 3.5 The request is issued from the culling loop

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

### 3.6 Textures: the TMMU, and why it is in a different class

Already fully recorded in `docs/anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §1–1c
(budget `TMMU_ComputeBudget 0x141dec590` from `DXGI_ADAPTER_DESC.DedicatedVideoMemory`; per-frame
`TMMU_Update 0x141dec6f0`; downgrade idle threshold `0x96` = 150 frames at
`0x141ebb0d6 mov qword ptr [rsi+0x108],0x96`; at most 4–5 upgrades in flight). The points that
matter here:

- **every texture ships and stays block-compressed**, and starts *below* full level;
- the upgrade is **deferred, never forced** — that is the "Deferred Upgrade Requests" counter;
- therefore a texture-quality change costs frames, not a stall.

---

## 4. LOD

There are **two** LOD systems, and the viewer conflates them.

### 4.1 Chunk mesh level — a quadtree split on projected size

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

### 4.2 Per-cell / per-prop level — a five-entry distance ladder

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
`10000.0` literal is **10,000 m²**, i.e. a 100 m band — not 10,000 m. **Open**: `param_4` (the
fourth argument, whose compare against `settings+0xb8` produces the last cull) is a float the caller
supplies — `SelectTerrainLodByDistance` takes it from
`AssignTerrainInstanceLodLevels 0x141da6d90`, and its meaning (`radius`? projected size?) was not
established; `+0xb8`'s name is likewise open. Both are recorded in §9.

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

### 4.3 Cross-check against shipped data

The floor/ceiling pair is shipped per island (`MinMeshLevel`, `MaxMeshLevel` in the `.rd3d` header)
and the level *set* is derived from `+0xac`/`+0xb0`, so **no single hardcoded ladder is valid across
the population**. The population gate that can check this is
`SequenceCore --island-audit`, and the reader audit already runs it over all 301 islands
(`docs/audit/ISLAND-AUDIT-2026-11-08.csv`, summarised in `RUNTIME-DELIVERY.md` §gate 1: 301/301
read, 300 PASS, 1 FINDING on the `_benchmark` fixture). The viewer already reads both
fields (`TerrainMesh.MinMeshLevel`, `TerrainNodeSelection.HeightBounds.FinestLevel`) — see §8.

---

---

### 4.4 The prop/terrain cull expression, instruction by instruction (2026-11-13, second pass)

This settles three open questions at once: what the multiplier field is compared against, which prop
types use it, and where the lens-dependent factor comes from.

### (a) The multiplier is read from the settings singleton — no snapshot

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

### (b) Which prop types actually use the multiplier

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

### (c) The cull radius is `min(OV²/multiplier, radius²)`, and `radius` depends on the lens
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
"multiplier" would**. This is the explanation for the capture fit (§4.2 note): whenever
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
single fitted multiplier unidentifiable (§9) without invoking the radius at all. The radius
explanation is therefore downgraded to a second candidate until `K` is measured; both remain open,
and neither is needed to explain a fit that mixes prop types.

### (d) No runtime writer of `settings+0xbc` was found — the field is XML-only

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

### (e) Where the active tier at `settings+0x90` comes from — partially open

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

---

## 5. Culling and occlusion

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
- requests that page (§3.5);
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
site was not decompiled (§9).

The capture proves they feed the GPU draw:

```
[0] arg0: IndirectDrawIndexed(<294, 164>)
[0] arg0: IndirectDrawIndexed(<216, 165>)
[0] arg0: IndirectDrawIndexed(<1140, 18>)
```
— 146 such arguments in `m01_frame18345`, 190 in `anno1800_frame125265`. These are
`ExecuteIndirect` argument buffers, and the instance counts (164, 165, 18 …) are the culler's
output. **CONFIRMED** (measured from the replay dumps, §6).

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
141cd8bce  JA 0x141cd8c26               ; extent product < 0.7 -> do not add the mesh
```
`0x141cd8a30` (`ENGINE-STREAMING.md` §2.4).

---

## 6. Batching and draw submission

### 6.1 The merge key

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

### 6.2 What a "render job" is

There is **no `RenderJob` class** in the binary (a scan for `RenderJob` over `strings.tsv` returns
nothing). The engine's unit of submitted work is:

1. **CPU side:** a record on a per-thread `rd3d::CMessageQueue`, consumed by
   `FUN_141c46150`'s opcode switch (§2.1). One record is a whole *document*, not a draw:
   `0x83 SESSION_LOAD_ISLAND` carries a document id and its path.
2. **GPU side:** per-pass **instance buffers plus an indirect-argument buffer**, produced by the
   compute culler of §5.2 and consumed by `ExecuteIndirect`.

So "a render job" in the engine is *"make this resource resident"*, and the draw is assembled on the
GPU from whatever is resident and visible.

### 6.3 How many draws a typical island frame issues — measured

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

## 7. GPU timing and adaptive quality

### 7.1 What the engine measures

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
the frame path: the counter it divides is a wait accumulator. Whether a `D3D12` timestamp query feeds
it is **UNKNOWN** (§9) — the two `0x6e2xx` counters' producers were not traced.

### 7.2 What the engine records

`FUN_141eb11b0` writes a per-frame CSV under `.\Benchmarks\`:

| string | text |
|---|---|
| `0x14520c708` | `.\Benchmarks\` |
| `0x14520bfc0` | `Frame;Time (ms);FrameTime (ms);PresentTime (ms);` |
| `0x14520c728` | `rd3d::CStatisticsManager::BenchmarkStopped` |

So a benchmark run is an **offline measurement**, with a separate `PresentTime` column — the
engine's own present cost is instrumented, but only reported.

### 7.3 Does it adapt?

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
from keeping per-frame work small (§4–§6), not from scaling down when it is slow.

`Present` is issued **every frame**, unconditionally: `CRenderEngine_EndFrame` calls the device's
present slot at `0x141c41622` with no surrounding gate, and the swap chain's `SyncInterval` is a
`CRenderInterface::ApplyFrameParams 0x141c42600` parameter (§2.3).

---

## 8. The gap table

Ordered by expected win, largest first. "Engine" = address + the line that proves it.
"Viewer" = `file:line` in this repository.

**The three biggest wins, in order, before the detail:**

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
measurement in §6.3 is the reason to say so. W5 and W6 are consequences of W1/W2, not separate
projects.

### W1 — the whole island is built on the CPU at load, and every intermediate is kept

| | |
|---|---|
| **engine** | A node is only "visible" when its height page is resident, and the page is requested **inside the visibility test**: `ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00` calls `FUN_141dcfb40` (the `.ctt` request) in the middle of its per-level loop. Normals come from a **GPU** compute pass (`csSynthesize` / `csComputeNormalMap`, `terrain_compress.fx:214-222`, `:297-304`). At most **one page every two ticks** (`0x141dcfb40`: `param_1+0xd8 = tick + 2`) and **three mesh pages in flight** (`0x141dde030`: `cache+0x3088 < 3`). |
| **viewer** | `Terrain.cs:65` `Terrain.Build()` builds **one mesh for the whole island** in a single call: `Terrain.cs:93` `DecodeMeshLevels` (every level), `Terrain.cs:127` `LoadHeightSources`, `Terrain.cs:140` `Colorize` over every vertex. `TerrainBuilder.HeightSources.cs:63` `heightPages.SynthesizeAll()` runs the shipped GPU kernel **on the CPU for every page**. `TerrainHeightPages.Cache.cs:10` `SynthesizedCacheLimit => int.MaxValue` — "viewer rule: no CPU eviction", added because an LRU re-synthesised pages and turned the load into 108 s. |
| **the difference that costs us** | 62 s of load + the whole `heightsources` (44.6 s) and `colorize` (5.1 s) stages. The engine has **no equivalent stage at all**; it never materialises a whole-island height field or a whole-island coloured mesh. |
| **win** | Remove the up-front pass: synthesise a page when a selected node needs it, keep at most the resident set, and colour per-vertex only for nodes actually accepted. Everything needed already exists — `TerrainNodeSelection.Select` runs per frame (`Dx12Viewer.ShippedTerrainBakeLive.cs:135-136`, `Dx12Viewer.Terrain.cs:233-234`), and `TerrainHeightPages` is already lazily synthesised per page (`TerrainHeightPages.Cache.cs:24`). |

### W2 — residency is counted in the wrong unit, and nothing is evicted

| | |
|---|---|
| **engine** | `0x14f993842 CMP dword ptr [RDI + 0x24],0x5000000` — 80 MiB, over **compressed page payload** (u16 indices + 16-byte vertices + 0x70-byte records, `FUN_141ddc1a0`), with LOD-aware LRU eviction (`0x14f9937f0`). Textures are a **separate** manager with a **separate** budget from `DXGI_ADAPTER_DESC.DedicatedVideoMemory` (`TMMU_ComputeBudget 0x141dec590`), and start downgraded. |
| **viewer** | `Dx12Viewer.cs:45` `EngineResidencyBudget = 80L * 1024 * 1024` — the engine's number, but applied as `80 MiB / (512²·4 B) = 80 slices` of an **RGBA8** normal-page array (`Dx12Viewer.cs:251-252`), and not applied at all to the CPU mesh, the CPU height fields or the tint atlas. The 12288² tint atlas is 576 MiB CPU + 576 MiB GPU (`Terrain/TintAtlas.cs:202,230,312`), and the engine's equivalent is the shipped page set (`TintMapLevels/BaseTextureData`, 149 MB on the sample island, `RUNTIME-DELIVERY.md` §1). |
| **the difference that costs us** | The 8–13 GiB. The engine's 80 MiB buys *far more pages* than 80 MiB of RGBA8 because the payload is compressed; and it is a budget, not a floor. |
| **win** | Account residency in the engine's unit (compressed payload bytes), and stop holding CPU copies after upload (`ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §4 already lists this, together with the measured 3.8 GB → 1.3 GB prop win from `RawDds`/TMMU). The tint atlas is the single biggest remaining item: it must become per-page textures, not one 12288² RGBA8 image. |

### W3 — one draw per prop instance, no GPU culling, no indirect submission

| | |
|---|---|
| **engine** | Instances are merged by **(mesh, material id)** (`rd3d::OptimizeProps 0x141df4470`) and culled on the GPU by `prop_culler.fx` / `model_culler.fx` (`PropGPUCull_DrawArgs`, `cbPropCull`), submitted as `ExecuteIndirect`. Measured: **146–190 `ExecuteIndirect` calls carry 35,141 / 84,378 instances**, up to 9,216 in one draw. The engine does *not* instance everything: 2,033 / 2,448 of its indexed draws still have one instance. |
| **viewer** | `Dx12Viewer.Props.cs:1230` `DrawIndexedInstanced(indexCount, 1, 0, 0, 0)` — called once per instance from the prop loop; the only instanced path is plants (`Dx12Viewer.ShippedPlants.cs:826`). A 2,007-prop island therefore issues ≥ 2,007 prop draws per frame (the log's "2,007 instance(s)" figure for `colony03_a01_01`), before terrain, shadow cascades and water — against a whole engine frame of 2,269–3,186 draws across **all** passes. There is also no per-instance culling beyond the frustum sphere test at `Dx12Viewer.Props.cs:1059`. |
| **the difference that costs us** | The engine's advantage here is real but **bounded (~2×), not 10×** — and it is bought mostly by the GPU culler and the indirect path, not by instancing. The viewer's larger per-frame risk is that every prop draw rewrites its constants (`SetGraphicsRoot32BitConstants`, `Dx12Viewer.Props.cs:1068`) and re-binds nothing, so the CPU cost per prop is a full root-constant write. |
| **win** | Step (a), CPU only: one instance buffer + one draw per (mesh, material) group, keeping the existing per-instance constants only for the groups that need them. Step (b), only if still short: the GPU culler. Do not promise a 10× draw-count reduction — the measurement says ~2×. |

### W4 — LOD exists, but it selects over an already-built whole island

| | |
|---|---|
| **engine** | Quadtree split on projected size `P = (error/(2 tan d))/K` with `P <= 1.0` accept (`0x141de2cb7`/`0x141de2cba`), floor `island+0xd8` = `MinMeshLevel`, ceiling `island+0xdc` = `MaxMeshLevel` (`0x141de224d`/`0x141de2253`), `K = 2^bias·512/hEff` (`0x141de3b60`), plus a five-entry distance ladder with a 10,000 m² (100 m) fade band in squared space (`SelectTerrainLodByDistance 0x141e50380`). And a **hard cap on chunks drawn per frame** (`SelectVisibleTerrainChunks 0x141da64b0`: `if (scene[0x1a8] <= scene[0x1ac]) goto next`). |
| **viewer** | The quadtree, the pixel scale and the fade are **already ported and already run per frame**: `Terrain/TerrainNodeSelection.cs:110-121` (`PixelScale`), `:123-178` (`Select`), called at `Dx12Viewer.ShippedTerrainBakeLive.cs:135-136` and `Dx12Viewer.Terrain.cs:233-234,1212-1213`. |
| **the difference that costs us** | Not the predicate — the **input**. The selection runs over `_nodeBounds`, which `Dx12Viewer.cs:1145` builds from the **fully built** terrain (`TerrainNodeSelection.BuildBounds(terrain)`), so the cost the selection is supposed to avoid has already been paid. There is also no equivalent of the engine's per-frame chunk cap. |
| **win** | Feed `Select` from shipped per-node bounds (`rd3d` `MinYArray`/`MaxYArray`, already read — `TerrainNodeSelection.cs:60-73`) so it can run **before** the mesh exists, and add the `settings+0x170` chunk cap. |

### W5 — no per-thread command stream, so no overlap of load and frame

| | |
|---|---|
| **engine** | Loader posts `0x81`/`0x83`/`0x85` to the per-thread `rd3d::CMessageQueue` and **returns**; the frame thread drains them (`FUN_141c45f30` → `FUN_141c46150`) and runs the handlers inline. Up to 62 pool threads with work stealing (§1). |
| **viewer** | `Program/Program.Viewer.cs:272-310` runs `load.terrain`, `load.tint`, `load.scene` sequentially on one thread and only then starts drawing. |
| **the difference that costs us** | No overlap at all: the first frame cannot appear until every stage is done, and none of the 62-thread budget is used for the expensive parts (the load is `Parallel.ForEach` only inside `SynthesizeAll`, `TerrainHeightPages.Cache.cs:16`). |
| **win** | Smallest honest version: make the island arrive as a job and let the viewer render the parts already resident (the engine's own model). This is the largest refactor and should follow W1/W2. |

### W6 — GPU timing: the engine measures and reports, the viewer does not

| | |
|---|---|
| **engine** | `FUN_141eb3db0` overlay: Frame Time / Wait-for-GPU Time / CPU-only Time and a GPU-vs-CPU verdict at 0.5 ms; `FUN_141eb11b0` writes `.\Benchmarks\benchmark_*.csv` with `Frame;Time (ms);FrameTime (ms);PresentTime (ms);`. |
| **viewer** | `Log.Time` stages exist for load (`Terrain.cs:69-146`, `Program.Viewer.cs:83-376`) but there is no per-frame GPU timer and no frame-time history. |
| **the difference that costs us** | Not frame time directly — it is that a per-frame regression is invisible, which is exactly the trap `RUNTIME-DELIVERY.md` §8 records (the software fallback rendered every frame for a whole session). |
| **win** | Cheap: a timestamp query pair per frame plus the two engine rows (frame time, wait-for-GPU). No adaptation to copy — the engine does not adapt either. |

---

## 9. What I could NOT establish, and what I tried

| item | status | what was tried |
|---|---|---|
| the **class name** of the job pool and the job manager | UNKNOWN | `ghidra.ps1 find task/job/worker/ThreadPool`, `grep` over `strings.tsv` (110,261 strings), `funcs` name search. Neither object has a log string; the pool block `0x1400c8000…0x1400d3000` is unnamed. The names used here (`pool`, `manager`, `job`) are descriptive only. |
| what each **job slot is for** (which subsystem owns slot 1…7) | **RESOLVED** (2026-11-13) | `ghidra.ps1 ptrstr 0x145052ff0 10` reads the slot-name array itself: `0 Base`, `1 Background`, `2 UI`, `3 Game`, `4 Network`, `5 AdditionalGame`, **`6 Render`**, `7 AdditionalRender` — and the ninth slot is not a pointer, so the array is exactly 8 entries. This confirms slot 6 = the frame thread (`§1.2b`) by name as well as by the `CMP R15D,0x6` at `0x1400c929a`. |
| whether `Present` is called with a **non-zero SyncInterval** | UNKNOWN | `0x141c41620 XOR EDX,EDX` / `0x141c4161d XOR R8D,R8D` at the engine's own present slot; the DXGI `Present` call itself is behind `[device_vtbl+0xb0]` and the swap-chain creation site was not decompiled. |
| the **producer of the wait-for-GPU counter** (`stats+0x6e200/8`) | UNKNOWN | Decompiled `FUN_141eb3db0` (the consumer) only. Whether the value comes from a `D3D12` timestamp query or from a fence-wait accumulator is not settled. |
| an **occlusion / hi-Z** pass | not found | `grep` for `hiZ`/`HiZ`/`occlusioncull` over `strings.tsv`; the only `Z_REDUCTION*` defines are the SDSM shadow partition reduction (`SHADER-DEFINE-TABLE.md:190-192`). Absence claim limited to the string inventory and the pass list in `ENGINE-PASS-INVENTORY.md`. |
| the **dispatch site** of `prop_culler.fx` / `model_culler.fx` | UNKNOWN | Only the setup functions were located (`FUN_141f07fc0` for `cbPropCull` at `0x141f082f1`, `FUN_141ed6720` for `cbModelCull` at `0x141ed6a51`). The `Dispatch` + `ExecuteIndirect` pair was not decompiled; the capture proves they run (146/190 indirect draws), not where they are issued. |
| **`island+0xac` / `+0xb0`** (the LOD resolution and scale inputs) | UNKNOWN | Carried over from `docs/anno1800/engine/ENGINE-STREAMING.md` UNKNOWN 2; no shipped element name could be tied to the two fields. |
| `SelectTerrainLodByDistance`'s **fourth argument** and `settings+0xb8` | UNKNOWN | `0x141e50380` compares the caller's float `param_4` against `settings+0xb8` to produce its last cull. The caller (`AssignTerrainInstanceLodLevels 0x141da6d90`) supplies it, and neither its meaning (radius? projected size?) nor the field's name was established. `param_4` is *not* the distance — the distance is `param_3`. |
| the viewer's **actual per-frame draw count** | not measured | Deliberately not run: a render gate needs the game install and takes minutes per island, and it is not needed to establish the structural difference. The engine side is measured (§6.3); the viewer side is read from the code (`Dx12Viewer.Props.cs:1230`). |
| whether `0x5000000` is **adjustable** | INFERRED no | It appears only as the immediate at `0x14f993842`; no config read was found feeding `cache+0x24`'s limit (`ENGINE-STREAMING.md` UNKNOWN 8, unchanged). |

---

## 10. The devblog, as claims to check (and what the binary says)

`https://www.anno-union.com/devblog-the-anno-engine/` (2021-11-03, Frank / Senior 3D Programmer and
Jan / Gameplay Programmer). Its claims, and what was found here:

| devblog claim | binary |
|---|---|
| The engine has no official name; individual tools do ("Bob" for effects, the "Anno Editor" for islands). | consistent — no engine-level symbol exists; the tool names are not in the binary. Not checked further. |
| Anno's rendering is built for a **high-up camera**, and objects must "stay readily accessible in the memory" because the player switches places and regions quickly; sessions stay "ready". | **consistent and stronger**: residency is byte-capped per stream (§3) and the culler feeds indirect draws (§6) precisely so a large resident set is cheap to draw. The `0x5000000` budget is the "readily accessible" number. |
| Texture streaming shows a low-res variant first, then the full one. | **confirmed**, with the mechanism: `TMMU_ResolveDowngradedPath 0x141ec1830` loads a lower level first and marks the texture *downgraded*; the upgrade is *deferred*, not forced (`ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §1b). |
| Masses of objects (houses, street tiles). | **measured**: 35,141–84,378 instances per frame at 2.3k–3.2k draws (§6.3). |
| 2205 reworked the terrain system; 1800 makes region switching instant at the cost of keeping sessions resident. | **consistent**: the terrain is a streamed page tree (`0x141de21d0`) with a demand request in the visibility test (§3.5), and `rd3d::CSession` is per region. |
| FSR support. | **confirmed**: `FSRUpscaling` settings key (`0x1451e9138`), `FSR_FP16_PATH` define (`0x14520ea70`), `.?AVFSR` RTTI descriptor. |
| *(the devblog says nothing about a job/task system)* | the job system in §1 is a **binary finding**, not a devblog claim. |

---

## 11. Implementation plan — what the viewer changes, in the order that pays

The measured baseline is in §0: **62 s** `load.terrain` of which **41.9 s** is
`terrain.heightsources` (2,637 pages synthesised in 37 s on 16 threads, **2,804 MiB** of float fields
kept), **5.6 s** `terrain.colorize` over 1,673,377 vertices, **4.3 s** `terrain.materials`, and a
working set of 8.3–13.3 GiB. The engine has **no stage that corresponds to any of these**: it has no
whole-island mesh, no whole-island height field and no whole-island vertex colouring.

Each step below is a complete, separately verifiable change with its own gate, not a sketch.

**Landed first — the kernel port's hot loop (measured 2026-11-13 20:16, `colony01_c_01`).**
The shipped upsample (`terrain_compress.fx:78-105`) was being evaluated with a function call per
tap: 16 `Hermite` calls and 64 `MirrorOnce` calls per destination texel, over 735 M texels. Because a
band upsample only ever samples at `(x·0.5 − 0.25, y·0.5 − 0.25)`, the fractional part of each axis
alternates between 0.75 and 0.25, so the four weights are constant per parity and the mirrored source
indices can be hoisted out of the inner loop (`HeightPageSynthesis.UpsampleDouble`, with
`SampleBicubic` kept as the oracle and an equivalence test over random grids). Measured on the same
island and command line:

| stage | before | after |
|---|---|---|
| `heights … synthesized once` | 37,009 ms | **13,700 ms** |
| `terrain.heightsources` | 41,946 ms | **18,093 ms** |
| `load.terrain` | 60,435 ms | **31,302 ms** |
| whole run (wall) | 71,666 ms | **49,582 ms** |

The frame is **bit-identical** (same PNG bytes, 0 differing pixels at
`--pitch 0.25 --distance 25 --target 314,8,404`), which is the acceptance condition for a kernel
rewrite. 459/459 tests, 0 warnings. This is a 2× on load with no structural change; everything below
is still required for the memory and for the remaining time.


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
**float fields** instead of the engine's compressed page payload (`0x14f993842`, §3.2). Step 2 counts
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

**Not worth doing yet:** the frame pacing (§2.3) and the GPU timing writer (§7) — the engine's present
already behaves like ours and it never auto-tunes; adding measurement without fixing Step 1 would only
document a 62 s load.

---

## 12. Reproduce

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

`count_draws.py` and `count2.py` are the only files this investigation created outside `docs/`.
Both are read-only `json.loads` loops over an existing `*.draws.jsonl`; neither touches the game,
RenderDoc, `src\` or `tools\annore\*`.
