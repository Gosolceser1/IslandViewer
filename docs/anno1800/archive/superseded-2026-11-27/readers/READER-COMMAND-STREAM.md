# READER-COMMAND-STREAM — the per-thread command queue, its class, and its drain

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: investigation closed for the island load path. Everything below is marked
**PROVEN** (an address plus the instruction that proves it), **INFERRED** (a reading of
proven instructions, no branch observed) or **UNKNOWN** (searches listed).

Project used: `ghproj_cmdstream` (private copy of `ghproj_anim`), `info` verdict **OK**,
5,446/5,446 corpus functions match their recorded size, image base `0x140000000`.

---

## 0. Answers in one block

| question | answer | confidence |
|---|---|---|
| class of the per-thread command objects | **`rd3d::CMessageQueue`** (source `RenderEngine/Common/MessageQueue.cpp`) | PROVEN |
| its vtable | **`0x1451f1a60`**, 11 slots, object size **`0x88`** | PROVEN |
| create method | **`FUN_141c36140`** (`*obj = &PTR_LAB_1451f1a60`), allocated by `FUN_1443d5968(0x88)` in `FUN_141c43ef0` | PROVEN |
| begin / append / submit | slots `0x30 / 0x38 / 0x40` = `0x141c36620 / 0x141c36680 / 0x141c366e0` | PROVEN |
| drain site | **`FUN_141c45f30`** (loop) → **`FUN_141c46150`** (jump table `0x141c53648`, opcodes `0..0x152`) → `rd3d::CRenderInterface::Process*` | PROVEN |
| does the item submit to D3D12? | **No.** `submit` rewrites one header word in a plain memory buffer. The frame thread (slot 0) walks the buffer and calls the handlers; the island loader posted from slot 9. | PROVEN |
| `0x81` payload | **3 × u32**: `WorldSizeX`, `WorldSizeY`, `sessionObjectId` (not 5) | PROVEN |
| drain order | **FIFO inside one queue** (byte cursor from 0); queues are indexed by *thread slot*, not by insertion order | PROVEN |

Two of the "established facts" in `AGENTS.md` are **wrong for this path** and are corrected in
§7: the `0x68`-byte pool `FUN_141d2c9c0` is not the command-object pool, and the `0x81`
payload is 3 words, not 5.

---

## 1. The manager: `DAT_1462d6d58` is a `rd3d::CRenderInterface`

### 1.1 Construction

```
0x140728d40 — get-or-create:
  0x140728d48  uVar1 = FUN_1443d5968(0x1e8)          ; manager is 0x1e8 bytes
  0x140728d60  CALL 0x141c434e0                      ; ctor
  0x140728d66  MOV [0x1462d6d58], rax                ; the only non-null write to the global
```

`FUN_141c434e0` is the constructor. It stamps two tables and names a lock:

```
0x141c434e0+…  *param_1 = &PTR_FUN_1451f1868        ; primary vtable
               param_1[6] = &PTR_FUN_1451f0c38      ; secondary vtable at +0x30
               FUN_1443f16a0(lock, 0x11, "CRenderInterface")   ; lock name
               DAT_1462d7730 = param_1              ; second global alias, same object
```

`DAT_1462d7730` and `DAT_1462d6d58` are the same pointer (ctor sets the first, the getter sets
the second). `FUN_141c44be0` is called with `DAT_1462d7730`, `FUN_141c44880` with
`DAT_1462d6d58`; both refer to one object.

The class is `rd3d::CRenderInterface`: every opcode handler in §4 is a function whose own log
string is `rd3d::CRenderInterface::Process*`, and each of them is entered with `RCX` = this
manager (see `0x141c4b671  MOV RCX,RDI` then `0x141c4b674  CALL 0x141c63620`). `FUN_141c43a10` additionally names a
`CUniqueIDManager` for `manager+0x50` (§7.1). **PROVEN** for "this is the object the Process*
methods run on"; the class label itself rests on those log strings plus the `CRenderInterface`
lock name.

### 1.2 Field map (only fields this document uses)

| off | type | meaning | evidence |
|---|---|---|---|
| `+0x00` | vtable | `PTR_FUN_1451f1868` | `0x141c434e0` store |
| `+0x30` | vtable | `PTR_FUN_1451f0c38` (secondary base) | `0x141c434e0` store |
| `+0x50` | ptr | `CUniqueIDManager` (0xa8 bytes) | `FUN_141c43a10`: `FUN_1400960e0(FUN_1443d5968(0xa8),1)` |
| `+0x70/+0x78/+0x80` | vector | **per-thread queue pointers** (write side) | `FUN_141c43ef0` stores `array[tid]`; `FUN_141c44880` swaps it |
| `+0x88/+0x90/+0x98` | vector | per-thread queue pointers (read side) | `FUN_141c44880` swaps it with `+0x70` |
| `+0xa0` | u32 | index currently being drained | `FUN_141c45f30` |
| `+0xa8` | ptr | queue currently being drained | `FUN_141c45f30` |
| `+0xb0/+0xb8/+0xc0` | vector<u32> | per-thread "processed" counters | `FUN_141c45f30` `param_4!=0` → `++`; `FUN_141c44be0` gates on `== 0` |
| `+0xc8/+0xe0/+0xf8` | vectors | three rotating queue buffers | `FUN_141c44880` 3-way rotation |
| `+0x110/+0x128` | vectors | queue pair drained with the *other* reader (`FUN_141c53ba0`) | `FUN_141c44880`, `FUN_141c44be0` |
| `+0x150/+0x158` | ptr | two 0xb0-byte "note" queues, swapped every tick | `FUN_141c43a10`, `FUN_141c44be0` |
| `+0x178/+0x180` | vector | render-session object table | `FUN_141c63620`, `FUN_141c63f10` |
| `+0x190` | bytes | per-object type byte (`0x1f` = kind, `0x20` = dead) | `FUN_141c63620` |
| `+0x1d2/+0x1d3` | byte | two LOCK-held flags | `FUN_141c44880`, `FUN_141c44be0` |

