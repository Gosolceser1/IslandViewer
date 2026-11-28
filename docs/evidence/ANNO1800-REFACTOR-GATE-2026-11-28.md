# Anno 1800 — the refactor gate: 301 islands, 0 changed frames (2026-11-28)

Game: **Anno 1800** only. Viewer built from an **isolated worktree of the code HEAD `dc1e436`**, so no
concurrent agent's uncommitted work was in the binaries. The docs commits after `dc1e436` change no code.

## Commands

```
dotnet build IslandEditor.slnx -c Release                     # worktree, 0 warnings / 0 errors
SequenceCore --island-audit "<game>" island-audit.csv
IslandViewer --scan-placements
tools/render-gate.ps1 -Game "<game>" -Build <worktree Release> -Out <dir> -Width 160 -Height 90
python tools/compare-gate.ps1 -Baseline docs/evidence/1800/audit/RENDER-GATE-2026-11-27.csv -Current <dir>\report.csv
```

## Result

| gate | result |
|---|---|
| Reader audit | **301/301**, the only finding is the documented `data/sessions/_benchmark/...` fixture (`Terrain/MinMeshLevel`, `Terrain/Levels/None/HasMeshArray` absent) |
| Placements | **301 clean, 0 need a look, 0 failed**, 3 name an unshipped file |
| Render, 160×90 | **301/301, 0 failed**, dx12 on every island, **0 md5 mismatches, 0 missing, 0 extra** against `RENDER-GATE-2026-11-27.csv` |
| Tests | **645/645** in the isolated worktree |

Reports: `%TEMP%\opencode\gate-dc1e436\render\report.csv`,
`%TEMP%\opencode\gate-dc1e436\island-audit.csv`, `%TEMP%\opencode\placements-scan\report.md`.

One test is environmental in this session: `ObjectInfoReportTests.PartsAndNearbyCardsRenderOffscreen`
throws in the WPF offscreen renderer; the same test fails on the unmodified HEAD, so it is not caused by the
refactor.

## What the gate covers

This is the acceptance run for the clean-code refactor series: layering into `IslandEditor.Rendering` and
`IslandEditor.Core.Logging`, the typed `ViewerSwitches`, the single owners `GpuFence`, `DeviceContext`,
`DescriptorHeapFactory`, `DescriptorTable`, the shared shipped-family blocks and the extracted viewer
domains (`FrameCap`, `DeviceLostGuard`, `ValidationLog`). Every step was committed separately with a build,
test and pixel check; this run proves the accumulated result renders the same 301 frames as the baseline.
