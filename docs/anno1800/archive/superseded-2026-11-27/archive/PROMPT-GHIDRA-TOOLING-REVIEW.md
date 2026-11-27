# Prompt for Claude — general review of the Ghidra RE tooling

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Paste everything below the line into Claude. It describes the tooling as it exists, the constraints it
runs under, and the specific questions I want answered. It deliberately contains no task-specific
findings, because the goal is a *general* improvement to the harness.

---

## Context

I maintain a reverse-engineering harness for a large Windows game binary and I want a general review
of the harness itself — not of any particular investigation.

**Target:** `Anno1800.exe`, ~430 MB PE, x64, Ghidra 12.2 PUBLIC.

**Environment:** Windows, PowerShell 7, Python 3, Ghidra installed at
`tools\ghidra_12.2_PUBLIC`. Many agent sessions run in parallel against the same machine.

**Architecture** (three files under `tools\annore\`):

- `ghidra.ps1` (~270 lines) — PowerShell entry point. Parses global flags (`--project`, `--program`,
  `--root`, `--corpus-dir`, `--install`), resolves the Ghidra install, then dispatches a command to
  `ghidra_cli.py` via `python`. The `tool` subcommand is a headless `analyzeHeadless` fallback; it
  requires `AnnoTool.java`, which this repo does not ship, so it stops with
  `missing AnnoTool.java` when PyGhidra is unusable.
- `ghidra_cli.py` (~900 lines) — argument parsing and output formatting per command. Every command
  does `with gs.open_session() as s:` and then calls session methods.
- `ghidra_session.py` (~720 lines) — owns the PyGhidra lifecycle. Opens one project/program and
  reuses it; exposes `function_at`, `decompile`, `xrefs_to`, `vtable`, `ptr_strings`, `strings`,
  `strings_matching`, `string_xrefs`, `disasm`, `bytes_at`, `hexdump`, `func_info`,
  `functions_matching`, `create_function_at`.

**Why a persistent session:** `analyzeHeadless` costs 1–3 minutes per question because it re-opens
the 430 MB PE and re-runs analysis. A warm PyGhidra session answers in ~8 seconds. That 10–20×
difference is the whole reason this wrapper exists.

**Projects:** a shared project root with ~28 project copies (`ghproj`, `ghproj_anim`, `ghproj_*`).
Ghidra takes an exclusive `.lock` on a project directory, so parallel agents collide. The wrapper
currently retries the lock for 40 s and then fails with a message telling the agent to pick a
different `--project`. Projects are opened with PyGhidra's default `isTransient=True`, so nothing is
written back to `.gpr`/`.rep`.

**Corpus:** a separate, pre-generated set of decompiled-text dumps (`renderer.c`, `named.c`, plus
index TSVs) with `// ==== 0xADDR name` headers. Grepping these costs a second versus minutes for a
Ghidra run, so the convention is "grep the corpus first". They live in a temp directory that can be
wiped.

**Current command surface:**

```
info                          project / program summary
decomp <addr...>              decompile (--create to define a missing function)
disasm <start> <end>          disassemble a range
xref <addr|term...>           xrefs to an address, or refs to strings matching terms
funcs <addr|pattern>          function info, or a name search
grep <pattern>                grep the decompiled corpus
corpus [named|all|range]      manage/inspect the corpus dumps
vtable <addr> [max]           walk function pointers
ptrstr <addr> [count]         array of char* -> strings
hex <addr> [len]              hex + ASCII dump
const <addr...>               decode a literal as float32/int32/uint32/uint16/float64
role <addr...>                classify a function READER / WRITER / MIXED from its call tree
callees <addr> [--depth N]    walk the call graph downward
callers <addr> [--depth N]    walk the call graph upward
fields <addr...>              extract *(type*)(base + 0xNN) accesses as a table
verify <addr...>              disassemble whole functions to check a decompiled claim
py-query <script.py>|--expr   run arbitrary Python inside the session
namescan / symbolise          recover function names from the binary's own log strings
tool <args...>                headless AnnoTool.java fallback (slow)
```

## What already works well

- The warm session; the 8 s vs 1–3 min difference is decisive.
- `grep` over the corpus before paying for Ghidra.
- Transient project access, so a review can never corrupt the authoritative project.
- Function naming recovered from the engine's own log strings (9,415 strings name 5,121 functions),
  because RTTI in this binary is obfuscated to four-letter codes and there is no PDB.

## Observed failure modes (these are why I am asking)

These are real, repeated failures from actual sessions — not hypotheticals:

1. **Mistaking writers for readers.** A format-string xref frequently points at the *serialiser*,
   not the parser. Four functions were confidently reported as readers when each was a writer or
   unrelated plumbing; each misidentification cost a full investigation cycle before it was caught.
2. **Trusting decompiled C as proof.** One documented "quirk" (a flag selecting a binary-vs-XML code
   path) turned out to be a *read-vs-write* flag when the actual instructions were read. The
   decompiler had produced a plausible but wrong narrative, and a document was written from it.
3. **Context flooding.** Decompiling a large function dumps thousands of lines and evicts the
   surrounding reasoning. There is no slice/line-range/grep filter on `decomp`.
4. **Silent wrong-project analysis.** A project copy existed in which a 2,781-byte function was a
   1-byte stub and no symbols were present. Commands returned confident-looking but meaningless
   results (`role` said UNKNOWN, `fields` found nothing) and the cause was only visible by comparing
   against the corpus.
5. **Lock contention.** Shared project + parallel agents means a query can stall 40 s and then fail.
6. **No verification primitive.** Nothing connects a decompiled expression to the instruction that
   implements it, so "the decompiler says X" is hard to falsify cheaply.

## What I want from you

Answer as a harness design review. Be concrete and opinionated, and rank by expected value.

1. **Command surface.** Given the list above, what is missing that a competent RE agent would reach
   for constantly? Which existing commands are poorly shaped? What would you remove?

2. **Verification.** What is the right primitive for "prove this decompiled expression against the
   instruction"? Consider: decompiler high-level IR → `getInstructions()`, P-code dumps, operand
   provenance, def-use chains. What is cheap enough to run in a loop, and what output format actually
   prevents a plausible-but-wrong claim?

3. **Reader vs writer.** Is a name/keyword heuristic (what `role` does now) the right approach, or
   should it be structural — e.g. detecting whether a function's writes reach a file/serialiser
   object, or whether the callee set intersects a known write API? What would be robust against a
   binary with almost no symbols?

4. **Project and session management.** How should a multi-agent harness hand out projects so that
   parallel work never collides and never analyses a stale or partial copy? Is there a Ghidra-native
   answer (shared project with versioned folders, read-only mounts) better than "copy the directory"?

5. **Corpus strategy.** Is a text dump the right cache, or should the harness cache structured data
   (decompiled AST, per-function P-code, call graph) so queries do not need the JVM at all? What
   would you cache, in what format, keyed how?

6. **Type and symbol application.** The project's rule is that known structures must be *applied* in
   the project rather than transcribed into documents. What is the best workflow for applying a large
   number of recovered structs and enums, and for keeping them consistent when the analysis is redone?

7. **Safety.** What guards should a harness like this have so an agent cannot silently analyse the
   wrong program, or report results from a project that lacks analysis? What should `info` actually
   assert?

8. **Output ergonomics.** How should a CLI shape its output so an LLM agent can consume it without
   flooding context, while still being complete enough to be evidence? Consider paging, summarising,
   stable addressing, and machine-readable modes.

9. **Anything I have not asked about** that you think matters more than the above.

## Constraints

- Windows + PowerShell 7; Python 3; Ghidra 12.2 PUBLIC; PyGhidra available.
- Many parallel agent sessions share one machine, one install, and one project root.
- The binary is 430 MB with obfuscated RTTI and no PDB; almost no symbols beyond those recovered
  from the engine's own log strings.
- The harness must stay usable interactively (single query, a few seconds) — a design that requires a
  long batch job for every question is not acceptable.
- Read-only analysis is the norm; the authoritative project must never be modified.

Please propose a concrete target design, not just a list of principles. Where you suggest a command,
give its name, its arguments, what it prints, and which Ghidra API it would use.
