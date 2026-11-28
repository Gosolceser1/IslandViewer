# Anno 117 — verification of `docs/anno117/decompiled` (2026-11-09)

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

**Game: Anno 117 only.** Every address below is in `Anno117.exe`
(sha256 `7a95636a8c8818e3e9be25d08753cc84ce64221e862f8f54a26afc4013493e6f`; it is the same file as the Steam
install `Bin\Win64\Anno117.exe` and as `tools\Anno117.exe`, which the Binary Ninja dumps were made from).
No Anno 1800 address, offset or structure is used here.

## 0. What was checked, and how

The folder holds 55 Binary Ninja HLIL dumps plus `MANIFEST.md`. The dumps make these claims:

| kind | where | claims |
|---|---|---|
| **A. entry** | `<label>_0x<addr>.c` + the function header | `<addr>` is a function entry and the dump is that function |
| **B. body** | the code | callees and string literals are those of the function |
| **C. role** | the `<label>` in the file name (and `BEZIERPATH.md` §2, which names them) | what the function does / which class it belongs to |
| **D. symbols** | names Binary Ninja printed (`bezier_tessellate`, `sqrtf`, `AK::TempAlloc::…`) | identity of a callee |
| **E. manifest** | `MANIFEST.md` | file count, per-file line counts, "BezierPath" scope |

Methods (at least two independent ones for every CONFIRMED role):

1. **Instructions — Ghidra 12.3, project `ghproj_117`.** `ghproj_117` did not exist; it was created for this
   check by importing `tools\Anno117.exe` with `analyzeHeadless … -import … -noanalysis` (temp root
   `%TEMP%\opencode\annore\ghproj_117`, `ghidra.ps1 --game 117 info`: image base `0x140000000`,
   208,560 functions, 0 instructions before this work). Every function was disassembled by flow and its
   body rebuilt in a **discarded** transaction (`v117_flow.py`), and decompiled by Ghidra (`v117_dump.py`).
2. **`.pdata`** — the covering `RUNTIME_FUNCTION` (276,925 entries, dir RVA `0x17730000`), unwind version 1.
3. **Byte references** — `ghidra.ps1 --game 117 refs <addr>` (rel32/RIP scan, `.pdata` excluded).
4. **Static PE reads** — strings at `LEA` targets (`annot.py`), float constants (`consts.py`), strings in the
   file (`strfind.py`). Leads only, except where a value is read at an address the instructions load.
5. **Shipped data** — `RdaConsole extract "<game>" data/base/config/export` (9 files, 66,430,385 bytes) and
   a tag census over the five export XMLs (`lits.py`): 11,296 distinct element names.
6. **Cross-dump comparison** — Binary Ninja callees/strings against Ghidra direct targets (`callcmp.py`,
   result `docs/anno117/scripts/verify-decompiled-2026-11-09/callcmp-117.tsv`).

Scripts: `docs/anno117/scripts/verify-decompiled-2026-11-09/`. Every heavy run went through
`tools/run_limited.py` (peak 3.2 GB committed, 0 pauses).

## 1. Findings that change the picture

### 1.1 The set is three things, not one

Only part of this set is BezierPath. Instruction and string evidence:

* **The embedded Luau VM.** The exe ships `luau-debugger` source paths
  (`D:\Projects\Anno8\Source\ExternalComponents\Lua\luau-debugger-dc8c3ef\…`, file offset `0x58f4850`),
  `LuauCompile*` flags (30 `Luau` hits) and Luau's own `attempt to index vector with '%s'` (`0x58f7e68`).
  The VM layout in the instructions agrees: TValue tag at `+0xC` (`0x144bf4de6 MOV EAX,[RDX+0xc]`),
  4-bit node-key tag (`0x144bf4da6 AND ECX,0xf`), vector keys hashed with 73856093/19349663/83492791
  (`0x466f45d`/`0x127409f`/`0x4f9ffb7` in `0x144bf3ce0`), pseudo-indices −10002/−10001/−10000
  (`0x144be8a90 MOV R9D,0xffffd8ee`, `CMP EDX,0xffffd8ef`, `CMP EDX,0xffffd8f0`), and closures with tag 7 and
  stack size 20 (`0x144be98c0`). Eighteen dumps are Luau or binding plumbing (§2). The Luau *function names*
  (luaH_get etc.) are **INFERRED**. What each one *does* is confirmed from its instructions.
