# Anno 1800 RD3D — real GPU submission path (D3D12)

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

All addresses are image-base-relative VA in `Anno1800.exe` (Ghidra project `ghproj_passbind`).
Disassembly is authoritative where quoted (`disasm`), decompilation is quoted as `decomp`.

---

## 0. Correction to the task premise (important)

`ID3D12CommandQueue::ExecuteCommandLists` is **not** at `[queue+0x48]` in this binary. Every D3D12
interface call in this build is made **8 bytes higher** than the public `d3d12.h` layout:

| D3D12 method (documented offset) | offset used in Anno1800.exe | proof |
|---|---|---|
| `ID3D12Device::CreateCommandQueue` (0x38) | **0x40** | `FUN_141d43e70` (CCommandQueue12::Create) calls `[device+0x1f8]->vtbl[0x40]` with `{Type,Priority,Flags,NodeMask}` desc + `IID_ID3D12CommandQueue` (GUID at `0x1451f3c78` = `0ec870a6-5d7e-4c22-8cfc-5baae07616ed`) |
| `ID3D12Device::CreateCommandList` (0x58) | **0x60** | `FUN_141d43980` (CCommandList12::Create) calls `[device+0x1f8]->vtbl[0x60]` with `(1, listType, pAllocator, NULL, riid, ppList)` |
| `ID3D12CommandQueue::ExecuteCommandLists` (0x48) | **0x50** | `0x141d56cc1` — see §1 |
| `ID3D12CommandQueue::Signal` (0x68) | **0x70** | `0x141d56ce7` — see §1 |
| `ID3D12GraphicsCommandList::Close` (0x40) | **0x48** | `0x141d56bf6`, `0x141d563bf` |
| `ID3D12GraphicsCommandList::Reset` (0x48) | **0x50** | `0x141d56dce` |
| `ID3D12Fence::SetEventOnCompletion` (0x40) | **0x48** | `0x141d5645a` |
| `ID3D12Fence::GetCompletedValue` (0x38) | **0x40** | `FUN_141d56480` (`[queue+0x18]->vtbl[0x40]` result stored to `queue+0x20`) |

So the slot at `+0x50` **is** ExecuteCommandLists here; the shift is uniform across device, queue,
command list and fence. *Why* the vtable is shifted is UNKNOWN (evidence missing: no symbol/RTTI
for the interface; the shift is +8 for every one of the 8 methods above, which rules out a single
mis-attributed call).

---

## 1. The function that calls ExecuteCommandLists

### 1a. Batch path — `FUN_141d56a60` (0x141d56a60..0x141d56f8a)

The call is at **0x141d56cc1**:

```
141d56c7b: MOV R8,[0x146421ad8]      ; R8 = ppCommandLists = vector<ID3D12CommandList*>::begin
141d56c82: MOV RDX,[0x146421af8]     ; RDX = begin of a parallel "shadow" vector (used only for a size check)
141d56c89: MOV RCX,[RSI+0x8]         ; RCX = *(CCommandQueue12 + 0x8) = ID3D12CommandQueue*
141d56c92: MOV R10,[0x146421ae0]     ; R10 = vector end
141d56c99: MOV R9,R10 / SUB R9,R8 / SAR R9,3   ; R9 = count = (end-begin)/8
141d56ca8: MOV RAX,[0x146421b00] / SUB RAX,RDX / SAR RAX,3
141d56cb6: CMP R9,RAX / JNZ          ; only submit if shadow vector has the same length
141d56cbb: MOV RAX,[RCX]             ; queue vtable
141d56cbe: MOV EDX,R9D               ; arg2 = NumCommandLists
141d56cc1: CALL qword ptr [RAX+0x50] ; ExecuteCommandLists(count, array)   <-- SUBMIT
```

* **Array:** the transient global vector `DAT_146421ad8 .. DAT_146421ae0` (base pointer read at
  `0x141d56c7b`). Its elements are the **raw `ID3D12GraphicsCommandList*`** taken from each
  context's `ctx+0x1a8` (pushed at `FUN_141d56a60`, decomp: `lStackX_8 = plVar2[0x35]`, i.e.
  `*(ctx+0x1a8)`; `ctx+0x1a8` is the list pointer written by `CCommandList12::Create` — see §2).
