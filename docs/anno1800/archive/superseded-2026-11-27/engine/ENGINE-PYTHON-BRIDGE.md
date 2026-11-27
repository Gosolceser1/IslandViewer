# ENGINE — the Python 3.5 binding surface (C++ → Python)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **static extraction complete for the six module initialisers and their first-level
registration helpers**. Machine-readable table: [`engine-python-api.tsv`](engine-python-api.tsv)
(13,285 rows). Every row carries the address of the instruction that proves it.

This document describes *what the engine exposes to Python*, not how the game uses it. The game is
not installed; nothing here was executed. All statements are from `Anno1800.exe`
(sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`).

---

## 1. The six modules

All six entry points have the same shape, verified instruction by instruction:

```
Py_GetVersion()                                        ; CALL qword ptr [0x144eca428]
strncmp(version, "3.5", 3)                             ; CALL 0x1443f7b00
if (version[3] is not a digit) {                       ; CMP CL,0x9 / JBE error
    PyModuleDef *def = HeapAllocate(0x68);             ; CALL 0x1443d5968
    def->m_base.m_index = -1;  def->m_size = -1;
    def->m_name = "<module>";                          ; LEA RCX,[<name>]; MOV [RAX+0x28],RCX
    PyObject *m = PyModule_Create2(def, 0x3f5);        ; CALL qword ptr [0x144eca438]  (0x3f5 = 1013, CPython 3.5 API version)
    register_<module>(&m);                             ; CALL <registration body>
}
else PyErr_Format(PyExc_ImportError,
                  "Python version mismatch: module was compiled for Python %s, but the interpreter "
                  "version is incompatible: %s.", "3.5", Py_GetVersion());
```

| module | `PyInit_*` | `PyModuleDef.m_name` (string address) | store site | `PyModule_Create2` | registration body |
|---|---|---|---|---|---|
| `Anno6` | `0x1415ec250` | `0x1451810f8` = `"Anno6"` | `0x1415ec2c4` | `0x1415ec2db` | **`0x1415ec380`** (17,153 B) |
| `TextSources` | `0x14120de80` | `0x145157af8` = `"TextSources"` | `0x14120def4` | `0x14120df0b` | **`0x14120dfb0`** (273,925 B) |
| `anno7` | `0x1415f0b30` | `0x1451814e8` = `"anno7"` | `0x1415f0ba4` | `0x1415f0bbb` | **`0x1415f0c50`** (470 B) |
| `rdmath` | `0x1415f06c0` | `0x145180da8` = `"rdmath"` | `0x1415f0734` | `0x1415f074b` | **`0x1415f07e0`** (839 B) |
| `scriptengine` | `0x1415f0e30` | `0x145181508` = `"scriptengine"` | `0x1415f0ea4` | `0x1415f0ebb` | **`0x1415f0f50`** (339 B) |
| `uiscenes` | `0x14295c460` | `0x14535df80` = `"uiscenes"` | `0x14295c4d4` | `0x14295c4eb` | **`0x14295c590`** (14,773 B) |

> **Tool caveat (2026-11-08).** Binary Ninja 6.0's export-symbol list assigns two of
> these names to the wrong addresses: `PyInit_TextSources` at `0x14120ae80` and
> `PyInit_Anno6` at `0x1415ec258`. The PE export directory and `engine-exports.tsv`
> are authoritative (`0x14120de80`, `0x1415ec250`); at BN's addresses the bytes are a
> single `stc` and `int3`, not prologues. Verify export addresses against the PE table,
> not against a decompiler's symbol list.

The fixed strings live in `.xtext`, not `.rdata`:
`0x145157a5c` = `"3.5"`, `0x145157a60` = the version-mismatch format,
`0x1451576e0` = `"Internal error in module::module()"`.

`anno7` and `uiscenes` call `PyObject_SetAttrString(module, "__doc__", <str>)` at
`0x1415f0da0` / `0x14295c6f0` (`__doc__` at `0x145180d10`, value at `0x1451814f0`
`"Anno7 python api module"` / `0x14535df20` `"Anno7 ui model interface classes"`).

## 2. The binding library is pybind11

Not inferred from style — the shared helpers and their literals identify it:

| evidence | address |
|---|---|
| `__pybind11_module_local_v3_msvc__` used as an attribute key by the class initialiser | `0x145056c00`, loaded at `0x1400f7177`, stored at `0x1400f7182` |
| signature strings such as `"({%}, {str}) -> None"` | `0x14517fc70` (used at `0x141620be7`) |
| `"generic_type: type \""`, `"generic_type: cannot initialize type \""` | `0x145056c38`, `0x1450573d8` |
| `"implicitly_convertible: Unable to find type "` | returned by `0x140139660` / `0x1400ee120` |
| `function_record` shape: `+0x00` name, `+0x30` dispatcher, `+0x38` bound target, `+0x59` flags, `+0x68` scope — built at `0x141620ba8..0x141620bc7`, then `cpp_function::initialize_generic` | alloc `0x1400f2a10`, init `0x1400f2a70` |

Two pybind11 idioms appear, and they shape the whole extraction:

* **name taken from the caller** — a shared helper per signature (e.g. `0x141610e30`,
  `0x14128b2d0`) receives `name` in `RDX` and the bound function in `R8`;
* **name baked into a per-entity thunk** — a generated clone (e.g. `0x141620b40`,
  `0x141611080`) loads its own literal, stores it at `function_record+0`, and calls
  `PyObject_SetAttr`/`PyObject_SetAttrString` itself.

## 3. Method

1. **Exact function extents.** The PE exception table is the `.data` block (`RVA 0x19a52000`,
   279,568 × 12 B `{Begin, End, UnwindInfo}`). Every analysed function is bounded by its
   `.pdata` entry, not by a heuristic — the earlier 16 KiB truncation of `0x1415ec380`
   (real size 17,153 B) and the 274 KiB `TextSources` body come from this table.
2. **Disassembly.** `DisassembleCommand` restricted to each `[Begin, End)` range, then every
   instruction is walked. 3,313 (`Anno6`), 40,844 (`TextSources`), 121 (`anno7`), 200
   (`rdmath`), 80 (`scriptengine`), 3,567 (`uiscenes`) instructions at module level plus
   3,166 first-level callee bodies (137 / 1,818 / 5 / 10 / 9 / 1,191 respectively).
3. **Operand resolution.** RIP-relative operands are read from the decoded instruction text
   (`[0x…]` and `MOV reg,0x…`), then resolved in one batch against the image: 29,537 distinct
   addresses, 10,717 of which hold printable strings. Character-pointer dereference is done
   one level deep, so a table entry that points at a name is resolved.
4. **Import resolution.** `CALL qword ptr [slot]` slots in `.xtext` hold the **RVA of an
   `IMAGE_IMPORT_BY_NAME`** (`{u16 hint; char name[]}`), e.g. `0x144eca428 → 0x5e52a8c →
   "Py_GetVersion"`. This is how every `Py*` call in this document is named. It also means the
   static file is not the runtime state: the packer's loader replaces these slots at startup.
5. **Name recovery** — the three rules every row cites:

| rule | what is read | evidence form |
|---|---|---|
| **R1** | the literal that is the last write of `RDX` before a `CALL`, where `RCX` is the registration scope | `LEA RDX,[0x…]` at address *A* + `CALL` at address *B* |
| **R2** | the literal stored at `function_record+0` immediately after `CALL 0x1400f2a10`, inside a direct callee | `MOV [reg],reg2` at address *A* |
| **R2c** | the same R3 shape applied to a direct callee (a generated per-class thunk) | ctor/store addresses inside the callee |
| **R3** | the literal stored at `[class_record+8]` before `CALL 0x140147040`, whose record is then handed to the class initialiser `0x1400f6d70` | `MOV [reg+8],reg2` at address *A* |

6. **Kind assignment.** `RCX` is abstractly interpreted across the function (register copies,
   stack slots, `RAX` after a call). A scope that resolves to a class handle produced by that
   class' initialiser gives `method`; a scope that resolves to the module object gives
   `function`; the enum-value helper gives `constant`; a class record gives `class`.
   Where the scope is a stack temporary whose provenance is lost, the row is `unknown`.

Confidence is defined against the **kind**, not the name:

* `confirmed` — the registration call and the name literal are in the same function and the
  scope resolves (R1/R2/R2c/R3 with a resolved scope);
* `inferred` — the name is confirmed but the kind rests on the helper's semantics (e.g. a
  property helper always attaches to a class, but which class is taken from the linear
  class/property order);
* `open` — a registration call is visible, the name is visible, the owning scope is not.

Duplicate registration of the same name is collapsed in the TSV to one row per
`(kind, name, owner)`; the site count per module is in §4.

## 4. Per-module surface

| module | rows | class | method | constant | function | module | unknown | registration sites |
|---|---|---|---|---|---|---|---|---|
| `Anno6` | 362 | 22 | 259 | 81 | – | – | – | 367 |
| `TextSources` | 4,353 | 305 | 4,048 | – | – | – | – | 4,385 |
| `anno7` | 1 | – | – | – | – | 1 | – | 1 |
| `rdmath` | 14 | 3 | 11 | – | – | – | – | 16 |
| `scriptengine` | 7 | 1 | 6 | – | – | – | – | 7 |
| `uiscenes` | 8,548 | 2,167 | 6,380 | – | – | 1 | – | 8,548 |

Totals: **13,285 rows** — **13,219 `confirmed`, 66 `inferred`, 0 `open`** (the 1,374 `TextSources`
owners were promoted by `ENGINE-PYTHON-DEPTH2.md`); by kind 10,704 `method`, 2,498 `class`, 81
`constant`, 2 `module`.

### 4.1 `Anno6` — the gameplay/console API (`0x1415ec380`)

22 class records, all in the module body or in one of its 12 class thunks. The names match
existing, independently-derived usage in this knowledge base (`Anno6.Console.print` in
`CONTENT-LAYERS.md`, `Anno6.GameEvents.onCameraSequenceEnd` in `CAMERA-SEQUENCES.md`):

| class | string |
|---|---|
| `Console` | `0x14506ccb0` |
| `Logger` | `0x14509463c` |
| `Game` | `0x145052cc0` |
| `RecordObjRef` | `0x1451396b0` |
| `Session` | `0x1450be680` |
| `GameObject` | `0x1450d6238` |
| `UI` | `0x145053030` |
| `Net` | `0x1451812c4` |
| `Render` | `0x145052d04` |
| `Utils` | `0x145181270` |
| `GameEvents` | `0x145181218` |
| `SessionLoadedContext` | `0x145134a50` |
| `SessionEnteredContext` | `0x145134b80` |
| `CameraSequenceEventIdentifier` | `0x14516eaa0` |
| `Category` / `Severity` / `LogLevel` / `TextDisplayMode` / `Cheat` / `Debug` / `RenderEnableFlagType` / `SessionCameraControl` | class thunks |

Representative rows (each is a `LEA RDX,[literal]` + `CALL` pair):

| name | kind | owner | evidence |
|---|---|---|---|
| `print` | method | `Console` | `0x1415ec4e1`, literal `0x1450539f4` |
| `startScript` | method | `Console` | `0x1415ec50c`, literal `0x1450c8fd0` |
| `addWhiteListFilter` | method | `Logger` | `0x1415ec6d7` |
| `startBuildModule` | method | `Game` | `0x1415ed5ff`, literal `0x145093a60` |
| `onSessionEnter` / `onCameraSequenceEnd` | method | `GameEvents` | names via `0x14161fda0` |
| `ALL`, `NONE`, `SYSTEM`, `FILESYSTEM`, `ASSERTS`, … (81 total) | constant | log-channel enum | `0x1415ec787` … via enum helper `0x1415e92e0` |

81 constants belong to the enums registered in the same body — event-log channels (`ALL`, `SYSTEM`,
`RENDERER`, …), severities (`ALERT` … `VERBOSE`), cheats (`NO_BUILDCOSTS`, `UNLOCK_ALL`, …), render
passes (`EFT_TERRAIN`, `EFT_WATER`, …), camera modes (`FPS`, `FREE`, `POSTCARD`, …) and debug
levels (`None`, `Error`, `Warning`, `Debug1`, `Debug2`). They are registered by the enum helper
`0x1415e92e0` (`PyUnicode_FromString` + `PyDict_Contains` + `PyObject_SetAttr`) or its wrapper
`0x14160a9c0` (`PyLong_FromLong` + the same helper). `__pybind11_module_local_v3_msvc__`
(`0x145056c00`) is registered by the class initialiser and is deliberately excluded.

`showVariableOptions` (`0x1415f004c`) and `changeOwnerOfSelected` (`0x1415f0070`) are methods of
`Debug`: the `Debug` class thunk `0x14161fbe0` is called at `0x1415f0027` and its return value is
passed straight to the shared `def` helper `0x1412a0370`. This is the only place where a kind
rests on the rule "a class thunk returns the class it built" rather than on a stack-slot match,
and it is marked `confirmed` on that basis.

### 4.2 `TextSources` — the text-source API (`0x14120dfb0`)

The largest surface: 305 classes, 4,385 registration calls. This confirms and generalises the
`TextSources.TextSourceRoots.…` statement in `ENGINE-TOOLONE-LIVE-STATE.md`: the class record for
`TextSourceRoots` is built at `0x14120e7fb` (`LEA R8,[0x145157b08]`) and its properties follow
(`Account` at `0x14120e844`, `AccountSettings` at `0x14120e8a2`, `Achievements` at `0x14120e93d`, …).

Class shapes: `TextSourceRoots`, `CAccountManagerTextSource`, `CAccountSettingsTextSource`,
`CAchievementAssetTextSource`, `CAIConstructionManagerTextSource`, … (305; full list in the TSV).

The body is a **generated registration function**: a 67 KiB stack frame
(`MOV EAX,0x106b0; CALL 0x1443d6670; SUB RSP,RAX` at `0x14120dfb6`), a table of names, and one
class thunk per class taking `(scope, name, typeinfo)` with the Python name in **R8**
(`0x1412838a0` stores `+0 = arg2`, `+8 = arg3`). The class thunk returns the class object, the
body stores it in a local and passes it as the scope of the following registrations, so every
member lands on a named class: `TextSourceRoots.GetAccount` (`0x14120e890`, `confirmed`) and
`TextSourceRoots.Account` (`0x14120e853`, `confirmed` — property helper; owner confirmed by the
value-set pass, `ENGINE-PYTHON-DEPTH2.md`). 292 distinct owners
(`TextSourceRoots` 251, `COptionsManagerTextSource` 360, `CItemAssetTextSource` 180,
`CGameObjectTextSource` 155, `CToolOneTextHelperTextSource` 118, …).

### 4.3 `anno7` — one attribute (`0x1415f0c50`)

The whole module body is:

```
RBX = PyUnicode_DecodeUTF8("Anno7 python api module", 0x17, "strict")   ; 0x1415f0d18
PyObject_SetAttrString(module, "__doc__", RBX)                          ; 0x1415f0da0
```

`__doc__` at `0x145180d10`, value at `0x1451814f0`. No functions, classes or constants are
registered by this initialiser.

### 4.4 `rdmath` — vector/point maths (`0x1415f07e0`)

| class | string | members |
|---|---|---|
| `Vector2` | `0x145180d48` | `__init__`, `x`, `y` |
| `Vector3` | `0x145180d50` | `__init__`, `x`, `y`, `z`, `xy`, `xz`, `yz` |
| `Point` | `0x145112a14` | `__init__`, `m_x`, `m_z` |

`x` for `Vector2` is `0x1415f08aa` → `CALL 0x141620470`, literal `0x1450509b8` = `"x"`; the
helper builds getter and setter `cpp_function`s and calls `add_property` `0x140984870`.
`Point` exposes only `m_x` and `m_z` — that is what the binary registers, not an extraction gap
(the class thunk at `0x1415f0a52` has exactly two property calls).

### 4.5 `scriptengine` — the file/console host object (`0x1415f0f50`)

One class `ScriptEngine` (`0x1451814a8`), six methods, each a per-name thunk:

| method | thunk | name literal |
|---|---|---|
| `__init__` | `0x14163a9b0` | `0x145056f50` |
| `debugOutput` | `0x141620b40` | `0x1451814b8` |
| `isFileExisting` | `0x141620d80` | `0x1451814c8` |
| `get_data` | `0x141620fc0` | `0x1451814d8` |
| `set_data` | `0x141621200` | `0x145181470` |
| `get_mtime` | `0x141621450` | class thunk tail |

The name is not at the call site: `0x1415f101a` calls `0x141620b40(scope, &fn)` with no `RDX`
literal; inside, `LEA R12,[0x1451814b8]` at `0x141620b80` is stored at `function_record+0`
(`MOV [RAX],R12` at `0x141620bbc`) after `CALL 0x1400f2a10` at `0x141620ba8`, and the thunk ends in
`PyObject_SetAttr` at `0x141620cf1`. This is the R2 case.

### 4.6 `uiscenes` — the UI scene-object API (`0x14295c590`)

2,167 class records and 6,380 methods. The names are **C++-qualified**
(`rdui::CBrowserDebugSceneObject`, `halo::CChoiceButtonBehaviourObject`, `phoenix::Vector3`, …);
the record's name field is the only string the class initialiser receives, so it is reported as
found. See §6 for the caveat.

Representative rows: `rdui::CIntroSceneObject` → `Start`, `Stop`, `Finished` (enum-like values
registered by `0x143b77890`); `phoenix::Vector3` → `x`, `y`, `z`; `phoenix::Color` → `r`, `g`, `b`.
18 property rows are `inferred` because the property helper is reached from inside a class thunk
whose own class record is the C++ type.

## 5. Reading a row

```
Anno6   print   method   1415ec4e1   0x1450539f4   confirmed
```

* `evidence_address` — the instruction that proves the name is used as an attribute name. For R1 it
  is the `CALL` that registers; the literal load is the last write of `RDX` before it (for
  `Anno6.print` that is `LEA RDX,[0x1450539f4]` at `0x1415ec4d3` and `CALL 0x141610e30` at
  `0x1415ec4e1`). For R2/R2c/R3 it is the store into the record field.
* `string_address` — where the literal lives (`0x1450539f4` = `"print"`).
* For the 2,167 `uiscenes` class rows the string is the class record's name field; for the 305
  `TextSources` class rows it is the third argument (`R8`) of the class thunk, which that thunk
  stores at `class_record+8`.

## 6. Limits

1. **Depth.** Module body plus **one** level of direct callees, as scoped. For `TextSources` the
   depth-2 chain was decompiled (1,631/1,631 link functions; `ENGINE-PYTHON-DEPTH2.md`), and for
   other modules anything only reachable at depth 2 is still not enumerated.
2. **`uiscenes` naming — resolved in `ENGINE-PYTHON-DEPTH2.md` §2.** Python sees the
   C++-qualified spelling (`rdui::CBrowserDebugSceneObject`). The standalone short literal at
   `0x1453cd1b8` is a C++ scene-object type-descriptor name, referenced only by its descriptor
   accessor (`FUN_142c83380`), with no `Py*` call on that path. The 2,167 names are the
   registration keys.
3. **`TextSources` ownership — resolved in `ENGINE-PYTHON-DEPTH2.md` §3.** The `TextSources` body
   is straight-line (40,844 instructions, 0 branches), so a value-set pass resolves all **1,374**
   owners (194 distinct); every resolved owner equals the old order-based owner. 0 remain inferred:
   `engine-python-api.tsv` was updated in place by a three-column join on
   module/name/evidence_address, and exactly 1,374 rows now carry `confirmed`.
4. **Class vs enum.** `py::enum_` derives from `py::class_`; both use the same record shape and
   the same initialiser. Rows of kind `class` therefore include enums (`Category`, `Severity`,
   `LogLevel`, `Cheat`, `Debug`, `RenderEnableFlagType`, `SessionCameraControl`,
   `TextDisplayMode`, `CameraSequenceEventIdentifier`). A `class` row with many `constant`
   children is an enum.
5. **Signatures and doc strings are not names.** pybind11 registers a signature string
   (`"({%}, {str}) -> None"`) and `__name__` separately; those are excluded by construction
   (record name = `+0` only) and by an identifier/length filter.
6. **Overloads.** Same-name registrations are collapsed to one row per `(kind, name, owner)`.
   The observed repeats are `GameObject.moveTo` (3 sites), `GameObject.moveToRadius` (3 sites)
   and the constant `ALL` (2 sites); the site count per module is in §4.
7. **Static file.** The import slots are pre-relocation `IMAGE_IMPORT_BY_NAME` RVAs (§3.4), so this
   is the shipped layout, not a runtime snapshot. No process was attached.

## 7. Follow-up

All four original follow-ups are closed:

1. **`TextSources` property owners** — resolved by the value-set pass: 1,374/1,374 confirmed
   (`ENGINE-PYTHON-DEPTH2.md` §3).
2. **`uiscenes` short names** — resolved: the short literal is a C++ type descriptor, not a Python
   key; Python sees the qualified name (`ENGINE-PYTHON-DEPTH2.md` §2).
3. **Depth 2** — the `TextSources` chain was decompiled; it added no registrations, only owner
   resolution.
4. **Shipped-script cross-check** — done in `ENGINE-PYTHON-NAMES.md`: the `.pyc` contains the two
   names, so the benchmark scripts are stale against this exe; the binding uses only static
   literals (112/112).

## 8. Reproducing

Scratch pipeline (not part of the repository), all under
`%TEMP%\opencode\pyapi`:

| script | job |
|---|---|
| `pdata.py` | parse the PE, write `pdata.tsv` (279,568 `{begin,end}` pairs) |
| `step5_scan.py` | exact-range disassembly of the 6 module bodies (12 JSON dumps) |
| `step8_callees.py` | exact-range disassembly of the 3,166 first-level callees |
| `step9_collect.py` / `step10_resolve_all.py` | collect 29,537 operand addresses, resolve strings |
| `extract3.py` | apply rules R1/R2/R2c/R3, assign kind/confidence |
| `final.py` | dedupe and write `engine-python-api.tsv` |

Project: `ghproj_fxo` (`C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_fxo`), opened with
`tools\annore\ghidra.ps1`. Decompiled module bodies saved to
`%TEMP%\opencode\pyinit\<module>.c`.

## 9. Cross-check against the shipped Python (2026-11-08)

Tool: `tools\annore\shipped\ScriptGrep`, which reads every `data/script/**/*.py` through the
archive reader and matches dotted references against `engine-python-api.tsv`.

| item | value |
|---|---:|
| shipped `.py` files scanned | **2,185** |
| files with a reference to a bridge module | **2** |
| distinct references | **4** |

| script:line | reference | in the table |
|---|---|---|
| `benchmark/test1.py:11` | `Anno6.Session.loadSession` | **no** |
| `benchmark/test1.py:14` | `Anno6.GameEvents.onSessionLoaded` | yes (`Anno6 / onSessionLoaded`, inferred) |
| `benchmark/test1.py:25` | `Anno6.GameEvents.onMenuOpened.append` | **no** |
| `system/stdoutcatcher.py:11` | `Anno6.Console.print` | yes as `Anno6 / print` (the table does not qualify it with `Console`) |

The two missing names are not ordinary literals in the executable:

- `loadSession` occurs 6 times, but **all six are substrings of `UnloadSession` /
  `ActionUnloadSession`**. There is no standalone `loadSession`.
- `onMenuOpened` does not occur at all, in ASCII or UTF-16.

So the table is **not exhaustive** for the names the shipped scripts use: either the benchmark
script is stale for this build, or those two names are produced dynamically. Both are `OPEN`; the
13,285 rows are real registrations, not a complete surface.

**Resolved (2026-11-08).** `ENGINE-PYTHON-NAMES.md` settles the two names: the shipped `.pyc`
contains both, so the benchmark scripts are **stale against this exe**, not evidence of a gap in
the binding. The `Anno6` init body has **112/112** registration calls passing a static NUL-terminated
literal (no computed names), and `GameEvents` registers 23 events, one literal each; neither string
exists in the binary to be produced. A separate, real gap is now closed: the **10 lowercase module aliases** (`console`, `game`,
`gameevents`, `session`, `ui`, `net`, `logger`, `render`, `utils`, `debug`) are set by
`FUN_1415f1c00` as second spellings of the same objects. They are documented with both string
addresses in `ENGINE-PYTHON-NAMES.md` §10 and `engine-python-aliases.tsv`; they add no rows to the
13,285 registration surface.