* **The rdsdk Fx tween library.** `0x1440d2f70` registers the namespace `"rdsdk"` with the enums `EasingType`
  and `FxState` (`Pristine`/`Finished`/`Paused`/`Running`) and these classes, each by a call to a
  per-class registrar (call site → registrar → class-name `LEA`):

  | class | registrar | call site | class | registrar | call site |
  |---|---|---|---|---|---|
  | `Fx` | `0x1440ec190` | `0x1440d378d` | `FxReverse` | `0x1440e9e90` | `0x1440d4c68` |
  | `FxCallback` | `0x1440ebd30` | `0x1440d3e04` | `FxPropertyVector3Base` | `0x1440e9870` | `0x1440d4e1f` |
  | `FxCollection` | `0x1440eb8d0` | `0x1440d3ff2` | `FxPropertyVector3` | `0x1440e9410` | `0x1440d4f25` |
  | `FxDelay` | `0x1440eb470` | `0x1440d4202` | `FxPropertyQuaternionBase` | `0x1440e8df0` | `0x1440d514a` |
  | `FxLerp` | `0x1440eb010` | `0x1440d43a4` | `FxPropertyQuaternion` | `0x1440e8990` | `0x1440d5247` |
  | `FxLoop` | `0x1440eabb0` | `0x1440d46b9` | **`BezierPath`** | **`0x1440e8370`** | `0x1440d5475` |
  | `FxModify` | `0x1440ea750` | `0x1440d48fa` | `FxMove3D` | `0x1440e7f10` | `0x1440d5ae7` |
  | `FxPingPong` | `0x1440ea2f0` | `0x1440d4ab1` | `FxPath3D` / `FxRotate3D` | `0x1440e7ab0` / `0x1440e7650` | `0x1440d5cdd` / `0x1440d5ec9` |

  The registrars are one template: `0x1440e8370` ("BezierPath") and `0x1440ec190` ("Fx") are
  instruction-identical after address normalisation except `MOV R8D,0xa` vs `MOV R8D,0x2` (name length) and
  two type hashes (`0xaa1b57fe`/`0xaa1b57ff` vs `0x8e4fffb4`). Each sets `__tostring`.
* **BezierPath itself** — registrar `0x1440e8370`, its methods, the tessellator, the asset-property parsers.

### 1.2 The binding table, read from the instructions

The binding stores the implementation **before** it registers the name:
`LEA RCX,[impl]; MOV [RAX],RCX` (into the userdata that `0x144bea630`/`0x1440f6a80` returned), then
`MOV R8,<name>; CALL 0x144be98c0`. Register-level example: `Stop` is
`0x1440d37c6 LEA R12,"Stop"` … `0x1440d3834 LEA RCX,[0x1422a1290]; MOV [RAX+0x10],RCX` …
`0x1440d384a MOV R8,R12; 0x1440d384d LEA RDX,[0x1440f69a0]; 0x1440d3857 CALL 0x144be98c0`. `Update`:
`0x1440d38ed LEA RDI,"Update"` … `0x1440d38ff LEA RCX,[0x1438b3220]; MOV [RAX],RCX` …
`0x1440d3914 MOV R8,RDI; 0x1440d3921 CALL 0x144be98c0`. `BEZIERPATH.md` §2 paired each pointer with the name
registered **before** it, which shifted nine methods by one slot and put Fx methods on BezierPath:

