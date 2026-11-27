# Anno 1800 RD3D — EndFrame chain, 0x141c56340, and the real GPU submit path

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Project: `C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_session` / `Anno1800.exe`
Method: Ghidra decompilation and disassembly; the current entry point for the same queries is
`ghidra.ps1` (`decomp` / `disasm` / `xref` / `vtable` / `grep` / `const`), one PyGhidra session.
All addresses are image-base addresses (0x140000000-based).

---

## 1. What 0x141c56340 actually is

**Signature:** `void FUN_141c56340(longlong param_1)` — `param_1` is the same object that
`0x141c54c40` (CRenderInterface::EndFrame) receives; it is passed straight through
(`FUN_141c56340(param_1);` immediately before `FUN_141c412f0();`).

**The vector it walks is a *pointer dereference*, not a global address.**
Ghidra's C output prints `*(undefined8 **)(DAT_1462bc698 + 0xb8)`, which is misleading. The
disassembly at `0x141c56340` proves the indirection:

```
141c56349: MOV RAX,qword ptr [0x1462bc698]   ; DAT_1462bc698 is a POINTER (singleton)
141c56353: MOV RDI,qword ptr [RAX + 0xc0]    ; end
141c5635a: MOV R9 ,qword ptr [RAX + 0xb8]    ; begin
141c56361: CMP R9,RDI
```

So the loop is `for (node** p = obj->vec.begin; p != obj->vec.end; ++p)` where
`obj = *DAT_1462bc698` and the container is a `std::vector<void*>` at `obj+0xb8 .. obj+0xc0`.

**The owner object (`*DAT_1462bc698`)** — 0x200 bytes, vtable `0x1451fc7c8`:

| Fact | Address / evidence |
|---|---|
| constructor | `FUN_141d90530` (body 141d90530..141d90710); writes `DAT_1462bc698` at `0x141d906c0` |
| destructor | `FUN_141d90720` — clears `DAT_1462bc698 = 0` (`0x141d90749`), destroys the vector at `+0xb8` via `FUN_140082590(param_1 + 0x17)` |
| created by | factory `FUN_141c3e920`, `case 0x14`: `FUN_1443d5968(0x200)` then `FUN_141d90530(...)` |
| class name | UNKNOWN (no assert/type strings; only `PTR_FUN_1451fc7c8` / `PTR_FUN_1451fbff8`) |

**The record written (`piVar3`), 0x40 bytes — reconstructed from the field accesses:**

| Offset | Type | Meaning |
|---|---|---|
| `+0x00` | int | type tag; the body is processed **only if `*node == 0`** (`0x141c5636x`, `if ((piVar3 != 0) && (*piVar3 == 0))`) |
| `+0x08 +0x0c +0x10` | float3 | **OUTPUT A** (zeroed at entry: `piVar3[2..4] = 0`) |
| `+0x14 +0x18 +0x1c` | float3 | **OUTPUT B** (zeroed at entry: `piVar3[5..7] = 0`) |
| `+0x20` | int | index of transform object **A** (`piVar3[8]`) |
| `+0x24` | int | index of transform object **B** (`piVar3[9]`) |
| `+0x28 +0x2c +0x30` | float3 | local offset for A (`piVar3[10..0xc]`) |
| `+0x34 +0x38 +0x3c` | float3 | local offset for B (`piVar3[0xd..0xf]`) |

**So elements `+0x2..+0x7` are NOT a 4x3 matrix.** A 4x3 matrix is 12 floats; exactly **6 floats
(2 × float3)** are written, and `+0x28..+0x3c` are *read* as inputs, so they cannot be part of the
same output matrix. The earlier "4x3 matrix" reading is refuted by the store pattern
(`*(ulonglong*)(piVar3+2)`, `piVar3[4]`, `*(ulonglong*)(piVar3+5)`, `piVar3[7]`).

**Validation of the two indices** (both must pass, else the node keeps 0,0,0):

```
count = (*(param_1+0x180) - *(param_1+0x178)) >> 3     ; object array at param_1+0x178
flags = *(byte*)(param_1 + 0x190 + index)              ; per-index flag byte
accept index iff index < count && (flags & 0x20)==0 && (flags & 0x1f)==0
object = *(param_1+0x178)[index]
accept object iff object != 0 && (*(byte*)(object+0x48) & 1) != 0
```