---

## 2. The queue object: `rd3d::CMessageQueue`, 0x88 bytes

### 2.1 Creation (one object per thread slot, seven per slot)

`FUN_141c43ef0(manager, slot, flag, arg)`:

```
0x141c43ef0+…  plVar1 = manager + 0x70
               … grow all seven vectors to slot+1 …
               if (flag == 0) {
                 uVar10 = FUN_1443d5968(0x88);
                 uVar7  = FUN_141c36140(uVar10, 1, arg);     ; construct
                 (*(manager+0x70))[slot] = uVar7;
                 … same for +0x88, +0xc8, +0xe0, +0xf8, +0x110, +0x128 …
               }
```

So the object at `*(*(DAT_1462d6d58+0x70) + tid*8)` is a **`0x88`-byte `rd3d::CMessageQueue`**,
not a 0x68-byte pool item. `FUN_141c36140` is the constructor:

```
0x141c36140+…  *param_1 = &PTR_LAB_1451f1a60        ; <-- the derived table
               *(u32*)(param_1+0x08) = 0
               param_1[2] = 0                         ; +0x10 buffer
               param_1[3] = 0                         ; +0x18 usable capacity
               param_1[4] = 0                         ; +0x20 cursor
               *(u32*)(param_1+0x28) = 0xffffffff
               *(u32*)(param_1+0x38) = 0xffffffff
               param_1[8] = FUN_1443d5968(0x88)       ; +0x40 sub-buffer
               FUN_14005a190(param_1+9, param_3)      ; +0x48
```

The destructor `FUN_141c36230` frees `param_1[2]` (+0x10) and `param_1[8]` with size `0x88` —
the 0x88 size is confirmed on the free side too.

### 2.2 The class name

Slot 5 of `0x1451f1a60` is `0x141c363d0`, whose own log string is
`"rd3d::CMessageQueue::Resize"` (function `0x141c363d0`, log-string store at corpus
`named.c:296034`) with source
`D:\Projects\Anno7\Source\Components\RenderEngine\Common\MessageQueue.cpp`
(`named.c:296032`). The only two functions that stamp `0x1451f1a60` are the constructor
`0x141c36140` (xrefs `0x141c3615c`, `0x141c36163`) and `0x141c36230` (same class, teardown).
**PROVEN** (a class could derive from it, but nothing else stamps this table).

### 2.3 Vtable `0x1451f1a60`

| slot | offset | target | meaning |
|---|---|---|---|
| 0 | `0x00` | `0x141c361f0` (thunk) | — |
| 1 | `0x08` | `0x141c36120` | **reset**: `+0x28=-1, +0x08=0, +0x20=0, +0x30=0, +0x38=-1` |
| 2 | `0x10` | `0x141c362b0` | free buffer + sub-buffer, call slot 1 |
| 3 | `0x18` | `0x141c36300` | append another queue's payload, `+=` its record count |
| 4 | `0x20` | `0x141c36360` | append raw bytes, `+=` explicit record count |
| 5 | `0x28` | `0x141c363d0` | **`rd3d::CMessageQueue::Resize(size)`** |
| 6 | `0x30` | `0x141c36620` | **`begin(opcode)`** |
| 7 | `0x38` | `0x141c36680` | **`append(size, data)`** |
| 8 | `0x40` | `0x141c366e0` | **`submit(flag)`** — finalises the header, does not execute |
| 9 | `0x48` | `0x141c36720` | **`next(&opcode)`** — dequeue one record |
| 10 | `0x50` | `0x141c367a0` | **`next_arg(&len, &ptr)`** — read one length-prefixed argument |

Slot 11 (`0x1451f1ab8`) is `0x145667930`, not a code pointer, so the table ends at slot 10.

The same vtable is identified in the RTTI table as `. ?AVZED` (locator `0x1456678b8`, type
descriptor `0x1460e12f0`, **11 slots**) — see `../engine/engine-vtables.tsv` and
`../engine/ENGINE-VTABLE-NAMES.md`. The class code `ZED` is the binary's own name for
`rd3d::CMessageQueue`.

### 2.4 Object layout (verified against the instructions that touch each field)

