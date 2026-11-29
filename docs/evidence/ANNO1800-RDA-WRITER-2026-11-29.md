# Anno 1800 — the RDA archive's function table, decoded and closed (2026-11-29)

Game: **Anno 1800** only. Database: `tools\Anno1800.exe.bndb` (`view_1`, 349,785 functions, `IdleState`;
identity per `ANNO1800-BNDB-COVERAGE-2026-11-29.md` §1). Reader: `tools\annore\bn_step.py` over the Binary
Ninja MCP (`--no-sync`). Shipped bytes: `<game>\maindata\*.rda`. This is evidence: it records what one
session measured and is not edited later; the knowledge lives in `ANNO1800-01-CONTAINERS-FILEDB.md` §2.

Scope: the seven-row table of `ANNO1800-01` §2.1 (the table the user pointed at), its one OPEN row
(`FUN_14007fd40`), and the two OPEN fields it feeds (§2.2 `+0x104`, §2.4 `+0x228`/`+0x22c`).

## 0. Verdict

1. **All seven rows are decided.** Six are readers, re-confirmed at instruction level (§2). The seventh,
   `FUN_14007fd40`, is the **writer** — the save arm of the same stream class — not an open path. §C row 5
   is resolved.
2. **The exe ships a complete single-block RDA writer.** Header 0x318 + one 0x230 entry record + payload
   (optional zlib/XOR) + 0x20 descriptor + `next` chain patch. `ANNO1800-01` §2.6's "No RDA writer in the
   exe" is withdrawn. The **multi-entry** packer is still external: the writer hard-codes `entryCount = 1`,
   while retail blocks hold up to 4,848 entries.
3. **Both OPEN fields close, and neither is a field.** Header `+0x104` is the version string's capacity
   (the `sprintf_s` bound), not a second header field; entry `+0x228`/`+0x22c` are reserved zeros the writer
   never stores and the reader never loads — 0 non-zero in **1,147,414** shipped records.
4. **`+0x220` is the modification time**, confirmed by the writer (it stores the source file's stat time
   there, `0x140076aa3`), which settles the §2.4-vs-§8 field-order disagreement in favour of §2.4 and
   `RdaDirectory.cs`.
5. **Whole population:** 38/38 archives, 612,148 blocks, 1,147,414 records, **0 structural deviations**.
   Flag histogram `0`=5,163 / `4`=4 / `8`=606,981; bit 3 is a **tombstone** (one entry, all four data fields
   zero), which reconciles `data10.rda`'s 51,889 records with its 3,536 live files.

## 1. Method

- **DB**: `python -I tools\annore\bn_step.py {decompile|disasm|callers|info|mem} <addr> --no-sync`. Every
  quoted address below is the instruction Binary Ninja disassembles at that VA in `view_1`.
- **DATA**: a read-only walk of all 38 `maindata\*.rda` that seeks to the header, the descriptor chain and
  each block's entry table only — member payloads are never read (≈250 MB of reads over 100 GB of archives).
- Two independent methods agree on every claim kept here: the instructions and the shipped bytes. Where only
  one exists, the claim says so.

## 2. The seven rows, re-read