**Source transform layout of each object in the `param_1+0x178` array** (read by the function):

```
+0xb8,+0xbc,+0xc0   position   (float3)
+0xc4,+0xc8,+0xcc,+0xd0   quaternion (x,y,z,w)
+0xd4               uniform scale (float)
+0x48               byte flag, bit0 = usable
```

**The arithmetic** (identical block executed twice, once for A writing `+0x08`, once for B writing `+0x14`):

1. `n = x²+y²+z²+w²` (`fVar13`), `q' = (w, -x, -y, -z) / n` — the stored quaternion's x,y,z are
   sign-flipped (`XOR` with `DAT_14550f8c0`, the sign bit constant, at `0x141c56373`) and the whole
   thing divided by the *squared* norm, i.e. `conjugate(q)/|q|²`.
2. `v = scale * localOffset` (e.g. `fVar24 = A[0xd4] * node[0x2c]`, `fVar23 = A[0xd4] * node[0x28]`,
   `fVar28 = A[0xd4] * node[0x30]`).
3. `out = position + rotate_by(q', v)` (the products `fVar25/fVar18/fVar17/fVar28` are the
   `q'⊗v⊗q` sandwich).

**Name:** the evidence supports only a descriptive name — *"per-frame recompute of two world-space
endpoints per node from (transform index, local offset) pairs"*. It is a two-endpoint link/segment
evaluator (each node names two transform objects and a local offset for each), not a matrix updater,
not a command-list flusher, not a camera updater. There is no string evidence for any class name.

**Consumer of `+0x08..+0x1c`: UNKNOWN.** See the UNKNOWN list; no xref evidence was found.

**Other entry points:** besides the direct call from EndFrame (`0x141c54de3`), the function is also
referenced from raw data slots `0x145b01a98`, `0x145b01aa8` and `0x159b2be48`, i.e. it is *also*
reachable as a virtual method of (at least) one class. Those tables are not demarcated as data in the
DB (`find` returns no symbol), so the owning classes are UNKNOWN.

---

## 2. CRenderInterface::EndFrame `0x141c54c40` — authoritative per-frame order

Body `141c54c40..141c54e0a`. `lVar1 = *(DAT_1462bc740 + 8)`; `param_1` = CRenderInterface.
Every call, in execution order:

| # | Guard | Target | Purpose (one line) |
|---|---|---|---|
| 1 | `lVar1 != 0 && *(lVar1+0x98) != 0` | `FUN_141dca050` | early per-frame hook on the "render context" object (`DAT_1462bc740+8`) |
| 2 | `*(DAT_1462bc7d0+0x4d60) == DAT_1462bc7d0+0x28 && *(lVar1+0x78) != 0` | `FUN_141d0f0f0` | secondary frame hook, only when the job/queue list is in its "empty" state |
| 3 | `*(DAT_1462d7748+0x388)==0 && lVar1!=0 && *(lVar1+0x88)!=0` | `FUN_141efd4a0` | renderer-side pre-pass hook (skipped while a blocking op at `+0x388` is pending) |
| 4 | `lVar1!=0 && *(DAT_1462bc7d0+0x4d60)==DAT_1462bc7d0+0x28 && (*(param_1+0x1cc) & 1)` | `FUN_141c55b80` | flag-gated (bit 0) side pass |
| 5 | same, `& 2` | `FUN_141c55b80` | flag-gated (bit 1) side pass — same function, second call |
| 6 | always | `(**(code**)(*DAT_1462bc670 + 8))()` | **virtual slot +0x8** on the singleton `DAT_1462bc670`; returns a bool |
| 7 | if #6 returned non-zero | `FUN_141da57b0` | conditional work gated by that bool |
| 8 | `slot = *(uint*)(DAT_1462bc7d0+0x4e30)`, ring `*(DAT_1462bc7d0+0x4e28)`, stride 0x40; if `slot->vec[1..2]` non-empty | `(**(code**)(*plVar4 + 0x10))(plVar4, 0)` | **virtual slot +0x10** on the current frame-slot object; then `+0x4e30++` (ring advance) |
| 9 | if slot count != 0 | `FUN_1400c9fe0(DAT_1462bc210, *(u32*)(DAT_1462bc7d0+0x4e0c))` | 2-arg helper on `DAT_1462bc210` (profiler/marker-style call) |
| 10 | per frame slot, per element of `slot+0x20..+0x28` | `(*(code*)**(undefined8**)*puVar6)()` | **virtual slot +0x0** on every queued object — drains the deferred-task lists |
| 11 | always | `FUN_141c56340(param_1)` | the link-endpoint recompute of §1 |
| 12 | always | `FUN_141c412f0()` | **CRenderEngine::EndFrame** — build draw lists, present |
| 13 | — | *(not a call)* `*(byte*)(param_1+0x1d0) = 0` | clears the "frame running" byte |

