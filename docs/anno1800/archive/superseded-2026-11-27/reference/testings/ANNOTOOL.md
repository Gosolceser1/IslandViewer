# `ghidra.ps1` — the Ghidra query tool

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Location: `C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\ghidra.ps1`
A shim at `%TEMP%\opencode\annore\ghidra.ps1` forwards to it, so `ghidra.ps1 ...` works from the
annore working directory where `corpus\` and the projects live. The project root is
`C:\Users\vadim\AppData\Local\Temp\opencode\annore` — a temp folder, not part of the repository;
`ghidra.ps1 info` prints the project it actually opened.

`analyzeHeadless` pays a full project open, class search and script compile **per question**.
This wrapper starts PyGhidra once, opens the project once, opens the `Program` once and then
answers as many queries as you ask in that one process. Everything below was run on
2026-11-03 against `ghproj_anim` (272,473 functions, 342,095 symbols, 2,281,106 data items).

## Files

| file | role |
|---|---|
| `tools\annore\ghidra.ps1` | CLI: dispatch, global flags, corpus/install discovery |
| `tools\annore\ghidra_session.py` | `open_session()` + `Session` (decompile / xrefs / vtable / strings / disasm) |
| `tools\annore\ghidra_cli.py` | the subcommands, the corpus grep and the `dumpall`/`symbolise` implementations |

`ghidra_session.py` is the reusable part: any script can do

```python
from ghidra_session import open_session
with open_session() as s:                 # ghproj_anim / Anno1800.exe by default
    print(s.decompile("14004ddb0")["code"])
```

## Measured cost (this machine, warm OS cache)

| step | time |
|---|---:|
| `pyghidra.start()` | 4.0 s |
| project open | 0.2 s |
| `Program` open (272,473 functions) | 3.3 s |
| decompile one function | 0.3 s |
| decompile 5 functions in one session | 1.7 s total |
| defined-string scan, first run | 11.5 s |
| same scan from the on-disk cache | 0.2 s |
| function-name search over all 272k | 2.5 s |
| `grep` over `corpus\named.c` (45.6 MB) | 0.25 s |
| whole `py-query` demo, 14 queries | 14 s wall, 4.1 s of it inside the session |

So a one-shot `decomp` is ~8 s instead of 1-3 min, and the second query in a session is ~0.3 s.

## Commands

```
ghidra.ps1 py-query <script.py> [args]     run a script in ONE open session (default path)
ghidra.ps1 py-query --expr "<python>"      one-liner in that session
ghidra.ps1 decomp <addr...>                --create defines a missing function (memory only),
                                           --raw disables "eliminate unreachable code", -o FILE
ghidra.ps1 xref <addr|term...>             xrefs to an address, or refs to defined strings
ghidra.ps1 vtable <addr> [max]             function pointers until 0
ghidra.ps1 funcs <addr|pattern>            function info for an address, or a name search
                                           (--regex --limit N --all --callers)
