# Task for deepseek — split the docs by game: `docs/anno1800/` and `docs/anno117/` (2026-11-07)

Game: both        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user asked for this. Anno 117 research has started in `docs/anno117/`; every other doc is about
Anno 1800 but does not say so. Goal: anyone opening `docs/` sees which game a document covers.

## Target layout

```
docs/
  README.md                 index: what is where, both games
  ENGINEERING-STANDARDS.md  shared rules (game-neutral, stays at the root)
  REFACTOR-SPLIT.md         shared coordination (stays at the root)
  anno1800/
    engine/  readers/  island/  preview/  reference/  audit/  process/  tools/  archive/
  anno117/                  (already yours)
```

Game-neutral documents (standards, split/lock table, process rules that apply to both games) stay at
the root. Everything about Anno 1800 data, exe addresses or the viewer moves under `docs/anno1800/`,
keeping its current sub-folder.

## Rules

1. **Move, don't rewrite.** `git`-style moves only; content changes are limited to updating links.
   Keep file names (code comments cite them); add an `ANNO1800-` prefix only to names that are
   ambiguous on their own (e.g. a plan or survey that could exist for both games).
2. **Fix every reference.** Before: list every path that cites `docs/...` in `src/`, `tools/`,
   `tests/`, `AGENTS.md`, `README.md`, `.claude/` and the docs themselves (the last reference audit
   found 241 lines naming 64 doc paths). After: the same scan must find **0** dangling paths. Put
   both counts in the report.
3. **Code comments in `src/` are Claude's files.** Do not edit `src/` yourself: write the list of
   `src/` lines whose doc path changes (file:line, old path, new path) into your report; Claude
   applies it in one change. `tools/` is yours.
4. **Generated outputs stay where tools write them** (e.g. `docs/audit/OMISSION-BASELINE-*.json`,
   CSVs that a command regenerates): if you move them, change the tool's default output path in the
   same change and say so.
5. Lock `docs/**` in `docs/process/REFACTOR-SPLIT.md` §4 while you work; Claude does not create docs until you
   unlock. New Claude docs already follow the rule (`docs/anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md`).
6. Same evidence rules as always (`AGENTS.md`): counts with the command that produced them.

## Deliverables

- the moved tree, `docs/README.md` index updated for both games;
- `docs/audit/DOCS-BY-GAME-MOVES-2026-11-07.txt` — one `old -> new` line per moved file;
- a short report: files moved, references fixed (before/after scan counts), the `src/` line list for
  Claude, anything left at the root and why.
