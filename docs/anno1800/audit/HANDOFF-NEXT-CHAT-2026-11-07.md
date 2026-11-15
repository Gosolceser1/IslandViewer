# Anno 1800 viewer — handoff for the next chat (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Paste this into a new chat. Read `AGENTS.md` and `docs/process/ENGINEERING-STANDARDS.md` first.
Standing rule (user, 2026-11-07): **no invented viewer code, even labelled.** Every change names a shipped
file:line or an exe address; otherwise report NOT FOUND and ask. Do not say "like the engine" unless reversed.
Build only to a scratch folder (`dotnet build ... -o <scratch>`), never `bin\Release`. One heavy job at a time.
Deepseek (other agent) owns Formats, Sequence, prop/placement data files, `tools/**`, `docs/**`.

## State of the working tree (uncommitted, not a git repo; 0 warnings, 0 errors)

Kept (sourced):
- Samplers: `MaxLOD = float.MaxValue` on 17 static samplers (shipped `DEFINESAMPLER` sets no LOD range, `defines.fxh:236-243`).
- Textures with one written level now say `mipLevels 1` explicitly (Vortice default 0 = full chain caused green tint).
- Baked terrain: 3 mip levels (`desc+0x18`), filled like `psGenerateMip` (`terrain_baking.fx:679-684`), sampled `SampleBias(cAnisoMirrorSampler)` (`terrain.fxh:1060`). `Passes/TerrainBakeTargets.cs` `GenerateMips`, heap slots 31/32.
- Height bump ported from `terrain.fxh:900-916,1172-1185` with `cLinearMirrorSampler` s5 (`constants.fxh:355`), per-level intensity.
- Bake-limit bypass: budget `0x270f` on frames that received node data or a screenshot (scene `+0x1d8`; set by `0x9b` at `141c4ce15` and by `0x8f` handler at `141c6498f`; read `141da64ce..141da64e0`; cleared `141da5573`). Verified live: frame 1 bakes all 106 nodes, then 0.
- Reflection bake union (mirrored frustum in `BakeFrame`), water quad = island square (user decision), water surface point from the eye ray.
- Diagnostic: `ISLAND_ORBIT_CAPTURE="<prefix>;<frames>;<deg>"` renders headless frames with live rules.

Reverted (invented): normal-page mips, first-frame bake-all hack, open-water depth carry-out.

## Findings written down

- `docs/anno1800/audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md` (+ `standin-audit-2026-11-07/*.tsv`, scripts `tools/viewer_standin_audit.py`, `tools/shader_literal_check.py`): 387 stand-in sites by owner.
- Real data: `rd3d.data` ships `Terrain/Levels/None/MinYArray|MaxYArray|HasMeshArray` (int16 world units per node) on 5/6 sampled islands (not benchmark_island). Viewer still bins its own vertices (`TerrainNodeSelection.BuildBounds`). `READER-NODE-TREE.md` §4.3 is wrong on this (deepseek's doc).
- Engine: node heights at runtime come from `0x8f TERRAIN_SET_NODE_DATA` payload (`0x141c648c0` -> `0x141dd9c60`); the poster is NOT FOUND (computed opcode).
- `docs/anno1800/engine/ANNO1800-RENDER-MESSAGES.md/.tsv`: all 339 render opcodes, names + dispatcher cases (`tools/annore/render_opcodes.py`). Correction: `0x8f` reads 8 payload values (the audit doc says 7 — fix).

## Open / next

1. Verify deepseek's `ENGINE-TERRAIN-MESSAGE-MAP.md` payload table (handler + read count per opcode 0x8c–0x97): disassemble each case to the next case, count `CALL [RAX+0x50]`, find `CALL 0x141c6xxxx`. Already confirmed: 0x8e -> `0x141c64810` 2 reads; 0x8f -> `0x141c648c0` 8 reads; all case addresses match. His message said "20 terrain" — it is 22 (0x8a–0x9f); the doc itself lists 22.
2. Cross-test `MinYArray/MaxYArray` against `Terrain/CoarseHeightMap` (257x257 uint16, decode via `TerrainHeightEncoding` 1/256, raw 32768 = 0) on the sampled islands; extracted bundles in the old scratchpad `nodecheck/`.
3. Shimmer still ~4,700 px/frame (was 7,450) while moving; still camera = 0. Next suspect: terrain LOD inputs (shipped MinY/MaxY not used).
4. `--debug-device` orbit capture once exited silently — not reproduced yet.
5. `d3d12:989` (CheckFeatureSupport superseded under Agility 1.620) — open warning.
6. Population gate not run for any of today's changes (reader audit, `--dump-props`, one frame per island, one per world size, `omission_baseline.py compare`).
7. Deepseek: `IslandDump` picks the first `.a7m` whose path *contains* the name (ambiguity risk).
