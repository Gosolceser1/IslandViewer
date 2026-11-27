# ENGINE-CORPUS — decompiled C for every Ghidra-defined native function of Anno1800.exe

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Written 2026-11-08. Every number below is measured, not estimated: the sources are
`<TEMP>\opencode\corpus\all\coverage.txt` (written by `build_index.py` from the chunk files
themselves), `engine-corpus-index.tsv` (this directory) and the shipped PE headers of
`Anno1800.exe`.

## What this is — and what it is not

This is a searchable C corpus of **all Ghidra-defined native functions in `Anno1800.exe` — the
213,160 functions Ghidra defines in `ghproj_corpus`**. It is *not* "all functions" and *not* "all
code" in any wider sense: it is native x86-64 code only, and the other artifacts the game ships
run on other execution engines and need their own readers (see "Native code only" below).

| | count | note |
|---|---|---|
| `.pdata` `RUNTIME_FUNCTION` entries in the shipped PE | **279,568** | native; data directory 3, RVA `0x19a52000`, size 3,354,816 = 279,568 x 12 |
| Ghidra-defined native functions (dumped here) | **213,160** | `.text` 0x140001000..0x144ec8fff, `.text1` 0x14682d000..0x159a29fff |
| `.pdata` begins that are also Ghidra function entries | 213,112 | |
| `.pdata` begins with **no** Ghidra function at them | 66,456 | every one of them begins strictly inside another entry's `[Begin, End)` — nested handler fragments, not function starts |
| Ghidra functions with **no** `.pdata` entry | 48 | leaf code without unwind data |

Both numbers in the first two rows count **native code in the PE image**. They are not a count of
"everything executable in the product": `Anno1800.exe` also ships `.pyc` (CPython 3.5 bytecode),
`.lua` (Lua 5.3 source), `.fxo` (DXBC GPU bytecode) and CEF/V8 JavaScript, and none of those is a
native function. They are outside this corpus by construction, not by oversight.

The 66,456 nested starts are the whole gap. They are *inside* a function this corpus contains, so
their code is reachable in the dump of the parent, but they get no header of their own. The
containment is measured, not assumed: `pdata_check.py` reads the exception table straight from the
shipped PE (no Ghidra) and finds that **all 66,456** of those begins satisfy
`Begin_i < addr < End_j` for some other entry `j`, and that **none** of them escapes containment.
All 279,568 begins are distinct (`begins_shared_by_several_entries 0`), so the gap is not duplicate
entries either.

Consequences to keep in mind when using the corpus:

- A `.pdata` entry is not a function identity. Do not treat "279,568" as "279,568 things to read".
- A Ghidra function is not a source-level function either — thunks, ICF-folded bodies and
  `__finally`/`__except` handlers all interact with Ghidra's model.
- Nothing outside `.text`/`.text1` is dumped. There is no native code in the other 16 sections that
  Ghidra defines as a function (measured: all 213,160 entries fall in those two blocks).

### Native code only — what this corpus does not cover

The execution engine decides what a "function" is, not the file extension. This corpus is the
native branch only, and the game's other artifacts must not be merged into its counts:

| artifact | execution engine | why it is not in this corpus | its own reader |
|---|---|---|---|
| `Anno1800.exe` `.text` / `.text1` | CPU, x86-64 | — this corpus | Ghidra / this dump |
| `.pyc` | CPython 3.5 VM | compiled game script, bytecode for a VM, no `.pdata` entry (`src/IslandEditor.Sequence/IslandReferenceAudit.cs:290`) | `marshal35.py` / `dis35.py` |
| `.lua` | Lua 5.3 VM | source compiled and run by the Lua VM | Lua 5.3 source reader |
| `.fxo` | GPU, DXBC | compiled shader container; the viewer reads it only in the offline ShaderAudit (`IslandReferenceAudit.cs:277`) | `FxoEffect` / `DxbcShader` (`src/IslandEditor.Formats/Effects/`) |
| CEF / V8 JavaScript | V8 JIT | JIT-compiled at run time; not present in the shipped image at all | CEF / V8 tooling |

A `.pyc` code object is not a `.pdata` entry, a DXBC shader is not a function in the PE, and
V8-generated code does not exist in the file. "213,160 functions" means native functions only.

## Program identity

| fact | value |
|---|---|
| project | `ghproj_corpus` (`%TEMP%\opencode\annore\ghproj_corpus`), cloned once from `ghproj_anim` |
| program | `Anno1800.exe` |
| SHA-256 | `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` |
| image base | `0x140000000`, `x86:LE:64:default`, 18 sections |
| functions / symbols | 213,160 / 214,522 |

