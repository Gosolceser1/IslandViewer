# The engine's live-state path: `CToolOneManager`, the record stream, and `/uset9export`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **closed for the read/write path; five items remain UNKNOWN and are listed at the end.** Every
claim below carries the instruction that proves it. Two earlier beliefs in this repository are corrected
here (one about a thunk target, one about `.text1`), so read §0 before trusting older notes.

Nothing in `src\` or `tools\` was changed for this document; the analysis is read-only.

---

## 0. Two corrections

**0.1 A thunk target carried a transposed digit.** `0x1407c7990` is `e9 7b a2 c1 0e`, so
`0x1407c7995 + 0x0ec1a27b = 0x14f3e1c10`. An earlier note wrote `0x14f3c1c10`, which is a different
address in the middle of an unrelated routine. `0x1407c7d90` is the twin: `e9` → `0x14f3e2920`.

**0.2 `.text1` is not uniformly opaque.** `.text1` is 320 MB of packed code, but the specific routines
behind these thunks are ordinary x86 with coherent control flow. `0x14f3e2920` decompiles cleanly and is
the key to the whole container (§1). Do not treat a `.text1` address as unreadable without disassembling
it first — that assumption cost this investigation a full round.

---

## 1. `CToolOneManager` — seven float slots in a TLS-keyed record

`SetVariable` is **`0x140779fe0`**, `GetVariable` is **`0x140779ee0`**, and `SetVariableOp` is
**`0x14077a250`** (`op` 0/1/2/3 = set, `+=`, `*=`, `/=`; the `.text1` twin `0x14f3d2820` has an
identical body).

Both `GetVariable` and `SetVariable` are **call targets without a `.pdata` entry** — `.pdata` reports the
nearest range as `0x140779700`, so unwinding treats the enclosing region as one function. Callers
`CALL 0x140779ee0` directly, the same shape as the two `.text1` thunks, so they are real entry points
even though no unwind record names them.

The store and the bound:

```
14077a1fc  CMP  DI,0x6                       ; index must be <= 6
14077a218  CMP  RDI,0x7 / JNC 0x14077a244    ; STL verify trap (CALL 0x1407cabc0 ; INT3)
14077a21e  MOVSS dword ptr [RAX + RDI*0x4],XMM6
```

The value is a **float**, and `RAX` is not a global array — it is a record selected per thread. The
accessor `func_0x1407c7d90` is `0x1407c7d90 → 0x14f3e2920`:

```
14f3e2920  MOV  RAX,qword ptr GS:[0x58]              ; TEB -> ThreadLocalStoragePointer
14f3e292c  MOV  EDX,dword ptr [0x149ae9d40]
14f3e2932  XOR  EDX,0x4830F5B5                       ; obfuscated TLS index
14f3e293d  MOV  R9D,dword ptr [0x149ae9d44]
14f3e2944  XOR  R9D,0x4C241C21                       ; second obfuscated index (high-water)
14f3e294e  MOVZX R9D,word ptr [RCX + RDX*1]          ; key = u16 read out of TLS
14f3e2953  CMP  R9W,AX / JA 0x14f3e29d4              ; key above the limit -> early out
14f3e2959  MOV  R11,qword ptr [R10 + 0x10]           ; vector end
14f3e295d  MOV  RDX,qword ptr [R10 + 0x08]           ; vector begin
14f3e296a  SAR  RCX,0x5                              ; element count = (end-begin)/32
```

So `manager+0x30` is a **sorted vector of 32-byte records keyed by a `u16` held in TLS**, and the seven
indices address floats inside the record the *current thread* selects. There are **two** obfuscated TLS
indices, not one: `0x4830F5B5` selects the key, `0x4C241C21` is a high-water bound that short-circuits
the lookup (`0x14f3e2953 CMP R9W,AX / JA 0x14f3e29d4`).

Consequences:

- the values are **floats**, not arbitrary dwords;
- `GetVariable` and `SetVariable` only agree when called on the same thread;
- **an external tool cannot read these by `ReadProcessMemory`** — there is no stable address, which is
  why T9 cannot be a reader of this table.

### 1.1 What the seven slots mean

There are no seven names. The index is supplied per call site:

| site | index | use |
|---|---|---|
| `0x1407981a7` (`0x140798000`) | literal `5` | `GetVariable(manager, 5)` |
| `0x140a9b55c` (`0x140a9b520`) | `vtable[0x50](this)` | returns `(long long)(value * 1000.0)` — three decimals |
| `0x140a9fb72` (`0x140a9f810`) | `*(u16*)(this+0x50)` or `vtable[0x40](this)` | `value * 0.01`, clamped between `vtable[0xb0]` and `vtable[0xc0]` |
| `0x140aa4281` (`0x140aa3fc0`) | `vtable[0x40](this)` | — |

So the slots are **per-object external tuning factors consumed as percentages and clamped**, with the
object choosing the index. That is why the index space is shared rather than enumerated.

### 1.2 The only named entry point

`CToolOneManagerTextSource` exposes exactly one property, `DebugVariable`, addressed through
`manager+0x118`:

```
0x1411b1a04  MOVZX EDX,word ptr [R10+0x118]     ; sid
0x1411b1a0f  CALL  0x140779ee0                  ; GetVariable
```

The field is initialised to 0 by the ctor (`0x140778f10`, `*(u16*)(param_1+0x23)` = object+0x118) and no
writer was found in `.text` (searched: all vtable methods, `0x140779700`, the registration, all 11 refs
of `[0x1462d6dd0]`). **INFERRED:** in the shipped build `DebugVariable` is pinned to slot 0 unless
`.text1` writes it.

### 1.3 The enum table is logging only

`0x1407d0830` maps an index to an enum for the log line and nothing else:

```
1407d0839  CMP  RAX,0x7 / JNC fail
1407d083f  LEA  RCX,[0x1450d8e88]
1407d0846  MOVZX EAX,word ptr [RCX + RAX*2]
```

`0x1450d8e88` = `{0, 1, 2, 3, 4, 6, 7}` — seven entries, index 5 skipped, so the enum has a hole the array
does not. **Do not use the enum as an array bound.**

---

## 2. The transport: an in-process record queue, not shared memory

`SetVariable` stores into memory *and* is fed by a per-frame double-buffered record stream. The chain is
PROVEN end to end:

```
producer   FUN_1411b1830   (text-source program interpreter)
  0x1411b186f  LEA R8,[RSI+RSI*2] / SHL R8,0x5     ; instruction stride 0x60
  0x1411b187f  CMP dword ptr [RAX+0x8],0xB272115D  ; opcode = CRC-32("DebugVariable")
  0x1411b188d  TEST RAX,RAX / JZ read path
  0x1411b1896  CMP RAX,0x1 / JNZ                   ; mode 1 = write
  0x1411b1952  MOV dword ptr [RDX+0x4],0xD097C517  ; classSID = CRC-32("CToolOneManager")
  0x1411b1959  MOV dword ptr [RDX+0x8],0x000B4D3F  ; fieldSID
  0x1411b199e  MOV dword ptr [RCX+RDX*1],EAX       ; size prefix