| method (class) | implementation (store → register) | `BEZIERPATH.md` said |
|---|---|---|
| `Play` (Fx) | `0x143b64f7c` (`0x1440d3793` → `0x1440dfdb0` with `"Play"`) | — (file only) |
| `Pause` (Fx) | `0x1422a1280` (`0x1440d37ad`) | — |
| `Stop` (Fx) | `0x1422a1290` (`0x1440d3834` → `0x1440d3857`) | `0x1438b3220` ✗ |
| `Update` (Fx) | `0x1438b3220` (`0x1440d38ff` → `0x1440d3921`) | `0x1422a12b0` ✗ |
| `Factor` set (Fx) | `0x1422a12b0` (`0x1440d398e` → `0x1440d39b4`); get `0x1422a12a0` | `0x1440d6210` ✗ |
| `Duration` set (Fx) | `0x1440d6210` (`0x1440d3a22` → `0x1440d3a55`); get `0x1422a1250` | — |
| `EasingType` set (Fx) | `0x1440d6220` (`0x1440d3aef` → `0x1440d3b22`); get `0x1403d9a50` | `0x1440d6220` ✓ (wrong class) |
| `State` get (Fx) | `0x14054ffa0` (`0x1440d3bee` → `0x1440d3c14`) | `0x142281710` ✗ |
| `Add` (FxCollection) | `0x142281710` (`0x1440d4083` → `0x1440d40a5`) | — |
| `SetCallback` (FxLerp) | no impl pointer stored (wrapper `0x1440f7690`, `0x144bea630(…,1,…)`) | `0x1440e1c40` ✗ |
| `SetDuration` (FxLerp) | `0x1440e1c40` (`0x1440d44e8` → `0x1440d450a`) | `0x1440e1c30` ✗ |
| `SetEasingType` (FxLerp) | `0x1440e1c30` (`0x1440d453d` → `0x1440d455f`) | `0x144e44180` ✗ |
| `SetFxToLoop` (FxLoop) | `0x144e44180` (`0x1440d470f` → `0x1440d4731`) | `0x144e44140` ✗ |
| `SetLoopCount` (FxLoop) | `0x144e44140` (`0x1440d4766` → `0x1440d4788`) | — |
| `Reset` (BezierPath) | `0x14227e2a0` (`0x1440d54ed` → `0x1440d550f`) | ✓ |
| `AddPoint` | `0x14227e330` (`0x1440d5564` → `0x1440d5586`) | ✓ |
| `DeletePoint` | `0x14227e4c0` (`0x1440d55db` → `0x1440d55fd`) | ✓ |
| `CalculateApproximation` | `0x1440d6400` (`0x1440d5642` → `0x1440d5674`) | ✓ |
| `GetApproximationPosition` | `0x14227f1e0` = `JMP 0x14a3c4d40` (`0x1440d56c9` → `0x1440d56eb`) | thunk, "target not dumped" — now dumped |
| `GetApproximationDirection` | `0x14227f480` (`0x1440d5761` → `0x1440d5783`) | ✓ |
| `TangentScale` set | `0x143465fe0` (`0x1440d5902` → `0x1440d5928`); get `0x140be9a30` | ✓ |
| `Length`, `CurvePointCount`, `ApproximationPointCount`, `Minimum`, `Maximum` | getters `0x14050eee0`, `0x142c8aa00`, `0x142cd47c0`, `0x14063e050`, `0x1428b9cd0` | listed, no address |

The two binding methods agree on the bodies (method 1 + method 1′ on separate functions). The Fx setters
`Duration` `0x1440d6210` and `SetDuration` `0x1440e1c40` both write a float to `+8` when `+0x18 == 0`. The
setters `EasingType` `0x1440d6220` and `SetEasingType` `0x1440e1c30` both write an int to `+0x14`. The BezierPath
setter `TangentScale` `0x143465fe0` writes `+0x20`, which is the field `Reset` sets to 1/6.

### 1.3 BezierPath object facts confirmed on the instructions

* `Reset` `0x14227e2a0` restores **every** default, not just `+0x20`: `+0x20=0x3e2aaaab` (1/6),
  `+0x24=0x3dcccccd` (0.1), `+0x28=0x3a83126f` (0.001), `+0x2c=0`, `+0x30=0xffff00ff`, `+0x50..+0x58=0`,
  `+0x5c=+0x60=+0x64=0x3f800000` (`0x14227e2e0`…`0x14227e317`). It clears the point vector with
  `0x142280980(this+8, 0)` (`0x14227e2af`) and empties the 24-byte vector (`0x14227e2dc MOV [RBX+0x40],RCX`).
* Property parser `0x142ca4ab0`: target offsets `+0x20/+0x24/+0x28/+0x50/+0x5c/+0x2c/+0x08/+0x30`, defaults
  loaded from `[0x14638c190]=0x3e2aaaab`, `[0x14638c10c]=0x3dcccccd`, `[0x14638bfbc]=0x3a83126f`,
  `R9D=0xffff00ff`. The 32-bit word passed with each name is **FNV-1a-32 of the name**, for 8 of 8 names
  (e.g. `"TangentScale"` → `0x126529b8` at `0x142ca4adb`).
* `Minimum`/`Maximum` (`+0x50`/`+0x5c`) are the **axis-aligned bounds of the control points**. `0x14a3c40f0`
  initialises them to `FLT_MAX` (`0x7f7fffff`) and `-FLT_MAX` (`0xff7fffff`), then applies `vminss`/`vmaxss` over
  the first three floats of every 0x3C-byte point. They are not a parameter range.
