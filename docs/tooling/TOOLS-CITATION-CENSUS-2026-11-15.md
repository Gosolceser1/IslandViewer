# Tool citation census — 2026-11-15

Game: tool        Topic: tooling
Status: current
Last verified: 2026-11-15 (HEAD `06487fa`; re-run after later commits)
Supersedes: -        Superseded by: -

Read-only census of the tracked Python scripts under `tools/`, run by the `tools-census` agent. It is
the evidence for later pruning; it is **not** a deletion list.

## Method (re-runnable)

```powershell
git ls-files 'tools/*.py' 'tools/**/*.py'                       # 143
git ls-files 'docs/**/*.md' 'src/**/*.cs' 'tests/**/*.cs' `
  'tools/**/*.ps1' '*.jsonc' '*.cmd'                            # 958 files scanned
# per stem S, case-insensitive: (?<![A-Za-z0-9_])S\.py(?![A-Za-z0-9_])
# plus tools[\\/]<dir>.../S (0 extra hits: every citation spells <stem>.py)
```

`*.py` files are not part of the corpus (no self-citation). The corpus was 389 docs, 482 `src` C#,
67 test C#, 18 tools PowerShell, `opencode.jsonc` and `Run-IslandViewer.cmd`.

## Totals

- **143** tracked scripts, **104 cited** (585 occurrences), **39 zero-reference**.
- 577 occurrences in docs, 7 in tools `.ps1`, 1 in `src` (`live_state.py`, `Dx12Viewer.cs:434`),
  0 in tests/config.
- Top citing documents: `PROJECT-AUDIT-TOOLS.md` 69, `BUILD-COUPLING.md` 45, `LAYOUT-PLAN.md` 43,
  `SCATTERING-PRODUCERS.md` 28, `DUAL-GAME-SCRIPTS.md` 28, `REPO-LAYOUT.md` 23.

## Zero-reference scripts (39) — entry points, not dead code

- `tools/` (1): `warnings_report.py`
- `tools/annore/` (27): `anno1800_bezier_assets.py`, `auto_test.py`, `bn_focus.py`, `bn_gui_bridge.py`,
  `bn_job.py`, `bn_step.py`, `bn_tools.py`, `bn_watch_demo.py`, `check_stored_tangents.py`,
  `count_bezier_props.py`, `dump_block.py`, `extract_bezier_assets.py`, `find_bezier_members.py`,
  `identify_luau_helpers.py`, `inspect_bndb_settings.py`, `name_rdsdk_all.py`,
  `name_rdsdk_registrars.py`, `name_rdsdk_registrars2.py`, `rda_a7m_nested.py`, `rda_entry_dump.py`,
  `rda_entry_layout.py`, `rda_hash_test.py`, `rda_members.py`, `scan_field.py`,
  `search_bezier_data.py`, `site_disasm.py`, `win_mcp.py`
- `tools/annore/re/` (1): `phoenix.py`
- `tools/annore/re/pe/` (1): `validate.py`
- `tools/rdc/` (9): `png_region.py`, `rd_frame.py`, `rd_inspect.py`, `rd_particles.py`, `rd_pixel.py`,
  `rd_probe.py`, `rd_survey.py`, `rd_targets.py`, `rd_watch.py`

Evidence that they are not unused:

- **Library helpers imported by other scripts:** `bn_step.py` (imported by 8), `win_mcp.py`
  (imported by `bn_visible.py:31`).
- **Executed through a variable path:** `ghidra.ps1:59` resolves `ghidra_cli.py`; `ghidra.ps1:290,295`
  resolves `pe_inspect.py` / `inventory_view.py`; `bn_sync.py:131` invokes `bn_goto.ps1`.
- **Host-injected:** 4 py-query scripts, 2 Binary Ninja "Run Script" plugins, 8 RenderDoc
  `qrenderdoc --python` scripts (their docstrings say so).
- 15 ad-hoc analysis drivers with no `main` guard and hard-coded paths; they are run by hand.

## What this means for pruning

Zero references mean "not named by docs, code or scripts at this snapshot", not "unused". No script
should be deleted on this census alone. A later pass may move the 15 ad-hoc drivers out of `tools/`,
but each first needs its finding recorded in `docs/` (the storage brief's rule).