| off | type | meaning | instruction |
|---|---|---|---|
| `+0x00` | vtable | `0x1451f1a60` | `0x141c3615c` |
| `+0x08` | u32 | record count | `0x141c36620+` `count++`; `0x141c36720` `count--` |
| `+0x10` | ptr | byte buffer | `0x141c36620` `MOV R10,[RCX+0x10]` |
| `+0x18` | u32 | **usable capacity** (high-water of the requested size) | `0x141c3662a CMP [RCX+0x18],8`; `0x141c3669f CMP EDX,[RCX+0x18]`; `0x141c363d0` ends with `[0x18] = requested` |
| `+0x1c` | u32 | **allocated capacity** (`max(0x1000, 1.25 × requested)`) | `0x141c363d0` `if (requested <= [0x1c]) return` / `[0x1c] = iVar3` |
| `+0x20` | u32 | write cursor | `0x141c36620` `cursor += 8` |
| `+0x24` | u32 | start of current record | `0x141c36620` `[0x24] = [0x20]` before writing |
| `+0x28` / `+0x38` | u32 | `0xffffffff` sentinels | ctor / reset |
| `+0x2c` | u8 | ctor flag (`param_2`) | `0x141c36140` LOCK store |
| `+0x40` | ptr | 0x88-byte sub-buffer, `*sub = 0` | ctor, dtor |
| `+0x48` | — | result of `FUN_14005a190` | ctor |

---

## 3. Wire format

### 3.1 `begin(opcode)` — `0x141c36620` (full disassembly)

```
141c3662a  CMP dword ptr [RCX+0x18],0x8     ; usable capacity < 8 ?
141c3663d  CALL qword ptr [RAX+0x28]        ;   Resize(8)
141c36640  MOV EDX,[RBX+0x20]               ; cursor
141c36649  ADD EDX,0x8
141c3664c  CALL qword ptr [R8+0x28]         ; Resize(cursor + 8)
141c36650  MOV R8D,[RBX+0x20]               ; cursor
141c3665d  MOV [RBX+0x24],R8D               ; recordStart = cursor
141c36661  MOV [R8+RCX],RDI                 ; *(u64*)(buf + cursor) = opcode
141c36665  ADD dword ptr [RBX+0x20],0x8     ; cursor += 8
141c36669  INC dword ptr [RBX+0x8]          ; count  += 1
```

### 3.2 `append(size, data)` — `0x141c36680`

```
           MOV [buf+cursor], (u32)size    ; 4-byte length prefix
           cursor += 4
           memcpy(buf+cursor, data, size)
           cursor += size
```

### 3.3 `submit(flag)` — `0x141c366e0` (full disassembly, 12 instructions)

```
141c366e0  MOV R9D,[RCX+0x24]             ; recordStart
141c366e4  MOV R11,0x4000000000000000
141c366ee  MOV R10,[RCX+0x10]             ; buffer
141c366f2  MOV ECX,[RCX+0x20]             ; cursor
141c366f5  MOV R8,[R10+R9]
141c366f9  OR  R8,R11
141c366fc  TEST DL,DL                     ; flag
141c366fe  CMOVZ R8,[R10+R9]
141c36703  SUB ECX,R9D
141c36706  SHL RCX,0x9                    ; (cursor-recordStart) << 9
141c3670a  OR  R8,RCX
141c3670d  MOV [R10+R9],R8
141c36711  RET
```

So the first u64 of every record is

```
 bits  0..8   opcode            (header & 0x1ff)
 bits  9..61  record length in bytes, including the 8-byte header  (header >> 9)
 bit   62     "consume on dequeue"  — set when submit's argument is non-zero
 bit   63     "already consumed"    — set by the reader, never by submit
```

`submit` performs **no call, no D3D12 command-list write and no dispatch**. It only rewrites
the header word. **PROVEN** by the instruction list above.

### 3.4 `next(&opcode)` — `0x141c36720`

```
141c36720+…  [0x24] = [0x20]                 ; recordStart = cursor
             uVar1  = *(u64*)(buf + cursor)
             *param_2 = uVar1 & 0x1ff        ; opcode
             cursor += 8
             count  -= 1
             if (uVar1 bit63 == 0) {         ; not consumed yet
                if (uVar1 bit62) header |= bit63     ; mark consumed
                return 1                     ; caller now reads the args
             }
             cursor = recordStart + (uVar1 >> 9)     ; skip consumed record
             loop while count != 0
             return 0
```

Consequence: a record written with `submit(0)` is replayed on a later pass over the same
buffer; a record written with `submit(1)` is returned once and then skipped. **PROVEN**
mechanically; *why* the engine wants replayable records is **INFERRED** (persistent state vs.
one-shot events) and not established here.

### 3.5 `next_arg(&len, &ptr)` — `0x141c367a0`

```
             *param_2 = *(u32*)(buf+cursor)   ; length
             cursor += 4
             *param_3 = buf+cursor            ; payload
             cursor += *param_2
```

---

## 4. The drain

### 4.1 The loop — `FUN_141c45f30`