## Read this before trusting a body size

The project copy carries **no listing analysis**: `ghidra.ps1 info` reports `instructions 0`, and
**every** function's stored body is 1 byte — 213,160 of 213,160 rows in `functions.tsv` have
`bytes = 1` (207,722 in `.text`, 5,438 in `.text1`).

The decompiler does not need the stored body: `DecompileInterface.decompileFunction` follows flow
from the entry point and recovers the real body. Measured on chunk 00 (9,032 functions):

| metric | value |
|---|---|
| C lines per function, median | 35 |
| p10 / p25 / p75 / p90 / p99 | 11 / 19 / 80 / 159 / 601 |
| largest block | 14,606 lines (`FUN_140323660`, a ~32 KB-stack-frame routine) |
| blocks of 6 lines or fewer (stub-looking) | 0 |

So the C is real — a spot check against a function documented in `AGENTS.md` reproduces its known
shape: `0x141c42170` (`ExecutePassList`) decompiles to the loop bounded by `param_2+0x10 ..
param_2+0x18`. Two properties follow from the missing analysis and must not be papered over:

1. `bytes` in `engine-corpus-index.tsv` is the **stored** body size (1 for every row), not the size
   of the C. Size a function by counting lines in the chunk, never by this column.
2. The body extent is derived by flow, so a block's C can include code reached by a tail `jmp`.
   No block in chunk 00 contains a second function definition line, which bounds the damage, but
   ownership of a tail-called body is flow-derived rather than listing-derived.

Names: **475** of 213,160 functions carry a non-`FUN_` name — 194 MSVC-mangled library symbols
(`?LoadBank@SoundEngine@AK@@…`) and 281 plain names such as `ProcessRenderMessage`
(`0x141c46150`) or `RecordQueue_Dispatch` (`0x1402aa9b0`). The rest are `FUN_<address>`. The bulk
log-string rename pass recorded in `AGENTS.md` is *not* saved in this copy — `info` shows 1,157
defined strings and `scope_strings 0`, because name application needs listing xrefs the copy does
not have; only names already stored as symbols survive. The symbol -> address table stays
authoritative in `engine-tree.tsv`; the index only carries `symbol_count`.

## Method

1. `ghidra.ps1 clone ghproj_anim ghproj_corpus` — one private copy, so no other agent's project is
   opened or locked.
2. `q_funcs.py` (a `py-query` script) wrote `functions.tsv`: every defined native function with
   entry address, name, stored body bytes and section. This is the manifest the coverage check is
   done against, and the basis for the dump windows.
3. `make_chunks.py` split the manifest into **24 count-balanced contiguous windows** (9,032
   functions each, last one 5,424; boundaries are real entry addresses, so `[frm, next_frm - 1]`
   cannot skip a function). A fixed address step was rejected: cost is per function, not per byte.
4. `run_chunks.ps1` ran `ghidra.ps1 --project ghproj_corpus dumpall <out>\chunk-NN.c range <frm>
   <to> --quiet` once per window, strictly sequentially (one JVM at a time), resumable, retrying a
   failed window once. Each window writes `.c`, `.c.index.tsv` and `.c.headers.tsv`.
5. `build_index.py` scanned the `.c` files themselves (not `headers.tsv`) for `// ==== ` headers,
   cross-checked them against `dumpall`'s index and headers, joined the section and the symbol
   count, and wrote the committed index plus `coverage.txt`.

Header format in the corpus is the wrapper's:

```
// ==== <address>  <name>  (<stored body bytes> bytes)
```

The address has **no `0x` prefix** (`Session.hex`), so a search for a `.pdata` address drops the
prefix. Every header is followed by the decompiled C and one blank line.

### Encoding

`dumpall` writes each chunk with Python's `utf-8` codec: the decompiler's text is a Java `String`
and is encoded losslessly, with no BOM and CRLF line endings. No step in this pipeline passes an
`errors=` fallback — `build_index.py` reads every chunk with `errors="strict"`, so an undecodable
byte fails the run instead of quietly becoming U+FFFD, and the count of non-ASCII header lines is
recorded in `coverage.txt` as `nonascii_header_lines`.