* **Count:** number of *dirty* contexts of one queue type, i.e. `(DAT_146421ae0-DAT_146421ad8)/8`
  (`0x141d56c99`). A context is dirty when `*(int*)(ctx+0x1c0) != 0` (counter bumped by every
  state-setting context method, e.g. `FUN_141d39400`, `FUN_141d394b0`, `FUN_141d395a0`,
  `FUN_141d39600` all do `*(int*)(param_1+0x1c0) += 1`).
* Immediately after submitting it signals the queue fence (same function):

```
141d56ccb: MOV RCX,[RSI+0x8]                 ; queue
141d56cd4: MOV RAX,[RSI+0x30] / MOV [RSI+0x28],RAX   ; value = nextValue
141d56cdf: MOV R8,[RSI+0x28]                 ; arg3 = fence value
141d56ce3: MOV RDX,[RSI+0x18]                ; arg2 = ID3D12Fence*
141d56ce7: CALL qword ptr [RAX+0x70]         ; Signal(fence, value)
141d56cea: INC.LOCK qword ptr [RSI+0x30]     ; ++nextValue
```

### 1b. Single path — `FUN_141d56350` (0x141d56350..0x141d5647f)

`(**(*plVar3 + 0x50))(plVar3, 1, &lStackX_10)` — call site hit at **0x141d563f1** (`ff 50 50`),
`plVar3 = *(queueStruct+0x8)`, array = one-element stack slot holding `*(ctx+0x1a8)`.
So: `ExecuteCommandLists(1, &list)` for exactly one context, then `Signal` (`[queue+0x70]`,
`0x141d56450` area) and, when the caller's flag is set, `SetEventOnCompletion(fence,value,handle)`
at **0x141d5645a** followed by `WaitForSingleObject(handle, INFINITE)` (`(*DAT_144ec9448)(lVar2,0xffffffff)`).

### 1c. Who drives it — `FUN_141d56480` (0x141d56480..0x141d56a53) = "flush all queues"

`FUN_141d56a60` has exactly one caller, `FUN_141d56480` (3 call sites: `0x141d56679`,
`0x141d566b6`, `0x141d567a8`). `FUN_141d56480` is itself referenced only from a function-pointer
table at `0x1451f3590` (entry `+0x20` of the table at `0x1451f3570`, whose `+0x08` entry is the
context factory `FUN_141d56230` and whose `+0x18` entry is `FUN_141d56350`) — i.e. it is reached
virtually; no direct call xref exists.

---

## 2. One command list per context, not a global pool

`CCommandList12` is an **inline sub-object of the command context**, at `ctx+0x1a0`:

* `FUN_141d43980` (CCommandList12::Create) writes `*(int*)this = type` (so `ctx+0x1a0`),
  `this[+0x8] = ID3D12GraphicsCommandList*` (`ctx+0x1a8`), then QueryInterface results into
  `this[+0x10]`/`this[+0x18]` (`ctx+0x1b0`/`ctx+0x1b8`).
* The context's init (`FUN_141d38e70`, body 0x141d38e70..0x141d38fa8, vtable slot `+0x08` of the
  context class) calls `FUN_141d43980(param_1 + 0x1a0, param_3 /*list type*/, lVar5 /*allocator*/)`
  — decomp of `FUN_141d38e70`: `cVar4 = FUN_141d43980(param_1 + 0x1a0,param_3,lVar5);`.
  It also stores the allocator at `ctx+0x1c8` and the queue by type from `device+0xb8`.
* The context class vtable is `0x1451f3d10` (written by the ctor `FUN_141d388d0` at
  `0x141d388d0`: `*param_1 = &PTR_FUN_1451f3d10`); object size is `0x9508`
  (`FUN_141d56230` = `FUN_1443d5968(0x9508)` + `FUN_141d388d0`).
* Therefore **1 context = 1 command list, created once at context init and reused**. There is no
  preallocated global list array: the submit array (`DAT_146421ad8`) is a *transient* vector built
  per submit from `*(ctx+0x1a8)`.