```
0x141c45f30  save  {index, queue, aux} = {+0xa0, +0xa8, +0x140}
             +0xa8 = param_2                       ; queue to drain
             +0xa0 = param_3                       ; slot
             +0x140 = (+0x110)[slot]
             if (param_2) {
               *(param_2+0x20) = 0                 ; cursor = 0
               if (param_2 == *(longlong **)(manager+0x158)) {  ; the 0xb0-byte "note" queue
                  … FUN_141c36aa0 (its own reader) … FUN_141c46150 …
               } else {
                  cVar8 = (**(code **)(*queue + 0x48))(queue, &opcode);   ; next()
                  while (cVar8) {
                     FUN_141c46150(manager, opcode);                       ; dispatch
                     cVar8 = (**(code **)(*queue + 0x48))(queue, &opcode);
                  }
               }
               *(queue+0x08) = savedCount          ; restore count
             }
             restore {index, queue, aux}
             if (param_4) ++(+0xb0)[slot]
```

The call `0x141c45f30` is made from exactly five call sites in three functions:

| caller | slot source | evidence |
|---|---|---|
| `FUN_141c44be0` (tick) | `(+0xf8)[i]` for every i | `0x141c44daf` |
| `FUN_141c44be0` (tick) | `+0x158` | `0x141c44e13` |
| `FUN_141c44be0` (tick) | `(+0x88)[0]` (or `+0x170`) | `0x141c44eeb` |
| `FUN_141c57bc0` (flush-one) | `(+0xf8)[i]`, then `(+0x88)[i]` | `0x141c57c5d`, `0x141c57c73` |
| `FUN_141c5c530` (flush-one, no post) | `(+0xf8)[i]`, then `(+0x88)[i]` | `0x141c5c57f`, `0x141c5c595` |

