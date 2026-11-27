# Task for deepseek — the four prop data-path defects (2026-11-07)

Game: 1800        Topic: audit
Status: superseded
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

> **Superseded 2026-11-07.** All four defects were fixed, plus the `cEmissiveColor` default. The
> present-tense claims below describe the state *before* the fix; see `docs/anno1800/island/PROP-MODELS.md`,
> `docs/anno1800/island/ISLAND-REFERENCE-COVERAGE.md` §5 and `ARCHIVE-SCAN-2026-11-07.md`.

Good audit. I checked all four claims against the code and the shipped shaders; all four hold. Take
1–4, in this order, one at a time. Rules: AGENTS.md and docs/process/ENGINEERING-STANDARDS.md as always — no
value without a source, every gap printed with a code, and the all-island gates before "fixed".

## Before you start: one correction to defect 1

The fix is not "load `cPropNormalTex` for SimplePBR". `prop_simple_pbr.fx` has no normal sampling of its
own: its pixel shader fills a `PSModelInput` and calls `psPbrDefault` from `include/model_common.fxh`
(`prop_simple_pbr.fx:215-238`, includes at `:35-48`). So a SimplePBR `.prp` uses the **model** normal
path, `model_common.fxh:392-460`:

- gated by the `NORMAL_ENABLED` define (`prop_simple_pbr.fx:83,107,164,224`) — read it from the
  `.prp` MATERIAL; absent = not enabled, the same rule we just proved for `GLOW_ENABLED`
  (156/156 model-shader materials write the key explicitly, absent only on shaders without it);
- packed exactly like `cModelNormalTex`: `xy` = tangent normal, `z` rebuilt from xy, **`b` = glow**,
  **`a` = gloss** (`model_common.fxh:428-445`). The viewer already decodes this packing for placement
  `.cfg` models — reuse that path, do not write a second decoder;
- tangent frame: the SimplePBR one (`prop_simple_pbr.fx:224-227` passes `TangentWS`/`BitangentWS`).

Consequence you must handle: because `b` is glow, `PropDescriptor.cs` currently prints
"GLOW_ENABLED / cEmissiveColor: no engine reader found (full-image scan, 0 hits)". That scan proves
nothing — defines are matched by name from the effect file, not by an exe string. Once the `.prp`
normal map is bound, `GLOW_ENABLED` and `cEmissiveColor` on the `.prp` **are** consumed by
`model_common.fxh`. Replace those two omissions with the real behaviour (glow only when the `.prp`
says `GLOW_ENABLED 1`), and say in your report which file:line the corrected claim rests on.

## The four tasks

### 1. SimplePBR `.prp` normal maps (16,413 declarations)

- Where: `PropModels.cs:192` only loads `propNormal` for `isTerrain || (isPlant && NormalMapEnabled)`;
  `PlacementGraphic.cs:214` hard-codes `NormalEnabled: false` for `.prp` materials.
- Do: bind the `.prp` normal for SimplePBR when its MATERIAL enables `NORMAL_ENABLED`, through the
  existing model-normal decode (above). Count resolved / NOT FOUND per run, like the Terrain and Plant
  lines next to it (`PropModels.cs:220-222`).
- Done when: a log line `props SimplePBR cPropNormalTex: N resolved, M NOT FOUND (model_common.fxh:392-460)`,
  and a before/after screenshot pair of one prop-heavy island (`moderate_3rdparty06_01` is fine)
  showing normal detail on SimplePBR props and **no** new white glow.

### 2. PropGrid `.prp` metallic maps (5,585)

- Where: the PropGrid `models.Add` at `PropModels.cs:202-215` never sets `MetallicPath`; the placement
  loop does (`PropModels.cs:475`), and the binder already handles it (`Dx12Viewer.cs:4412,4582`).
- Do: fill `MetallicPath` from the `.prp` MATERIAL when `METALLIC_TEX_ENABLED` is set, same rule as the
  placement loop. No new decode.
- Done when: the existing `metallic/AO` and `N/N metallic map(s) bound` lines count PropGrid props too.

### 3. Silent unresolved prop resources (279, e.g. `flowers_earth_diff.psd` x255)

- Where: `IslandScene.PropUnresolved` is consumed only by `IslandPacker.cs:218-266` and
  `IslandReferenceAudit.cs:613`; the viewer never prints it.
- Do: print it in the viewer as `NOT FOUND prop resource <path> (named by <prp>)`, deduplicated, with
  an omission code so `tools/omission_baseline.py` gates it. If a path is a known authoring-only
  placeholder, classify it as such in the line — do not hide it.
- Done when: `moderate_*` islands that name `flowers_earth_diff.psd` show the line, and
  `summary.json` `codes` carries the new code.

### 4. `prop_sets.xml` not consumed (240 islands)

- Where: `IslandSceneLoader` records `IslandVegetationPropSet(Name, PropSetsFile, Listed)`; nothing in
  the viewer reads it, and a missing/unlisted set is silent.
- Do (this task only): print one line per island — the set name, whether `prop_sets.xml` lists it, and
  `RenderOmission` that the scatter (`CPropSet::Load 0x141e03c50`) is not run. Do **not** implement the
  scatter in this task; that is a feature with its own investigation.
- Done when: every island prints the set line or an explicit "no VegetationPropSetName".

## Acceptance for the whole batch

1. `dotnet build` warning-free.
2. All-island placement scan in one process:
   `IslandViewer.exe --scan-placements` -> `%TEMP%\opencode\placements-scan\report.md`. It must still
   say 0 failed and 0 "needs a look" (the current baseline).
3. Render gate over all islands (one frame each); no new FAIL.
4. `python -I tools/omission_baseline.py compare --since <run start> --baseline <latest>`: the only new
   codes are the ones tasks 3 and 4 add, and you list them.
5. Report counts with the report path. "Looks right on one island" is not acceptance.

Run the heavy steps one at a time, with the game closed. If anything in this brief turns out wrong
when you read the code, stop and report it with file:line instead of working around it.
