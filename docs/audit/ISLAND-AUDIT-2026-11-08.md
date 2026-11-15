# Island reader audit — 2026-11-08

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Run against the installed game after it was restored:

```
dotnet SequenceCore.dll --island-audit "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" island-audit.csv
```

| item | value |
|---|---:|
| islands found | **301** |
| audited | **301** |
| failed | **0** |
| with findings | **1** |

The single finding is the documented benchmark fixture
(`data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m`), whose document omits
`Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray`; the reader substitutes 0 and reports
both fields instead of hiding them.

Data: `ISLAND-AUDIT-2026-11-08.csv` (301 rows, one per island).

This is the reader gate only. It does not claim a render pass; the scene/material/placement and
render-smoke gates are separate runs.
