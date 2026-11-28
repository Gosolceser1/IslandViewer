# Anno 117 — frame pass order / Present, and the terrain-LOD lead

Game: tool        Topic: ?
Status: current
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -
Target: `Anno117.exe`, image base `0x140000000`, sha256
`7a95636a8c8818e3e9be25d08753cc84ce64221e862f8f54a26afc4013493e6f`.
Project `ghproj_117a` (disposable copy), imported **without analysis** (`info` → `instructions 0`).
Every address below is nine hex digits and every claim was produced with
`py-query tools\annore\fn_inspect.py` (recover + disassemble from a real entry in one session), so
no listing was decoded from a mid-function start. Nothing in this document is carried over from
`Anno1800.exe`; the Anno 1800 predicate given in the brief is used only as a *shape to test against*
and is explicitly **not** adopted.

Section 0 records the three facts about this image that change how a negative result must be read.

---

## 0. Image facts that bound every scan below

| claim | evidence | label |
|---|---|---|
| The engine code lives in `.sdata` (`0x140001000`–`0x1453abfff`, 87 MB, `r-x`), the strings/vtables/constants in `.tls$` (`0x1453ac000`–`0x146c17fff`, 25 MB, `r--`), writable globals in `.idata` (`0x146c18000`–`0x147582fff`). | `inventory-117\sections.tsv` (PE section table) | CONFIRMED |
| A large `rwx` block `.didata` (`0x147978000`–`0x1576c6fff`, 265 MB) is also scanned as executable and contains byte sites that materialise real `.tls$` strings (e.g. `0x14a710f12 → "MaterialLODInfos"`). Code there was **not** analysed in this task. | `sections.tsv`; `refs` output below | CONFIRMED (existence), UNKNOWN (contents) |
| `.pdata` begins are reliable; recorded ends can fall inside a body, so extents below come from flow, and a body may cross several `.pdata` starts (chained/cold blocks). | rule 2 of `docs/RULES.md`; observed at `0x1423685e6`, `0x14236866e` | CONFIRMED |

Consequence: "not found" in this document means "not found in the `.sdata` code I disassembled and
in the byte-level reference scans that cover **all** executable+data blocks". It never means "absent
from the process".

---

## Part A — the terrain-LOD lead

### A.0 The lead as given

> the 117 scope string `Manager\TerrainManager.cpp` is referenced only from `FUN_1425fb200` at
> `0x1425fb62f`; find the LOD split test inside that function and its callees.

### A.1 There is exactly one materialisation site — CONFIRMED

`ghidra.ps1 --game 117 refs 0x145602400 0x145738c00` (one pass, rip-rel + `mov r64,imm64` + rel32 +
every 8-byte slot in the data blocks, `.pdata` sources excluded and flagged):

```
== refs to 0x145602400                    (D:\...\RenderEngine\Common\Manager\TerrainManager.cpp)
  0x1425fb62f  rip-rel op8d
  1 reference(s) outside .pdata
== refs to 0x145738c00                    (D:\...\GameSession\Manager\TerrainManager.cpp)
  0x142d2160f  rip-rel op8d
  1 reference(s) outside .pdata
```

* `0x145602400` — the **RenderEngine** `TerrainManager.cpp` — has one site, `0x1425fb62f`
  (`1425fb62f  LEA RAX,[0x145602400]`), inside `FUN_1425fb200`.
* The similarly named **GameSession** `TerrainManager.cpp` (`0x145738c00`) has one site,
  `0x142d2160f`, in a different subsystem. It is not used by this task and is not confused with the
  RenderEngine string anywhere below.

`FUN_1425fb200` is a real function start: `.pdata` `0x1425fb200..0x1425fb7ee` (1518 bytes, from
`pdata-117.tsv`); flow from `0x1425fb200` ends at `1425fb7ed INT3`. The disassembly used for this
document is 350 instructions, `0x1425fb200..0x1425fb7f0`.

### A.2 What `FUN_1425fb200` actually is — CONFIRMED: an async-job submission for `LoadMaterialSet`

It contains **no** geometry, no camera, and no LOD test. Instruction by instruction:

| address | instruction | meaning | label |
|---|---|---|---|
| `1425fb22f` | `MOV R13,[0x14735b590]` | `this` = the `rd3d::CTerrainManager` singleton | CONFIRMED |
| `1425fb25d`…`1425fb271` | `MOV word [RSP+0x40],AX` … `CALL 0x140395120` | copy the caller's `std::wstring` key (SSO layout inlined: length `+0x50`, capacity `+0x58`, inline buffer at `+0x40`) | CONFIRMED |
| `1425fb2c0`…`1425fb2e0` | `MOVZX R8D,word [R9]` … `ADD R9,0x2` / `JNZ` | lower-case the key in place (`cmova DX,R8W` against `0x19`, `LEA EDX,[R8+0x20]`) | CONFIRMED |
| `1425fb2e2` | `MOV EDX,0x5c` / `MOV R8D,0x2f` / `CALL 0x1403b4820` | replace `\` (0x5c) with `/` (0x2f) | CONFIRMED |
| `1425fb401` | `LEA RCX,[R13+0x290]` / `CALL 0x1423348e0` | look the key up in the manager's map at `CTerrainManager+0x290` | CONFIRMED |
| `1425fb4b8` | `CMP dword [RBX+0x218],0x0` / `INC dword [RBX+0x218]` | return the cached entry (refcount at `+0x218`) when present | CONFIRMED |
| `1425fb4d4` | `MOV ECX,0x220` / `CALL 0x144f79c90` | otherwise `operator new(0x220)` | CONFIRMED |
| `1425fb61f` | `MOV dword [RSP+0x70],0x7e6` | job descriptor immediate **2022** | CONFIRMED (value); INFERRED (that it is the source line, matching the `.cpp` string beside it) |
| `1425fb627` | `MOV dword [RSP+0x74],0x10` | second job descriptor immediate **16**, purpose UNKNOWN | CONFIRMED (value), UNKNOWN (meaning) |
| `1425fb62f` | `LEA RAX,[0x145602400]` | the `TerrainManager.cpp` path — the site the lead pointed at | CONFIRMED |
| `1425fb63b` | `LEA RAX,[0x145603590]` | `const struct rd3d::MaterialSet *__cdecl rd3d::CTerrainManager::LoadMaterialSet(const std::wstring &, const bool)` | CONFIRMED |
| `1425fb6dc` | `CALL 0x1426697e0` | submit the job (descriptor + `this` + key) | CONFIRMED |

So the string the lead found is the *source file of the job being submitted*, next to the
`LoadMaterialSet` signature string, i.e. this function is the task wrapper for
`CTerrainManager::LoadMaterialSet`, not the terrain renderer.

### A.3 No LOD split test inside it — CONFIRMED, measured

`q117_str_fn.py 0x1425fb200` (disassembles the body from the entry and counts
`COMISS/COMISD/UCOMISS/UCOMISD/VCOMISS/VCOMISD/MAXSS/MINSS/MAXSD/MINSD/CMPSS/CMPSD/VCMPSS/VCMPSD`):

```
== 0x1425fb200  1425fb200..1425fb7f0  instr=350
    float-compare/max/min instructions: 0