* The tessellator `0x14227ebb0` writes the call argument to `+0x2c` (`0x14227ec02 MOV [RCX+0x2c],R10B`), reads
  `SegmentMinimum` `+0x24` (`0x14227ecfc`) and rebuilds the 24-byte array at `+0x38/+0x40`. It stores the
  first dword of the last entry, the cumulative length, at `+0x68` (`0x14227f1c1`/`0x14227f1c4`). Its 0.001
  is loaded from the **global** `[0x14638bfbc]` (`0x14227f018`), not from the object's `SegmentThreshold`
  field `+0x28`: no `[R13+0x28]` read exists in its 377 instructions.

## 2. Per-file verdicts

**A (entry)** is CONFIRMED for all 55 files: the dump's header names `sub_<addr>` (or the BN symbol of
`<addr>`), and Ghidra has a function there. 40 entries begin exactly at a `.pdata` `RUNTIME_FUNCTION` with
unwind version 1. For three of them (`0x14227ebb0`, `0x14227f480`, `0x145242948`) that entry covers only
the prologue chunk, so their bodies were rebuilt by flow. The other 15 are frameless leaves or thunks with
no own entry: `0x14227e570`, `0x143465fe0`, `0x1438b3220`, `0x143b64f7c`, `0x1440d6210`, `0x1440d6220`,
`0x1440d6400`, `0x1440e1c30`, `0x1440e1c40`, `0x140e7d8d0`, `0x144be8a90`, `0x144bf4c90`, `0x144bf4d70`,
`0x144bf5410`, `0x144e44140`. **B (body)** is CONFIRMED wherever the Ghidra direct targets equal the BN callees. Every
difference is a BN thunk resolution (`0x14a3c40f0` for thunk `0x14227e570`, `0x14a3d0c20` for `0x142280e60`,
`0x154f51e40` for `0x144bed220`, `0x15634d900` for `0x144fc24d8`) or BN folding a call into an intrinsic
(`__vsqrtss` for `CALL 0x145242948`). Full table: `callcmp-117.tsv`. Every BN string literal is a `LEA`
target in the instructions (0 missing). The table below covers **C (role)**.