**The 18 lists.** 18 `CCommandList12::Create` calls (runtime log) ⇒ 18 context inits ⇒ **18 command
context objects**, because init creates exactly one list and init has no other caller than the
context's `+0x08` vtable slot. The 6 objects at `DAT_1462d7748+0x330` are iterated as a separate
vector in Begin/EndFrame:
* `FUN_141c40ce0` (CRenderEngine::BeginFrame, log string `rd3d::CRenderEngine::BeginFrame`,
  RenderEngine.cpp:0x682): `for (puVar10 = *(lVar7+0x330); puVar10 != *(lVar7+0x338); ++puVar10)
  (**(*puVar10+0x28))();`
* `FUN_141c412f0` (EndFrame): `for (puVar19 = *(lVar11+0x330); puVar19 != *(lVar11+0x338); ++puVar19)
  (**(*puVar19+0x30))();`

So 6 ≠ 18: the 6 pass contexts are a subset/consumer of the 18 contexts. The 6×3 split is
**not** proven (see UNKNOWN). What *is* proven and argues against a naive "6 lists, one per
frame-in-flight rotation": lists are never re-created per frame — after submit each list is
**Reset and reused** (`0x141d56dce`, `0x141d56dd1`).

---

## 3. Where lists are Closed and Reset (reuse)

`FUN_141d56a60` (batch path), per context, before submit:

```
141d56bcx: MOV RCX,[RBX+0x1a8]      ; ctx->ID3D12GraphicsCommandList
141d56bf6: CALL qword ptr [RAX+0x48] ; Close()            <-- ff 50 48 hit
```

`FUN_141d56350` (single path): same `Close()` at **0x141d563bf**.

Reset/reuse, `FUN_141d56a60`, after submit:

```
141d56d84..141d56db5: allocator = FUN_141d38570(pool[ctxIndex*4+type], pool+0x10); ctx+0x1c8 = allocator
141d56dbc: MOV RCX,[RBX+0x1a8]       ; list
141d56dc8: MOV RAX,[RCX]
141d56dcb: XOR R8D,R8D               ; arg3 = NULL (pInitialState)
141d56dce: CALL qword ptr [RAX+0x50] ; Reset(pAllocator, NULL)   <-- list reused
141d56dd1: MOV dword ptr [RBX+0x1c0],R13D   ; dirty counter = 0
```

Command allocators come from per-(context,type) pools at `device+0x100 + (type + ctxIndex*4)*8`
(`0x141d56d5c`–`0x141d56d6b`) and from the two allocator pools `device+0x558` (type 2/compute)
and `device+0x590` (other) at `0x141d56d34`–`0x141d56d4d` — matching the established
`device+0x558 / device+0x590` pools.

Context-state reset for a new recording: `FUN_141d392c0` (context vtable `+0x38`) clears the
context's recorded-state vectors and sets `ctx+0x2a8 = 0`.

---

## 4. Submission order

Determined in `FUN_141d56480` (disassembly + decomp):

1. Iterate the device's context vector in **vector order**: `0x141d565ea MOV R14,[RDI+0xe8]`
   (begin) / `0x141d565db MOV R8,[RDI+0xf0]` (end), loop head `0x141d56610 MOV RBP,[R14]`.
2. For each context, append it to the batch of its queue type: `DAT_146421a70 + type*0x18`
   (4 vectors of 0x18 bytes; constructed at `0x141d565af`–`0x141d565c5`,
   `FUN_1443d612c(&DAT_146421a70,0x18,4,...)`, `MOV EBP,0x4`).
3. If the context has a dependency (ctx+0x188..+0x190) of a **different** queue type
   (`0x141d56626`/`0x141d56650`/`0x141d56654 CMP R12D,ECX`), flush the dependency type's batch
   (`0x141d56679`), flush the current type's batch (`0x141d566b6`), then make the current queue
   **wait** on the dependency queue's fence:
   `0x141d566da MOV RCX,[RDI+0xb8]` (queue array), `0x141d566f5 MOV RDX,[RDX+0x18]` (dependency
   fence), then `(**(code **)(*plVar5 + 0x78))(plVar5,lVar8,uVar6)` (decomp) = `Wait(fence,value)`.
4. After the loop, flush the remaining batches in **queue-type order 0..3**
   (decomp: `puVar14 = &DAT_1451f4150; lVar13 = 4; do { if (batch non-empty) FUN_141d56a60(device,
   *puVar14, batch); ... } while (--lVar13)`).
