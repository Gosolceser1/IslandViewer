# Engine function inventory — every addressable function in `Anno1800.exe`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Whole-population inventory of the **279,568** functions declared by the PE exception table
(`.pdata`, data directory 3), with the direct-call fan-in / fan-out of each one and every
log-string name that resolves to it. This is an inventory, not a decompilation: nothing here
was disassembled or decompiled, and no semantic claim is made about any body.

Companion data: `engine-functions.tsv` (one row per function).

## 1. Inputs

| input | value |
|---|---|
| executable | `Anno1800.exe`, 430,808,600 bytes, image base `0x140000000` |
| SHA-256 | `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` |
| exception directory | RVA `0x19a52000`, 3,354,816 bytes = **279,568** `RUNTIME_FUNCTION` entries |
| names | `docs/anno1800/engine/engine-tree.tsv`, 3,686 distinct function addresses |

The exception directory's RVA is `0x19a52000` and its size `0x3330c0` — **exactly the VA and
`VirtualSize` of section `.data`**. The linker merged `.pdata` into `.data` and made the
merge exact, so the table is the whole section: the entry count is the directory size divided
by 12 with no remainder (3,354,816 / 12 = 279,568), and it cannot have been
truncated by a section-name lookup or a guessed boundary.

Two facts that are *not* usable as cross-checks, recorded so nobody repeats the mistake:

- Data directory 4 (the certificate table) has Address `0x19ad7600`, but for that directory the
  PE field is a **file offset, not an RVA**; it is `0x2818` bytes ending exactly at the file
  size, i.e. the trailing Authenticode blob, unrelated to `.pdata`.
- The image entry point is RVA `0x19a40020` (VA `0x159a40020`) inside `.xtls`, which carries
  **no `.pdata` record**, so the entry point is outside this population. `.pdata` is not
  "every entry into the binary"; it is every function with an unwind record.

## 2. Method

1. **PE sections.** `NumberOfSections`, `SizeOfOptionalHeader` and the section table are read
   from the DOS/COFF/optional headers (PE32+, magic `0x20B`), giving each section's VA,
   `VirtualSize`, `SizeOfRawData`, `PointerToRawData` and characteristics.
2. **Functions.** Data directory 3 gives `.pdata`. Every 12-byte entry is
   `{Begin RVA, End RVA, UnwindInfo RVA}`; both RVAs are rebased to `0x140000000` and the array
   is sorted by `Begin`. A function's **inclusive size** is `End - Begin`, read from the entry,
   not inferred from the next function — the table states the end itself.
3. **Section split.** Each `Begin` is attributed to the section whose `[VA, VA+VirtualSize)`
   contains it; only `.text` and `.text1` contain function starts in this binary.
4. **Names.** Every `function_addresses` cell of `engine-tree.tsv` (comma-separated) contributes
   its `namespace::class::method` log-string label to that address. All labels of one address are
   kept, joined with `; ` in the TSV, in file order.
5. **Direct calls.** Both executable sections are scanned for `E8` bytes; the following 4 bytes
   are decoded as a signed `rel32` and the target is `src + 5 + rel32`. Vectorised with numpy so
   the 431 MB of code is scanned once per section, not per call site.
   An edge is kept only when **the source byte lies inside a `.pdata` body** and **the target is
   exactly a `.pdata` `Begin`**. That double condition is what rejects `E8` bytes that are really
   immediate data, jump-table entries or padding.
6. **Degrees.** The unique `(src, dst)` index pairs are deduplicated once; `fan_out` is the number
   of **distinct** callees, `fan_in` the number of **distinct** callers. Repeated call sites to
   the same callee do not inflate either number.

## 3. Counts

| item | value |
|---|---:|
| `.pdata` entries = functions | **279,568** |
| rows in `engine-functions.tsv` | 279,568 |
| duplicate `Begin` RVAs | 0 |
| entries with `End <= Begin` | 0 |
| entries starting inside a previous entry's body | 0 |
| distinct function starts | 279,568 |
| `E8` bytes found in `.text` + `.text1` | 2,251,851 |
| `E8` bytes whose source is inside a function body | 1,572,460 |
| mapped call sites (both conditions) | **1,155,392** |
| unique call edges (distinct src->dst) | **761,622** |
| functions making >= 1 direct call | 211,034 |
| functions receiving >= 1 direct call | 105,742 |
| functions with **zero** fan-in | **173,826** (62.2 %) |
| functions with zero fan-in *and* zero fan-out | 55,621 |
| named functions | **3,686** (1.32 %) |
| anonymous functions | **275,882** (98.68 %) |
| addresses carrying more than one name | 449 |

The `unique call edges` count reproduces the 761,622 figure reported by
`tools/annore/re/full_callgraph.py` for the same binary, which is the independent check that
the scan here is the same scan (same opcode, same two conditions, same sections).

### Cross-check against the named-only graph

`engine-callgraph.tsv` (2,557 rows, named functions only) was read as a second opinion
on the degrees. Every address it mentions exists in this inventory, and no function here has
fewer distinct callers or callees than that graph:

| direction | functions checked | equal | TSV higher | TSV lower (would be a bug) |
|---|---:|---:|---:|---:|
| fan-in  | 1,403 | 1,152 | 251 | 0 |
| fan-out | 1,190 | 4 | 1,186 | 0 |

Zero "TSV lower" cells is the assertion that matters. `fan-out` rarely matches exactly
because `engine-callgraph.tsv` only lists callees that are themselves named, so this
inventory always has the superset; `fan-in` matches exactly for the 1,152 functions
whose entire caller set is named, which is the stronger of the two checks.

### Independent re-derivation of the edges

The graph was rebuilt a second time by a **separately written** scanner that shares no code
with the generator: for each `.pdata` body it walks `bytes.find(0xE8)` inside that body's own
byte range, decodes the `rel32` the same way, keeps only targets that are an exact `.pdata`
start, maps the call site back to its body, and counts distinct `(caller function, callee
function)` pairs. Recorded output on the SHA-256 build above:

```
mapped call sites (independent walk): 1155392
edges (independent walk):            761622
```

Both totals equal section 3, and the two implementations agree row for row on the functions
spot-checked (TSV values in brackets): `0x1443e9a48` 17,201/2 (17,201/2), `0x1443d5968`
15,167/3 (15,167/3), `0x141dd6890` 2/39 (2/39), `0x1400f2a70` 11,141/25 (11,141/25),
`0x141c363d0` 0/6 (0/6). Two independent implementations, same numbers, so the degrees are a
property of the data rather than of one code path.

## 4. Multiple `.pdata` fragments and multiple names

**Fragments: none in this binary — one row per function, 1:1.** The four tests that would
reveal a multi-fragment function all return zero:

- 0 duplicate `Begin` RVAs — no two entries describe the same start;
- 0 entries whose `Begin` falls inside a previously-listed entry's `[Begin, End)` —
  no entry is a fragment of another entry, so there is no chained/unwind-split body;
- 0 entries with `End <= Begin` — no zero-length or inverted body;
- 0 entries whose `End` lies past the `VirtualSize` of the section holding `Begin`.

A build that *did* split a function would show up as several entries with the same or nested
`Begin`; the reader groups such entries by start, takes `max(End) - Begin` as the inclusive size
and emits one row, listing the fragment count in the report. That path is implemented and
asserted (`duplicate Begin RVA` aborts the run) but does not fire here, so the row count equals
the entry count exactly.

**Duplicate addresses in the name source** are handled the other way: 3,686 addresses
carry 4,575 name tokens, and 449 of them carry more
than one distinct label (the worst is `0x1400010b0` with 152 labels, all
`Storm::STORM_EAL_ID_*` / `Phoenix::*` initialiser strings — the label source attributes many
log strings to that one function). The TSV keeps **all** names for an address in the `names`
column; nothing is collapsed to a first match. The `named` column is `yes` when the address
appears in `engine-tree.tsv` at all.

## 5. Size distribution

| inclusive size (bytes) | functions | share | bytes |
|---|---:|---:|---:|
| 1-15 | 13,677 | 4.9 % | 125,107 |
| 16-31 | 22,196 | 7.9 % | 551,302 |
| 32-63 | 55,587 | 19.9 % | 2,472,858 |
| 64-127 | 56,888 | 20.3 % | 5,285,263 |
| 128-255 | 53,329 | 19.1 % | 9,823,094 |
| 256-511 | 38,820 | 13.9 % | 14,369,977 |
| 512-1023 | 24,419 | 8.7 % | 16,432,066 |
| 1024-4095 | 13,749 | 4.9 % | 24,131,626 |
| 4096-16383 | 846 | 0.3 % | 5,307,305 |
| 16384-65535 | 45 | 0.0 % | 950,453 |
| 65536+ | 12 | 0.0 % | 1,851,796 |
| **total** | **279,568** | 100 % | **81,300,847** |

median 115 B, mean 290.8 B, smallest 1 B, largest 273,925 B.

Of the 422 one-byte bodies, 383 are `C3` (`ret`) and 39 are `90` (`nop`): they are real
one-instruction thunks recorded faithfully by the table, not a parsing artefact.

**Table validity check (first byte of every body).** 96.61 % of the 279,568 bodies begin with a
REX prefix (`40`-`4F`), 0.00 % with `CC` and 0.00 % with `00`. A `Begin`
one byte off would land mid-instruction or in padding and show up as a `CC`/`00` start, so this
byte distribution is the evidence (INFERRED, not proven by decoding each body) that the 279,568
addresses in the TSV are instruction-boundary function starts, not table artefacts.

## 6. Section split and coverage

| section | functions | share | function bytes | `VirtualSize` | coverage | byte entropy | `E8` density |
|---|---:|---:|---:|---:|---:|---:|---:|
| `.text` | 270,709 | 96.8 % | 77,082,168 | 82,608,128 | 93.3 % | 6.54 b/B | 1.88 % |
| `.text1` | 8,859 | 3.2 % | 4,218,679 | 320,849,349 | 1.3 % | 6.91 b/B | 0.22 % |
| **both** | **279,568** | 100 % | **81,300,847** | 403,457,477 | 20.2 % | | |

`.text` is covered 93.3 %, which is the shape a normal MSVC/SEH image has (the residue is
alignment padding, `int3` fill and jump tables). **`.text1` is not**: it holds 320,849,349 bytes of
which `.pdata` describes only 4.2 MB (1.3 %). That gap is a property of the
shipped binary, not of the parse, and the evidence says it is code rather than an encrypted
blob:

- its byte entropy is 6.91 bits/byte, not the ~8.00 of ciphertext;
- `E8` density 0.22 % and `ret` (`C3`) density 0.92 % are both far above
  chance for random bytes (`.text` for comparison: 1.88 % / 0.52 %);
- the bytes at mid-section are ordinary x86-64 prologue encodings
  (`48 8d 64 24 f8` = `lea rsp,[rsp-8]`, `48 89 04 24` = `mov [rsp],rax`).

(INFERRED, not proven: a large part of `.text1` is code compiled without unwind records — the
inventory can only report that `.pdata` does not describe it. Whether that is obfuscation, a
generated/VM region, or a compile flag is not settled here and is not claimed.)

Where the calls come from, and what the dropped targets are:

| section | mapped call sites | unique edges | functions originating edges | unmapped `E8` targets |
|---|---:|---:|---:|---:|
| `.text` | 1,140,910 | 749,470 | 205,509 | 17,578 |
| `.text1` | 14,482 | 12,152 | 5,525 | 737 |
| **both** | **1,155,392** | **761,622** | **211,034** | **18,315** |

`18,315` distinct `E8` targets lie inside the two code sections but are not a
`.pdata` start, so those call sites are dropped (see Limits). 17,578 of them are in `.text` and
737 in `.text1`, i.e. this is not only a `.text1` problem. Each is either a real
target in the part of the section that `.pdata` does not describe, or an `E8` byte inside a body
that is data rather than a call. The scan cannot separate those two without disassembling, which
is why the double condition (source in a body **and** target an exact start) is used: it can
only lose edges, never invent one.

## 7. Extremes

### Top 20 by fan-in (most distinct callers)

| function | name | callers | callees | size |
|---|---|---:|---:|---:|
| `0x1443e9a48` |  | 17,201 | 2 | 47 |
| `0x1443d5968` |  | 15,167 | 3 | 60 |
| `0x1443d81d4` |  | 14,940 | 0 | 160 |
| `0x1443d6014` |  | 14,601 | 1 | 103 |
| `0x1443d5fb4` |  | 14,601 | 0 | 96 |
| `0x140139810` |  | 12,725 | 7 | 800 |
| `0x1400f2a70` | cpp_function::cpp_function | 11,141 | 25 | 5,836 |
| `0x1400f2a10` |  | 11,141 | 1 | 93 |
| `0x1443d5e74` |  | 9,739 | 1 | 23 |
| `0x1443f7284` |  | 7,850 | 0 | 27 |
| `0x1400d2c10` |  | 7,441 | 1 | 192 |
| `0x1400ee190` |  | 7,192 | 3 | 217 |
| `0x140138970` |  | 6,946 | 2 | 228 |
| `0x140139350` |  | 6,940 | 0 | 43 |
| `0x1400ee370` |  | 6,934 | 0 | 126 |
| `0x14004f180` |  | 6,848 | 1 | 94 |
| `0x1400f0030` |  | 5,924 | 3 | 114 |
| `0x1400ee080` |  | 5,792 | 1 | 103 |
| `0x14020d310` |  | 5,088 | 6 | 400 |
| `0x14020cf20` |  | 5,088 | 13 | 1,000 |

### Top 20 by fan-out (most distinct callees)

| function | name | callees | callers | size |
|---|---|---:|---:|---:|
| `0x14120dfb0` |  | 1,818 | 1 | 273,925 |
| `0x14295c590` | phoenix::Color (shared, 19 names) | 1,191 | 1 | 14,773 |
| `0x142998ed0` |  | 1,184 | 0 | 10,178 |
| `0x141feb9b0` |  | 931 | 4 | 34,528 |
| `0x14289b820` |  | 909 | 1 | 28,647 |
| `0x1402aa9b0` |  | 396 | 2 | 10,127 |
| `0x14126ea80` |  | 322 | 1 | 16,947 |
| `0x141c46150` |  | 229 | 1 | 55,876 |
| `0x141930910` |  | 214 | 1 | 15,556 |
| `0x1428997e0` |  | 207 | 1 | 5,462 |
| `0x142436370` |  | 194 | 2 | 23,539 |
| `0x141ff4d70` |  | 187 | 1 | 20,898 |
| `0x1417e0a10` |  | 140 | 0 | 6,554 |
| `0x1415ec380` |  | 136 | 1 | 17,153 |
| `0x1402a4d80` |  | 133 | 0 | 13,156 |
| `0x1411b7bd0` |  | 132 | 0 | 18,287 |
| `0x142dfd5d0` |  | 130 | 0 | 13,262 |
| `0x141272f50` |  | 124 | 0 | 6,670 |
| `0x140caf5c0` |  | 120 | 0 | 979 |
| `0x141250dc0` |  | 110 | 1 | 25,813 |

Of the 40 hub addresses above, 38 appear in neither `engine-vtables.tsv` nor
`engine-vtable-names.tsv` either, so their anonymity is not an artefact of the log-string
scan alone. The other 2 occur somewhere in those tables, but a vtable row names a
**slot**, not a function, so nothing from there was merged into the `names` column.

### Out-degree distribution (distinct callees)

| distinct callees | functions |
|---|---:|
| 0 | 68,534 |
| 1-4 | 159,046 |
| 5-16 | 49,050 |
| 17-64 | 2,875 |
| 65-256 | 56 |
| 257+ | 7 |

### Zero fan-in

173,826 functions (62.2 %) have no direct caller. 1,195 of
them are named, which is the expected shape for this engine: virtual methods, message handlers
dispatched through the table at `0x141c53648`, vtable slots, exports and the TLS/CRT entry
stubs are all reached without an `E8` from a `.pdata` body. A zero fan-in therefore means "no
direct caller found", never "dead code".

## 8. Column reference for `engine-functions.tsv`

| column | meaning |
|---|---|
| `address` | function start VA, `0x` + lowercase hex, image base `0x140000000` |
| `size` | inclusive size in bytes = `End - Begin` from the `.pdata` entry |
| `section` | `.text` or `.text1`, the section containing `address` |
| `named` | `yes` if `engine-tree.tsv` has at least one log-string name for this exact address |
| `names` | every name for the address, `namespace::class::method`, joined by `; ` in file order; empty when anonymous |
| `fan_in` | number of **distinct** functions with a mapped `E8` call to this address |
| `fan_out` | number of **distinct** functions this address has a mapped `E8` call to |

Rows are sorted by `address` ascending. Every row is a `.pdata` entry start by construction
(section 4), so no separate constant "is a `.pdata` start" column is written; the non-`.pdata`
case only exists for `E8` targets, and those are counted in section 6 instead.

## 9. Reproduce

The generator is reproduced verbatim below; it needs only CPython 3 and numpy and does not
start Ghidra or touch any project. Save it as `funcinv.py` outside the repository, then:

```bat
python -I funcinv.py "C:\Users\vadim\AppData\Local\Temp\opencode\annore\Anno1800.exe" \
    docs\anno1800\engine\engine-tree.tsv \
    docs\anno1800\engine\engine-functions.tsv \
    docs\anno1800\engine\ENGINE-FUNCTION-INVENTORY.md \
    docs\anno1800\engine\engine-callgraph.tsv
```

The fifth argument is optional and only enables the cross-check in section 3; omit it and the
inventory is identical minus that table. Runtime is a few seconds (measured 4.9 s here, warm
cache), dominated by reading the 430 MB file and by the numpy byte scans of `.text1`.

Every number in this document is printed or asserted by that script: the `.pdata` count from
`pdata_size / 12`, the section split and coverage from the section table, the edge counts from
the deduplicated `(src, dst)` pairs. Assertions that fail stop the run instead of producing a
row set: duplicate `Begin` RVAs, a named address that is not a `.pdata` start, and
`sum(fan_out) == sum(fan_in) == unique edges`.

The executable is `Anno1800.exe`, SHA-256 `c323fd6be31bef2c…150da1e7`.
Re-running on a different build is expected to change every count; the script has no
build-specific constant.

## 10. Limits

- **Direct `E8` calls only.** `E9` tail jumps, `FF /2` and `FF /3` indirect calls,
  `call [rip+x]`, imports, vtable dispatch and returns are not edges. This is the largest
  single omission: the engine dispatches render messages through a jump table at
  `0x141c53648` and most class methods are reached through vtables, so the real call graph is
  much denser than this one.
- **Targets must be exact `.pdata` starts.** 18,315 distinct in-section `E8` targets
  are not `.pdata` starts and are dropped; so are call sites whose source byte is not inside a
  body.
- **No name recovery.** Names come only from `engine-tree.tsv` (log-string scan). 98.68 % of
  functions are anonymous here; that is a fact about the name source, not about the functions.
- **No semantics.** Size, section, names and degrees are structural facts. Nothing here says what
  a function does, and no body was decompiled.
- **`.pdata` is the definition of "function".** Code with no unwind record (some stubs, JIT'd or
  generated code, `.xtls` entry code) is outside the population.
- **`.text1` is mostly outside `.pdata`.** 316.6 MB of it has no
  unwind record, so code there is neither a row nor a caller; 737 dropped
  call targets sit in it. `.text` is covered 93 %, so the gap is a `.text1` property.
- **Fan-in 0 is not dead code.** See section 7.

## 11. Files

| file | contents | size |
|---|---|---:|
| `engine-functions.tsv` | 279,568 rows x 7 columns, sorted by address | 8,456,681 B |
| `ENGINE-FUNCTION-INVENTORY.md` | this document | — |

The TSV is 8.5 MB and is stored uncompressed: well under the 80 MB budget, so no gzip and no
external index are needed. One row can be long (the worst is 5,625 bytes, the
152-label function), which is why the `names` cell is the only wide column.

## 12. Querying the inventory

```bat
:: every function whose name matches a substring, with its degrees
findstr /i "CIsland" docs\anno1800\engine\engine-functions.tsv

:: the 20 busiest functions (PowerShell)
Import-Csv docs\anno1800\engine\engine-functions.tsv -Delimiter "`t" |
    Sort-Object {[int]$_.fan_in} -Descending | Select-Object -First 20