| file | C: label | verdict | evidence |
|---|---|---|---|
| `asset_schema_0x143b3a010.c` | asset property-schema builder | **CONFIRMED** names / builder UNVERIFIED | 1,058 string `LEA`s, 1,058 distinct (5,317 insns); all 1,058 are element names in the shipped export XMLs; refs `"BezierPath"` at `0x143b3d63c`. The callee semantics (the "builder" part) were not read. |
| `assign_default_profile_0x14272c2e0.c` | only `AssignDefaultProfile` site | **CONFIRMED** | `refs 0x1456a4258` → 1 code reference, `0x14272c8b9`, inside `0x14272c2e0..0x14272caea`; `MOV RCX,0x6574697265686e49` ("Inherite") `0x14272c66b`, `CMP [RAX+8],0x646e4964` ("dInd"), `CMP word [RAX+0xc],0x7865` ("ex") = `InheritedIndex`; 14 of 15 identifier literals are shipped tags (`LoadFromDemoSavegame` is not) |
| `bezier_addpoint_0x14227e330.c` | `AddPoint` | **CONFIRMED** | binding `0x1440d5564`→`"AddPoint"`; its only callee is `0x14227e3b0` |
| `bezier_addpoint_helper_0x14227e570.c` | add helper | **IMPRECISE** | `0x14227e570 JMP 0x14a3c40f0`: a thunk to the bounds recompute, called by AddPoint (`0x14227e470`) and DeletePoint (`0x14227e528`) |
| `bezier_addpoint_impl_0x14227e3b0.c` | AddPoint impl, 60-byte record | **CONFIRMED** | `VMOVUPS ymm [RDX]`, `xmm [RDX+0x20]`, `VMOVSD [RDX+0x30]`, `0x14227e455 ADD [RDI+0x10],0x3c`; then `CALL 0x14227e570` and `CALL 0x14227ebb0`; the index is computed with `IMUL` (`0x14227e4a3`) |
| `bezier_addpoint_post_0x14227ebb0.c` | "addpoint post" | **WRONG** → tessellator | target of `CalculateApproximation` (`0x1440d6403 JMP 0x14227ebb0`), also called by AddPoint and DeletePoint; rebuilds `+0x38` (24-byte stride, `0x2aaaaaaaaaaaaaab`); `+0x2c` and `+0x68` writes (§1.3). The BN symbol `bezier_tessellate` is right. |
| `bezier_calculate_approximation_0x1440d6400.c` | `CalculateApproximation` | **CONFIRMED** | `0x1440d6400 XOR R8D,R8D; JMP 0x14227ebb0`; binding `0x1440d5642` |
| `bezier_caller_0x1440d2f70.c` | BezierPath script binding | **WRONG** (scope) | registers all of `rdsdk` (§1.1, 2,711 insns); BezierPath is one of 17 classes. BN symbol `AK::TempAlloc::DumpTempAllocsToFile` = `0x140399e40 RET 0`, the no-op destructor of the method userdata (`0x1440d381d MOV [RAX+0x18],RCX`): **WRONG name** (ICF fold) |
| `bezier_curve_0x142ca4ab0.c` | BezierCurve property parser | **CONFIRMED** | §1.3. In the data, `PathColor` (24), `Minimum`, `Maximum` are shipped tags; `TangentScale`, `SegmentMinimum`, `SegmentThreshold`, `Closed`, `BezierCurve` have 0 occurrences in the 5 export XMLs |
| `bezier_func_0x14227e4c0.c` | DeletePoint | **CONFIRMED** | binding `0x1440d55db`; `IMUL RCX,RDI,0x3c`, `CALL 0x145243590` (memmove), `0x14227e520 ADD [RBX+0x10],-0x3c`, bounds, tessellate, `CALL 0x14227e690` ×2 |
| `bezier_func_0x14227f480.c` | GetApproximationDirection | **CONFIRMED** | binding `0x1440d5761`; 24-byte entries at `+0x38`, parameter × `+0x68` (total length), `CALL 0x145242948` |
| `bezier_func_0x142281710.c` | (State) | **WRONG** → `FxCollection:Add` | `0x1440d4083 LEA RCX,[0x142281710]` → `"Add"` `0x1440d40a5`; body appends `fx->vtbl[0x18]()` to the vector at `+0x28/+0x30` |
| `bezier_func_0x1422a12b0.c` | (Update) | **WRONG** → Fx `Factor` setter | `0x1440d398e` → `"Factor"`; body sets `+0xc = +8 × factor`, state `+0x18 = 3` |
| `bezier_func_0x143465fe0.c` | TangentScale | **CONFIRMED** | `VMOVSS [RCX+0x20],XMM1; RET`; binding `0x1440d5902` |
| `bezier_func_0x1438b3220.c` | (Stop) | **WRONG** → `Fx:Update` | `0x1440d38ff`; `MOV RAX,[RCX]; JMP [RAX+0x10]` |
| `bezier_func_0x143b64f7c.c` | (none) | **WRONG** (class) → `Fx:Play` | `0x1440d3793 LEA R8,[0x143b64f7c]` with `"Play"`; `JMP [RAX+0x8]` |
| `bezier_func_0x1440d6210.c` | (Factor) | **WRONG** → Fx `Duration` setter | `0x1440d3a22` → `"Duration"`; `CMP [RCX+0x18],0; VMOVSS [RCX+8],XMM1` |
| `bezier_func_0x1440d6220.c` | (EasingType) | **WRONG** (class) → Fx `EasingType` setter | `0x1440d3aef` → `"EasingType"`; `MOV [RCX+0x14],EDX` |
| `bezier_func_0x1440d6400.c` | CalculateApproximation | **CONFIRMED** (duplicate) | same function as `bezier_calculate_approximation_0x1440d6400.c` |
| `bezier_func_0x1440e1c30.c` | (SetDuration) | **WRONG** → `FxLerp:SetEasingType` | `0x1440d453d`; `MOV [RCX+0x14],EDX; MOV RAX,RCX` |
| `bezier_func_0x1440e1c40.c` | (SetCallback) | **WRONG** → `FxLerp:SetDuration` | `0x1440d44e8`; `VMOVSS [RCX+8],XMM1` |
| `bezier_func_0x1440ea2f0.c` … `0x1440ebd30.c` (7) | "per-method descriptor stubs" | **WRONG** → class registrars | `FxPingPong`, `FxModify`, `FxLoop`, `FxLerp`, `FxDelay`, `FxCollection`, `FxCallback` (name `LEA`s; 285 insns each, 12-line normalised diff) |
| `bezier_func_0x1440ec190.c` | stub | **WRONG** → registrar for `"Fx"` | §1.1 |
| `bezier_func_0x144e44140.c` | (SetFxToLoop) | **WRONG** → `FxLoop:SetLoopCount` | `0x1440d4766`; `MOV [RCX+0x28],EDX; CMP EDX,-1; JG …; VMOVSS XMM0,[0x14638cf3c]` (=`0x4e6e6b28` = 1e9f) → `+8`. BN's `strncpy(arg1+8,"(knN",4)` is this float store |
| `bezier_func_0x144e44180.c` | (SetEasingType) | **WRONG** → `FxLoop:SetFxToLoop` | `0x1440d470f`; `+0x20 = fx->vtbl[0x18]()`, `+8 = count × fx.+8`, or 1e9f when count < 0 |
| `bezier_func_0x145242948.c` | `sqrtf` (BN library match) | **CONFIRMED** (behaviour) | exponent test `0x7f800000`; NaN → `BTS ECX,0x16` (`0x144fc2628`); negative → `CALL 0x144fc24d8` with `0x21`, result `0xffc00000`; else `SQRTSS` (`0x1452429dc`). Called after `VSQRTSS` (`0x14227ef81/87`) |
| `bezier_get_approximation_position_0x14a3c4d40.c` | GetApproximationPosition | **CONFIRMED** | binding stores `0x14227f1e0` (`0x1440d56c9`) = `JMP 0x14a3c4d40`; parameter clamped to [0,1] (`vmaxss`/`vminss` against `0x3f800000`), 24-byte entries |
| `bezier_length_recompute_0x14a3c40f0.c` | length recompute | **WRONG** → bounds recompute | §1.3; no length write |
| `bezier_member_fetch_0x144be8a90.c` | member fetch | **WRONG** → pseudo-index → TValue* | `MOV R9D,0xffffd8ee` / `0xffffd8ef` / `0xffffd8f0`, upvalue branch `MOVZX EAX,[R8+4]` |
| `bezier_member_lookup_byname_0x144be9730.c` | member lookup by name | **WRONG** → push string | stack check, `0x144bf6030(ptr,len)`, stores tag `5` at `top+0xc`, `top += 0x10`; no table access |
| `bezier_method_register2_0x144bea080.c` | method/callback registration | **WRONG** → table set from stack | index → table (`<−9999` → `0x144be8a90`); readonly byte `+4` → error; `0x144bf4de0` get / `0x144bf4ee0` new key; copy `top-1`; barrier; `top -= 0x20` |
| `bezier_method_register_0x144be98c0.c` | method registration | **WRONG** → push C closure | allocates via `0x144bf6cb0`, tag `7`, `isC=1`, stack size `0x14`, fn/cont/debugname, copies `nup` upvalues, pushes tag 7. Called as `(L, wrapper, "Stop", 1, cont)` (`0x1440d3844..57`) |
| `bezier_point_math_0x144bf4de0.c` | value dispatch / point math | **WRONG** → table get by key | `0x144bf4de6`: tag 0 → `0x1458f7328` nil; tag 3 → exact-integer test `VCVTTSD2SI`/`VCVTSI2SD`/`VUCOMISD` → `JMP 0x144bf4c90`; tag 5 → `JMP 0x144bf4d70`; else `0x144bf3ce0` + `0x144bf5410` loop |
| `bezier_props_register_0x142a71730.c` | BezierPath property parser | **CONFIRMED** | `"CreatedInPathEditor"` `MOV [RSP+0x28],0x13` → `LEA R8,[RBX+0x10]`; `"TransformOnlyStartPoint"` `0x17` → `[RBX+0x11]`; `"StartPositionDummyName"` `0x16` → `[RBX+0x18]` after `CALL 0x144f79a40` (free). Data: `CreatedInPathEditor` 2 tags (properties.xml, properties-meta.xml), `StartPositionDummyName` 1 (templates.xml), `TransformOnlyStartPoint` 0 in the export XMLs |
| `bezier_reader_0x1440e8370.c` | reader: resolves "BezierPath", indexes the value array | **WRONG** → Luau class registrar for `"BezierPath"` | §1.1; the "16-byte value array" it indexes is the **Luau stack/table TValues**, not BezierPath data |
| `bezier_reset_0x14227e2a0.c` | Reset, writes 1/6 at `+0x20` | **CONFIRMED**, incomplete | §1.3: also restores `+0x24..+0x64` |
| `bezier_reset_helper_0x142280980.c` | reset helper | **IMPRECISE** → `resize(n)` | /60 via `-0x7777777777777777`; shrink sets `end = begin + n·0x3c`; grow path max `0x444444444444444` |
| `bezier_resolve_helper2_0x140e7bef0.c` | resolve helper | **UNVERIFIED** | calls `0x140e7d450`, `0x144be9d00`, `0x140b940a0`; pushes copies and light-userdata `0xc1a`. No "resolve" found; caller semantics not traced |
| `bezier_resolve_helper3_0x140e7bb40.c` | resolve helper | **UNVERIFIED** | Luau stack ops with `__index`/`__newindex`/`__metatable` `LEA`s; role not established |
| `bezier_resolve_helper_0x140e7d450.c` | resolve helper | **UNVERIFIED** | builds `"" or "const "` (`0x14549cb45` / `0x145574dd4` = `"const "`) + type-name `std::string`, then metatable fields; role not established |
| `bezier_resolve_member_0x140e7d8d0.c` | resolve member | **WRONG** → stack-reference move | copies `{L,index,count}` from arg and zeroes the source, stores the name pointer (default `0x14549cb45` ""), pops extra slots; no lookup (46 insns) |
| `bezier_segment_0x14227e690.c` (added during this check) | segment | **IMPRECISE** → per-point tangent update | neighbour indices i−1/i+1, wrap if `+0x2c`; zeroes `+0xc..+0x23` of an isolated point; scales by `+0x20`; `CALL 0x145242948` |
| `bezier_value_call2_0x140b93a00.c` | value call | **WRONG** → get by light-userdata key | relative index fix (`+9999 < 10000`), 8000-slot limit, pushes tag `2`, `CALL 0x144be9bb0`, returns tag of `top-1` |
| `bezier_value_call_0x140b940a0.c` | value call | **WRONG** → set by light-userdata key | same prologue, pushes tag `2`, rotates it below the value, then the table-set tail (index → table). Exact Luau API name INFERRED |
| `bezier_value_compare_0x144bf5410.c` | value comparison | **CONFIRMED** | `AND tag,0xf`; equal tags; per tag: 1 bool, 2 lightuserdata (+ extra), 3 number (NaN guard), 4 three floats, default pointer |
| `bezier_value_convert_0x144bf3ce0.c` | value conversion | **WRONG** → key main position | per tag: bool `& ((1<<[+6])-1)`; number Murmur mix `0x5bd1e995`; vector primes; `×0x20 + [+0x20]` (node array) |
| `bezier_value_type3_0x144bf4c90.c` | type 3 handler | **WRONG** meaning → number-key get | `LEA EAX,[RDX-1]; CMP EAX,[RCX+8]; JNC; SHL 4; ADD [RCX+0x18]` (array part), else `VCVTSI2SD` key into the hash part. Tag 3 is **number**, not a handle |
| `bezier_value_type5_0x144bf4d70.c` | type 5 handler | **CONFIRMED** refined → string-key get | `MOVZX EAX,[RCX+6]`, mask × `[R9+0x10]` (string hash), `SHL 5`, walk while `(tag&0xf)!=5 \|\| key!=str` |
| `bezier_vector_grow_0x142280c80.c` | vector grow | **CONFIRMED** | `0x142280cbb MOV R9,0x444444444444444` (= UINT64_MAX/60) → `0x14038eb10` length error |