Notes:
* There is **no `ExecuteCommandLists` and no command-list flush anywhere in this function.**
* Step 10 is the only "flush-like" construct: it calls slot 0 on each object of each frame slot's
  vector, i.e. it *runs queued tasks*, it does not submit to D3D12.

---

## 3. The real submit path — `ID3D12CommandQueue::ExecuteCommandLists`

### 3.1 The function

**`FUN_141d56a60`** (`CCommandManager12`-side helper, args `(manager, queueIndex, vector<list*>*)`).

```
141d56a60: MOV RAX,[RCX+0xb8]  ...        ; manager->queues  (vector<CCommandQueue12*> at +0xb8)
141d56a6b/6f: queue = queues[queueIndex]
```
then, for every command list wrapper `plVar2` in the passed vector:

```
141d56bf6: CALL qword ptr [RAX + 0x48]    ; ID3D12GraphicsCommandList::Close()   (vtable index 9)
141d56bb2: CALL qword ptr [RAX + 0x210]   ; engine-specific "is finished" query
```

and the submission itself:

```
141d56cbb: MOV RAX,qword ptr [RCX]        ; RCX = queue->ID3D12CommandQueue*  (CCommandQueue12+0x8)
141d56cbe: MOV EDX,R9D                    ; NumCommandLists = (end-begin)>>3
141d56cc1: CALL qword ptr [RAX + 0x50]    ; *** ID3D12CommandQueue::ExecuteCommandLists ***
141d56ce7: CALL qword ptr [RAX + 0x70]    ; queue->Signal(fence = queueObj+0x18, value = queueObj+0x28)
```

**Answer to the question:** the function is **`FUN_141d56a60`**, the call instruction is at
**`0x141d56cc1`**, and the queue COM pointer is `*(CCommandQueue12 + 0x8)` where the
`CCommandQueue12*` comes from `*(manager + 0xb8 + index*8)`.

Slot arithmetic is self-verifying inside the same function (same base-class chain):

| slot | offset | API | evidence |
|---|---|---|---|
| 9 | `+0x48` | `ID3D12GraphicsCommandList::Close` | `0x141d56bf6` |
| 10 | `+0x50` | `Reset` (list) / **`ExecuteCommandLists`** (queue) | `0x141d56cc1` |
| 14 | `+0x70` | `ID3D12CommandQueue::Signal` (2 args, fence+value) | `0x141d56ce7` |
| 15 | `+0x78` | `ID3D12CommandQueue::Wait` (2 args) | `0x141d5688x` in `FUN_141d56480` |

### 3.2 What array is submitted

A **thread-local `std::vector<ID3D12GraphicsCommandList*>`** guarded by `DAT_146421ad0`
(thread-local-init guard) with `begin/end = DAT_146421ad8 / DAT_146421ae0`; its capacity end is
`DAT_146421ae8`. It is filled in the loop at `0x141d56c00..0x141d56c69` from **`plVar2[0x35]`
(= list wrapper `+0x1a8`)** — the wrapper's `ID3D12GraphicsCommandList*` — but only when
`*(int*)(plVar2 + 0x1c0) != 0` (the "this list has work" flag). A **parallel** thread-local vector
`DAT_146421af8 / DAT_146421b00 / DAT_146421b08` collects `plVar2[0x54]` (= `+0x2a0`), the command
allocators. The submit only happens if the two vectors have **equal length** (`0x141d56cb6 CMP R9,RAX`),
and `R8` at the call still holds `DAT_146421ad8` (it was only used in `SUB R9,R8` at `0x141d56c9c`),
so the 3rd argument `ppCommandLists = DAT_146421ad8`.

### 3.3 Who drives it

**`FUN_141d56480`** — the command manager's per-frame executor (`param_1[0x17]` = `+0xb8` queue
array, `param_1[0x1d..0x1e]` = `+0xe8..+0xf0` list wrappers):

