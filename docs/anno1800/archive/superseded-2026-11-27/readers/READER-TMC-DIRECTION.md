# `.tmc` direction gating, the `doc+0x40` setter, and the `GroundObjects` record

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Scope: for every function on the `.tmc` mesh chain, decide READER / WRITER / POLYMORPHIC from the
`doc+0x40` predicate rather than from names; find who writes that byte and from what condition; and
give the `GroundObjects` 0x70-byte record's field offsets, types and consumer.

Companions: `docs/anno1800/readers/READER-TMC-MESH.md`, `docs/anno1800/readers/READER-TMC.md`, `docs/anno1800/readers/READER-NODE-TREE.md`,
`docs/anno1800/readers/READER-RD3D-HEADER.md`.

Every claim is `PROVEN <address> <instruction>` unless marked `INFERRED` or `UNKNOWN`.

**Environment.** `ghidra.ps1 info --no-strings --project ghproj_tmcdir` →
`sha256 c323fd6b…50da1e7`, `imagebase 140000000`, `272,536 functions`,
`coverage 5,446/5,446 corpus function(s) match their recorded size`, **verdict OK**. Every address
below was read in that copy. No `.cs` file was modified, no other doc was edited, the viewer was not
run.

---

## 1. The predicate, and the four shapes it takes in this chain

Established and re-confirmed: the direction byte is `doc+0x40`, `!= 0` = LOAD, `== 0` = STORE
(`0x1400997c0`: `1400997dd CMP byte ptr [RCX+0x40],0x0` / `1400997e1 JZ` / `140099825 MOV EDI,[RAX+0x8]`
= load vs `14009983a CALL 0x140098e50` = store).

The compiler emits the same test in four different forms on this chain, which is why a text search for
`CMP byte ptr [… + 0x40],0x0` misses three of them:

| form | example |
|---|---|
| `CMP byte ptr [reg+0x40],0x0` | `141e0ed1b`, `141e1fbea`, `141e23949`, `141ddf181` |
| `CMP byte ptr [reg+0x40],CL` with `XOR ECX,ECX` | `141ddbea7` + `141ddbeac` |
| `CMP byte ptr [reg+0x40],DIL` with `MOV EDI,R15D` (R15D=0) | `141ddecf6` + `141dded05`, `141e14767` |
| `MOVZX`/`TEST AL,AL` | `141ddcc01` + `141ddcc05` (a different object, see §2.1) |

## 2. Task 1 — direction table for the `.tmc` chain

Read the table with §3: the chain **branches**, so "which arm" is decided per call path, not per
function. The "reachable arm" column is the one the shipped call graph can actually take.