Totals: **17 CONFIRMED, 32 WRONG, 3 IMPRECISE, 3 UNVERIFIED** of 55 labels.

## 3. `MANIFEST.md`

| claim | verdict | evidence |
|---|---|---|
| file count / total lines | **CONFIRMED** | 55 `.c` files, 12,226 lines (`wc -l`). Another session added `bezier_segment_0x14227e690.c` while this check ran (the manifest went from 54/11,987 to 55/12,226) |
| per-file line counts | **CONFIRMED** 55/55 | every row equals `wc -l` (also after the line-1 stamps below, which replace an empty line) |
| title "BezierPath decompilation manifest" | **WRONG** (scope) | §1.1. A note was added under the title. `tools/annore/build_manifest.py` rewrites the file and would drop that note; the per-file stamps survive |

## 4. Anno 1800 carry-over

Nothing in this folder came from Anno 1800. The names come from `%TEMP%\opencode\name_bezier.py`, which
named the 117 functions in the 117 view (`view_1`) and *then* matched Anno 1800 functions to them (`view_3`,
"same … as the 117 parser"). So the dependency runs from 117 to 1800, not into this folder. No 1800
address, offset or structure appears in any file. One foreign name was found: the Wwise-style symbol
`AK::TempAlloc::DumpTempAllocsToFile`, which Binary Ninja applied to a folded `RET 0`. It is wrong.