The queue class itself does not know what its records mean: slot `0x48` only returns the opcode.
The **caller** picks the dispatcher. `FUN_141c45f30` uses `FUN_141c46150` (table
`0x141c53648`); the `(+0x110)/(+0x128)` channel in `FUN_141c44880` uses the same reader but
dispatches through `FUN_141c53ba0` (3663 bytes, a different switch). **PROVEN** by the two call
sites (`0x141c46070`/`0x141c460da` vs. `0x141c44880`'s inline loop).

### 4.2 The dispatcher — `FUN_141c46150`

```
141c4616f  CMP EDX,0x152
141c46175  JA  0x141c53638              ; out of range -> return false
141c4617b  MOV EAX,EDX
141c4617d  LEA RCX,[0x140000000]
141c46184  MOV EDX,[RCX + RAX*4 + 0x1c53648]
141c4618b  ADD RDX,RCX
141c4618e  JMP RDX
```

Table base **`0x141c53648`**, one 4-byte RVA per opcode, **0x153 entries (opcodes 0..0x152)**.
Each case body is inside the same function (`0x141c46150..0x141c53647`, ~0xD000 bytes, too
large for the decompiler — use `DisassembleCommand`). Every case follows one shape:

```
XOR EBX,EBX
MOV [RBP+out], EBX
MOV RCX,[RDI+0xa8]          ; the queue being drained
TEST RCX,RCX
JZ  skip
CALL qword ptr [RAX+0x50]   ; next_arg -> pointer to the u32
skip:
… repeat once per payload word …
MOV RCX,RDI                 ; this = manager
CALL <handler>
MOV AL,1
RET
```

### 4.3 Verified opcode → handler table

| opcode | case body | handler | poster (same function used as the null-queue fallback) |
|---|---|---|---|
| `0x00` | `0x141c46190` | `FUN_141c5c530(manager, slot)` — drains `+0x88[slot]`/`+0xf8[slot]` | `FUN_141c57bc0` (fallback branch: `0x141c57c5d`, `0x141c57c73`) |
| `0x76` | `0x141c4ae50` | `FUN_141c626a0` (regrow/`CutTree` deferred op) | `rdgs::CRegrowManager::CutTree` `0x1408d59c0` → `FUN_141c626a0` (`named.c:73702`) |
| `0x81` | `0x141c4b5cb` | **`rd3d::CRenderInterface::ProcessSessionCreateTerrain` `0x141c63620`** | `FUN_140288620` |
| `0x85` | `0x141c4b8c3` | `FUN_141c63f10` (mark session object `+0x110 = 1`) | `thunk_FUN_14f8ed6a0` / `0x141c5a060` |
| `0xf9` | `0x141c4fb2a` | `FUN_141c67ff0` | `FUN_141c5ae40` |
| `0xfa` | `0x141c4fbaf` | `FUN_141c68080` | `FUN_141c5aef0` |
| `0xfb` | `0x141c4fc6c` | `FUN_141c68140` | `FUN_141c5afd0` |
| `0x103` | `0x141c4ffdf` | `FUN_141c684a0` | — (poster has no fallback) |

The right-hand column is the structural proof that the model is complete: **for every poster
whose null-queue fallback is visible, the fallback function is byte-for-byte the opcode's
dispatch target**. The deferred path is not a different operation — it is the same call, moved
to the thread that drains the queue.

For `0x85` the producer is now decoded end to end: `FUN_1411762d0` -> thunk `0x141c5a060`
(`E9 3B 36 C9 0D`, i.e. `jmp 0x14f8ed6a0`) -> `begin(0x85)`, `append(4, payload)`, `submit(1)`.
The payload is one `u32`, a **session-object index** (`session+0x10`, or `0` when the session
state at `+0x20` is `7`). The null-queue fallback `FUN_141c63f10` treats `0xffffffff` as the
default object at `*(0x1462bc740 + 0x10)`, otherwise indexes the render-session table at
`manager+0x178` (accepting a flag byte at `+0x190` with bit `0x20` clear and low five bits `0xc`),
then writes `object+0x110 = 1`.

For `0x83` the poster is `FUN_14f8ebe50` (via thunk `0x141c59f70`), and it **obfuscates** the
opcode and the append sizes in code:

```
*(u32*)0x1526a9ffe ^ 0x140b48a7 = 0x83   // SESSION_LOAD_ISLAND
*(u32*)0x1526aa002 ^ 0x648d4820 = 0x04
*(u32*)0x1526aa006 ^ 0x485d0820 = 0x04
```

Payload: document id (`u32`), the document path (UTF-16, length `2n+4`), 8 bytes, 4 bytes, 4 bytes.
The null-queue fallback is `FUN_141c63b60`.

The `0x81` case body in full:

```
141c4b5cb  XOR EBX,EBX
141c4b5cd  MOV [RBP+0x4f8],EBX            ; arg1 (u32, zero-init)
141c4b5d3  MOV RCX,[RDI+0xa8]             ; queue
141c4b5e6  MOV RAX,[RCX]
141c4b5f7  CALL [RAX+0x50]                ; next_arg(&0x4f8, &0x1698)
141c4b601  MOV [RBP+0x4fc],EBX            ; arg2
141c4b624  CALL [RAX+0x50]                ; next_arg(&0x4fc, &0x1690)
141c4b62e  MOV [RBP+0x500],EBX            ; arg3
141c4b651  CALL [RAX+0x50]                ; next_arg(&0x500, &0x1688)
141c4b654  MOV RAX,[RBP+0x1688]
141c4b65b  MOV R9D,[RAX]                  ; 3rd payload word
141c4b65e  MOV RAX,[RBP+0x1690]
141c4b665  MOV R8D,[RAX]                  ; 2nd payload word
141c4b668  MOV RAX,[RBP+0x1698]
141c4b66f  MOV EDX,[RAX]                  ; 1st payload word
141c4b671  MOV RCX,RDI                    ; this = CRenderInterface
141c4b674  CALL 0x141c63620               ; ProcessSessionCreateTerrain(this,a,b,c)
141c4b679  MOV AL,1
141c4b688  RET
```

`0x141c63620` then looks up `(+0x178)[c]`, rejects it unless `(+0x190)[c] & 0x1f == 0xc`
(a render-session object), and calls `FUN_141dbe800(session, a, b)`.

### 4.4 Is there a D3D12 submit anywhere on this path?

**No.** `submit` contains no call at all; `begin` and `append` only call `Resize` and `memcpy`:

- `0x141c366e0` `submit` — 12 instructions, ends in `RET`, no `CALL` (full listing in §3.3).
- `0x141c36620` `begin` — only calls slot `0x28` (`Resize`) and writes memory.
- `0x141c36680` `append` — only calls slot `0x28` and `memcpy` (`0x1443d82b0`).

The bytes are consumed later by whichever thread runs `FUN_141c44be0` (the render tick), which
calls the `rd3d::CRenderInterface::Process*` handlers. Nothing in the queue class references
`ID3D12GraphicsCommandList`. The D3D12 command lists are built inside those handlers, not by the
queue.

### 4.5 Which queue the island loader writes to, and when it is drained

1. **Slot number.** `FUN_140288620` picks the queue with
   `uVar3 = FUN_1402a84a0(sessionContext, 5)` and reads `(*(manager+0x70))[uVar3]`
   (`0x14028867b  CALL 0x1402a84a0`). `FUN_1402a84a0` maps the session context to a thread slot:

   ```
   if (ctx+0x20 == 7) return 7;
   if (ctx+0x20 == 2 && ctx+0x28) return (*(ctx+0x28)+0x4c == 4) ? 9 : 8;
   … else 5 / 6 from ctx+0x524 / ctx+0x526 …
   ```

   `+0x4c` is the session state; state `4` is the "create session" state (`FUN_14072c710`
   case 4). So during island load the slot is **9**. **PROVEN** for the mapping; the
   state-number-to-name reading is INFERRED.

2. **Commit (swap write buffer → read buffer).** `FUN_141c44880(manager, slot)`:

   ```
   1400…  swap (+0x70)[slot] <-> (+0x88)[slot] ; then slot1(reset) on the new (+0x70)[slot]
          swap (+0xc8)[slot] <-> (+0xf8)[slot]
          swap (+0xe0)[slot] <-> (+0xf8)[slot] ; then slot1(reset) on (+0xc8)[slot]
          swap (+0x110)[slot] <-> (+0x128)[slot]; then slot1(reset) on (+0x110)[slot]
          drain (+0x128)[slot] with FUN_141c53ba0
   ```

   The loader calls it with slot 9: `FUN_141c44880(DAT_1462d6d58,9)` at `0x14072c8ee` and
   `0x14072c90e` (`FUN_14072c710`, cases 5 and 8). **PROVEN.**

3. **Flush request.** The render frame posts opcode `0` for slot 9 into the render thread's own
   inbox: `FUN_1400e8640` `0x1400e8906 MOV R8D,0x9` / `0x1400e890c CALL 0x141c57bc0`. That
   function writes to `(*(manager+0x70))[0]`:

   ```
   141c57bc0  plVar1 = **(longlong **)(param_1 + 0x70);      ; queue[0]
              if (plVar1) { begin(0); append(4,&slot); submit(0); return; }
              else { drain (+0xf8)[slot] then (+0x88)[slot] }  ; synchronous fallback
   ```

4. **Frame order** — `FUN_1400e83b0`:

   ```
   0x1400e8506  MOV EDX,0x1                     ; slot 1
   0x1400e8512  CALL 0x141c44880                ; commit slot 1
   0x1400e851d  CALL 0x1400e8640                ; post this frame's commands + flush markers
   0x1400e8522  XOR EDX,EDX                     ; slot 0
   0x1400e8527  CALL 0x141c44880                ; commit slot 0 (swap +0x70[0] <-> +0x88[0])
   0x1400e8562  CALL 0x141c44be0                ; tick: drains (+0xf8)[i], +0x158, (+0x88)[0]
   ```

   So the sequence for one island-load frame is

   ```
   post 0x81/0x85 into (+0x70)[9]
   commit  FUN_141c44880(manager,9)      -> commands land in (+0x88)[9]
   frame   FUN_141c44880(manager,0)      -> (+0x70)[0] -> (+0x88)[0]
           FUN_141c44be0                 -> drains (+0x88)[0]
              -> opcode 0, payload 9
              -> FUN_141c5c530(manager,9)
                 -> FUN_141c45f30(manager, (+0xf8)[9], 9, 0)
                 -> FUN_141c45f30(manager, (+0x88)[9], 9, 1)   <-- the island commands
                    -> FUN_141c46150 -> 0x81 / 0x85 handlers
   ```

   The final step is **PROVEN** by the opcode-0 case body (`0x141c46190` → `0x141c5c530`) and
   `0x141c5c530`'s two calls (`0x141c5c57f`, `0x141c5c595`). That the island records are the ones
   in `(+0x88)[9]` follows from the swap in step 2 (**PROVEN**: the buffer written through
   `(+0x70)[9]` becomes `(+0x88)[9]`). What is **INFERRED** is only that a given frame reaches
   the opcode-0 flush before the next commit recycles the buffer — that depends on frame timing,
   which was not observed at runtime.

---

## 5. `0x81` payload semantics

`FUN_140288620(obj, ctx, param_3, param_4)` appends **three** words, in this order:

| # | value | source |
|---|---|---|
| 1 | `param_3` | `*(long long *)(param_1 + 8)` in `FUN_1411762d0` |
| 2 | `param_4` | `*(undefined4 *)(param_1 + 0xc)` in `FUN_1411762d0` |
| 3 | `uVar5` | `*(undefined4 *)(ctx + 0x10)`, or `0` when `*(int *)(ctx + 0x20) == 7` |

```
14028869f  MOV EDX,0x81                       ; opcode
1402886a7  CALL qword ptr [RAX+0x30]           ; begin(0x81)
1402886ad  LEA R8,[RSP+0x60]                   ; &param_3
1402886ba  CALL qword ptr [RAX+0x38]           ; append(4, &param_3)
1402886c0  LEA R8,[RSP+0x68]                   ; &param_4
1402886cd  CALL qword ptr [RAX+0x38]           ; append(4, &param_4)
1402886d3  LEA R8,[RSP+0x58]                   ; &uVar5
1402886e0  CALL qword ptr [RAX+0x38]           ; append(4, &uVar5)
1402886e6  MOV DL,0x1
1402886eb  CALL qword ptr [RAX+0x40]           ; submit(1)
…
1402886f0  MOV R9D,EDI                        ; uVar5   (3rd arg)
1402886f3  MOV R8D,ESI                        ; param_4 (2nd arg)
1402886f6  MOV EDX,EBP                        ; param_3 (1st arg)
1402886fb  CALL 0x141c63620                   ; null-queue fallback: same handler
```

`param_1` of `FUN_1411762d0` is the map object returned by
`rdgs::CMapGenerator::CreateRandomMapInternal` `0x14117a9b0` (return value
`*(param_1+0x18)`, a 0xc0-byte object built by `FUN_1411742d0`). That object's `+0x8` / `+0xc`
are a copy of the template record's `+0x8` pair:

```
14117b5f1  MOV EAX,[R12+0xc]              ; WorldSizeY
14117b5fa  MOV R9D,[R12+0x8]              ; WorldSizeX
14117b5ff  LEA R8,[0x1451510d0]           ; "World Size: X: %d - Y: %d"
14117b608  CALL 0x14118a610
14117b84d  CALL 0x1411742d0               ; map object ctor
14117b855  MOV RCX,[R12+0x8]              ; both words
14117b85a  MOV [RAX+0x8],RCX              ; -> map object +0x8 / +0xc
```

(`R12` = the template record.) The same pair is logged as
`"World Size: X: %d - Y: %d", (int)param_3[1], *(u32 *)((long long)param_3 + 0xc)`
(`MapGenerator.cpp`, corpus `nt_crmi.txt:426`).

The handler proves what they mean downstream. `FUN_141dbe800(session, w, h)` maps its
arguments `141dbe816 MOV RSI,RCX` (session), `141dbe813 MOV R14D,EDX` (**w**),
`141dbe810 MOV EBP,R8D` (**h**), then:

```
141dbe8bd  MOV EAX,R14D
141dbe8c0  OR  EAX,EBP
141dbe8c2  TEST AL,0x7                  ; (w | h) & 7 must be 0
141dbe8c4  JNZ reject
141dbe967  MOV EAX,R14D / SHR EAX,3     ; grid X = w >> 3
141dbe971  MOV EAX,EBP  / SHR EAX,3     ; grid Y = h >> 3
141dbe985  CALL 0x141d0ed00             ; build the (w>>3, h>>3) cell grid
141dbea7e  CVTSI2SS XMM0,R14
141dbea83  MOVSS [RSI+0xd8],XMM0        ; terrain width  = (float)w
141dbea8e  CVTSI2SS XMM1,RBP
141dbea93  MOVSS [RSI+0xdc],XMM1        ; terrain height = (float)h
```

So:

| word | meaning | confidence |
|---|---|---|
| 1 | **WorldSizeX** (terrain width, cells; multiple of 8) | PROVEN |
| 2 | **WorldSizeY** (terrain height, cells; multiple of 8) | PROVEN |
| 3 | **render-session object id** — index into `(manager+0x178)` whose type byte `&0x1f` must be `0xc` | PROVEN |

The identity of word 1/2 with the `.a7tinfo` `MapSize` pair is **INFERRED**: `MapSize` is the
only field in that schema with the right shape, and all seven shipped values
(64/128/192/256/320/384/768) are multiples of 8 as `FUN_141dbe800` demands. The exact parse
step from the XML/FileDB record into the map object was not traced end-to-end.

`0x85` carries one word, the same session id, and only sets `*(session + 0x110) = 1`
(`FUN_141c63f10`, type check identical to `0x141c63620`). **PROVEN.**

---

## 6. Drain order

**Inside one queue: strict FIFO, by construction.** The queue is a byte buffer with a single
write cursor (`+0x20`) and a single read cursor (`+0x20`, reset to 0 before a drain pass). Records
are written sequentially from offset 0 and read from offset 0 upward; `next` advances by
`recordStart + (header >> 9)`. There is no sort key, no priority and no separate index. **PROVEN**
from `0x141c36620` (write at `buf[cursor]`), `0x141c36720` (read at `buf[cursor]`,
`cursor = recordStart + len`) and `0x141c45f30` (`*(queue+0x20) = 0` before the loop).

Two ordering effects that are *not* FIFO:

1. **Queues are per thread slot.** `(+0x70)[slot]` is an array indexed by the thread slot from
   `FUN_1402a84a0`, not a list of pending items. Two threads posting at the same time do not
   interleave in one buffer; each has its own.
2. **Across queues** the tick iterates `(+0xf8)[i]` in ascending `i`, then `+0x158`, then
   `(+0x88)[0]` (`FUN_141c44be0`, `0x141c44daf` / `0x141c44e13` / `0x141c44eeb`). A flush of
   slot `s != 0` runs inside the opcode-0 handler and drains `(+0xf8)[s]` **before**
   `(+0x88)[s]` (`0x141c5c57f`, `0x141c5c595`).

Also: records with bit 63 already set are skipped silently, so a second drain pass over the same
buffer executes only the records that were written with `submit(0)`.

---

## 7. Corrections to previously recorded facts

### 7.1 `FUN_141d2c9c0` is not the command-object pool

The `0x68`-byte pool (`items = 0x68`, free list `+0x58/+0x60/+0x68`, live list
`+0x70/+0x78/+0x80`, factory at `+0x50`, vtable slot `0x1451f4b28`) is real code, but it is
**not reachable from the island path**:

- `xref 141d2c9c0` returns **2 DATA refs and 0 code refs**: `0x159b341ac` and `0x1451f4b28`.
  `0x159b341ac` lies inside the PE exception table (data directory 3, RVA
  `0x19a52000..0x19d850c0` → VA `0x159a52000..0x159d850c0`) and is discarded per the `.pdata`
  rule. `0x1451f4b28` is one slot of a vtable of an unrelated template class.
- `callers 141d2c9c0 --depth 2` returns **nothing**.
- The command objects are `0x88` bytes (`FUN_1443d5968(0x88)` in `FUN_141c43ef0`, freed with
  size `0x88` in `FUN_141c36230`), not `0x68`.
- `manager+0x50` is not a factory: `FUN_141c43a10` creates it with
  `FUN_1400960e0(FUN_1443d5968(0xa8),1)`, whose ctor stamps `PTR_FUN_145050d80` and names the
  lock **`"CUniqueIDManager"`**. That table has exactly one code slot (`0x1400961c0`, the
  destructor) followed by string data — there is **no `vtable+8` create method**, so the
  "factory at `+0x50`" reading cannot apply to this object. `FUN_1400962f0(idMgr)` is
  "allocate an id" (`+0x90` next-id counter, `+0x10` free-list count).

The queue objects are created by a direct call, not through a factory:
`FUN_141c43ef0` does `FUN_1443d5968(0x88)` and then `FUN_141c36140(obj, 1, arg)`.

`FUN_141d2c9c0`'s own object layout (`+0x50` factory, `+0x58/+0x60/+0x68` free vector,
`+0x70/+0x78/+0x80` live vector, 0x68-byte items) is a different template pool. Which class
uses it is **UNKNOWN** — the vtable containing `0x1451f4b28` sits in a long contiguous run of
function-pointer tables, and its constructor was not located.

