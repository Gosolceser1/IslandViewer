# Anno 117 — model LOD, mesh-page budget, and the `DAT_1474f56c8+0x128` memory value

Game: tool        Topic: ?
Status: current
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -
Scope: three independent questions, all answered from `Anno117.exe` (117 only — no Anno 1800 value,
offset or name is carried over). Every claim is one of **CONFIRMED** (instruction + data agree),
**INFERRED** (fits the data, the proving code was not found — the gap is named) or **NOT FOUND**
(the scans that were run are named). Nothing else.

| item | result |
|---|---|
| 1. object LOD | name provenance confirmed; `InitLOD` = per-level LOD-object creation + resident-byte accounting (60 MiB cap, `0x3c00000`); the LOD ladder lives in the model config: **5 levels**, distances read as floats and **squared at load** into parallel arrays; `LoadModelObjectLOD` gates on a per-object presence bitmask and the level is consumed by `FUN_1424b3690` |
| 2. mesh page byte budget | 3-in-flight throttle re-confirmed at `[[0x14735b590]+0x168]+0x2c` (imm `3`); page bytes accumulate in the same object at **`+0x28`** (`ADD dword ptr [RBX+0x28],EDX`); **no 80 MiB-class immediate exists anywhere in 117's render code** — the cap is a config field (`TerrainCacheSizeFactor`), the exact base is **NOT FOUND** |
| 3. `DAT_1474f56c8+0x128` | **CONFIRMED: the selected adapter's `DXGI_ADAPTER_DESC.DedicatedVideoMemory`, u64, bytes** — written by the render-device init from an enumerated adapter record, which is itself built from a `GetDesc` result |

Environment: project `ghproj_117b` (disposable copy), program `Anno117.exe`,
sha256 `a95636a8c8818e3e9be25d08753cc84ce64221e862f8f54a26afc4013493e6f` (as printed by
`ghidra.ps1 info`), imagebase `0x140000000`, functions 208,384, **instructions 0** (no analysed
listing — every body below was decoded from a real entry point with `tools\annore\fn_inspect.py`,
never from a mid-function address).

---

## 0. Evidence rules applied here

1. **No listing.** `disasm` from a non-entry address was never used. Each function was decoded from
   its `.pdata` begin (`python -I tools\annore\pe_unwind.py <exe> <rva>`) or from a `CALL` target
   that the caller proves is an entry.
2. **`.pdata` end is unreliable, and absence is not absence of a function.** Two functions below
   (`0x1423e6280`, `0x1423e6000`, `0x1449f0e60`) have **no** `RUNTIME_FUNCTION`; they are reached by
   `CALL`/`JMP` and were decoded with `fn_inspect.py --entry`. One `.pdata` region (`0x1423e6090`)
   was found to be *two* functions: the recorded end (`0x1423e6211`) is a `RET`, and `0x1423e6280`
   after it is a separate `CALL` entry. Cited accordingly.
