# Docs split by game — report (2026-11-07)

Game: both        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Brief: `docs/audit/HANDOFF-DEEPSEEK-DOCS-BY-GAME-2026-11-07.md`.

## Result

| | |
|---|---|
| files moved | **226** |
| files left at the root | 4 docs + 7 cross-game audit docs + 1 tooling doc |
| docs total after the move | 248 (was 242; +6 new: this report, the move ledger, the `src/` list, and three Anno 117 survey files written in parallel) |
| index links | **183, 0 broken** (`docs/README.md`) |
| doc-path mentions, scope docs/tools/tests/.claude/AGENTS/README | 577 lines / 155 distinct paths before → **583 lines / 152 paths after** |
| dangling mentions in that scope | 21 before → **8 after** (all 8 predate this task; **0 broken markdown links**) |
| `src/` references | 241 lines in 105 files, 71 distinct paths → listed for Claude, 239 resolved, 2 name a deleted doc |

## Tree

```
docs/
  README.md  ENGINEERING-STANDARDS.md  REFACTOR-SPLIT.md  MOVED.md
  anno1800/  archive 37 · audit 44 · engine 48 · island 15 · preview 6
             process 3 · readers 17 · reference 53 · tools 3        = 226
  anno117/   23 files (survey; the 117 agents finished after this split)
  audit/     9 files (cross-game bookkeeping)
  tools/     1 file (DUAL-GAME-SCRIPTS.md)
```

## What stayed at the root, and why

| file | why |
|---|---|
| `README.md` | the index now covers both games |
| `ENGINEERING-STANDARDS.md` | binding for every change, both games |
| `REFACTOR-SPLIT.md` | ownership and lock table, both agents |
| `MOVED.md` | move ledger, both refactors |
| `tools/DUAL-GAME-SCRIPTS.md` | documents the dual-game selector, i.e. both games |
| `audit/CLEANUP-DEEPSEEK-2026-11-07.md` | clean-up process, both agents |
| `audit/DOC-AUDIT-FACTS.md`, `audit/DOC-AUDIT-REPORT.md`, `audit/DOCS-REFACTOR-REPORT-2026-11-07.md` | documentation-process audits |
| `audit/HANDOFF-DEEPSEEK-ANNO117-2026-11-07.md` | Anno 117 brief; the name already says which game |
| `audit/HANDOFF-DEEPSEEK-DOCS-2026-11-07.md`, `audit/HANDOFF-DEEPSEEK-DOCS-BY-GAME-2026-11-07.md` | documentation briefs |
| `audit/DOCS-BY-GAME-MOVES-2026-11-07.txt`, `audit/DOCS-BY-GAME-REPORT-2026-11-07.md`, `audit/SRC-DOC-PATHS-FOR-CLAUDE-2026-11-07.tsv` | this task's ledger, report and `src/` hand-off |

No file was renamed: every name is specific enough to stand on its own, and code comments cite
`File.cs:line`, not doc names.

## References

Scan scope: `docs/`, `tools/`, `tests/`, `.claude/`, `AGENTS.md`, `README.md`. `src/` is excluded from
rewriting (Claude's files) and is reported separately.

Three passes, all mechanical:

1. repo-relative `docs/...` tokens → `docs/anno1800/...` (115 files);
2. relative markdown links and inline code paths, resolved from each file's old directory to its new
   one (5 files);
3. stale-but-existing paths resolved by unique basename (`docs/ENGINE-SHADOWS.md` →
   `docs/anno1800/engine/ENGINE-SHADOWS.md`), 10 files.

### Pre-existing dangling mentions (8, not caused by this move)

| file | path | note |
|---|---|---|
| `anno1800/audit/PROJECT-AUDIT-CORE.md:331` | `docs/GAME-WATER-REGIONS.md` | document deleted before this task |
| `anno1800/audit/PROJECT-AUDIT-CORE.md:332-333` | `docs/GAME-RENDER-INVENTORY.md` | deleted before this task |
| `anno1800/tools/SHADER-DECODE.md:106` | `docs/SHADER-CATALOG.md` | deleted before this task |
| `audit/DOC-AUDIT-REPORT.md:19,28` | `docs/PACKAGE.md` | historical list of deleted files |
| `audit/DOC-AUDIT-REPORT.md:19` | `docs/reference/testings/PACKAGES.md` | same |
| `audit/DOC-AUDIT-REPORT.md:20` | `docs/reference/testings/AUDIT-ALL-ISLANDS.md` | same |

They are left as written: they record documents that no longer exist, and rewriting them would
falsify the record. Before this task the same scan found 21 dangling mentions; the extra 13 were
stale-but-existing paths and are now fixed.

## `src/` — for Claude

`docs/audit/SRC-DOC-PATHS-FOR-CLAUDE-2026-11-07.tsv` has one row per line:
`file`, `line`, `old path`, `new path`. 241 rows, 105 files, 71 distinct old paths.

- 239 rows resolve to a real document under `docs/anno1800/`.
- 2 rows name a document deleted before this task and need a human decision:
  - `src/IslandEditor.Core/Games/GameObjectShaders.cs:16` — `docs/GAME-RENDER-INVENTORY.md`
  - `src/IslandEditor.Viewer/Environment/ShippedPost.cs:78` — `docs/PACKAGE.md`

## Tool output paths changed in the same commit

| tool | old default | new default |
|---|---|---|
| `tools/HardcodeAudit/Program.cs:80` | `docs/HARDCODE-AUDIT.md` | `docs/anno1800/audit/HARDCODE-AUDIT.md` |
| `tools/PredefinedTrace/Program.cs:38` | `docs/PREDEFINED-VALUES.md` | `docs/anno1800/audit/PREDEFINED-VALUES.md` |
| `tools/SoundAudit/Report.cs:386` (printed command) | `docs\SOUND-INVENTORY.md` | `docs\anno1800\readers\SOUND-INVENTORY.md` |
| `tools/FileDbDiff/format_audit.py:9` (usage) | `docs\FORMAT-INVENTORY.md` | `docs\anno1800\readers\FORMAT-INVENTORY.md` |
| `tools/omission_baseline.py:12-13` (usage) | `docs/audit/OMISSION-BASELINE-*.json` | `docs/anno1800/audit/OMISSION-BASELINE-*.json` |
| `docs/anno1800/reference/testings/VisualTest.ps1:49` | `Join-Path $PSScriptRoot "..\..\.."` | `Join-Path $PSScriptRoot "..\..\..\.."` (one level deeper) |

All three C# tools rebuild with 0 errors.

## Verification

```
index links: 183, missing: 0
moves ledger: 226 pairs, 0 missing destinations, 0 sources left, 0 unlisted files under anno1800/
src rows: 241, 0 resolved targets missing
dangling mentions (docs,tools,tests,.claude): 8 — all pre-existing; markdown links broken: 0
builds: HardcodeAudit, PredefinedTrace, SoundAudit — 0 errors
```

The Anno 117 survey finished after this split. Its index (`docs/anno117/README.md`) now links every
document it names, and the final scan of the same scope reports **0 broken markdown links**; the 8
remaining dangling mentions are the pre-existing ones listed above.