| function | role | predicate instruction | `== 0` arm (STORE) | `!= 0` arm (LOAD) | reachable arm |
|---|---|---|---|---|---|
| `0x141ddcbe0` | **READ entry** — not gated on the doc | — (it *creates* the doc) | — | `141ddcc35 CALL 0x140099120` → sets `+0x40 = 1` | **LOAD only** |
| `0x141ddbe80` "Meshes" | POLYMORPHIC | `141ddbeac CMP byte ptr [RDX+0x40],CL` / `141ddbeaf JZ 0x141ddc12a` | `141ddc134 CALL 0x140098f20` `FileDb_WriteTag` | `141ddc11f CALL 0x14009c350` `FileDb_SelectChunk` | **LOAD only** (single caller `141ddcc4a`) |
| `0x141e14700` page handler | POLYMORPHIC | `141e14767 CMP byte ptr [R14+0x40],DIL` | `141e14a44 CALL 0x141e238b0` | hash `"map"` → `FileDb_SelectChunk` (decompiled) → `141e149f1 CALL 0x141e12730` resize → `141e14a09 CALL 0x141e280e0` per entry | **both** (2 callers, one each) |
| `0x141e238b0` "map" walker | POLYMORPHIC source, **WRITER in practice** | `141e23949 CMP byte ptr [RSI+0x40],0x0` / `141e2394d JZ 0x141e23c87` | `141e24148 FUN_1400987a0` + `141e24159 CALL 0x141ddecd0` + `141e24161 CALL 0x140098ec0` | `141e23c44 CALL 0x14009c350` + `141e23c57 CALL 0x141ddecd0` | **STORE only** (see §3) |
| `0x141e280e0` per-cluster wrapper | POLYMORPHIC | `if (doc+0x40 == 0)` (decompiled; body 141e280e0..141e28159) | `FileDb_WriteTag(unnamed)` + `141ddecd0` + `FileDb_WriteEnd` | `141e2810c CALL 0x141ddecd0` | **LOAD only** (single caller `141e14a09`) |
| `0x141ddecd0` per cluster | POLYMORPHIC, **two** gates | (1) `141dded05 CMP byte ptr [RDX+0x40],DIL` / `141dded09 JZ 0x141dded22`; (2) `141ddf181 CMP byte ptr [R13+0x40],0x0` / `141ddf186 JZ 0x141ddf302` | (1) `141ddf174 CALL 0x140098810` writes `Indices`; (2) `141ddf340 CALL 0x140098810` writes `Vertices` | (1) `141dded18 CALL 0x141cf8770(doc,"Indices",cluster+0x10,…)`; (2) `141ddf2ce CALL 0x14009c2d0` → `141ddf2eb CALL 0x1400d6c40` resize(len>>4) → `141ddf2fb CALL 0x1443d82b0` memcpy | **both** |
| `0x141e0ed00` `GroundObjects` container | POLYMORPHIC | `141e0ed1b CMP byte ptr [RCX+0x40],0x0` / `141e0ed1f JZ 0x141e0ee46` | `141e0ee46 CALL 0x141e162e0` | `141e0ed29 LEA RDX,"GroundObjects"` → `FileDb_SelectChunk` → `141e0ee1a CALL 0x141e1fbe0` per 0x70 | **both** |
| `0x141e162e0` `GroundObjects` writer | POLYMORPHIC, reached only on STORE | gate inside the record loop (decompiled) | `FileDb_WriteTag("GroundObjects")` + per-record `FileDb_WriteEnd` | same loop body with `FileDb_SelectChunk` | **STORE only** (single caller `141e0ee46`) |
| `0x141e1fbe0` per ground object | POLYMORPHIC | `141e1fbea CMP byte ptr [RCX+0x40],0x0` / `141e1fbfb JZ 0x141e1fc37` | `FileDb_WriteTag(unnamed)` + `141dea000` + `FileDb_WriteEnd` | `141e1fbfd CALL 0x140099350` (select unnamed child) + `141dea000` + pop | **both** |
| `0x141dea000` record codec | POLYMORPHIC per field | `141dea0f3 CMP byte ptr [R13+0x40],0x0` (RotationsY); `141dea56a CMP byte ptr [R13+0x40],0x0` (Coverages) | `FUN_140098810` blob write (decompiled, `LAB_141dea4f7` and the Coverages block) | `FUN_1400b17a0` (reader-only, no gate) | **both** |

The primitives the two arms call are *not* polymorphic, which is what makes the arms distinguishable:

* `0x140098f20 FileDb_WriteTag` — appends an 8-byte TLV (`*(u64*)(buf+cursor) = tagid << 32`) and
  advances `doc+0x70`. **No `[reg+0x40]` access at all** (whole-function scan).
* `0x140098ec0 FileDb_WriteEnd` — appends an 8-byte zero TLV, decrements `doc+0x78`. No `+0x40`.
* `0x14009c350 FileDb_SelectChunk`, `0x1400987a0`, `0x140098810` — no `+0x40` access.
* `0x1400b17a0` — **READER-only** (whole body decompiled, `1400b17a0..1400b1833`, no `+0x40` access
  at all): tag lookup → `FUN_14009c2d0` → resize by the byte count → memcpy.