* cross-queue dependency submission: `FUN_141d56a60(...)` at `0x141d56679` and `0x141d566b6`
  (then `queue->Wait(fence,value)` at `+0x78` to sync the two queues);
* main loop, 4 iterations over the queue-type table `&DAT_1451f4150`, `FUN_141d56a60(param_1, type, vec)`
  at `0x141d567a8` for every non-empty per-type vector.

`FUN_141d56480` has **no direct code xref** — only vtable data refs at `0x1451f3590` and
`0x159b35b20`, so it is invoked virtually.

---

## 4. Is `0x141c56340` on the GPU submission path? — **No (refuted)**

1. **It makes no calls at all.** Body `141c56340..141c56953` decompiles to pure loads/stores/SSE
   arithmetic; there is no call expression anywhere in it.
2. **Its caller order excludes submission.** `0x141c54c40` calls it at `0x141c54de3`, i.e. *after*
   the deferred-task drain and *before* `FUN_141c412f0`. Neither `0x141c54c40` nor `0x141c412f0`
   contains `ExecuteCommandLists`.
3. **The submit function is not reachable from either EndFrame.**
   `xref 141d56a60` → only calls from `FUN_141d56480` (`0x141d56679`, `0x141d566b6`,
   `0x141d567a8`). `xref 141d56480` → only vtable data refs (`0x1451f3590`, `0x159b35b20`),
   zero direct calls. So the D3D12 submission is entered through a virtual dispatch that is *not* in
   either EndFrame body.
4. Its only side effect is writing `node+0x08..+0x1c` (two float3 per node) in a singleton object
   that no submission code touches.

Conclusion: `0x141c56340` is **CPU-side per-frame transform math** that runs once per frame just
before the render engine's EndFrame pass. It is neither a flush, nor a submit, nor a matrix updater.

---

## 5. UNKNOWN (explicit)

* **UNKNOWN** — class name / identity of the `*DAT_1462bc698` singleton (vtable `0x1451fc7c8`,
  0x200 bytes). No strings reference it; only `PTR_FUN_1451fbff8` / `PTR_FUN_1451fc7c8`.
* **UNKNOWN** — the **consumer** of `node+0x08..+0x1c`. No xref evidence was found that reads those
  six floats; the "link/segment endpoint" reading is structural, not proven by a consumer.
* **UNKNOWN** — what **inserts** nodes into the `+0xb8` vector (i.e. the producer of the node list).
  Only the container and its owner (ctor/dtor `141d90530`/`141d90720`) are established.
* **UNKNOWN** — which code performs the **virtual dispatch** to `FUN_141d56480`
  (`CCommandManager12` execute). Only the vtable slot location (`0x1451f3590`) is known.
* **UNKNOWN** — quaternion convention: the code applies `conjugate(q)/|q|²`. Whether that is the
  *inverse* of the engine's stored rotation (i.e. `world = pos + R·local` after all) or a genuine
  inverse transform cannot be decided from this function alone.
* **UNKNOWN** — purposes of `FUN_141dca050`, `FUN_141d0f0f0`, `FUN_141efd4a0`, `FUN_141c55b80`,
  `FUN_141da57b0`, `FUN_1400c9fe0`: only call-position/guard evidence; they were not decompiled here.
* **UNKNOWN** — owners of the two data slots `0x145b01a98` / `0x145b01aa8` that also reference
  `0x141c56340` (undemarcated tables, `find` returns no symbol/data).
* **UNKNOWN** — whether `0x141c54c40`'s step 6 (`*DAT_1462bc670 + 8`) or step 8
  (`*plVar4 + 0x10`) is what eventually dispatches the command-manager execute; not proven.

## 6. Corrections to prior labels

* `0x141c56340` = **NOT** `CRenderInterface::FlushCommandLists`. The binary contains **no** string
  `FlushCommandLists` (strings scan for `CommandQueue12`, `ExecuteCommandLists`,
  `FlushCommandLists`, `SubmitCommandLists`, `CommandManager12` returned only
  `rd3d::CCommandQueue12::Create`, `rd3d::CCommandManager12::PreCreate`,
  `rd3d::CCommandManager12::Create` and the two `.cpp` paths). The label was a guess.
* The earlier "writes a 4x3 matrix to `piVar3[2..7]`" is **wrong**: 6 floats are written
  (two float3 world points), and `piVar3[0xa..0xf]` are inputs.
