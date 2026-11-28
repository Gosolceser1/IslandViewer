# All-island render gate — 2026-11-08

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

**This is gate 3 of the AGENTS.md all-island gates** — the render smoke: one headless frame
per shipped island. It is not gate 1 (reader audit), gate 2 (`--dump-props` scene load) or
gate 4 (one render per world size).

Target: the installed game, read directly from `<game>\maindata`.

```
IslandViewer "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" <stem> \
    --screenshot %TEMP%\opencode\all-island-renders\<NNN>-<stem>-ws<WS>.png --size 160x90
```

`<stem>` is the `.a7m` file name without its extension, taken from the island column of
`%TEMP%\opencode\island-audit.csv` (301 rows, all stems distinct). Island names in this build
are ASCII; they are carried through the result CSV byte-for-byte, not transcoded.

## Method

- One process per island, strictly sequential, `Start-Process -Wait -NoNewWindow` with stdout and
  stderr redirected to `%TEMP%\opencode\all-island-logs\<NNN>-<stem>-ws<WS>.out.txt` / `.err.txt`.
- Per-island watchdog: 600 s; a run that overran would be killed and recorded as FAIL. None did.
- Parsed from stdout after stripping ANSI escapes: the `report   N not-found, M omission(s),
  K failed invariant(s)` line.
- PASS requires **all** of: exit 0, a non-empty PNG, a parsed report line, 0 failed invariants,
  and no `crash-*.log` written during that run. Anything else is a FAIL; a missing PNG is never
  treated as a pass.
- The run was not stopped at the first failure; all 301 islands were attempted.
- Every frame was re-read after the sweep and checked for the PNG signature and an IHDR of
  160x90: 301/301 valid, 0 bad. Frames total 6.5 MB.

## Totals

| | |
|---|---:|
| islands attempted | 301 |
| distinct islands in the result | 301 |
| PASS | 301 |
| FAIL | 0 |
| frames written (non-empty PNG) | 301 |
| frames structurally valid PNG 160x90 | 301 |
| failed invariants, summed over all runs | 0 |
| not-found per island, range | 0–4 |
| omissions per island, range | 37–150 |
| summed per-island wall time | 4618 s |
| first / last island started | 2026-11-08T12:42:42 / 2026-11-08T13:59:34 |

Per-world-size breakdown. World size is the `worldX` column of the reader audit, in world units:

| world size | islands | PASS | FAIL | not-found range | omissions range |
|---:|---:|---:|---:|---|---|
| 64 | 28 | 28 | 0 | 0–2 | 42–53 |
| 128 | 105 | 105 | 0 | 1–2 | 45–70 |
| 192 | 41 | 41 | 0 | 1–4 | 37–97 |
| 256 | 13 | 13 | 0 | 1–2 | 46–69 |
| 320 | 82 | 82 | 0 | 1–3 | 49–150 |
| 384 | 29 | 29 | 0 | 1–3 | 47–90 |
| 768 | 3 | 3 | 0 | 1–3 | 62–80 |

The not-found and omission counts are the labelled `NOT FOUND` / `RenderOmission` set, not silent
fallbacks. They vary with island content and are reported, not scored; the gate criterion is
exit 0, a frame, and zero failed invariants.

### Notable counts (recorded, not explained here)

- Highest omission count: `colony03_a01_02` (WS 320) with 150; its `_mp` twin `colony03_a01_02_mp` reports 59.
- Highest not-found count: `colony02_storyisland_02` (WS 192) with 4.
- Lowest omission count: `scenario02_blocker_01` (WS 192) with 37.
- Benchmark fixture `benchmark_island`: exit 0, 2 not-found, 99 omission(s), 0 failed invariant(s), PASS.

## Failures

None. All 301 islands produced a frame with exit 0 and zero failed invariants.

## Evidence

- All frames: `%TEMP%\opencode\all-island-renders\` — 301 PNGs, kept in full.
- Per-run stdout/stderr: `%TEMP%\opencode\all-island-logs\`.
- Result table (one row per island): `docs/audit/ALL-ISLAND-RENDER-2026-11-08.csv`.
- Copied into `docs/audit/all-island-renders/`: every FAIL frame (none this run) plus 3
  representative passes — `moderate_dst_08` (WS 64), `moderate_strandedsailor_01` (WS 320), `moderate_c_01` (WS 768).
- The benchmark fixture `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m`
  was attempted like any other island; its verdict is in the CSV.