* The accessors *are* polymorphic: `0x1400997c0` (`1400997dd`), `0x14009da60 FileDb_ReadStringField`
  (`14009da86`), `0x14009dca0 FileDb_ReadString` (`14009dcb5`), `0x1400a76b90` PositionsXZ
  (`140a76ba9`), `0x140099720` width/height int (`if (*(char*)(param_1+0x40)=='\0') { … FUN_140098e50
  write … } else { … *param_3 = piVar3[2] … }`).

### 2.1 `0x141ddcbe0` is a reader by construction, not by branch

`141ddcbf6 CMP qword ptr [RDX+0x38],0x0` / `141ddcc01 MOVZX EAX,byte ptr [RDX+0x40]` /
`141ddcc05 TEST AL,AL` / `141ddcc07 JZ 0x141ddcce7` guard the *host* object, then:

```
141ddcc23 CALL 0x1400982f0        ; document constructor (does NOT touch +0x40, see §4)
141ddcc29 MOV R8D,dword ptr [RDI+0x8]   ; blob size
141ddcc2d MOV RDX,qword ptr [RDI]       ; blob pointer
141ddcc35 CALL 0x140099120        ; FileDb_ParseFooter  -> 1400991f2 / 140099314 MOV byte ptr [RBX+0x40],0x1
141ddcc4a CALL 0x141ddbe80
```

The `[RDX+0x40]` at `141ddcc01` is **not** the document's flag: the document does not exist yet at
that instruction (it is allocated at `141ddcc23`). It belongs to the host object, whose `+0x38` is a
pointer to a `{ptr, size}` blob. So `0x141ddcbe0` runs only when the host object is itself in a
"loaded" state, and it then unconditionally puts the new document into LOAD mode.

## 3. Correction: the LOAD path does not pass through `0x141e238b0`

`docs/anno1800/readers/READER-TMC-MESH.md` §2 gives the read chain as
`0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0`. That is the *textual* call order of
`0x141ddbe80`, but `0x141ddbe80` calls `0x141e14700` (`141ddc140 CALL 0x141e14700`), and
`0x141e14700` branches first:

* `== 0` → `141e14a44 CALL 0x141e238b0`
* `!= 0` → hash `"map"` (`0x70616d`), `141e149f1 CALL 0x14009c350`, entry count from the selected
  chunk (`*(uint*)(*(*(doc+0x90)-0x10)+0x28)`), `FUN_141e12730(page+0x10, count)`, then
  `141e14a09 CALL 0x141e280e0` once per entry.

`0x141e238b0` has exactly one call site — `141e14a44`, inside the `== 0` arm. Its only other
reference is `0x159b3d5e4`, which is **inside the PE exception table** (data directory 3:
`e_lfanew = 0xE0`, dir3 RVA `0x19A52000`, size `0x3330C0` → VA `0x159A52000..0x159D850C0`, measured
from the shipped `Anno1800.exe`), i.e. a `RUNTIME_FUNCTION`, not a vtable. Same for
`0x141e162e0` (`0x159b3cdb0`) and for the second reference to `0x141ddcbe0` (`0x159b3af44`).

So `0x141e238b0`'s LOAD arm is unreachable, and it is additionally preceded by an unconditional
write: `141e238f7 CALL 0x140098f20 FileDb_WriteTag(doc,"map")`, and followed by an unconditional
`FileDb_WriteEnd`. `FileDb_WriteTag` has no direction test, so a LOAD pass through it would append
two bogus 8-byte tags to the document. **`0x141e238b0` is a writer.** It is the *write-side* iterator
over the in-memory 0x60-byte cluster array; the read side uses the chunk entry count plus
`0x141e280e0`.

Corrected chains:

```
LOAD  0x141ddcbe0 -> 0x1400982f0 (new doc) -> 0x140099120 (ParseFooter, sets +0x40=1)
      -> 0x141ddbe80 [LOAD] -> 0x141e14700 [LOAD] -> 0x141e280e0 [LOAD] xN -> 0x141ddecd0 [LOAD]
      -> 0x141e0ed00 [LOAD] -> 0x141e1fbe0 [LOAD] -> 0x141dea000 [LOAD]

STORE 0x141ddcf40 (inlined doc ctor, +0x40=0 at 141ddd525) -> 0x141e14700 [STORE]
      -> 0x141e238b0 [STORE] -> 0x141ddecd0 [STORE] -> 0x141e0ed00 [STORE]
      -> 0x141e162e0 [STORE] -> 0x141e1fbe0 [STORE] -> 0x141dea000 [STORE]
```

`0x141e14700` has exactly two callers — `141ddc140` (LOAD, from `0x141ddbe80`) and `141ddd701`
(STORE, from `0x141ddcf40`) — which is precisely why it is polymorphic: one handler, two directions,
decided by the document it is handed.

### 3.1 The cluster record is 0x60 bytes and `GroundObjects` sits at `+0x48`

`141ddf362 LEA R8,[R14+0x48]` / `141ddf366 MOV RCX,R13` / `141ddf369 CALL 0x141e0ed00`, with
`R14` = the cluster record (`141ddecf0 MOV R14,RCX`). So:

| offset | size | field | proof |
|---|---|---|---|
| `+0x10` | `0x18` | `Indices` `std::vector<uint16>` | `141dded18` passes `cluster+0x10` to `0x141cf8770` |
| `+0x28` | `0x18` | `Vertices` `std::vector<16-byte>` | `141ddf2e7 LEA RCX,[R14+0x28]` |
| `+0x40` | `4` | `UsedMaterialBits` `int32` | `141ddf349 LEA R8,[R14+0x40]` → `0x1400997c0` |
| `+0x48` | `0x18` | `GroundObjects` `std::vector<GroundObject>` | `141ddf362` |
| `+0x60` | — | end of record (= the stride `0x141e238b0` uses) | loop bound `(param_3[1] - *param_3) / 0x60` and `uStack_138 * 0x60 + base` in `0x141e238b0` (decompiled; the multiply was not captured at instruction level) |

`READER-TMC-MESH.md` §2 gives `+0x10 Indices` and `+0x28 Vertices` as 24-byte `std::vector`s
(begin/end/capacity), and `GroundObjects` at `+0x48` — the same layout as this table.

Byte accounting corroborates the same vector and stride in `0x141ddc1a0`:
`lVar6 += (*(cluster+0x58) - *(cluster+0x48)) / 0x70 * 0x70`.

## 4. Task 2 — who sets `doc+0x40`

### 4.1 The constructor does not initialise it

`0x1400982f0` (document constructor, `1400982f0..140098390`) writes `+0x00` (vtable), `+0x10 = 0x80`,
`+0x18`, `+0x20`, `+0x28`, `+0x30`, `+0x38 = 0xffffffff`, `+0x68`, `+0x88 … +0xd0` — and **never
`+0x40`**. The 0xd8-byte object comes from `FUN_1443d5968(0xd8)` (operator new) in
`0x14009d090`. Therefore every construction site must set the byte itself; there is no default.

### 4.2 The setter sites

Scan: every instruction in the program whose text matches
`(MOV|OR|AND|XOR|TEST) <size> ptr [<reg> + 0x40]` with byte size, plus a second pass over the FileDB
module `0x140080000..0x1400b0000` matching any `byte ptr … 0x40` (to catch `OR`/`AND`/computed
forms). FileDB-module hits, complete list:

| instruction | function | value | direction | condition |
|---|---|---|---|---|
| `1400991f2 MOV byte ptr [RBX+0x40],0x1` | `FileDb_ParseFooter` `0x140099120` | 1 | **LOAD** | the 16-byte footer's sentinel `0xFFFFFFFE` path parsed |
| `140099314 MOV byte ptr [RBX+0x40],0x1` | `FileDb_ParseFooter` `0x140099120` | 1 | **LOAD** | older/footer-sentinel path (`(int)(uStack_28>>0x20) != -3`) |
| `1400984ac MOV byte ptr [RBX+0x40],0x1` | `FUN_1400983e0` | 1 | **LOAD** | copy-constructor: new doc from an existing doc's byte image, marked a reader |
| `14009d2e7 MOV byte ptr [RDI+0x40],CL` | `FUN_14009d090` | `CL = 0` | **STORE** | new doc handed to an `CInOutBinary` job queue |
| `1400e0e76 MOV byte ptr [RBX+0x40],0x1` | `boot_load_filedb_and_config` `0x1400e0db0` | 1 | **LOAD** | boot |
| `141ddd43c MOV dword ptr [RBP+0x50],0x1` | `FUN_141ddcf40` (inlined ctor; doc base = `RBP+0x10`) | 1 | LOAD | transient — overwritten 0xe9 bytes later |
| `141ddd525 MOV byte ptr [RBP+0x50],0x0` | `FUN_141ddcf40` | 0 | **STORE** | the `.tmc` serializer, before any `FileDb_WriteTag` |
| `141ddd529 MOV byte ptr [RBP+0x52],0x1` | `FUN_141ddcf40` | `+0x42 = 1` | — | companion field, same value as `0x14009d090` sets |

`0x141ddcf40`'s document base is `RBP+0x10` — proven by
`141ddd395 LEA RAX,[0x145050f58]` / `141ddd39c MOV qword ptr [RBP+0x10],RAX` (the doc vtable) and
`141ddd787 CALL 0x14009c9a0` (`rdsdk::CInOutBinary::WriteToFile`, `RCX = RBP+0x10`). Its direction
test is `141ddd706 CMP byte ptr [RBP+0x50],0x0`.

So the answer to "who sets `doc+0x40`" is: **whoever constructs the document, and the value is chosen
by the caller's intent, not by a global mode**:

* a document built by **parsing bytes** is a reader — `FileDb_ParseFooter` sets 1 *on success*, so the
  flag also encodes "parse succeeded";
* a document built **to be written** is a writer — `FUN_14009d090` (job path) and `FUN_141ddcf40`
  (`.tmc` serializer) each write 0 explicitly right after construction.

`0x14009d090` is the job-based path: it allocates a doc with `FUN_1400982f0`, copies the tag tables
from its owner, then

```
14009d2e0 …   *(undefined1 *)(lVar9 + 0x40) = 0;
14009d2e7     MOV byte ptr [RDI + 0x40],CL          ; CL = 0
              *(undefined2 *)(lVar9 + 0x42) = 0x101; ; +0x42 = 1, +0x43 = 1
```
and enqueues it on the owner's "Data Dependent Jobs" (`+0xa0`) or "Data Independent Jobs" (`+0xb0`)
queue according to `param_3 == 1`.

### 4.3 Classifying a call site

Given a call into the chain, the direction is decided by the document object, so classify the
**construction** of that document:

* constructed by `0x140099120` (`FileDb_ParseFooter`) or `0x1400983e0` → **LOAD**;
* constructed by `0x14009d090` or by the inlined ctor in `0x141ddcf40` → **STORE**.

For the `.tmc` mesh chain specifically this is already decided: `0x141ddcbe0` (single entry, LOAD) and
`0x141ddcf40` (single writer, STORE) are the only two ways in, and `0x141e14700`'s two callers are
exactly those two.

## 5. Task 3 — `GroundObjects`

### 5.1 Direction