| row | decisive instructions (BN) | verdict |
|---|---|---|
| `Rda_ReadHeader` `0x140076d80` | `0x140076d95 lea rbx,[rcx+0x98]` / `0x140076d9c mov r8d,0x318` / `0x140076da5 call [rax+0x18]` / `0x140076da8 cmp rax,0x318` / `0x140076df8 lea rdx,[rel 0x145050360]` / `0x140076e04 call sub_14004e8b0` (wstring compare after `sub_14004f460` widens the header's bytes) | CONFIRMED reader: reads 0x318 into `+0x98`, compares the version, then `+0x400 = [header+0x310]` |
| `Rda_NextBlock` `0x140076ea0` | `0x140076ebd call [rax+0x30]` (size) / `0x140076ec0 cmp rdi,rax` / `0x140076ec3 je 0x140076f67` (terminate) / `0x140076ee2 mov r8d,0x20` / `0x140076eeb call [rax+0x18]` / `0x140076eee mov rax,[rbx+0x3d8]` / bounds `0x140076f26` (count ≤ 0x989680), `0x140076f33`/`0x140076f3c` (sizes ≤ 0xffffffff) | CONFIRMED reader: 32-byte descriptors, terminate when cursor == size |
| `Rda_LoadBlock` `0x140076f80` | `0x140076fe7 call [rax+0x28]` (tell) / `0x140076fea mov rdx,-0x20` / `0x140076ff4 sub rdx,[rbx+0x3c8]` / `0x140076ffb add rdx,rax` / `0x140077001 test byte [rbx+0x3c0],4` / `0x140077008 lea rbp,[rdx-0x10]`+`0x14007700c cmove` / `0x140077016 call [rax+0x20]` (seek) / `0x140077029 call [rax+0x18]` (read) / `0x140077040 call sub_14006ba80` (XOR) / `0x14007705f call sub_140093560` (zlib) / `0x140077075 call sub_140091830` | CONFIRMED reader: `tell()−0x20−csize`, `−0x10` more on bit 2; XOR then zlib |
| `CArchive_ReadDirectory` `0x14007e480` | `0x14007e6bf imul r14,rax,0x230` / `0x14007e7de mov r9,[r14+0x220]` / `0x14007e862 call sub_14009f700` (trie insert, `[r13+0x28]`) / probe `0x14007e8bf mov r8d,0x104` / `0x14007e8eb cmp rbx,0x104` / `0x14007e909 call strncmp` against `0x145050360`; the three reader calls at `0x14007e648`, `0x14007e65a`, `0x14007e674` | CONFIRMED reader; the older Ghidra `FUN_1443f7b00` is the CRT `strncmp`. Direction is read: its callers are the mount paths (`0x14007f6ad`, `0x14007fb5b`, `0x1400e10a6`) |
| `CArchive_Mount` `0x14007f5f0` / `MountEx` `0x14007f870` | lookup `sub_140080f30`, miss → `sub_14007c8d0` stream + `sub_14007e480` directory + recursion into itself; identical shape in `0x14007f870` | CONFIRMED: lazy mount |
| `CFileIO_Open` chain | `0x1400757a0` stores the path/flags and calls `sub_14007ee90`; `0x1400758d0` calls `sub_14007c430` and logs `u"Failed to open file %ls"` / `u"Failed to open file mapping for file %ls"`; `0x14007c430` calls `0x5e514b2` with `0x80000000` / disposition 3 / `0x8000080` (CreateFileW shape) | CONFIRMED: OS open, optionally mapped; no decode in any of the four |
| `FUN_14007fd40` | §3 | **CONFIRMED writer** |

## 3. The writer chain (`FUN_14007fd40`, §C row 5)

The caller decides the direction before any inference: `FUN_14007f3e0` writes `u"WRITE (R): '"` to the log
and then calls `FUN_14007fd40` at `0x14007f551`. It has **138** callers (`bn_function_callers`), among them
`sub_14009c9a0`, the blob writer that opens with `0x14007ee90` and writes with the same `0x5e51516` thunk.

| step | instruction | effect |
|---|---|---|
| construct stream | `0x14007ff01 call sub_140076290` | vtable `0x145050388` object |
| open target | `0x14007ff98 call sub_14007ee90`; `0x14007ffa5 test dword [rbp+0x8],0x10000000` | open for output; when that bit is set the function returns 0 before writing |
| fresh header | `0x140080124 lea r9,[rel 0x145050360]` (magic) / `0x14008012b lea r8,[rel 0x14504e2f0]` (`"%s"`) / `0x140080132 mov edx,0x104` / `0x14008013b call sub_14004bc80` | `sprintf_s(header, 0x104, "%s", "Resource File V2.2")` into a zeroed 0x318 buffer |
| write header | `0x140080144 mov r8d,0x318` / `0x140080152 call [rax+0x10]` | 0x318 bytes through the write slot |
| block init | `0x1400766fb mov [rcx+0x3c0],r8d` / `0x140076702 mov [rcx+0x3c4],1` / `0x14007670c`/`0x140076717` = `0x230` / `0x140076779 mov ecx,0x230` | descriptor fields at `+0x3c0`, one entry record |
| entry | `0x140076a6c call sub_140077f20` (`swprintf_s(entry,0x104,L"%ls",path)`) / `0x140076a97 call sub_140080e20` → `0x140076aa3 mov [rcx+0x220],rax` / `0x140076b04` `+0x208` / `0x140076b12` `+0x210` / `0x140076b20` `+0x218` | path, mtime, offset, csize, usize |
| payload | `0x140076ccd call sub_140166360` (deflate) / `0x140076d21 call sub_14006ba30` (XOR, seed `0x71c71c71`) / `0x140076c29`, `0x140076d3d` `call [rax+0x10]` | optional zlib/XOR, then write |
| descriptor + chain | `0x14008021d call [rax+0x10]` (8 B) / `0x140080247 call [rax+0x10]` (0x20 B) / `0x140080296 call [rax+0x10]` (8 B) | patch previous `next`, write descriptor, set its `next` = EOF |

Write slot: vtable `+0x10` → `0x140074950` → `0x140074960` (`WriteFile` on `+0x58`, logs
`u"Error writing to %ls"`). The read slot is `+0x18` → `0x140074c90`.

**What is not claimed:** that the shipping game writes `.rda` at runtime. The writer is reachable plumbing;
no caller of the save dispatcher was traced to a game feature in this session.

## 4. Shipped-data check

```
python -W ignore tools\annore\rda_verify_layout.py "<game>\maindata"
```

```
archives      38
blocks        612148  (live 5167, tombstone 606981; flags {0: 5163, 4: 4, 8: 606981})
records       1147414  (live 540433, tombstone 606981)
entry +0x228/+0x22c non-zero: 0
live entries with offset 0: 39
deviations    0
RESULT        PASS
```

- Every block: `usize == count * 0x230`, payload at `desc − csize` (`−0x10` on bit 2), chain terminates at
  EOF, no block sets bit 0 or bit 1.
- Every record: UTF-16 path in the first 520 bytes, then `+0x208` offset, `+0x210` csize, `+0x218` usize,
  `+0x220` mtime; `+0x228`/`+0x22c` are zero in all 1,147,414.
- The 39 live offset-0 records are **empty files** (`__init__.py`, csize = usize = 0, real mtime), not damage.
- `data8.rda`'s 4 bit-2 blocks carry 10,458 entries; the 16-byte sub-header at `desc−0x10` holds
  `qword0` = distance back **and** byte count read (`0x1400770a3 sub rbp,[rdi]`, `0x1400770be mov r8,[rdi]`),
  `qword8` = size.
- **Tombstones.** `data10.rda`: 51,889 records, 48,353 bit-3 blocks × 1 entry = 3,536 live files, which is
  exactly the census row for `data10` in `ANNO1800-01` §1. Of those 48,353 tombstoned paths, 1 is still live
  in `data0..data9`; the other 48,352 name paths no shipped lower archive holds (removed in earlier builds).
  So the tombstone marks a *deleted record*: of those 48,353 paths, 1 is still live in `data0..data9` and
  48,352 are in no archive at or below `data9`. It is not necessarily a live shadow.
- **Not a container property:** unique live paths (443,854) do not equal the 436,789 live `.rda` files of the
  census, because the live-file set is `file.db`'s overlay result (its own deleted flag and archive
  precedence). That reconciliation is `file.db`'s job (§3), not this container format's.

## 5. Documents changed

`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md`: §2.1 (row + lead-in), new §2.1a (writer chain), §2.2
(`+0x104`), §2.3 (flag bits), new §2.3a (flag population, tombstones, resident blocks), §2.4
(`+0x220` order, `+0x228`/`+0x22c` reserved), §2.5 (bit-2 row), §2.6 (rewritten), §2.7 (write slot, 138
callers, read-direction of `0x14007e480`), §C row 5 (resolved).

## 6. Reproduce

```powershell
python -I tools\annore\bn_step.py triage
python -I tools\annore\bn_step.py decompile 0x14007fd40 600 --no-sync
python -I tools\annore\bn_step.py disasm    0x14007fd40 900 --no-sync
python -I tools\annore\bn_step.py disasm    0x140076a10 260 --no-sync
python -I tools\annore\bn_step.py disasm    0x1400766e0  60 --no-sync
python -I tools\annore\bn_step.py callers   0x14007f3e0 --no-sync
python -I tools\annore\bn_step.py mem 0x145050360 64
python -W ignore tools\annore\rda_verify_layout.py "<game>\maindata"
```
