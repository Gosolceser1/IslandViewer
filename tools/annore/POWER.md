# ghidra.ps1 — deeper analysis commands and roadmap

Written 2026-11-07, after a session that kept hitting the same five walls on `Anno1800.exe`. Each
new command targets one of them and was tested on an answer that was already known.

## Walls and the command that removes each

| wall seen in practice | command | tested on (known answer) |
|---|---|---|
| Function bodies are 1 byte (code never disassembled), so the reference table is empty: `xref SlopeScatteringFactor` returned 0 although `0x141c6e030` uses it | `recover <addr>`: `DisassembleCommand` by flow over the candidate extent + `CreateFunctionCmd.fixupFunctionBody`, then lists the body's references | `0x141c6e030` → ambient key strings |
| Vtables sit in executable `.xtext`, and `scan_refs` only looked for qword pointers in data sections, so `callers`/`xref` missed every virtual call | `refs <addr>`: Ghidra refs + rel32/RIP/imm encodings + **qword slots in every block**, merged per site; `.pdata` entries are flagged and not counted | `0x141da35c0` → slot `0x1451fbe38` in `.xtext`; `0x159b38c4c` flagged `.pdata` |
| A callee with no prototype gets no P-code inputs, so `powf`'s arguments vanished from the C view | `callargs <func> [callee]`: P-code arguments (traced through COPY/CAST/arith/LOAD) **and** the last raw writes to RCX/RDX/R8/R9/XMM0-3 before each call | `0x141da2ef0` / `powf` → `XMM0 ← [RBX+0x80c]`, `XMM1 ← XMM6` (2.2) |
| Field maps of packers were read off the decompile by hand | `stores <func>`: every P-code STORE as `[base+off] ← expression` | `0x141da2ef0` → the full cbScattering formulas (`+0xdc = cam+0x14 / cam+0x144`, `+0xec = 1/(h+1)`, …) |
| Constants were found with ad-hoc byte scanners; one had a JPype bug (a Python bytearray passed to `getBytes` is not filled) | `fsearch <value> [tol]`: aligned float32/float64 over initialized blocks via a Java `byte[]` | `2.2` → `0x14550da78` (`.xtext`), the literal `FUN_141da2ef0` loads |
| Formulas were evaluated by hand | `emu <func> [REG=val]`: `EmulatorHelper` from the entry to a sentinel return address; prints RAX and XMM0 | `0x144999cf0` (cos) with XMM0 = 0.085 |

### Walls removed 2026-11-24 (Anno 1800, Ghidra 12.3-DEV)

| wall seen in practice | command | tested on (known answer) |
|---|---|---|
| Decompiling an address inside a body made up a function there (every function is a 1-byte stub, so `--create` defined one mid-stream); agents looked up `.pdata` by hand | `entry <addr>` (no JVM, `pe_unwind.py`): the RUNTIME_FUNCTION holding the address, chained unwind entries (`UNW_FLAG_CHAININFO`) followed to the parent. `decomp` now redirects a mid-body address to that entry and says so | `0x141ebd265`→`0x141ebca50`, `0x141ddeb3c`→`0x141dde390`, `0x141cd5221`→`0x141cd51d0`, `0x141ddc98b`→`0x141ddc8f0`, `0x140ab200e`→`0x140ab1fa0`, `0x141ddce1a`→`0x141ddcd00`, `0x141e919e3`→`0x141e919c0`; leaf `0x1442bffd0` (CRC-32) has no entry, as x64 leaves need no unwind data |
| `disasm <start> 12` failed ("start must be below end") | `disasm <start> <len>` (a second number below the start is a byte count) and `disasm <addr>` (its whole `.pdata` chunk) | live (deepseek): `disasm 1441034c0 24` → 24 bytes; `disasm 14422aa50` → chunk `[0x14422aa50, 0x14422ac74)`, lines `[in 0x14422aa50]`; `disasm 14006bf20` → refused, no `.pdata` |
| Finding the engine code for a data field cost a Ghidra session per name | `whereis <name>` (no JVM): reads `docs/anno1800/readers/data/ANNO1800-DATA-EXE-INDEX.tsv` from `data_exe_index.py` — the name's string, each `LEA` that loads it, and the call after it | `MinY` → `0x141ddeb32` → `0x140099860`; `DiffTexFileName` → `0x141cd5221` → `0x14009da60` |
| A stale install or interpreter was invisible | `info` prints the Ghidra version/release and install path, the Python version, the pyghidra version and the interpreter path | live (deepseek): `ghidra 12.3 DEV`, `python 3.15.2 pyghidra 3.3.0`, both paths |
| `pe` and `find` ran the PATH `python`, which has no `pefile` | both use the pinned venv (`ghidra-py315`) | `pe` → `Anno1800.exe`, 430,808,600 bytes |

