# Anno 1800 and Anno 117 — reverse-engineering methodology (handler-to-source tracing)

Game: both        Topic: process
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Applies to both games. `AGENTS.md` holds the binding rules; this document is the full working method behind
them. Where the two differ, `AGENTS.md` wins.

## 1. Objective

Reconstruct the actual implementation, not a plausible explanation. Start from an identifiable execution
point (handler, consumer, vtable slot, jump-table target, queue consumer) and work **backward** to what
triggers it, how execution reaches it, what it receives and where that data comes from; then work
**forward** from the original reader to the final consumer. The binary and the shipped data are the sources
of truth; names, strings, comments and existing notes are leads.

## 2. Environment first

- Name the game. Anno 1800: `ghproj_anim` (or a private clone), `inventory`. Anno 117: `--game 117`,
  `ghproj_117`, `inventory-117`. **Never carry an address, offset, structure or conclusion from one game to
  the other**; re-establish it in that game's binary.
- `ghidra.ps1 info` before anything: program, image base, analysis state.
- `NO FUNCTION`, an empty `xref` or an empty `callers` is a fact about the project, not the binary:
  `.pdata` lookup → `recover`/`dossier` → repeat the query.

## 3. What a finished investigation must answer (not a work order)

Work in any order and with any method; start wherever the best lead is. The list below is the set of
questions a finished investigation has answered, not the sequence to follow.


1. Game and executable. 2. Project and analysis state. 3. Inventory/corpus search (`find`, `grep`, `corpus`).
4. The real handler/consumer. 5. Recover it if needed. 6. Decompile. 7. Verify the deciding instructions.
8. Resolve direct and indirect calls (vtable: object → vtable pointer → slot → target → call instruction).
9. Arguments from the call site (`callargs`: RCX, RDX, R8, R9, XMM0–3, stack). 10. Callers, backward.
11. Registration / dispatch / initialisation. 12. Data backward to its source. 13. Data forward to its
consumer. 14. Reader, writer, serializer or plumbing (`role`, then the direction branch). 15. Cross-test
with the shipped data over many files. 16. A second independent method. 17. Record confirmed /
INFERRED / UNKNOWN. 18. Update the game-named doc only after 1–17.

An item that could not be answered is written down with what was tried.

## 4. Command queues — trace both sides

`Producer → queue object → begin(opcode) → append(payload) → submit → drain thread → opcode dispatch →
handler → consumer`

- Queue vtable slots (`+0x30` begin, `+0x38` append, `+0x40` submit on `rd3d::CMessageQueue`) are **not**
  opcodes; the opcode is an argument and may be computed.
- Consumer side is read from the dispatcher (`ProcessRenderMessage 0x141c46150`, jump table
  `0x141c53648`, name table `0x1451f0d10` in Anno 1800; `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`).
- Do not claim a producer calls a handler directly unless a direct call is shown.

## 5. Structures: existence is not meaning

A read of `object+0xD4` proves the offset is used, not what it means. Meaning comes from the producer, the
consumers, the comparisons and arithmetic around it, and the shipped data or a live value. Until then it is
INFERRED or UNKNOWN. Apply verified types in the project; a type applied is not proof by itself.

## 6. Data provenance

For each value decide: shipped file field, config XML/JSON, archive content, binary structure, shipped shader,
engine-initialised state, run-time calculation, instruction constant, or viewer rule. Do not stop at a file
reader (name the field, the interpretation and the consumer) and do not stop at the consumer (trace the
producer).

## 7. Independent methods

Explore with any method; record as **confirmed** only when two independent methods agree, otherwise
as a hypothesis. The ten methods are listed in `AGENTS.md` ("Reverse-engineering methods"). A function name and a nearby
string are **not** two methods.

## 8. Report format

```text
Game: Anno 1800
Function: 0x141c648c0
Role: TERRAIN_SET_NODE_DATA handler
Evidence:
- 0x141c53648[0x8f] = 0x141c4bf6d (jump table, 4-byte RVA)
- 0x141c4c135 CALL 0x141c648c0 (8 payload reads through queue vtable+0x50)
- 0x141c64983 CALL 0x141dd9c60; 0x141c6498f MOV byte [[0x1462bc670]+0x1d8],1
Verification: instructions + jump table + name table
Conclusion: CONFIRMED
```

Every arrow in a chain needs its own evidence line. UNKNOWN lists what was examined, with which commands,
what is missing, and what would settle it. Absence claims state the scan (sections, patterns, bytes);
otherwise "not found in the code paths examined".

## 9. Acceptance

An investigation of a handler is complete when it states: boundaries; real callers or dispatch; execution
conditions; parameters and structures; input producers; original data source; transformations; final
consumers; instruction-level evidence; an independent check; open unknowns. A change to readers or rendering
additionally passes the all-island gates in `AGENTS.md`. One island is a smoke test; a passing reader test
does not prove the render; a good screenshot does not prove the data.