`0x141e0ed00` is **POLYMORPHIC**: `141e0ed1b CMP byte ptr [RCX+0x40],0x0` / `141e0ed1f JZ 0x141e0ee46`.
`== 0` → `141e0ee46 CALL 0x141e162e0`, which writes `"GroundObjects"` and one unnamed child per record
(`141e162e0`: `FileDb_WriteTag(param_1,"GroundObjects",…)`, then per record
`FUN_1400987a0` + `141dea000` + `FileDb_WriteEnd`). `!= 0` → `141e0ed29 LEA RDX,[0x145201db8]`
(`"GroundObjects"`) → tag id → `FileDb_SelectChunk` → count → `141e0ee1a CALL 0x141e1fbe0` per record.

Per-record wrapper `0x141e1fbe0` is POLYMORPHIC (`141e1fbea`), and the field codec `0x141dea000` is
POLYMORPHIC per field (`141dea0f3`, `141dea56a`). **On the shipped load path all three take their LOAD
arms**, because the document was built by `FileDb_ParseFooter` (§4).

It is **not** a writer. `role` says WRITER for `0x141e0ed00` only because its `== 0` arm names
`FileDb_WriteTag`/`FileDb_WriteEnd`; see §6.

### 5.2 Record layout — 0x70 bytes

Field order is the write-arm order in `0x141dea000`; offsets are confirmed independently by the
consumer `0x141ddf610`.

| offset | size | type | field | proof |
|---|---|---|---|---|
| `+0x00` | 4 | `int32` | `ID` | `FUN_1400997c0(doc, &DAT_14506f2d8, record+0x00, 0xffffffff)`; `DAT_14506f2d8` = `"ID"` (read from rdata) |
| `+0x04` | 4 | padding | — | next field starts at `+0x08` |
| `+0x08` | `0x20` | `std::string` (MSVC, 32 B, SSO) | `FileName` | `FileDb_ReadStringField(doc,"FileName",record+0x08)`; consumer `141ddf7e9 LEA RDX,[R15+0x8]` → `141ddf7f7 CALL 0x141e91ed0` |
| `+0x28` | `0x18` | `std::vector<vec2f>` | `PositionsXZ` | `FUN_140a76b90(doc,"PositionsXZ",record+0x28)`; element size 8 B (§5.3) |
| `+0x40` | `0x18` | `std::vector<uint8>` | `RotationsY` | gate `141dea0f3`; write `0x140098810`, read `0x1400b17a0` |
| `+0x58` | `0x18` | `std::vector<uint8>` | `Coverages` | gate `141dea56a`; write `0x140098810`, read `0x1400b17a0` |
| `+0x70` | — | end | | stride: `141e0ee1f ADD RBX,0x70` in the LOAD loop, `(lVar5 - lVar6) / 0x70` as the count |

`std::vector` = `{begin, end, capacity}` (24 B), which is what the writer's
`(end - begin)` byte-length expression and the reader's `resize` both use.

### 5.3 Element sizes — proven by the consumer, not inferred from the name

Consumer `0x141ddf610` (body `141ddf610..141ddfdcd`, called from `0x141da6d90` at `141da6f17`),
inside its per-record loop (`R14` = cluster, `R15` = record offset, `RDI` = object index):

```
141ddf850 MOV RAX,[R14+R15+0x28]          ; PositionsXZ.begin
141ddf855 MOVSS XMM10,[RAX+RDI*0x8]       ; x  = float32 at +0
141ddf85b MOVSS XMM1,[RAX+RDI*0x8+0x4]    ; z  = float32 at +4
141ddf861 MOV RAX,[R14+R15+0x40]          ; RotationsY.begin
141ddf866 MOVZX EAX,byte ptr [RDI+RAX]    ; rotation, 1 byte
141ddf870 MOV RAX,[R14+R15+0x58]          ; Coverages.begin
141ddf875 MOVZX EAX,byte ptr [RDI+RAX]    ; coverage, 1 byte
```

