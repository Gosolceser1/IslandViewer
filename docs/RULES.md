# Decompiling rules — every claim must pass these

Game: both        Topic: rules
Status: current
Last verified: 2026-11-24 (mtime)
Supersedes: -        Superseded by: -
Binding for every agent and every session. `AGENTS.md` links here; this file is the single source of
truth for how a claim is made. The live ledger of applied corrections is
`docs/audit/CORRECTIONS-2026-11-13.md`.

Every mistake caught so far had one root: a guess written down as a fact. A finding that has not
passed these rules is a hypothesis and must be labelled as one.

1. **Instruction, not pseudo-C.** A finding = address + the instruction bytes that prove it
   (`0x141da700e MULSS XMM2,[RAX+0xbc]`). Decompiled C is a reading aid; never cite it alone.
2. **Function boundaries are proven, not assumed.** Before calling an address a "function", confirm
   it is a `.pdata` start (`python -I tools\annore\pe_unwind.py <exe> <rva>`) or the target of a
   `CALL`/vtable slot. A `.pdata` start whose UNWIND_INFO has `UNW_FLAG_CHAININFO` (0x4) is a **chunk**
   of another function, not a function start: `pe_unwind.py` prints the real `ENTRY` by following the
   chain (66,456 of Anno 1800's 279,568 entries are chunks, 2026-11-24). An address inside a function is cited as "inside `FUN_x` at `+offset`". In
   these protected images the `.pdata` **begin** is reliable but the recorded **end** can fall
   inside the body, so extents come from flow (`tools\annore\fn_inspect.py`), never from `.pdata`.
3. **Names come from the binary they describe.** A name is valid only from that exe's own
   log/path strings plus the `LEA`/`MOV` that loads it, or a match confirmed at instruction level.
   Never carry a name or address between `Anno1800.exe` and `Anno117.exe`. Keep per-game lists
   (`names.json` vs `names-117.json`); regenerate anything produced before they were split.
4. **Field meaning comes from the writer/serializer, not from string order.** To name
   `settings+0xNN`, find the store to that offset (`ghidra.ps1 stores <func>`). A list of key
   strings does not give offsets.
5. **Units come from the code.** Check for squares (`x*x`, compares against a squared table),
   scales (`×1000`, `×0.1`), and degrees vs radians before writing a unit. A "10,000-unit" band
   that is compared against squared distances is 10,000 m² (100 m).
6. **Every rule is tested against data before it is accepted.** If a capture or shipped file
   exists, run the rule on it and report agreement counts ("576/595 instances"). A rule that
   matches 0/72 is wrong even when the code "looks" right. Use two captures when a value can vary
   with camera, lens or time.
7. **Three labels, nothing else:** CONFIRMED (instruction + data agree), INFERRED (fits the data,
   code not found — say what is missing), NOT FOUND (say which scan ran: which strings, which byte
   pattern, which range). Never fill a gap with a plausible value.
8. **Write down the search that failed** — "no writer of `+0xbc` in the decompiled corpus; byte
   scan `.. 89 .. bc 00 00 00` over `.text` found 4 hits, all unrelated" — so the next agent
   neither redoes it nor assumes it was skipped.
9. **Protected code (Denuvo-split / virtualised) is reported, not guessed.** If a function has no
   xrefs or lives outside `.pdata`, say so, then fall back to data: the constants it must use, the
   buffers it writes, a capture of its output, or a live (read-only) watchpoint.
10. **Re-check old docs before reusing them.** Any prior document is a lead. Before copying a
    claim, verify it by rule 1 and mark it ADOPTED / CONFLICT (with who is right) / UNVERIFIED.

Never convert an INFERRED item into a CONFIRMED one because it looks reasonable, and never let a
green build, a finished-looking page or a long session stand in for proof.
---

## Accuracy of quotes — from audit 2 against the shipped exes (2026-11-15)

Measured accuracy of this project's decompilation write-ups: **3 wrong claims out of ~390 checked, all
Anno 1800, none in Anno 117**. The three errors share one shape: an address one instruction off, a
decompiler reading written down as bytes, a value taken from a nearby loop. These rules exist to stop
that shape from recurring, and they are binding for every RE write-up.

1. **Quote the exact instruction at the exact address.** Before writing "ADDR MNEMONIC operands",
   re-decode that address (capstone or the Ghidra listing, not the decompiler view) and copy it.
   Example: `0x141ed52c8` is the `MOVABS`, the `IMUL` is `0x141ed52d2`; `0x141c38a2d` is `MOV RCX,RBX`,
   the `CALL` is `0x141c38a30`.
2. **Never paraphrase operands.** Write registers as decoded (`CMOVLE EBX,R15D`, not `CMOVLE EBX,0`).
   If a register holds a known constant, say so separately: "R15D = 0 (set at ADDR)".
3. **Derive struct sizes from the arithmetic that uses them, and name that site.** A division by a
   record size compiles to `MOVABS` magic + `IMUL` + `SAR`; compute the divisor from the magic
   (`0xb21642c8590b2165` with `SAR 6` → 92 = `0x5c`). Do not take a stride from a nearby loop: the
   `0x58` in `ADD RBX,0x58` at `0x141f07a58` belongs to a different array.
4. **Separate bytes from interpretation.** Mark every claim `VERIFIED` (instruction/constant read at
   ADDR), `INFERRED` (decompiler naming, field meaning) or `NOT FOUND`. Field names and "this flag
   means X" are INFERRED unless a string or a distinctive use proves them.
5. **Resolve every constant you cite.** For `[RIP+x]` loads give the resolved address and the value
   (`0x14550df24 = 1200.0`), then read the branch that uses it to say whether it is a min, max, floor
   or cap (`COMISS` + `JA` + `MOVAPS` = `min(h, 1200)`).
6. **Watch for hidden constants.** Some code reads values XOR-scrambled from code bytes (8 bytes at
   `0x1526aa0d8` XOR `0x2e6415376063ed2f` = `0x6666666666666667`, a /40 magic). Report the decoded
   value and how it was decoded.
7. **Relocated / obfuscated code** (`.text1`, the `0x14f…`/`0x154…` ranges in both exes): say
   `UNVERIFIABLE (obfuscated)` instead of guessing control flow. Bridge with string refs, vtables,
   cbuffer upload sites or a RenderDoc capture.
8. **Confirm runtime values with a capture where possible**: if a constant ends up in a GPU cbuffer,
   compare it with the captured buffer bytes and cite the event id.
9. **Keep the games separate**: an 1800 rule is never assumed for 117 (or the reverse) unless the
   other exe's own bytes confirm it. When quoting the other game, label which exe each address
   belongs to.
10. **Self-check every address before publishing**: decode it, compare it with the text, re-run the
    call counts and xrefs, and include the exe SHA so readers know which build.