flush      FUN_1409ae7c0   (no direct callers; fn-ptr slot 0x1450f3690)
  ADD dword ptr [this+0x68],1
  FUN_1402a87a0(*(u64*)(this+0x58 + (*(u32*)(this+0x68) & 1)*8))   ; parse buffer[parity^1]
  FUN_140092240(<same slot>, 0)                                    ; clear it

dispatch   FUN_1402aa9b0
  0x1402ac89d  CMP dword ptr [RDX+8],0x000B4D3F
  0x1402ac8aa  CALL 0x14152fa40

decode     FUN_14152fa40
  CToolOneManager_SetVariable([0x1462d6dd0]-8, *(u16*)([0x1462d6dd0]+0x110), <u32 from stream>)
```

A second ingress, `0x1402aa510` = `rdgs::CAbstractMessageTimer::ExecuteTimeEvents` (log strings
`0x145077080`, `0x145076fa0`, `0x145077120`), runs the identical `FUN_1402aa9b0` loop.

So the transport is **in-process, per-frame, double-buffered** (buffers at `this+0x58`/`+0x60`, parity
`+0x68`). It is not shared memory, not a socket, not a file, and not T9.

---

## 3. `TextSources` is a different system

`TextSources.TextSourceRoots.…` and `CToolOneManager` share only the CRC-32 naming convention.

| | `TextSources` | `CToolOneManager` |
|---|---|---|
| entry | `PyInit_TextSources 0x14120de80` (`PyModule_Create2(def, 0x3f5)`) | `SetVariable 0x140779fe0` |
| registered by | `PyImport_AppendInittab("TextSources", …)` at `0x140f92fa0` | static ctor `0x140778f10` |
| addressing | dotted path via `0x140f92ec0 → 0x141250dc0` | `u16` index <= 6 at `manager+0x118` |
| storage | name→`std::wstring` at `[0x1462bc4e8]`, stride 0x38 | 32-byte TLS-keyed record at `manager+0x30` |
| value | string, converted with errno | `float` (`MOVSS`) |

The single place they touch is `FUN_1411b1830`, a text-source opcode that reads or writes the manager's
slot. That is a **bridge**, not a shared registry. Any future note that treats them as one system is
wrong.

---

## 4. `/uset9export` is on the `CToolOneDataLoader` path

`0x140002390` is a **static initialiser**, not a handler:

```
0x140002394  LEA RDX,[0x1450554d8]        ; the literal "/uset9export"
0x14000239b  LEA RCX,[0x1462bd6d0]        ; destination std::string (zero-init .rdata tail)
0x1400023a2  CALL 0x14004f950             ; StringInitFromLiteral(dst, literal)
0x1400023a7  LEA RCX,[0x144e73ba0]        ; destructor registration
```

The handler is `CmdLine_UseT9Export 0x1400e3970` (a real `.pdata` entry,
`0x1400e3970..0x1400e4079`), reached from `FUN_1400e3800`, which scans argv against the 0x38-stride
switch table at `[config+0x18]`. It is a **chain** of name comparisons, not a single one:

```
0x1400e399e  LEA RDX,[0x1462bd4f0]        ; first switch name in the chain (a different object)
0x1400e39a8  CALL 0x14004e920             ; CompareStringName
0x1400e39af  JNZ 0x1400e39d9              ; next name in the chain
...
0x1400e402c  (RIP-relative operand) -> 0x1462bd6d0   ; the "/uset9export" object
0x1400e4040  C6 41 7A 01                  ; MOV byte ptr [RCX+0x7a],1  <- the entire effect
```

The byte pattern `c6 41 7a 01` occurs exactly once in the function, at `0x1400e4040`, in the same block
that references the `/uset9export` string object.

Consumer, `FUN_1400df2d0` (session creator, `HeapAllocate(0x1608)`):

```
line 159:  if ((*(char*)(param_1+0x40) == 0) && (*(char*)(*(longlong*)(param_1+0x18)+0x7a) == 0))
line 165:      *(u8*)(session + 0x1602) = 0;  else 1
line 168:  FUN_142047740(*(u64*)(session+0x15f8), *(u8*)(session+0x1602));
```

`0x142047740` sits immediately before `rdto::CToolOneDataLoader::FinalizeLoad 0x1420479f0`.

**Therefore `/uset9export` = "let the ToolOne data loader export"** — it is on the data-loader path, not
the seven-float registry.

---

## 5. Still UNKNOWN, with the searches performed

1. **Derivation of field id `0x000B4D3F`** (writer `0x1411b1959`, comparator `0x1402ac89d`).
   **Class SIDs are CRC-32 of the class name** — verified three times: `CToolOneManager` →
   `0xD097C517`, `CSessionTradeRouteFolder` → `0xCF8D950E`, `CPropertyWarehouse` → `0xCE59D973`.
   **Field ids are not.** The full negative record is in §7.
2. **Who writes `manager+0x118`.** Not found in `.text` (searches above). Either `.text1`, or the value
   really is pinned at 0.
3. **Whether the record queue is ever shipped off-process.** `[0x1462d5c50]+0x38` has 208 refs, one store
   (`0x1409ae21a`), and no `send`/`sendto`/`sendfile` was reached in the paths walked.
4. **The JS→C++ receiver for `annoD3.executeScript`.** Only the template string
   `0x1452a1a60 "annoD3.executeScript('{}');"` exists (used at `0x141f8a06d` to emit debug-UI HTML); no
   registered handler string was found.
5. **The semantic label for the TLS key.** The instructions prove a `u16` read from
   `GS:[0x58] → block → index` selects the 32-byte record. Whether that is a thread id or a "current
   context id" (the same idiom appears with `+0x1574` and sentinel `0xa9` in `0x14152fa40`) is INFERRED.

Consequence for the viewer: **there is nothing here for the renderer to port.** This path is a tooling
surface; the scene data the viewer needs comes from the island documents, not from these slots.

---

## 6. Independent re-check of every claim in this document

Re-verified against the shipped `Anno1800.exe` bytes and disassembly, not against the analysis that
produced them. All checks below passed; the two that did not are listed in §0 and were corrected.

| claim | check | result |
|---|---|---|
| thunk `0x1407c7990` -> `0x14f3e1c10` | raw bytes `e9 7b a2 c1 0e`; `0x1407c7995 + 0x0ec1a27b` | PASS |
| thunk `0x1407c7d90` -> `0x14f3e2920` | raw bytes `e9 8b ab c1 0e`; `0x1407c7d95 + 0x0ec1ab8b` | PASS |
| enum table `0x1450d8e88` = `{0,1,2,3,4,6,7}` | raw bytes `0000 0100 0200 0300 0400 0600 0700` | PASS |
| `SetVariable` bound + store | `0x14077a1fc CMP DI,0x6 / JA`, `0x14077a218 CMP RDI,0x7 / JNC 0x14077a244`, `0x14077a21e MOVSS [RAX+RDI*4],XMM6` | PASS |
| TLS-keyed 32-byte record | `0x14f3e2920..0x14f3e2990` disassembly, incl. `SAR RCX,0x5` and the `SHL RAX,0x5` search step | PASS (a second index `0x4C241C21` added) |
| `CRC-32("DebugVariable") = 0xB272115D` | `zlib.crc32` | PASS — exact |
| `CRC-32("CToolOneManager") = 0xD097C517` | `zlib.crc32` | PASS — exact |
| field id `0x000B4D3F` is not CRC-32 of the class/field names | 15 candidate names computed, none match | PASS (stays UNKNOWN) |
| dispatcher compare | `0x1402ac892 CMP EAX,0xd097c517`, `0x1402ac89d CMP [RDX+8],0xb4d3f`, `0x1402ac8aa CALL 0x14152fa40` | PASS |
| `/uset9export` literal + object | `0x1450554d8` = `"/uset9export"` (only ref: `0x140002394`); object `0x1462bd6d0` lies in `.rdata`'s zero-init tail | PASS |
| handler store | `c6 41 7a 01` at `0x1400e4040`, unique in the function, in the `/uset9export` block | PASS (handler is a comparison chain; the first compare is a different name) |
| `0x142047740` precedes `FinalizeLoad` | `.pdata`: `0x142047740..0x1420479f0`, next entry starts `0x1420479f0` | PASS — exactly adjacent |
| `TextSources` string and entry | `0x145157af8` = `"TextSources"`; `0x1452a1a60` = `"annoD3.executeScript('{}');"` | PASS |

Method note: section table parsed from the PE headers (`.text` 82.6 MB, `.text1` 320.9 MB,
`.rdata` has 0x43f600 raw bytes but 0x67f000 virtual — the tail is zero-initialised, which is why
`0x1462bd6d0` is readable only after the static initialiser runs); CRCs from `zlib.crc32`; disassembly
from `ghidra.ps1 disasm` on project `ghproj_master_test`; `.pdata` ranges from the exception table.

---

## 7. Field-id derivation — the full negative record

Class SIDs are `zlib.crc32` of the class name. Field SIDs are something else, and the following
searches all returned zero:

| search | corpus / space | result |
|---|---|---|
| `crc32(s)` | every printable string in the image (106,110 unique, incl. lower/upper variants) | no match |
| `crc32(s.encode("utf-16-le"))` | same corpus | no match |
| FNV-1a, FNV-1, djb2, sdbm | same corpus | no match |
| `crc32(cls + sep + name)` and `crc32(name + sep + cls)` | 17 candidate field names × 7 case/snake variants × 4 class forms × 9 separators × NUL terminator (≈50k strings) | no match |
| `crc32` of the `.rd3d`/gamedata property names in `docs/READER-*.md` | the names already known | no match |

Where the value physically exists: **only two instructions**, `0x1411b1959` (writer, `MOV dword
[RDX+8],0xB4D3F`) and `0x1402ac89d` (comparator). A whole-image byte search for `3F 4D 0B 00` finds no
third occurrence, so **there is no name↔id table in this build** to read the name from.

A statistic that was briefly used and must **not** be quoted: a scan for
`81 7a 08` (`CMP dword [RDX+8],imm32`) reports 152 sites and 137 distinct values, which looked like a
hash distribution. That scan is invalid — it matches bytes inside data as well as instructions (for
example `0x143b58260` decodes to nonsense, so hits there are not field compares). Only the two
hand-verified sites above are evidence.

**Conclusion (INFERRED):** the field id is assigned at code-generation time from a name that is neither
in the image nor in any string the engine keeps, and no mapping table ships. It cannot be derived from
this build; the two sites are the only knowledge available. `0x000B4D3F` is therefore a constant to be
copied, not computed.