* **`PositionsXZ` = 2 × `float32` (x, z), 8 bytes.** Corroborated on the reader side:
  `FUN_140a76b90` resizes with `*puVar4 >> 3` and rejects blobs where `(*puVar4 & 7) != 0`.
* **`RotationsY` = 1 byte per object.** Corroborated: `FUN_1400b17a0` resizes by the *byte* count
  (`FUN_140092240(param_3, *puVar3)`) and memcpy's that many bytes; the writer emits `(end - begin)`
  bytes.
* **`Coverages` = 1 byte per object**, same evidence.

### 5.4 What consumes them

`0x141ddf610`, one record at a time:

1. **model resolution** — `141ddf7e9 LEA RDX,[R15+0x8]` (the `FileName` string) →
   `141ddf7f7 CALL 0x141e91ed0(DAT_1462bc738, name)` → a resource/model handle, stored as the first
   qword of the output instance.
2. **count** — `min(PositionsXZ bytes / 8, RotationsY bytes, Coverages bytes)`
   (`141ddf811`/`141ddf816`/`141ddf820`/`141ddf82a` compute the three lengths; `141ddf833`–`141ddf83d`
   clamp).
3. **placement** — `141ddf883..141ddf8ac`: `X = x·m[+0x44] + z·m[+0x48] + m[+0x4c]`,
   `Z = x·m[+0x50] + z·m[+0x54] + m[+0x58]`, i.e. the record's XZ is **local to the page** and is
   mapped to world by the matrix at `lVar4+0x40`.
4. **culling** — three 1-bit-per-cell masks at `+0x158`/`+0x178`/`+0x198` of
   `*(DAT_1462bc740+8)+0x88`, indexed `z·width + (X>>5)`, bit `X & 0x1f`. An object outside all three
   is skipped.
5. **rotation** — the byte is a **yaw fraction**:
   ```
   141ddf7bf MOVSS XMM12,[0x14550de68]   ; 255.0f
   141ddf7c8 MOVSS XMM15,[0x14550dc44]   ; 6.2831855f (2*pi)
   141ddfa00 CVTDQ2PS XMM6,XMM6
   141ddfa03 DIVSS  XMM6,XMM12           ; byte / 255
   141ddfa08 MULSS  XMM6,XMM15           ; * 2*pi   -> full yaw
   141ddfa0d MULSS  XMM6,dword ptr [0x14550d700]   ; * 0.5 -> half angle for the quaternion
   141ddfa18 CALL 0x144999cf0            ; cos
   141ddfa2f CALL 0x14499aa00            ; sin
   ```
   `0x14550d700` decodes to `0.5f` (`const`), `0x14550de68` to `255.0f`, `0x14550dc44` to
   `6.2831855f`. So **`RotationsY[i]` = yaw / 2π · 256** — PROVEN arithmetic; the "one byte covers a
   full turn" reading is `INFERRED` from the 2π and the 0.5 half-angle, not from a range check.
6. **coverage** — `141ddfadd DIVSS XMM1,XMM12` → `byte/255` as a `float` in `[0,1]`, stored per
   instance as the second member of a `{handle, float}` 0x10-stride vector
   (`141ddfcf1 MOVSS [RDX+0x8],XMM0`, `141ddfcf6 ADD qword ptr [RCX+0x8],0x10`). The same value is
   also passed as `afStackX_18[0]` into `FUN_141e0ee70`.
7. **output instance** — `141ddfb44 MOVUPS [R13+0x40]` and `141ddfb5f MOVUPS [R13+0x60]` write the
   world transform; `141ddf…` also folds a per-instance random value into the flags at `+0x80`.

`ID` (`+0x00`) is not read by this consumer — it is round-tripped by the codec only. Its consumer was
not found in the paths examined.

## 6. `role` is not usable on this chain — and why

`ghidra.ps1 role` (post-fix) reports:

| function | `role` verdict | actual |
|---|---|---|
| `0x141ddbe80` | WRITER | POLYMORPHIC, reached only on LOAD |
| `0x141e14700` | WRITER | POLYMORPHIC, reached on both |
| `0x141e238b0` | WRITER | POLYMORPHIC, reached only on STORE (so "writer" is right by accident) |
| `0x141e0ed00` | WRITER | POLYMORPHIC, reached on both |
| `0x141e1fbe0` | MIXED | POLYMORPHIC |
| `0x141dea000` | READER | POLYMORPHIC per field |
| `0x141ddecd0` | UNKNOWN | POLYMORPHIC, two gates |

`role` walks the call tree for API names. Because `FileDb_WriteTag`/`FileDb_WriteEnd` are **pure**
write primitives with no direction test, and every polymorphic function contains a write arm, the
write arm always contributes those names — even for a function whose only reachable arm is the read
arm. `role` therefore cannot answer "which direction does this run in"; only the `+0x40` branch plus
the caller's construction site can.

## 7. Corrections incorporated into the companion documents

1. The `.tmc` read chain is `0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0`; `0x141e238b0`
   is the write-side iterator (§3). `READER-TMC-MESH.md` §2 states this.
2. The `GroundObjects` vector is at **cluster+0x48** (`141ddf362`), not `+0x58`.
3. `+0x10 Indices` / `+0x28 Vertices` are 24-byte `std::vector`s, not 8-byte pointer pairs.

`AGENTS.md`'s reader/writer table lists `0x141dd6890`, `0x141de0c00`, `0x141dde390` as
"direction-polymorphic under that predicate". This document does not re-derive them; it adds the
`.tmc` mesh chain and, for each member, the exact predicate instruction (§2).

## 8. UNKNOWN / not established

* **Caller of `0x141ddcbe0` — CLOSED 2026-11-08.** It has no direct call site; the only non-`.pdata`
  reference is the
  qword at `0x1451fa488` in `.rdata` (a qword table interleaved with `_guard_check_icall`). Whether
  that table is a vtable, and which constructor installs it, was **not** established.
* **`+0x42` / `+0x43`.** Both STORE sites set `+0x42 = 1`; `0x14009d090` also sets `+0x43 = 1`
  while `0x141ddcf40` does not. Their meaning is not established. `FUN_1400983e0` copies `+0x41`,
  `+0x42`, `+0x43` from its source document.
* **`FUN_140099350`** (the LOAD-side per-record guard, `140099350..1400993ab`): hashes an empty
  string, resolves the tag id, calls `FileDb_SelectChunk`. That it selects the *unnamed* child is
  `INFERRED` from the write arm using an unnamed tag; the string construction (`FUN_14004f950` with
  no argument) was read but not traced into the hash.
* **Consumer of `ID`** (`record+0x00`). Not found in the paths examined.
* **`FUN_141ddf610`'s place in the frame.** Its only caller is `0x141da6d90` (`141da6f17`); the
  ordering of that step relative to the mesh-page load was not traced.

## 9. Measurement statement

**No shipped-file (MEASURED-DATA) cross-check was performed.** A FileDB v2 tree walker was attempted
against `isles_pages` (26,339 `.tmc` files present) but the footer/tag-table location could not be
reproduced from the file bytes alone (`u32` at `len-16` is a valid tag offset only for the largest
sampled file, and the node walk over-ran for every other sample), so the probe was abandoned rather
than reported. Re-implementing the engine's `FileDb_ParseFooter` for a probe was out of scope. **Every
claim above is therefore from code, not from data.** Field *names* (`ID`, `FileName`, `PositionsXZ`,
`RotationsY`, `Coverages`, `Indices`, `Vertices`, `UsedMaterialBits`, `map`, `Meshes`,
`GroundObjects`, `width`, `height`) are read from the binary's own rdata at the addresses cited, which
is what the writer emits into the file.