5. Finally read `GetCompletedValue` for every queue: `[queue+0x18]->vtbl[0x40]`, stored to
   `queue+0x20` (decomp `FUN_141d56480` tail).

**Answer:** the order is a *fixed, deterministic* order = the order of the device's context vector
(device+0xe8), grouped per queue type and split only where a cross-queue dependency forces a
partial flush + `Wait`. It is **not** completion order. Within one `ExecuteCommandLists` call the
lists appear in exactly that vector order (`0x141d56c7b`–`0x141d56cc1`).

Caveat: how the device context vector is *populated* (single-threaded push in pass order, or
multi-threaded append from the 4 job threads of `FUN_141c41f80`) is not established — see UNKNOWN.

---

## 5. Does CCommandQueue12 have a Submit/Execute method?

**No.** `CCommandQueue12` is a plain struct with **no vtable**: `FUN_141d43e70` writes
`*(int*)this = type` (+0x0), the `ID3D12CommandQueue*` at +0x8, and initializes the fence
sub-object at +0x10 via `FUN_141d44390(this+0x10, type)`; the `ID3D12Fence*` lives at
`queue+0x18`, the signal counter at `queue+0x28`/`queue+0x30`, the event pool at `queue+0x38`
(all read at `0x141d56ce3`, `0x141d56cd4`, `0x141d566f5`, `0x141d5645a`).

Submission is done by free functions on the **device**:
* `FUN_141d56a60` — the actual `ExecuteCommandLists` (batch), §1a.
* `FUN_141d56350` — submit one context (Close + `ExecuteCommandLists(1,&l)` + Signal [+ optional
  SetEventOnCompletion/Wait]), §1b.
* `FUN_141d56480` — flush all 4 queue-type batches + cross-queue `Wait`s, §4.

`FUN_141d56a60` in one line: *"for every dirty context of queue type N: `Close()` its list and push
`ctx+0x1a8`; then `ExecuteCommandLists(count, vector.data())` on `queue[N].+0x8`, `Signal` the fence,
then `Reset` each list with its allocator and clear its dirty counter."*

---

## UNKNOWN (and what evidence is missing)

1. **Exact split of the 18 command lists (e.g. 6 pass contexts × 3).** Missing: the site that
   creates the command contexts. They are only created through the vtable slot `+0x08` of the
   object whose vtable is `0x1451f3570` (factory `FUN_141d56230`); that factory has **no code
   xrefs** (`xref 141d56230` → only the data entry `0x1451f3578`), and `0x141d56230` is the
   only allocator of the `0x9508` context object (a byte scan for `08950000` → 6 hits, only
   `FUN_141d56230` is an allocator). Without the creation loop the per-frame rotation cannot be
   confirmed or refuted. What is proven: 1 list per context, lists are Reset+reused, and 18 list
   creations ⇒ 18 context inits.
2. **Why the D3D12 vtables in this binary are offset by +8** relative to `d3d12.h` (§0). Missing:
   RTTI/symbols for the interface; the uniform +8 across device/queue/list/fence plus the exact
   argument signatures is the only evidence.
3. **How the device context vector (device+0xe8..+0xf0) is filled**, i.e. whether the submit order
   can differ between runs when the 4 job threads of `FUN_141c41f80` begin contexts concurrently.
   Missing: the push_back site for that vector.
4. **The top-level caller of `FUN_141d56480`.** It is reachable only through the function table at
   `0x1451f3570` slot `+0x20`; no direct call xref exists, and a byte scan for
   `mov rax,[rax]; call [rax+0x20]` (`488b00ff5020`) found only 5 hits, none in the rd3d range.
5. **Identity of the 6 objects at `DAT_1462d7748+0x330`.** They are called with vtable slots `+0x28`
   (BeginFrame) and `+0x30` (EndFrame) at `0x141c40ce0` / `0x141c412f0`, but their vtable address
   was not recovered, so it is not proven whether they are the `0x9508` command contexts or a
   separate pass-context class. (Note: slots `+0x28`/`+0x30` of the `0x1451f3d10` context vtable
   point at `0x141d392a0`/`0x141d392b0`, which Ghidra does not model as functions — possibly
   3-byte stubs/thunks; not disassembled, so this remains unproven either way.)