ghidra.ps1 grep <pattern>                  corpus grep, prints the containing `// ==== ` header
ghidra.ps1 disasm <start> <end>            force-disassemble a range
ghidra.ps1 hex <addr> [len]                hex + ASCII
ghidra.ps1 ptrstr <addr> [count]           array of char* -> strings
ghidra.ps1 info                            project / program / string-table summary
ghidra.ps1 role <addr...>                  classify a function from its call tree (reader/writer/mixed)
ghidra.ps1 callees <addr> [--depth N]      call-tree edges out of a function
ghidra.ps1 callers <addr>                  callers of a function
ghidra.ps1 fields <addr>                   `*(type*)(base + 0xNN)` accesses as a field table
ghidra.ps1 const <addr...>                 decode the literals a function loads
ghidra.ps1 verify <addr>                   disassemble a whole function for instruction-level checks
ghidra.ps1 dumpall <out.c> [named|all|range]  decompile to one grepable file + .index.tsv
ghidra.ps1 corpus [named|all|range <f> <t>]  dumpall wrapper, --list inspects existing dumps
ghidra.ps1 namescan [--limit N]            scope strings -> function names (no writes)
ghidra.ps1 symbolise [--copy DIR] [--limit N] [--dry-run]   namescan + rename, writable copy
```

`ghidra.ps1 help` prints the usage block.

Global flags, any position: `--project NAME`, `--program /Path`, `--root DIR`,
`--corpus-dir DIR`, `--install DIR`. Defaults come from `ANNO_PROJECT`, `ANNO_PROGRAM`,
`ANNO_PROJECT_ROOT`, `ANNO_CORPUS`, `ANNO_GHIDRA_INSTALL_DIR`.

The install path is validated: the machine-wide `GHIDRA_INSTALL_DIR` on this box points at a
deleted 12.1.4 tree, so a bad value is skipped in favour of `tools\ghidra_12.2_PUBLIC`.

## Verified output

`info` (8 s cold, 7 s warm):

```
project    ghproj_anim  (C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_anim)
program    Anno1800.exe  open=3.6s
language   x86:LE:64:default  compiler=visualstudio:unknown
imagebase  140000000
functions  272473
symbols    342095
blocks     20
strings    67506  scope_strings=9415  (0.2s)
```

`decomp` — `| `-prefixed C:

```
===== FUNCTION AT 141c42170 =====
name=FUN_141c42170 body=141c42170..141c423ce
|
| void FUN_141c42170(longlong param_1,longlong param_2)
|
| {
|   longlong *plVar1;
...
|   lVar11 = *(longlong *)ThreadLocalStoragePointer;
|   pcVar14 = (char *)(lVar11 + 0x14);
```

`xref` accepts addresses and string terms in one call. Address form:

```
ADDR 141c42170
   REF 159b2ba04  DATA  ? @?
   REF 1451f18d0  DATA  ? @?
   REF 1451f3fc8  DATA  ? @?
   REF 1451f5648  DATA  ? @?
   REFS=7
```

The three `1451f*` hits are the vtable slots — the same numbers the notes use for
`CEngineSettings` / `CRenderEngine`. String form:

```
STRING 1450ff6d0  "DisableTMMU"
   REF 140a6f8d0  DATA  FUN_140a6f7a0 @140a6f7a0
STRING 14520ea70  "FSR_FP16_PATH"
   REF 141ee3a8d  DATA  FUN_141ee3930 @141ee3930
   REF 141ee3afc  DATA  FUN_141ee3930 @141ee3930
STRINGS=2 REFS=3
```

`vtable 1451f5638 6` resolves each slot through the function manager:

```
VTABLE 1451f5638
  [0] 1451f5638 -> 141d1d020  FUN_141d1d020
  [1] 1451f5640 -> 14004ee00  _guard_check_icall
  [2] 1451f5648 -> 141c42170  FUN_141c42170
  [3] 1451f5650 -> 14004ee00  _guard_check_icall
  [4] 1451f5658 -> 140068c00  ?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ
  [5] 1451f5660 -> 141d1d070  FUN_141d1d070
SLOTS=6
```

Slot `[2]` is the `ExecutePassList` body at `0x141c42170`, which independently confirms the
vtable identity claimed in `..\..\archive\testings\GHIDRA-WORKFLOW.md`.

`funcs <pattern>` searches names:

```
141c3db80  rd3d__CRenderEngine__DefineRenderPassIO  326 bytes  callers=149
141c3f7b0  rd3d__CRenderEngine__Create  2856 bytes  callers=1
141c40930  rd3d__CRenderEngine__TestDevice  544 bytes  callers=1
141c40ce0  rd3d__CRenderEngine__BeginFrame  1491 bytes  callers=2
MATCHES=4
```

`funcs <addr>` prints `function/body/thunk/calling/caller/CALLERS=`.

## `grep` — the corpus query

`grep` runs **without the JVM**: it memory-maps the corpus, finds every match with one regex
pass, and bisects the `// ==== 0xADDR name` header offsets to name the containing function.
0.25 s for the 45.6 MB `named.c`; nothing is read line by line.

```
$ ghidra.ps1 grep "1443e9718" --context 1 --limit 3
named.c:650  // ==== 14004ddb0  main  (770 bytes)
  649:
  650: /* Reads __argc/__argv (1443e9718/1443e9720) and calls game init 1400de180. No direct call site in
  651:    .text; reached through the protected entry 159a40020 -> 159a3f000. */
named.c:685  // ==== 14004ddb0  main  (770 bytes)
  684:
  685:   piVar8 = (int *)FUN_1443e9718();
HITS=2 FILES=1
```

The number after `named.c:` is the line of the **hit**; the header names the function it is in
(the header itself is a few lines earlier). Flags: `-i`, `-F` (literal), `--context N`,
`--limit N`, `--functions` (one line per containing function, deduplicated),
`--file named|renderer|all|<path>`, `--addr <hex>` (exact header lookup), `--list`.

```
$ ghidra.ps1 grep 1451f5920 --functions
named.c  // ==== 141d21240  rd3d__CDevice3D11__Reset  (1597 bytes)
named.c  // ==== 141d22760  rd3d__CDevice3D11__SetupSwapChain  (869 bytes)
named.c  // ==== 141d30d90  rd3d__CFrameBuffer11__Create  (2641 bytes)
named.c  // ==== 141d44ef0  rd3d__CDevice3D12__Reset  (1232 bytes)
HITS=4 FILES=1
```

Corpus inventory, measured (`corpus --list`):

```
named.c                          45.6 MB    10111 functions
named.c.headers.tsv               0.7 MB    10111 lines
named.c.index.tsv                 0.5 MB    10111 lines
renderer.c                       21.5 MB     8225 functions
renderer.c.index.tsv              0.2 MB     8225 lines
```

`named.c` holds 10,111 entries, not 5,121: the `named` filter only drops `FUN_*`, so the
4,520 `thunk_FUN_*` entries, 275 mangled `?…@@` names and ~195 other named symbols
(`main`, `Phoenix__Databinding`, `_guard_check_icall`, …) come along with the 5,121
log-string names.

## `py-query` — one process, many queries

The script runs with these globals already bound:

```
session / s      the Session (s.decompile, s.xrefs_to, s.vtable, s.strings, s.disasm, s.fm, s.rm,
                 s.mem, s.listing, s.symbols, s.api, s.func_info, s.functions_matching, ...)
program, currentProgram, monitor      raw Ghidra objects
addr / toAddr    "14004ddb0", "0x14004ddb0" or "14004ddb0+8" -> Address
decompile, xrefs_to, vtable, strings, strings_matching, disasm, hexdump, ptrstr,
find_functions, func_info, getFunctionAt, getFunctionContaining, getDataAt, hexa, out, err
```

`sys.argv` is `[script, *args]`, so a script can take a range on the command line. A runnable
example lives at `tools\annore\query_demo.py` (`ghidra.ps1 py-query tools\annore\query_demo.py`):
it runs 5 decompiles, 2 xref lookups, a vtable dump, a string search, a name search and one raw
`program.getListing()` call.

```
# session: project=ghproj_anim program=Anno1800.exe functions=272473 open=5.1s
  decomp 141c3db80 -> rd3d__CRenderEngine__DefineRenderPassIO 2330 chars
  decomp 141c3f7b0 -> rd3d__CRenderEngine__Create 14128 chars
  decomp 141c40930 -> rd3d__CRenderEngine__TestDevice 2652 chars
  decomp 141c40ce0 -> rd3d__CRenderEngine__BeginFrame 7590 chars
  decomp 141c42170 -> FUN_141c42170 3518 chars
# 5 decompiles in 1.7s
  xrefs_to 1451f5638: 4 refs, first=141c43a8d
  xrefs_to 141c42170: 7 refs, first=159b2ba04
  slot[0] -> 141d1d020 FUN_141d1d020
  slot[2] -> 141c42170 FUN_141c42170
# string search: 2 hits in 0.2s
  1450ff6d0  DisableTMMU
  14520ea70  FSR_FP16_PATH
  find_functions('CRenderEngine') -> 4
  instruction at 141c42170: MOV qword ptr [RSP + 0x8],RCX
# total 4.1s in one process
```

For a quick question without writing a file:

```
ghidra.ps1 py-query --expr "print(session.decompile('141c40ce0')['name'])"
```

## Read-only guarantee

`pyghidra.open_project()` opens the project **transient** (`ProjectManager.openProject(locator,
restore=false, isTransient=true)`), so nothing can be saved back to `<name>.gpr` / `<name>.rep`.
Measured on the authoritative `ghproj` after `info` + `decomp`:

- every program file (`idata\00\~00000000.db\db.*.gbf`, `idata\00\00000000.prp`) kept its exact
  size and mtime;
- only Ghidra's open-time bookkeeping was refreshed — `idata\~index.dat`, `idata\~index.bak`,
  `versioned\~index.dat`, `versioned\~index.bak`, `project.prp` (sizes unchanged: 115/115/63/63/164
  bytes). This is the same refresh `analyzeHeadless -readOnly` performs.

A transaction is still possible inside a session, which is how `decomp --create` defines a missing
function without touching disk:

```
$ ghidra.ps1 decomp 141c00000 --create --project ghproj_ro
created FUN_141c00000 at 141c00000 (in-memory only; not saved)
===== FUNCTION AT 141c00000 =====
...
$ ghidra.ps1 funcs 141c00000 --project ghproj_ro     # reopen: the function is gone
141c00000  NO FUNCTION
```

## `corpus` and `symbolise`

`corpus` is `dumpall` with the project's own conventions. Output format is byte-compatible with
the existing dumps: `// ==== ADDR  name  (N bytes)`, the C body, a blank line, plus
`<out>.index.tsv` (`addr<TAB>name<TAB>bytes`) and `<out>.headers.tsv` (`line<TAB>header`), CRLF.

```
$ ghidra.ps1 corpus range 141c00000 142000000 --limit 3
DUMPED=3 FAILED=0 FILE=...\corpus\range_141c00000_142000000.c
INDEX=...\corpus\range_141c00000_142000000.c.index.tsv

$ type range_141c00000_142000000.c.headers.tsv
1	// ==== 141c000d0  FUN_141c000d0  (562 bytes)
109	// ==== 141c00310  thunk_FUN_14f8cdcb0  (5 bytes)
128	// ==== 141c00390  FUN_141c00390  (498 bytes)
```

`corpus named` re-dumps `corpus\named.c` (it warns before replacing a file larger than 1 MB);
`corpus all` sweeps all 272,473 functions; `corpus --list` just reports what is on disk.

`symbolise` is the only command that writes, and it refuses `ghproj` outright. It copies the
project to `<project>_sym` (or `--copy DIR`), then renames inside one transaction and saves.

```
$ ghidra.ps1 symbolise --dry-run
scope_strings=9415 candidates=5121 (dry run, nothing written)
WOULD	1443e1174	std__nullptr_t	std::nullptr_t
...
DRY_RUN candidates=5121
```

5,121 candidates — the count the namescan pass reports; the same pass produced `ghproj_anim`.

The write path was verified end to end on a copy of `ghproj_textures` (un-named):

```
$ ghidra.ps1 symbolise --project ghproj_textures --copy ...\ghproj_symtest --limit 25
scope_strings=29 candidates=25
saved in 8s
RENAMED=25 SKIPPED=0 FAILED=0 PROJECT=...\ghproj_symtest

$ ghidra.ps1 funcs 1443e1174 --project ghproj_symtest
function  std__nullptr_t @1443e1174          <- persisted
$ ghidra.ps1 funcs 1443e1174 --project ghproj_textures
function  FUN_1443e1174 @1443e1174           <- source untouched
```

On `ghproj_anim` itself `symbolise` reports `RENAMED=0 SKIPPED=5121`: those names are already
applied, which is the expected result, not a failure.

## Gotchas found while building this

- `Memory.getBytes(Address, int)` does not exist in 12.2 — use `FlatProgramAPI.getBytes` (the
  `hex`/`ptrstr` helpers do).
- `mem.getLong()` returns a Python int; passing it back through `str()` and re-parsing as hex
  silently lands on a *different* address because decimal digits are valid hex. `Session.addr()`
  sends ints to `AddressSpace.getAddress(long)` instead.
- `ProjectLocator` rejects relative paths, so `open_session` always `abspath`s the project dir.
  Running `ghidra.ps1` from inside `%TEMP%\opencode\annore` hit this before it was fixed.
- A `Program`'s string table is cached in `%TEMP%\opencode\annore\cache\strings.<project>.tsv`,
  fingerprinted by the newest mtime of the real program files (`db.*.gbf`, `*.prp`). `~index.dat`,
  `project.prp` and `tmp*.ps` are excluded because Ghidra touches them on every open; including
  them made the cache rebuild every run.
- `-o` collides with PowerShell's `-OutVariable`/`-OutBuffer`, so `ghidra.ps1` declares `-o`
  itself and forwards it as `--out`.
- Windows PowerShell 5.1 may refuse the script on execution-policy grounds; `pwsh` works.
- Ghidra takes an exclusive `.lock` on the project directory, so two processes cannot open the
  same project at once. `ghidra.ps1` retries for up to 40 s and says so
  (`project Anno1800 is locked by another process; waiting up to 40s`); if several agents work at
  the same time, give each one its own `ghproj_*` copy via `--project`. `ANNO_LOCK_WAIT=<seconds>`
  changes the budget, `ANNO_LOCK_WAIT=0` fails immediately.