```

There is no floating-point compare, max or min anywhere in the function, therefore no size/distance
comparison and no floor/ceiling clamp. This is a count, not a reading.

### A.4 Callee census — CONFIRMED, 15 direct callees, 1615 instructions, 3 float compares

Every direct `CALL` target in `FUN_1425fb200`, measured the same way (one level deep):

| callee | caller site | instructions | float compares | role (label) |
|---|---|---|---|---|
| `FUN_140395120` | `1425fb271`, `1425fb570` | 80 | 0 | `std::wstring` assign (CONFIRMED: SSO fields) |
| `FUN_1403b4820` | `1425fb2f2` | 67 | 0 | `\`→`/` replace (CONFIRMED: `EDX=0x5c`,`R8D=0x2f`) |
| `FUN_145243c30` | `1425fb369` | 110 | 0 | 256-entry byte table init (`MOV R8D,0x100`, `MOV byte [RBP+RAX+0xd0],0x1`) |
| `FUN_145243590` | `1425fb493` | 200 | 0 | string erase/splice helper |
| `FUN_1423348e0` | `1425fb408` | 56 | 0 | map `find` on `+0x290` |
| `FUN_1423f70b0` | `1425fb4c4` | 301 | 0 | constructor of the cached `MaterialSet` entry |
| `FUN_1423cb910` | `1425fb510` | 28 | 0 | sub-object constructor |
| `FUN_144f79c90` | `1425fb4d9` | 21 | 0 | `operator new` |
| `FUN_142669520` | `1425fb593` | 190 | **3** | map insert (see below) |
| `FUN_1403af380` | `1425fb5a4`,`5bd`,`5d0` | 60 | 0 | string clone |
| `FUN_1403b1740` | `1425fb651` | 57 | 0 | string concat/format for the descriptor |
| `FUN_1426697e0` | `1425fb6dc` | 382 | 0 | job submit |
| `FUN_1403966d0` | `1425fb755`,`762`,`76f` | 33 | 0 | `std::wstring` destructor |
| `FUN_144f79a14` (called as `0x144f79a40`) | `1425fb7b0` | 14 | 0 | `operator delete` |
| `FUN_144f98594` | `1425fb7e8` | 16 | 0 | invalid-parameter trap |

The three float compares are all in the `std::unordered_map` insert path and are **not** a geometry
test:

```
1426696a3  VDIVSS XMM0,XMM1,XMM0
1426696a7  VCOMISS XMM0,XMM2          ; bucket load
1426696ab  JBE 0x142669771
1426696b1  VDIVSS XMM0,XMM1,XMM2
1426696b9  VROUNDSS XMM1,XMM1,XMM0,0x2 ; ceil()
1426696d3  VCOMISS XMM1,XMM0
```

`FUN_142669520` also materialises the string `unordered_map/set too long` (`0x14549e9b8`), which
fixes its identity. Label: CONFIRMED (the compares compute a bucket count / rehash threshold — the
`VDIVSS` + `VROUNDSS …,0x2` sequence is the MSVC `_Rehash` bucket computation).

**Scope of the claim:** one level deep. The transitive tree behind `FUN_1423f70b0` (the
`MaterialSet` constructor) and `FUN_1426697e0` (the job submit path) was not walked. A `MaterialSet`
describes material state, not node geometry, so a terrain LOD split there is improbable — but that
is an argument, not a measurement, and is labelled INFERRED.

### A.5 Where 117's terrain LOD actually lives — what the searches did find

None of this is a projected-size test; it is reported because it is what a viewer has to reproduce.

**(a) The LOD *inputs* are named data fields, and each has one reader — CONFIRMED.**

`ghidra.ps1 --game 117 refs <string>`:

| field string | address | materialisation sites | containing function |
|---|---|---|---|
| `LODDistances` | `0x1455ca4e8` | `1422f4e81`, `1422f5094` | `FUN_1422f4d10` (1171 B) |
| `LODBias` | `0x1455ca4f8` | `1422f4e5b` | `FUN_1422f4d10` |
| `LODMinDistances` | `0x1455c5df8` | `1422a5c6f`, `1422a5ec3` | `FUN_1422a5ac0` (1819 B) |
| `LODAreas` | `0x1455c5e10` | `1422a5b5b` | `FUN_1422a5ac0` |
| `LOD%d` | `0x1455c5e08` | `1422a5b93`, `1422a5cbf`, `1422f4ec4` | the two readers above |
| `MinLODLevel` | `0x1455eaf38` | `1424a81c6` | `FUN_1424a8180` (178 B) |

Those functions are XML/settings *readers*, not compares: they store from a named field into a struct
offset. For example `FUN_1424a8180` is

```
1424a819d  LEA RAX,[0x1455cb9a0]   ; "Conditions"
1424a81ad  LEA R8,[RDI + 0x18]
1424a81c1  CALL 0x140433230       ; read field -> [struct+0x18]
1424a81c6  LEA RAX,[0x1455eaf38]   ; "MinLODLevel"
1424a81d6  LEA R8,[RDI + 0x20]
1424a81ea  CALL 0x140433230       ; read field -> [struct+0x20]
1424a81ef  LEA RAX,[0x1455eaf48]   ; "IsDistanceDependent"
1424a81ff  LEA R8,[RDI + 0x24]
1424a8213  CALL 0x140405620       ; read field -> [struct+0x24]
```

so 117 carries a per-object triple `{MinLODLevel, IsDistanceDependent}` (offsets `+0x20`, `+0x24` of
that record, CONFIRMED by the store targets). `IsDistanceDependent` is the only 117-side evidence
that a distance-driven LOD exists at all; **its consumer is not identified** (see A.6).

**(b) The terrain node key carries the LOD level explicitly — CONFIRMED.**

`FUN_1423edce7` (`.pdata` start `0x1423edce7`, 1296 instructions by flow) decodes a packed node key
and then loads mesh clusters for it:

```
1423ee47f  SHR R12D,0x16        ; level  = (key >> 22)
1423ee483  AND R12D,0xf         ;         & 0xF   -> 4 bits, 0..15
1423ee487  SHR EBX,0xb          ; y      = (key >> 11)
1423ee490  AND EBX,0x7ff        ;         & 0x7FF -> 11 bits
1423ee49b  AND ESI,0x7ff        ; x      =  key       & 0x7FF -> 11 bits
1423ee522  CALL 0x1423e73b0     ; CTerrainMeshClusterTree::LoadMeshCluster(x, y, level, 1, 0)
1423ee6c1  CALL 0x1423e73b0     ; same function, second node
```

`0x1423e73b0` is `LoadMeshCluster`: its own signature string
`void __cdecl rd3d::CTerrainMeshClusterTree::LoadMeshCluster(unsigned int,unsigned int,unsigned int,bool,bool)`
is at `0x1455e3de0` and has exactly one materialisation site, `0x1423e754a` (`.pdata`
`0x1423e73b0..0x1423e76cc`, 796 B → CONFIRMED `.pdata` start, name CONFIRMED from that string).

The 4-child helper `FUN_1423ef84d` (`.pdata` `0x1423ef84d..0x1423ef91e`, 209 B) calls
`LoadMeshCluster` four times at `0x1423ef882/0x1423ef8af/0x1423ef8db/0x1423ef905`, computing child
coordinates with `SHRX EDX,ESI,EAX` / `SHRX R8D,EBX,EAX` where `EAX = [R15+0x128]` — i.e. the node
coordinate is shifted by a per-tree shift field, and the level argument is `EBP` (live-in, so this
block is a split chunk of its parent, not a self-contained function; `ADD RSP,0x38`/`RET` at
`0x1423ef91e` explains the `.pdata` entry).

So in 117 the level is **an argument of the node**, decoded from a 4-bit key field, and the cluster
loader receives it. There is no point on this path where a projected size is converted to a level.

**(c) The two float compares on that path are booleans, not a level — CONFIRMED.**

`FUN_1423edce7` has exactly 6 float compares (measured). Two use constants:

```
1423ee4b7  CALL 0x1423eeef0                 ; returns a float in XMM0
1423ee4bc  VMOVAPS XMM6,XMM0
1423ee4c0  VMOVSS XMM0,[0x14638c4c8]        ; = 1.0f   (const: bytes 00 00 80 3f)
1423ee4c8  VCOMISS XMM0,XMM6
1423ee4cc  JNC 0x1423ee4d8                    ; taken when 1.0 >= metric
1423ee4ce  MOV byte [RSP+0x43],0x0
1423ee4d3  TEST R12D,R12D                   ; level != 0 ?
1423ee4d6  JNZ 0x1423ee4dd
1423ee4d8  MOV byte [RSP+0x43],0x1
1423ee4dd  VCOMISS XMM6,[0x14638c830]       ; = 2.0f   (const: bytes 00 00 00 40)
1423ee4e5  SETNC R14B                       ; flag = (metric >= 2.0)
```

and their results are folded into a **flags dword**, not into a level:

```
1423ee439  MOV EAX,0x4
1423ee43e  TEST R12B,R12B
1423ee441  CMOVNZ R15D,EAX     ; flags |= 4
1423ee44f  OR R15D,0x1         ; flags |= 1
1423ee45f  OR R15D,0x2         ; flags |= 2
1423ee46c  OR R15D,0x8         ; flags |= 8
```

Branch order at the 1.0 compare: `VCOMISS` then `JNC` (jump when `1.0 >= metric`); at the 2.0
compare: `VCOMISS` then `SETNC` (flag when `metric >= 2.0`). The remaining four compares
(`1423ee0a5`, `1423ee0e0`, `1423eec62`, `1423eecb6`) are register-vs-register and were not
characterised. The float returned by `FUN_1423eeef0` is built from a grid bitmask test
(`BT EAX,EDX` at `1423eef87`/`1423eefd1` over `[R10+0x68]`, grid width `+0x58`, height `+0x5c`,
stride `+0x60`) plus `(v1 - v2) * [0x14638c1ec] + (float)([RSI+8] << level)`
(`1423eefe1`…`1423eeffb`): a neighbour/edge offset, not a projected size. INFERRED (the arithmetic
is CONFIRMED; the *name* of the quantity is not in the binary).

### A.6 The LOD split test itself — NOT FOUND

Searches actually run (so the next agent does not repeat them):

1. `refs` of the six LOD field-name strings in A.5 → 10 sites, all readers, none a compare.
2. `refs` of `MaterialLODInfos` (`0x1455cb438`) → **1 site: `0x14a710f12`, inside `.didata`
   (265 MB `rwx`)**, a block not analysed in this task.
3. `refs` of the `LoadMeshCluster::<lambda_3>` string (`0x1455e3d70`) → 1 site `0x14aac5a04`, also
   `.didata`; `refs` of `rd3d::CRenderInterface::ProcessSessionCreateTerrain` (`0x1455c8fa8`) → 1
   site `0x14a5ad7dc`, also `.didata`.
4. Float-compare census of every reachable `.sdata` function named in this document
   (`FUN_1425fb200` + 15 callees, `FUN_1423edce7`, `FUN_1423ef84d`, `FUN_1422b67b0`,
   `FUN_1422b5b50`, `FUN_142368580`, `FUN_142368710`) → the only constant compares found are the
   1.0/2.0 pair in A.5(c) and the reinterpretation of the returned offset. No compare feeds a level.
5. `MINSS`/`MAXSS`/`MAXSD`/`MINSD` count inside `FUN_1423edce7` → **0**. So the "floor/ceiling
   clamp" the brief asks about does **not** exist on the terrain node path in 117 — not as a
   float clamp. The only level bound seen is structural: the level field is 4 bits (`AND R12D,0xf`,
   `1423ee483`), i.e. 0..15, and `MinLODLevel` (`0x1455eaf38`) is a *stored setting* whose consumer
   was not found.

Therefore, for Anno 117, on the evidence available: the terrain LOD is **not** selected by an
Anno-1800-style projected-size `COMISS` against 1.0 with floor/ceiling fields. It is a 4-bit level
carried in the node key and passed to `LoadMeshCluster`; the two constant compares on that path
(1.0f at `0x14638c4c8`, 2.0f at `0x14638c830`) produce stitching/visibility **flags**, and any
distance-driven choice is behind code in `.didata` (leads 2–3) or behind the unidentified consumer
of `IsDistanceDependent` (A.5(a)).

What is still needed to close it: a runtime check (read-only) of `LoadMeshCluster`'s third argument
against the camera distance on a live session, or an analysis of the `.didata` block — both outside
this task.

---

## Part B — frame pass order and `IDXGISwapChain::Present`

### B.1 Names — CONFIRMED, all from 117's own `.tls$` strings

| function | name string | site that loads it | `refs` count for that string |
|---|---|---|---|
| `FUN_1422b6180` | `rd3d::CRenderEngine::BeginFrame` @ `0x1455c7aa8` | `1422b626a  LEA RAX,[0x1455c7aa8]` | 1 |
| `FUN_1422b5b50` | `rd3d::CRenderEngine::PrepareNextFramePass` @ `0x1455c7b90` (+ `Failed to reserve backbuffer` @ `0x1455c7bc0`) | `1422b5c31` | 1 |
| `FUN_1422c8890` | `rd3d::CRenderInterface::BeginFrame` @ `0x1455c8d40` | `1422c89c5`, `1422c8aff` | 2 (both in `FUN_1422c8890`) |
| `FUN_1422c8c20` | `rd3d::CRenderInterface::EndFrame` @ `0x1455c8a98` | `1422c8c92` | 1 |

Caveat on `FUN_1422b6180`: the `LEA` at `0x1422b626a` sits inside a *one-shot* block
(`CMP byte [RSI+0x3be],0` / `JZ` at `1422b61eb`, then `MOV byte [RSI+0x3be],1` at `1422b6349`) that
stores the pointer into `[[0x14735a898]+0xa8]` with `dword [[0x14735a898]+0xa0] = 5`
(`1422b6271`, `1422b6278`) and then calls `FUN_14056c170`/`FUN_1403daff0`. That is a profiler scope
*registration*, so the string proves the engine's own name for the method; the functional reading of
the body in B.2 is INFERRED from the dispatch pattern.

### B.2 `CRenderEngine::BeginFrame` — what it dispatches — CONFIRMED call sites

The engine object (`RSI`/`RDI` in the body, singleton `0x14735a898`) owns a fixed array of **49 pass
slots** at `+0x90` (`0x188` bytes: `1422b61f8 LEA RBX,[RSI+0x90]`, `1422b61ff LEA RDI,[RBX+0x188]`)
and a vector at `+0x240`..`+0x248`.

| site | instruction | dispatches |
|---|---|---|
| `1422b621b` | `CALL [RAX+0x30]` | each of the 49 slots; a `false` return aborts the frame (`1422b621e TEST AL,AL` / `JZ 0x1422b6350`) |
| `1422b6495` | `CALL [RAX+0x48]` (`RCX = self`) | self virtual call |
| `1422b65e6` | `CALL [RAX+0x28]` | each element of the vector `[self+0x240]..[self+0x248]` (`1422b65d3 MOV RDI,[RSI+0x248]`, `1422b65da MOV RBX,[RSI+0x240]`) |
| `1422b660f` | `CALL [RAX+0x78]` | 49 slots (`EDI=0x31`) |
| `1422b663b` | `CALL [RAX+0x80]` | 49 slots |
| `1422b6659` | `CALL [RAX+0x50]` (`RCX = self`) | self virtual call |

`BeginFrame` ends with `1422b678f JMP 0x1424709e0` (a queue flush tail-call). **There is no Present
in `BeginFrame`.**

### B.3 The pass executor — CONFIRMED: `FUN_1422b7cb0`

`FUN_1422b7cb0` has exactly one caller: `0x1422b6ab3`, which sits between the scope-begin
`1422b6a9b LEA RDX,[0x1455c7a28]` (`EXECUTE_RENDER_PASSES`) and the scope-end
`1422b6ab9 CALL 0x1422a8060`. The executor body (`.pdata` `0x1422b7cb0..0x1422b7f00`, 140 instr):

```
1422b7dce  MOV RBP,[RDI + 0x278]      ; end   of the per-frame pass-index list
1422b7dd5  MOV RSI,[RDI + 0x270]      ; begin of the per-frame pass-index list  (1 byte per entry)
1422b7ddc  CMP RSI,RBP / JZ 0x1422b7eb2
1422b7de5  MOV RBX,[RDI + 0x258]      ; pass-pointer array begin
1422b7dec  MOVZX ECX,byte [RSI]       ; index
1422b7def  MOV RAX,[RDI + 0x260]      ; pass-pointer array end
1422b7df9  SAR RAX,0x3 / CMP RCX,RAX / JNC skip          ; bounds check (8-byte stride)
1422b7e06  MOV RBX,[RBX + RCX*0x8]    ; pass object
1422b7e0d  JZ skip                    ; null pass
1422b7e13  CMP byte [RBX+0x8],0 / JZ skip                ; inactive stage index
1422b7e23  CALL [RAX + 0x38]          ; pass->prepare()
1422b7e2c  CMP dword [RDI+0x2a0],-0x1 / JZ ...
1422b7e35  TEST byte [RDI+0x81],0x1
1422b7e54  CALL [RAX + 0x58]          ; pass->begin(?)   returns a context; null -> skip
1422b7e63  CALL 0x1422b8090           ; execute(this, EDX = stage = [RBX+0x8])
1422b7e68  CMP byte [RBX+0x8],0x1 / JNZ ...              ; stage 1 also flushes
1422b7e83  CALL 0x1424709e0           ;   [[0x14735b620]+0xa0]
1422b7e8b  CALL 0x1424709e0           ;   [[0x14735b620]+0xa8]
1422b7ea3  CALL [RAX + 0x60]          ; pass->end()
1422b7eb2  MOV RAX,[RDI + 0x240] / MOV RBX,[RAX]         ; after the loop: first pass
1422b7ef8  JMP qword [RAX + 0x58]                        ; tail-dispatch +0x58 on it
```

So the executor iterates a **byte index list** (`+0x270`..`+0x278`), resolves each index through the
pass-pointer array (`+0x258`..`+0x260`, 8-byte stride), and dispatches in the order
`+0x38` → `+0x58` → `0x1422b8090` → `+0x60`. The call sites are CONFIRMED; the slot *names*
(prepare/begin/execute/end) are INFERRED from that order and from the arguments — the binary does
not name them.

### B.4 Present — CONFIRMED call site, slot and arguments

`FUN_142368580` (`.pdata` start `0x142368580`; body by flow `0x142368580`–`0x1423686a7`, crossing the
`.pdata` starts `0x1423685e6` and `0x14236866e`, which are chained blocks of the same body):

```
142368586  CMP qword [RCX + 0x1b8],0x0        ; no swap-chain wrapper -> return
1423685c2  CMP EAX,0x1
1423685c7  CMP EAX,0x2                        ; [this+0x29c] state machine
1423685ed  MOV RAX,[0x14735b640]              ; frame-generation / anti-lag object
1423685f4  MOV RCX,[RAX + 0x80]
1423685fb  CMP byte [RCX + 0x65],0x0
142368601  MOV RDX,[0x1474f54b8]
142368608  MOV RCX,[RCX + 0x8]
14236860c  MOV EDX,dword [RDX + 0x338]        ; present id / frame index
142368612  CALL qword [0x1453ad700]           ; IAT slot of xefgSwapChainSetPresentId  (import)
142368618  MOV RDX,[RBX + 0x1b8]              ; RDX = swap-chain wrapper
14236861f  MOV RCX,[RDX + 0x38]               ; RCX = IDXGISwapChain*        (arg 0 = this)
142368623  MOV R8D,[RDX + 0x44]               ; R8D = Flags                  (arg 2)
142368627  MOV EDX,[RDX + 0x40]               ; EDX = SyncInterval           (arg 1)
14236862a  MOV RAX,[RCX]                      ; vtable
14236862d  CALL qword [RAX + 0x40]            ; <<<<<<  Present(SyncInterval, Flags)
142368630  MOV R9,[0x1473790e0] / LEA R8,[0x1473790e0]
14236863e  MOV ECX,EAX / LEA RDX,[0x1458da918]   ; "retcode"
142368649  CALL R9                            ; record the HRESULT
142368652  LEA EAX,[RDI - 0x87a0001]
142368658  MOV EDX,0x2
14236865d  CMP EAX,0x1
142368660  CMOVA ECX,EDX                      ; status = 2 unless hr in {0, 0x87A0001, 0x87A0002}
142368668  MOV [RBX + 0x2a0],ECX
14236866e  MOVZX EAX,byte [RBX + 0x2c4] / TEST AL,AL / JNZ ...
142368679  CMP dword [RBX + 0x2a0],0x2 / JNZ 0x1423686a2
142368685  LEA RDX,[0x1455ec008]              ; "Present failed"
14236869b  JMP qword [RAX + 0xa8]             ; log-and-return tail
```

Facts:

* **Call site** `0x14236862d`, `CALL qword ptr [RAX+0x40]`, inside `FUN_142368580`.
* **Slot `+0x40` = `IDXGISwapChain::Present`.** Evidence from the operands, not from a layout guess:
  `RCX` = interface, `EDX` = `u32` from `[wrapper+0x40]`, `R8D` = `u32` from `[wrapper+0x44]` — the
  exact `Present(UINT SyncInterval, UINT Flags)` signature — and the returned HRESULT is compared
  against `0x087A0001`/`0x087A0002` (`DXGI_STATUS_OCCLUDED` / `DXGI_STATUS_CLIPPED`), which only
  `Present`/`Present1` return. This agrees with the standard `IDXGISwapChain1` slot arithmetic
  (`IUnknown` 0x00/0x08/0x10, `IDXGIObject` 0x18–0x30, `GetDevice` 0x38, `Present` 0x40). Label:
  CONFIRMED for the call and the operands; the slot *index* is CONFIRMED by the interface layout
  used by Windows (`dxgi.h`), not by a dumped live vtable.
* **SyncInterval / Flags values:** they are read from the wrapper (`[wrapper+0x40]`,
  `[wrapper+0x44]`), so they are runtime values. The writer of that wrapper was not located →
  **UNKNOWN**, and no value is asserted here. The wrapper itself is at `[this+0x1b8]`, the interface
  at `[wrapper+0x38]`.
* **Frame-generation hook:** `xefgSwapChainSetPresentId` (IAT slot `0x1453ad700`, per
  `inventory-117\imports.tsv`) is called at `0x142368612`, three instructions before `Present`.
  CONFIRMED.

### B.5 How `Present` is reached, and the frame order — CONFIRMED

`FUN_1422b67b0` (`.pdata` `0x1422b67b0..0x1422b6ec2`, 433 instructions) contains all four stage
markers; the strings are UTF-16 at consecutive addresses, each materialised once:

| # | marker site | string | what runs in that scope |
|---|---|---|---|
| 1 | `1422b6a9b LEA RDX,[0x1455c7a28]` | `EXECUTE_RENDER_PASSES` (`0x1455c7a28`) | `1422b6ab3 CALL 0x1422b7cb0` — the pass executor of B.3 |
| 2 | `1422b6af0 LEA RDX,[0x1455c7a10]` | `POST_RENDER` (`0x1455c7a10`) | 49-slot loop `1422b6b10..1422b6b29`, `CALL [RAX+0x98]` |
| 3 | `1422b6b31`…`1422b6b54` | — | loop over `[+0x240]..[+0x248]`, `CALL [RAX+0x38]` per element |
| 4 | `1422b6b56 LEA RDX,[0x1455c7a00]` | `RESET` (`0x1455c7a00`) | 49-slot loop `1422b6b72..1422b6b8b`, `1422b6b7d CALL [RAX+0xa0]` — **Present is dispatched here** |
| 5 | `1422b6c88 LEA RDX,[0x1455c79f0]` | `PRESENT` (`0x1455c79f0`) | frame-limit/wait: `1422b6caa MOV EAX,[RDI+0x218]`, `1422b6cb0 AND EAX,0x80000`, `1422b6ce7 MOV [0x14735b558+0xf8],EAX`, `1422b6cf5 CALL [RAX+0x78]` with `EDX=5` |

`0xa0` really is the Present wrapper: the qword at **`0x1455d30b8` holds `0x142368580`** (read
directly from the data block; the same table also holds a second, chained entry `0x1455d30c0 →
0x1423686b0`). Taking the first code pointer of that run, `0x1455d3018`, as the table base makes this
slot **`+0xa0`**; the base is INFERRED from the table shape, the stored pointer is CONFIRMED.

Higher-level order (each arrow is a `call rel32`):

```
FUN_1422c8890  CRenderInterface::BeginFrame
   └─ 1422c898a  CALL 0x1422b6180        CRenderEngine::BeginFrame      (49 slots +0x30, self +0x48,
                                                                        vector +0x28, slots +0x78/+0x80,
                                                                        self +0x50)
