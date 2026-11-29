# Anno 1800 — all-island reader gate (2026-11-29)

Game: **Anno 1800** only. Command:

```
SequenceCore --island-audit "<game>" %TEMP%\island-audit.csv
```

Result (wall **62 s**):

```
islands 301  audited 301  with findings 1  failed 0
```

- **301 of 301 shipped islands audited, 0 failed.**
- The single island with findings is the engine fixture
  `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m`: its record omits
  `Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray`, which the reader substitutes with 0.
  That is the fixture AGENTS.md allows to be non-PASS **when audited and reported**; it is not a
  session island and the viewer's island list excludes it.
- The CSV has one row per island with the header fields (`region`, grid, unit scale, node/page sizes,
  mesh/height/tint page counts, placements, extents, vertex checks, missing fields, findings, verdict);
  every playable row is `PASS`.

The run was made with the current `SequenceCore` (the island-list changes of 2026-11-29 are viewer UI
only; no reader or loader code changed in this batch). Scope: this is the **reader** gate. The
`--dump-props` population gate and the 300-island render gate are separate records.

Report: `%TEMP%\island-audit.csv`.
