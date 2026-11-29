# Anno 1800 — size-class render gate after the terrain-adaption and CutOutShadow changes (2026-11-29)

Game: **Anno 1800** only. This is the **world-size class** part of the render gate required after a
renderer change (AGENTS.md: at least one frame per distinct world size 64/128/192/256/384/768 WS). The
binary is the Release build of `src/IslandEditor.Viewer` used at 00:51-00:57 on 2026-11-29; it carries
`f8bad7d` (terrain-adaption arms) and `619ecb0` (CutOutShadow + `D32_FLOAT_S8X24_UINT` shadow map),
plus the concurrent uncommitted viewer hunks already present in the shared tree (they are not part of
either change). One 320x180 screenshot per island, no `--debug-device`, default quality.

| island | WS | exit | PNG bytes | not-found | omissions | failed invariants | run |
|---|---:|---:|---:|---:|---:|---:|---|
| `moderate_dst_08` | 64 | 0 | 69,308 | 4 | 89 | 0 | `df594702` |
| `moderate_3rdparty06_01` | 128 | 0 | 105,600 | 2 | 207 | 0 | `32e1c762` |
| `moderate_dst_01` | 192 | 0 | 64,680 | 4 | 89 | 0 | `d758bdcf` |
| `moderate_battlesite_01` | 256 | 0 | 105,449 | 5 | 158 | 0 | `5cd0c7c9` |
| `colony02_l_05` (Enbesa) | 384 | 0 | 108,615 | 3 | 129 | 0 | `624a115e` |
| `colony03_a03_01` (Arctic) | 768 | 0 | 99,335 | 2 | 173 | 0 | `935c8475` |
| `moderate_c_01` | 768 | 0 | 123,060 | 8 | 239 | 0 | `492bfe4a` |

Commands (one per row):

```
IslandViewer "<game>" <island> --screenshot %TEMP%\lead-gate\<island>.png --size 320x180
```

Result: **7/7 frames written, every process exit 0, 0 failed invariants, no `DX12 UNAVAILABLE`, no
`FAIL`, no crash log.** The omitted/not-found counts are the island's own known omissions (the same
`RO-*`/`NF-*` set as before the change); this run does not compare keys against the omission baseline.

## What this does and does not prove

- It proves the two changes do not break device creation, terrain/material/water/prop/shadow setup or
  the first frame at any of the six world sizes, including the 768 WS Arctic island (`colony03_a03_01`,
  the island used for the CutOutShadow validation) and an Enbesa 384 WS island.
- It is **not** the full population gate: the 300-island render and the `--dump-props`/reader-audit
  gates were not run here. Per AGENTS.md the change is accepted only after those; this file records the
  size-class subset, and the full run remains outstanding.
- It is not a pixel comparison: no pre-change baseline frames exist for these islands at this size. The
  frame-level evidence for the two changes is in
  `docs/evidence/ANNO1800-TERRAIN-ADAPTION-2026-11-29.md` (byte-identical 320x180 frame) and
  `docs/evidence/ANNO1800-CUTOUT-SHADOW-2026-11-29.md` (byte-identical 320x180 frame; the 480x270
  A/B is identical because the island's two cut-outs are water-only).

Reports: `%LOCALAPPDATA%\IslandEditor\log\runs\<run>\report.md` for each run id above.

## Correction (2026-11-29)

The label (Cape) on colony03_a03_01 in this record was wrong: the island ships under
data/dlc03/... and is **The Passage (Arctic)**. The Cape Trelawney pack is dlc01 (moderate_*).
The frame, the counts and the gate result are unchanged; only the region label is corrected. Full scan:
`docs/evidence/ANNO1800-ISLAND-ORGANIZATION-2026-11-29.md`.