## 5. Corrections applied

* **Line 1 of every `.c` file**, which was empty, now holds `/* VERIFIED 2026-11-09 … */` with that file's
  verdict and correct role (the `stamp.py` script; it refuses any file whose line 1 is not empty). Line counts
  are unchanged. The **file names were not changed**, because `BEZIERPATH.md`, `MANIFEST.md` and the other
  session's tools reference them.
* `MANIFEST.md`: a verification note under the title.

## 6. Wrong in `docs/anno117/BEZIERPATH.md` — corrected there on 2026-11-09

All items below were fixed in `BEZIERPATH.md` (rewritten from these findings). Three more were found
while rewriting it and are fixed there too:

* **Point record.** The doc said "five 3-float triples" (64 bytes). `0x14227e3b0` copies 12/12/12 bytes to
  `+0x00/+0x0C/+0x18`, 8 bytes to `+0x24` (`0x14227e409 VMOVSD [RAX]` only), one float to `+0x2C`
  (`0x14227e3c4`) and 12 bytes to `+0x30` (`0x14227e421`/`0x14227e425`), which totals 60.
* **Tangent rule.** The doc gave `(prev − cur)·s` / `(cur − prev)·s` as the rule. That is only the
  open-end case. An interior point gets `±(next − prev)`, its length clamped to `s·|neighbour − cur|`
  (Ghidra C of `0x14227e690`; four `VSQRTSS`, two `VDIVSS` at `0x14227e950`/`0x14227e9e3`).
