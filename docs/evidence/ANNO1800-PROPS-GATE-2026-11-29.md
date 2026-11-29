# Anno 1800 — all-island `--dump-props` gate (2026-11-29)

Game: **Anno 1800** only. One `--dump-props` run per playable island from a private copy of the
Release build (`%TEMP%\lead-props-gate\bin`, copied 11:47), no device created.

```
IslandViewer "<game>" <island> --dump-props
```

## Result

- **300 / 300 playable islands processed**, 300 unique names, every process **exit 0**.
- **0 prop resource(s) NOT FOUND** on every island.
- **299 islands: 0 placement unresolved references.**
- `ggj_l_01` (the Green Game Jam event island) reported **1 placement unresolved reference**:
  `test_data/graphics/dummy/carsten/buildings/production/mine_base_rework/coal_mine_final/maps/decal_02_diff.psd`,
  named by `data/eoy21/graphics/buildings/storytelling/industrial_area/mining_01_coal_heap_big.cfg`
  `<cModelDiffTex>`; no shipped `.dds` has that stem. The path is the game's shipped **`test_data/`
  dev tree**, not a session asset — the row class AGENTS.md allows to be classified rather than
  counted as a lost asset.

CSV: `%TEMP%\lead-props-gate\props.csv` — one row per island:
`island,exit,unresolved,not_found,props_unresolved,placement_unresolved,note`; the full text log of
every island is in the same directory. The gate copy predates the classification below; the CSV keeps
the pre-fix row for `ggj_l_01`, so the record is not rewritten.

## Fix and verification

`PropScene`'s placement report now separates a reference under the shipped `test_data/` dev tree (or a
`/dummy/` path) from a real unresolved reference: the *unresolved* count excludes it and it is logged
as

```
RenderOmission  placement: 1 reference(s) name a texture under the shipped test_data/ dev tree
(a dev placeholder path, not a session asset); no texture is substituted and the material keeps its
neutral value: test_data/.../decal_02_diff.psd: named by ...mining_01_coal_heap_big.cfg <cModelDiffTex>, ...
```

A rerun of the one affected island with the fixed build (`%TEMP%\lead-fix-build`, log
`%TEMP%\lead-props-gate\ggj_l_01-fixed.log`) reports **0 placement unresolved reference(s)** and the
`RO-DEV-PLACEHOLDER` line above. No other island changes (the rule only moves `test_data`/`dummy`
paths out of the unresolved counter). The fixed CSV row is
`%TEMP%\lead-props-gate\props-fixed-ggj_l_01.csv`.

## Scope

This is the placement/prop reference gate: every `--dump-props` run resolves the island's `.cfg`/`.prp`
documents, prop resources, placements and the placement ledger. It is not the omission-code baseline
diff (`python -I tools/omission_baseline.py compare ...`), which is a separate run over the accepted
build.
