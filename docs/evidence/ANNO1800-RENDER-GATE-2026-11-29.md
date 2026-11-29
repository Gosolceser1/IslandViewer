# Anno 1800 — all-island render gate (2026-11-29)

Game: **Anno 1800** only. One headless frame per shipped island, 320x180, from a private copy of the
Release build (`%TEMP%\lead-cloth-gate\bin`, copied 11:04), so later edits could not disturb it.

```
IslandViewer "<game>" <island> --screenshot %TEMP%\lead-cloth-gate\<island>.png --size 320x180
```

## Result

- **300 / 300 playable islands rendered** (the `_benchmark` fixture is excluded, as in `--list-islands`).
- **300 unique island names, 0 missing, 0 duplicates.**
- Every process **exit 0**; **0 failed invariants**; a PNG was written for every island.
- Not-found counts 1–18 and omission counts 60–324 per island are the islands' own known
  `NF-*`/`RO-*` sets (the same classes recorded before this batch); this run does not diff omission
  codes against the baseline file — that is the separate `--dump-props`/baseline gate.
- Wall: started 11:04, finished 12:38 (the props gate ran alongside for part of the window and was
  paused to let this finish).

CSV: `%TEMP%\lead-cloth-gate\gate.csv` — one row per island:
`island,exit,png,not_found,omissions,failed_invariants,run,note`; the `run` id names the
`%LOCALAPPDATA%\IslandEditor\log\runs\<run>\report.md`. The PNG and full text log of every island are in
the same directory.

## What the build contained

The copied build carries the two renderer changes under test — terrain adaption (`f8bad7d`) and
CutOutShadow with the `D32_FLOAT_S8X24_UINT` shadow map (`619ecb0`) — plus the compiled cloth pass
(`b8e095a`). The viewer-UI naming changes made after 11:04 (island groups, region/role columns,
filters) are **not** in this copy; they do not touch rendering, so this render record still stands for
the frame path.

## Scope

This is the **render smoke** gate: device creation, terrain/material/water/prop/shadow/cloth setup and
the first frame for every island. It is not a pixel-baseline comparison (no pre-change frame exists for
all 300 islands); the frame-level before/after evidence for the individual changes is in
`ANNO1800-TERRAIN-ADAPTION-2026-11-29.md`, `ANNO1800-CUTOUT-SHADOW-2026-11-29.md` and
`ANNO1800-CLOTH-REST-POSE-2026-11-29.md`.
