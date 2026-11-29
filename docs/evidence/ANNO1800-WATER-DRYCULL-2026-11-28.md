# Anno 1800 — the ocean dry-patch cull from the island's own heights (2026-11-28)

Game: **Anno 1800** only. Viewer: `src/IslandEditor.Viewer` Release build. Change:
`Water/WaterDryCells.cs` + `Passes/WaterPass.SetIslandFootprint` — a patch of the ocean cascade is
skipped when every 8 m cell it covers has all of its terrain samples above the sea plane
(`OceanPatchMesh.cs:243`, the ocean mesh's own `y = 0`), with a one-cell guard band so a shoreline
between height samples cannot mark a cell dry.

Why a viewer rule: the engine's dry predicate is NOT FOUND (`ANNO1800-13-WATER.md` §A13.3 records only
that patches over land are absent in captures), and the gameplay `WorldManager/Water` mask that was
tried first marks shallow non-navigable sea as land, which cut wet patches. The height test uses data
the viewer already builds. Arms: default = height cells; `ISLAND_WATER_DRY_OFF=1` = no cull;
`ISLAND_WATER_DRYCULL=1` = the diagnostic mask arm.

## Frame diff — the cull changes no visible pixel

```
IslandViewer --game 1800 colony03_a01_01 --screenshot A.png --size 1920x1080 --warmup 60
IslandViewer --game 1800 colony03_a01_01 --screenshot B.png --size 1920x1080 --warmup 60   (ISLAND_WATER_DRY_OFF=1)
```

| arm | patches drawn | culled dry | frame |
|---|---:|---:|---|
| height cells, guard band | 321 | 37 | — |
| no cull | 358 | 0 | — |
| **pixel diff** | | | **0 of 2,073,600 differ, max channel delta 0** |

Without the guard band the same test culled 66 patches and changed **2,102** pixels (max delta 128) in
the lower half of the frame: 2 m sample spacing misses a shoreline that crosses a cell. The guard band
(one cell = one test resolution, not a typed distance) removes exactly those patches and makes the
frame bit-identical.

Log lines: `water dry-patch cull on (viewer rule): 40x40 cell(s) of 8 m over 320x320 world units, 125 dry
after the guard band (7.8%; 201 before it) ...` and `... 321 patch(es) ..., 37 culled dry ...`.

## Frame rate — real but small on this island

`pwsh tools/annore/re/perf-gate.ps1` at 4K UltraHigh, same island:

| arm | fps | GPU timeline | water-ocean | culled dry |
|---|---:|---:|---:|---:|
| no cull (previous gate) | 141.9 | 5.72 ms | 3.84 ms | 0 |
| height cells + guard band, run 1 | 136.3 | 6.00 ms | 3.71 ms | 37 |
| height cells + guard band, run 2 | 139.4 | 6.04 ms | 3.75 ms | 37 |

The water span falls ~0.1 ms (3.84–3.86 → 3.71–3.75 over the three runs); the whole-frame difference is
inside the run-to-run noise on this shared machine (the no-cull run at 141.9 and the culled runs at
136.3/139.4 differ by more than the pass delta, and one interval peaked at 14.2 ms). On this island only
7.8 % of the footprint is dry, so 37 of 358 patches go away. For comparison, the diagnostic nav-mask arm
culled far more and reached water 3.25 ms (0.59 ms saved) — at the cost of cutting wet patches, which is
why it stays a diagnostic.

**Conclusion:** the cull is safe and proven pixel-identical, but it is not the 4K lever — the water
pass stays pixel-bound (62 % of the frame), which is the finding `ANNO1800-19-PERFORMANCE.md` §1.4
already records. A larger win needs the pass's per-pixel work compared against the engine's variant,
not more culling.

## What is not measured

Other islands (the dry fraction is island-shaped; a large landmass would cull more). The interactive
window path. Any GPU-capture attribution of the remaining water cost.
