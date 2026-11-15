# ENGINE — the two Python names the bridge table does not have

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **resolved from bytes, without Ghidra and without executing the game.**

Question: `engine-python-api.tsv` (13,285 rows) has no `loadSession` and no `onMenuOpened`,
yet the shipped script `data/script/benchmark/test1.py` calls
`Anno6.Session.loadSession(5100000)` and `Anno6.GameEvents.onMenuOpened.append(...)`.
Where do the two names come from?

Machine-readable rows: [`engine-python-names.tsv`](engine-python-names.tsv) — six rows, every
shipped file that contains either name, with its byte offset.

Binary: `Anno1800.exe` (430,808,600 B, sha256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`) — the same binary as
[`ENGINE-PYTHON-BRIDGE.md`](ENGINE-PYTHON-BRIDGE.md). The archive is the shipped
`<game>\maindata` read through the project's own reader (`GameFileDatabase` → `RdaFileSystem`).

---

## 0. Answer

**Outcome (a), with its parenthetical corrected — the benchmark scripts are stale relative to
the shipped exe. The `.pyc` does *not* lack the names; both `.py` and `.pyc` contain them.**

| outcome | verdict | evidence |
|---|---|---|
| **a. the benchmark script is stale** | **supported in substance** | the two scripts target five names the shipped exe does not register at all (`GUIState`, `GUISTATE_GS__TITLE_SCREEN`, `doTitleContinue`, `loadSession`, `onMenuOpened`); `bench.py`'s source is not even shipped (§3) |
| a′. "the `.pyc` lacks the names too" | **falsified** | `test1.cpython-35.pyc` offset 492 = `loadSession`, offset 952 = `onMenuOpened`; `bench.cpython-35.pyc` 830 / 2009 (§2) |
| **b. the C++ binding produces them dynamically** | **refuted** | 112/112 registration calls in the `Anno6` init body pass a static NUL-terminated literal in `RDX`; 0 are computed (§6). Neither byte sequence exists anywhere in the exe (§7) |
| **c. a Python wrapper supplies them** | **refuted** | 2,185 `.py` files scanned; 13 lines mention `Anno6` in 3 files; no wrapper defines or patches either name (§5) |

The parenthetical test in (a) is the part that is wrong, not the conclusion: the `.pyc` is stale
with respect to the **exe**, not with respect to the `.py`. The pyc was compiled from exactly the
shipped source (`source_size` 688 = `test1.py` length, same line numbers), and both files still
name an API from an older build.

---

## 1. Method

Everything below is a byte-level fact; no Ghidra project was opened and no process was attached.

| step | tool | what it establishes |
|---|---|---|
| archive extraction | `IslandViewer --dump <game> <path> <out>` (`src/IslandEditor.Viewer/App/Program.FileCommands.cs:81`) | the shipped bytes of one script |
| full script scan | **`tools/annore/shipped/PyNameScan`** (new, §9) | per-file byte offsets in every `.pyc`, line numbers in every `.py` |
| CPython 3.5 marshal | `%TEMP%\opencode\pynames\marshal35.py` | code objects, `co_names`, `co_consts`, bytecode |
| bytecode | `%TEMP%\opencode\pynames\dis35.py` | which attribute is loaded at which offset (3.5 is variable-length: `HAVE_ARGUMENT = 90`) |
| PE map | `%TEMP%\opencode\pynames\pe.py` | VA↔file offset, section of every hit, whole-file scans |
| `.pdata` | `%TEMP%\opencode\pynames\pdata.py` | exact function extents (279,568 `RUNTIME_FUNCTION` entries) |
| instruction check | `%TEMP%\opencode\pynames\disasm.py`, `rdx_scan.py` | what each registration call receives as its name |

The exe is not section-encrypted for the regions used here: the registration literals live in
`.xtext` as plain ASCII (§7), as `ENGINE-PYTHON-BRIDGE.md` §3 already established.

---

## 2. Task 1 — the benchmark `.pyc`

```
IslandViewer.exe --dump "<game>" data/script/benchmark/__pycache__/test1.cpython-35.pyc test1.pyc
```

`test1.cpython-35.pyc` — 1,019 B, sha256 `e50a26d6…3d3d28`.

| header field | value |
|---|---|
| magic | 3350 (`0x0d16`) = CPython 3.5 |
| source mtime | 1452769871 = **2016-01-14 11:11:11Z** |
| source size | **688** |
| marshal body | 1,007 B, parsed to the last byte (`consumed 1019 of 1019`) |

The shipped source `data/script/benchmark/test1.py` is **688 B** (sha256 `4d44b6d0…93a30b7`), and
the code objects' line numbers land on the source lines (`OnMetaMenuOpenend` line 8,
`OnLevelLoaded` line 18). The pyc is the compilation of exactly this file.

Decoded code objects:

```
CODE <module>              names: Anno6, Benchmark, benchmark, GameEvents, onMenuOpened, append, OnMetaMenuOpenend
CODE Benchmark             names: __name__, __module__, __qualname__, __init__, OnMetaMenuOpenend, OnLevelLoaded
CODE Benchmark.OnMetaMenuOpenend  names: Anno6, Session, loadSession, print, GameEvents, onSessionLoaded, append, OnLevelLoaded
CODE Benchmark.OnLevelLoaded      names: print, str
```

Bytecode of `OnMetaMenuOpenend` (offsets are within `co_code`, 80 B):

```
 12 LOAD_GLOBAL Anno6
 15 LOAD_ATTR   Session
 18 LOAD_ATTR   loadSession        <-- the name, as an interned marshal string
 21 LOAD_CONST   5100000
 24 CALL_FUNCTION 1
 28 LOAD_GLOBAL print
 38 LOAD_GLOBAL Anno6
 41 LOAD_ATTR   GameEvents
 44 LOAD_ATTR   onSessionLoaded
```

Module-level code (66 B):

```
 40 LOAD_NAME   Anno6
 43 LOAD_ATTR   GameEvents
 46 LOAD_ATTR   onMenuOpened       <-- the name
 49 LOAD_ATTR   append
 58 CALL_FUNCTION 1
```

Both names are therefore present as `co_names` entries and as bytecode operands. The raw string
bytes are at file offsets **492** (`loadSession`) and **952** (`onMenuOpened`); they are
`Z`-tagged (short ASCII, interned) marshal strings, `5a 0b "loadSession"` /
`5a 0c "onMenuOpened"` in the stream.

`bench.cpython-35.pyc` (2,076 B, sha256 `c93769dd…7205c9`) is the same shape but larger:
`source_size` 1772, **`bench.py` is not shipped** (only the pyc is). Its
`Benchmark.OnMetaMenuOpenend` uses `Anno6.GUIState.GUISTATE_GS__TITLE_SCREEN`,
`Anno6.UI.doTitleContinue`, `Anno6.Session.loadSession`, `Anno6.GameEvents.onMenuOpened`,
`Anno6.GameEvents.onCameraSequenceEnd`; `StartSequence` uses bare globals `game`/`session`.
`loadSession` is at 830, `onMenuOpened` at 2009.

---

## 3. Task 2 — every shipped `.pyc`

**Scan:** all **2,151** `.pyc` in the archive (27,262,390 B total; all under `data/script/` —
2,053 `lib`, 85 `pydevd`, 4 `flow`, 3 `benchmark`, 2 `scripts`, 2 `system`, 1 `__pycache__`,
1 `support`). For each file, ASCII and UTF-16LE byte search of `loadSession` and `onMenuOpened`,
plus the controls `onSessionLoaded`, `unloadSession`, `GameEvents`, `Anno6`.

| pattern | `.pyc` files | occurrences |
|---|---:|---:|
| `loadSession` | **2** | 2 |
| `onMenuOpened` | **2** | 2 |
| `onSessionLoaded` (control) | 2 | 2 |
| `unloadSession` (control) | 0 | 0 |
| `GameEvents` | 2 | 2 |
| `Anno6` | 4 | 4 |

Every hit, with offset (decimal, from the start of the file):

| file | name | offset |
|---|---|---:|
| `data/script/benchmark/__pycache__/test1.cpython-35.pyc` | `loadSession` | 492 |
| `data/script/benchmark/__pycache__/test1.cpython-35.pyc` | `onMenuOpened` | 952 |
| `data/script/benchmark/__pycache__/bench.cpython-35.pyc` | `loadSession` | 830 |
| `data/script/benchmark/__pycache__/bench.cpython-35.pyc` | `onMenuOpened` | 2009 |

All six rows in [`engine-python-names.tsv`](engine-python-names.tsv) are `confirmed`: each is a
byte-exact hit at the stated offset, and each `.pyc` hit is additionally a `co_names` entry of a
code object decoded by the marshal reader (so it is a live identifier, not a substring of
something else).

**Absence statement.** 2,151 files / 27,262,390 B scanned for ASCII `loadSession` and
`onMenuOpened` and for their UTF-16LE encodings. Neither name occurs in any pyc outside
`benchmark/__pycache__`; `onMenuOpened` occurs in exactly the two benchmark pycs and nowhere
else. The other two `Anno6` pycs are `system/__pycache__/__init__.cpython-35.pyc` (offset 386)
and `system/__pycache__/stdoutcatcher.cpython-35.pyc` (451); neither contains either name.

**Compiled-only leftovers.** `bench.py` has no source, and `scripts/tls.cpython-35.pyc` /
`scripts/tlsdb.cpython-35.pyc` also have no `.py`. Under CPython 3.5 a sourceless `.pyc` inside
`__pycache__` is **not importable** (PEP 3147); a sourceless module needs the legacy
`module.pyc` location. So `benchmark/bench` cannot be imported at all, and the benchmark package
is dead weight in the shipped tree.

---

## 4. Task 3 — every shipped `.py`

**Scan:** all **2,185** `.py` (30,575,715 B; all under `data/script/`). Same patterns as §3,
plus a line classifier for `import`/`from … import` statements naming a bridge module, and for
`def loadSession` / `def onMenuOpened` / `setattr(Anno6…`.

| pattern | files | lines |
|---|---:|---:|
| `loadSession` | **1** | 1 (`test1.py:11`) |
| `onMenuOpened` | **1** | 1 (`test1.py:25`) |
| `onSessionLoaded` | 1 | 1 (`test1.py:14`) |
| `unloadSession` | 0 | 0 |
| `Anno6` | 3 | 13 |

The 13 lines that mention `Anno6`, in full:

| file:line | text |
|---|---|
| `benchmark/test1.py:1` | `import Anno6` |
| `benchmark/test1.py:11` | `Anno6.Session.loadSession(5100000)` |
| `benchmark/test1.py:14` | `someVar = Anno6.GameEvents.onSessionLoaded` |
| `benchmark/test1.py:25` | `Anno6.GameEvents.onMenuOpened.append(benchmark.OnMetaMenuOpenend)` |
| `system/__init__.py:2..8` | `from Anno6 import Category` / `Severity` / `Cheat` / `RenderEnableFlagType` / `SessionCameraControl` / `TextDisplayMode` / `LogLevel` (7 lines) |
| `system/stdoutcatcher.py:2` | `import Anno6` |
| `system/stdoutcatcher.py:11` | `Anno6.Console.print(output)` |

So there are nine import statements in three files, and **no** `import Anno6 as …`, no
`from Anno6 import *`, no `def loadSession`/`def onMenuOpened`, and no `setattr(Anno6, …)`.
`system/__init__.py` imports only enum classes and installs a stdout hook;
`system/stdoutcatcher.py` calls `Anno6.Console.print` and patches nothing. Nothing in the tree
imports the `benchmark` package either (`import benchmark` / `from benchmark` → 0 matches; the
one regex hit, `from test.re_tests import benchmarks`, is the bundled CPython test suite).

**No Python wrapper exists** that could add either name.

---

## 5. Task 4 — the decision

### 5.1 Why not (b): the binding cannot synthesise these names

`Anno6` registers every method through one of four shared pybind11 helpers. Within the module
init body `0x1415ec380..0x1415f0681` (17,153 B, extent from `.pdata`, not a heuristic):

| helper | calls |
|---|---:|
| `0x1412a0370` | 36 |
| `0x14128b2d0` | 51 |
| `0x14161fda0` (event/property def) | 23 |
| `0x141610e30` | 2 |
| **total** | **112** |

Instrumenting `RDX` at every one of those 112 call sites (last write to `RDX` before the `CALL`):
**112/112 are `LEA RDX,[RIP+disp]` pointing at a static NUL-terminated literal; 0 are computed**
(a stack slot, a register, or a call result). Two examples from the same body:

```
0x1415f026b  lea rdx,[rip+0x3b90f26]   ; 0x145181198 "onSessionLoaded"
0x1415f0275  call 0x14161fda0

0x1415ee8e3  lea rdx,[rip+0x3aa7856]   ; 0x145096140 "unloadSession"
0x1415ee8ed  call 0x1412a0370
```

The helper itself copies that pointer into the pybind11 `function_record` name and the name
finally reaches CPython as a plain `const char *`:

```
0x14161fdb5  mov rbp,rdx               ; entry: name = arg2
0x14161fe9d  mov rdx,rbp
0x14161fea3  call 0x140984870          ; shared attribute installer
0x140984a43    mov rdx,r13             ; name again
0x140984a46    call qword ptr [0x144eca508]   ; PyObject_SetAttrString(obj, name, value)
```

Class names are literals in the same way: `0x1415ee130 lea rax,[0x1450be680] "Session"`
(stored at `0x1415ee137`, class record at `0x1415ee182`, type init at `0x1415ee193`) and
`0x14161fced lea rax,[0x145181218] "GameEvents"` inside the class thunk `0x14161fcc0`
(record `0x140147040` at `0x14161fd45`, init `0x1400f6d70` at `0x14161fd52`).

A pybind11 name is therefore a pointer to bytes that must exist in the image (or be produced by
code that itself needs those bytes). **No such bytes exist for either name** (§7). A dynamic
producer would need `"load"` / `"Session"` / `"onMenu"` / `"Opened"` fragments or a table entry;
`loadSession` and `onMenuOpened` do not occur in the image at all, and the capital-L
`LoadSession` that does occur is a C++ action name, not a pybind registration (§7).

### 5.2 Why not (c): no wrapper

§4: 2,185 `.py`, 3 files mentioning `Anno6`, no definition or patch of either name. The bundled
`pydevd` debugger and the CPython `lib/` tree are present but do not touch `Anno6`.

### 5.3 What "stale" means here, precisely

`test1.py` uses five API pieces:

| reference | in the 13,285-row table? | literal in the exe? |
|---|---|---|
| `Anno6.Session` (class) | yes | yes, `0x1450be680` |
| `Anno6.GameEvents` (class) | yes | yes, `0x145181218` |
| `Anno6.GameEvents.onSessionLoaded` | yes (inferred, `0x1415f0275`) | yes, `0x145181198` |
| `Anno6.Session.loadSession` | **no** | **no** |
| `Anno6.GameEvents.onMenuOpened` | **no** | **no** |

`bench.pyc` adds three more misses: `Anno6.GUIState` (`GUIState` exists in the exe only as a
savegame-header field name, `0x1450701b0`, between `SavedPlayTime` and `Timestamp` — not a
Python class), `GUISTATE_GS__TITLE_SCREEN` (0 occurrences in the exe) and
`Anno6.UI.doTitleContinue` (0 occurrences). Its `StartSequence` also calls bare globals `game`
and `session` (`LOAD_GLOBAL` at `co_code` 24/40 and 103), which the script host must inject;
that path is not traced here and does not affect the verdict (it is about globals, not about
`Anno6.Session` attributes).

The pyc timestamp (2016-01-14) is three years before release and eight years before the exe's
PE `TimeDateStamp` (2024-11-11, patch-build date, not a proof of script age by itself). The
decisive fact is not the date: it is that the shipped binary cannot satisfy the script.

**Consequence.** Running `benchmark.test1` against this build raises `AttributeError` on
`Anno6.Session.loadSession` at `test1.py:11` (and would raise on `onMenuOpened` at line 25 even
if line 11 were fixed). The benchmark package is dead code; it is neither imported by any
shipped script nor importable in the case of `bench`.

---

## 6. Task 5 — how `Anno6` registers `Session` / `GameEvents`

### 6.1 `GameEvents` — 23 events, one literal each

`GameEvents` is created by the class thunk `0x14161fcc0` (called at `0x1415f008c`), then 23
events are registered on the returned class object, each by
`LEA RDX,[literal]` + `CALL 0x14161fda0`:

| call site | literal | name |
|---|---|---|
| `0x1415f00ca` | `0x1451811a8` | `onRenderTimer` |
| `0x1415f0107` | `0x1451811b8` | `onGUITimer` |
| `0x1415f0144` | `0x1451811c8` | `onGameTimer` |
| `0x1415f0181` | `0x1451811d8` | `onSessionEnter` |
| `0x1415f01be` | `0x145181168` | `onAssetCreated` |
| `0x1415f01fb` | `0x145181178` | `onAssetRemoved` |
| `0x1415f0238` | `0x145181188` | `onSessionLoad` |
| `0x1415f0275` | `0x145181198` | `onSessionLoaded` |
| `0x1415f02b2` | `0x145181120` | `onSessionUnloaded` |
| `0x1415f02ef` | `0x145181138` | `onQuestStarted` |
| `0x1415f032c` | `0x145181148` | `onQuestResolved` |
| `0x1415f0369` | `0x145181158` | `onSessionLeave` |
| `0x1415f03a6` | `0x1451815a8` | `onQuestObjectCollected` |
| `0x1415f03e3` | `0x1451815c0` | `onObjectSelected` |
| `0x1415f0420` | `0x1451815d8` | `onObjectBuilt` |
| `0x1415f045d` | `0x1451815e8` | `onObjectDestroyed` |
| `0x1415f049a` | `0x145181550` | `onObjectGUIDChanged` |
| `0x1415f04d7` | `0x145181568` | `onGUIDUnlocked` |
| `0x1415f0514` | `0x145181578` | `onAssetWatcherDone` |
| `0x1415f0551` | `0x145181590` | `onCameraSequenceEnd` |
| `0x1415f058e` | `0x145181518` | `onDataUnload` |
| `0x1415f05cb` | `0x145181528` | `onDataReload` |
| `0x1415f0608` | `0x145181538` | `onChangeSelection` |

There is no gap in the literal table where `onMenuOpened` would fit: the 23 event strings are
interleaved with other registration literals across `0x145181120..0x1451815e8` — the gaps hold
`replaceMainModulePyBind11`, `GameEvents`, `getAbortReplay`, `getPauseTime`, `fakePressedKeys`,
`doTestEnvironmentCheck`, `getErrorOutput`, `addToReplayLog`, `finishReplay`, `Utils`, … i.e.
other registrations, not an omitted event.

`Session` is the same: its methods sit in the module body as `lea rdx,[literal]` + `call`, e.g.
`unloadSession` at `0x1415ee8e3/0x1415ee8ed`. No `loadSession` literal exists, so no such call
site can exist.

### 6.2 What this rules out

* **a length-prefixed table** — the name travels as one register (`mov rbp,rdx`, `mov rdx,r13`,
  `call PyObject_SetAttrString`), i.e. a NUL-terminated `const char *`, not `(ptr, len)`;
* **a name assembled from parts** — every one of the 112 calls supplies a finished literal; there
  is no formatting or concatenation at any of them, and no fragment pair that could compose
  `loadSession`/`onMenuOpened`;
* **a callback** — the name parameter is written immediately before the call at every site; no
  call site lets the helper obtain the name itself.

### 6.3 A real but different gap: 10 module-level aliases

A function outside the extraction's scope, `0x1415f1c00..0x1415f2828` (3,112 B from `.pdata`;
single caller `0x1415f186d` in `0x1415f16b0..0x1415f1bf4`), installs lowercase module aliases.
It references exactly 10 CamelCase class literals and their 10 lowercase counterparts, and each
pair goes through one of three 261-byte thunks (`0x141621690`, `0x1416217a0`, `0x1416218b0`),
each of which ends in `call qword ptr [0x144eca508]` = `PyObject_SetAttrString` (slot →
`IMAGE_IMPORT_BY_NAME` RVA `0x5e50a72`):

```
Console -> console      Game -> game          GameEvents -> gameevents   Session -> session
UI -> ui                Net -> net            Logger -> logger           Render -> render
Utils -> utils          Debug -> debug
```

Evidence: `0x1415f1d68 lea rax,[0x14506ccb0] "Console"`, `0x1415f20be lea rax,[0x1450be680]
"Session"`, `0x1415f20f9 lea rax,[0x145096350] "session"`, `0x1415f207c call qword ptr
[0x144eca508]` with `RDX = "gameevents"`. These 10 aliases are **not** in the 13,285-row table
(no `module`-kind rows for `Anno6`); that is a genuine depth-2 gap in the extraction.

Two limits on this finding. First, the alias set is fixed to those 20 literals — it cannot
create `loadSession` or `onMenuOpened`. Second, `bench.pyc` does **not** use `Anno6.game`: its
`StartSequence` / `OnSequenceEnd` use bare globals `game` (`LOAD_GLOBAL` at `co_code` 24, 40)
and `session` (`LOAD_GLOBAL` at 103). Those globals must be injected into the script's namespace
by the host (`rdgs::CScriptEnginePython`, `0x1451813f8` / `0x145181370`) by a path not traced
here — **OPEN**. That mechanism is about *globals*, not about attributes of `Anno6.GameEvents`,
so it does not bear on the two missing names.

---

## 7. The exe: what is and is not there

Whole-file scan, 430,808,600 B, case-sensitive unless stated:

| pattern | ASCII hits | UTF-16LE hits |
|---|---:|---:|
| `loadSession` | **6** | 0 |
| `onMenuOpened` | **0** | 0 |
| `menuopened` (case-insensitive) | 0 | — |
| `onmenuopen` (case-insensitive) | 0 | — |
| `onMenu` | 74 (all `ConstructionMenu` / `NavigationMenu` / … — none is an event name) | — |

All six `loadSession` hits are substrings of `UnloadSession` / `unloadSession` /
`ActionUnloadSession` identifiers:

| VA | enclosing string |
|---|---|
| `0x145095a9a` | `UnloadSession` (game-session action name) |
| `0x145096142` | `unloadSession` (the Python method, registration literal `0x145096140`) |
| `0x1451d5924` | `(Type: {}, GUID: {}, QuestID: {}), CActionUnloadSession` |
| `0x1451d593f` | `rdgs::CActionUnloadSession::OnExecute` |
| `0x1451d59a0` | `D:\Projects\Anno7\Source\Components\GameSession\Actions\ActionUnloadSession.cpp` |
| `0x1452ad660` | `ActionUnloadSession` |

A separate capital-L family exists for the C++ action, and is **not** a Python binding:
`LoadSession` `0x1451d55e0`, `ActionLoadSession` `0x1452ad800`, `FirstLoadSession` `0x1452e00f8`,
`rdgs::CActionLoadSession::OnExecute` `0x145101b80`,
`…\Actions\ActionLoadSession.cpp` `0x145101b30`. The Python-visible spelling is lowercase; that
spelling does not exist in the image.

The same scan over every DLL/EXE in `Bin\Win64` (668,152,432 B in total, the exe included)
finds no `onMenuOpened` anywhere and no `loadSession` outside the six substrings in
`Anno1800.exe`.
`python35.dll` is present (CPython 3.5, matching pyc magic 3350) but carries no `Anno6` binding;
as `ENGINE-PYTHON-BRIDGE.md` §1 established, the modules are `PyInit_*` functions in the exe.

---

## 8. Limits / open

1. **Archive-wide string search not performed.** `maindata` is 93.7 GB in 38 `.rda` files, with
   per-block compression; a raw scan cannot see inside compressed blocks. The claim is therefore
   "the names are absent from the exe and from every shipped script", not "absent from every
   shipped byte". For the decision this is not load-bearing: no registration path in `Anno6`
   reads a name from game data (§6), and the only *alias* install path found uses a fixed
   10-name literal set (§6.3).
2. **No execution.** The script was not run in the game's interpreter; the `AttributeError` is
   predicted from the absence of the attribute in the binding, not observed.
3. **`bench.py` has no shipped source.** Its intent is read from bytecode only.
4. **Benchmark invocation path not established.** No shipped `.py` imports `benchmark`; whether a
   developer console command can run `benchmark/test1.py` by path (`rdgs::CScriptEnginePython::
   RunScriptFile`, `0x145181370`) was not traced. This does not change the outcome — the script
   fails on its first `loadSession` access either way.
5. **`.pyc` mtime is a compile-time stamp**, not a build id; the staleness claim rests on the
   binding surface, not the timestamp.

---

## 9. Reproducing

New tool (checked in, reads the archive through the project's own reader):

```
dotnet build tools\annore\shipped\PyNameScan\PyNameScan.csproj -c Release
PyNameScan <gameFolder> <out.tsv> [--list <paths.txt>] [--extract <dir>] [--patterns a,b,c]
```

The run behind §3/§4:

```
PyNameScan "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" py-name-scan.tsv `
           --list py-paths.txt --patterns "loadSession,onMenuOpened,onSessionLoaded,unloadSession,GameEvents,Anno6"
```

prints `py files 2185  pyc files 2151  py bytes 30,575,715  pyc bytes 27,262,390`.

Scratch decoders (not part of the repository, under `%TEMP%\opencode\pynames\`):
`marshal35.py` (3.5 marshal reader), `dis35.py` (variable-length 3.5 bytecode), `pe.py`
(section/VA map), `pdata.py` (`.pdata` extents), `disasm.py`, `rdx_scan.py` (name-argument
instrumentation).

Re-check the exe in one command:

```
python pe.py Anno1800.exe loadSession onMenuOpened
```

expects `6 hit(s)` (all inside `*UnloadSession*`) and `0 hit(s)`.

## 10. The 10 lowercase aliases (resolved 2026-11-08)

`FUN_1415f1c00` (`0x1415f1c00`) sets each class object on the module twice: once under the
capitalized name and once under its lowercase mirror, through the attribute setter at
`0x5e50a72`. Each pair uses the same object pointer; the pattern at `0x1415f1c00` is
`setattr(module, "Console", obj)` followed by `setattr(module, "console", obj)`.

| alias | string | target | string |
|---|---|---|---|
| `console` | `0x1450c9020` | `Console` | `0x14506ccb0` |
| `debug` | `0x1450657e0` | `Debug` | `0x145059280` |
| `game` | `0x14506c928` | `Game` | `0x145052cc0` |
| `gameevents` | `0x145181338` | `GameEvents` | `0x145181218` |
| `logger` | `0x145094684` | `Logger` | `0x14509463c` |
| `net` | `0x14509d638` | `Net` | `0x1451812c4` |
| `render` | `0x14507c300` | `Render` | `0x145052d04` |
| `session` | `0x145096350` | `Session` | `0x1450be680` |
| `ui` | `0x145095800` | `UI` | `0x145053030` |
| `utils` | `0x145181344` | `Utils` | `0x145181270` |

Data: `engine-python-aliases.tsv`. These are aliases of existing objects, not new registrations;
they do not change the 13,285-row surface, they add the second spelling.