### 7.2 `0x81` is 3 × u32, not 5

`FUN_140288620` appends three 4-byte words (`0x1402886ba`, `0x1402886cd`, `0x1402886e0`), and the
`0x81` case body reads exactly three (`0x141c4b5f7`, `0x141c4b624`, `0x141c4b651`). A "5 × u32"
payload would leave the reader misaligned.

### 7.3 `PTR_FUN_1450548c8` — unchanged

Still the base-class destructor idiom; the derived table is `0x1451f1a60`. The earlier note is
correct.

### 7.4 `0x141c63620` is code, not a vtable slot

`0x141c63620` is the entry point of `rd3d::CRenderInterface::ProcessSessionCreateTerrain`
(`funcs 141c63620` → named function, 596 bytes). It is reached by a direct `CALL` from
`0x141c4b674` and from `FUN_140288620`'s fallback. The `.pdata` falsification in
`ISLAND-PIPELINE-MASTER.md` §11.1 was about a different claim (that a *data* reference to
`0x141c63620` is a vtable slot); it does not contradict this.

---

## 8. Still UNKNOWN

| item | what was tried | what would settle it |
|---|---|---|
| class of the 0x68-byte pool `FUN_141d2c9c0` | `xref`, `callers --depth 2`, vtable dump of `0x1451f4b28` neighbourhood | find the constructor that stamps the table containing `0x1451f4b28` (scan `.rdata` for a DATA ref to the table base, then `callers`) |
| what `CMessageQueue+0x40` (0x88-byte sub-buffer, `*sub = 0`) holds | ctor/dtor only touch it; no reader found | xref the sub-object after a live `ReadProcessMemory` dump |
| which of `(+0xf8)[9]` / `(+0x88)[9]` carries the island records | `+0x88` receives the swap target (§4.5 step 2) — settled | — |
| whether a given frame reaches the opcode-0 flush before the next commit recycles `(+0x70)[9]` | frame ordering proven, runtime timing not | one live breakpoint in `FUN_141c45f30` printing `param_2` and the record count |
| `0x153` as a sentinel | it is the value pre-stored in the opcode out-parameter in `FUN_141c45f30` / `FUN_141c44880`; the table ends at `0x152` | a case body that compares against it |
| purpose of bit 62 (replay vs. one-shot) | mechanism proven, intent not | find a record written with `submit(0)` that must survive two passes |

