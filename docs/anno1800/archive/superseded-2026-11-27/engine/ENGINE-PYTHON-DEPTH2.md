# ENGINE — Python bridge, depth 2: `uiscenes` short names and `TextSources` property owners

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **both depth gaps closed for the sampled/recorded population.** Task 1 is answered for
11 of the 2,167 `uiscenes` classes (sampled, with a whole-image reference scan for each); Task 2 is
answered for **all 1,374** previously `inferred` `TextSources` property rows, by a value-set pass
over the whole registration body, not by sampling.

Machine-readable rows: [`engine-python-depth2.tsv`](engine-python-depth2.tsv) — 1,385 rows
(1,374 `TextSources` property rows + 11 `uiscenes` sample classes).

Input table: [`engine-python-api.tsv`](engine-python-api.tsv) (13,285 rows). Binary: `Anno1800.exe`
(430,808,600 B, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`) — the
same binary as [`ENGINE-PYTHON-BRIDGE.md`](ENGINE-PYTHON-BRIDGE.md). Project copy:
`ghproj_pydepth` (clone of `ghproj_claude_set`, in `%TEMP%\opencode\annore`). Nothing was executed;
no debugger was attached.

---

## 0. Answer

| gap | verdict | the one-line reason |
|---|---|---|
| **`uiscenes` short names** — does Python see `CBrowserDebugSceneObject` or `rdui::CBrowserDebugSceneObject`? | **Python sees the C++-qualified spelling.** The standalone short literal is a **C++ scene-object type-descriptor name**, not a Python attribute name. | the short literal has exactly **one** reference in the whole image (`0x142c833d0`), and it stores the pointer into a static descriptor (`0x14646e900+0x10`), never into a Python call; the class record carries the qualified literal at `+8`, and `PyObject_HasAttrString(record[0], record[1])` at `0x1400f6da5` uses *that* as the attribute name |
| **`TextSources` property owners** | **1,374 / 1,374 confirmed. 0 remain inferred. 0 reassigned** — every value-set owner equals the "class registered immediately before" owner the old extraction assumed. | the class thunk returns its own `param_1` (the `class_` handle); the property call's `RCX` traces back through the stack slots to the **class thunk call**, whose `R8` is the class-name literal; 1,631/1,631 chain-link functions were decompiled and return `param_1` on the reachable path |

---

## 1. Method

| step | what it establishes |
|---|---|
| `ghidra.ps1 --project ghproj_pydepth refs <addr>` | every reference in the image: Ghidra refs + `rel32`/RIP/`imm` byte encodings + qword slots in every section (vtables in `.xtext`), `.pdata` entries flagged and **not** counted. This is the reference scan used for the absence claim in §2.1 |
| whole-file byte scan through the project's PE reader (`_PeImage.scan_refs`) | the same RIP-relative scan, batched: one process, many addresses |
| `.pdata` (PE data directory 3, RVA `0x19a52000`, 279,568 × 12 B) parsed by hand in the PyGhidra session | exact function extents, including for the two functions that had no Ghidra function (`0x142c83380`, `0x14289b820`); bodies created **in memory only** in the disposable `ghproj_pydepth` copy |
| linear disassembly of the `TextSources` body (`scan_TextSources.reg.json`, 40,844 instructions) | the value-set pass (§3) runs on text produced by Ghidra's own disassembler for the exact `.pdata` extent |
| decompiler over **every** call target used as a chain link (1,631 functions, one `DecompInterface`) | the `return param_1` property is checked, not assumed (§3.2) |

Ghidra reports these two functions as `NO FUNCTION`; both were recovered through their `.pdata`
entry, disassembled over `[Begin, End)`, created with `createFunction`, and decompiled. Nothing was
saved back to disk.

---

## 2. Task 1 — the `uiscenes` short names

### 2.1 The scan

```
ghidra.ps1 --project ghproj_pydepth refs 0x1453cd1b8
== refs to 0x1453cd1b8
  0x142c833d0  rip-rel op8d             -
  1 reference(s) outside .pdata
```

**So the literal is referenced by exactly one instruction.** The scan is a byte scan of every
section of the 430,808,600-byte file (`rip-rel` + `rel32` + `imm` + qword slots), with `.pdata`
sources excluded; it reports one hit, a `LEA` at `0x142c833d0`.

A separate whole-file ASCII scan for `CBrowserDebugSceneObject` finds **4** occurrences: one
standalone at `0x1453cd1b8`, and three at offset +6 inside copies of the qualified string that start
at `0x1454869c0`, `0x145486d90`, `0x145486db8`. So only **one** standalone short name exists.

### 2.2 The function that references it

`.pdata` entry #138,696 covers `0x142c83380..0x142c834d3` (339 B); the body ends at the `RET` at
`0x142c834d1`. The function is a C++ **magic-static accessor**:

```
142c83397  MOV EAX,dword ptr [RBX]                  ; thread-local init guard
142c83399  CMP dword ptr [0x14646e8f8],EAX
142c8339f  JG 0x142c83416
...
142c833bc  CALL 0x1440c20d0                          ; type-info getter
142c833c2  MOVUPS XMM0,xmmword ptr [0x1462ed360]      ; 16-byte type hash (0x20e651f5,0x40d1672e,0xcdb3928c,0x1e05b4d3)
142c833c9  MOVUPS xmmword ptr [0x14646e900],XMM0
142c833d0  LEA RDX,[0x1453cd1b8]                     ; <-- the short literal
142c833d7  MOV qword ptr [0x14646e910],RDX           ; descriptor+0x10 = name
142c833de  MOV qword ptr [0x14646e918],RAX           ; descriptor+0x18 = typeinfo
142c833e5  LEA RAX,[0x1462ed378]
142c833ec  MOV qword ptr [0x14646e920],RAX           ; descriptor+0x20 = factory table
142c833f3  MOV dword ptr [0x14646e928],0x2           ; descriptor+0x28 = 2
142c83404  CALL 0x1443d5fb4                          ; finish init guard
142c83409  LEA RAX,[0x14646e900]                     ; return &descriptor
```

So the literal is a **field of a 0x30-byte static descriptor**:
`{ u32[4] type hash; char *name; void *typeinfo; void *factory; u32 n; }`.

The descriptor at `0x14646e900` is referenced **only twice**, both inside this accessor
(`0x142c833af`, `0x142c83409`). Nothing else in the image reads it.

### 2.3 What consumes the descriptor

`refs 0x142c83380` finds the real caller `0x14289c052` (plus a `jmp` alias at `0x142c834e0`).
The caller has no Ghidra function; recovered via `.pdata` #121,532:
`0x14289b820..0x1428a2807` (28,647 B, 1,764 decompiled lines).

It is the **scene-object type-registry constructor**: 561 repetitions of

```
uVar1 = FUN_142c7fee0();  FUN_1428a2ae0(param_1, uVar1, create_fn, destroy_fn, &UNK_140b9a050);
...
uVar1 = FUN_142c83380();  FUN_1428a2ae0(param_1, uVar1, FUN_1428bafe0, FUN_1428bb010, &UNK_140b9a050);
...                                                                          (line 119-120)
```

`FUN_1428a2ae0` is a `std::map` insert keyed by the descriptor's **16-byte hash** — decompiled
line 29 compares `0x10` bytes of `param_2` against the tree node
(`FUN_1443d8d00(plVar9 + 4, param_2, 0x10)`). The descriptor's `name` field is not touched by the
insert; it is carried for diagnostics/registration bookkeeping.

So: **the short name is a C++ type-registry key, on the C++ side of the engine.**

### 2.4 Where the Python class name comes from

The same class in the `uiscenes` body (`0x14295c590`):

```
14295cc8b  MOV qword ptr [RSP + 0x50],RBX        ; record+0x00 = scope (module)
14295cc90  LEA RAX,[0x1454869c0]                 ; "rdui::CBrowserDebugSceneObject"
14295cc97  MOV qword ptr [RSP + 0x58],RAX        ; record+0x08 = name      <-- row's evidence_address
14295cc9c  LEA RAX,[0x1461e56b8]
14295cca3  MOV qword ptr [RSP + 0x60],RAX        ; record+0x10 = typeinfo
14295cca8  MOV qword ptr [RSP + 0x68],0x48       ; record+0x18 = sizeof(T)
14295cce2  CALL 0x140147040                      ; record build
14295ccf0  CALL 0x1400f6d70                      ; pybind11 class init (record in RDX)
```

`0x1400f6d70` is the pybind11 type initialiser. Its **first** Python call uses the record's name
field as an attribute name:

```
1400f6d99  MOV RCX,qword ptr [RDX]        ; RCX = record[0] = scope
1400f6d9c  TEST RCX,RCX
1400f6d9f  JZ 0x1400f6db4
1400f6da1  MOV RDX,qword ptr [RDX + 0x8]  ; RDX = record[1] = the name literal
1400f6da5  CALL qword ptr [0x144eca4f8]   ; PyObject_HasAttrString(scope, name)
1400f6dab  CMP EAX,0x1
1400f6dae  JZ 0x1400f71d1                 ; present -> "generic_type: type \"%s\" already registered!"
```

Slot `0x144eca4f8` resolves to `PyObject_HasAttrString` (its `IMAGE_IMPORT_BY_NAME` at RVA
`0x5e50a44`, hint 600). The duplicate check and its failure message both take the name from
**record+8**, and record+8 holds `0x1454869c0` — the qualified literal.

Therefore **the Python attribute key is the C++-qualified name** — for this class from the
instruction above, and for the other 2,166 by the same shared code path (they all fill the same
record and call `0x1400f6d70`; 11 were sampled in §2.5).

### 2.5 Sample (11 of 2,167 classes)

2,167/2,167 `uiscenes` class rows are `::`-qualified: `rdui` 1,133, `phoenix` 993, `halo` 41.
Eleven were sampled: rows 0, 216, 432, … 2,160 of the class list (every 216th).

| class | qualified literal | name store | standalone short literal | refs of the short literal | reference site |
|---|---|---|---|---|---|
| `halo::CBuildmenuButtonBehaviourObject` | `0x1454868c0` | `143c42fd8` | `0x1454c1768` | 1 | `0x1441b90f6` (`LEA RDX` -> `[0x1464c20a8]`) |
| `phoenix::ObservableArray<CCustomizeModeRotation>` | `0x145488858` | `143ccf0c2` | **none** | — | — |
| `phoenix::ObservableArray<CInfoTip_IconTextGridObject>` | `0x14547ff30` | `143b1cf72` | **none** | — | — |
| `phoenix::ObservableArray<CObjectMenuPublicServiceObject>` | `0x14548e5d0` | `143e49acd` | **none** | — | — |
| `phoenix::ObservableArray<CSideNotificationCategoryItem>` | `0x145434008` | `14310f3b7` | **none** | — | — |
| `rdui::CBrowserDebugSceneObject` | `0x1454869c0` | `14295cc97` | `0x1453cd1b8` | 1 | `0x142c833d0` (in `FUN_142c83380`) |
| `rdui::CDocklandsTradeContractObject` | `0x145461bb0` | `1436e6f5d` | `0x14538b278` | 1 | `0x142acdd99` -> `[0x146450858]` |
| `rdui::CMPLobbyCoopPlayerBtnsAccessibility` | `0x14548ceb0` | `143db01f9` | `0x145445758` | 1 | `0x14337166a` -> `[0x1464944b0]` |
| `rdui::CObjectMenuScenarioRuinsSceneObject` | `0x14548eca0` | `143e4e025` | `0x1454188b8` | 1 | `0x142f42b97` -> `[0x146489468]` |
| `rdui::CSecondPartyObject` | `0x145442a80` | `1432df7c8` | `0x1453e76f8` | 1 | `0x142d4aadc` -> `[0x14647c460]` |
| `rdui::CWorldCardScenarioBadgesListObject` | `0x145309840` | `142433229` | `0x1453fb078` | 1 | `0x142dec680` -> `[0x146484ba8]` |

For the seven with a standalone short literal the pattern is identical: one `LEA` of that literal,
one store into `descriptor+0x10`, one `CALL 0x1443d5fb4` (init guard), `LEA RAX,[descriptor]` and
return. For the four `phoenix::ObservableArray<...>` classes **no standalone short string exists at
all** (the short form is `ObservableArray<...>`, which only occurs inside the qualified string).

### 2.6 Verdict and limits

* **Verdict: Python sees the qualified spelling.** The short spelling is the name of a C++ UI
  scene-object type descriptor, registered into a C++ type map keyed by a 16-byte hash. It is not
  passed to any `Py*` function and is not reachable from a Python attribute path.
* **Sample size: 11 / 2,167.** For each sampled class the short literal was scanned over the whole
  image (`_PeImage.scan_refs`, 430,808,600 B) and has exactly one reference.
* **Limit (final install call).** `0x1400f6d70` performs only the name duplicity check and the
  `__pybind11_module_local_v3_msvc__` capsule set (`0x1400f7182` -> `PyObject_SetAttrString`,
  slot `0x144eca508`). The call between record-fill and init, `0x140147040`, is a 21-byte
  argument-spill stub in the shipped file
  (`48 89 4C 24 08 / 48 89 54 24 10 / 4C 89 44 24 18 / 4C 89 4C 24 20 / C3`), so the final
  `PyObject_SetAttrString(scope, name, type)` is not statically visible. This does not weaken the
  verdict: the record has **one** name field (record+8), and the only name the registration code
  reads is that field — there is no second spelling for an install path to use.
* **What the short name *is* used for** is the C++ registry (§2.3); whether a game-side UI factory
  looks a type up by hash or by name is outside this question and not claimed.

---

## 3. Task 2 — `TextSources` property owners

### 3.1 The body

`TextSources` registration body = `0x14120dfb0..0x141250db5` (273,925 B, from `.pdata`), first
instruction `MOV [RSP+8],RCX`, last `RET` at `0x141250db4`.

Opcode census over all 40,844 instructions:

| mnemonics | count | consequence |
|---|---:|---|
| `MOV` | 17,978 | — |
| `LEA` | 15,129 | — |
| `CALL` | 4,692 | 1,818 distinct targets |
| `XOR` / `STOSB.REP` | 1,374 / 1,374 | byte zero-fill of stack temporaries (paired `LEA RAX,[RSP+n] / XOR EAX,EAX / MOV ECX,1 / STOSB.REP`) |
| `NOP` | 292 | — |
| `PUSH` / `POP` / `SUB` / `ADD` / `RET` | 1 / 1 / 1 / 1 / 1 | prologue + epilogue |
| **any `J*` / `LOOP`** | **0** | **the body is one straight-line block** |

No branch means a linear simulation is not an approximation of the control flow: it **is** the
control flow. This is what makes the value-set pass exact here.

### 3.2 The chain, and why `RAX == RCX`

Worked example, `TextSourceRoots.Account` (`engine-python-api.tsv`, inferred before this pass):

```
14120e7fb  LEA R8,[0x145157b08]        ; "TextSourceRoots"
14120e802  MOV RDX,[RSP + 0xd38]       ; module object (loaded indirectly at 0x14120e7f0/0x14120e7f3)
14120e80a  LEA RCX,[RSP + 0x1988]      ; class_ handle buffer
14120e812  CALL 0x1412838a0            ; pybind11 class_ ctor -> RAX = &handle
14120e817  MOV [RSP + 0xd40],RAX       ; slot 1
14120e81f  MOV RAX,[RSP + 0xd40]
14120e827  MOV [RSP + 0xd48],RAX       ; slot 2
14120e82f  MOV RAX,[RSP + 0xd48]
14120e837  MOV [RSP + 0xd50],RAX       ; slot 3
14120e83f  LEA R8,[RSP + 0x20]
14120e844  LEA RDX,[0x145157838]       ; "Account"
14120e84b  MOV RCX,[RSP + 0xd50]       ; <- the class_ handle  (the "one indirect load")
14120e853  CALL 0x141283980            ; def property -> installs "Account" on RCX
```

`0x1412838a0` is the per-class thunk: `FUN_1412838a0(param_1 = handle buffer, param_2 = scope,
param_3 = name)`; it fills a pybind11 `type_record` (`record+0 = param_2`, `record+8 = param_3`),
calls `0x140147040` and `0x1400f6d70`, writes the object to `*param_1` and **returns `param_1`**.
`0x141283980`, `0x141283a70` and `0x141283d30` each build a `cpp_function` (`0x1400f2a10` /
`0x1400f2a70`) and call the shared installer `0x140984870(param_1 /*scope*/, param_2 /*name*/, fn)`,
then **`return param_1`**; `0x140984870` reaches `PyObject_SetAttrString` at `0x140984a46`
(slot `0x144eca508`).

So every registration thunk in this body returns its scope argument. That is the property the
simulation uses, and it was **checked for every function that appears on any chain**:

| check | result |
|---|---|
| distinct call targets used as a chain link | **1,631** |
| decompiled | 1,631 / 1,631 (0 `NO FUNCTION`, 0 decompile failures) |
| returns `param_1` only | 1,318 |
| returns `param_1`, plus an unreachable `swi(3)` trap return | 313 |
| `void`, or returns anything else on the reachable path | **0** |

The 313 with a second return are the pybind11 "cannot initialise type" paths;
`0x1412d5210` is one: `return param_1;` at decompiled line 105, then
`FUN_1400ee190 / FUN_1443d81d4 / pcVar7 = (code *)swi(3)` at line 112.

**Robustness check (conservative replay).** Re-running the same pass with a model that *invalidates*
every tracked register written by an instruction the model does not understand — 3,056 such writes:
1,374 × `MOV RDI,RAX` (zero-fill pointer), 1,374 × `MOV ECX,0x1` (zero-fill count), 305 ×
`MOV RAX,qword ptr [RAX]` (indirect load), 1 × `PUSH RDI`, 1 × `POP RDI`, 1 × `MOV EAX,ecx` —
still resolves **1,374 / 1,374** rows to a class-name literal. The owner therefore does not depend
on any unmodelled write.

### 3.3 The pass

Model, per instruction, over the straight-line body:

* `MOV reg,[RSP+X]` / `MOV [RSP+X],reg` — stack slot propagation;
* `LEA reg,[imm]` / `LEA reg,[RSP+X]` / `MOV reg,imm` — literal and frame-pointer values;
* `CALL t` — `RAX := ('ret', site, RCX_at_site)`, and `RCX/RDX/R8/R9/R10/R11` clobbered;
* anything else that writes a tracked register — invalidated;
* owner of a registration call = walk `RCX` back through `('ret', …)` links to the **last call whose
  `RCX` is not a return value**; that call must be a class thunk, and its `R8` must be one of the 305
  class-name literals of the `TextSources` class rows.

Result:

| item | value |
|---|---|
| property rows that were `inferred` | 1,374 |
| resolved to a class-thunk call whose `R8` is a class-name literal | **1,374** |
| distinct owners | **194** |
| owner == previous owner ("class registered immediately before") | **1,374** |
| owner != previous owner | **0** |
| chain depth | median 14, p90 148, max 356 (`EnableAdvancedButtonMapping`) |
| rows left `inferred` | **0** |

The 194 owners are exactly the 194 classes that own at least one property; the class thunk is a
separate generated function per class (194 distinct thunk targets, e.g. `0x1412e10c0` 127 rows,
`0x1412838a0` 111, `0x1412cf480` 79).

Top owners: `COptionsManagerTextSource` 127, `TextSourceRoots` 111, `CItemAssetTextSource` 79,
`CGameObjectTextSource` 75, `CConstructionAreaTextSource` 38, `CPropertyResidence7TextSource` 31,
`CPropertyMonumentTextSource` 31, `COnlineManagerTextSource` 28.

### 3.4 Per-row status

Every row in [`engine-python-depth2.tsv`](engine-python-depth2.tsv) with `status = confirmed` is a
value-set result: `previous_owner` is the order-based owner the old extraction used,
`resolved_owner` is the class whose thunk call roots the `RCX` chain, and `evidence_address` is the
`CALL` that registers the property (the same address as in `engine-python-api.tsv`).

25 of them, one per owner, spread over the whole body:

| property | owner (resolved) | property call | `RCX` load | class thunk call | class thunk |
|---|---|---|---|---|---|
| `AICheats` | `CCheatManagerTextSource` | `141217e3c` | `141217e34 MOV RCX,[RSP+0x3118]` | `141217c2c` | `0x1412aec00` |
| `AddAssemblyOptionsCount` | `CItemAssetTextSource` | `14122944f` | `141229447 MOV RCX,[RSP+0x7050]` | `14122802f` | `0x1412cf480` |
| `AllowedInCurrentRegion` | `CProductAssetTextSource` | `141238508` | `141238500 MOV RCX,[RSP+0xa870]` | `1412380be` | `0x1412eb1c0` |
| `Amount` | `CConditionItemUsedTextSource` | `141219fba` | `141219fb2 MOV RCX,[RSP+0x38a0]` | `141219e0e` | `0x1412b1230` |
| `Amount` | `CTradeOfferInfoTextSource` | `14124b78d` | `14124b785 MOV RCX,[RSP+0xf120]` | `14124b67b` | `0x1413086a0` |
| `ArcticIllnessInfectionChance` | `CPropertyIncidentInfectableTextSource` | `14123ba29` | `14123ba21 MOV RCX,[RSP+0xb4a8]` | `14123b748` | `0x1412f1010` |
| `AsBool` | `CInfoTipContextValueTextSource` | `1412274ff` | `1412274f7 MOV RCX,[RSP+0x6a40]` | `1412273ed` | `0x1412ce290` |
| `AvatarPortrait` | `CMetaPropertyProfileTextSource` | `14122d690` | `14122d688 MOV RCX,[RSP+0x8058]` | `14122d57e` | `0x1412d9920` |
| `BuildMode` | `CBuildModeManagerTextSource` | `141217134` | `14121712c MOV RCX,[RSP+0x2e10]` | `141217089` | `0x1412acd00` |
| `CharacterGUID` | `CNotificationTypeCharacterTextSource` | `14122f48a` | `14122f482 MOV RCX,[RSP+0x8770]` | `14122f403` | `0x1412de190` |
| `ConditionKey` | `CConditionGoodsInRangeBaseTextSource` | `141219282` | `14121927a MOV RCX,[RSP+0x35b0]` | `14121923e` | `0x1412b0ce0` |
| `ConditionKey` | `CConditionQuestDeliveryTextSource` | `14121b3b0` | `14121b3a8 MOV RCX,[RSP+0x3d30]` | `14121b36c` | `0x1412b2500` |
| `ConditionKey` | `CConditionRecipeResearchCompletedTextSource` | `14121d589` | `14121d581 MOV RCX,[RSP+0x44b8]` | `14121d545` | `0x1412b3940` |
| `Costs` | `CRenovatabilityCheckerTextSource` | `1412441a5` | `14124419d MOV RCX,[RSP+0xd3d8]` | `1412440fa` | `0x1412fd400` |
| `CurrentDelta` | `CPropertyEcoSystemProviderTextSource` | `14123a4a8` | `14123a4a0 MOV RCX,[RSP+0xaff0]` | `14123a464` | `0x1412ef160` |
| `DaytimeString` | `CDaytimeManagerTextSource` | `14121f79b` | `14121f793 MOV RCX,[RSP+0x4c58]` | `14121f68b` | `0x1412b70c0` |
| `EffectCategoryName` | `CNewspaperEffectDescTextSource` | `14122ec20` | `14122ec18 MOV RCX,[RSP+0x8550]` | `14122eaa7` | `0x1412dc670` |
| `GetUnlockConditionFluffText` | `CRecipeAssetTextSource` | `141243b54` | `141243b4c MOV RCX,[RSP+0xd220]` | `141243974` | `0x1412fc670` |
| `HarshAirEventActive` | `CGreenGameJamHelperTextSource` | `1412260eb` | `1412260e3 MOV RCX,[RSP+0x6590]` | `1412260a7` | `0x1412cbe00` |
| `HighscoreData` | `CMetaPropertyHighscoreTextSource` | `14122cae4` | `14122cadc MOV RCX,[RSP+0x7dd0]` | `14122ca39` | `0x1412d8760` |
| `IsArea` | `CTextSourceObjectWrapperTextSource` | `141248751` | `141248749 MOV RCX,[RSP+0xe5c8]` | `14124863f` | `0x141305090` |
| `IsMicMuted` | `CVoiceChatTextSource` | `14124c921` | `14124c919 MOV RCX,[RSP+0xf628]` | `14124c8dd` | `0x141309fa0` |
| `IsWatered` | `CPropertyWateredTextSource` | `141242f97` | `141242f8f MOV RCX,[RSP+0xcf28]` | `141242f53` | `0x1412fb660` |
| `MetaStorage` | `CEconomyManagerTextSource` | `14122038d` | `141220385 MOV RCX,[RSP+0x4fb8]` | `141220349` | `0x1412b81c0` |
| `ObjectLists` | `CAreaObjectManagerTextSource` | `14121544a` | `141215442 MOV RCX,[RSP+0x27a0]` | `1412153d3` | `0x1412a9d30` |

### 3.5 Limits

* The pass is an intra-procedural stack/register simulation, not SSA. It is exact for this body
  because the body has **no branches** and because the `return param_1` property was verified for
  every link on every chain (1,631/1,631). It is not a general dataflow engine.
* `previous_owner` is reconstructed by the rule `ENGINE-PYTHON-BRIDGE.md` §4.2 states (owner = the
  class row registered immediately before); it is not stored in `engine-python-api.tsv`, which has
  no owner column.
* "Owner" = the class object the registration installs the attribute on. Whether a subclass
  overrides the property at run time is not addressed (no execution).
* 2,979 other `TextSources` rows (2,674 `method` + 305 `class`, already `confirmed`) were not
  re-derived; this pass covers the 1,374 `method` rows that were `inferred`.
* 1,374 property rows share 194 owners; the remaining 111 class rows of the module own only
  methods, so no property row can point at them.

---

## 4. `engine-python-depth2.tsv`

```
module  name  previous_owner  resolved_owner  status  evidence_address
```

| status | meaning |
|---|---|
| `confirmed` | value-set owner equals the order-based owner; the row is now instruction-backed (`resolved_owner` and `evidence_address`) |
| `confirmed_reassigned` | value-set owner differs from the order-based owner (0 rows) |
| `confirmed_qualified` | `uiscenes` sample: the Python class key is the C++-qualified spelling as in `engine-python-api.tsv`; the standalone short literal is a C++ type-descriptor name, not a Python key (§2) |

1,385 rows: 1,374 `TextSources` + 11 `uiscenes` samples. For a `uiscenes` row `evidence_address`
is the instruction that stores the class-name literal into the class record (`0x14295cc97` for
`rdui::CBrowserDebugSceneObject`), not a registration `CALL`; `previous_owner` and `resolved_owner`
are then the same spelling because the question there was the spelling, not the owner.

---

## 5. Reproducing

Scratch scripts (not part of the repository), `%TEMP%\opencode\pyapi\`:

| script | job |
|---|---|
| `t1_short.py` | `.pdata` lookup for `0x142c833d0`, recover `FUN_142c83380`, decompile, show the literal store |
| `t1b.py`, `t1c.py` | reference/string scans; 11-class sample (`t1_sample.json`) |
| `t1d.py`, `t1e.py` | recover `FUN_14289b820` (registry ctor); uiscenes class-registration site; `FUN_1428a2ae0` |
| `t1h.py` | `PyObject_HasAttrString` slot resolution + `0x1400f6d70` import calls |
| `t2_valueset.py` | the value-set pass over `scan_TextSources.reg.json` -> `t2_rows.json`, `t2_links.json` |
| `t2_audit.py`, `t2_conservative.py` | every `RCX` write is a modelled form (4,081 `MOV RCX,[RSP+X]`, 610 `LEA RCX,[RSP+X]`, 1,374 `MOV ECX,imm`, 0 unmodelled); conservative replay with all unmodelled register writes invalidated |
| `t2_links.py` | decompile every chain-link target -> `t2_link_returns.json` |
| `t2_sample.py`, `t2_tsv.py` | evidence table and the TSV |

Commands:

```
set ANNO_JVM_MAX=4g
tools\annore\ghidra.ps1 --project ghproj_pydepth refs 0x1453cd1b8
tools\annore\ghidra.ps1 --project ghproj_pydepth py-query %TEMP%\opencode\pyapi\t2_valueset.py
tools\annore\ghidra.ps1 --project ghproj_pydepth py-query %TEMP%\opencode\pyapi\t2_links.py
```