FUN_1422c8c20  CRenderInterface::EndFrame
   └─ 1422c928f  CALL 0x1422b67b0
        ├─ EXECUTE_RENDER_PASSES -> 0x1422b7cb0   (pass executor, per B.3)
        ├─ POST_RENDER        -> 49 × +0x98
        ├─ vector [+0x240..]  -> +0x38 each
        ├─ RESET              -> 49 × +0xa0   ==> 0x142368580 (presenter) -> PRESENT 0x14236862d
        └─ PRESENT            -> frame limiter (0x1422b6cf5 [RAX+0x78], EDX=5)
```

so the frame order is **BeginFrame → execute render passes → post-render → reset/present-loop →
present/frame-limit**, and `Present` sits **after** the whole pass list (both the fixed 49-slot array
and the dynamic `+0x240` vector) and before the frame limiter. CONFIRMED at the call-site level;
the *grouping* of slots under the `RESET` marker is CONFIRMED (the loop lies between the
`0x1422b6b56` scope-begin and the scope-end `CALL 0x1422a8060` at `0x1422b6b8d`).

### B.6 Corrections to the brief

* **The `+0x58` slot is not `Present1`.** In the `IDXGISwapChain`/`IDXGISwapChain1` vtable, `+0x58`
  is `GetFullscreenState`; `Present` is `+0x40` and `Present1` is `+0xb8`. 117 calls `+0x40` here
  (B.4). `Present1` was **not found** on the traced frame path: the only swap-chain call in
  `FUN_142368580`…`0x1422b67b0` is `0x14236862d`. Image-wide, a `FF /2 [reg+disp32=0xb8]` byte scan
  found 260 raw candidates / 147 instruction-aligned ones — a count, not a classification, so this
  document does **not** claim there is no `Present1` anywhere.
* **"the interesting reference is `0x1422b626a`"** is the `LEA` of the `BeginFrame` scope string
  (B.1), not a call into a pass executor. The executor is reached from `EndFrame`, not from
  `BeginFrame`.
* The task's "pass executor iterates and dispatches passes" is CONFIRMED, but it iterates an
  **index list into a pointer array**, not a linked list of passes (B.3).

### B.7 Open items (labelled, not guessed)

* Writer of the swap-chain wrapper fields `+0x40` (SyncInterval) and `+0x44` (Flags) → UNKNOWN, so
  the configured present parameters are unknown. Next step:
  `py-query tools\annore\find_field_sites.py <wrapper global> 44 --store` once the wrapper's
  allocator site is found from `[this+0x1b8]`'s constructor.
* `CALL [RAX+0x108]` at `0x1422b6c16` on `[0x14735b620]` (`EDX=0`, `R8D=0`, stack byte
  `[engine+0x3c0]`), between the `RESET` loop and the `PRESENT` marker → identity UNKNOWN.
* Semantic names of slots `+0x30/+0x38/+0x48/+0x50/+0x58/+0x60/+0x78/+0x80/+0x98/+0xa0` → INFERRED
  from order only.
* The 49-entry array at `engine+0x90`: whether the presenter is a member of it or the whole array is
  one class cannot be settled from one call site; the dispatch at `0x1422b6b7d` is what is CONFIRMED.

---

## Failed / bounded scans, with counts (rule 8)

| # | scan | result |
|---|---|---|
| 1 | `refs 0x145602400` (all executable+data blocks) | 1 site, `0x1425fb62f`, 0 in `.pdata` |
| 2 | `refs 0x145738c00` (GameSession `TerrainManager.cpp`) | 1 site, `0x142d2160f` |
| 3 | `refs` of 6 LOD field strings (`0x1455ca4e8`, `0x1455ca4f8`, `0x1455c5df8`, `0x1455c5e08`, `0x1455c5e10`, `0x1455eaf38`) | 10 sites, all field readers, 0 compares |
| 4 | `refs 0x1455cb438` (`MaterialLODInfos`) | 1 site, `0x14a710f12`, in `.didata` — not analysed |
| 5 | `refs 0x1455e3d70` (LoadMeshCluster lambda) | 1 site, `0x14aac5a04`, in `.didata` |
| 6 | `refs 0x1455c8fa8` (`ProcessSessionCreateTerrain`) | 1 site, `0x14a5ad7dc`, in `.didata` |
| 7 | float-compare census, 350 + 1615 + 1296 + 209 + 433 + 109 + 68 + 257 instructions | 9 compares total; 3 are the `unordered_map` bucket math in `FUN_142669520`, 6 are in `FUN_1423edce7` (2 constant, 4 register), **0** elsewhere |
| 8 | `MINSS/MAXSS/MINSD/MAXSD` inside `FUN_1423edce7` | 0 — no float floor/ceiling clamp on that path |
| 9 | `FF /2 [reg+0xa0]` byte scan, image-wide | 335 raw / 219 instruction-aligned; only `0x1422b6b7d` (frame) and `0x1422b5d85` matter here; the rest unclassified |
| 10 | `FF /2 [reg+0xb8]` byte scan, image-wide | 260 raw / 147 instruction-aligned, unclassified — **no `Present1` claim made** |
| 11 | `refs 0x1425fb200`'s 15 direct callees | 0 float compares except #7 |

## Reproduce

```
cd C:\Users\vadim\Desktop\IslandEditor-Old
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 refs 0x145602400 0x145738c00
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 py-query tools\annore\fn_inspect.py --entry 0x1425fb200
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 const 0x14638c4c8 0x14638c830
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 py-query tools\annore\fn_inspect.py --entry 0x1422b67b0
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 py-query tools\annore\fn_inspect.py --entry 0x1422b7cb0
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 py-query tools\annore\fn_inspect.py --entry 0x142368580
powershell -File tools\annore\ghidra.ps1 --project ghproj_117a --game 117 py-query tools\annore\q117_vtslots.py 0x1455d2f80 0x1455d3120
```

Two small scripts used here live outside the repo (they are not tools, just queries):
`%TEMP%\opencode\annore\q117_str_fn.py` (per-function `.tls$` string list + float-compare census),
`q117_vtslots.py` (qwords in a data range with the function each points at),
`q117_indirect_calls.py` (instruction-aligned `CALL [reg+disp32]` sites).

**Next action, in one line:** run
`py-query tools\annore\fn_inspect.py --entry 0x1423eeef0` and then
`--entry 0x1423edce7`, and classify the four remaining register-to-register `VCOMISS`
(`0x1423ee0a5`, `0x1423ee0e0`, `0x1423eec62`, `0x1423eecb6`) — if any of them feeds the level
argument of `LoadMeshCluster` instead of the flags dword, the 117 LOD split is on that path after
all and this document's A.6 must be revised.