| `decomp --create` on a 6-byte thunk (`MOV RCX,[RDX]; JMP 0x1443d6124` at `0x14006bf20`) showed the CRT routine at the jump target as the thunk's body | before creating a function at an address with no `.pdata` entry, `tail_jump_target` (capstone, ≤6 straight-line instructions ending in a direct `JMP`) detects a thin thunk; `decomp` prints `thunk ... decompiling the jump target` and decompiles the target as itself | detector on the exe bytes: `0x14006bf20` → `0x1443d6124`; no false thunk for `0x1442bffd0`, `0x1441037a0`, `0x141ebca50`. The JVM path is not yet run live |

Live check by deepseek on the real exe, 2026-11-24 (his session, Ghidra 12.3-DEV): `entry 0x1e503a6` →
`ENTRY 0x1e50380` (chained); `entry 0x1441037a0`/`0x1442bffd0` → not covered (exit 1); `decomp 0x1440d10d8`
→ redirected to `0x1440d1030`; `decomp 0x1441037a0 --create` → the PHX kind dispatch; `disasm 1441034c0 24`
and `disasm 14422aa50` → as designed; `disasm 14006bf20` → clean refusal; `info` → `ghidra 12.3 DEV`,
`python 3.15.2 pyghidra 3.3.0`; `whereis --raw data/ui/studio/generated/{}` → `0x1454cfbf8` and its
`{}scene`/`{}sceneconsole` siblings. One failure, the thunk case above. It predates the 2026-11-24 changes (the old wrapper gave the same 25-line body at 22:31, before the edits at 22:51) and is now fixed (detector-tested only).
`entry` exits 1 when nothing covers the address; scripts must check the exit code.

Not yet available for the 12.3 projects: the inventory (`find` needs `inventory` to have run) and the
decompiled corpus (`grep`, `corpus` and the `info` coverage check need `dumpall`). Both are heavy JVM runs.

Listing changes made by `recover` (and by the other commands, which call it) live only in the
running session. Projects open transient (PyGhidra default), so nothing is written to the .gpr/.rep.
Use a private copy (`clone`) when another agent holds the lock.

## Roadmap: capabilities not used yet, ranked by payoff for this binary

1. **D3D12 types from Microsoft's DirectX-Headers.** Parse `d3d12.h` with Ghidra's C parser into a
   `.gdt`, then type the `ID3D12GraphicsCommandList` / `ID3D12Device` vtable calls. Every
   `call [rax+0x48]` in the renderer becomes a named API call (`SetGraphicsRoot32BitConstants`, …).
   Sources: Microsoft DirectX-Headers; clearbluejar's GDT walkthrough.
2. **Vtable-driven class recovery without RTTI.** RTTI names are obfuscated here, so
   `RecoverClassesFromRTTIScript` cannot help. `refs` + `vtable` already find slots; the next step
   is grouping functions by shared vtables and constructor writes (the OOAnalyzer / Marx approach).
3. **One-shot targeted analyzers.** Run Create Address Tables (memory-heavy as a whole-program pass)
   and Decompiler Parameter ID on a single recovered range instead of the whole program, to
   recover switch tables and prototypes. The Aggressive Instruction Finder has many false positives,
   so use it only on bounded ranges, never program-wide.
4. **Version Tracking / BSim.** Exact-function correlators can port names from another build of the
   same engine when one is available. BSim (H2 database, `bsim generatesigs`) clusters similar
   functions, e.g. the 26 renderers and 19 pass classes listed in AGENTS.md.
5. **Debugger traces.** Ghidra's debugger records live sessions (dbgeng on Windows) into a Trace
   database. AGENTS.md forbids breaking inside the render loop, so this is limited to
   non-breaking, read-only snapshots. A TTD trace is replayable offline, but Ghidra import of TTD
   traces was not confirmed.

## Sources

* DisassembleCommand API — https://ghidra.re/ghidra_docs/api/ghidra/app/cmd/disassemble/DisassembleCommand.html
* HighFunction API — https://ghidra.re/ghidra_docs/api/ghidra/program/model/pcode/HighFunction.html
* Call-parameter tracing script — https://github.com/PAGalaxyLab/ghidra_scripts/blob/master/trace_function_call_parm_value.py
* NSA Ghidra discussion on P-code call inputs — https://github.com/NationalSecurityAgency/ghidra/discussions/5147
* EmulatorHelper — https://ghidra.re/ghidra_docs/api/ghidra/app/emulator/EmulatorHelper.html
* BSim intro — https://ghidra.re/ghidra_docs/GhidraClass/BSim/BSimTutorial_Intro.html
* Aggressive Instruction Finder — https://ghidra.re/ghidra_docs/api/ghidra/app/plugin/prototype/analysis/AggressiveInstructionFinderAnalyzer.html
* Version Tracking guide — https://www.lrqa.com/en/cyber-labs/version-tracking-in-ghidra/
* Custom GDTs from Windows headers — https://medium.com/@clearbluejar/everyday-ghidra-ghidra-data-types-creating-custom-gdts-from-windows-headers-part-2-39b8121e1d82
* Microsoft DirectX-Headers — https://github.com/microsoft/DirectX-Headers
* OOAnalyzer paper (class recovery) — https://edmcman.github.io/pres/ccs18.pdf
