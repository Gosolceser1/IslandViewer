# analysis/ — working reverse-engineering artifacts

This folder is for **local analysis databases**, not shipped game data and not part of the viewer.

## `anno1800.bndb`

A Binary Ninja 6 analysis database of
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
(SHA-256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`).

What it gives:

- function boundaries for the native code (about 213k functions);
- call and data cross-references, including virtual calls;
- HLIL (decompiled C) for every analysed function;
- the `sub_…` symbol table and the parsed PE headers.

How it was produced:

1. Binary Ninja 6.0.10905 (Free), `File → Open` the installed `Anno1800.exe`.
2. Wait for the analysis to reach 100% (Phase 3 is the bulk; the item count grows during
   recursive descent).
3. `File → Save As` → `analysis/anno1800.bndb`.

Rules:

- **Do not treat the database as evidence.** It is a tool state. Every claim still cites the
  installed bytes, the shipped data, or an instruction (`tools/annore/re/exe_bytes.py`).
- BN's **symbol/annotation text is not authoritative** on this binary: it mislabels some
  exports (`PyInit_TextSources`, `PyInit_Anno6`), some data globals (off by +8), and some
  helper names. **Inline string hints are also unreliable**: on `sub_1400e0db0` BN annotates
  `0x145051040` as `properties.xml` and `0x145052520` as `templates.xml`, where the bytes are a
  format string and binary data; the real operands are `0x145055280` and `0x145055220`
  (`ENGINE-BOOT-ORDER.md` §1.3). Its **disassembly and HLIL are sound**; verify addresses against
  the PE export table or `docs/anno1800/engine/engine-exports.tsv`, and verify string operands by
  decoding `qword[address]` or the UTF-16 payload yourself.
- BN's **frame and type display can also be wrong**, so re-read the bytes before quoting either:
  on `0x1400808c0` it shows `sub rsp, 0x30` where the encoding `48 83 ec 50` is `sub rsp, 0x50`, and
  it types the `std::string` argument as `int64_t*` (`ENGINE-BOOT-ORDER.md` §6). Argument *use* is
  reliable; the inferred signature is a guess.
- **The Pseudo-C view drops the base register** when a pointer comes from a loaded global. In
  `VFS_Open 0x140080740` it prints `sub_14007f5f0(nullptr, …)` where the instruction is
  `0x140080873 mov rcx, rsi` with `rsi = qword[0x1462bc1b8]` (the VFS), and prints `*(uint8_t*)0x252`
  for `[rsi+0x252]`. That specific artifact is what produced the wrong "temporary `CArchive`" premise
  recorded in `ENGINE-BOOT-ORDER.md` §9 item 2. For global-dependent call sites, read the disassembly.
- The `.bndb` is large (multi-GB). Keep it local; do not copy it into `docs/`, `src/` or any
  packaged output.
- Reopening the database on another machine needs the same `Anno1800.exe` build; the
  database stores the analysed bytes only if "store file contents" was selected during save.

## Current snapshot

| field | value |
|---|---|
| file | `Anno1800.exe.bndb` (project root while BN holds it open) |
| size | 1.30 GB (1,400,123,392 B) |
| saved | 2026-11-08 16:35 |
| state | **partial** — analysis was at ~86% when saved |

Re-save to `analysis/anno1800.bndb` after the analysis reaches 100%. The database cannot be
queried programmatically on the Free licence (no console/headless API); it is an interactive
tool state.

Companion tooling that does not need Binary Ninja:

- `tools/annore/re/exe_bytes.py` — read or disassemble any VA in the installed exe (Capstone).
- `docs/anno1800/engine/engine-corpus-index.tsv` — address → chunk/line in the 461 MB Ghidra
  decompiled corpus (`%TEMP%\opencode\corpus\all`).
