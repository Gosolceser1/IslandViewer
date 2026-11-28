# Documentation

Game: both        Topic: index
Status: current
Last verified: 2026-11-27
Supersedes: -        Superseded by: -

**This file is the single entry point.** Four maps cover the tree; pick the one that matches what
you need, and read [`process/DOC-SYSTEM.md`](process/DOC-SYSTEM.md) before creating, moving or
deleting any document.

## Start here

| what you need | where |
|---|---|
| **How the engine, data and renderer work (Anno 1800)** | [`anno1800/ANNO1800-00-INDEX.md`](anno1800/ANNO1800-00-INDEX.md) — 33 subsystem documents |
| **What we have, what is missing, what changed** | [`anno1800/audit/`](anno1800/audit) — the living ledgers |
| **Anno 117, read-only reference** | [`anno117/ANNO117-00-INDEX.md`](anno117/ANNO117-00-INDEX.md) — 45 documents |
| **What a run measured** | [`evidence/INDEX.md`](evidence/INDEX.md) — dated, immutable reports |
| **Machine listings** | [`generated/INDEX.md`](generated/INDEX.md) |
| **Session notes** | [`journal/2026-11.md`](journal/2026-11.md) — append-only |
| **Where an old path went** | [`MOVED.tsv`](MOVED.tsv) — `old<TAB>new<TAB>kind<TAB>event` |

## Rules

| document | what it is |
|---|---|
| [`process/ENGINEERING-STANDARDS.md`](process/ENGINEERING-STANDARDS.md) | **binding** for every change: evidence before claims, no silent fallback, smallest change, warning-free build |
| [`process/DOC-SYSTEM.md`](process/DOC-SYSTEM.md) | the documentation system: five kinds, eight rules, the gate, the migration record |
| [`process/ANNO1800-ANNO117-RE-METHODOLOGY.md`](process/ANNO1800-ANNO117-RE-METHODOLOGY.md) | the reverse-engineering method behind `AGENTS.md` |
| [`process/clean-code.md`](process/clean-code.md) | clean-code rules for this codebase |
| [`RULES.md`](RULES.md) | the ten decompiling and ten quoting rules |
| [`process/ENGINE-ARCHITECTURE.md`](process/ENGINE-ARCHITECTURE.md) | the viewer's performance plan, from measurements |
| [`process/REFACTOR-SPLIT.md`](process/REFACTOR-SPLIT.md) | source-file ownership between agents |

## Tooling

| document | what it is |
|---|---|
| [Binary Ninja keybindings — reference for this project](tooling/BINJA-KEYBINDINGS.md) | current |
| [Binary Ninja settings set for agent work](tooling/BINJA-SETTINGS.md) | current |
| [Running the tools against Anno 1800 or Anno 117](tooling/DUAL-GAME-SCRIPTS.md) | current |

## How this tree is kept honest

```
python -I tools/docs/doc_gate.py check     # fails when a violation count grows
python -I tools/docs/doc_index_write.py --apply   # rewrite these indexes after a move
```

The gate enforces the five kinds, the naming scheme and the header block. Its baseline records
known debt in `evidence/doc-gate-baseline.json`: a new violation fails the check, an old one is
printed as debt. Project rules live in [`../AGENTS.md`](../AGENTS.md).
