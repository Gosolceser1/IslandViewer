# Anno 1800 — the omission baseline could not be built: retention archived summaries (2026-11-29)

Game: **Anno 1800** only. This records a defect in the population-gate tooling found while rebuilding
the omission-code baseline after the accepted runs, and its fix.

## 1. The defect

`tools/omission_baseline.py build` collects the newest `summary.json` per island from
`%LOCALAPPDATA%\IslandEditor\log\runs\<session>\summary.json`. A population gate is 300 separate viewer
runs, but `RunRetention.Prune()` keeps only the newest **24** run folders (`KeepRuns = 24`) and deletes
the rest — including their `summary.json`. Running

```
python -I tools/omission_baseline.py build --since 2026-11-29T00:00:00 --out docs/evidence/OMISSION-BASELINE-2026-11-29.json
```

printed **`20 island(s), 52 distinct code(s)`**, not 300: 279 island summaries had already been pruned.
The 20-island file was deleted rather than committed; a baseline that silently covers 20 of 300
islands would certify nothing.

The run folder must be pruned (its `trace.tsv` is ~80 MB), but `summary.json` is a few KB and is the
only file the baseline reads.

## 2. The fix

- `src/IslandEditor.Viewer/App/RunRetention.cs`: before deleting a run folder, copy its `summary.json`
  to `%LOCALAPPDATA%\IslandEditor\log\summaries\<session>.json` (create the directory; do not overwrite
  an existing archive). If the copy throws, the folder is **not** deleted and the pass counts it in
  `failed`, so a summary is never lost silently. The log line reports `archived N summary.json`.
- `tools/omission_baseline.py`: `collect()` now scans both `runs/<session>/summary.json` and
  `summaries/<session>.json`, with the same newest-per-island rule; `SUMMARIES` is documented at the
  top. Nothing else in the build/compare semantics changes.

## 3. Verification

- The fix builds: `dotnet build ... -c Release -o %TEMP%\lead-final-build` →
  **0 warnings, 0 errors**.
- A final 300-island population run is in progress from that build
  (`%TEMP%\lead-final-gate`, job `pwsh-bd036297719b4fee`); it exercises the archive on every prune after
  the first 24 runs. When it finishes, `build --since <gate start>` must print **300 island(s)** — that
  is the acceptance check for this fix and the new
  `docs/evidence/OMISSION-BASELINE-2026-11-29.json`.
- The repo build/test command was blocked during this record by another agent's running
  `dotnet ... IslandViewer.dll` and `IslandViewer.exe` processes on the shared checkout; the temp build
  above is independent of that lock, and the full suite is rerun before the commit that lands the final
  baseline.

## 4. Why this is a gate fix, not a formatting change

AGENTS.md requires the population gate to diff omission/not-found **codes** and to build the baseline
after an accepted run. With `KeepRuns = 24` and no archive, that requirement was unsatisfiable for a
300-island population: the artifact it needs was deleted at the 25th run. Archiving the summary keeps
the requirement satisfiable at a cost of a few hundred KB per gate.
