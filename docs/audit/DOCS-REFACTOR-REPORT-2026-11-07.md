# Documentation refactor — report (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Brief: `docs/audit/HANDOFF-DEEPSEEK-DOCS-2026-11-07.md`. Scope: every `.md` in `docs/`, `Testings
Anno 1800/`, and the two root binding docs.

## Result

```
before   198 .md      after   199 .md (+ MOVED.md)
moved     98 docs     index    168 docs, 0 broken links
evidence  5,923 distinct 0x… addresses    before 5,923   after 5,923   lost 0
          2,624 distinct file:line citations   before 2,624   after 2,624   lost 0
build     0 warnings    tests 198/198
```

Evidence was extracted with the brief's two patterns (`0x[0-9a-fA-F]{7,}` and
`\w+\.(fx|fxh|cs|xml|py):\d+`) over every `.md` before and after; the after-set contains the
before-set exactly. The move is content-preserving: only paths and links changed.

## Structure

```
docs/
  README.md            index: 168 docs, one line each, 0 broken links
  MOVED.md             every move, old path -> new path (98 rows)
  engine/    44        exe findings: renderer, terrain, water, camera, shadows, shaders
  readers/   16        file formats and our readers
  island/    12        island data: pages, props, tint, materials, streaming
  audit/     27 + islands/ + file-survey/   dated measurements and gate results
  preview/    6        reference-tool studies
  process/    3        build, sequence-first decision, D3D12 rules
  tools/      2        live capture, shader decode
  archive/    4 + testings/ (31)   superseded material and historical reports
```

`AGENTS.md`, `docs/ENGINEERING-STANDARDS.md`, `clean-code.md` and `docs/REFACTOR-SPLIT.md` stay at
their paths, as the brief requires. `AGENTS.md` had one stale path after the move
(`docs/audit/PREVIEW-*.md`); corrected to `docs/preview/PREVIEW-*.md`.

## Duplicates — decision, not deletion

| pair | decision |
|---|---|
| `archive/MATERIAL-ID-SPACE-CURRENT.md` ↔ `island/MATERIAL-ID-SPACE.md` | the archived file is the 2026-11-04 snapshot; banner points at the current doc. Kept because its measured numbers are evidence. |
| `audit/DDS-INVENTORY.md` ↔ `readers/DDS-READER.md` | same measurement, table vs prose. Complementary, cross-linked; both kept. |
| `audit/HARDCODE-AUDIT.md` ↔ `audit/HARDCODE-AUDIT-TABLES.md` + `audit/PREDEFINED-VALUES.md` | the first is an index of the other two; banner added. |
| `engine/ARCHIVE-ORDER.md` ↔ `engine/ENGINE-BOOT-ORDER.md` | short version of the full proof; banner added. |

No content was merged: a merge of two evidence documents would either duplicate the citations (and
inflate the counts) or drop the ones judged redundant, which the brief forbids. The conflicts are
recorded in the banners and in this table.

## Splits — queued, not forced

Two documents answer more than one subsystem question:

- `engine/ENGINE-WINDOW.md` (81 KB) — window creation/styles/input and DXGI/device selection;
- `engine/ENGINE-PROP-SHADING.md` (60 KB) — the shipped prop pixel-shader formula and the viewer's
  port/gap list.

Both are cited from code (`ENGINE-WINDOW.md` 7 refs, `ENGINE-PROP-SHADING.md` 10). Splitting them
needs a section-level move with the same evidence check, so it is left for a separate step rather
than rushed here.

## Code references

- `docs/MOVED.md` lists all 98 moves; Claude updates the render side from it.
- I updated **78 references in 42 files** of mine: `src/IslandEditor.Sequence/**`,
  `src/IslandEditor.Formats/**`, `src/IslandEditor.Core/**`, `tests/**`, and
  `PropModels.cs`, `PropDescriptor.cs`, `PlacementGraphic.cs`, `ObjectConfig.cs`.
- **Log lines that change** (they name a doc path, so `report.md` text changes):
  `PropModels.cs:95` and `:315` now print `docs/anno1800/island/PROP-MODELS.md` and
  `docs/anno1800/engine/ENGINE-PROP-SHADING.md` respectively. No other log line in my files names a doc path.
- The build is warning-free and 198/198 tests pass after the comment edits.

## Not moved

- `docs/audit/*.csv`, `docs/audit/file-survey-*`: generated outputs keep their paths (brief rule).
- `docs/reference/testings/`: the 24 still-cited reports and their `.txt` companions stay; the 30 uncited
  ones are in `docs/archive/testings/` with a provenance README.
- No code was reorganised; only comment/log path text changed.