---

## 9. Re-verification commands

```
.\tools\annore\ghidra.ps1 info --project ghproj_cmdstream --no-strings        # must say verdict OK
.\tools\annore\ghidra.ps1 decomp 141c36140 141c36620 141c36680 141c366e0 141c36720 141c367a0 --project ghproj_cmdstream
.\tools\annore\ghidra.ps1 vtable 1451f1a60 12 --project ghproj_cmdstream
.\tools\annore\ghidra.ps1 disasm 141c46150 141c461a0 --project ghproj_cmdstream
.\tools\annore\ghidra.ps1 hex 141c53648 0x54c --project ghproj_cmdstream     # the 0x153-entry table
.\tools\annore\ghidra.ps1 decomp 141c45f30 141c46150 141c63620 141dbe800 141c44880 --project ghproj_cmdstream
.\tools\annore\ghidra.ps1 decomp 140288620 1411762d0 14072c710 --project ghproj_cmdstream
```

The case bodies at `0x141c4b5cb`, `0x141c4b8c3`, `0x141c46190`, `0x141c4ae50` have **no function
defined** in the project (`getFunctionContaining` → NONE, the bytes are inside
`FUN_141c46150`'s address range but not in its body set). Force them with
`DisassembleCommand(start, None, True)` inside a transaction — `ghidra.ps1 disasm` does this, but
it silently produces nothing for addresses Ghidra will not extend a body into; the script
`q_cmd2.py` in `%TEMP%\opencode\annore` is the working form.