3. **Two "vtable" readings were falsified and are recorded so nobody repeats them.** `refs` reported
   DATA references from `0x14692fce0` and `0x14692fd14` to `FUN_1424b3690`. Reading the bytes shows
   a 12-byte stride of `{Begin, End, UnwindInfo}` whose first entry is exactly
   `{0x24b3690, 0x24b36ca, 0x692fcc4}` — i.e. **`.pdata`, not a vtable** (rule "identify a table by
   its structure"). `FUN_1424b3690` is therefore a plain function with four real callers, not a
   virtual method.
4. **Split code.** `.didata` (`0x147978000`–`0x1576c6fff`, 265 MB, rwx) holds executable copies of
   engine bodies that the `.sdata` copy tail-jumps into, e.g.
   `0x1423e6280 JMP 0x14aab40f0` and `0x1449f0e60 JMP 0x154d28b50`. `.didata` has **no `.pdata`**, so
   its functions can only be entered from such a jump/call; all `.didata` citations below come from
   a `--entry` decode of a proven jump target.
5. **A string that exists is not a field name.** §1.4 shows one concrete case where an existing
   string (`MinLODLevel`) must *not* be attached to a bitfield found elsewhere.

---

## 1. Object LOD

### 1.1 Names — provenance

| string | address | length | loaded by | function (`.pdata`) |
|---|---|---|---|---|
| `rd3d::CModelObject::InitLOD` | `0x145604758` | 26 | `0x14261f082 LEA RAX,[0x145604758]` | `FUN_14261ef70`, begin `0x14261ef70` end `0x14261f2de`, unwind `0x694a57c` |
| `void __cdecl rd3d::CModelManager::LoadModelObjectLOD(class rd3d::CModelObject *,const int,const bool,class rd3d::CModelConfig *)` | `0x1455feb70` | — | `0x142597867 LEA RAX,[0x1455feb70]` | `FUN_142597530`, begin `0x142597530` end `0x142597967` |
| `rd3d::CModelManager::LoadModelObjectLOD::<lambda_4>::operator ()` | `0x1455fec20` | — | `0x1425979d2 LEA RAX,[0x1455fec20]` | same `FUN_142597530` |
| `D:\Projects\Anno8MS\Source\Components\RenderEngine\Common\Manager\ModelManager.cpp` | `0x1455fea90` | — | `0x14259785c LEA RAX,[0x1455fea90]` | same `FUN_142597530` |

Both claimed entry addresses are `.pdata` begins and both strings are loaded *inside* those bodies,
so the two names are CONFIRMED for these two addresses (rule 3: 117's own string + the `LEA` that
loads it). The `InitLOD` string is the *log/assert scope* of `FUN_14261ef70`: at
`0x14261f082`–`0x14261f089` it is stored into `[logger+0xa8]` with `dword [logger+0xa0] = 3`
(severity), next to the message at `0x145604778` (`"CModelObjectLOD creation failed ('{}')\n"`,
length `0x27`), and the log is emitted by `0x14261f14a CALL 0x1403daff0`. So the reported scope is
"the LOD-object creation step", not a distance calculation — see §1.3 for where the ladder really is.

### 1.2 What `InitLOD` (`FUN_14261ef70`) actually does — CONFIRMED

Signature by instruction use: `(CModelObject *this /*RCX*/, int level /*EDX*/, void*, void*, std::string*)`.

```
0x14261ef9d  CMP EDX,0x5                       ; level must be < 5   (5 LOD levels)
0x14261efa0  JNC 0x14261f205                   ; -> return 0
0x14261efa9  MOV RBX,[RCX + R15*8 + 0x8]       ; lodObj = this->lod[level]   (array at this+0x8)
0x14261efae  TEST RBX,RBX
0x14261efb1  JZ  0x14261f205
0x14261efb7  MOV RAX,[R8]                      ; copy 8 bytes of arg3 into lodObj+0x18
0x14261efba  MOV [RBX+0x18],RAX
0x14261efbe  MOV EAX,[R8+0x8]                  ; arg3+8 (dword) -> lodObj+0x88
0x14261efc2  MOV [RBX+0x88],EAX
0x14261efc8  LEA RCX,[RBX+0x20]                ; lodObj+0x20 = std::string (name)
0x14261efd0  CMP RCX,R9                        ;   assigned from arg4
0x14261efe5  CALL 0x140395120                  ;   std::string::assign
0x14261efea  MOV RCX,[RBX+0x18]
0x14261eff1  JZ  0x14261f03c
0x14261effb  CALL 0x1449d9510                  ; four resource-init steps, all must return true
0x14261f008  CALL 0x1449d9690                  ;   (called only when the first returns false)
0x14261f017  CALL 0x142620080
0x14261f023  CALL 0x1426205f0
0x14261f02f  CALL 0x142620880
0x14261f036  JNZ 0x14261f228                   ; success path
0x14261f03c  OR  dword ptr [RBX+0x94],0x80000000   ; FAILURE: set bit31 on the LOD object
```

Failure path (after the `OR`): the scope string `rd3d::CModelObject::InitLOD` is posted to the logger
and `FUN_1425972a0(this, this->lod[level])` (`0x14261f200 CALL 0x1425972a0`) releases the object.
That is the whole of the "Init" work: **create/validate one LOD object and publish it into
`this->lod[level]`**, with `bit31` of `lodObj+0x94` as the "dead" marker.

Success path (`0x14261f228`) is where the only numeric budget in this function appears:

```
0x14261f254  MOV ECX,[RCX + 0x8c]              ; lodObj->byteSize (dword, +0x8c)
0x14261f25a  MOVZX EAX,word ptr [R14]          ; this->flags16
0x14261f25e  SHR EAX,0x9
0x14261f261  AND EAX,0x7                       ; bits 9..11 of this->flags16
0x14261f267  CMP R15D,EAX                      ; level == that field ?
0x14261f26a  JNZ 0x14261f29d                   ;   no  -> ADD [mgr+0xd58],ECX
0x14261f26c  ADD dword ptr [RBX + 0xd5c],ECX   ;   yes -> ADD [mgr+0xd5c],ECX
0x14261f275  CALL 0x142597320
0x14261f27a  CMP dword ptr [RBX + 0xd5c],0x3c00000   ; 60 MiB
0x14261f284  JBE 0x14261f2ab
0x14261f286  CMP byte ptr [0x1474f59d0],0x0    ; one-shot latch
0x14261f28d  JNZ 0x14261f2ab
0x14261f28f  MOV byte ptr [0x1474f59d0],0x1
0x14261f298  MOV AL,0x1                        ; -> report "over budget"
...
0x14261f29d  ADD dword ptr [RBX + 0xd58],ECX   ; bytes of every other level
```
with `RBX = [0x14735b648]` (the model manager singleton).

* `mgr+0xd5c` = **resident bytes of the LODs at the object's current level** (`bits 9..11` of the
  object's own `flags16`), capped by the immediate **`0x3c00000` = 62,914,560 = 60 MiB**.
* `mgr+0xd58` = **resident bytes of all other levels**. Its cap is *not* an immediate — see §1.5,
  where it is compared against the field `mgr+0xdac`.
* The over-budget branch is latched once by the global byte `0x1474f59d0` (one log per process).

### 1.3 The LOD ladder — CONFIRMED (config reader), with the level count

The ladder is not in `InitLOD`; it is read from the model config by `FUN_1422a5ac0` (`.pdata` begin
`0x1422a5ac0`, end `0x1422a61db`) and `FUN_1422f4d10` (begin `0x1422f4d10`, end `0x1422f51a3`).
Both are **direction-polymorphic** on the archive flag `[archive+0x91]`: `+0x91 == 0` takes the
write branch (`0x14042fda0` / `0x1404379e0` / `0x14042ff50`), `+0x91 != 0` takes the read branch
(name lookup in the map at `archive+0x8`, then `0x140430790` / `0x140433c50` fill an out-parameter).
The squares below are computed **only on the `+0x91 != 0` (read) branch**, i.e. they are a
post-load derivation, not data.

Keys, each with the address and length the code loads (`LEA RDX,[key]` + `MOV qword [RSP+n],len`):

| key | address | len | target |
|---|---|---|---|
| `EngineSettings` | `0x1455c5e20` | `0xe` | root |
| `LODAreas` | `0x1455c5e10` | `0x8` | 5 × int32 at `*[cfg+0x208]` |
| `LOD%d` | `0x1455c5e08` | — | element name inside `LODAreas` **and** `LODMinDistances` **and** `LODDistances` |
| `LODMinDistances` | `0x1455c5df8` | `0xf` | 5 × float, squared into `*[cfg+0x220]` |
| `QualityLevel%d` | `0x1455c5de8` | `0xe` | element name of the vector at `cfg+0x238` |
| `ObjectViewDistance` | `0x1455c96e8` | `0x12` | quality+0x00, square at quality+0x04 |
| `ClusterStartDistance` | `0x1455c96d0` | `0x14` | quality+0x10, square at quality+0x14 |
| `ClusterViewDistance` | `0x1455c96b8` | `0x13` | quality+0x18, square at quality+0x1c |
| `TerrainCacheSizeFactor` | `0x1455ca550` | `0x16` | quality+0x20 |
| `DClusterCacheSizeFactor` | `0x1455ca538` | `0x17` | quality+0x24 (key literally starts with `D`; bytes verified) |
| `MinimumObjectSizeInPixels` | `0x1455ca518` | `0x19` | quality+0x28 |
| `FadeDistanceMultiplier` | `0x1455ca500` | `0x16` | quality+0x30 |
| `LODBias` | `0x1455ca4f8` | `0x7` | quality+0x34 |
| `LODDistances` | `0x1455ca4e8` | `0xc` | 5 × float at quality+0x38, squares at quality+0x4c |

**Count = 5, and the loops prove it:**

```
0x1422a5bd0..0x1422a5c2a   LODAreas:   i = 0..4   (0x1422a5c27 CMP EBX,0x5 / JL)
0x1422a5e9a..0x1422a5eac   LODMinDistances: i = 0..4 (CMP R12D,0x5 / JGE)
0x1422f507d..0x1422f5084   LODDistances: i = 0..4 (CMP EBX,0x5 / JL)
0x1422a5f32  MOV EAX,0x5 / 0x1422a5f3a CMOVG R13D,EAX   ; quality-level count clamped to 5
```

**Quality-level vector:** stride `0x74`, count `([cfg+0x240] − [cfg+0x238]) / 0x74`, computed by the
signed-divide magic `0x469ee58469ee5847` (`0x1422a5f14`–`0x1422a5f2f`), then clamped to 5
(`0x1422a5f32`–`0x1422a5f3a`). Each element is the `QualityLevel%d` struct read by
`FUN_1422f4d10`; that function ends with the squaring block:

```
0x1422f50f2  MOVSS XMM0,[RDI]        ; ObjectViewDistance
0x1422f50f6  MULSS XMM1,XMM0,XMM0
0x1422f50fa  MOVSS [RDI+0x4],XMM1    ;   square
0x1422f50ff  MOVSS XMM2,[RBX]        ; ClusterStartDistance (+0x10)
0x1422f5103  MULSS XMM0,XMM2,XMM2
0x1422f5107  MOVSS [RDI+0xc],XMM0
0x1422f510c  MOVSS XMM1,[RSI]        ; (+0x08)
0x1422f5110  MULSS XMM2,XMM1,XMM1
0x1422f5114  MOVSS [RDI+0x14],XMM2
0x1422f5119  MOVSS XMM0,[R15]        ; (+0x18)
0x1422f511e  MULSS XMM1,XMM0,XMM0
0x1422f5122  MOVSS [RDI+0x1c],XMM1
0x1422f5127  MOVSS XMM2,[RDI+0x38]   ; LODDistances[0]
0x1422f512c  MULSS XMM0,XMM2,XMM2
0x1422f5130  MOVSS [RDI+0x4c],XMM0
... 0x3c/0x50, 0x40/0x54, 0x44/0x58, 0x48/0x5c   (0x1422f5135..0x1422f5168)
```

So, answering the question directly: **the comparisons are on squared distances.** 117 stores every
LOD distance together with its square, computed once at load (`MULSS`) — the squared copy is the one
that a per-frame distance test can use without a `sqrt`. Same for `LODMinDistances`:

```
0x1422a5d53/0x1422a5e2a CALL 0x140430790   ; read float into [RBP+0xa0]
0x1422a5e32  MOVSS XMM6,[RBP+0xa0]
0x1422a5e41  MULSS XMM0,XMM6,XMM6          ; x*x
0x1422a5e45  MOV R14,[RBP+0x90]            ; cfg
0x1422a5e4c  MOV RAX,[R14+0x220]           ; float* (5 entries)
0x1422a5e5a  MOVSS [RDI+RAX*1],XMM0        ; store the SQUARE at index i
```

**Fade band**: the per-quality-level struct carries `FadeDistanceMultiplier` (float, +0x30) and
`LODBias` (float, +0x34) next to `LODDistances[5]`; nothing in these two functions multiplies them,
so their consumption is **NOT FOUND** (§1.6). The words "fade band" do not appear in 117's own
strings; `FadeDistanceMultiplier` is the only fade-related key in this structure.

**Units**: the code applies no scale to any of these (no `×1000`, no `×0.1` before the squaring), so
the unit is the config's own. Calling it metres is **INFERRED** (distances between objects); no
conversion in the code proves it.

**Shipped-data corroboration of the 5-level count (data, not code):** the same binary contains
`_lod%d.` (`0x1455fea68`, UTF-16), `_lod0.rdm` (`0x145601f50`), `/maps/lod4/` (`0x145601c10`),
`_lod4_` (`0x145602d40`) and `{}_lod{}.rdm` (`0x1455feb28`) — the shipped assets exist for levels
0..4 only.

### 1.4 What `LoadModelObjectLOD` (`FUN_142597530`) selects — CONFIRMED

Callers (byte scan, `.pdata` entries excluded): `0x1424b3828` (inside `FUN_1424b3690`, `.pdata`
begin `0x1424b3690`) and `0x14b164c98` (a 0x73-byte exception-handler helper in `.didata` — a
cleanup path, not a selector).

```
0x142597572  CMP EDI,0x5                      ; level < 5
0x142597575  JGE fail
0x14259757b  JNC fail                         ; and level >= 0 (unsigned)
0x142597581  MOVZX EAX,byte ptr [RDX+0x2]     ; this->lodPresentMask (byte at modelObj+0x2)
0x142597585  MOVZX ECX,DIL
0x142597589  SHR AL,CL
0x14259758b  TEST AL,0x1
0x14259758d  JZ fail                          ; this object does not have that level
0x142597593  CMP qword ptr [RDX + RDI*8 + 8],0x0   ; modelObj->lod[level] already built?
0x1425975a0  CALL 0x14261f2e0                 ;   yes -> release it first
0x1425975b8  MOV RSI,[0x14735b648] + 0x7b8     ; model-manager pool/list
0x1425975d0  CALL 0x14268abb0                 ; pop one 0x90-byte LOD object from the pool
0x142597664  MOV [RBX + RDI*8 + 8],RCX        ; publish as modelObj->lod[level]
0x1425976be  CALL 0x1425963c0                 ; build "…_lod<level>.rdm" name into [RSP+0x58]
0x142597867  LEA RAX,[0x1455feb70]            ; scope string (log/assert)
0x142597938  MOV RAX,[RCX] / CALL [RAX+0x40]  ; hand the name to the data source (vtable +0x40)
```

So `LoadModelObjectLOD` selects **the (level) slot of a 5-slot array `modelObj+0x8`, only if
`(modelObj->lodPresentMask >> level) & 1` is set**, recycles a 0x90-byte LOD object from
`[0x14735b648]+0x7b8`, and then asks the file/data source for `<name>_lod<level>.rdm`. It does not
compute a distance, and it does not choose the level.

### 1.5 Where the selected level is consumed — CONFIRMED

The level is consumed by `FUN_1424b3690` (`.pdata` begin `0x1424b3690`, end `0x1424b38ca`), called
from `0x1424b3828`. Signature by instruction use:
`(void *self /*RCX=r14*/, int curLevel /*EDX=r15d*/, int wantLevel /*R8D=esi*/, int32 /*R9D*/, …)`.

Selection / clamping, in order:

```
0x1424b36f2  CMP R9B,0x5 / JNC bail
0x1424b3704  MOVZX R8D,word ptr [R10]          ; R10 = [this+0x150] -> model resource
0x1424b36fc  MOVZX ECX,byte ptr [R11+0x1705]   ; R11 = [0x14735b648] model manager
0x1424b3708  CMP R9B,CL / CMOVC EAX,ECX        ; wantLevel = min(wantLevel, mgr->maxLevel)
0x1424b3719  SHR AX,0x6 / AND AL,0x7           ; bits 6..8  of the resource word  -> LOWER bound
0x1424b3722  CMP DL,CL / CMOVC EDX,ECX         ; level = max(level, bits6..8)
0x1424b3727  SHR R8W,0x9 / AND R8B,0x7         ; bits 9..11 of the resource word  -> UPPER bound
0x1424b3737  CMP AL,CL / CMOVC ECX,EAX         ; level = min(level, bits9..11)
0x1424b373c  CMP CL,SIL / JNC done             ; already at/above wantLevel -> nothing to do
0x1424b3745  CMP byte ptr [R11+0xda6],0 / JZ …
0x1424b374e  MOV EAX,[R11+0xdac]
0x1424b3755  CMP dword ptr [R11+0xd58],EAX / JG done   ; non-current-level bytes > mgr+0xdac -> skip
```

i.e. **the level actually used is clamped into `[bits 6..8, bits 9..11]` of the model resource's
16-bit word and by the manager's byte cap `mgr+0x1705`**, and a load is refused while
`mgr+0xd58` (the §1.2 "other levels" counter) exceeds the field `mgr+0xdac`.

Then it walks *down* from `wantLevel-1` looking for the highest level that exists and is alive, and
warm-loads it:

```
0x1424b3778  CMP R8D,0x5 / JC …
0x1424b379f  MOVZX EAX,byte ptr [R10+0x2]      ; same presence bitmask as §1.4
0x1424b37a8  SHR AL,CL / TEST AL,0x1 / JNZ …
0x1424b37c5  MOV RAX,[R10 + R8*8 + 8]          ; lod[i]
0x1424b37cf  MOV EAX,[RAX+0x94] / SHR EAX,0x1f ; bit31 == "dead" (set by InitLOD failure)
0x1424b37da  JNZ done
0x1424b3828  CALL 0x142597530                  ; -> LoadModelObjectLOD(this, modelObj, i, false, cfg)
```

Then the actual swap, and the per-object level cap at `this+0x3`:

```
0x1424b38b6  CMP byte ptr [RBX+0x3],0 / JNZ …
0x1424b38c0  MOVZX EAX,word ptr [RBX] / SHR AX,0x3 / AND EAX,0x7   ; obj bits 3..5 = level cap
0x1424b38d2  CMP EAX,R15D / CMOVC R15D,EAX     ; clamp from
0x1424b38dc  CMP EAX,ESI  / CMOVC R12D,EAX     ; clamp to
0x1424b3967  CALL 0x1424b3bb0                  ; swap(this, fromLod, toLod)
```

and finally two "static / instanced" side effects read `[this+0x5c]` / `[this+0x50]` (24-bit
handles) and call `0x1425caff0` / `0x1424b6a30` / `0x142595540(mgr, level)`.

**Consumption summary:** the level is a 0..4 index that (a) gates which `modelObj->lod[i]` is built,
(b) is clamped by three independent bitfields (`mgr+0x1705`, resource bits 6..8, resource bits 9..11,
object bits 3..5), (c) selects the `.rdm` file name, and (d) selects which LOD object is swapped in
for drawing. The **producer** of `wantLevel` (the distance test that turns a squared distance into a
level) is **NOT FOUND** — see §1.6.

### 1.6 Item 1 — not found / open

* **Distance → level selector: NOT FOUND.** Scans run:
  `ghidra.ps1 refs 0x1455c5df8 / 0x1455ca4e8 / 0x1455ca4f8 / 0x1455c5e10 / 0x1455c5e08` — every
  reference is inside `FUN_1422a5ac0` / `FUN_1422f4d10` (the config reader); no other reader of the
  strings exists, so the consumer reads the *fields*, not the keys.
  `searchbytes "48 8B 80 20 02 00 00"` (`mov rax,[rax+0x220]`, the squared `LODMinDistances`
  pointer) → 4 hits, none in the model/culling code.
  `searchbytes "47 58 ee 69 84 e5 9e 46"` (the `/0x74` quality-struct stride magic) → 20 hits; the
  two nearest the model code (`0x1424c2126`, `0x1425a0efa`/`0x1425a0ffd`) were decompiled and are a
  name-hash map lookup and a hash-table find, not a distance test.
* **`FadeDistanceMultiplier` / `LODBias` consumers: NOT FOUND** (same reason).
* **The two resource-word bitfields are unnamed.** `bits 6..8` and `bits 9..11` are proven *by their
  effect* (a lower and an upper clamp on the level). The string `MinLODLevel` exists
  (`0x1455eaf38`, loaded at `0x1424a81c6`), but that reference is in `FUN_1424a8180`, which
  serialises a *material* record (`[RDI+0x20]`, next to keys at `+0x18`/`+0x24`) — it is **not** the
  model-resource word. Attaching that name to the bitfield would be a guess; it is not done here.
* **`mgr+0xdac` writer: NOT FOUND.** It is read at `0x1424b374e` as the cap for `mgr+0xd58`; `refs`
  on the singleton `0x14735b648` did not yield a store to `+0xdac` within the functions examined
  (`+0xdac` was not among the singleton fields listed by `find_field_sites 14735b648` for the
  offsets scanned).

---

## 2. Mesh page byte budget

### 2.1 The request throttle — re-confirmed (117, not 1800)

`FUN_1423e73b0` = `rd3d::CTerrainMeshClusterTree::LoadMeshCluster` (string `0x1455e3de0` loaded at
`0x1423e754a`, `.pdata` begin `0x1423e73b0` end `0x1423e76cc`).

```
0x1423e73df  MOV RAX,qword ptr [0x14735b590]        ; render-engine singleton
0x1423e73e6  MOV RSI,qword ptr [RAX + 0x168]        ; RSI = the terrain-mesh page cache object
0x1423e73f6  CMP byte ptr [RSI + 0x20],0x0          ; cache enabled?
0x1423e73fc  CMP dword ptr [RSI + 0x2c],0x3         ; <-- in-flight requests, cap 3
0x1423e7400  JGE 0x1423e769a                        ;     refuse
...
0x1423e743d  INC dword ptr [RSI + 0x2c]
```

**CONFIRMED:** `[[0x14735b590]+0x168] + 0x2c` is a dword in-flight counter with the literal cap `3`.
It is a *request-count* throttle, not a byte budget.

### 2.2 The byte accumulator — CONFIRMED, field `+0x28`

The same object receives page bytes in `0x14aab40f0`, reached by
`0x1423e6280 JMP 0x14aab40f0` (called from `0x1423ed940` at `0x1423ee79f` and `0x1423eead1` with
`RCX = [RBP+0x28] = [[0x14735b590]+0x168]`):

```
0x14aab40fa  CMP byte ptr [RCX + 0x20],0x0          ; same enable byte as LoadMeshCluster
0x14aab4113  CMP byte ptr [RDX + 0x36],0x0          ; page already accounted?
0x14aab4185  (new page) …
0x14aab41a1  CALL 0x1423e64e0                       ; fill 5 size dwords at [RSP+0x20]
0x14aab41a6  MOV EDX,[RSP+0x20]
0x14aab41ae  ADD EDX,[RSP+0x38]
0x14aab41b2  ADD EDX,[RSP+0x30]
0x14aab41b6  ADD EDX,[RSP+0x28]
0x14aab41ba  ADD EDX,[RSP+0x50]
0x14aab41be  ADD dword ptr [RBX + 0x28],EDX         ; <-- resident bytes += page size
0x14aab41c1  … insert into the LRU list headed at [RBX+0x30]
0x14aab41f0  MOV byte ptr [RSI + 0x36],0x1          ; page marked accounted
```

and the removal branch (`page+0x36 != 0`) unlinks from the same list, returns the node to the free
list at `+0x40` (bounds `+0x50`, `+0x68`) and does `DEC qword ptr [RBX+0x70]`
(`0x14aab4171`, `0x14aab417f`).

So the cache object's layout, by use:

| offset | type | meaning (by the instruction that uses it) |
|---|---|---|
| `+0x20` | byte | enable flag (`CMP byte … ,0`) |
| `+0x28` | dword | **resident page bytes**, `ADD`/`SUB` of the 5 size components |
| `+0x2c` | dword | in-flight request count, cap `3` |
| `+0x30` | list head | LRU list of resident pages |
| `+0x40` | list head | free list / pool |
| `+0x50`, `+0x68` | qword | pool bounds (a freed node inside them is recycled, `0x14aab415a`–`0x14aab4171`) |
| `+0x70` | qword | resident page count |

### 2.3 The eviction rule — CONFIRMED (in a sibling cache class)

`FUN_1423e6090` (`.pdata` begin `0x1423e6090`; the recorded end `0x1423e6211` is its `RET`) is an
LRU trim loop:

```
0x1423e60bf  MOV R15D,dword ptr [RAX+0x338]     ; RAX = [0x1474f54b8] -> frame/epoch counter
0x1423e60c6  MOV EAX,dword ptr [RCX+0x2c]       ; cap
0x1423e60c9  CMP dword ptr [RCX+0x28],EAX       ; bytes
0x1423e60cc  JBE exit                           ; while bytes > cap:
0x1423e60ef  CMP dword ptr [RBX+0x28],R15D      ;   skip a node touched this frame
0x1423e6157  CALL 0x1423e6000                   ;   unlink/destroy
0x1423e61c2  CALL 0x1423e6000
0x1423e61ca  CALL 0x1423f89d0
0x1423e61d2  CALL 0x1423e5d20
0x1423e61e5  CMP dword ptr [RDI+0x28],EAX / JA loop
```

(`0x1423e6000` is not a `.pdata` entry; the function manager reports it as "inside `FUN_1423e5d20`",
whose decoded body is `0x1423e5d20`–`0x1423e5d80` (`RET` at `0x1423e5d80`). The call is therefore a
shared tail entry and is cited as "inside `FUN_1423e5d20` at `+0x2e0`".)

**Rule:** evict the LRU node while `bytes(+0x28) > cap(+0x2c)`, skipping nodes whose *frame tag*
(`node+0x28`) equals the current frame `[0x1474f54b8]+0x338`.

Caveat, stated so it is not over-read: this function's `+0x30` is tested as a **byte**
(`0x1423e6096 CMP byte ptr [RCX+0x30],0x0`) while the terrain cache's `+0x30` is a **list head**
(§2.2), so `0x1423e6090` and `0x14aab40f0` are **not the same class** — the trim rule is confirmed
*as a rule*, but its `cap` field is that class's `+0x2c`, not the terrain cache's `+0x2c` (which is
the in-flight count).

### 2.4 The cap value — NOT FOUND as an immediate; the input is a config factor

Anno 1800's `CMP dword ptr [RDI+0x24],0x5000000` has **no counterpart in 117**. Scans:

1. `imm_scan.py 0x142200000 0x142900000 min=0x1000000 --mib --cmp` — every function in that
   29 MB span (12,221 functions) disassembled from its entry, printing every `CMP <mem>, imm32`
   whose immediate is ≥ 16 MiB and whole-MiB. Result: **21 rows**, all of them
   `0x1000000` (16 MiB: `0x142247ab6`, `0x14224c03f`, `0x14224d2f5`, `0x142250c38`, `0x142250c4d`,
   `0x14260f6ca`, `0x14260fbff`), `0xff000000` (a mask: 10 rows) and
   `0x14261f27a CMP dword ptr [RBX+0xd5c],0x3c00000` (the model-LOD cap of §1.2). No `0x5000000`,
   no 80-MiB-class value, no second budget immediate.
2. `imm_scan.py 0x1423d0000 0x142420000 min=0x100000` (the mesh-cluster span, 322 functions) — 330
   rows, all float bit patterns and table addresses; **no** integer budget.
3. `budget_scan.py 0x14aa80000 0x14aac0000` (MiB-aligned 32-bit immediates in the `.didata` copy of
   this same code) — only initialiser stores of small constants; nothing of budget size in a
   compare.
4. `find_field_sites.py 0x1474f54b8 0x338` and `0x14735b590 0x168 --lea` — no store of a cap to the
   cache object from any function that loads those singletons (the constructor would reach it as
   `this`, not through the global, and the constructor was not located).

What 117 does have is a **per-quality-level cache-size factor** in the model/graphics config read by
§1.3: `TerrainCacheSizeFactor` (float, quality `+0x20`, key `0x1455ca550`, len `0x16`) and
`DClusterCacheSizeFactor` (quality `+0x24`, key `0x1455ca538`, len `0x17`), beside
`MinimumObjectSizeInPixels` (`+0x28`). That the mesh-page cap is `base × TerrainCacheSizeFactor`
**fits the data** (the config would be pointless otherwise) but the multiplication site was not
found, so it is **INFERRED**, and the base is **NOT FOUND**.

---

## 3. Identity of `DAT_1474f56c8 + 0x128`

### 3.1 The read site and the arithmetic — CONFIRMED

`FUN_1423fd460` = `rd3d::CTextureStreaming::UpdateEngineSettings` (string `0x1455e4a08` loaded at
`0x1423fd4d7`, `.pdata` begin `0x1423fd460` end `0x1423fd70b`):

```
0x1423fd481  MOV RAX,[0x14735b4f0] / MOV ESI,[RAX+0x1e8]     ; quality index
0x1423fd5a5  MOV qword [RBP-0x9],0x600                       ; 1536
0x1423fd5ad  MOV qword [RBP-0x1],0x28a                       ;  650
0x1423fd5b5  MOV qword [RBP+0x7],0x1f4                       ;  500   (MiB)
0x1423fd5bd  CMP ESI,0x2 / CMOVA ESI,R13D(=2)                ; quality 0..2
0x1423fd5c4  MOV R8,[RBP+RSI*8-0x9]
0x1423fd5c9  SHL R8,0x14                                     ; * 1 MiB -> bytes
0x1423fd5cd  MOV [RBX+0x148],R8                              ; texture budget
... 0x1423fd5f1 / 0x1423fd604: −150 MiB / −250 MiB (or min(base/2, base−250 MiB))
0x1423fd612  CMP byte ptr [RBX+0x16db],0 / JZ skip
0x1423fd620  MOV RAX,[0x1474f56c8]
0x1423fd627  CMP byte ptr [RAX+0x161],R9B(=0) / JNZ skip
0x1423fd630  MOV RDX,qword ptr [RAX + 0x128]                 ; <-- the value in question
0x1423fd637  MOV RAX,0x200000000                             ; 8 GiB
0x1423fd641  CMP RDX,RAX / JBE skip                          ; only when > 8 GiB
0x1423fd646  MOV qword [RBP-0x9],0xa                         ; /10
0x1423fd64e  MOV qword [RBP-0x1],0x14                        ; /20
0x1423fd656  MOV qword [RBP+0x7],0x28                        ; /40
0x1423fd65e  MOV RAX,-0x200000000 / ADD RAX,RDX               ; value − 8 GiB
0x1423fd66d  DIV qword ptr [RBP+RSI*8-0x9]                   ; unsigned divide
0x1423fd672  ADD RAX,RCX                                     ; budget += quotient
0x1423fd675  MOV [RBX+0x148],RAX
```

So the term is `(value − 8 GiB) / {10,20,40}[quality]`, added to a 1536/650/500 MiB base, and the
unsigned `DIV` proves the value is treated as an **unsigned byte count**, not a float and not an
index.

### 3.2 The object `DAT_1474f56c8` — CONFIRMED (class, size, creator)

* `.bss` slot (`0x1474f56c8` reads as eight zero bytes statically; the pointer is assigned at run
  time).
* Its destructor is `FUN_142364c20` (`.pdata` begin `0x142364c20` end `0x142364ce0`), which installs
  vtable **`0x1455d3020`** and **clears the singleton**
  (`0x142364c43 XOR ESI,ESI` / `0x142364c45 MOV qword ptr [0x1474f56c8],RSI`), then deletes with
  size `0x2d8` (`0x142364cc0 MOV EDX,0x2d8`). A duplicate of the same code exists at
  `0x14a8273fd`/`0x14a827595` in `.didata`. **Object size 0x2d8.**
* Vtable `0x1455d3020`, slot 0 = the destructor, slot 1 = **`FUN_142364d20`** (begin
  `0x142364d20`, end `0x142366740`) — the initialiser that creates the device and enumerates the
  adapters (§3.3). Slot 3 = `FUN_1423668c0`, called from the destructor at `0x142364c3e` (teardown).
* Field usage across the 88 functions that load the singleton (`global_fields.py 0x1474f56c8`):
  `+0x128` (qword, §3.3), `+0x160`/`+0x161` (bytes), `+0x168`, `+0x170` (qword, the D3D12 device
  wrapper), `+0x178`, `+0x180`, `+0x1b0`, `+0x1b8`, `+0x28c`, `+0x290` (dword, a per-view slot
  index), `+0x298`, `+0x2c4` (atomic byte, `XCHG`), `+0x2c7`, `+0x2c9`/`+0x2ca`, `+0x2cc`, `+0x2cd`.

### 3.3 The writer — CONFIRMED: `0x142365437`

Inside the initialiser `FUN_142364d20`, after the adapter enumeration:

```
0x14236523b  MOV qword [RSP+0xf0],0x1
0x14236525e  CALL 0x1449f0e60                       ; enumerate adapters -> count [RSP+0xf4], array [RSP+0xf8]
0x142365263  MOV R8D,[RSP+0xf4]                     ; count
0x142365395  MOV R9,[RSP+0xf8]                      ; array base
0x1423653c0  MOV EAX,EDX / IMUL RCX,RAX,0x128        ; record stride = 0x128
0x1423653c9  CMP dword ptr [RCX + R9],R10D           ; record+0x00 vs this+0x40
0x1423653d2  CMP dword ptr [RCX + R9 + 0x4],EAX      ; record+0x04 vs this+0x44
0x1423653fb  IMUL R12,RAX,0x128 / ADD R12,R9         ; R12 = &record[i]
0x14236540b  MOV EAX,[R12]       / MOV [RDI+0x114],EAX   ; vendor
0x142365415  MOV EAX,[R12+0x4]   / MOV [RDI+0x118],EAX   ; device
0x142365420  MOV EAX,[R12+0x8]   / MOV [RDI+0x11c],EAX   ; subsystem
0x142365432  MOV RAX,qword ptr [R12 + 0x10]              ; <-- the source
0x142365437  MOV qword ptr [RDI + 0x128],RAX             ; <-- THE WRITE
0x14236543e  MOV qword [RDI+0x130],0
```

`RDI` is the object (`this`) and `+0x128` is its only 64-bit memory-size field. Note the write is a
plain `MOV [r64+disp32]` (`48 89 87 28 01 00 00`).

### 3.4 What `record+0x10` is — CONFIRMED: `DXGI_ADAPTER_DESC.DedicatedVideoMemory`

`0x1449f0e60` is a jump thunk (`JMP 0x154d28b50`, no `.pdata`) into the `.didata` copy. The body:

```
0x154d28b80  (loop over adapters)
0x154d28ba8  CALL qword ptr [RAX+0xe8]            ; factory: enum adapters (wrapper vtable)
0x154d28bc1  CALL qword ptr [RAX+0x38]            ; fallback enum
0x154d28c07  CALL qword ptr [RAX+0x40]            ; adapter: fill struct at [RSP+0x40]
0x154d28c3b  CALL qword ptr [0x1453acf18]         ; WideCharToMultiByte
0x154d28c41  …                                     ; (CP_UTF8 = 0xfde9 passed in ECX at 0x154d28c36)
0x154d28c4f  MOV EAX,[RSP+0x144] / MOV [RSP+0x174],EAX   ; desc+0x104 -> record+0x04
0x154d28c6d  MOV EAX,[RSP+0x140] / MOV [RSP+0x170],EAX   ; desc+0x100 -> record+0x00
0x154d28c7b  MOV EAX,[RSP+0x148] / MOV [RSP+0x178],EAX   ; desc+0x108 -> record+0x08
0x154d28c5e  MOVSXD RCX,[RSP+0x16c]                      ; desc+0x12C (LUID high)
0x154d28c89  MOV EAX,[RSP+0x168] / SHL RCX,0x20 / OR RCX,RAX
0x154d28cb1  MOV [RSP+0x188],RCX                          ; LUID -> record+0x18
0x154d28c97  MOV RAX,qword ptr [RSP + 0x150]              ; <-- desc+0x110
0x154d28c9f  MOV qword ptr [RSP + 0x180],RAX              ; <-- record+0x10
0x154d28c29/0x154d28c31  R9D=-1, [RSP+0x20]=&[RSP+0x190], size 0x104 (from [RSP+0x28])
0x154d28ccd  CALL 0x1449f1010                             ; append (outStruct, index, &record)
```

The struct filled by `CALL [RAX+0x40]` is at `[RSP+0x40]` and is read at exactly these offsets:

| struct offset | field | read as |
|---|---|---|
| `+0x000` | `Description[128]` (WCHAR) | `WideCharToMultiByte(CP_UTF8, …, src=[RSP+0x40], …, dst=[RSP+0x190], 0x104)` |
| `+0x100` | `VendorId` | `[RSP+0x140]` → record+0x00 |
| `+0x104` | `DeviceId` | `[RSP+0x144]` → record+0x04 |
| `+0x108` | `SubSysId` | `[RSP+0x148]` → record+0x08 |
| `+0x110` | `DedicatedVideoMemory` | `[RSP+0x150]` → **record+0x10** |
| `+0x128`/`+0x12C` | `AdapterLuid.LowPart/HighPart` | combined into record+0x18 |

That is byte-for-byte `DXGI_ADAPTER_DESC`. Its `+0x110` is `SIZE_T DedicatedVideoMemory`, so
`record+0x10` — and therefore `DAT_1474f56c8+0x128` — is **the adapter's dedicated video memory in
bytes**.

**Independent second confirmation of the layout, from a different instruction path:** the same
initialiser then switches on `[RDI+0x114]` (the value copied from record+0x00) against
`0x1002`, `0x10de`, `0x8086` (`0x14236548a`–`0x1423654a3`) — the PCI vendor IDs of AMD, NVIDIA and
Intel — and only then builds a vendor name. A vendor ID at object `+0x114` requires
`VendorId` at `DXGI_ADAPTER_DESC+0x100`, which fixes the whole mapping.

### 3.5 Answer

* **What it is:** `*(u64*)(DAT_1474f56c8 + 0x128)` = the **dedicated VRAM size of the selected
  adapter**, i.e. `DXGI_ADAPTER_DESC.DedicatedVideoMemory` of the `GetDesc` result — CONFIRMED
  (§3.3 + §3.4).
* **Type / unit:** 64-bit unsigned, bytes (`MOV qword`, then an unsigned `DIV`, compared with
  `0x200000000` = 8 GiB).
* **Who fills it:** `FUN_142364d20` (vtable slot 1 of the object at `DAT_1474f56c8`, size `0x2d8`),
  from the adapter record produced by `0x154d28b50` (via the `0x1449f0e60` thunk) out of a
  `GetDesc`-style call on the enumerated adapter.
* **What it means for the budget:** the texture-streaming budget gets an extra
  `(VRAM − 8 GiB)/{10,20,40}` (10 % / 5 % / 2.5 % of the VRAM above an 8 GiB reserve for quality
  0/1/2), on top of 1536/650/500 MiB, and only when `this+0x16db != 0`, `this+0x16dc == 0` and
  `[obj+0x161] == 0`.

**INFERRED (named gap):** the API name. The calls are through the engine's own adapter-wrapper
vtables (`[RAX+0x40]`), not a raw `IDXGIAdapter` vtable, so the slot number cannot name the method;
`IDXGIAdapter::GetDesc` is inferred from the *produced structure* and from the vendor-ID consumer,
not from a vtable offset. `+0x161` is a byte copied from a per-adapter feature probe
(`0x1423657cf MOVZX EAX,byte ptr [RSP+0xe1]` after `0x142424090`) and acts as a "skip the VRAM term"
switch; its semantic name is **NOT FOUND**.

---

## 4. Reproduce

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_117b --game 117 info
powershell … ghidra.ps1 --project ghproj_117b --game 117 find "InitLOD"
powershell … ghidra.ps1 --project ghproj_117b --game 117 refs 0x145604758          # -> LEA 0x14261f082
python -I tools\annore\pe_unwind.py "<Anno 117>\Bin\Win64\Anno117.exe" 0x261ef70 0x2597530 0x23e73b0 0x23fd460 0x2364c20 0x2364d20
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py 14261ef70 142597530 14261f2e0
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py 1422a5ac0 1422f4d10 1424b3690
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py 1423e73b0 1423fd460 142364d20
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py --entry --bytes 0x300 14aab40f0
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py --entry --bytes 0x600 154d28b50
powershell … ghidra.ps1 --project ghproj_117b --game 117 py-query tools\annore\fn_inspect.py --entry --bytes 0x400 1449f0e60
```

Scratch scanners used for the negative results of §2.4 live outside the repository
(`%TEMP%\opencode\imm_scan.py`, `store_scan.py`, `budget_scan.py`, `global_fields.py`); they only
disassemble from function entries (`s.fm.getFunctions` / `function_range`) and print, nothing is
written back to the project.

## 5. Summary of labels

| claim | label |
|---|---|
| `FUN_14261ef70` = `CModelObject::InitLOD`, `FUN_142597530` = `CModelManager::LoadModelObjectLOD` | CONFIRMED (string + `LEA` + `.pdata` begin) |
| `InitLOD` creates/validates `this->lod[level]`, `level < 5`, sets `lodObj+0x94` bit31 on failure | CONFIRMED |
| model-LOD byte counters `mgr+0xd5c` (current level) / `mgr+0xd58` (others), cap `0x3c00000` = 60 MiB, one-shot latch `0x1474f59d0` | CONFIRMED |
| LOD ladder: 5 levels, floats, **squared at load** into parallel arrays | CONFIRMED |
| `LODAreas` int[5] at `*[cfg+0x208]`, squared `LODMinDistances` at `*[cfg+0x220]`, `QualityLevel%d` vector at `cfg+0x238` stride `0x74` clamped to 5 | CONFIRMED |
| per-quality struct: `ObjectViewDistance`, `ClusterStartDistance`, `ClusterViewDistance`, `TerrainCacheSizeFactor`, `DClusterCacheSizeFactor`, `MinimumObjectSizeInPixels`, `FadeDistanceMultiplier`, `LODBias`, `LODDistances[5]` + squares | CONFIRMED (keys resolved by address/length, targets by the store) |
| `LoadModelObjectLOD` gates on `(modelObj->lodPresentMask >> level) & 1` | CONFIRMED |
| level consumed by `FUN_1424b3690`: clamps `mgr+0x1705`, resource bits 6..8 / 9..11, object bits 3..5; refusal while `mgr+0xd58 > mgr+0xdac` | CONFIRMED |
| distance→level producer, `FadeDistanceMultiplier`/`LODBias` consumers, names of the two resource bitfields, writer of `mgr+0xdac` | NOT FOUND (§1.6) |
| 3-in-flight throttle `[[0x14735b590]+0x168]+0x2c`, cap 3 | CONFIRMED |
| mesh page bytes accumulate in `+0x28` as the sum of 5 size components from `0x1423e64e0` | CONFIRMED |
| LRU eviction `while bytes(+0x28) > cap(+0x2c)`, skipping nodes tagged with the current frame | CONFIRMED as a rule, in a sibling cache class |
| 117's own mesh-page cap value/field (`0x5000000`-class immediate) | NOT FOUND — scans in §2.4 |
| mesh-page cap = `base × TerrainCacheSizeFactor` | INFERRED (factor exists; multiplication site not found) |
| `DAT_1474f56c8` = 0x2d8-byte engine object, vtable `0x1455d3020`, destroyed by `FUN_142364c20` | CONFIRMED |
| `+0x128` writer = `0x142365437`, source `adapterRecord+0x10` | CONFIRMED |
| `adapterRecord+0x10` = `DXGI_ADAPTER_DESC+0x110` = `DedicatedVideoMemory`, bytes | CONFIRMED |
| the API being `IDXGIAdapter::GetDesc` | INFERRED (structure + vendor-ID consumer, not a vtable name) |
| meaning of `[obj+0x161]` | NOT FOUND |