* **Asset count.** The doc said "11 other assets". The 11 `<BezierPath />` include the definition itself,
  and one of them has no `<Template>` element.

The original list:

* §2 "24 files" (55 now); "1,057 property names" → **1,058**; the script-API table (9 wrong pairs, §1.2);
  "GetApproximationPosition … target not yet dumped" (it is dumped).
* §3 and §5: the "BezierPath member array of 16-byte typed values" is the **Luau TValue/table machinery**;
  type 3 = number, type 5 = string; the MurmurHash constant is in the number-key hash `0x144bf3ce0`, not in
  `0x144bf4c90`.
* §4b: the "playback" methods (`Play`, `Stop`, `Update`, `Duration`, `SetDuration`, `Factor`, `State`,
  `EasingType`, `SetEasingType`, `SetLoopCount`, `SetFxToLoop`, `SetCallback`, `ToValue`, `TimeElapsed`) belong to
  the Fx classes, not to BezierPath.
* §6: `Minimum`/`Maximum` are the control-point bounds, not a parameter range. The tessellator's 0.001 is a
  global constant, not the `SegmentThreshold` field. `Reset` restores all defaults.
* §7: the qword is `"Inherite"` (8 bytes), not `"Inherit"`.
* §9: the "eight per-method descriptor stubs" are the Fx class registrars.
* Confirmed in passing (shipped `assets.xml`): 52,994 `<Asset>`, `<Template>BezierPath</Template>` × 1,
  `<BezierPath />` × 11, `bezierpathstart` × 1 in `templates.xml`. `CreatedInPathEditor` "5" and
  `TransformOnlyStartPoint` "1" in `config.rda` are **UNVERIFIED**: the export XMLs hold 2 and 0, and the
  rest of `config.rda` was not searched.

## 7. Not established

* The roles of `0x140e7bef0`, `0x140e7bb40`, `0x140e7d450` (binding plumbing; callers not traced).
* Whether `0x143b3a010` *builds* a schema (only its 1,058 names were checked).
* Exact Luau API names for the VM helpers (behaviour confirmed, names INFERRED).
* The meaning of the point-record fields beyond `+0x00..+0x0B` (xyz, read by the bounds) and the tangent
  block `+0x0C..+0x23` written by `0x14227e690`.