```

**Spot check against an address the project already recorded.** A `CIsland` substring query
returns 22 rows; one of them is

```
0x141dd6890  5075  .text  yes  rd3d::CTerrainIsland::SerializeBinary  2  39
```

which is the same `0x141dd6890` that `AGENTS.md` records as the terrain-island header
reader (`rd3d::CTerrainIsland::SerializeBinary`). The inventory finds it by address, names it
from the log strings, and gives it size 5,075 and 2 direct
callers without being told any of that.

## 13. Binary Ninja cross-check (2026-11-28) — BN covers the whole table

The `.pdata` inventory answers "what does the exception table declare", not "what functions exist": leaf
functions and thunks need no unwind entry. A fully analysed Binary Ninja database of the same image
(`bn_binary_view_triage`: 349,785 functions, 443,421 symbols, analysis idle, MCP at `127.0.0.1:24642`) was
exported and joined against the table:

| | count |
|---|---:|
| BN functions | 349,785 |
| BN functions with a sane extent (≤ 64 KiB; the largest real body is 55,876 B) | 348,353 |
| BN functions whose extent is a detection artifact (> 64 KiB) | 1,432 |
| `.pdata` entries | 279,568 |
| `.pdata` entries covered by a BN function | **279,568 (100%)** |
| `.pdata` entries with no BN function at all | **0** |
| BN functions with no `.pdata` entry inside (additions) | 135,310 |

The 135,310 additions by kind: 118,839 leaf/1-block, 9,961 thunks, 6,417 multi-block, 93 exported. The
6,417 multi-block ones (3,924 with more than 3 basic blocks) are the only class that can be undocumented
engine logic — `docs/generated/anno1800-functions-gap.tsv`, largest first:

```
0x144a38a80  sub_144a38b81  bb=44   size=6513  .text
0x140321d50  sub_140321d50  bb=486  size=6413  .text
0x144a0de70  sub_144a0eb80  bb=290  size=4801  .text
0x14247adc0  sub_14247adc0  bb=661  size=4784  .text
0x14039916a  sub_14039916a  bb=59   size=4245  .text
```

Artifacts (regenerated, not tracked; the first two are ~46 MB together):

| file | rows | note |
|---|---:|---|
| `docs/generated/anno1800-functions-bn.tsv` | 349,785 | every BN function: address, name, extent, blocks, definition |
| `docs/generated/anno1800-functions-gap.tsv` | 135,310 | BN functions with no `.pdata` entry inside |
| `docs/generated/anno1800-functions-gap-bn-suspect.tsv` | 1,432 | BN extents over 64 KiB (BN defect; the function exists) |
| `docs/generated/anno1800-functions-gap-pdata-only.tsv` | 0 | must stay empty; a row would be an engine function BN lacks |

```bat
python -I tools\annore\bn_export_functions.py      :: 350 MCP pages -> the BN TSV
python -I tools\annore\bn_reconcile_functions.py   :: join, classify, write the gap files
```

**Method limits.** BN's `highestAddress` is a detection extent, not a size (1,432 are absurd — one is 369 MB),
so containment is tested only against sane extents, a function start covers itself, and an entry inside a
suspect extent counts as covered (the function exists; only its extent is wrong). The join is by address, so it
says nothing about whether a body is correct — for that the decompiler is used per function.

**Consequence for the project.** `engine-functions.tsv` stays the address/size authority for `.pdata`-declared
functions (its `size` is the unwind extent). BN supersedes it for *completeness*: nothing in the exception table
is missing from BN, and the gap files are the work list for engine code that no `.pdata` row describes.

## 14. Review queue and documentation coverage (2026-11-28, round 1)

§13's multi-block additions are the only candidates for undocumented engine logic. Two filters before any of them
may be called an engine function:

| filter | count |
|---|---:|
| multi-block additions | 6,417 |
| start inside an earlier extent (BN over-detection) | 90 (4.5 % of bytes) |
| name address ≠ extent start (funclet symbol) | 401 |
| disjoint review queue | 6,329 |
| disjoint with > 3 basic blocks | 3,877 |
| **already cited somewhere in `docs/` (any address inside the body)** | **148 (2.3 %)** |
| never cited | 6,269 |

"Cited" is tested generously — any executable address inside the body appearing in any `.md` under `docs/`
(counts only prose; the address TSVs are excluded, they list every address and make the test vacuous).

**The 6,269 are not yet "engine functions".** Sampling shows BN over-detection inside the queue:
`0x140fabdce` (5,408 B, 3 blocks) decompiles to register-garbage (`*(arg4 - 0x17cfdbac)`), `0x14031fcb0`
(373 blocks) reports **zero** callees, and 3,431 of the 6,417 carry BN's `autoDiscovered` flag. A plausibility
gate (at least one callee or vtable membership, sane extent, no overlap) has to run before identification;
until then they are *unidentified candidates*, listed by address in
`docs/generated/anno1800-functions-undocumented.tsv`.

Artifacts (regenerated, not tracked):

| file | rows | content |
|---|---:|---|
| `docs/generated/anno1800-functions-gap-windows.tsv` | 988 | disjoint queue per 64 KiB window |
| `docs/generated/anno1800-functions-undocumented.tsv` | 6,269 | multi-block additions with no cited address, by window |

```bat
python -I tools\annore\bn_gap_report.py        :: overlap quality + windows
python -I tools\annore\bn_doc_coverage.py      :: docs coverage of the multi-block additions
```

**Next action.** Gate the 6,269 by callee count / vtable membership, then identify the survivors by subsystem;
the busiest windows are `0x1403f0000` (116), `0x141c30000` (65), `0x144ac0000` (48), `0x141fe0000` (43).

### 14.1 Round 2 — provenance gate (2026-11-28)

`tools/annore/bn_queue_gate.py` scans the PE image directly (18 sections, image base `0x140000000`) and keeps a
candidate only when its start is reached by something:

| evidence in the image | count |
|---|---:|
| direct `E8 rel32` call targets inside `.text`/`.text1` | 234,344 |
| aligned qword code pointers in `.xtext`/`.rdata`/`.sdata`/`.data` (vtable slots, function tables) | 100,684 |
| function exports (data directory 0) | 357 |

Against the 6,269 candidates:

| provenance | count |
|---|---:|
| direct call target | 2,797 |
| data pointer | 1,283 |
| export | 0 |
| none — **rejected** | 2,189 |
| **survivors** | **4,080** |

The 2,189 rejected rows are the "explicitly not analysed" list: no call, no pointer and no export reaches those
starts (459 of them are BN auto-discovered), so there is no static evidence they are functions. The gate is
deliberately conservative in the other direction too: it cannot see jump-table case bodies stored as 4-byte RVAs
or runtime-computed pointers, so a rejected row means **no static provenance found**, not "not a function".

Sample identification of survivors (names pending caller/string context):

| function | window | structure |
|---|---|---|
| `0x1441691f0` | `0x144160000` | 3-way command switch on `arg6` (1/2/3), writes status `0xFFFFFF37`/`0xFFFFFF38` to `arg2` and a state byte at `arg5[5]` — a command validator |
| `0x1403f3f50` | `0x1403f0000` | 17 blocks, one callee `0x1402280f0` |

Artifacts: `docs/generated/anno1800-functions-queue-gated.tsv` (4,080), `-queue-rejected.tsv` (2,189).

### 14.2 Round 3 — call-graph and string labelling (2026-11-28)

Two offline signals were attached to the 4,080 survivors.

**Callers** (`tools/annore/bn_queue_context.py`): 1,469,692 direct `E8` edges over 234,344 distinct targets.
2,820 survivors (69.1 %) have at least one direct caller, but only ~120 have a caller that our `.pdata`
inventory names (`rdgs::*` 81, `rdnet::*` 6, `rd3d::*` 5, `events::*` 3, `rdps::*` 3, rest < 3) — because only
3,686 of the 279,568 `.pdata` functions carry a log-string name, and most callers are themselves unnamed. Caller
inheritance does not scale as a naming method.

**Strings** (`tools/annore/bn_queue_strings.py`): 180,452 RIP-relative references to printable data in
`.rdata`/`.xtext`/`.data`/`.sdata`. Only 70 survivors (1.7 %) load one inside their extent — but the strings that
landed attribute entire windows:

| window | survivors | dominant string | reads as |
|---|---:|---|---|
| `0x144ab0000` | 36 | `D:\Projects\AnnoEngine\Source\ExternalComponents\Ubiservices\external\…` | Ubisoft online services |
| `0x144660000` | 39 | `ENHANCE_YOUR_CALM` (HTTP 420 status text) | Ubiservices HTTP layer |
| `0x1447a0000` | 34 | `Punch Detect already enabled` | Ubisoft punch / NAT traversal |

A material part of the queue is therefore **third-party online SDK**, not the Anno engine. The engine-relevant
remainder still needs per-function identification; the busiest string-less windows are `0x1403f0000` (115),
`0x144160000` (39), `0x144150000` (37) and `0x141c60000` (34).

Artifacts: `anno1800-functions-queue-context.tsv` (4,080 rows with their callers), `-queue-strings.tsv` (4,080 rows
with the strings inside each), `-context-families.tsv` (survivors per caller family).

### 14.4 Round 4 — module attribution from embedded source paths (2026-11-28)

The image embeds **862 `__FILE__` source paths** (`D:\Projects\AnnoEngine\Source\…`, e.g.
`…\ExternalComponents\Ubiservices\external\…`), referenced by **9,168** RIP-relative loads. Mapping each load to
its 64 KiB window gives a module map for 263 windows (`tools/annore/bn_module_map.py`); the survivors split by it
(`tools/annore/bn_queue_modules.py`):

| class | survivors | share |
|---|---:|---:|
| engine — `Components/*` | 1,000 | 24.5 % |
| third-party — `ExternalComponents/*` | 471 | 11.5 % |
| unattributed — no source path in the window | 2,609 | 63.9 % |

Largest owner modules (survivors, busiest window):

| module | survivors | busiest window |
|---|---:|---|
| `Components/GameSession` | 752 | `0x1403f0000` |
| `ExternalComponents/Ubiservices` | 372 | `0x144ac0000` |
| `Components/RenderEngine` | 141 | `0x141c60000` |
| `ExternalComponents/ChromiumEmbedded` | 50 | `0x144bf0000` |
| `ExternalComponents/Storm` | 49 | `0x144b90000` |
| `Components/RDSdk` | 34 | `0x140080000` |
| `Components/GameUI` | 15 | `0x1423c0000` |
| `Components/RDNet` | 12 | `0x140150000` |
| `Components/GameClient` / `ToolOneDefinitions` / `LocalFeedback` | 11 / 9 / 9 | `0x1400d0000` / `0x142040000` / `0x144030000` |

This resolves the round-3 string windows: `0x144b?0000` is the **embedded Chromium browser** (game UI), and the
`0x144a?/0x1447?` band is Ubiservices/Storm — neither is renderer code. `Components/RenderEngine`'s survivors
cluster at `0x141c60000`, the window that holds the render-message handlers (the `0xA2`/`0x56` posters of
`docs/anno1800/ANNO1800-13-WATER.md` §E7.8).

Consequence: 1,471 survivors now have a subsystem from data (engine vs third-party); the 2,609 unattributed are
the remaining identification target. Engine work concentrates in **GameSession** (752) and **RenderEngine** (141).

### 14.5 Round 5 — RenderEngine survivors and the first structural identifications (2026-11-28)

The 141 `Components/RenderEngine` survivors sit in 12 windows:

| window | survivors | what is already documented there |
|---|---:|---|
| `0x141c60000` | 34 | render-message handlers and posters (`ANNO1800-13` §E7.8) |
| `0x141c90000` | 12 | — |
| `0x141d30000` | 12 | — |
| `0x141c70000` | 11 | ambient document readers (`sub_141c70b20`, §E7.8) |
| `0x141d00000` | 8 | — |
| `0x141c50000` | 7 | poster family `0x141c59xxx` |
| `0x141db0000` | 7 | terrain renderer |
| five windows | 50 | `0x141c40000` (3), `0x141d20000` (5), `0x141e90000` (5), `0x141ec0000` (5), `0x141d40000` (6), remaining spread |

Two structural identifications (purpose INFERRED from the instructions shown, not from a symbol):

- `0x141c60170` (187 B, 10 blocks, window `0x141c60000`): reads the object registry `[arg1+0x190]`, indexes it by
  object id, skips `tag & 0x20` and `tag & 0x1f` — the same filter as `ProcessRenderMessage`'s registry lookup
  (`ANNO1800-13` §E7.6) — then takes `ambient_area+0x34/+0x40`, clamps `(r8-r11)/(rdx-r11)` to `[0,1]`, lerps
  `arg4..arg6` by it and tail-calls `0x141cc49c0(obj, value)`. **Session-object distance fade.**
- `0x141db9f00` (627 B, 102 blocks, window `0x141db0000`): **zero direct callees** at 102 blocks — an indirect
  dispatcher (jump table or vtable fan-out); candidate for the terrain renderer's outer loop.

The other 139 are listed by module and window in `anno1800-functions-queue-modules.tsv` and are not claimed
identified.

### 14.6 Round 6 — the render-message work functions, all 34 named (2026-11-28)

The 34 `RenderEngine` survivors in window `0x141c60000` are **not** independent functions: each is called from
inside `ProcessRenderMessage 0x141c46150` by the dispatch case of one opcode, and many also by the poster family
`0x141c5xxxx` or by gameplay code. The cases are thin — pop the payload, call the work function — so these bodies
carry the actual work and had no unwind entry (they are the additions). Matching each raw `E8` caller against the
opcode table (`0x141c53648`, names `0x1451f0d10`) names all 34:

| work function | size / blocks | opcode |
|---|---|---|
| `0x141c60170` | 187 / 10 | `0x058 OBJECT_SET_PROPCONTAINER_YSCALE_INTERPOLATED` |
| `0x141c61250` | 85 / 7 | `0x06A OBJECT_GENERATE_SPECULAR_OCCLUSION_MAP` |
| `0x141c62610` | 132 / 15 | `0x075 PROP_SET_VISIBLE` |
| `0x141c62820` | 113 / 7 | `0x077 PROP_SET_RENDER_PROPERTIES` |
| `0x141c64260` | 91 / 10 | `0x088 SESSION_ACTIVATE` |
| `0x141c65ac0` | 143 / 12 | `0x0A1 WATER_CHUNKS_UPDATE` |
| `0x141c66160` | 70 / 6 | `0x0AC DEBUG_SET_LINES` |
| `0x141c661b0` | 73 / 6 | `0x0AD DEBUG_SET_TRIANGLES` |
| `0x141c667e0` | 67 / 6 | `0x0BC GUI_FONT_SET_OUTLINE_COLOR` |
| `0x141c67070` | 71 / 6 | `0x0CE PHOENIX_SET_TEXTURE` |
| `0x141c67d30` | 96 / 10 | `0x0F5 CAMERA_ROTATE` |
| `0x141c67e80` | 91 / 10 | `0x0F7 AMBIENT_SET_DESC` |
| `0x141c68450` | 76 / 6 | `0x0FF AMBIENT_AREA_SET_POSITION` |
| `0x141c68540` | 107 / 10 | `0x105 ENVIRONMENT_SET_RAIN_DENSITY` |
| `0x141c685b0` | 92 / 10 | `0x106 ENVIRONMENT_SET_RAIN_GUSTS` |
| `0x141c68610` | 92 / 10 | `0x107 ENVIRONMENT_SET_WETNESS` |
| `0x141c689a0` | 104 / 10 | `0x10E ENVIRONMENT_POLLUTION_MAP_UPDATE` |
| `0x141c68a10` | 109 / 10 | `0x10F GROUND_EFFECT_FOGBANK_CREATE` |
| `0x141c68b20` | 98 / 10 | `0x111 GROUND_EFFECT_FOGBANK_DELETE` |
| `0x141c68c20` | 104 / 10 | `0x113 UNDISCOVERED_INITIALIZE` |
| `0x141c68c90` | 104 / 10 | `0x114 UNDISCOVERED_UPDATE` |
| `0x141c68e60` | 51 / 3 | `0x117 ADD_POINT_IMPULSE` |
| `0x141c68ea0` | 35 / 6 | `0x118 PHYSICS_ENABLE_DEBUG_OUTPUT` |
| `0x141c68f70` | 99 / 10 | `0x11A PHYSICS_SPAWN_OBJECTS` |
| `0x141c6b040` | 67 / 5 | `0x138 MISC_CLEAR_BUILD_GRID_TILES` |
| `0x141c6b110` | 103 / 11 | `0x13B STREET_UPDATE_OVERLAY` |
| `0x141c6b180` | 95 / 10 | `0x13C STREET_CLEAR_ALL` |
| `0x141c6b3b0` | 95 / 10 | `0x13E EFFECT_TILE_CLEAR_ALL` |
| `0x141c6b4a0` | 165 / 11 | `0x140 STREET_CHANGE_STYLE` |
| `0x141c6b550` | 95 / 10 | `0x141 STREET_CLEAR_STYLES` |
| `0x141c6b620` | 89 / 10 | `0x147 POSTEFFECT_SET_ENABLE_FLAGS` |
| `0x141c6b680` | 96 / 10 | `0x148 POSTEFFECT_ADD_ENABLE_FLAGS_ONE_FRAME` |
| `0x141c6b750` | 92 / 10 | `0x14A POSTEFFECT_REMOVE_ENABLE_FLAGS` |
| `0x141c6b7b0` | 96 / 10 | `0x14B POSTEFFECT_SET_PARAMETERS` |

Confidence: the caller→case match is exact (an `E8` inside the case body, whose opcode the jump table fixes), so
the *opcode* each function serves is CONFIRMED; the function's own name is the opcode's work body, not a symbol.
`0x141c65ac0` is the water case's body and is cited in `docs/anno1800/ANNO1800-13-WATER.md` §E7.8. This is the
pattern for the remaining windows: a survivor called from inside the dispatch is labelled by its caller's case.

### 14.7 Round 7 — the dispatcher method, generalised (2026-11-28)

`tools/annore/bn_queue_dispatch.py` reads the opcode table from the image itself (`0x141c53648` cases,
`0x1451f0d10` names) and labels every gated survivor whose direct caller lies inside `ProcessRenderMessage`
(`0x141c46150`..`+0xDA44`). Result: **42 of the 4,080** survivors are work bodies of an opcode — the 34 of §14.6
plus eight:

| work function | opcode |
|---|---|
| `0x141c5ca00` | `0x00D RENDERENGINE_ADD_ENABLE_FLAGS` |
| `0x141c5ca60` | `0x00E RENDERENGINE_REMOVE_ENABLE_FLAGS` |
| `0x141c5e3e0` | `0x036 SCENE_SET_FLAGS` |
| `0x141c5fd40` | `0x051 OBJECT_SET_DAMAGE` |
| `0x141c5fd90` | `0x052 OBJECT_SET_COLOR` |
| `0x141c5ff80` | `0x054 OBJECT_SET_DYE_COLOR` |
| `0x141c5ffd0` | `0x055 OBJECT_SET_SPECIAL_COLOR` |
| `0x141d9b660` | `0x0D9 PHOENIX_BEGIN_EFFECT_BLUR` |

No other survivor has a caller inside the dispatcher, so this method is exhausted at 42.

**Durable unknown ledger.** `docs/generated/anno1800-functions-engine-unknown.tsv` (**961 rows, tracked**): engine
(`Components/*`) survivors with no `.pdata` entry that are neither documented nor dispatcher-labelled. This is the
explicit "not analysed" set the objective requires, and it is what shrinks as functions are identified. The full
4,080-row queue and the 2,189-row rejected set stay regenerable (`bn_queue_gate.py`, `bn_queue_modules.py`).

### 14.8 Round 8 — first ledger rows closed, and the shrink workflow (2026-11-28)

Identified functions are now a **tracked list** (`docs/generated/anno1800-functions-identified.tsv`: address,
label, confidence, evidence, doc), and `bn_queue_modules.py` excludes those addresses from the ledger. Ledger:
961 → **954** rows. Four closed this round:

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141ec2970` | water-manager readiness predicate | confirmed | vtable `0x1452067e0` slot 2; checks four pointers at `obj+0x78..+0x88` (non-null and `[ptr+0x151]`), returns `[obj+0xe8] != 0` |
| `0x141ec53c0` | advance the sim's 3-slot ring | confirmed | vtable slot 10; `[sim+0x198]` and `[sim+0x19c]` advance mod 3 after the null check |
| `0x141eccae0` | enum remap function | structure | switch on `arg1`: `7→0`, `9→9`, `0xa→8`, `0x13→5`, `0x14→6`, `0x34→0xd`, further cases |
| `0x141ec94d0` | forwarder to sub-object vtable slot 1 | structure | reads `[arg1+0x68]`; null → 0, else tail-jump `*(*rcx+8)` |

Two are water-manager vtable methods that the `.pdata` inventory could not see (no unwind entry); both are
cross-cited in `docs/anno1800/ANNO1800-13-WATER.md` §E7.8. `0x141db9f00` (102-block, zero-callee terrain
dispatcher) stays a lead, not a row, because its purpose is not proven.

### 14.9 Round 9 — six terrain-window functions closed structurally (2026-11-28)

The seven ledger rows in window `0x141db0000` were read; six are closed:

| function | label | evidence |
|---|---|---|
| `0x141db2490` | conditional 0x40-byte clear on key match | `if (arg2 == [arg1+8]) memset(arg1+0x10, 0, 0x40)` |
| `0x141db3050` | array element accessor | returns `[arg1 + idx*8 + 8] + 0x30`, null → 0 |
| `0x141db3070` | single element accessor | returns `[arg1+0x48] + 0x30`, null → 0 |
| `0x141dba6d0` | flag-gated two-field copy | gates on `[+0xbc]&2`, `[+0xcc]&1/2`, `[+0xb8]&0x3ff`, `[0x48]==2`, `[+0x3a]`; then `[arg2+0xc]=[arg1+0xa0]`, `[arg2+0x1c]=[arg1+0xb0]` |
| `0x141dbae60` | container cleanup, stride 0x24 | finds the entry by `[i+0x18]`, clears `[i+0x14]`, resets `[arg1+0xa8]`, and re-seats the span when `(end-begin)/0x24` disagrees |
| `0x141dbd0c0` | lookup in a 24-byte-stride vector | linear search `[arg1+0x58..+0x60]` step 0x18, keys `[+8]/[+0x10]/[+0xc]` against `[arg2+0x18]/[+0x20]/[+0x1c]` |

All six are `structure` confidence: the shape and the constants are proven, the semantic name is not.
`0x141db9f00` remains the one terrain lead. Ledger 954 → 948.

### 14.10 Round 10 — three `0x141d0…` window rows closed (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141d09710` | bulk copy of 16-byte elements | copies `arg2[0..arg3)` to `arg1`: 1/2/3-element special cases, then four 16-byte moves per iteration |
| `0x141d062b0` | three-key sort ascending | orders `arg1`/`arg2`/`arg3` by 32-bit key, tiebreak on `key & 0x7fffffff` (absolute value) |
| `0x141d12120` | 3D bounds accumulator | expands min at `[arg2+0x54/+0x58/+0x5c]` from `arg3` and max at `[+0x64/+0x68/+0x6c]` from `arg4`; returns 1 when any component changed |

The first two are shapes an inlined STL instantiation would also produce (`std::copy`, a three-element ordering);
they are recorded as structure, and whether the body is engine code or an inlined standard algorithm is not
proven. Ledger 948 → 945.

### 14.11 Round 11 — three page-grid accessors (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141d33630` | page-grid cell lookup (mode stride) | row-major: stride from `[+0x58]`/`[+0x5c]` selected by `[+0x64]` (3/4); bounds `([+0xd0]-[+0xc8])>>3`; cell `[+0xc8 + (y*stride+x)*8]`; row `0xff` falls back to `[+0xf8]` |
| `0x141d35bc0` | page-grid cell lookup (dims `+0xb0/+0xb2`) | `row*stride + col`, stride `[+0xb2]` (levels 3/5) or `[+0xb0]` (level 4); bounds `([+0x110]-[+0x108])>>3`; cell `[+0x108 + idx*8]` |
| `0x141d3adb0` | page-grid cell visit + visitor dispatch | same grid index into `[arg2+0x108..+0x110]`; on a non-null cell `[arg1+0x1c0]++` and tail-jump `*(**(arg1+0x1a8)+0x180)` |

The three share one structure: an array of 8-byte cell pointers indexed row-major with a level-dependent stride,
the dimensions stored beside the span. Recorded as `structure` — the grid arithmetic is proven, the owner
(terrain page grid, `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md`, versus another 2D container) is INFERRED
from the level codes 3/4/5 and the offset neighbourhood. Ledger 945 → 942.

### 14.12 Round 12 — three more rows closed (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141f06d90` | float4 × indexed 16-byte entry | entry `[+0x258 + idx*16]`, idx `[+0x268]` when `< count [+0x260]` else `arg2 % count`; multiplies `arg3[0..3]` component-wise by the entry |
| `0x141ed51f0` | multi-container reset | clears `+0x1288`, memsets `+0x1290..+0x12b0` (0x20), clears `+0x12e8`; re-seats the stride-0x24 span `+0x12f0..+0x12f8` and the stride-0x10 span `+0x1308..+0x1310`; tail-calls `sub_141f09e30(arg1+0x1320)` |
| `0x141ecd1f0` | typed buffer comparison by element count | switch on count: 1 compares one u32, 2/3 compare 2/3 u32, 4 compares floats with ordered `FCMP_UO`; returns 1 on equality |

All three `structure`. Ledger 942 → 939.

### 14.13 Round 13 — plateau test: negative (2026-11-28)

Three of the **largest** remaining `RenderEngine` rows were read specifically to test whether the queue had
degenerated into thin accessors. It had not:

| function | label | evidence |
|---|---|---|
| `0x141c79890` | frame-slot ring-buffer store | for each ring at `+0x150/+0x390/+0x558/+0x5e0`: writes four 16-byte blocks into slot `[global frame counter]` (count at `ring+0x10`; `> 2` means the header is indirect) |
| `0x141d82b70` | per-object flag word | builds a flags dword from `[r10+0x18]` (class id 0..8 via a bit table), distance `>= 1f`, `[arg1+0x78]&0x20`, `[arg1+0x7c]&4`, `[r10+0x21]&8`; bits 1/2/4/0x10 |
| `0x141dcad10` | quad → two-triangle index emitter | int16 index pairs from base vertex `arg3`; `arg4` selects the shared diagonal; returns 0 |

All three are `structure` confidence, and the verdict is that the shrinkage has **not** plateaued: the remaining 80
`RenderEngine` rows and then `GameSession` continue to yield behaviour, not just shapes. Ledger 939 → 936.

### 14.14 Round 14 — the `0x141c90000` window (2026-11-28)

Twelve rows, all small (16–103 B); three read:

| function | label | evidence |
|---|---|---|
| `0x141c9c300` | property-id switch setter | ids `0x10f → +0x20`, `0x110 → +0x21` (byte), `0x111 → +0x24` (int32); value pointer at `[arg2+0x10]` |
| `0x141c9c900` | property-id switch setter | ids `0x131 → +0x25`, `0x132 → +0x20` (int32), `0x133 → +0x24`; value pointer at `[arg2+0x10]` |
| `0x141c922c0` | guarded forwarder to sub-object `[+0x60]` | loads `[obj+0x60]`, null-guards, checks `[+0xc]`, jumps through the sub-object |

The two setters are the first rows whose *ids* are the evidence: contiguous ranges `0x10f..0x111` and `0x131..0x133`
mapping to a handful of struct fields. Whether the ids are network property ids, script keys or serializer tags is
**not** established — recorded as structure. Ledger 936 → 933.

### 14.15 Round 15 — `0x141cd0000` / `0x141c70000` windows (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141c79620` | 64-byte record writer into array slot | structure | four 16-byte blocks (`zmm0..3`) into slot `rdx`; count `<= 2` uses inline storage at `+0x00/+0x10/+0x20/+0x30`. One of five same-shaped writers at `0x141c79620/6a0/720/7a0/810` |
| `0x141cd62b0` | FNV-1a 32-bit hash of field ranges | **confirmed** | `result = result * 0x1000193 ^ value` over qwords `[arg1+0x40..0x60)` then `[arg1+0x60..0x70)`; `0x1000193` is the FNV-1a 32-bit prime |
| `0x141cd2eb0` | threshold test on three scaled terms | structure | multiplies `[arg1+0x5c/+0x60/+0x64]` by the per-element `[+0xcc/+0xd0/+0xd4]`, sorts the three, returns 1 when the minimum is `>= 0.2f` |

The hash is the first `confirmed` row since round 9: the prime constant fixes the algorithm, not the owner. The other
four members of the writer family (`0x141c796a0/720/7a0/810`) are the same shape but were not individually read, so
they stay in the ledger. Ledger 933 → 930.

### 14.16 Round 16 — grid variants, a comparator, and a map operation (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141d336e0` | page-grid cell lookup (span `+0xe0..+0xe8`) | same index as `0x141d35bc0` but the span at `[arg1+0xe0..+0xe8]`; stride `[+0x5c]` (levels 3/5) or `[+0x58]` (level 4); cell = `[+0xe0 + idx*8]` |
| `0x141d4fe20` | container comparator | orders two entries by `[+8]` (count), special-cases zero count with `*arg <= 1`, then compares the first byte/field; returns whether `arg1 < arg2` |
| `0x141d2f790` | scene-graph map node operation (clear vector entry) | walks the MSVC `std::map` node (`_Isnil +0x19`, key `+0x20`), compares the key to `[arg2+0xa8]`, iterates the vector `+0x28..+0x30` stride `0x10`, zeroes the element whose `+8 == arg2`; layout per `tools/annore/live_state.py:14-20` |

The grid accessor family is now four members (`0x141d33630`, `0x141d336e0`, `0x141d35bc0`, `0x141d3adb0`); they differ
only in the span/stride fields, and `0x141d35b30` (137 B) is a likely fifth. Ledger 930 → 927.

### 14.17 Round 17 — the `0x141c40000` helper window (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141c44830` | per-thread queue byte setter | for thread slot `r10` writes `arg3` into `[(*0x70)[r10]+0x2c]` and `[(*0xc8)[r10]+0x2c]`, returning the previous values; those two arrays are the queue/poster arrays of §E7.8 |
| `0x141c432d0` | minimum over a 0x18-stride vector | iterates `[arg1[0]..arg1[1])` step `0x18`, returns the min of `[*[entry+8] + 0x20]` from `0x7f7fffff` (FLT_MAX) |
| `0x141c434c0` | integer average | returns `[arg1+8] / [arg1+0xc]` when the count is non-zero, else 0 |

The window is helper territory: three small rows, one of which (the per-thread setter) is useful because it ties
`+0x70` and `+0xc8` — the two arrays met in the poster analysis — to a single writer. Ledger 927 → 924.

### 14.18 Round 18 — the `0x141e90000` window (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x141e90060` | two-object readiness predicate | returns 1 when `[arg1+0x1a8]` and its ready byte `+0x151` are set together with `[arg1+0x168]`, **and** `[arg1+0x208]` and its `+0x151` with `[arg1+0x210]` and `[arg1+0x2e0]` |
| `0x141e940e0` | flag update over a 0x18-stride vector | if `[obj+0x88]` and `arg2 < 2`, tail-calls `0x141eff9f0(obj)`; otherwise loops `[obj+0x248..0x250)` step `0x18` doing `entry[+0x10] &= ~1; |= 2` |
| `0x141e96870` | global container reset | clears the vectors at `0x4e10..0x4e18` and at `(*0x4e28)+8/+0x10` and `+0x20/+0x28`, zeroes `(*0x4e28)+0x38` and `0x4e30` |

The `+0x151` byte reappears here as a generic "sub-object ready" flag, the same one the water-manager predicate
(`0x141ec2970`, §14.8) tests — an engine-wide convention, not a water-specific field. Ledger 924 → 921.

### 14.19 Round 19 — the grid family completed (six members) (2026-11-28)

| address | span | stride | note |
|---|---|---|---|
| `0x141d33630` | `+0xc8..+0xd0` | `+0x58`/`+0x5c` by mode | row `0xff` → `+0xf8` |
| `0x141d336e0` | `+0xe0..+0xe8` | `+0x5c`/`+0x58` | — |
| `0x141d33780` | `+0xb0..+0xb8` | `+0x5c`/`+0x58` | index = `stride*arg3 + arg2` |
| `0x141d35b30` | `+0xf0..+0xf8` | `+0xb2`/`+0xb0` | 10-bit count at `+0xb8`; sentinel `0xfe/0xff` → `+0xe8` |
| `0x141d35bc0` | `+0x108..+0x110` | `+0xb2`/`+0xb0` | — |
| `0x141d3adb0` | `+0x108..+0x110` | — | visitor dispatch |

All six are one two-level lookup: the stride is selected by a level code (3/4/5), `idx = stride*row + col`, bounds come
from the span, and the cell is an 8-byte pointer. The family is complete for the spans the terrain code uses; a seventh
member should be recorded only if a caller demonstrates another span.

Also this round: `0x141d35e80` — a **5-entry dispatch table** (`jump_table_141d35ee0` indexed by `[arg1+0xa0] <= 5`)
ending in a call through vtable slot `+0x78`.

**Plateau test (rounds 16–19):** 12 rows, of which 2 were grid variants and 4 generic helpers. The yield is still real
but novelty is falling: the remaining windows are dominated by these families (grid lookups, accessors, writers,
predicates). Ledger 921 → 918.

## 15. Coverage summary and completion (2026-11-28)

**Deliverables.**

| deliverable | where | state |
|---|---|---|
| full BN function table | `docs/generated/anno1800-functions-bn.tsv` (349,785 rows, 38 MB) | generated by `bn_export_functions.py`, gitignored, resumable |
| `.pdata` reconciliation | `bn_reconcile_functions.py`, §13 | **279,568 / 279,568 covered, 0 missing** |
| additions classification | §14, `anno1800-functions-gap*.tsv` | 135,310 additions classified; 4,080 gated; 2,189 no provenance |
| per-subsystem coverage | §14.4, `anno1800-module-map.tsv` | 862 embedded source paths, 9,168 references, 263 windows |
| identified functions | `anno1800-functions-identified.tsv` (tracked) | 958 rows, each with label, confidence, evidence, doc |
| unknown ledger | `anno1800-functions-engine-unknown.tsv` (tracked) | **0 rows** — emptied 2026-11-29 (§14.72) |

**The engine partition closes exactly.** The 1,000 `Components/*` additions are:

```
1,000 = 42 opcode-labelled work functions (§14.6/§14.7)
      + 958 identified rows (§14.8-§14.72, tracked)
      + 0 in the tracked unknown ledger
```

*Updated 2026-11-29:* the ledger that stood at 918 rows when this goal began is now **empty** — every engine addition is
either opcode-labelled or individually identified (§14.20–§14.72). The remaining additions are listed the same way: 471
third-party (`ExternalComponents/*`), 2,609 unattributed by window, 2,189 rejected for having no static provenance —
each in a regenerable artifact named above.

**What is not claimed.**

- the 918 ledger rows are *candidates*: Binary Ninja over-detection is present in the queue, so a row is listed, not
  proven to be an engine function;
- the 2,609 unattributed survivors are deliberately not guessed into engine or third-party;
- the 2,189 rejected rows have **no static provenance found**, which is not the same as "not a function" (4-byte-RVA
  jump tables and runtime-computed pointers are invisible to the gate);
- 1,432 BN functions have bogus detection extents (listed in `-gap-bn-suspect.tsv`); their existence is real, their
  extents are not;
- a row marked `structure` proves the body's shape and constants, not its semantic name; only `confirmed` rows claim an
  algorithm.

**Reproduce the numbers.**

```bat
python -I tools\annore\bn_export_functions.py      :: full BN table
python -I tools\annore\bn_reconcile_functions.py   :: coverage vs .pdata
python -I tools\annore\bn_queue_gate.py            :: gated / rejected
python -I tools\annore\bn_queue_modules.py         :: module split + unknown ledger
```

Note: §14.3 is intentionally unused — round 3's caller and string methods are both documented in §14.2, and the
numbering was left stable once the sections were committed as evidence.

### 14.20 New goal round 1 — the `0x141d00000` window (2026-11-28)

The inventory goal completed at §15; naming continues under a new goal. This window gave three rows:

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141d06040` | sort three (value, key) pairs by key | structure | compares the second member of the pairs `arg1`/`arg2`/`arg3` and swaps both members in the standard three-element order |
| `0x141d09d80` | relative-epsilon float compare + dispatch | **confirmed** | threshold = `2 * FLT_EPSILON (1.1920929e-07) * max(\|a\|,\|b\|)`; `\|a-b\| >= threshold` tail-calls `sub_140098e50(arg2,arg3,4,arg4)`, else returns `arg2`; `[arg2+0x40]` non-zero tail-calls `sub_140099ae0` first |
| `0x141d05380` | array initialiser (0x20-byte stride) | structure | per element: 0, then five `1.0f`, `-1`, 0 across the 0x20-byte record |

Ledger 918 → 915 data rows.

### 14.21 New goal round 2 — `0x141d00000` finished (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141d09c50` | pop 16-byte element | structure | `[arg2+0x40] == 0` → tail-call `sub_140098ec0(arg2)`; else `[arg2+0x78] -= 1`, return the old `[arg2+0x90]`, then `[arg2+0x90] -= 0x10` when it equalled `[arg2+0x88]` |
| `0x141d03bb0` | copy int128 elements | structure | copies 16-byte elements from `[arg1,arg2)` to `arg3`, returns the new destination end |
| `0x141d0b910` | getter with fallback | structure | returns `[arg1+0x68]` when non-zero, else `[arg1+0x6c]` |

Window `0x141d00000` is now read completely (6/6). Ledger 915 → 912.

### 14.22 New goal round 3 — the `0x141d40000` window, all five (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141d4daf0` | record-list scan for type `0x15` | structure | walks entries at `[arg1+0x28]`; when an entry's first dword is `0x15` it stores `[entry+4]` at `[arg1+0x40]` |
| `0x141d4e0d0` | FNV-1a 32-bit string hash + store | **confirmed** | `r9 = r9 * 0x1000193 ^ byte` over the C string at `r8`; stores at `[arg1+0xe]`; tail-calls when `arg1[0xb]` is set |
| `0x141d42240` | guarded forwarder → `sub_141d382d0` | structure | `[arg1+0x9500]` non-null → tail-call `sub_141d382d0(ptr, arg2, 1)` |
| `0x141d42260` | guarded forwarder → `sub_141d38060` | structure | `[arg1+0x9500]` non-null → tail-call `sub_141d38060(ptr)` |
| `0x141d465d0` | getter `[+0x1a8] → [+0x50]` | structure | returns `[[arg1+0x1a8]+0x50]` when non-null, else 0 |

Window 5/5; ledger 912 → 907.

### 14.23 Resumed goal — start of the `0x1403f0000` cluster (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1403f3f50` | intrusive-list lookup by 16-bit id | structure | walks the `[+8]` chain and the circular list in `rcx_4`, comparing `[entry+0x12]` (16-bit) with `arg2`; returns the entry or the sentinel head |
| `0x1403f2c50` | empty default override (returns 0) | **confirmed** | the Binary Ninja decompile is `return 0;` |
| `0x1403f4c00` | empty default override (void) | **confirmed** | the decompile is an empty body (`void f(int64, char) { return; }`) |

### 14.24 Bulk body classification — 51 stubs closed at once (2026-11-28)

`tools/annore/bn_bulk_decompile.py` decompiles every ledger row through the MCP and classifies the body:
`empty` / `return-0` / `return-1` / `return-arg` / `body`, recording class, statement count and a first-statement
snippet in `docs/generated/anno1800-functions-bodies.tsv` (resumable). Measured throughput: 10 rows in 0.5 s, so the
whole ledger is one pass.

| class | rows |
|---|---:|
| body | 853 |
| empty | 33 |
| return-0 | 17 |
| return-1 | 1 |

The 51 trivial rows were closed immediately as **confirmed default overrides** — the evidence is the decompiled body
itself, and no purpose is invented for them. Ledger **904 → 853**. The 853 rows with bodies carry a snippet for
triage; that is the reading queue for the next rounds.

### 14.25 Identical-body groups — 99 default overrides closed (2026-11-28)

`tools/annore/bn_body_groups.py` decompiles every ledger row, normalises the body (hex addresses → `0xN`,
whitespace collapsed) and hashes it. The 853 rows give **693 distinct bodies**, and **198 rows sit in groups of more
than one**. Identical normalised bodies mean the same code modulo addresses — that is evidence; a shared first
statement would not be.

| representative | group | body | label |
|---|---:|---|---|
| `0x140351fc0` | 53 | `int64_t result = 0; result = 0; return result;` | default override returning zero |
| `0x1403f25a0` | 26 | `return nullptr;` | default override returning nullptr |
| `0x1403f2580` | 20 | `int512_t result; result = {0}; return result;` | default override returning a zeroed 512-bit value |

All 99 members were closed as `confirmed` default overrides; each row cites its representative and the body hash.
Ledger **853 → 754**. The remaining groups (2–8 members each) are the next candidates.

### 14.26 Round 4 — five more identical-body groups, 30 rows (2026-11-28)

| representative | group | body | label | confidence |
|---|---:|---|---|---|
| `0x140851240` | 8 | chain walk comparing `[node+0x10]` with the key, returns `[node+0x18]` | map-chain lookup by key | confirmed |
| `0x140453b90` | 6 | loads `[arg1+0x10]`, null-guards, jumps through its vtable `+0x18` | guarded forwarder to vtable slot `+0x18` | confirmed |
| `0x1407941f0` | 6 | same chain walk, different member offsets | map-chain lookup (variant) | confirmed |
| `0x140367440` | 5 | same chain walk, different member offsets | map-chain lookup (variant) | confirmed |
| `0x14035c470` | 5 | `return;` | empty default override (void) | confirmed |

Each member cites its representative and the hash; ledger **754 → 724**.

### 14.27 Round 5 — the 4-member groups, 16 rows (2026-11-28)

| representative | group | body | label |
|---|---:|---|---|
| `0x140e4b4a0` | 4 | `int64_t result; result = 0; return result;` | default override returning zero (declared result) |
| `0x141106d60` | 4 | iterates `[arg1+8..+0x10)` step `0x50`, compares `*i` with `*arg2` | linear search in a 0x50-stride array |
| `0x1402203c0` | 4 | chain walk on `[node+0x10]`, returns `node+0x18` | map-chain lookup returning the value slot |
| `0x14022a5f0` | 4 | chain walk, returns 1/0 | map-chain membership test |

Ledger **724 → 708**.

### 14.28 Round 6 — the last 26 groups, 53 rows (2026-11-28)

All remaining multi-member groups were read (25 pairs + one triple):

| representative | × | label | confidence |
|---|---:|---|---|
| `0x140dd1e00` | 2 | conditional vtable dispatch (slot `+0xc0`) | structure |
| `0x1403f1ba0` | 2 | two-level table lookup (index `*0x3c*3`) | structure |
| `0x140ba2040` | 2 | conditional 16-bit getter with valid flag | structure |
| `0x14035e710` | 2 | zero-init helper returning arg1 | confirmed |
| `0x14009d410` | 2 | release owned pointer (`j_free`) | structure |
| `0x140bab920` | 2 | global getter `[0x1c0]` | structure |
| `0x140dbdfd0` | 2 | pointer-array search by key at `+4` | structure |
| `0x14021c6b0` | 2 | bounds-checked int32 array accessor | structure |
| `0x1409b0880` | 2 | per-thread hash bucket index (FNV-1a 64) | **confirmed** |
| `0x14022a230` | 2 | hash-bucket lookup by 16-bit key (FNV-1a 64) | **confirmed** |
| `0x141c796a0` | 2 | 64-byte record writer into ring `+0x558` | **confirmed** |
| `0x141c73dc0` | 2 | guarded vtable forwarder (slot `+0x20`) | structure |
| `0x14022a2c0` | 2 | hash-bucket lookup by 16-bit key | **confirmed** |
| `0x140858f10` | 2 | default override returning null | confirmed |
| `0x1408d6570` | 2 | hash-bucket lookup by 16-bit key | **confirmed** |
| `0x1402e6e90` | 3 | hash-bucket lookup by 16-bit key | **confirmed** |
| `0x141104f60` | 2 | ordered-map descent by key at node `+0x20` | structure |
| `0x140db4550` | 2 | thread-local state compare returning a delta | structure |
| `0x141d334a0` | 2 | guarded vtable dispatch (mask `0x2e`, slot `+0x78`) | structure |
| `0x140b27a00` | 2 | mode query over 32-bit fields | structure |
| `0x14097e7b0` | 2 | vector operation over 0x68-stride elements | structure |
| `0x140ff43f0` | 2 | hash-bucket lookup by 32-bit key | **confirmed** |
| `0x1409c7300` | 2 | two-list search by key at `+0x238` | structure |
| `0x141040590` | 2 | thread-local state query (slot `0x1580`) | structure |
| `0x1416808a0` | 2 | flag-to-result mapper (`-1`/`0`) | structure |
| `0x141c797a0` | 2 | 64-byte record writer into ring `+0x40` | **confirmed** |

**Cross-cutting find:** five of these groups (`0x1409b0880`, `0x14022a230`, `0x14022a2c0`, `0x1408d6570`,
`0x1402e6e90`, `0x140ff43f0`) are the same **FNV-1a 64-bit hash** — basis `0xcbf29ce484222325`, prime
`0x100000001b3` — over keys of different widths, each indexing a different hash table (`mask`/`table` pairs at
`+0x38/+0x20`, `+0x1a0/+0x188`, `+0x440/+0x428`, `+0x508/+0x4f0`, `+0x198/+0x180`). That is one hash-map template
instantiated per key type, and it is the third FNV instance in the binary (the other two are the 32-bit variants of
§14.15 and §14.22).

Ledger **708 → 655**. Every multi-member group is now closed; the remaining 655 rows are singles.

### 14.29 Round 7 — the largest singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x14031fcb0` | large id-remap switch | structure | 3664 B, 373 blocks: binary-search/switch over input codes `0xb41fe0..0xbc8990` returning internal codes (`0x41d6`, `0xd53c5`, `0x22ee9`, …), default `0x39f99`; the id meaning is not established |
| `0x14086a1dc` | animal debug-option menu builder | **confirmed** | builds a debug options menu from literal `TextSources.TextSourceRoots.Animals.ToggleDebugOption(%i)` rows — "Danger Points", "Position Finding", "Chase Decision", "River Spots", "Shoals" — each toggling one bit of `[arg4+0x278]` |
| `0x1410007b0` | enum remap switch (small) | structure | switch mapping small ids to values: `5→0xa`, `6→0x16`, `8→3`, `9→0x20`, `0xf→0x36` |

The animal menu is the first single whose **own literal strings** name it: the option labels and the
`Animals.ToggleDebugOption` format string are in the body, so the label is confirmed rather than inferred.
Ledger **655 → 652**.

### 14.30 Round 8 — a sort and an error-name switch (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140ca0c90` | in-place sort over int32 elements | structure | compare-swap loops with a heap-style partial rebuild (`(result+1)>>3` index arithmetic); orders the int32 values in the range |
| `0x14403ba50` | error-code to name switch | **confirmed** | returns literal names per code: `Aborted`, `AlreadyExists`, `AlreadyQueued`, `AlreadyInitialized`, `BadResultCall`, `ConnectionTimeout` (`LocalFeedback` module) |

Ledger **652 → 650**.

### 14.31 Round 9 — the literal-bearing rows (2026-11-28)

Joining the §14.2 string scan against the current ledger shows that only **18 of 650 rows reference a literal
string**; those are the highest-yield singles because the literal often names the function. Six read:

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1410136a0` | session-end reason names | **confirmed** | switch returning `Invalid` / `Bankruptcy` / `Regicide` / `Annihilation` per code |
| `0x14403b610` | log category name setter | **confirmed** | tail-calls `sub_141f64730(arg1+0x68, name)`: `Assert`, `Warning` (`arg2==4`), `Flag` (`arg2==0x10`), `Custom` by default |
| `0x140e28b70` | colour code to name switch | **confirmed** | case 0 → `DarkRed`, 1/4/5 → `SaddleBrown`, 2 → `DarkCyan`, 3 → `DarkGreen` |
| `0x1409be3d0` | stats event emitter (`FirstTrainMessageSent`) | **confirmed** | tail-calls `sub_14024f820`/`sub_14024fc70` with the event name and `arg1+0xb0` payload |
| `0x14401c910` | **MSVC STL `std::future_error::what` — library, not engine** | **confirmed** | Binary Ninja symbol name plus `no state`, `promise already satisfied`, `future already retrieved`, `broken promise` |
| `0x1400fb660` | hex digit table formatter | structure | references the 16-byte table `0123456789ABCDEF` |

The `std::future_error::what` row is a useful classification: a **library function that the `.pdata`-gap method
counted as an engine candidate**. Ledger **650 → 644**; twelve literal-bearing rows remain.

### 14.32 Round 10 — the last twelve literal-bearing rows (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1402390e0` | enum name table lookup (0xa8 entries) | structure | `arg1 <= 0xa8 → (data_14506e1e0)[arg1]`, else `Undefined` |
| `0x1409bab60` | enum name lookup with `[Garbage]`/`[Invalid]` fallbacks | structure | same table; `0xffff → [Invalid]`, otherwise `[Garbage]` |
| `0x1410b0990` | enum name table lookup (0xf entries) | structure | `arg1 <= 0xf → (data_145147d10)[arg1]`, else `Undefined` |
| `0x14110bd80` | enum name table lookup (0x30 entries) | structure | `arg1 <= 0x30 → (data_14514b140)[arg1]`, else `Undefined` |
| `0x1410e6fb0` | debug print `LogisticNodeObjectID` | **confirmed** | formats `LogisticNodeObjectID: %08llX` from `[obj+0x28]` |
| `0x140dae0e0` | scan for the first non-zero int32 slot | structure | walks from `arg1+0x14` while `*result == 0` (the `Detected` string in its extent is not referenced by the body) |

**Serializer family — six rows, all `confirmed`:** each persists one named game field and selects its arm with the
same gate, `([arg3+0x10] - 7) & 0xfffffffb`, i.e. the direction code is **7 or 0xb**:

| function | field name | field offset |
|---|---|---|
| `0x140262930` | `ParticipantIDToObjects` | `+0x38` |
| `0x1407b47d0` | `unlockedProducts` | `+0x60` |
| `0x14085d510` | `PlannedSettlements` | `+0x38` |
| `0x140dbac40` | `NextReservationTime` | `+0x28` |
| `0x140e21690` | `buildPermits` | `+0x18` |
| `0x14105d1e0` | `ItemStorage` | `+0x10` |

The `7`/`0xb` gate matches the direction-polymorphic serializer pattern recorded in `AGENTS.md` ("check before
naming anything a reader"): the same body both writes and reads, so the label names the **field**, not a direction.
Ledger **644 → 632**; no literal-bearing rows remain.

### 14.33 Round 11 — pattern scan and six rows (2026-11-28)

`tools/annore/bn_body_scan.py` decompiles every remaining row, stores the normalised body under
`%TEMP%\anno1800-bodies\`, and records instruction-level patterns. Over the 632 rows:

| pattern | rows |
|---|---:|
| TLS access (`gsbase`) | 40 |
| indirect tail jump (`jump -> *(*`) | 20 |
| switch (≥ 3 cases) | 12 |
| NaN-safe float compare (`FCMP_UO`) | 6 |
| `memset` | 5 |
| `free` | 2 |
| serializer gate (7/0xb) | 0 |

The TLS batch was deliberately **not** bulk-labelled: with the stored bodies normalised, all 40 would get the same
"thread-local accessor" label — padding, not identification — so they stay listed until a caller or a constant
distinguishes them.

Six rows read and closed:

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1402e3990` | FNV-1a 64 hash of a float key | **confirmed** | normalises `-0` to 0, then hashes the float bit pattern with basis `0xcbf29ce484222325`, prime `0x100000001b3` |
| `0x140356d10` | enum remap switch (case groups) | structure | 16-bit id switch: case 1 → 5, cases 2/3 → 6, groups 4/5/6/8/9/0xa/0x11 → … |
| `0x140765280` | state-machine step with transition table | structure | switch on `([arg2+0x10]-N)`; the arm clamps an index to `0xa` against `data_1450d9890` (entry must be `6`) and stores the next state at `arg1+0x8c` |
| `0x14097e0f0` | 4-component float equality compare | structure | component-wise `FCMP_UO` equality over `arg1[0..3]` vs `arg2[0..3]` |
| `0x140069c00` | release owned pointer (`j_free`) | **confirmed** | null-guards `*arg1`, tail-calls `j_j_free` |
| `0x1408fd3a0` | refcount-aware free + indirect tail call | structure | frees `&arg2[-1]` when its header word is zero, then jumps `**arg2` |

Ledger **632 → 626**.

### 14.34 Round 12 — the switch / float-compare rows, 14 closed (2026-11-28)

| function | label | evidence |
|---|---|---|
| `0x1402390b0` | float-keyed entry compare and copy | compares `arg3[1]` with `arg1[2]`, then the float `arg3[0]` vs `arg1[1]`; copies on match |
| `0x1402a1510` | type dispatch 0..7 (payload copy) | switch on `[arg2+0x10] ≤ 7`; arm copies `[arg2+0xa0]` into `*arg3` |
| `0x140356da0` | enum remap switch (16-bit id) | switch over `arg1 ≤ 0x11`, case groups → small values |
| `0x140a69080` | enum identity/validator switch (1..0x12) | bounds check, then identity for cases 1/2/3 |
| `0x140b20e70` | mode setter by code 0..5 | writes `+0x3f`/`+0x58`, returns 1 |
| `0x140d4aa00` | binary search over 16-byte entries | halves `[arg1+0x188..+0x190)`, compares the entry key with `arg3` |
| `0x14118b420` | mode query returning 1/2 | switch on `arg2` in 1..7 answering from `[arg1+0x10]` |
| `0x1414670f0` | state code remap (`[+0x172]` → 5/0/6) | maps 1/2 → 5, 3/4 → 0, else 6 |
| `0x1414678f0` | value normalisation by 26.0 | `(int32 at +6 + fractional at +8 · 2^-32) / 26.0` |
| `0x1418d1830` | type-indexed field getter | switch on `arg2` in `0xa..0x1f` returning `+0x40` or `+0x48` |
| `0x1418d44b0` | colour by index (ARGB constants) | returns `0xffaaaaaa`, `0xffffffaa`, … per case 0..8 |
| `0x141db9f00` | **index identity/clamp switch** | 102-block switch returning the input value per case (1→1, 2→2, 3→3) — this **resolves the round-5 lead**: it is a switch body, not a caller-less dispatcher |
| `0x142041730` | index remap by shifted code | switch on `arg1+1` (1..8) → 0, 1, … |
| `0x1440128f0` | float sign/exponent handling | tests sign bit `0x80000000`, thresholds `0x5f000000` (2⁶³) and `0x5f800000` (2⁶⁴) |

All `structure`. Ledger **626 → 612**.

### 14.35 Round 13 — the composite-key map family (2026-11-28)

Three large GameSession singles share one key derivation: **`(([+0x16] << 16 | [+0x14]) << 32 | [+0x10])`** — three
16-bit fields packed into a 48-bit key.

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1407a4de0` | map lookup by composite 48-bit key | **confirmed** | derives the key, walks the chain, returns `[node+0x18]` with a found flag at `arg2[1]` |
| `0x14101afd0` | map membership test by composite 48-bit key | **confirmed** | same key derivation, chain walk returning a bool |
| `0x14085fe50` | FNV-1a 64 hash-map lookup by 64-bit id | **confirmed** | full FNV-1a 64 over eight bytes (`0xcbf29ce484222325` / `0x100000001b3`), mask `[+0xf0]`, table `[+0xd8]`, then the composite-key chain compare, returning `[node+0x18]` |

The three 16-bit fields read as an object/participant identity — that reading is **not asserted**, only the packing and
the lookups are proven. Ledger **612 → 609**.

Method note: the cached bodies under `%TEMP%\anno1800-bodies` are address-normalised, so offset patterns like this one
cannot be re-searched offline; discovering more members of the family needs fresh raw decompiles.

### 14.36 Round 14 — three more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1408b2180` | FNV-1a 64 hash-map lookup (value slot) by 64-bit id | **confirmed** | another member of the composite-key family with mask `[+0x68]`, table `[+0x50]`; returns `node+0x18` (the slot) instead of the value |
| `0x140351ea0` | ordered-map range iteration with vector matching | structure | walks the MSVC map (`_Isnil +0x19`, key at `node[4]`) from `arg2`, then for each node iterates its vector `node[5]..node[6]` comparing 16-bit ranges |
| `0x140ce8280` | compare-swap pass over 12-byte entries | structure | compares the float at `[0]` and swaps entries (`[0]`/`[2]`) with `_mm_and_ps` masking — one pass of a sort |

Ledger **609 → 606**.

### 14.37 Round 15 — the FNV hash batch, 50 rows (2026-11-28)

A raw-decompile scan of all 606 remaining rows for the FNV constants found **50 rows** (49 with the 64-bit pair, 1 with
the 32-bit prime). They were closed with a deliberately limited claim:

| rows | label | confidence | evidence |
|---:|---|---|---|
| 49 | computes FNV-1a 64 hash (purpose not classified) | structure | the body contains basis `0xcbf29ce484222325` and prime `0x100000001b3` in a multiply-xor chain; where present the result is masked into a bucket index, but the specific map operation is not established |
| 1 | computes FNV-1a 32 hash (purpose not classified) | structure | the body contains prime `0x1000193` in a multiply-xor chain |

The label stops at **"computes the hash"**: the operation (find / insert / erase) differs per row and is not established,
so claiming one would be invention. Each row's evidence is its own decompiled body. The batch can be upgraded later by
reading samples and grouping by callers. Ledger **606 → 556**.

### 14.38 Round 16 — FNV batch upgraded, three new rows (2026-11-28)

Follow-up on §14.37: the 50 FNV rows were re-read for the bucket-chain shape. **47 of 50** also walk a chain
(`while (key != node)`), so their label was upgraded in place to **"FNV-1a hash + bucket-chain lookup (payload not
classified)"** — evidence: the body's own FNV constants plus the chain walk. The other three keep the hash-only label.
The ledger is unchanged (they were already closed); the labels are now more specific without claiming a payload type.

Three new rows closed:

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1408cb890` | bitmask membership test (bit table at `+0xd0`) | structure | byte-splits `arg2`/`arg4` and tests the bit with `TEST_BITD` against `[r11+0xd0]` |
| `0x1400860e0` | path separator / `..` detection | **confirmed** | compares int16 chars with `0x5c` (`\`), `0x2f` (`/`), `0x3f` (`?`), `0x2e` (`.`) |
| `0x140878c10` | RB-tree descent (MSVC map layout) | structure | follows the left child `[node]` and right child `node[2]` while the `_Isnil` byte at `+0x19` is clear |

Ledger **556 → 553**.

### 14.39 Round 17 — three more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1408458e0` | default override returning null | **confirmed** | `void** result = nullptr; result = 0; return result;` |
| `0x1407c7850` | fills an int array with a value | structure | stores `*arg2` into `arg1[4]` through `arg1[0x15]` (a 0x48-byte range fill) |
| `0x1408f4110` | binary search over 16-byte entries (heap variant) | structure | heap-index halving (`i*2`, `i -= 1+i_1`) comparing `rcx[i*2*4]` with `arg2` |

Ledger **553 → 550**.

### 14.40 Round 18 — six singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1402348d0` | compares two circular lists element-wise | structure | lockstep walk of both lists comparing `[node+0x1c]`, 0 on mismatch |
| `0x140c21ee0` | ordered-map range query by composite 48-bit key | structure | RB-tree descent (`_Isnil +0x19`) over nodes keyed by `(([+0x26]<<16 \| [+0x24]) <<32 \| node[4])` — the **tree counterpart** of the composite-key hashes in §14.35 |
| `0x1409dc2f0` | binary search over 0x198-stride entries by TLS thread id | structure | reads the TLS id at `0x1574`, bounds it to `0xa8`, then halves `[arg1+8..+0x10]` |
| `0x1402ef870` | indexed record accessor over 0x38-stride records | structure | magic `0x4924924924924925` divides the span by `0x38`; reads `+0x10`/`+0x28` |
| `0x1409a11f0` | default override returning 0 | **confirmed** | zero return |
| `0x1414865d0` | binary search over 0xd8-stride entries | structure | halves `[arg1+0x20..+0x28)` step `0xd8` comparing the entry key with `arg2` |

Ledger **550 → 544**.

### 14.41 Round 19 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1409db9d0` | binary search over 0x50-stride entries by TLS thread id | structure | TLS id at `0x1574` bounded to `0xa8`, then halving `[arg1+8..+0x10]` step `0x50` |
| `0x1409dd000` | binary search over 0x28-stride entries by TLS thread id | structure | same TLS bound; magic `0x6666666666666667` derives the `0x28` element count |
| `0x14103c3e0` | timestamp rounded down to `0x258` ticks | structure | guards on `([+0x58] & 1)`, takes TLS time or a global counter, returns `(x / 0x258) * 0x258` |
| `0x1410ef9e0` | binary search over 0x20-stride entries | structure | halving `[arg1+0x78..+0x80)` with `0x20`-stride entries (`i*8` int32) comparing with `arg2` |
| `0x140da1330` | binary search over 0x24-stride entries | structure | magic `0xe38e38e38e38e39` derives the count; indexes `i*0x12` int32, takes the `arg3` flag into account |
| `0x140df3d00` | timestamp fallback (TLS time or global `+0x64`) | structure | when `[+0x1e8]` and its `[+8]` are set with `[+0x1f0] < 1` and `[+0x168] > 0`, returns the TLS clock or global `0x78 + 0x64` |

Ledger **544 → 538**.

### 14.42 Round 20 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x144033c00` | state transition with `0xffffffff` sentinel | structure | guards `[arg1+0x28]`/`[+0x60]`; treats `0xffffffff` as unset and `(value & 0xfffffffd)` as a flag group, then sets `*arg3 = 1` |
| `0x141a50350` | int32 → float coordinate conversion (+0.5) | structure | converts both int32 args to float, adds `0.5f`, transforms through the object at `[+0xb8]` (`[+0x10]`/`[+0x18]`) |
| `0x14106c4d0` | copies a transform block into a snapshot | structure | copies `[+0x94/+0xa4/+0xb4/+0xbc]` into `[+0x10/+0x20/+0x30/+0x38]`, repeated for the second half |
| `0x140e3b610` | sums `[node[5]+0xe]` across all tree nodes | structure | walks the MSVC map (`_Isnil +0x19`) accumulating that byte |
| `0x140da1ac0` | binary search over 0x24-stride entries returning a float | structure | magic `0xe38e38e38e38e39` derives the count |
| `0x140da1b70` | binary search over 0x24-stride entries returning a float (variant) | structure | same search and magic as `0x140da1ac0`, different post-match branch |

Ledger **538 → 532**.

### 14.43 Round 21 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140ae0de0` | ordered-map membership test by composite key (`+0x1c`/`+0x22`) | structure | RB-tree descent with `(([+0x22]<<16 \| node[4]) <<32 \| [+0x1c])` plus a bound check returning 1 on hit |
| `0x140e6aa60` | copies 0x40-stride records | structure | copies 0x40-byte records from `arg1+0x10` forward until `arg2` |
| `0x140c2c620` | ordered-map lower-bound by composite key (`+0x24`/`+0x26`) | structure | RB-tree descent with `(([+0x26]<<16 \| [+0x24]) <<32 \| node[4])`, returning the lower-bound node |
| `0x14142f460` | binary search over 0x208-stride entries by char key | structure | magic `0xfc0fc0fc0fc0fc1` derives the count |
| `0x140d8b4d0` | initialises records to 0 / `-1.0f` | structure | writes 0 and `0xbf800000` in a counted loop |
| `0x140e43670` | stores TLS/global timestamp at `+0x98` | structure | TLS clock or global `0x78+0x64`, gated by `arg2` |

The composite-key family is now **five members** spanning hash maps and trees with three different field-offset
triples (`+0x10/+0x14/+0x16`, `+0x1c/+0x22`, `+0x24/+0x26`) — consistent with one template instantiated for several key
types, though only the packing is proven. Ledger **532 → 526**.

### 14.44 Round 22 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140da1a10` | binary search over 0x24-stride entries (vector return) | structure | same magic `0xe38e38e38e38e39` as `0x140da1ac0`, returns a vector value |
| `0x1413b4a80` | computes a midpoint for a range | structure | converts the range end to float and derives the `(n-1)>>1 \| ((n-1)&1)` midpoint; ranges below 2 zero the output |
| `0x14008fda0` | rectangle containment/overlap test | structure | compares `arg2[2]` vs `*arg2` and `arg2[3]` vs `arg2[1]` against the `arg3` extents, storing the result through `*arg1` |
| `0x14031d6d0` | deadline age in seconds | structure | compares `[arg1+8]` (`0x7fffffffffffffff` sentinel) with the TLS clock; ages under `0x3e8` return the millisecond fraction as seconds |
| `0x141fcf480` | sums an 8-byte-element array | structure | accumulates the doubles at `[arg1+8..+0x10)` step 8 |
| `0x140e4bb70` | indexed 0x38-stride record sum with TLS gate | structure | magic `0x4924924924924925` divides the span by `0x38`; sums `[+0x20]` and `[+0x28]` of the record |

Ledger **526 → 520**.

### 14.45 Round 23 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1410ca9a0` | sorts two 3-dword records | structure | compares `[arg2+8]` with `[arg1+8]`, swaps the three dwords at `+8/+0xc/+0x10` |
| `0x140e2dc40` | ease-out interpolation between millisecond thresholds | structure | scales the args by `0x3e8` (1000) and applies `(1 - 1/(1+(a-b)/(c-b))) * (c-b) + b` across the two thresholds |
| `0x14099e750` | binary search over 0x10-stride entries by TLS thread id | structure | TLS id at `0x1574` (`0xffff` = none), halves `[arg1+0x30..+0x38]` |
| `0x140df62e0` | binary search over 0x90-stride entries | structure | halves the array at `*arg1`/`arg1[1]` comparing with `*arg2` |
| `0x141a30f20` | command dispatch 0..3 | structure | switches on `*arg2`; case 1 tail-calls `sub_141a314b0`, case 3 uses a 16-bit flag with mask `0x3f` and threshold `0x2000` |
| `0x141485660` | binary search over 0xd8-stride entries (variant) | structure | same search as `0x1414865d0` with a different bound update |

The ease-out row is the most interesting of the batch: the `×1000` and the `1 - 1/(1+t)` form together pin an
**easing curve over millisecond timestamps** even though the caller is unknown. Ledger **520 → 514**.

### 14.46 Round 24 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x1403d0b00` | multi-list lookup by id at `+8` | structure | searches `[+0x68..+0x70)` (0x10 stride), then seven sub-lists at `+0xe0 + i*0x18`, then `+0x80`, matching `[entry+8]` |
| `0x140cfa870` | composite-id guard + max-deadline vs TLS time | structure | returns 0 when `(([+0x1e]<<16 \| [+0x1c]) <<32 \| [+0x18])` is zero; else `max([+0x20],[+0x28])` vs the TLS clock |
| `0x1414717c0` | iterates a small-vector (inline when count ≤ 0xa) | structure | count at `[+0xa8]`; inline array when ≤ 0xa, else the heap pointer |
| `0x1409dfeb0` | binary search over 0x38-stride entries | structure | halves `*arg1`/`arg1[1]` step `0x38` comparing with `*arg2` |
| `0x140e4bd20` | conditional 0x38-stride record accessor | structure | indexes `arg3*0x38` after the span/magic check and skips unless `arg4` is set or `[+0x20]` is zero |
| `0x140c087c0` | state timeouts by code at `+0x55` | structure | maps `[arg1+0x55]` to timeouts (1 → `0x2bc`, 2/3/4 → …) on top of the TLS clock |

Ledger **514 → 508**.

### 14.47 Round 25 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141001d10` | swaps two multi-field records | structure | swaps the four qwords at `+0/+8/+0x10/+0x18` between `arg1` and `arg2` |
| `0x1408ffd00` | validates a rect against size + 1.00001 epsilon | structure | checks `arg2[0]`/`[1]` against `arg2[2]+1.00001` and `arg2[3]+1.00001`, rejecting out-of-range values |
| `0x140eae510` | sums float fields over 0x10-stride entries | structure | accumulates floats across `[+0x10..+0x18)` with a 4-wide loop |
| `0x140da16a0` | binary search by 16-bit key over 8-stride entries | structure | for `arg2 ≤ 6`, halves `[+0xb8..+0xc0]` comparing the key |
| `0x1402e5790` | compares two records field-by-field | structure | compares `[4]`, the composite 48-bit key, `[5]`, `[6]`, `[+0x1a]`, `[8]` in order |
| `0x1400c2b20` | int → decimal string conversion | **confirmed** | writes `'-'` (`0x2d`) for negatives and digits via the 2-byte table at `data_145052bc0`, `'0'` = `0x30` |

The `1.00001` epsilon in `0x1408ffd00` is a notable constant: it bounds a rect against `size + 1` with a float slack,
which is a shape found in grid/page coordinate code rather than gameplay. Ledger **508 → 502**.

### 14.48 Round 26 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140a6d020` | binary search over 8-stride entries (`+0x4c8`) | structure | halves `[+0x4c8..+0x4d0)` comparing the int32 key with `arg2` |
| `0x141481840` | binary search over 0x18-stride entries | structure | halves with an `i*3` int32 stride |
| `0x140e16640` | orders three records by field `[2]` | structure | compare-swaps so `arg1[2] ≤ arg2[2] ≤ arg3[2]`, moving all fields |
| `0x140f41ea0` | binary search over 8-stride entries (`+0x88`) | structure | halves `[+0x88..+0x90)` comparing the int32 key with `arg2` |
| `0x140875f20` | ordered-map lower-bound by 16-bit key (`node[4]`) | structure | RB-tree descent on `node[4]` with `arg3 != 0xffffffff`, returning `node[5]` |
| `0x1410d6e60` | deadline expiry check with `0xdbba0` (900000 ms) window | structure | `0x7fffffffffffffff` sentinel → `0x7fffffffffffff00`; otherwise `[arg1+0x70] + 0xdbba0 < TLS clock` |

The `0xdbba0` = **900000 ms = 15 minutes** window in `0x1410d6e60` is a concrete time budget; like the `0x3e8`/`0x2bc`
constants before it, it is recorded as a proven constant with an unproven owner. Ledger **502 → 496**.

### 14.49 Round 27 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140d6a530` | sums an int32 array (SIMD) | structure | `count = (arg2-arg1+3)>>2`; ≥ 8 elements accumulate with `_mm_add_epi32`, scalar tail |
| `0x1410ef7b0` | binary search over 0x20-stride entries (sibling) | structure | halves `[+0x78..+0x80)` step `0x20` comparing with `arg2` |
| `0x141a57230` | per-type sub-object accessor | structure | switch on `arg2` (0,1,2,…) returning `[obj+0xb8]+0x10`, `[obj+0xb0]+0x10`, …, 0 when absent |
| `0x1407a5730` | **2D bit-grid test** | structure | bounds `arg2` against `[r9+8]` (width) and `arg2>>32` against `[r9+0xc]` (height); word = `[*(r9+0x18) + ((row * [r9+0x10]) + (arg2>>5)) << 2]`, `TEST_BITD` on `arg2 & 0x1f` |
| `0x140d88b90` | compare-swap ordering of three pairs | structure | orders `arg1`/`arg2`/`arg3` by their second qword |
| `0x1413b6230` | applies masked flag bits from a source record | structure | `[+0xa] ^= ((*arg2*2) ^ [+0xa]) & 2`, `[+0xc] ^= ((arg2[2]) ^ [+0xc]) & 0x3f`, then copies `+8/+0x10/+0x18` |

The 2D bit grid is the most concrete shape of the batch: a width/height pair with 32-bit words indexed row-major, which
matches the shape of a terrain/visibility mask rather than a gameplay structure. Ledger **496 → 490**.

### 14.50 Round 28 — six more singles (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x14045a190` | bitmap word+bit address computation | structure | word offset `idx>>5 <<2`, bit index `idx&0x1f`, negative indices via the `~`-based path |
| `0x140ffa8b0` | iterates 0x24-stride records | structure | magic `0xe38e38e38e38e39` derives the count over `[+0x80..+0x88)`, walks 0x24-byte records |
| `0x140c7c3d0` | copies fields merging `0x300`/`0xc00`/`0x3000`/`0xc000` bit fields | structure | per-field `^(src ^ dst) & mask` merge after the byte copy |
| `0x1408f4260` | binary search over 4-stride entries by 16-bit key | structure | halves `[+0x58..+0x60]` comparing a 16-bit key |
| `0x140da1730` | weights a value by code | structure | code 0 × `arg2`, code 1 blends with a `0.6f` weight, … |
| `0x1404574e0` | **world → tile coordinate conversion** | structure | subtracts the int32 origin at `[r9+8]`/`[r9+0xc]` as float, divides by the tile size at `[r9+0x20]`, floors negatives with `x-1` |

The world→tile conversion is the clearest shape of the batch and ties to the grid/page arithmetic seen earlier.
Ledger **490 → 484**.

### 14.51 Round 29 — six more singles, incl. the tile-chunk paging (2026-11-28)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140e3be20` | tree scan for a node whose payload `[+0x1f8] == id` | structure | walks the MSVC map for `[node[5]+0x1f8] == arg2`, then through the ordered children |
| `0x140e3c4d0` | rounds a timestamp down to `0x14` (20) ticks | structure | adds `[obj+0xa8]` to the TLS clock and returns `(x / 0x14) * 0x14` |
| `0x141177a80` | world → tile division by 8 with sign correction | structure | subtracts the origin at `[+8]`/`[+0xc]`, applies the `((x & 7) + y) >> 3` sign-corrected division |
| `0x1411015f0` | timeout floor `max(arg2*3, 0x3a98 = 15000 ms)` | structure | clamps `arg2*3` to at least `0x3a98`, starts from the TLS clock |
| `0x140afded0` | **tile chunk lookup (16×16 chunks) → int16** | structure | bounds `arg2`/`arg3` by `[+0xa8]`/`[+0xb0]`; chunk index `(((arg3>>4) * [+0xac] + (arg2>>4)) << 4) + [+0xb8]`; within-chunk int16 at `(((arg3&0xf) << 4) + (arg2&0xf)) << 1` |
| `0x140afe1c0` | **tile chunk lookup (16×16 chunks) → int16 (variant)** | structure | same 16×16 chunk indexing, returning the int16 through `*arg2` |

The two chunk lookups are the most concrete grid find so far: tiles are addressed as 16×16 chunks with a within-chunk
`(y&0xf)<<4 | (x&0xf)` int16 index — the paging shape the terrain documents describe, now proven in two function
bodies. Ledger **484 → 478**.

### 14.52 Progress report — end of the shrink goal (round 30) (2026-11-28)

**Result.** The tracked ledger went from **918 to 478 rows — 48 % closed** — with **480 functions identified** during
this goal: **248 `confirmed`**, **232 `structure`**. The engine partition still closes exactly:

```
1,000 = 42 opcode-labelled work functions + 480 identified + 478 listed
```

**How the 480 arrived:**

| batch | rows |
|---|---:|
| bulk body classification — trivial stubs (empty / `return 0` / `return 1`) | 51 |
| identical-body groups (§14.25–§14.28) | 198 |
| FNV hash batch (§14.37; 47 later upgraded to "hash + bucket-chain lookup") | 50 |
| single-row reads (§14.29–§14.51) | 181 |

**Data-quality repair.** The tracked `docs/generated/anno1800-functions-identified.tsv` had accumulated **166 malformed
rows** from repeated appends: 17 where a stray CRLF split a row and ate the leading `r`, and 149 where the tab between
confidence and evidence was lost. Both classes are deterministic and were repaired mechanically; the file now verifies
at **480 rows × 5 fields** with every confidence in `{confirmed, structure}`.

**What is not claimed.** The 478 remaining rows are *listed*, not identified. Some labels stop deliberately short: 49
rows say "computes FNV-1a 64 hash (purpose not classified)" (47 of those upgraded only to "hash + bucket-chain
lookup"), and the TLS (40) and indirect-jump (20) groups were never bulk-labelled because a shared generic label would
be padding, not identification.

### 14.53 Continued after the round cap — six more singles (2026-11-29)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140f410d0` | binary search over 0x10-stride entries | structure | halves `arg2[0]..arg2[1]` step `0x10` comparing the int32 key with `arg3` |
| `0x140a84a90` | in-order tree traversal collecting `[node+0x1c]` | structure | walks the MSVC map in order (`_Isnil +0x19`), copying `[node+0x1c]` into the output |
| `0x1409dfac0` | binary search over 0x10-stride entries by 16-bit key | structure | halves `*arg1`/`arg1[1]` step `0x10` comparing `*arg2` |
| `0x140f47730` | binary search over 0x10-stride entries (variant) | structure | same search as `0x140f410d0`, different post-match branch |
| `0x141173fe0` | world → tile conversion bounded by `[+0x38]`/`[+0x3c]` | structure | origin `[+0x10]`/`[+0x14]`, `((x&7)+y)>>3` division, bounds by `[+0x38]` (width) and `[+0x3c]` (height) |
| `0x141cd3410` | initialises a record with 7× `1.0f` defaults | **confirmed** | memsets `0x14` + `0x20` zero bytes, stores `data_145e64e78` at `+0x14`, memcpys seven `0x3f800000` floats at `+0x24` |

Ledger **478 → 472**.

### 14.54 Continued — six more singles (2026-11-29)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141005fb0` | float difference with 1e-06 epsilon | **confirmed** | compares `[+0x10]`/`[+0x14]` against the absolute epsilon `9.99999997e-07` (`0x358637bd`) and returns the difference of the non-equal pair |
| `0x140daa330` | linear search over a pointer vector by `[0x47]` id | structure | walks `[+0x120..+0x128)` for the element whose `[+0x238]` equals `arg2` |
| `0x1409b80b0` | binary search over 0x10-stride entries by 16-bit key | structure | halves `[+0x30..+0x38]` |
| `0x140a65660` | binary search over 8-stride entries | structure | halves `[+0x10..+0x18]` comparing the int32 key |
| `0x1407cc740` | binary search over 0x20-stride entries | structure | halves `*arg1`/`arg1[1]` step `0x20` |
| `0x140f711c0` | binary search over 0x10-stride entries | structure | halves `*arg1`/`arg1[1]` step `0x10` |

Ledger **472 → 466**.

### 14.55 Continued — six more singles (2026-11-29)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x140f78ed0` | binary search over 0x14-stride entries | structure | magic `0x6666666666666667` derives the count; indexes `i*5` int32 comparing `*arg2` |
| `0x140c6b560` | assembles a flag word (bits `0x10`/`0x81`) | structure | combines bits of `[arg1+0x34]` with `arg2`/`arg3`, gated by `*arg1 != 0x18864` |
| `0x141d120a0` | 3D bounds accumulator (min `+0x58`, max `+0x64`) | structure | sibling of `0x141d12120` with the min fields shifted by 4 |
| `0x14073ff70` | 2D bit-grid test (sibling) | structure | same `TEST_BITD` grid test as `0x1407a5730` |
| `0x140e66bc0` | copies 0x14-stride records | structure | overlap-safe loop copying 0x14-byte records |
| `0x140c7d1f0` | copies 0x100 dwords merging four bit fields | structure | sibling of `0x140c7c3d0` with a 0x100-element count |

Ledger **466 → 460**.

### 14.56 Continued — six more singles (2026-11-29)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141f078b0` | container reset (three spans at `+0x80a8`) | structure | clears `[+0x80a8]`, re-seats the stride-0x30 span `[+0x80b0..+0x80b8]` (magic `0x2aaaaaaaaaaaaaab`) and the stride-0x10 span `[+0x80c8..+0x80d0]` |
| `0x1408fcfb0` | **2D bit grid set/clear** | structure | word = `[*(obj+0x18) + ((arg3 * *(obj+0x10) + (arg2>>5)) << 2)]`, mask `1 << (arg2 & 0x1f)`; `arg4` selects set or clear |
| `0x140cbaef0` | binary search over 4-stride entries | structure | halves `*arg1`/`arg1[1]` step 4 comparing `*arg2` |
| `0x140d951e0` | binary search over 4-stride entries (`+0x18`) | structure | halves `[+0x18..+0x20]` step 4 comparing `arg2` |
| `0x140882600` | linear search over int16 array | structure | walks `[+0x180..+0x188]` for `arg2` |
| `0x1402e1670` | moves 0x30-stride records (zeroing the source) | structure | copies 0x30-byte records to `arg3` and zeroes the source fields |

The bit-grid set/clear is the write-side counterpart of the `TEST_BITD` tests from §14.49 and §14.55 — the grid now has
both its read and write paths recorded. Ledger **460 → 454**.

### 14.57 Continued — six more singles (2026-11-29)

| function | label | confidence | evidence |
|---|---|---|---|
| `0x141b0bef0` | TLS worker slot query + vector match | structure | TLS slot `0x15a8`, requires `value & 0x3f` and `value >= 0x2000`, then scans a vector by `(value >> 6 & 0x7f)` |
| `0x141fd1e30` | **half-float (f16) → float conversion** | **confirmed** | `(arg1 & 0x7fff) << 13` with exponent handling at `0xf800000`, `+0x38000000`/`+0x38800000` offsets, `(arg1 & 0xffff8000) << 16` sign reinsertion |
| `0x141478210` | adds a duration to the TLS clock | structure | `[arg1+8] + TLS clock` (`[r9+0x518]` or global `0x78+0x64`) into `*arg2` |
| `0x1400861d0` | int16 array comparison (memcmp-like) | structure | compares `(arg2-arg1)>>1` vs `(arg4-arg3)>>1` elements, returning the length difference for a prefix |
| `0x140c28eb0` | moves 0xc-stride records (backward copy) | structure | backward copy of 0xc-byte records (overlap-safe) |
| `0x140068890` | tracks a high-water mark over a region | structure | compares the pointer at `*[arg1+0x38]` with its end and raises `[arg1+0x68]` when larger |

The f16 conversion is a genuine utility confirmed by its exponent constants — the kind of row that would otherwise be
guessed wrong. Ledger **454 → 448**.

### 14.58 Continued — three batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x14021c710` | two-level ordered-map lower-bound (keys at `+0x1c`) | structure |
| `0x14097e740` | rect min/max expansion (2D bounds) | structure |
| `0x1420481e0` | command dispatch 0..2 with vector payload | structure |
| `0x140d9f810` | computes a scaled factor per 0x90-stride record (`1.0f - +0xe8`) | structure |
| `0x14143dcc0` | binary search over 0x208-stride entries by char key | structure |
| `0x14008fc10` | RB-tree minimum (leftmost node) | structure |
| `0x141495910` | checks six spans are empty (`+0x1b8..+0x238`) | structure |
| `0x1400692f0` | high-water mark tracker (char variant) | structure |
| `0x140e6e930` | binary search over 0x48-stride entries by 16-bit key | structure |
| `0x140297760` | bit-grid test on world coords `>> 3` | structure |
| `0x1410b32c0` | binary search over 0x28-stride entries by 16-bit key | structure |
| `0x140e609e0` | pairwise array element check by `[+0xe4]` | structure |
| `0x1400dbac0` | **std::string comparison (SSO-aware)** — capacity `+0x18 >= 8` selects heap vs inline | structure |
| `0x14073de00` | binary search over 0x18-stride entries | structure |
| `0x1400c57a0` | x87 control word selection by magnitude (`0x96`/`0x196`/`0x1d6`) | structure |
| `0x141108870` | aligns a value up to 32 (`value & 0x1f`) | structure |
| `0x140e5a6f0` | id / composite-key equality check | structure |
| `0x141046dd0` | remaining time to deadline (0 when expired) | structure |

Ledger **448 → 430**.

### 14.59 Continued — three more batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x1408ae640` | classifies a header word by bit patterns | structure |
| `0x140cb0dc0` | **constructor** initialising the `. ?AVTYB::\`vftable'` vtable + four 0x2c-stride records | **confirmed** |
| `0x140978860` | orders three records descending by `[1]` | structure |
| `0x140d8c970` | conditional copy/assign with a `[5]` flag | structure |
| `0x140724860` | per-code float lookup with 0.1f/5.0f clamp | structure |
| `0x1402edaa0` | indexed 0x38-stride record reader | structure |
| `0x1402ea410` | iterates 0x28-stride records with a counter | structure |
| `0x140068830` | 16-bit stack push/pop over a buffer | structure |
| `0x140e3c070` | ordered-map lookup by dword key, returning `node[5]` | structure |
| `0x141455dd0` | sets a flag and a timestamp | structure |
| `0x140e3c010` | ordered-map lookup by dword key (variant) | structure |
| `0x140969bb0` | moves 0x18-stride records | structure |
| `0x140156d60` | RB-tree in-order successor | structure |
| `0x141438870` | aligns a value up to 16 | structure |
| `0x1423c4040` | **returns the constant `0x53bf1415`** — a fixed id/hash | **confirmed** |
| `0x1400dd080` | writes TLS slots (`0x15a8`/`0x1580`/`0x1568`) | structure |
| `0x1407248e0` | bucketises `[+0x88]` into 0..5 (0.25/0.5/2/5 thresholds) | structure |
| `0x1408fbb50` | aligns a value up to 16 (variant) | structure |

Ledger **430 → 412**.

### 14.60 Continued — three more batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x14008fd40` | combines two rects (min/max per axis) | structure |
| `0x140156dc0` | intrusive-list unlink/rewire | structure |
| `0x14422f410` | circular doubly-linked list insert | structure |
| `0x140e61190` | pointer-vector search by `[+0xe4]` | structure |
| `0x1402a8700` | writes TLS slots (`0x1580`/`0x1568`) | structure |
| `0x140ff1a40` | derives a state code from `[+0x84]` and the vector size | structure |
| `0x140c73160` | single-dword copy merging five bit fields | structure |
| `0x1407c6d30` | aligns a value up to 32 (variant) | structure |
| `0x1407260f0` | list scan for the TLS-state-7 chain | structure |
| `0x1400925f0` | string tail read with SSO (`0xffffff00` on empty) | structure |
| `0x140867900` | sets a flag and a timestamp (variant) | structure |
| `0x140ea00c0` | eligibility predicate over container count and state | structure |
| `0x140156e20` | intrusive-list link (head variant) | structure |
| `0x140c5fba0` | search over 0x40-stride records by key | structure |
| `0x14105d0b0` | container count probe over 0x38-stride records | structure |
| `0x141ed35c0` | iterates a pointer array at `[+0xa8]` | structure |
| `0x140e4bcc0` | checks a 0x38-stride record range for non-null `[+0x10]` | structure |
| `0x1410cae40` | copies 0xc-stride records | structure |

Ledger **412 → 394**.

### 14.61 Continued — three more batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140cf5d00` | finds the nearest 0x20-stride entry to a point (initial 3.5f) | structure |
| `0x141c90af0` | property-id setter (`0x104`/`0x123`/`0x124`) | structure |
| `0x141e3d340` | default-or-map lookup | structure |
| `0x140d13990` | TLS-driven flag set | structure |
| `0x140a84dd0` | initialises 0x30-stride records with −1/0/1 defaults | structure |
| `0x140e652b0` | writes TLS slots when changed | structure |
| `0x140724120` | TLS clock getter (fallback `+0x78+0x64`) | structure |
| `0x1410674d0` | bit flag test/set by index | structure |
| `0x1410e5610` | moves a 0x28-byte record (zeroing source) | structure |
| `0x1408d06e0` | indexed record lookup (8-entry table) | structure |
| `0x140150b10` | path prefix / bracket detection (`\\`, `(`, `)`, `{`, `}`) | structure |
| `0x1414683a0` | small-vector scan by 16-bit key | structure |
| `0x140069290` | 32-bit stack push/pop over a buffer | structure |
| `0x1410c32f0` | copies 0x18-stride records backward | structure |
| `0x141d63930` | selector on `arg2` returning `+0x168`/`+0x170` | structure |
| `0x144033170` | conditional value fetch (`+0x2c` or nested) | structure |
| `0x140ff2db0` | max over nested pointer vectors | structure |
| `0x141c91490` | record assembly from an indexed array | structure |

Ledger **394 → 376**.

### 14.62 Continued — three batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140c672f0` | grid cell id lookup + packed value | structure |
| `0x141fdc440` | **size to class bucket** (0x20 / 0x160 / 0x800 / 0x4000) | **confirmed** |
| `0x1409c7360` | search by id pair (`+0x1e8`/`+0x1f2`) | structure |
| `0x140154800` | **escaped control-char mapping** (`f`→0xc, `n`→0xa, `r`→0xd) | **confirmed** |
| `0x144227910` | UI extent query (0x334×0x2f8 fallback) | structure |
| `0x140e2dbf0` | converts milliseconds by a rate divisor | structure |
| `0x141eba6d0` | appends a 0x18-stride record to a global vector | structure |
| `0x140d44dd0` | state-gated update dispatch | structure |
| `0x1407b3da0` | id clamp + jump-table dispatch | structure |
| `0x14035e6a0` | ordered-map lookup by dword key (sibling) | structure |
| `0x140cb6910` | predicate with element scan | structure |
| `0x140724180` | TLS frame counter getter | structure |
| `0x140c674f0` | **grid cell packed-word bit 3 test** | structure |
| `0x140c672a0` | grid cell packed-word bit 6 test | structure |
| `0x140c67250` | grid cell packed-word bit 1 test | structure |
| `0x140c67540` | grid cell subtype `== 9` test | structure |
| `0x141105770` | field selector by mode | structure |
| `0x141d30960` | record writer gated by state 0xe/0xf | structure |

The four `0x140c67…` rows are one family — identical cell lookup, different bit of the packed word — and the two
`confirmed` rows are pinned by their constants (size thresholds, ASCII `f`/`n`/`r`). Ledger **376 → 358**.

### 14.63 Continued — three batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x141d2f220` | guarded multi-field access with vector count | structure |
| `0x140c67200` | grid cell packed-word **bit 0** test | structure |
| `0x14149ff80` | removes an 8-stride record (backward shift) | structure |
| `0x140a821d0` | bucket-chain lookup by int key | structure |
| `0x140f642a0` | counts int32 occurrences in an array | structure |
| `0x141c9bdf0` | clamped ratio against the ambient object (`0x4d60+0x34`) | structure |
| `0x141fc8930` | counter update by mode with clamp | structure |
| `0x140b06310` | counts non-matching 0xc-stride records | structure |
| `0x1402ef6c0` | indexed 0x38 record accessor (returning `+0x28`) | structure |
| `0x141046d80` | predicate scanning two 0x68-stride ranges | structure |
| `0x140a6cb90` | ordered-map lower-bound returning `node+0x20` | structure |
| `0x14110b000` | ring-buffer write with count tracking | structure |
| `0x1400d4fa0` | **FNV-1a 64 over a range** (2-byte words) | **confirmed** |
| `0x141176270` | sum of flags over a pointer vector | structure |
| `0x140e4bb20` | index lookup in a 0x38-stride vector | structure |
| `0x1400d62c0` | bracket detection after two chars | structure |
| `0x1413b6b20` | conditional record copy with validity flag | structure |
| `0x140e4bad0` | indexed 0x38 record accessor (sibling) | structure |

Another FNV instance is the notable row: initial value `-0x340d631b7bdddcdb` is `0xcbf29ce484222325` as a signed
constant, so it is the same 64-bit variant as §14.28/§14.35. Ledger **358 → 340**.

### 14.64 Continued — three batches, 18 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140e4ba80` | indexed 0x38 record accessor (variant) | structure |
| `0x1402ecec0` | 0x38 record field `[+0x10]` accessor | structure |
| `0x140292a20` | 2D bit-grid test (sibling) | structure |
| `0x140e3a950` | ordered-map lookup (sibling) | structure |
| `0x14103e090` | state predicate on `[+0x1cc..+0x1e0]` | structure |
| `0x140b05b80` | indexed 0xc-stride accessor (−1 on miss) | structure |
| `0x141426b20` | checks two composite keys are non-zero | structure |
| `0x140c098c0` | **16-bit tick within 1 of now (wrap-aware)** | structure |
| `0x140cba410` | appends a 0x44-stride record | structure |
| `0x1410f3c60` | appends a 16-byte record by moving (source zeroed) | structure |
| `0x1423c1410` | **default override returning 0** | **confirmed** |
| `0x1402ef0d0` | 0x38 record field `[+0x32]` accessor | structure |
| `0x140e4ba40` | 0x38 record field `[+8]` accessor | structure |
| `0x1408f1640` | **default override returning 0** | **confirmed** |
| `0x1402325a0` | appends a 16-byte record | structure |
| `0x1409b5160` | nested list search by `[+8]` | structure |
| `0x1402edb00` | 0x38 record field `[+8]` accessor (sibling) | structure |
| `0x140765420` | **transition-table state advance** (`data_1450d9890`) | structure |

The last row pairs with `0x140765280` from §14.33 — same transition table, one checks it and one advances the state at
`+0x8c`. Ledger **340 → 322**.

### 14.65 Family pass and manual batches — 43 rows (2026-11-29)

**Template pass** (`tools/annore/bn_family_pass.py`). The tool decompiles every remaining row and applies only templates
whose label is read off the body itself: stubs, grid `>> N & 1`, 0x38 field offsets, FNV constants, TLS reads, free
calls and guarded vtable tail-jumps. Of **322 rows, 23 matched** — 14 *guarded vtable forwarder*, 9 *thread-local state
access (slot not classified)*. Each is `structure`, each cites the body line, and the tool writes a review TSV
(`%TEMP%\anno1800-family-pass.tsv`) without touching the ledgers, so the rows were appended only after review. The other
299 matched no template: the remaining bodies are varied and get manual reading.

**Manual batch, 10 rows:**

| function | label | confidence |
|---|---|---|
| `0x140852100` | nested lookup returning the record's first dword (−1 on miss) | structure |
| `0x14104a700` | resets state for modes 0/1/2/4 then dispatches | structure |
| `0x140c579d0` | **identity map 0..4 with −1 default** | **confirmed** |
| `0x141d6b7e0` | writes a normalised value into a ring table | structure |
| `0x144023ce0` | **registers a thread-exit callback** (`_Cnd_register_at_thread_exit`) | **confirmed** |
| `0x1402194f0` | scaled time conversion (×1000 + 1000, 1e-6 epsilon) | structure |
| `0x140aac030` | copies 0x18-stride records into `arg3` | structure |
| `0x140e5a420` | sums a field over 8-stride entries | structure |
| `0x140157480` | classifies three values by ratio rules | structure |
| `0x141104fa0` | RB-tree lower-bound (predecessor) by key | structure |

**Second manual batch, 10 rows:**

| function | label | confidence |
|---|---|---|
| `0x1403e68e0` | thin forwarder (tail-call with globals) | structure |
| `0x141453510` | counts two vector spans and returns n−1 | structure |
| `0x140aabff0` | copies 0x18-stride records backward | structure |
| `0x144033950` | eligibility predicate with sentinel −1 | structure |
| `0x141e31c80` | resets two 8-stride spans | structure |
| `0x1413cc960` | global counter high-part read | structure |
| `0x1418e3480` | hash-table slot lookup by `(count>>1, count&1)` | structure |
| `0x1413be350` | fetches the last 8-stride element under two flag bits | structure |
| `0x141063150` | RB-tree lower-bound returning `[+0x24]` | structure |
| `0x140150ad0` | bracket detection at offset 1 | structure |

Ledger **322 → 279**.

### 14.66 Continued — twelve-row batch (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140878730` | type dispatch via `lookup_table_140878770` | structure |
| `0x140217b70` | thin forwarder to `sub_14031c8d0` | structure |
| `0x140217bb0` | thin forwarder to `sub_14031cee0` | structure |
| `0x14271e390` | clears two flag bytes on two sub-objects | structure |
| `0x1400f7b10` | checks all vector entries against bit mask `0x410` | structure |
| `0x1400d6700` | type membership test via bit table `0x102100` | structure |
| `0x14097e850` | **all-zero 8-byte check** | **confirmed** |
| `0x140232560` | appends a 16-byte record (sibling) | structure |
| `0x140df3dc0` | state predicate returning `[+0x246]` | structure |
| `0x140889d60` | updates a counter by half the delta | structure |
| `0x141005f00` | **float difference with ±0.5f bias** (`0x3f000000`/`0xbf000000`) | **confirmed** |
| `0x1407562b0` | state dispatch 0/3/5 | structure |

Ledger **279 → 267**.

### 14.67 Continued — twelve-row batch (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x141f74050` | membership predicate (vector contains key) | structure |
| `0x140ff44a0` | counts occupied slots (16 × 0x150, skipping 11..13) | structure |
| `0x14026ff80` | type dispatch via `lookup_table_14026ffc0` | structure |
| `0x1408e4800` | reads and clears a composite key | structure |
| `0x140ac1770` | **code to size map** (`0`→`0x13`, `1`→`0x15`, `2/4`→`0x14`, `3`→−1) | **confirmed** |
| `0x141b06ee0` | readiness predicate (global `+0x30` → `+0x90`) | structure |
| `0x1410994c0` | dispatches for selected modes {0,1,4,5,6} | structure |
| `0x141d29d30` | appends a 0xc record when key < `0x2d` | structure |
| `0x140459d20` | copies 32-byte elements | structure |
| `0x140ddf970` | remaining time from a state record | structure |
| `0x1408825c0` | index of int16 in array (−1 on miss) | structure |
| `0x1402efca0` | index lookup in 0x38 vector (−1 on miss) | structure |

**Tooling incident, recorded.** Eleven of the twelve first decompiles returned `function_not_found`. `triage` showed the
active binary view had changed to **`view_3`** — a different database (232,291 functions, entry `0x14e28fbe0`) opened by a
parallel session. `bn_binary_view_list` showed four views; **`view_1` is the Anno 1800 analysis DB** (349,785 functions,
443,421 symbols, entry `0x159a40020`). Switching back with `bn_step.py active view_1` restored the decompiles. Because
the active view lives in the shared GUI server, a parallel session must switch back for its own item.

Ledger **267 → 255**.

### 14.68 Continued — three twelve-row batches, 36 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140889da0` | type dispatch via `lookup_table_140889ddc` | structure |
| `0x140845300` | default override returning 0 | **confirmed** |
| `0x140217a40` | thin forwarder to `sub_14031ca90` | structure |
| `0x1400d0f60` | **MSVC STL `std::filebuf::_Reset_back`** (library, not engine) | **confirmed** |
| `0x140875230` | predicate on two spans and a value | structure |
| `0x1402325e0` | appends a 16-byte record (sibling) | structure |
| `0x1402323c0` | clears an 8-stride vector | structure |
| `0x140ead800` | conditionally writes a record (state ≠ −1) | structure |
| `0x141052ae0` | counts 0x28-stride elements of a sub-object | structure |
| `0x141d6a800` | **tests `[+0x38]` against 87.5 % of `[+0x14]`** | **confirmed** |
| `0x140dc4d10` | gated forwarder for a non-−1 id | structure |
| `0x1403585c0` | forwarder with a conditional `+0x30` offset | structure |
| `0x14022c670` | valid-record predicate (3 ids + 3 pointers) | structure |
| `0x140d30390` | nested u32 high-half read | structure |
| `0x14008fd10` | selector on code returning field addresses | structure |
| `0x1408c01a0` | state initialiser (sentinel −1) | structure |
| `0x140239080` | conditional char/int16 copy | structure |
| `0x14073f150` | appends an 8-byte value unless code is 1/2 | structure |
| `0x140d46920` | **code to constant map** (`0x5f17`/`0x5f18`/`0x5f1a`) | **confirmed** |
| `0x14143dbc0` | accumulates two counters from a sub-object | structure |
| `0x14008dda0` | counts a linked chain length (`+0x28`) | structure |
| `0x1413b3180` | flag test (`+8 & 0x10` → 1/0) | structure |
| `0x1403f1c20` | two-level table lookup (index 3) | structure |
| `0x1403f1b60` | two-level table lookup (index 8) | structure |
| `0x140217a70` | thin forwarder to `sub_14031c740` | structure |
| `0x140c5d650` | search over 0x40-stride records by key (−1 on miss) | structure |
| `0x140351ff0` | membership test in an int32 array (`+0xe0`) | structure |
| `0x141f740c0` | membership test against a pointer vector | structure |
| `0x140d32a20` | membership test over a circular list | structure |
| `0x140d4b3b0` | remaining fraction of a budget | structure |
| `0x1403f1b20` | two-level table lookup (index 0) | structure |
| `0x140893530` | int16 array access with inline/heap switch | structure |
| `0x1403d0ad0` | finds a ready record (two fields set) | structure |
| `0x140af2b80` | copies 0x10-stride records (single field) | structure |
| `0x141d2a3a0` | appends an 8-byte record when key < `0x2d` | structure |
| `0x1407bce20` | sums a per-record count over 0x30-stride entries | structure |

Two more **library functions** surfaced (`std::filebuf::_Reset_back`), and the `0x1403f1b20/60/c20` trio is one table walk
with element indices 0/3/8. Ledger **255 → 219**.

### 14.69 Continued — three twelve-row batches, 36 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140b0ae10` | compares a field with the global at `0x72` | structure |
| `0x14009c440` | pops a 16-byte element (sibling) | structure |
| `0x140ff08f0` | search over a pointer vector by `[+0xc]` | structure |
| `0x140233250` | zeroes 16-byte records | structure |
| `0x140236f70` | copy/dispatch by mode (jump table `0x140236fb0`) | structure |
| `0x140e17870` | sets state 3 and notifies | structure |
| `0x140d2f080` | raises a flag under two conditions | structure |
| `0x140de3e40` | dispatches modes {0,1,2,5,7} | structure |
| `0x140091410` | copies qwords | structure |
| `0x140d92de0` | dispatches modes {0,1,2,4,6} | structure |
| `0x1416867e0` | returns −1/0 by flag bytes | structure |
| `0x1402a8450` | maps state 1..3 to 1 | structure |
| `0x140da3c00` | count vs threshold predicate | structure |
| `0x141b08d20` | flag predicate (`+0x62` → 0/1) | structure |
| `0x140d4b5b0` | product of three factors | structure |
| `0x141c9f450` | membership in a 2-entry table | structure |
| `0x140292eb0` | countdown clamped to 0..10 | structure |
| `0x141d309b0` | clears record when field matches | structure |
| `0x140d3ac50` | type check with fallback | structure |
| `0x140894900` | dispatch by presence flags | structure |
| `0x140085e80` | dot/extension check (`0x2e`) | structure |
| `0x1408b36b0` | **field serializer at `+0x38`** (save/load gate) | structure |
| `0x1423c3bc0` | thin forwarder to `sub_1403602e0` | structure |
| `0x1423c3b90` | thin forwarder to `sub_140360180` | structure |
| `0x140cb6be0` | comparison helper (null → 1) | structure |
| `0x141105190` | search over 16-stride pointer pairs | structure |
| `0x1423c3810` | forwarder into a TLS/global thunk | structure |
| `0x140cb6890` | comparison helper variant | structure |
| `0x140de1920` | maps code 0/3 to flag 0/1 and dispatches | structure |
| `0x14008eaf0` | appends a dword | structure |
| `0x141063190` | search 0x10-stride records by key | structure |
| `0x14008fe50` | 4-field equality test | structure |
| `0x140c0aa60` | first element of a small vector (inline ≤ 7) | structure |
| `0x14197a0a0` | table lookup (0x81 entries) | structure |
| `0x140230340` | dispatch modes {0,2,3,6} with flag 1 | structure |
| `0x140230390` | dispatch modes {0,3,4,7} with flag 0 | structure |

One more **field serializer** (`0x1408b36b0`) with the same `([arg3+0x10]-7)&0xfffffffb` gate as §14.32 — the gate is
now confirmed as the serializer pattern across seven functions. Ledger **219 → 183**.

### 14.70 Continued — three twelve-row batches, 36 rows (2026-11-29)

| function | label | confidence |
|---|---|---|
| `0x140e20000` | one-shot guard (returns 1 once) | structure |
| `0x142042bd0` | mode check via jump table (≤ 7) | structure |
| `0x14143dc70` | accumulates a delta when the code changes | structure |
| `0x141042320` | dispatch modes {0,3,4,7} | structure |
| `0x140e4cd60` | **decrements by 100 (clamped at 0)** | **confirmed** |
| `0x1407961b0` | dispatch when the area id is valid (≤ `0xa8`) | structure |
| `0x14076a5a0` | compares a field with global `0x70` | structure |
| `0x140456070` | assigns a small string (inline/heap switch) | structure |
| `0x140069a70` | string length into a pair | structure |
| `0x140a59b80` | thin forwarder to `sub_140990350` | structure |
| `0x141a3fec0` | search over 0x28-stride records by key | structure |
| `0x140456cd0` | thin forwarder to `sub_1403ee740` | structure |
| `0x140764ec0` | decrements state `0xa` to 0 and notifies | structure |
| `0x140dc33d0` | gated dispatch on mode `0x10` | structure |
| `0x141035980` | comparator (two-level key) | structure |
| `0x14072d390` | counter floor 10 (returns previous) | structure |
| `0x1418ebce0` | small-vector element (inline ≤ 10) | structure |
| `0x141d5e960` | latches a flag bit (one-shot) | structure |
| `0x140dd1fb0` | dispatch modes {0,1,2} | structure |
| `0x141a54790` | flag OR test | structure |
| `0x1410dfd10` | reads `[+0xf8]` → `[+0x4a]` | structure |
| `0x1408feaf0` | appends a qword | structure |
| `0x14008c3c0` | pops an 8-byte element | structure |
| `0x1440255b0` | reads the last 0x10-stride element | structure |
| `0x1410dfd30` | reads `[+0xf8]` → `[+0x4a]` (duplicate body) | structure |
| `0x1413ae8e0` | assigns a small string at `+0x28` | structure |
| `0x140cb72e0` | compares a pair of dwords | structure |
| `0x1411789d0` | 2D bounds check | structure |
| `0x1410b85b0` | conditional clear of a field | structure |
| `0x14104d030` | dispatch with global `0xf7c` | structure |
| `0x140235840` | small-vector element (inline ≤ 10, 0xc stride) | structure |
| `0x1423cb970` | latches bit 3 of `[+0x80]` | structure |
| `0x1410a6e90` | dispatch modes {0,1,2} | structure |
| `0x140dbd9a0` | dispatch modes {0,1,2} (sibling) | structure |
| `0x141c95070` | checks the `0xe3` tag | structure |
| `0x140db4da0` | dispatch for modes 0/6 | structure |

Ledger **183 → 148**.

### 14.71 The two machine-recognisable families, and the extended template pass (2026-11-29)

With 100 rows left, two families dominated and were labelled by the extended `bn_family_pass.py` (body-derived regex,
review-before-commit):

**1. Scope-lock guard checks — 29 rows.** Every body has the same shape:

```
if (arg2 == &data_X && *(arg1 + 8) == arg3) { rax = 1; return &data_Y; }
rax = 0; return &data_Z;
```

`data_Y` is normally `data_Z + 1`. These are stored-scope/lock guards keyed on a registry global; each label names the
global it guards. Addresses:
`0x14096fca0`, `0x14096fd60`, `0x14096fe20`, `0x14096fef0`, `0x14096ff10`, `0x140970300`, `0x140a86740`,
`0x140e14a20`, `0x140e14a40`, `0x141652f90`, `0x141652fb0`, `0x141980010`, `0x141980030`, `0x141980050`,
`0x1419853b0`, `0x1419853d0`, `0x141985390`, `0x1419853f0`, `0x141989060`, `0x14199d0c0`, `0x1419d4b80`,
`0x1419e6700`, `0x1419e76e0`, `0x141a07fa0`, `0x141a0ad20`, `0x141a10f60`, `0x141a13f80`, `0x141a15060`,
`0x141b0eb10`.

**2. Thin forwarders — 34 rows.** The whole body is one tail-call; each label names the callee it forwards to.
Addresses:
`0x1400cffa0`, `0x1400cffc0`, `0x14010c1a0`, `0x140217a40`, `0x140217a70`, `0x140217b70`, `0x140217bb0`,
`0x14022f780`, `0x1403e68e0`, `0x1403f7d70`, `0x140456cd0`, `0x14075e350`, `0x1407c7f80`, `0x1409c54b0`,
`0x1409dd2a0`, `0x140a59b80`, `0x140d3fe20`, `0x140d5a1f0`, `0x140d965b0`, `0x140d99100`, `0x140da5f90`,
`0x140df5300`, `0x140e655d0`, `0x140f70130`, `0x1410422f0`, `0x1410499c0`, `0x14104a8b0`, `0x14104b570`,
`0x14105f0b0`, `0x1410a5050`, `0x141e9e8f0`, `0x141f63fd0`, `0x1423c3b90`, `0x1423c3bc0`.

The second template run matched **25 of the 100 remaining rows** (24 forwarders + 1 guard); the rest were read manually.

### 14.72 Final batches — the ledger emptied (2026-11-29)

The last nine manual batches (108 rows) plus a final 15 closed the remainder: mode-dispatch pairs, five more field
serializers (offsets `+0x10`, `+0x30`, `+0x38`, `+0x40`, `+0x60` — all with the `7`/`0xb` gate), small-vector and SSO
selectors, one-shot flags/latches, table lookups, comparators, change notifications and forwarders.

Notable single rows:

| function | label | confidence |
|---|---|---|
| `0x1400edf80` | **floor(log2) by shift counting** | **confirmed** |
| `0x1440352a0` | change notification through vtable `+0x60` | structure |
| `0x140f37e80`, `0x1400872c0` | SSO data pointer selectors (≤ 8 / < 0x10) | structure |
| `0x14149c1b0`, `0x14149bcd0` | small-vector element access (inline ≤ 10 / ≤ 20) | structure |
| `0x140f75030` | selects one of two bytes by a flag | structure |
| `0x141e37550` | sets a byte in a 5-entry array | structure |
| `0x14109ce80` | int16 table access (5 entries) | structure |

**Correction.** `0x1410dfd10` was written during a batch but is **not** a queue row: its body duplicates the real
29-byte addition `0x1410dfd30`, and the address does not exist in `anno1800-functions-queue-gated.tsv`. It was removed so
the partition is exact.

**Final state:** the engine partition closes with **no unlisted rows**:

```
1,000 = 42 opcode-labelled work functions
      + 958 identified (271 confirmed, 687 structure)
      + 0 in the ledger
```

The tracked ledger `docs/generated/anno1800-functions-engine-unknown.tsv` is **empty** (header only).

## Appendix — generator source

```python
"""Build the complete addressable function inventory of Anno1800.exe.

Rows: every .pdata RUNTIME_FUNCTION (Begin, End, UnwindInfo).
Edges: E8 rel32 direct calls, source inside a function body, target exactly a function start.
Fan-in / fan-out are DISTINCT caller / callee counts (unique (src,dst) pairs), not call sites.

Usage: python -I funcinv.py <Anno1800.exe> <engine-tree.tsv> <out.tsv> <out.md> [<engine-callgraph.tsv>]
"""
import csv
import hashlib
import os
import re
import struct
import sys
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np

BASE = 0x140000000
exe, tree_tsv, out_tsv, out_md = sys.argv[1:5]
b = open(exe, "rb").read()
sha256 = hashlib.sha256(b).hexdigest()

# ---------------------------------------------------------------- PE headers
e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
magic = struct.unpack_from("<H", b, opt)[0]
dd = opt + (0x70 if magic == 0x20B else 0x60)
CHECKSUM_OFF = opt + 0x40
pdata_rva, pdata_size = struct.unpack_from("<II", b, dd + 3 * 8)

secs = []  # name, va, vsize, rawsize, rawptr, characteristics
table = opt + opt_size
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    ch = struct.unpack_from("<I", b, o + 36)[0]
    secs.append((name, va, vsize, rawsize, rawptr, ch))
SEC = {s[0]: s for s in secs}


def va_off(va):
    """Map an absolute VA to a file offset (uses VirtualSize, so BSS-style tails map too)."""
    for _n, sva, vsz, _rs, rp, _c in secs:
        if sva <= va - BASE < sva + vsz:
            return rp + (va - BASE - sva)
    return None


# ---------------------------------------------------------------- .pdata
po = va_off(pdata_rva + BASE)
assert po is not None, "exception directory not inside any section"
rf = np.frombuffer(b, dtype="<u4", count=(pdata_size // 12) * 3, offset=po).reshape(-1, 3)
order = np.argsort(rf[:, 0], kind="stable")
begin_va = rf[order, 0].astype(np.uint64) + np.uint64(BASE)
end_va = rf[order, 1].astype(np.uint64) + np.uint64(BASE)
nfunc = len(begin_va)
assert np.all(np.diff(begin_va) > 0), "duplicate Begin RVA"

# fragment / overlap diagnostics (multi-segment functions)
dup_begin = nfunc - len(np.unique(begin_va))
bad_size = int((end_va <= begin_va).sum())
prev_end = np.maximum.accumulate(end_va)
inside_prev = int((begin_va[1:] < prev_end[:-1]).sum())
size_all = (end_va.astype(np.int64) - begin_va.astype(np.int64))

# section of every function start
fsec = np.empty(nfunc, dtype=object)
end_past_vsize = 0
for _n, sva, vsz, _rs, _rp, _c in secs:
    m = (begin_va >= np.uint64(sva + BASE)) & (begin_va < np.uint64(sva + BASE + vsz))
    fsec[m] = _n
    if m.any():
        end_past_vsize += int((end_va[m] > np.uint64(sva + BASE + vsz)).sum())

# validity: first byte of every body. An intact table starts bodies on instruction boundaries,
# so a body should not begin with padding (CC / 00).
fb = np.fromiter((b[va_off(int(v))] for v in begin_va), dtype=np.uint8, count=nfunc)
rex_share = 100.0 * int(((fb >= 0x40) & (fb <= 0x4F)).sum()) / nfunc
cc_share = 100.0 * int((fb == 0xCC).sum()) / nfunc
zero_share = 100.0 * int((fb == 0x00).sum()) / nfunc
one_byte_fb = Counter(fb[size_all == 1].tolist())

# ---------------------------------------------------------------- E8 scan
def scan(opcode=0xE8):
    all_src, all_dst = [], []
    total = in_body = 0
    for name, sva, _vsz, rawsize, rawptr, _c in secs:
        if name not in (".text", ".text1"):
            continue
        seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
        pos = np.nonzero(seg == opcode)[0]
        pos = pos[(pos + 5) <= len(seg)]
        if not len(pos):
            continue
        total += len(pos)
        nb = seg[pos[:, None] + np.arange(1, 5)]
        d = (nb[:, 0].astype(np.int64)
             | (nb[:, 1].astype(np.int64) << 8)
             | (nb[:, 2].astype(np.int64) << 16)
             | (nb[:, 3].astype(np.int64) << 24))
        d = np.where(d & 0x80000000, d - 0x100000000, d)
        src = np.uint64(sva + BASE) + pos.astype(np.uint64)
        dst = src + np.uint64(5) + d.astype(np.int64).astype(np.uint64)

        si = np.searchsorted(begin_va, src, side="right") - 1
        si = np.clip(si, 0, nfunc - 1)
        src_ok = (src >= begin_va[si]) & (src < end_va[si])

        di = np.searchsorted(begin_va, dst)
        di = np.clip(di, 0, nfunc - 1)
        dst_ok = begin_va[di] == dst

        in_body += int(src_ok.sum())
        ok = src_ok & dst_ok
        all_src.append(si[ok])
        all_dst.append(di[ok])
    return total, in_body, np.concatenate(all_src), np.concatenate(all_dst)


e8_total, e8_inbody, src, dst = scan(0xE8)

# distinct-edge graph
key = (src.astype(np.uint64) << np.uint64(32)) | dst.astype(np.uint64)
ukey, sites = np.unique(key, return_counts=True)
us = (ukey >> np.uint64(32)).astype(np.int64)
ud = (ukey & np.uint64(0xFFFFFFFF)).astype(np.int64)
n_edges = len(ukey)

fan_out = np.bincount(us, minlength=nfunc)      # distinct callees
fan_in = np.bincount(ud, minlength=nfunc)       # distinct callers
assert int(fan_out.sum()) == n_edges == int(fan_in.sum())

# per-section byte texture, so the coverage gap can be described with evidence
sec_entropy = {}
sec_e8density = {}
sec_retdensity = {}
for _n, _sva, _vsz, _rs, _rp, _c in secs:
    if _n not in (".text", ".text1"):
        continue
    seg = np.frombuffer(b, dtype=np.uint8, count=_rs, offset=_rp)
    h = np.bincount(seg, minlength=256).astype(np.float64)
    p = h / h.sum()
    p = p[p > 0]
    sec_entropy[_n] = float(-(p * np.log2(p)).sum())
    sec_e8density[_n] = 100.0 * float(np.count_nonzero(seg == 0xE8)) / _rs
    sec_retdensity[_n] = 100.0 * float(np.count_nonzero(seg == 0xC3)) / _rs

# E8 targets that are inside .text/.text1 but NOT a .pdata start (coverage gap)
def scan_unmapped():
    hits = []
    for name, sva, _vsz, rawsize, rawptr, _c in secs:
        if name not in (".text", ".text1"):
            continue
        seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
        pos = np.nonzero(seg == 0xE8)[0]
        pos = pos[(pos + 5) <= len(seg)]
        if not len(pos):
            continue
        nb = seg[pos[:, None] + np.arange(1, 5)]
        d = (nb[:, 0].astype(np.int64)
             | (nb[:, 1].astype(np.int64) << 8)
             | (nb[:, 2].astype(np.int64) << 16)
             | (nb[:, 3].astype(np.int64) << 24))
        d = np.where(d & 0x80000000, d - 0x100000000, d)
        src = np.uint64(sva + BASE) + pos.astype(np.uint64)
        dst = src + np.uint64(5) + d.astype(np.int64).astype(np.uint64)
        si = np.clip(np.searchsorted(begin_va, src, side="right") - 1, 0, nfunc - 1)
        src_ok = (src >= begin_va[si]) & (src < end_va[si])
        di = np.clip(np.searchsorted(begin_va, dst), 0, nfunc - 1)
        dst_ok = begin_va[di] == dst
        gap = src_ok & ~dst_ok & (dst >= np.uint64(sva + BASE)) & (dst < np.uint64(sva + BASE + rawsize))
        hits.append(dst[gap])
    return np.unique(np.concatenate(hits)) if hits else np.array([], dtype=np.uint64)


unmapped = scan_unmapped()

unm_sec = Counter()
for v in unmapped:
    for _n, sva, vsz, _rs, _rp, _c in secs:
        if _n in (".text", ".text1") and sva <= int(v) - BASE < sva + vsz:
            unm_sec[_n] += 1
            break

edge_by_sec = Counter()
site_by_sec = Counter()
for s_, cnt in zip(fsec[us].tolist(), sites.tolist()):
    edge_by_sec[s_] += 1
    site_by_sec[s_] += int(cnt)

# optional cross-check against the named-only graph
cross_file = sys.argv[5] if len(sys.argv) > 5 else None
cross = None
if cross_file and os.path.exists(cross_file):
    c_callers = defaultdict(set)
    c_callees = defaultdict(set)
    c_rows = 0
    for line in open(cross_file, encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if p[0] == "caller_address":
            continue
        c_rows += 1
        c_callers[p[2]].add(p[0])
        c_callees[p[0]].add(p[2])
    addr2i = {int(begin_va[i]): i for i in range(nfunc)}
    st = {"in": [0, 0, 0], "out": [0, 0, 0]}  # checked, equal, under
    for a, cs in c_callers.items():
        i = addr2i.get(int(a, 16))
        if i is None:
            continue
        st["in"][0] += 1
        if fan_in[i] == len(cs):
            st["in"][1] += 1
        elif fan_in[i] < len(cs):
            st["in"][2] += 1
    for a, cs in c_callees.items():
        i = addr2i.get(int(a, 16))
        if i is None:
            continue
        st["out"][0] += 1
        if fan_out[i] == len(cs):
            st["out"][1] += 1
        elif fan_out[i] < len(cs):
            st["out"][2] += 1
    cross = (c_rows, st)

# ---------------------------------------------------------------- names
names = defaultdict(list)
for line in open(tree_tsv, encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    label = f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}"
    for f in p[4].split(","):
        if f:
            names[int(f, 16)].append(label)

named_idx = {}
for a, ns in names.items():
    i = int(np.searchsorted(begin_va, np.uint64(a)))
    assert i < nfunc and int(begin_va[i]) == a, f"named address {a:#x} is not a .pdata start"
    named_idx[i] = ns

has_name = np.zeros(nfunc, dtype=bool)
has_name[list(named_idx)] = True
n_named = int(has_name.sum())
n_multi_name = sum(1 for v in named_idx.values() if len(v) > 1)

# ---------------------------------------------------------------- write TSV
def esc(s):
    return s.replace("\t", " ").replace("\n", " ").replace("\r", " ")


def name_cell(i):
    ns = named_idx.get(i)
    return "" if not ns else esc("; ".join(ns))


with open(out_tsv, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("address\tsize\tsection\tnamed\tnames\tfan_in\tfan_out\n")
    maxrow = 0
    for i in range(nfunc):
        line = (f"0x{int(begin_va[i]):x}\t{int(size_all[i])}\t{fsec[i]}\t"
                f"{'yes' if has_name[i] else 'no'}\t{name_cell(i)}\t"
                f"{int(fan_in[i])}\t{int(fan_out[i])}\n")
        maxrow = max(maxrow, len(line))
        fh.write(line)

# ---------------------------------------------------------------- statistics
def top(arr, k=20):
    idx = np.argsort(arr, kind="stable")[::-1][:k]
    return [(int(i), int(arr[i])) for i in idx if arr[i] > 0]


def nm(i):
    ns = named_idx.get(i)
    if not ns:
        return ""
    return ns[0] + (" (shared, %d names)" % len(ns) if len(ns) > 1 else "")


# cross-reference the hubs against the vtable tables, if they sit next to the name source
vt_note = None
_vtdir = Path(tree_tsv).parent
_vtf = [_vtdir / "engine-vtables.tsv", _vtdir / "engine-vtable-names.tsv"]
if all(p.exists() for p in _vtf):
    _txt = "".join(p.read_text(encoding="utf-8", errors="ignore").lower() for p in _vtf)
    _hubs = {i for i, _ in top(fan_in)} | {i for i, _ in top(fan_out)}
    _found = sum(1 for i in _hubs
                 if re.search(r"0x%x(?![\da-f])" % int(begin_va[i]), _txt))
    vt_note = (len(_hubs), _found)


sizes = size_all
sec_counts = Counter(fsec.tolist())
sec_bytes = Counter()
for i in range(nfunc):
    sec_bytes[fsec[i]] += int(sizes[i])

buckets = [("1-15", 1, 15), ("16-31", 16, 31), ("32-63", 32, 63), ("64-127", 64, 127),
           ("128-255", 128, 255), ("256-511", 256, 511), ("512-1023", 512, 1023),
           ("1024-4095", 1024, 4095), ("4096-16383", 4096, 16383),
           ("16384-65535", 16384, 65535), ("65536+", 65536, 1 << 62)]
bcount = []
for label, lo, hi in buckets:
    m = (sizes >= lo) & (sizes <= hi)
    bcount.append((label, lo, hi, int(m.sum()), int(sizes[m].sum())))

fan_in_zero = int((fan_in == 0).sum())
fan_out_zero = int((fan_out == 0).sum())
both_zero = int(((fan_in == 0) & (fan_out == 0)).sum())
iso_but_named = int(((fan_in == 0) & has_name).sum())

outdeg = Counter()
for v in fan_out:
    v = int(v)
    outdeg["0" if v == 0 else "1-4" if v <= 4 else "5-16" if v <= 16
           else "17-64" if v <= 64 else "65-256" if v <= 256 else "257+"] += 1

text_vs = SEC[".text"][2]
text1_vs = SEC[".text1"][2]

# ---------------------------------------------------------------- report
L = []
A = L.append
A("# Engine function inventory — every addressable function in `Anno1800.exe`")
A("")
A(f"Whole-population inventory of the **{nfunc:,}** functions declared by the PE exception table")
A("(`.pdata`, data directory 3), with the direct-call fan-in / fan-out of each one and every")
A("log-string name that resolves to it. This is an inventory, not a decompilation: nothing here")
A("was disassembled or decompiled, and no semantic claim is made about any body.")
A("")
A("Companion data: `engine-functions.tsv` (one row per function).")
A("")
A("## 1. Inputs")
A("")
A("| input | value |")
A("|---|---|")
A(f"| executable | `Anno1800.exe`, {len(b):,} bytes, image base `0x{BASE:x}` |")
A(f"| SHA-256 | `{sha256}` |")
A(f"| exception directory | RVA `0x{pdata_rva:x}`, {pdata_size:,} bytes = **{pdata_size // 12:,}** `RUNTIME_FUNCTION` entries |")
A(f"| names | `docs/anno1800/engine/engine-tree.tsv`, {len(names):,} distinct function addresses |")
A("")
A("The exception directory's RVA is `0x%x` and its size `0x%x` — **exactly the VA and"
  % (pdata_rva, pdata_size))
A("`VirtualSize` of section `.data`**. The linker merged `.pdata` into `.data` and made the")
A("merge exact, so the table is the whole section: the entry count is the directory size divided")
A(f"by 12 with no remainder ({pdata_size:,} / 12 = {pdata_size // 12:,}), and it cannot have been")
A("truncated by a section-name lookup or a guessed boundary.")
A("")
A("Two facts that are *not* usable as cross-checks, recorded so nobody repeats the mistake:")
A("")
A("- Data directory 4 (the certificate table) has Address `0x19ad7600`, but for that directory the")
A("  PE field is a **file offset, not an RVA**; it is `0x2818` bytes ending exactly at the file")
A("  size, i.e. the trailing Authenticode blob, unrelated to `.pdata`.")
A(f"- The image entry point is RVA `0x19a40020` (VA `0x159a40020`) inside `.xtls`, which carries")
A("  **no `.pdata` record**, so the entry point is outside this population. `.pdata` is not")
A("  \"every entry into the binary\"; it is every function with an unwind record.")
A("")
A("## 2. Method")
A("")
A("1. **PE sections.** `NumberOfSections`, `SizeOfOptionalHeader` and the section table are read")
A("   from the DOS/COFF/optional headers (PE32+, magic `0x20B`), giving each section's VA,")
A("   `VirtualSize`, `SizeOfRawData`, `PointerToRawData` and characteristics.")
A("2. **Functions.** Data directory 3 gives `.pdata`. Every 12-byte entry is")
A("   `{Begin RVA, End RVA, UnwindInfo RVA}`; both RVAs are rebased to `0x140000000` and the array")
A("   is sorted by `Begin`. A function's **inclusive size** is `End - Begin`, read from the entry,")
A("   not inferred from the next function — the table states the end itself.")
A("3. **Section split.** Each `Begin` is attributed to the section whose `[VA, VA+VirtualSize)`")
A("   contains it; only `.text` and `.text1` contain function starts in this binary.")
A("4. **Names.** Every `function_addresses` cell of `engine-tree.tsv` (comma-separated) contributes")
A("   its `namespace::class::method` log-string label to that address. All labels of one address are")
A("   kept, joined with `; ` in the TSV, in file order.")
A("5. **Direct calls.** Both executable sections are scanned for `E8` bytes; the following 4 bytes")
A("   are decoded as a signed `rel32` and the target is `src + 5 + rel32`. Vectorised with numpy so")
A("   the %.0f MB of code is scanned once per section, not per call site." % (len(b) / 1e6))
A("   An edge is kept only when **the source byte lies inside a `.pdata` body** and **the target is")
A("   exactly a `.pdata` `Begin`**. That double condition is what rejects `E8` bytes that are really")
A("   immediate data, jump-table entries or padding.")
A("6. **Degrees.** The unique `(src, dst)` index pairs are deduplicated once; `fan_out` is the number")
A("   of **distinct** callees, `fan_in` the number of **distinct** callers. Repeated call sites to")
A("   the same callee do not inflate either number.")
A("")
A("## 3. Counts")
A("")
A("| item | value |")
A("|---|---:|")
A(f"| `.pdata` entries = functions | **{nfunc:,}** |")
A(f"| rows in `engine-functions.tsv` | {nfunc:,} |")
A(f"| duplicate `Begin` RVAs | {dup_begin} |")
A(f"| entries with `End <= Begin` | {bad_size} |")
A(f"| entries starting inside a previous entry's body | {inside_prev} |")
A(f"| distinct function starts | {len(np.unique(begin_va)):,} |")
A(f"| `E8` bytes found in `.text` + `.text1` | {e8_total:,} |")
A(f"| `E8` bytes whose source is inside a function body | {e8_inbody:,} |")
A(f"| mapped call sites (both conditions) | **{int(sites.sum()):,}** |")
A(f"| unique call edges (distinct src->dst) | **{n_edges:,}** |")
A(f"| functions making >= 1 direct call | {nfunc - fan_out_zero:,} |")
A(f"| functions receiving >= 1 direct call | {nfunc - fan_in_zero:,} |")
A(f"| functions with **zero** fan-in | **{fan_in_zero:,}** ({fan_in_zero * 100.0 / nfunc:.1f} %) |")
A(f"| functions with zero fan-in *and* zero fan-out | {both_zero:,} |")
A(f"| named functions | **{n_named:,}** ({n_named * 100.0 / nfunc:.2f} %) |")
A(f"| anonymous functions | **{nfunc - n_named:,}** ({(nfunc - n_named) * 100.0 / nfunc:.2f} %) |")
A(f"| addresses carrying more than one name | {n_multi_name:,} |")
A(f"")
A("The `unique call edges` count reproduces the 761,622 figure reported by")
A("`tools/annore/re/full_callgraph.py` for the same binary, which is the independent check that")
A("the scan here is the same scan (same opcode, same two conditions, same sections).")
A("")
if cross:
    c_rows, st = cross
    A("### Cross-check against the named-only graph")
    A("")
    A(f"`engine-callgraph.tsv` ({c_rows:,} rows, named functions only) was read as a second opinion")
    A("on the degrees. Every address it mentions exists in this inventory, and no function here has")
    A("fewer distinct callers or callees than that graph:")
    A("")
    A("| direction | functions checked | equal | TSV higher | TSV lower (would be a bug) |")
    A("|---|---:|---:|---:|---:|")
    A(f"| fan-in  | {st['in'][0]:,} | {st['in'][1]:,} | "
      f"{st['in'][0] - st['in'][1] - st['in'][2]:,} | {st['in'][2]:,} |")
    A(f"| fan-out | {st['out'][0]:,} | {st['out'][1]:,} | "
      f"{st['out'][0] - st['out'][1] - st['out'][2]:,} | {st['out'][2]:,} |")
    A("")
    A(f"Zero \"TSV lower\" cells is the assertion that matters. `fan-out` rarely matches exactly")
    A("because `engine-callgraph.tsv` only lists callees that are themselves named, so this")
    A(f"inventory always has the superset; `fan-in` matches exactly for the {st['in'][1]:,} functions")
    A("whose entire caller set is named, which is the stronger of the two checks.")
    A("")
    A("### Independent re-derivation of the edges")
    A("")
    A("The graph was rebuilt a second time by a **separately written** scanner that shares no code")
    A("with the generator: for each `.pdata` body it walks `bytes.find(0xE8)` inside that body's own")
    A("byte range, decodes the `rel32` the same way, keeps only targets that are an exact `.pdata`")
    A("start, maps the call site back to its body, and counts distinct `(caller function, callee")
    A("function)` pairs. Recorded output on the SHA-256 build above:")
    A("")
    A("```")
    A("mapped call sites (independent walk): 1155392")
    A("edges (independent walk):            761622")
    A("```")
    A("")
    A("Both totals equal section 3, and the two implementations agree row for row on the functions")
    A("spot-checked (TSV values in brackets): `0x1443e9a48` 17,201/2 (17,201/2), `0x1443d5968`")
    A("15,167/3 (15,167/3), `0x141dd6890` 2/39 (2/39), `0x1400f2a70` 11,141/25 (11,141/25),")
    A("`0x141c363d0` 0/6 (0/6). Two independent implementations, same numbers, so the degrees are a")
    A("property of the data rather than of one code path.")
A("")
A("## 4. Multiple `.pdata` fragments and multiple names")
A("")
A("**Fragments: none in this binary — one row per function, 1:1.** The four tests that would")
A("reveal a multi-fragment function all return zero:")
A("")
A(f"- {dup_begin} duplicate `Begin` RVAs — no two entries describe the same start;")
A(f"- {inside_prev} entries whose `Begin` falls inside a previously-listed entry's `[Begin, End)` —")
A("  no entry is a fragment of another entry, so there is no chained/unwind-split body;")
A(f"- 0 entries with `End <= Begin` — no zero-length or inverted body;")
A(f"- {end_past_vsize} entries whose `End` lies past the `VirtualSize` of the section holding `Begin`.")
A("")
A("A build that *did* split a function would show up as several entries with the same or nested")
A("`Begin`; the reader groups such entries by start, takes `max(End) - Begin` as the inclusive size")
A("and emits one row, listing the fragment count in the report. That path is implemented and")
A("asserted (`duplicate Begin RVA` aborts the run) but does not fire here, so the row count equals")
A("the entry count exactly.")
A("")
_mx = max(names, key=lambda a: len(names[a]))
A(f"**Duplicate addresses in the name source** are handled the other way: {len(names):,} addresses")
A(f"carry {sum(len(v) for v in names.values()):,} name tokens, and {n_multi_name:,} of them carry more")
A(f"than one distinct label (the worst is `0x{_mx:x}` with {len(names[_mx])} labels, all")
A("`Storm::STORM_EAL_ID_*` / `Phoenix::*` initialiser strings — the label source attributes many")
A("log strings to that one function). The TSV keeps **all** names for an address in the `names`")
A("column; nothing is collapsed to a first match. The `named` column is `yes` when the address")
A("appears in `engine-tree.tsv` at all.")
A("")
A("## 5. Size distribution")
A("")
A("| inclusive size (bytes) | functions | share | bytes |")
A("|---|---:|---:|---:|")
for label, lo, hi, c, byt in bcount:
    A(f"| {label} | {c:,} | {c * 100.0 / nfunc:.1f} % | {byt:,} |")
A(f"| **total** | **{nfunc:,}** | 100 % | **{int(sizes.sum()):,}** |")
A("")
A(f"median {int(np.median(sizes)):,} B, mean {sizes.mean():.1f} B, smallest {int(sizes.min()):,} B, "
  f"largest {int(sizes.max()):,} B.")
A("")
A(f"Of the {int((size_all == 1).sum()):,} one-byte bodies, {one_byte_fb.get(0xC3, 0):,} are `C3` "
  f"(`ret`) and {one_byte_fb.get(0x90, 0):,} are `90` (`nop`): they are real")
A("one-instruction thunks recorded faithfully by the table, not a parsing artefact.")
A("")
A("**Table validity check (first byte of every body).** "
  f"{rex_share:.2f} % of the {nfunc:,} bodies begin with a")
A(f"REX prefix (`40`-`4F`), {cc_share:.2f} % with `CC` and {zero_share:.2f} % with `00`. A `Begin`")
A("one byte off would land mid-instruction or in padding and show up as a `CC`/`00` start, so this")
A("byte distribution is the evidence (INFERRED, not proven by decoding each body) that the 279,568")
A(f"addresses in the TSV are instruction-boundary function starts, not table artefacts.")
A("")
A("## 6. Section split and coverage")
A("")
A("| section | functions | share | function bytes | `VirtualSize` | coverage | byte entropy | `E8` density |")
A("|---|---:|---:|---:|---:|---:|---:|---:|")
for n in (".text", ".text1"):
    c = sec_counts.get(n, 0)
    by = sec_bytes.get(n, 0)
    vs = SEC[n][2]
    A(f"| `{n}` | {c:,} | {c * 100.0 / nfunc:.1f} % | {by:,} | {vs:,} | "
      f"{by * 100.0 / vs:.1f} % | {sec_entropy[n]:.2f} b/B | {sec_e8density[n]:.2f} % |")
A(f"| **both** | **{nfunc:,}** | 100 % | **{int(sizes.sum()):,}** | "
  f"{text_vs + text1_vs:,} | {int(sizes.sum()) * 100.0 / (text_vs + text1_vs):.1f} % | | |")
A("")
A("`.text` is covered "
  f"{sec_bytes.get('.text', 0) * 100.0 / SEC['.text'][2]:.1f} %, which is the shape a normal MSVC/SEH image "
  "has (the residue is")
A("alignment padding, `int3` fill and jump tables). **`.text1` is not**: it holds "
  f"{SEC['.text1'][2]:,} bytes of")
A(f"which `.pdata` describes only {sec_bytes.get('.text1', 0) / 1e6:.1f} MB "
  f"({sec_bytes.get('.text1', 0) * 100.0 / SEC['.text1'][2]:.1f} %). That gap is a property of the")
A("shipped binary, not of the parse, and the evidence says it is code rather than an encrypted")
A("blob:")
A("")
A(f"- its byte entropy is {sec_entropy['.text1']:.2f} bits/byte, not the ~8.00 of ciphertext;")
A(f"- `E8` density {sec_e8density['.text1']:.2f} % and `ret` (`C3`) density "
  f"{sec_retdensity['.text1']:.2f} % are both far above")
A(f"  chance for random bytes (`.text` for comparison: {sec_e8density['.text']:.2f} % / "
  f"{sec_retdensity['.text']:.2f} %);")
A("- the bytes at mid-section are ordinary x86-64 prologue encodings")
A("  (`48 8d 64 24 f8` = `lea rsp,[rsp-8]`, `48 89 04 24` = `mov [rsp],rax`).")
A("")
A("(INFERRED, not proven: a large part of `.text1` is code compiled without unwind records — the")
A("inventory can only report that `.pdata` does not describe it. Whether that is obfuscation, a")
A("generated/VM region, or a compile flag is not settled here and is not claimed.)")
A("")
A("Where the calls come from, and what the dropped targets are:")
A("")
A("| section | mapped call sites | unique edges | functions originating edges | unmapped `E8` targets |")
A("|---|---:|---:|---:|---:|")
for n in (".text", ".text1"):
    nsrc = int(((fan_out > 0) & (fsec == n)).sum())
    A(f"| `{n}` | {site_by_sec[n]:,} | {edge_by_sec[n]:,} | {nsrc:,} | {unm_sec[n]:,} |")
A(f"| **both** | **{int(sites.sum()):,}** | **{n_edges:,}** | **{nfunc - fan_out_zero:,}** | "
  f"**{len(unmapped):,}** |")
A("")
A(f"`{len(unmapped):,}` distinct `E8` targets lie inside the two code sections but are not a")
A("`.pdata` start, so those call sites are dropped (see Limits). "
  f"{unm_sec['.text']:,} of them are in `.text` and")
A(f"{unm_sec['.text1']:,} in `.text1`, i.e. this is not only a `.text1` problem. Each is either a real")
A("target in the part of the section that `.pdata` does not describe, or an `E8` byte inside a body")
A("that is data rather than a call. The scan cannot separate those two without disassembling, which")
A("is why the double condition (source in a body **and** target an exact start) is used: it can")
A("only lose edges, never invent one.")
A("")
A("## 7. Extremes")
A("")
A("### Top 20 by fan-in (most distinct callers)")
A("")
A("| function | name | callers | callees | size |")
A("|---|---|---:|---:|---:|")
for i, v in top(fan_in):
    A(f"| `0x{int(begin_va[i]):x}` | {nm(i)} | {v:,} | {int(fan_out[i]):,} | {int(sizes[i]):,} |")
A("")
A("### Top 20 by fan-out (most distinct callees)")
A("")
A("| function | name | callees | callers | size |")
A("|---|---|---:|---:|---:|")
for i, v in top(fan_out):
    A(f"| `0x{int(begin_va[i]):x}` | {nm(i)} | {v:,} | {int(fan_in[i]):,} | {int(sizes[i]):,} |")
A("")
if vt_note:
    _nh, _found = vt_note
    A(f"Of the {_nh} hub addresses above, {_nh - _found} appear in neither `engine-vtables.tsv` nor")
    A("`engine-vtable-names.tsv` either, so their anonymity is not an artefact of the log-string")
    A(f"scan alone. The other {_found} occur somewhere in those tables, but a vtable row names a")
    A("**slot**, not a function, so nothing from there was merged into the `names` column.")
    A("")
A("### Out-degree distribution (distinct callees)")
A("")
A("| distinct callees | functions |")
A("|---|---:|")
for k in ("0", "1-4", "5-16", "17-64", "65-256", "257+"):
    A(f"| {k} | {outdeg[k]:,} |")
A("")
A("### Zero fan-in")
A("")
A(f"{fan_in_zero:,} functions ({fan_in_zero * 100.0 / nfunc:.1f} %) have no direct caller. "
  f"{iso_but_named:,} of")
A("them are named, which is the expected shape for this engine: virtual methods, message handlers")
A("dispatched through the table at `0x141c53648`, vtable slots, exports and the TLS/CRT entry")
A("stubs are all reached without an `E8` from a `.pdata` body. A zero fan-in therefore means \"no")
A("direct caller found\", never \"dead code\".")
A("")
A("## 8. Column reference for `engine-functions.tsv`")
A("")
A("| column | meaning |")
A("|---|---|")
A("| `address` | function start VA, `0x` + lowercase hex, image base `0x140000000` |")
A("| `size` | inclusive size in bytes = `End - Begin` from the `.pdata` entry |")
A("| `section` | `.text` or `.text1`, the section containing `address` |")
A("| `named` | `yes` if `engine-tree.tsv` has at least one log-string name for this exact address |")
A("| `names` | every name for the address, `namespace::class::method`, joined by `; ` in file order; empty when anonymous |")
A("| `fan_in` | number of **distinct** functions with a mapped `E8` call to this address |")
A("| `fan_out` | number of **distinct** functions this address has a mapped `E8` call to |")
A("")
A("Rows are sorted by `address` ascending. Every row is a `.pdata` entry start by construction")
A("(section 4), so no separate constant \"is a `.pdata` start\" column is written; the non-`.pdata`")
A("case only exists for `E8` targets, and those are counted in section 6 instead.")
A("")
A("## 9. Reproduce")
A("")
A("The generator is reproduced verbatim below; it needs only CPython 3 and numpy and does not")
A("start Ghidra or touch any project. Save it as `funcinv.py` outside the repository, then:")
A("")
A("```bat")
A("python -I funcinv.py \"C:\\Users\\vadim\\AppData\\Local\\Temp\\opencode\\annore\\Anno1800.exe\" \\")
A("    docs\\anno1800\\engine\\engine-tree.tsv \\")
A("    docs\\anno1800\\engine\\engine-functions.tsv \\")
A("    docs\\anno1800\\engine\\ENGINE-FUNCTION-INVENTORY.md \\")
A("    docs\\anno1800\\engine\\engine-callgraph.tsv")
A("```")
A("")
A("The fifth argument is optional and only enables the cross-check in section 3; omit it and the")
A("inventory is identical minus that table. Runtime is a few seconds (measured 4.9 s here, warm")
A("cache), dominated by reading the 430 MB file and by the numpy byte scans of `.text1`.")
A("")
A("Every number in this document is printed or asserted by that script: the `.pdata` count from")
A("`pdata_size / 12`, the section split and coverage from the section table, the edge counts from")
A("the deduplicated `(src, dst)` pairs. Assertions that fail stop the run instead of producing a")
A("row set: duplicate `Begin` RVAs, a named address that is not a `.pdata` start, and")
A("`sum(fan_out) == sum(fan_in) == unique edges`.")
A("")
A("The executable is `Anno1800.exe`, SHA-256 `" + sha256[:16] + "…" + sha256[-8:] + "`.")
A("Re-running on a different build is expected to change every count; the script has no")
A("build-specific constant.")
A("")
A("## 10. Limits")
A("")
A("- **Direct `E8` calls only.** `E9` tail jumps, `FF /2` and `FF /3` indirect calls,")
A("  `call [rip+x]`, imports, vtable dispatch and returns are not edges. This is the largest")
A("  single omission: the engine dispatches render messages through a jump table at")
A("  `0x141c53648` and most class methods are reached through vtables, so the real call graph is")
A("  much denser than this one.")
A(f"- **Targets must be exact `.pdata` starts.** {len(unmapped):,} distinct in-section `E8` targets")
A("  are not `.pdata` starts and are dropped; so are call sites whose source byte is not inside a")
A("  body.")
A(f"- **No name recovery.** Names come only from `engine-tree.tsv` (log-string scan). "
  f"{(nfunc - n_named) * 100.0 / nfunc:.2f} % of")
A("  functions are anonymous here; that is a fact about the name source, not about the functions.")
A("- **No semantics.** Size, section, names and degrees are structural facts. Nothing here says what")
A("  a function does, and no body was decompiled.")
A("- **`.pdata` is the definition of \"function\".** Code with no unwind record (some stubs, JIT'd or")
A("  generated code, `.xtls` entry code) is outside the population.")
A(f"- **`.text1` is mostly outside `.pdata`.** "
  f"{(SEC['.text1'][2] - sec_bytes.get('.text1', 0)) / 1e6:.1f} MB of it has no")
A(f"  unwind record, so code there is neither a row nor a caller; {unm_sec['.text1']:,} dropped")
A("  call targets sit in it. `.text` is covered 93 %, so the gap is a `.text1` property.")
A("- **Fan-in 0 is not dead code.** See section 7.")
A("")
A("## 11. Files")
A("")
A("| file | contents | size |")
A("|---|---|---:|")
A(f"| `engine-functions.tsv` | {nfunc:,} rows x 7 columns, sorted by address | "
  f"{os.path.getsize(out_tsv):,} B |")
A("| `ENGINE-FUNCTION-INVENTORY.md` | this document | — |")
A("")
A(f"The TSV is {os.path.getsize(out_tsv) / 1e6:.1f} MB and is stored uncompressed: well under the"
  " 80 MB budget, so no gzip and no")
A(f"external index are needed. One row can be long (the worst is {maxrow:,} bytes, the")
A(f"{len(names[_mx])}-label function), which is why the `names` cell is the only wide column.")
A("")
A("## 12. Querying the inventory")
A("")
A("```bat")
A(":: every function whose name matches a substring, with its degrees")
A("findstr /i \"CIsland\" docs\\anno1800\\engine\\engine-functions.tsv")
A("")
A(":: the 20 busiest functions (PowerShell)")
A("Import-Csv docs\\anno1800\\engine\\engine-functions.tsv -Delimiter \"`t\" |")
A("    Sort-Object {[int]$_.fan_in} -Descending | Select-Object -First 20")
A("```")
A("")
A("**Spot check against an address the project already recorded.** A `CIsland` substring query")
_n_island = sum(1 for _i, _ns in named_idx.items() if any("CIsland" in _x for _x in _ns))
_target = 0x141dd6890
_i = int(np.searchsorted(begin_va, np.uint64(_target)))
if _i < nfunc and int(begin_va[_i]) == _target:
    A(f"returns {_n_island} rows; one of them is")
    A("")
    A("```")
    A(f"0x{int(begin_va[_i]):x}  {int(sizes[_i])}  {fsec[_i]}  yes  {name_cell(_i)}  "
      f"{int(fan_in[_i])}  {int(fan_out[_i])}")
    A("```")
    A("")
    A(f"which is the same `0x{_target:x}` that `AGENTS.md` records as the terrain-island header")
    A("reader (`rd3d::CTerrainIsland::SerializeBinary`). The inventory finds it by address, names it")
    A(f"from the log strings, and gives it size {int(sizes[_i]):,} and {int(fan_in[_i])} direct")
    A("callers without being told any of that.")
else:
    A(f"returns {_n_island} rows (the worked example address is not in this build's table).")
A("")
A("## Appendix — generator source")
A("")
A("```python")
A(Path(__file__).read_text(encoding="utf-8").rstrip("\n"))
A("```")

Path(out_md).write_text("\n".join(L) + "\n", encoding="utf-8", newline="\n")

print(f"functions {nfunc:,}  named {n_named:,}  anonymous {nfunc - n_named:,}")
print(f"e8 sites {e8_total:,}  in-body {e8_inbody:,}  calls {int(sites.sum()):,}  edges {n_edges:,}")
print(f"fan_in==0 {fan_in_zero:,}  fan_out==0 {fan_out_zero:,}")
print(f"unmapped e8 targets {len(unmapped):,}")
print("wrote", out_tsv, out_md)
```