That matters because `Anno1800.exe` carries **both** ASCII and UTF-16LE strings (106,433 and 3,828
by the inventory's raw scan). A decompiled literal with characters outside ASCII therefore appears
as UTF-8 text inside the `.c`, and any name or string extracted from the corpus must be treated as
UTF-8 text, never as ASCII bytes. In practice this dump is ASCII-only: 0 non-ASCII header lines,
and `engine-tree.tsv` / `functions.tsv` contain 0 non-ASCII lines (Ghidra sanitizes identifiers, so
header names are ASCII even when the C body is not).

## Chunk plan and result

Windows are contiguous and ordered by address; `chunk` in the index is the window number.

| chunk | address range | functions | C bytes | C MB | dump s | failed |
|---|---|---|---|---|---|---|
| 00 | 0x140001000..0x14039dbdf | 9032 | 21796845 | 21.8 | 0 | 0 |
| 01 | 0x14039dbe0..0x1406c335f | 9032 | 20250516 | 20.3 | 174 | 0 |
| 02 | 0x1406c3360..0x140ab7c0f | 9032 | 24224073 | 24.2 | 248 | 1 |
| 03 | 0x140ab7c10..0x140f2455f | 9032 | 26068151 | 26.1 | 277 | 2 |
| 04 | 0x140f24560..0x14136a31f | 9032 | 25937774 | 25.9 | 280 | 0 |
| 05 | 0x14136a320..0x1417e64ef | 9032 | 27849768 | 27.8 | 260 | 1 |
| 06 | 0x1417e64f0..0x141c8fb0f | 9032 | 29252219 | 29.3 | 323 | 1 |
| 07 | 0x141c8fb10..0x1420b059f | 9032 | 23788669 | 23.8 | 219 | 0 |
| 08 | 0x1420b05a0..0x14241c60f | 9032 | 21336078 | 21.3 | 151 | 0 |
| 09 | 0x14241c610..0x1427cd87f | 9032 | 24714821 | 24.7 | 191 | 0 |
| 10 | 0x1427cd880..0x142a1d39f | 9032 | 12278217 | 12.3 | 106 | 0 |
| 11 | 0x142a1d3a0..0x142cae12f | 9032 | 12128764 | 12.1 | 96 | 0 |
| 12 | 0x142cae130..0x142fc9f1f | 9032 | 17031061 | 17.0 | 128 | 1 |
| 13 | 0x142fc9f20..0x14335d30f | 9032 | 20217386 | 20.2 | 130 | 0 |
| 14 | 0x14335d310..0x143711e2f | 9032 | 20998731 | 21.0 | 133 | 0 |
| 15 | 0x143711e30..0x143ac8f8f | 9032 | 21006496 | 21.0 | 151 | 0 |
| 16 | 0x143ac8f90..0x143e5a5af | 9032 | 20177635 | 20.2 | 132 | 0 |
| 17 | 0x143e5a5b0..0x1441d7c7f | 9032 | 21572756 | 21.6 | 142 | 0 |
| 18 | 0x1441d7c80..0x1444e18ff | 9032 | 18260667 | 18.3 | 138 | 0 |
| 19 | 0x1444e1900..0x14483d5df | 9032 | 18318316 | 18.3 | 122 | 0 |
| 20 | 0x14483d5e0..0x144bf4eaf | 9032 | 21671483 | 21.7 | 160 | 0 |
| 21 | 0x144bf4eb0..0x144d3742f | 9032 | 2842042 | 2.8 | 32 | 0 |
| 22 | 0x144d37430..0x146855a5f | 9032 | 3207084 | 3.2 | 35 | 0 |
| 23 | 0x146855a60..0x159a295b0 | 5424 | 6673785 | 6.7 | 51 | 0 |
| **total** | | **213160** | **461603337** | **461.6** | **3681** | **6** |

Chunk 00 was produced before the runner (hence `0 s`); the runner skipped it as complete. The
`failed` column counts `// DECOMP FAILED` bodies — see "The 6 functions without a body".

## Coverage

Every figure from `coverage.txt`, produced by scanning the 24 chunk files (not from the dump
logs):

- **index rows: 213,160** = the Ghidra function count; `functions_missing_from_index 0`.
- **windows: 24 expected, 24 present, 0 missing, 0 retried** — each window succeeded on its first
  attempt (`progress.log` has exactly one `OK` line per window), 3,681 s of dump time in total.
- **consistency: 0 problems.** For every row, the address, name and stored byte count agree between
  `chunk-NN.c.index.tsv`, the `// ==== ` header inside the `.c`, and `chunk-NN.c.headers.tsv`;
  addresses are strictly increasing inside a window; every row's address exists in the Ghidra
  manifest.
- **bodies: 213,155 of 213,160** — 213,154 in the chunks plus 1 in `retry-failed.c`. Five keep a
  `// DECOMP FAILED` body (below).
- **named addresses: 3,686 / 3,686.** Every unique address in `engine-tree.tsv` (3,128 symbol rows)
  has an index row, so every one has a corpus header. 449 of those addresses carry more than one
  symbol (max 152, at `1400010b0`); 0 are missing.
- **encoding:** every chunk passed strict UTF-8 validation, `nonascii_header_lines 0`.
- **names:** 475 functions carry a non-`FUN_` name; 3,686 rows have `symbol_count > 0`.

### The 6 functions without a body in their chunk

`dumpall` calls `DecompileInterface` with a 60 s per-function budget. Six functions did not produce
C in their window:

| address | name | error | outcome |
|---|---|---|---|
| `141c46150` | `ProcessRenderMessage` | 60 s timeout (11,715 C lines) | recovered with `--timeout 900`; body in `retry-failed.c` |
| `1408f1480` | `FUN_1408f1480` | `Bad instruction count exceeded: Instruction at 0x140b4e4b6 overlaps instruction at 0x140b4e4b5` | fails at 60 s, at 900 s, with `--raw`, and after a forced disassembly |
| `140b4e020` | `FUN_140b4e020` | same overlap (`0x140b4e4b6` / `0x140b4e4b5`) | fails identically |
| `140c77050` | `FUN_140c77050` | `0x140c77606 overlaps 0x140c77605` | fails identically |
| `1415377d0` | `FUN_1415377d0` | `0x14153825e overlaps 0x14153825d` | fails identically |
| `142e20960` | `FUN_142e20960` | `0x142e210d8 overlaps 0x142e210d7` | fails identically |

The five deterministic ones are a decompiler limit, not missing bytes. The reported overlap is a
branch target exactly one byte into the next instruction: at `140c77605` the bytes are
`e8 76 b6 71 ff` (a `call rel32`) and the failing address `140c77606` is its second byte.
Disassembling the range first does not change the result (`q_retry.py` probes this). INFERRED: a
computed branch — a switch or jump table — resolves to an address the decompiler has also decoded
as code, and this project has no analysis to identify the table. They are listed here rather than
silently dropped, and their `// DECOMP FAILED` placeholder keeps the address in the index.

## The index

`docs/anno1800/engine/engine-corpus-index.tsv`, one row per native function, tab-separated, no
header comment beyond the column line:

| column | meaning |
|---|---|
| `address` | function entry address, lowercase hex without `0x` (Ghidra `s.hex` form) |
| `name` | Ghidra function name in `ghproj_corpus` (`FUN_<addr>` for 212,685 of 213,160) |
| `bytes` | **stored** body size in bytes — 1 for every row in this copy (see the warning above) |
| `section` | `.text` or `.text1`, from Ghidra's memory blocks |
| `chunk` | window number, `00`..`23` |
| `line_in_chunk` | 1-based line of the `// ==== ` header inside that chunk `.c` |
| `symbol_count` | how many log-string symbols in `engine-tree.tsv` map to this address (0 = unnamed) |

To go from a row to the code, open `chunk-<chunk>.c` at `line_in_chunk`. To go from an address to
a row, use the address as the key — the file is sorted by address. Exception: for the 5 addresses
listed under "The 6 functions without a body", `line_in_chunk` points at a `// DECOMP FAILED`
placeholder, and `141c46150`'s C is in `retry-failed.c` instead.

## How to search it

The corpus lives outside the repository at `%TEMP%\opencode\corpus\all\` — 462 MB, see below.
Three ways in, cheapest first:

```powershell
# 1. Wrapper grep over every .c in the corpus directory (24 chunks + retry-failed.c); prints the
#    containing function header.  No JVM.
.\tools\annore\ghidra.ps1 --corpus-dir "$env:TEMP\opencode\corpus\all" grep "ProcessSessionCreate" --context 2

# 2. One chunk, address mode: which function contains this address / header?
.\tools\annore\ghidra.ps1 grep "141c42170" --file "$env:TEMP\opencode\corpus\all\chunk-06.c" --addr

# 3. ripgrep over the raw C when you want line numbers, not function headers
rg -n --no-heading "SetGraphicsRoot32BitConstants" "$env:TEMP\opencode\corpus\all\*.c"
```

Address -> function in one step, without Ghidra:

```powershell
Select-String -Path docs\anno1800\engine\engine-corpus-index.tsv -Pattern "^141c42170\t"
```

`ghidra.ps1 grep` stops at `--limit` hits and reports `HITS=… FILES=…`; raise `--limit` for a full
sweep. Searching by *name* only finds something for the 475 named functions: everything else is
`FUN_<addr>`, which is why the address search and `engine-tree.tsv` matter.

## Corpus location, size, regeneration

**462.0 MB** of decompiled C: 461.6 MB across the 24 chunk files plus 0.4 MB in `retry-failed.c`
(420,038 bytes). The chunk run took 3,681 s of dump time (13:30:21 -> 14:31:45 on 2026-11-08),
one window at a time.

The dump is **not committed** — it is hundreds of megabytes of generated text under a temp path,
and a committed copy would be stale the moment the project is re-analyzed. Only the index and this
document are committed. The generator inputs and scripts live next to the dump:

| path | what |
|---|---|
| `%TEMP%\opencode\corpus\all\chunk-NN.c` | decompiled C, 24 windows |
| `…\chunk-NN.c.index.tsv` | `address<TAB>name<TAB>stored_bytes` per function (`dumpall` output) |
| `…\chunk-NN.c.headers.tsv` | `line<TAB>header` per function (`dumpall` output) |
| `…\chunk-NN.log` | `dumpall` stdout/stderr, including `DUMPED=… FAILED=…` |
| `…\retry-failed.c` | the 1 function that needs more than 60 s, in chunk format (`.index.tsv`, `.headers.tsv` beside it) |
| `…\retry-failed.raw.txt` | the wrapper's own `decomp --out` output for the 6 failures, before reformatting |
| `…\functions.tsv` | manifest from `q_funcs.py` (the coverage baseline) |
| `…\chunks.json` | the 24 windows |
| `…\progress.log` | per-window start/end with wall time |
| `…\coverage.txt` | every number this document quotes about the dump |
| `…\pdata.txt` | the `.pdata` gap measured from the PE, no Ghidra (`pdata_check.py`) |
| `…\q_funcs.py`, `make_chunks.py`, `run_chunks.ps1`, `build_index.py`, `pdata_check.py`, `retry_failed.py`, `q_retry.py`, `doc_table.py` | the pipeline and its diagnostics |

Regenerate from scratch (61 min of dump time; allow ~1.5 h with project opens):

```powershell
$env:ANNO_JVM_MAX = "4g"
$all = "$env:TEMP\opencode\corpus\all"
New-Item -ItemType Directory -Force $all | Out-Null

# 0. one private project copy (skip if it already exists)
.\tools\annore\ghidra.ps1 clone ghproj_anim ghproj_corpus

# 1. manifest of every defined native function
.\tools\annore\ghidra.ps1 --project ghproj_corpus py-query "$all\q_funcs.py" "$all\functions.tsv"

# 2. dump windows (balanced by function count)
python -I "$all\make_chunks.py"
powershell -NoProfile -ExecutionPolicy Bypass -File "$all\run_chunks.ps1"

# 3. index + coverage numbers
python -I "$all\build_index.py"
python -I "$all\pdata_check.py"      # .pdata gap, straight from the PE (no Ghidra)

# 4. the one function the 60 s budget cannot finish
.\tools\annore\ghidra.ps1 --project ghproj_corpus decomp 141c46150 --timeout 900 --out "$all\retry-failed.raw.txt"
python -I "$all\retry_failed.py"
```

`run_chunks.ps1` is resumable: a window whose `.index.tsv` already has its expected row count is
skipped, so an interrupted run continues where it stopped. A window that fails twice is recorded in
`progress.log` and the run continues — never leave a failed window unrecorded.

## Limits of this artifact

- **Native code only.** `.pyc`, `.lua`, `.fxo` and CEF/V8 JavaScript are outside it by
  construction; they need their own readers, and their "functions" are not comparable to these.
- **Defined functions only.** 66,456 `.pdata` starts are modelled as part of a parent and have no
  header; their bytes appear only inside the parent's C.
- **No prototypes, no types.** Nothing was applied to the project, so parameters are
  `undefined8`/`longlong` and structures are raw offsets. A decompiled body is evidence of shape,
  not of a struct layout; apply types before reading fields (`tools/annore/apply_types.py`).
- **No names.** 99.8% of headers are `FUN_<address>`; the engine names are in `engine-tree.tsv`.
- **Flow-derived bodies.** See the warning above: stored body size is 1 for every function, so the
  C extent comes from the decompiler, not from the listing.
- **A snapshot.** Re-analysing the project changes function boundaries; regenerate instead of
  assuming an address still belongs to the same function.
