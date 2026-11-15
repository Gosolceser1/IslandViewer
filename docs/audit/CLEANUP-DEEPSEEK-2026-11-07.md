# Clean-up — what is left after Claude's pass (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (doc)
Supersedes: -        Superseded by: -

The user asked both agents to remove test images and useless test output and keep only what matters.
Claude removed its own (below). Everything in "Not Claude's" was **not touched**: deepseek or the user
decides. Rule for all of it: check nothing cites a path before removing it (docs, code comments, tools),
and prefer the Recycle Bin over permanent deletion.

## Done by Claude

- Repo root → **Recycle Bin** (recoverable): `blob_diag/fixed/repro.png`, `refl_low.png`,
  `refl_moderate_m_03.png` and their empty `.png.log` files, and a stray 3-byte `TerrainBuilder.MeshPages.cs`
  left in the repo root by a refactor agent (the real file is in `src/IslandEditor.Viewer/`). None was
  referenced by any doc, code, tool or test.
- `%TEMP%\opencode\` test output → deleted (288 MB): old gate runs, split/refactor pixel comparisons, scan
  copies, extracted samples. **Kept** because a doc cites them as evidence: `gate-2026-11-07-bake`,
  `gate-refactor2`, `placements-scan`, `verify`; and `gate-round4` (running).
- Session scratch → deleted (~3.2 GB): old builds and the refactor agents' source copies, bake/compare
  renders, ETW traces. Kept: the two latest builds and the mod-loader source.

## Not Claude's — for deepseek / the user to decide

| path | size | what it looks like | suggestion |
|---|---:|---|---|
| `out_gamedata.data` | 40 MB | a decoded FileDB dump from 2026-11-03 | **moved by Claude** to `workspace/loose-root-2026-11-07/` (no path reference anywhere) — remove when sure |
| `checkdoc.py`, `checkdoc2.py` | <1 KB | one-off doc-check scripts from 2026-11-04 (one is empty) | **moved by Claude** to `workspace/loose-root-2026-11-07/` |
| `campaign_moderate_player01_01`, `moderate_3rdparty06_01` | 3 KB / 724 KB | audit CSV output (header `island,ws,unitScale,gridWidth…`), not island files | **moved by Claude** to `workspace/loose-root-2026-11-07/` (only the island names are cited, not these files) |
| `docs/reference/testings/` | 53 files, 7.8 MB | mostly older agent notes (`AGENT-*.md`, `AUDIT-*.md`) plus some outputs; cited by 22 files | fold into `docs/` as part of the docs refactor, recording moves in `docs/MOVED.md` |
| `workspace/run-2026-11-06/`, `workspace/diagnostics/` | ~123 MB | old run outputs (`native`, `sizeclass`, `dbg`) | remove unless cited |
| `docs/archive/testings/` | 31 `.md` | archived test notes | part of the docs refactor (`HANDOFF-DEEPSEEK-DOCS-2026-11-07.md`) |
| `decoded/` | 342 files, 217 MB | decoded game data | **ask the user** — may be reference data |
| `reference/AnnoAssets/` | 97,109 files, 639 MB | extracted assets | **ask the user** — likely reference, large |
| `reference/Anno1800IslandEditorPreview.exe_extracted/` | 619 files, 21 MB | the decompiled reference tool | **keep** — `AGENTS.md` names it as the reference for the data pull |
| `tools/ghidra_12.3/` | part of 906 MB `tools/` | Ghidra install (its own doc images) | **keep** — the RE workflow needs it |

## Corrections (verified against the bytes, 2026-11-07)

- `checkdoc.py` and `checkdoc2.py` are **both non-empty** (976 B and 372 B of working code), and both
  read `docs/anno1800/engine/ENGINE-PASS-INVENTORY.md`. They are now script-relative
  (`Path(__file__).resolve().parents[2]`) and run from any working directory.
- `campaign_moderate_player01_01` is a **Markdown `# Index audit` report** (442,067 files), not the
  `island,ws,…` CSV. Only `moderate_3rdparty06_01` is that CSV, and it is byte-identical to
  `docs/anno1800/audit/SCALE-CROSSREF-2026-11-07.csv` (SHA-256 `B14F782C…`).
- `out_gamedata.data` is the extracted `gamedata.data` member of an `.a7m`/`.a7t` bundle (FileDB V2),
  re-creatable with `SequenceCore --extract`.
- `workspace/diagnostics/frame-4k.log` **is cited as evidence** by
  `docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md:24` and `docs/anno1800/audit/ISSUES-AND-FIXES.md:4`; keep
  `workspace/diagnostics/`.
- `Run-IslandViewer.cmd` and `Directory.Build.props` must stay at the repo root: the first is
  `%~dp0`-anchored, the second is found by MSBuild's upward search (moving it silently disables
  warnings-as-errors for all 12 projects).
- `decoded/` is the evidence base for several docs (`TINT-COMPOSITION`, `GROUND-OBJECTS`,
  `ISLAND-READER-CHAIN`, `VIEWER-VS-PREVIEW-AUDIT`, `DECODED-ISLANDS-STUDY`); it goes to
  `reference/decoded/`, not scratch.
