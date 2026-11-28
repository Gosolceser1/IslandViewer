# Clean Code audit — 2026-11-15

Game: tool        Topic: process
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

First measured pass of the repository against *Clean Code* (R. C. Martin; the summary at
`https://gist.github.com/wojteklu/73c6914cc446146b8b533c0988cf8d29`), the binding
`docs/process/ENGINEERING-STANDARDS.md` and `docs/process/clean-code.md`. It records what is
measurably wrong, what this pass fixed, and the order the rest is taken in. It does not claim the
code is clean: 218 functions are still longer than the 60-line target.

## 1. Baseline pinned before any change

| gate | command | result |
|---|---|---|
| build | `dotnet build tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release` | **0 warnings / 0 errors** |
| tests | `dotnet test … -c Release --no-build` | **484/484 passed**, 0 skipped |
| reader audit (1800) | `SequenceCore --island-audit "<game>" <csv>` | **301/301 audited, 0 failed**, 0.8 min; the only finding is the allowed `data/sessions/_benchmark/...` fixture (Terrain fields absent, reported) |
| prop population (117) | `IslandViewer --dump-props` per island | **145/145** fingerprints byte-identical through the loader splits (`C9701322…`); **replayed 2026-11-15** after all loader/material changes: 42,993 lines, **0 diff lines**, content SHA-256 `71D32167…` (LF; the scratch artifact's CRLF is the only byte delta) |
| placement scan (1800) | `IslandViewer --scan-placements` | **301 clean, 0 need a look, 0 failed**, 0 naming an unshipped file, 2.8 min; report `%TEMP%\opencode\placements-scan\report.md` |
| frame baseline | 1280×720, `--scene-time 12.5 --warmup 1` | 1800 `88DED0E2…`, 117 `4322A9C1…`, unchanged through every renderer split |
| whitespace | `dotnet format … whitespace --verify-no-changes` | see §4 — failed before, passes after |
| line endings | `git ls-files --eol` | 1,511 tracked files stored LF; 391 worktree CRLF + 35 mixed |
| encoding | byte scan of the 548 `*.cs` files | 10 had a UTF-8 BOM, 538 did not |

**Citation caveat (2026-11-15).** The repository's docs quote `file:line` for the code. This pass moved
methods and types into partial files, so line numbers in older docs that cite a split file now point
into the pre-split layout. The entry-point file keeps its name and the parts are listed in
`docs/process/SPLIT-PLANS-2026-11-15.md` and §4; no doc claim was rewritten, because re-deriving
hundreds of line numbers would risk silently changing what a citation says. Treat a `file:line` in a
split file as "this file's topic", and use the part name for exact location.

The counts are from the tree at 2026-11-15 01:22; re-run the commands at the end of this file to
refresh them.

## 2. Size census (measured, not estimated)

| measure | value | how |
|---|---:|---|
| source files / lines (`src`) | 520 / 92,522 | `Get-ChildItem src -Recurse -Filter *.cs` excluding `bin`/`obj` (after the loader/pipeline/command/frame/reference splits) |
| test files / lines (`tests`) | 67 / 5,809 | same, `tests` |
| methods ≥ 60 lines | **238** | brace-matching census over `src` (excludes type declarations) |
| methods ≥ 100 lines | **109** | same |
| methods ≥ 200 lines | **23** | same |
| files with ≥ 2 top-level types | **45** | regex over `^(public|internal) … (class|record|struct|interface|enum)` |
| tracked docs (`*.md`) | 413 (397 with a header block) | `python -I tools/docs_index.py` |
| tracked tool files | 216 (143 `.py`, 18 `.ps1`, 18 `.csproj`) | `git ls-files tools` |

The method census is a heuristic: it starts at a member declaration and counts to the matching
brace, so a multi-line expression-bodied member or an unusual signature can be missed. The trend,
not the last digit, is the finding. The count rises when one long method becomes several helpers
(`PropScene.Load` went 1,130 → 330 while three extracted functions are themselves long); the
**largest** method and the shape of the top of the list are the signal, not the count alone.

Largest functions (the split queue, longest first):

| lines | site |
|---:|---|
| 426 | `src/IslandEditor.Viewer/PropModels.PlacementLoad.cs:25` `LoadPlacements` (459 at the start of its split) |
| 311 | `src/IslandEditor.Viewer/Terrain/TintAtlas.cs:144` `Build` (neutral allocation and lattice setup extracted) |
| 330 | `src/IslandEditor.Viewer/PropModels.cs:68` `PropScene.Load` (1,130 → 330, §4 items 7-9) |
| 273 | `src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs:359` `Load` (map statistics, grit selection, surface layers and coverage maps extracted) |
| 132 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs:871` `Initialize` (now the init orchestrator) |
| 300 | `src/IslandEditor.Viewer/App/Options.cs:56` `Parse` |
| 297 | `src/IslandEditor.Viewer/Rendering/Clusters/Dx12Viewer.Clusters.cs:94` `CreateDistanceClusters` |
| 296 | `src/IslandEditor.Formats/Archive/GameFileDatabase.cs:332` `Parse` |
| 287 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:29` `CreatePropGeometry` |
| 276 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:586` `DrawProps` |

Multi-type files worth knowing: `IslandPages.cs` (9 types), `FxoDocument.cs` (9),
`WaterfallEffect.cs` (9), `RenderPath.cs` (7), `ObjectConfig.cs` (6).

## 3. Scorecard against the rules

| Clean Code rule | measured state | verdict |
|---|---|---|
| General: standard conventions | no `.editorconfig` before this pass; formatter and tree disagreed on EOL and indentation | **fixed here** (§4) |
| General: boy-scout, root cause | the repo's own standards already require this; 10 dated correction ledgers exist | enforced by process |
| Design: prefer polymorphism to `if`/`switch` | per-game branches remain inside `PropScene.Load` (`.cfg` vs `.prp`), and `Program.Main` dispatches every command in one switch | **open** |
| Design: dependency injection / Law of Demeter | passes own their GPU objects; `Dx12Viewer` partials still reach shared fields (`CreatePipeline`, `RecordFrame`) | **open** |
| Names: descriptive, no encodings | no Hungarian prefixes found in `src`; names are domain terms (`PropScene`, `TerrainNodeSelection`) | pass at sample level |
| Names: magic numbers → constants | guarded by `AGENTS.md` and `tools/projects/HardcodeAudit`; not re-audited here | unverified this pass |
| Functions: small, one thing | 218 ≥ 60 lines; 21 ≥ 200 lines | **open — main debt** |
| Functions: few arguments | `Options` had **41 positional parameters** (`Options.cs:12` as of `55f6189`), built once; now required init properties with one object initializer | **fixed for `Options`**; other wide signatures remain |
| Functions: no flag arguments | `RecordFrame(bool screenshot, bool readback)` (`Dx12Viewer.Frame.cs:415`) is a flag pair | **open** |
| Comments: no commented-out code | 7 regex hits for comment-then-code, **all prose** (e.g. `PostChain.cs:466`); 0 commented-out statements | pass |
| Comments: intent, not restatement | code carries shipped `file:line` citations; no obvious noise at sample | pass at sample level |
| Structure: files small, one concept | 45 files hold ≥ 2 top-level types; `PropModels.cs` is 1,805 lines | **open** |
| Objects: small, one responsibility | `PropScene.Load` mixes .prp and .cfg loading, texture resolution, logging and summaries | **open** |
| Tests: one command, fast, repeatable | `dotnet test` runs 484 in ~32 s, 0 skipped | pass |
| Tests: coverage of refactor seams | renderer/loader changes need the all-island gates, not unit tests alone | process gate |
| Code smells: needless repetition | not measured with a token-level clone detector this pass | unverified |
| Code smells: opacity | `PropScene.Load` (1,130 lines, 20+ counters) is the clearest instance | **open** |

Threading, per the standards (`no .Result`, `no .Wait`):

| site | code | note |
|---|---|---|
| `Window/WpfViewerHost.cs:287` | `task.Result` inside `ContinueWith` after `IsFaulted` check | continuation already completed; not a deadlock, still a rule violation |
| `Window/GamePicker.cs:268` | same pattern in `Dispatcher.BeginInvoke` | same |
| `Core/Common/StreamingLog.cs:346` | `Task.Wait(timeout) && Task.Result` | wait has a timeout; `Result` is unreachable on timeout |
| `Rendering/OceanWaves117.cs:1168` | `_go[worker].Wait()` | thread join at shutdown; a comment should say so |

## 4. Fixed in this pass

1. **Generated data is out of the source tree.** `work/` (7,550.5 MiB, 11,770 files) and `reference/`
   (863.8 MiB, 98,499 files) moved to `C:\Users\vadim\Desktop\IslandEditor-Old-data\` with a
   junction at the old path; counts verified before = after. `dist/`, `external/`, `workspace/`
   were already moved. Phase 2 of `REFACTOR-EXECUTION-2026-11-15.md` is complete.
   Commit `55f6189`.
2. **Line endings defined and applied.** `.gitattributes` (`* text=auto eol=lf`, CRLF only for
   `.cmd`/`.bat`, binaries marked) and `.editorconfig` (`charset = utf-8`, LF, tabs, 4).
   331 tracked text files were converted CRLF→LF. 16 files in HEAD carried a UTF-8 BOM and lost it
   (10 `*.cs` + 6 docs/tools); the strip pass reported 336 because the conversion itself had added a
   BOM to every file it rewrote, and that pass reverted those too, leaving them byte-identical. The
   net content diff is those 16 BOM-only lines plus the WIP files that were already dirty.
3. **Duplicate document removed.** `docs/anno117/cheat-notifications/NOTIFICATIONS.md` was
   byte-identical (34,228 B, MD5 `1D01F134473BD80EB772D31B27B2585F`) to
   `docs/anno117/NOTIFICATIONS.md`; it is now a pointer with a header block. One copy, one source.
4. **Authored content under version control.** `mods/` (95 files) and `opencode.jsonc` were
   untracked although `docs/REPO-LAYOUT.md` documents them as project content. Commit `55f6189`.
5. **Formatting gate made real.** `dotnet format … whitespace --verify-no-changes` went from
   failing on every file (no `.editorconfig`) to passing over all projects; see the run log path
   recorded in `REFACTOR-EXECUTION-2026-11-15.md`.
6. **`Options` construction is named.** The record had 41 positional parameters and one construction
   site; it is now a record of required init properties built with a named object initializer
   (`src/IslandEditor.Viewer/App/Options.cs`). A new option can no longer be silently passed in the
   wrong position. Build 0/0, tests 484/484.
7. **`PropScene.Load`, first split step (the 117 `.cfg` path).** The 1,130-line method lost its
   `.cfg` document branch to `src/IslandEditor.Viewer/PropModels.CfgLoad.cs`
   (`LoadCfgDocument`, 208 lines) behind a typed `CfgDocumentCounters` record; `Load` is 992 lines.
   Behaviour proven identical, not assumed: build 0/0, tests 484/484, format clean, **145/145
   Anno 117 islands** `--dump-props` fingerprints byte-identical (SHA-256 `C9701322…`, 42,993
   lines, 0 non-zero exits on either arm) and 4 Anno 1800 islands identical. The gate method is §7.
8. **`PropScene.Load`, second split step (the 1800 `.prp` path).** `LoadPrpDocument` now lives in
   `src/IslandEditor.Viewer/PropModels.PrpLoad.cs` (278 lines) behind a typed
   `PrpDocumentCounters` record; `Load` is 832 lines. Same gate as item 7: build 0/0, tests
   484/484, format clean, **145/145** Anno 117 fingerprints still byte-identical to the step-1
   baseline (`C9701322…`, 0 diff lines), and 6 sample islands (4×1800, 2×117) identical between
   the step-1 and step-2 binaries.
9. **`PropScene.Load`, third split step (placements).** Static placement resolution and its whole
   report moved to `src/IslandEditor.Viewer/PropModels.PlacementLoad.cs` (`LoadPlacements`, 514
   lines, one responsibility: placements); `Load` is **330 lines** (from 1,130). Same gate: build
   0/0, tests 484/484, format clean, **145/145** Anno 117 fingerprints still byte-identical
   (`C9701322…`, 0 diff lines), 6 sample islands identical between step-2 and step-3 binaries.
10. **Placement report separated.** The ~100 lines of placement logging moved from `LoadPlacements`
    to `PlacementReport.Write` (`src/IslandEditor.Viewer/PropModels.PlacementReport.cs`, 104 lines);
    the report body moved verbatim and the DTO's property names are the resolution locals on
    purpose. `LoadPlacements` is 458 lines. Same gate: build 0/0, tests 484/484, format clean,
    **145/145** Anno 117 fingerprints byte-identical to step 3, 6 sample islands identical.
11. **`CreatePipeline`, first renderer split (prop root signature).** The pure description block at
    `Dx12Viewer.Pipelines.cs:334-412` moved to `PropRootSignatureDescription()` (82 lines);
    `CreatePipeline` is 419 lines (from 498). Gate: build 0/0, tests 484/484, and both frame
    baselines reproduced exactly — Anno 1800 `moderate_l_01` `88DED0E2…`, Anno 117
    `celtic_island_large_01` `4322A9C1…` at 1280×720, `--scene-time 12.5 --warmup 1`
    (`docs/audit/STORAGE-CLEANUP-2026-11-15.md`). The dead `staticSamplers` block was left in
    place and is noted in `docs/REFACTOR-NOTES.md` §1.
12. **Second command extraction (`--xml-audit`).** Moved to `XmlAuditCommand` (47 lines), including
    its 3-arg-vs-≥4-arg archive-index rules; `Main` is 948 lines (from 972). Gate: build 0/0, tests
    484/484, format clean, and five invocations (bare, game only, numeric index, CSV+index, invalid
    index) had byte-identical stdout, stderr and exit codes before/after.
13. **Third renderer split (terrain root signature).** `TerrainRootSignatureDescription()` (158 lines)
    now owns the terrain/water description; `CreatePipeline` is 265 lines (498 → 419 → 265). Gate:
    build 0/0, tests 484/484, both frame baselines byte-identical (`88DED0E2…`, `4322A9C1…`). The
    dead `staticSamplers` block is still in place, noted in `docs/REFACTOR-NOTES.md` §1.
14. **Third command extraction (`--island-files`, `--archive-files`).** Both moved to
    `IslandFileCommands` (37 lines) with their style-B usage guards; `Main` is 938 lines (from 948).
    Gate: build 0/0, tests 484/484, format clean; short forms and both valid audits produced
    byte-identical stdout, stderr, exit codes and CSV hashes (21,489 B / 96,545 B).
15. **Terrain shader/PSO family extracted.** `CompileTerrainShaders`, `TerrainInputElements`,
    `CreateTerrainPipelines` and `CreateBakePipeline` now own the terrain and bake pipelines;
    `CreatePipeline` is **211 lines** (498 → 419 → 265 → 211). Gate: build 0/0, tests 484/484, both
    frame baselines byte-identical (`88DED0E2…`, `4322A9C1…`); all stage assignments stayed in
    `CreatePipeline` and no PSO field was reworded.
17. **Prop PSO family extracted.** `PropPixelSource`, `PropInputElements` and `CreatePropPipelines`
    now own the prop/terrain-decal/water-stencil PSOs and their logs; `CreatePipeline` is **137
    lines** (498 → 419 → 265 → 211 → 137). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical; the opaque → two-sided → decal → terrain-decal → water-stencil order and the
    `#define PROP_DECAL` compile are unchanged.
18. **Shadow block extracted; `CreatePipeline` split complete.** `CreateShadowPass` returns the
    initialized pass and `CreateShadowMapBindings` takes it as a parameter (no null-forgiving on the
    field), so the dependency is explicit. `CreatePipeline` is **132 lines** (498 → 419 → 265 → 211 →
    137 → 132) and is now the frame/PSO orchestrator only. Gate: build 0/0, tests 484/484, both frame
    baselines byte-identical. The dead `staticSamplers` block remains a separate cleanup
    (`docs/REFACTOR-NOTES.md` §1).
16. **Fourth command extraction (`--save`, `--engine-ini`).** Both branches and their private helpers
    moved to `SavegameCommand` and `EngineIniCommand` (40 + 33 lines); `Main` is 896 lines (from 938).
    Gate: build 0/0, tests 484/484, format clean; four invocations (short save, missing save,
    default engine.ini, missing engine.ini) byte-identical in stdout, stderr and exit code.
19. **Fifth command extraction (`--scene-capture`, `--dump-settings`, `--dump-camera`).** All three
    moved to `SceneCommands` (27 lines) with their style-A guards staying in `Main`. The file stayed
    896 lines because the three branch bodies were already one line each. Gate: build 0/0, tests
    484/484, format clean; dump-settings, dump-camera, the short scene-capture crash and an
    unknown-island capture were byte-identical (the crash still reports `Program.cs:683`).
20. **Sixth command extraction (`--water-audit`, `--waterfalls`, `--water-splines`).** Moved to
    `WaterCommands` (29 lines) with their exact expressions and the waterfall comment; `Main` is 894
    lines. Gate: build 0/0, tests 484/484, format clean. Water-audit CSVs were byte-identical
    (406,166 B, SHA-256 `31D5E636…`); stdout differed only in the commands' own FileDB/scan timing
    lines, and the short-form crash line shifted by the expected −2 lines.
21. **Dead sampler block deleted.** The never-read `staticSamplers` array (69 lines, the only
    occurrence of the name in `src`) is gone; `CreatePipeline` is **64 lines**. Gate: build 0/0,
    tests 484/484, both frame baselines byte-identical. `docs/REFACTOR-NOTES.md` §1 is resolved.
22. **Twelve thin audit delegates extracted.** `Linkage`, `Managers`, `Corpus`, `IslandAudit`,
    `IslandData`, `Scale`, `EditorLevel`, `IslandRefs`, `ValidateIsland`, `Sessions`, `Names` and
    `VerifyAll` moved to `AuditCommands` (84 lines). `Main` stays 894 lines because each body was one
    line. Gate: build 0/0, tests 484/484, format clean; all 12 short forms byte-identical and the
    valid `--names`/`--sessions` runs identical after normalising only the FileDB reader's own
    `in <n> ms` timing lines.
23. **`LoadPlacements`, first step (mesh decode).** The decal/`TryFind`/`Read` block moved to
    `DecodePlacementMesh` (the missing-file string is unchanged); `LoadPlacements` is 444 lines. Gate:
    build 0/0, tests 484/484, **145/145** Anno 117 `--dump-props` fingerprints byte-identical to
    step 4 (`C9701322…`, 0 diff lines), and the four 1800 sample islands identical between the
    step-4 and step-5 binaries.
25. **`LoadPlacements`, steps 2-3.** `ReportGraphicMissing` owns the config-missing classification
    (kept in the caller's first-sight order) and `ComposePlacementInstance` owns the transform tuple;
    `LoadPlacements` is **431 lines** (from 459). Gate: build 0/0, tests 484/484, **145/145** Anno 117
    fingerprints byte-identical to step 5 (`C9701322…`, 0 diff lines), four 1800 sample islands
    identical between the step-5 and step-6 binaries.
24. **`--island-origin` extracted.** Moved verbatim to `IslandOriginCommand` (45 lines, including the
    null-`originProblem` print and the archive-order comment); `Main` is 866 lines. Gate: build 0/0,
    tests 484/484, format clean; valid and unknown-island runs byte-identical, short-form crash
    shifted by the expected −28 lines.
26. **`--latest-audit` extracted.** The 124-line body (archive `Parallel.For`, stale/missing walk,
    census, exit rule) moved verbatim to `LatestAuditCommand` (140 lines); `Main` is **743 lines**
    (from 866). Gate: build 0/0, tests 484/484, format clean; the valid run was byte-identical
    (1,769 B, 38 archives, 436,789 records, `stale 0 missing 0`, exit 0) and the short-form crash
    shifted by the expected −123 lines.
27. **`RecordFrame`, first step (MSAA resolve).** The eight-line resolve block moved to
    `ResolveMsaaTarget()` with the GPU mark; `RecordFrame` is 433 lines (from 440). Gate: build 0/0,
    tests 484/484, both frame baselines byte-identical (`88DED0E2…`, `4322A9C1…`). The rest of the
    phase map and its fence/transition hazards are in `docs/process/SPLIT-PLANS-2026-11-15.md`.
28. **`RecordFrame`, second step (sky phase).** The sky `switch`, its `IsReady` guards, the unknown-sky
    throw and `GpuMark.Sky` moved verbatim to `DrawSky(viewProjection)`; `RecordFrame` is **403
    lines** (from 433). Gate: build 0/0, tests 484/484, both frame baselines byte-identical; the GPU
    mark order and all resource transitions are unchanged.
30. **`RecordFrame`, third step (reflections).** The planar reflection pass, its blur and both GPU
    marks moved verbatim to `RecordReflections()`; `RecordFrame` is **398 lines** (from 403). Gate:
    build 0/0, tests 484/484, both frame baselines byte-identical.
32. **`RecordFrame`, fourth step (output copy).** The three mutually exclusive readback/WPF/present
    arms moved verbatim to `CopyFrameOutput(readback)`, including every resource transition;
    `RecordFrame` is **367 lines** (from 398). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical.
34. **`RecordFrame`, fifth step (decals + waterfalls).** The stencil-gated decal pass, the ungated
    terrain decals and the waterfall particles moved verbatim to
    `DrawDecalsAndWaterfalls(viewProjection, frustum, screenshot)`, with both GPU marks;
    `RecordFrame` is **355 lines** (from 367). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical.
29. **`--archive-audit` extracted.** The 63-line db-vs-merged comparison moved verbatim to
    `ArchiveAuditCommand` (80 lines), including the `.a7m|member` virtual-record rule and the
    **unconditional exit 0**; `Main` is 681 lines. Gate: build 0/0, tests 484/484, format clean;
    the valid run was byte-identical (173 B: 442,067 live records, 441,372 merged, 695 virtual
    members, 0 differences) and the short-form crash shifted by the expected −62 lines.
31. **Four RDA probes extracted.** `--db-info`, `--extract`, `--find` and `--archive` moved to
    `ArchiveProbeCommands` (125 lines), preserving the raw-`args[3]` write in `--archive` versus the
    full-path write in `--extract`; `Main` is **593 lines** (from 681). Gate: build 0/0, tests
    484/484, format clean; all four short forms and the four valid runs identical, including the
    written files (extract 6,563 B `022DC7A0…`, archive 3,222,729 B `B71A9DF4…`).
33. **Six FileDB document commands extracted.** `--doc`, `--doc-save`, `--doc-save-all`,
    `--doc-tree`, `--doc-text`, `--doc-attrs` and `DecodeText` moved to `FileDbDocCommands`
    (157 lines), preserving the `--doc` catch and the unguarded `--doc-save` parse; `Main` is
    **488 lines** (from 593). Gate: build 0/0, tests 484/484, format clean; 7 valid arms identical
    after normalising only the reader's own 2 timing lines, `--doc-save`/`--doc-save-all` outputs
    byte-identical (22 B), and the invalid-document catch/no-catch behaviour unchanged.
35. **Four height/mesh commands extracted.** `--height-mesh`, `--height-field`, `--height-page` and
    `--mesh-stats` moved to `HeightMeshCommands` (115 lines), preserving the `_CTT` decompress branch,
    the binary write path and every size computation; `Main` is **410 lines** (from 488). Gate: build
    0/0, tests 484/484, format clean; valid runs identical after normalising only the reader's timing
    lines, and the 557,584-byte height-field output byte-identical (`55FABB…`).
36. **`RecordFrame`, sixth step (scene-target bind).** The null check, MSAA RTV selection, depth
    handle, render-target bind and both clears moved to `BindSceneTarget()`, which returns the
    `(Rtv, Dsv)` pair; `RecordFrame` is **334 lines** (from 355). Gate: build 0/0, tests 484/484, both
    frame baselines byte-identical.
37. **The legacy fallback extracted; `Program.Main` is now dispatch only.** The 155-line fallback and
    its four helpers (`Report`, `TryRead`, `WriteDocumentInfo`, `WriteBuffers`) moved verbatim to
    `DefaultSequence` (202 lines); `Program.cs` is **227 lines** (zero-arg guard, token chain,
    `PrintUsage`). The fallback body was re-indented to the file's two-tab depth before commit — the
    formatter did not catch it. Gate: build 0/0, tests 484/484, format clean; both fallback runs
    identical after normalising only reader timing, and the invalid-folder exception keeps its type,
    message and `GameFileDatabase.Open` frame (the only delta is the extra `DefaultSequence.Run`
    frame, as expected).
38. **`RecordFrame`, seventh step (draw state).** Viewport/scissor, root signature/heap/table,
    cbScattering, tint CBV, aspect/view-projection/frustum, node selection and the SceneSetup mark
    moved to `SetSceneDrawState()`, which returns `(Aspect, ViewProjection, Frustum)`;
    `RecordFrame` is **308 lines** (from 334). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical.
39. **`RecordFrame`, eighth step (water phase) — split complete.** The whole water block (scene
    colour/depth copies, surf dispatch, FFT/117 spectrum, physical waves, ocean/river draws, shadow
    widen/restore pair, `_oceanFftDispatches`, four GPU marks and the ending descriptor rebind) moved
    verbatim to `RecordWaterPasses(rtv, dsv, aspect, viewProjection)`; `RecordFrame` is **170 lines**
    (from 440) and is now the frame orchestrator. Gate: build 0/0, tests 484/484, both frame
    baselines byte-identical. The frame phase map is in `docs/process/SPLIT-PLANS-2026-11-15.md`.
40. **`IslandReferenceAudit`, first step (totals).** The pure `KindTotals`/`Totals` pair (59 lines)
    moved verbatim into `IslandReferenceAudit.Totals.cs` as a partial of the existing
    `public static partial class`, so no call site changed. Gate: build 0/0, tests 484/484, format
    clean; a full `--island-refs` run produced **byte-identical** CSV, report `.md` and unresolved
    CSV (`3E99468C…`, `884E75C0…`, `AAB7BE2B…`), and stdout identical after normalising only the
    reader's decimal `in <n> ms` timings.
41. **`IslandReferenceAudit`, second step (census).** `Census` (with its static `Followed`) and
    `FieldRow` moved verbatim into `IslandReferenceAudit.Census.cs` (118 lines); the main file is
    1,137 lines and the diff is a pure deletion. Gate: build 0/0, tests 484/484, format clean; a full
    301-island `--island-refs` run (213 s/arm) produced byte-identical CSV, report `.md` and
    unresolved CSV (`3E99468C…`, `884E75C0…`, `AAB7BE2B…`), stdout identical after timing
    normalisation only.
42. **`IslandReferenceAudit`, third step (IslandRun).** The whole nested `IslandRun` (banner,
    primary constructor, `_local`, all methods — 511 lines) moved verbatim into
    `IslandReferenceAudit.IslandRun.cs`; the main file is **625 lines** (from 1,137), a pure
    deletion. Primary-constructor parameters were verified to be used only inside the moved type.
    Gate: build 0/0, tests 484/484, format clean; the full 301-island `--island-refs` (212.7 s/arm)
    produced byte-identical CSV, report and unresolved CSV, stdout identical after timing
    normalisation only.
43. **`TintAtlas.Build`, first step (neutral allocation).** The atlas allocation and the encoded-
    neutral row fill moved to `CreateNeutralAtlas(width, height)` (the 128/255 vs identity note moved
    with it); `Build` is **327 lines** (from 345). Gate: build 0/0, tests 484/484, both frame
    baselines byte-identical.
44. **`IslandRun` material and ambient methods split out.** `IslandRun` became `partial`; `MaterialSet`
    and `Ambient` (155 lines with their banners) moved verbatim to
    `IslandReferenceAudit.IslandRun.Materials.cs`; the part is **365 lines** (from 521). The primary
    constructor stayed on the existing declaration. Gate: build 0/0, tests 484/484, format clean; the
    full 301-island `--island-refs` produced byte-identical CSV/report/unresolved outputs.
45. **`IslandRun` prop-file methods split out.** `PropFiles`, `ResolveDescriptor`, `KindOfPropFile` and
    `IsTexture` (72 lines with their banner) moved verbatim to
    `IslandReferenceAudit.IslandRun.Props.cs`; the part is **292 lines** (from 365). Gate: build 0/0,
    tests 484/484, format clean; the full 301-island `--island-refs` produced byte-identical
    CSV/report/unresolved outputs.
46. **`IslandRun` placement methods split out.** `Placements` and `WalkPlacementData` (62 lines with
    their banner) moved verbatim to `IslandReferenceAudit.IslandRun.Placements.cs`; the part is
    **229 lines** (from 292). Gate: build 0/0, tests 484/484, format clean; the full 301-island
    `--island-refs` produced byte-identical outputs.
47. **`Dx12Viewer.Initialize`, first step (descriptor heaps).** The RTV/DSV/SRV heap creation moved to
    `CreateDescriptorHeaps()` (the slot-map comment moved with it); `Initialize` is **294 lines**
    (from 302). The `InitStage` call stays in `Initialize`, so the init-stage log contract is
    unchanged. Gate: build 0/0, tests 484/484, both frame baselines byte-identical.
48. **`IslandRun` ground-object and map-image methods split out.** `GroundObjects` and `MapImages`
    (67 lines with their banners) moved verbatim to `IslandReferenceAudit.IslandRun.World.cs`; the
    part is **162 lines** (from 229). Gate: build 0/0, tests 484/484, format clean; the full
    301-island `--island-refs` produced byte-identical outputs.
50. **`IslandRun` document methods split out.** `EngineDocuments`, `CensusDocument` and `WalkTags`
    (95 lines with their banners) moved verbatim to
    `IslandReferenceAudit.IslandRun.Documents.cs`; the IslandRun part is **67 lines** (from 162).
    Gate: build 0/0, tests 484/484, format clean; the full 301-island `--island-refs` produced
    byte-identical outputs.
49. **`Dx12Viewer.Initialize`, second step (adapter budgets).** The DXGI local/non-local budget query
    and the DedicatedVideoMemory texture-budget line moved to `ApplyAdapterBudgets(adapter)`; the
    budget-is-not-a-viewer-constant comments moved with them. `Initialize` is **275 lines** (from
    294). Gate: build 0/0, tests 484/484, both frame baselines byte-identical.
51. **`Dx12Viewer.Initialize`, third step (queue/timers).** The direct queue, GPU timers, static
    uploader and adapter record moved to `CreateQueueAndTimers(adapter)` with the timer-label comment;
    `Initialize` is **268 lines** (from 275). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical.
52. **Reference-audit `Families` split out.** `FamilyRow`, the `IslandFolder` regex and `Families`
    (48 lines with the shared-pool banner) moved verbatim to
    `IslandReferenceAudit.Families.cs`; the core file is **577 lines** (from 625). Gate: build 0/0,
    tests 484/484, format clean; the full 301-island `--island-refs` produced byte-identical outputs.
53. **`Dx12Viewer.Initialize`, fourth step (swap chain/presenter).** The WPF shared-surface presenter
    and the flip-discard swap chain moved to `CreateSwapChainOrPresenter(adapter)`, with both comments
    and the frame-index record; `Initialize` is **236 lines** (from 268). Gate: build 0/0, tests
    484/484, both frame baselines byte-identical.
54. **Reference-audit `Report` and text helpers split out.** `Report` (112 lines) moved to
    `IslandReferenceAudit.Report.cs` and the six text helpers (79 lines, doc comments kept) to
    `IslandReferenceAudit.Text.cs`; the core file is **386 lines** (from 577). Gate: build 0/0,
    tests 484/484, format clean; the full 301-island `--island-refs` produced byte-identical
    outputs.
55. **`Dx12Viewer.Initialize`, fifth step (depth resources).** The depth buffer, its DSV, the depth SRV
    and the depth copy moved to `CreateDepthResources()`; `Initialize` is **233 lines** (from 236).
    Gate: build 0/0, tests 484/484, both frame baselines byte-identical.
56. **Reference-audit static tables split out.** `KindInfo`, `Kinds`, `FollowedFields`,
    `UnfollowedFields`, `FamilyVerdict` and `ReferencedExtensions` (259 lines with all doc comments)
    moved verbatim to `IslandReferenceAudit.Tables.cs`; the core file is **123 lines** (from 386:
    class doc + `Run`), and the four usings that became unused were removed (build + tests prove the
    removal is compile-only). Gate: build 0/0, tests 484/484, format clean; the full 301-island
    `--island-refs` produced byte-identical CSV/report/unresolved outputs. The reference audit is now
    twelve focused partials.
57. **`Dx12Viewer.Initialize`, sixth step (command infrastructure).** The per-frame allocators, load
    command list, fence and `BeginLoadBatch` call moved to `CreateCommandInfrastructure()`, documented
    as requiring `CreatePipeline` first; `Initialize` is **226 lines** (from 233). Gate: build 0/0,
    tests 484/484, both frame baselines byte-identical.
58. **`TerrainMaterialColors.Load`, first two steps.** The material-map statistics moved to
    `ReportMapStatistics(map, gridWidth, gridHeight, unitScale)` and the grit-material selection plus
    both per-material grit lines to `SelectGritMaterials(parameters, set)`; `Load` is **289 lines**
    (from 324). Gate: build 0/0, tests 484/484, both frame baselines byte-identical.
59. **`IslandScaleAudit`, first step (rows).** `ScaleRow` and `OversizedProp` (27 lines with their
    banner) moved verbatim to `IslandScaleAudit.Rows.cs`; the core file is **1,122 lines** (from
    1,150). Gate: build 0/0, tests 484/484, format clean; a full 301-island `--scale-audit` run
    (38 s/arm) produced **byte-identical** CSV and report (`B14F782C…`, `82533063…`), stdout
    identical after normalising only FileDB timing lines.
60. **`IslandScaleAudit`, second step (`Weighted`).** The `Weighted` class (79 lines with its doc)
    moved verbatim to `IslandScaleAudit.Weighted.cs`; the core file is **1,042 lines** (from 1,122).
    Gate: build 0/0, tests 484/484, format clean; the full 301-island `--scale-audit` run (38 s/arm)
    produced byte-identical CSV and report, stdout identical after FileDB-timing normalisation only.
61. **`Dx12Viewer.Initialize`, seventh step (debug layer + device).** The debug-layer acquisition
    moved to `AcquireDebugLayer()` returning `(Pointer, Enabled)` and device creation plus the
    InfoQueue attach to `CreateDevice(adapter, debugPointer, debugLayerEnabled)`; the pointer
    lifetime stays inside `CreateDevice`'s `finally` and the rethrow-on-enabled-path is unchanged.
    `Initialize` is **132 lines** (from 226) and is now the init orchestrator. Gate: build 0/0,
    tests 484/484, both frame baselines byte-identical; a `--debug-device` smoke run printed
    "debug layer enabled" + "ID3D12InfoQueue attached" and exited 0.
62. **`IslandScaleAudit`, third step (state types).** `PropWorld`, `PropAggregate` and `Population`
    (100 lines with docs) moved verbatim to `IslandScaleAudit.State.cs`; the core file is **942
    lines** (from 1,042). Gate: build 0/0, tests 484/484, format clean; the full 301-island
    `--scale-audit` run produced byte-identical CSV and report.
63. **`TerrainMaterialColors.Load`, next two steps.** The four set-level surface layers moved to
    `LoadSurfaceLayers(source, setText)` (same evaluation order) and the grit/cliff coverage plus
    slush maps to `LoadCoverageMaps(source, profile, island, worldX, worldZ)` (both NOT FOUND prints
    kept); `Load` is **273 lines** (from 289). Gate: build 0/0, tests 484/484, both frame baselines
    byte-identical.
64. **`IslandScaleAudit`, fourth step (text helpers).** `Min`, `Max`, `Mean`, `Pearson`, `N`, `Corr`,
    `Triple` and `Quote` (47 lines with docs) moved verbatim to `IslandScaleAudit.Text.cs`; the core
    file is **894 lines** (from 942). Gate: full tests build 484/484 with format clean (re-run after a
    concurrent viewer edit landed); the full 301-island `--scale-audit` run produced byte-identical
    CSV and report.
65. **`TintAtlas.Build`, second step (lattice).** The coverage-lattice setup (lattice level/span,
    cell counts, clipped flag, mask, draw levels) moved to `CreateTintLattice(...)`; `Build` is
    **311 lines** (from 327). Gate: build 0/0, tests 484/484, both frame baselines byte-identical.
66. **`IslandScaleAudit`, fifth step (`Csv`).** `Csv` (40 lines with its banner) moved verbatim to
    `IslandScaleAudit.Csv.cs`; the core file is **853 lines** (from 894). Gate: build 0/0, tests
    484/484, format clean; the full 301-island `--scale-audit` run produced byte-identical CSV and
    report.
67. **`IslandScaleAudit`, sixth step (`Report`).** `Report` and `AddCorrelation` (265 lines with their
    banner) moved verbatim to `IslandScaleAudit.Report.cs`; the core file is **587 lines** (from 853).
    Gate: build 0/0, tests 484/484, format clean; the full 301-island `--scale-audit` run produced
    byte-identical CSV and report.
68. **`IslandScaleAudit`, seventh step (measure group).** `Audit`, `AddComponent`, `Bucket`, the four
    scale parsers, `ReadPropGrid` and `WorldSize` (258 lines) moved verbatim to
    `IslandScaleAudit.Measure.cs`; the core file is **327 lines** (from 587). Gate: build 0/0, tests
    484/484, format clean; the full 301-island `--scale-audit` run produced byte-identical CSV and
    report.
69. **`IslandScaleAudit`, final step (prop-world test) — split complete.** `Oversized`, `MeshFiles`,
    `RegionOf`, `ResolvePath`, `Decode` and the `[GeneratedRegex] MeshPath` method (215 lines) moved
    verbatim to `IslandScaleAudit.PropWorldTest.cs`; the core file is **111 lines** (from 327: usings,
    class doc, tables and `Run`), with six now-unused usings removed as a compile-only cleanup. Gate:
    build 0/0, tests 484/484, format clean; the full 301-island `--scale-audit` run produced
    byte-identical CSV and report. The scale audit is now nine focused partials (1,207 lines total).

What this pass did **not** do: it did not change rendering, loading, game-data reads or any
observable behaviour. All 484 tests and the warning-free build are the evidence.

## 5. Next work, in order

Each step keeps the gates in §1 green and adds the stronger gate its area requires
(`AGENTS.md`: all-island reader audit, `--dump-props`, per-island frame, size classes).

| # | step | reason | acceptance |
|---|---|---|---|
| P0-1 | `PropScene.Load` split: `.cfg`, `.prp`, placements and the placement report are **done 2026-11-15**; `Load` is 330 lines, `LoadPlacements` 458. Next: per-placement extraction inside `LoadPlacements`, then `Sequence.Program.Main` (874) | worst function in the tree; two games in one loop | 145/145 117 fingerprints identical after every step |
| P0-2 | ~~`Sequence.Program.Main` → one command class per `--switch`~~ **DONE 2026-11-15**: 41 commands in 16 classes + `DefaultSequence`; `Program.cs` 990 → **227 lines**, dispatch only | — | all compared CLI arms identical |
| P0-3 | ~~`Dx12Viewer.CreatePipeline` → root signature + one method per PSO family~~ **DONE 2026-11-15**: 498 → 132 lines; root signatures, terrain/bake, prop and shadow units are separate methods | remaining cleanup: dead `staticSamplers` block | build + both frame hashes identical |
| P0-4 | Replace the three `.Result` sites with `await`, keeping the UI-thread continuations | standards §7 | build + manual picker/settings smoke (documented as manual) |
| P1-1 | ~~`Options`: 41 positional parameters → init-only properties or grouped option records~~ **DONE 2026-11-15**: required init properties + one named object initializer | largest signature in the tree | build 0/0, tests 484/484 |
| P1-2 | Split the 45 multi-type files, largest first (`WaterfallEffect.cs`, `IslandPages.cs`, `FxoDocument.cs`) | one concept per file | build + tests; no path citations broken (`tools/docs_refs.py`) |
| P2-1 | Census of the 143 tracked Python tools against documents that cite them; move uncited ones out of `tools/` | Phase 5 of the refactor plan | citation census report; nothing cited is removed |
| P2-2 | Archive the 35 `Status: historical` docs under `docs/archive/` with `MOVED.md` rows | layout plan step 8 | `python -I tools/docs_index.py` regenerates; 0 dead links |

## 6. How to reproduce the measurements

```powershell
# size and long functions
Get-ChildItem src -Recurse -File -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
  Measure-Object -Line

# line endings and encoding (expect 0 crlf/mixed, 0 BOM)
git ls-files --eol | Where-Object { $_ -match 'w/(crlf|mixed)' }

# gates
dotnet build tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release
dotnet test  tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release --no-build
dotnet format tests\IslandEditor.Tests\IslandEditor.Tests.csproj whitespace --verify-no-changes --no-restore
python -I tools\docs_index.py
```

## 7. Characterization gate for loader refactors

A prop-loader refactor is accepted only when the log proves it changed nothing. `--dump-props`
prints the complete prop load report (PropGrid, 117 documents, placements, omissions). Capture it
per island before and after, strip the run-specific prefix, keep the report lines, and diff:

```powershell
$v = '<binary>\IslandViewer.dll'
$fp = & dotnet $v $game $island --dump-props 2>&1 | Out-String
($fp.TrimStart([char]0xFEFF) -split "`r?`n") |
  ForEach-Object {
    $_ -replace '^\[\d\d:\d\d:\d\d\]\[\d+\]\[\s*\w+\]\s*','' `
       -replace '^rd3d::CIslandViewer::\w+:\s*','' `
       -replace 'runs\\[0-9a-f]{8}','runs\<id>'
  } |
  Where-Object { $_ -match '^(props|placement|NOT FOUND|RenderOmission|default|water)\b' }
```

Two arms are required: build the pre-change binary by restoring `HEAD`'s version of the changed
file into the tree, `dotnet build … -o <dir>`, then restore the working copy. Confirm the two
`IslandViewer.dll` SHA-256 values differ before reading any comparison; two identical binaries are a
null result, not a pass.

Measured 2026-11-15 for §4 items 7-10:

- 145/145 Anno 117 islands from `--list-islands`, **0 non-zero exits on every arm**;
- fingerprint files byte-identical across arm 1 (HEAD before the split), arm 2 (after `.cfg`),
  arm 3 (after `.prp`), arm 4 (after placements) and arm 5 (after the placement report): SHA-256
  `C970132219FAA5F9A4BED7676A1370E0921C114DC163F1AE1786AF0A2478D030`, 42,993 lines;
- 4 Anno 1800 islands (128/192/768 WS plus an empty-page island) identical, and 6 sample islands
  identical between each consecutive pair of binaries;
- artifacts: `C:\Users\vadim\Desktop\IslandEditor-Old-data\cleanup-gates\{old,new,step2,step3,step4}.fp.txt`.

## 8. Final verification (clean tree, 2026-11-15)

Run after the last split, with `src`/`tests` `bin`/`obj` deleted first, so every artifact below came
from a from-zero build (viewer.dll 07:58:31, SequenceCore.dll 07:58:30).

| gate | result |
|---|---|
| build from zero | **0 warnings / 0 errors** |
| tests | **484/484**, 0 skipped |
| whitespace | **exit 0** |
| 117 fingerprint | **145/145** islands, 42,993 lines, **0 diff** vs `step6.fp.txt`; LF content SHA-256 `71D32167…` (stored artifact is the same content in CRLF, `C9701322…`) |
| frame 1800 `moderate_l_01` | `88DED0E204A92F694BAA0247D3DF4A709A63B58A5F64D6EEC6B6EB06849B4C6A` |
| frame 117 `celtic_island_large_01` | `4322A9C193DE3F2AB53B307E738573D037755007BB3EECB8394CD781B6B94D88` |
| reader audit (1800) | 301/301 audited, 0 failed, 0.8 min; CSV **byte-identical** to the earlier run; the single finding is the allowed `_benchmark` fixture |
| placement scan (1800) | **301 clean, 0 need a look, 0 failed**, 0 naming an unshipped file, 2.9 min |
| reference audit | last run: CSV/report/unresolved hashes `3E99468C…` / `884E75C0…` / `AAB7BE2B…`, byte-identical across every step |
| scale audit | last run: CSV/report `B14F782C…` / `82533063…`, byte-identical across every step |

Working tree at verification: no untracked files and no modified file from this pass; the only
modified files are the ten pre-existing files another session is editing, which this pass never
staged or changed.

The pass is behaviour-preserving by evidence, not by assertion: the 145-island prop fingerprint is
the strongest loader gate, the two frame hashes are the renderer gate, and both audits' file outputs
are byte-identical after every split.
