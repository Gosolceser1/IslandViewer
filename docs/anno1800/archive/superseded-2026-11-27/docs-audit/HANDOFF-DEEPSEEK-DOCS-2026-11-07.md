# Task for deepseek — refactor the documentation (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user asked for this. The docs are yours for this task; Claude stays on the render-side code. Same
spirit as the code refactor: **organise, never lose evidence**, slow and verified.

## What there is (measured)

- **166 `.md` files, ~3.7 MB**: `docs/` root 96, `docs/audit/` 27 (+2 subfolders), `docs/archive/` 33,
  `docs/engine/` 3, `docs/island/` 3, `docs/readers/` 1, `docs/tools/` 1. Root: `AGENTS.md`, `clean-code.md`.
- Name prefixes in the root: `ENGINE-*` 42, `READER-*` 15, `AGENT-*` 8, `ISLAND-*` 5, `TERRAIN-*` 4, `RD3D-*` 4, …
- Largest: `audit/PREVIEW-MODULE-INVENTORY.md` 92 KB, `../anno1800/audit/HARDCODE-AUDIT-TABLES.md` 91 KB, `ENGINE-WINDOW.md` 81 KB,
  `audit/RDA-DATA-00-11.md` 76 KB, `ENGINE-BOOT-ORDER.md` 62 KB.
- **Code points at docs: 241 lines in `src/`, `tools/`, `tests/` reference 64 distinct doc paths**
  (comments and log text such as `docs/anno1800/engine/ENGINE-ANTIALIASING.md`, `docs/anno1800/island/PROP-MODELS.md section 4.2`).

## Goal

A reader (human or agent) finds the right document in one step, and every claim keeps its evidence.

1. **Structure by subject**, e.g. `docs/engine/` (exe findings: renderer, terrain, water, camera,
   shadows…), `docs/readers/` (file formats and our readers), `docs/island/` (island data), `docs/audit/`
   (dated audits and gate results — keep dates in names), `docs/process/` (rules, handoffs, refactor
   split), `docs/archive/` (superseded). Your call on the exact tree; write it down first.
2. **One index**: `docs/README.md` listing every document with one line on what it answers.
3. **Merge true duplicates; split documents that answer several unrelated questions.** When two docs
   disagree, do not pick one silently: keep the one backed by evidence (address + line, shipped file +
   field, command + output) and record the conflict in the merged doc.
4. **Mark staleness instead of deleting**: a superseded section moves to `archive/` or gets
   `> SUPERSEDED by <doc> (date): <why>` with the reason.

## Hard rules

- **No evidence is lost.** Every exe address, `file:line` citation, shipped file + field, measured
  number, command and output path survives the move verbatim. Prove it: before/after, extract every
  `0x[0-9a-f]{7,}` address and every `\w+\.(fx|fxh|cs|xml|py):\d+` citation from all docs and show the
  after-set contains the before-set (report the counts).
- **Do not change meaning.** No rewording of a finding into a stronger claim; INFERRED / NOT FOUND /
  UNKNOWN labels stay exactly as they are.
- **Links**: fix every relative link between docs; report a link check (all `]()` targets resolve).
- **Code references — coordinate, do not break.** 241 lines of code/tool/test text name doc paths.
  When you move a doc, write `docs/MOVED.md` (old path → new path), one line per move. Then:
  - you update references in **your** files (`src/IslandEditor.Sequence/**`, `src/IslandEditor.Formats/**`,
    `src/IslandEditor.Core/**`, `PropModels.cs`, `PropDescriptor.cs`, `PlacementGraphic.cs`,
    `ObjectConfig.cs`, tests for those);
  - Claude updates references in the render side from `docs/MOVED.md` (send the list when done).
  - Log text that names a doc path is part of the log interface: changing it changes `report.md`; say
    which log lines change.
- **Shared files are not reorganised without agreement**: `AGENTS.md`, `docs/ENGINEERING-STANDARDS.md`,
  `clean-code.md`, `docs/REFACTOR-SPLIT.md` stay where they are (other files and agents point at them).
  Propose changes to them in `REFACTOR-SPLIT.md` §5.
- **Generated outputs** (`docs/audit/*.csv`, `docs/audit/file-survey-*`) keep their paths unless their
  generator (a tool) is updated in the same step.
- One area per step (e.g. "engine/ docs"), lock it in `REFACTOR-SPLIT.md` §4 like code.

## Done when

- `docs/README.md` index exists and covers every `.md`;
- `docs/MOVED.md` lists every move; all doc-to-doc links resolve;
- the evidence check shows no address or citation lost (counts before/after);
- the build still has 0 warnings and the tests pass (comment/log-path edits in code);
- a short report: files moved / merged / archived, conflicts found between docs and how each was
  recorded.
