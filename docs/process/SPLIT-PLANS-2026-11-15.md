# Split plans — 2026-11-15

Game: tool        Topic: process
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

Durable summary of the two team analyses behind the in-progress splits. The full reports are not
checked in; these are the ordered steps and the traps that must survive the next session. Line
numbers were measured at HEAD `29da27b` and shift with each extraction — locate blocks by identifier.

## `Sequence.Program.Main` (948 lines after two extractions)

Ordered steps from the analysis:

1. `ShaderAuditCommand` — done (`f95316f`).
2. `XmlAuditCommand` — done (`f82005d`).
3. The three usage-guard commands: `--save`, `--island-files`, `--archive-files`.
4. The thin one-line delegates, grouped by family (13 files proposed: Stream, Install, Audit, Water,
   Scene, Shader, IslandDump, ArchiveAudit, ArchiveProbe, FileDbDoc, HeightMesh, IslandOrigin,
   LatestAudit, DefaultSequence).
5. The fallback `:733` game-folder path and its helpers `Report`/`TryRead`/`WriteDocumentInfo`/
   `WriteBuffers`.

Traps that make this split dangerous:

- Two guard styles: style A (`args.Length >= N && token`) falls through to the default path when
  short; style B (token only, length checked inside) prints usage and returns 2. Four branches are
  style B: `--save`, `--island-files`, `--archive-files`, `--xml-audit`.
- `--xml-audit` has a unique rule: exactly 3 numeric args = archive index (no CSV); at ≥4 args
  `args[2]` is always the CSV even if numeric, and `args[3]` must parse.
- `--archive-audit` returns 0 even when it counts mismatches; do not turn it into a failure.
- `--doc` catches exceptions, `--doc-save` and the fallback `Open` do not; a top-level try/catch
  would change output and exit codes.
- Raw vs full path is mixed deliberately (`--archive` writes raw `args[3]`, `--extract` full-paths).
- `PrintUsage` lists only 9 of the 46 tokens; do not expand it during a move.

## `Dx12Viewer.CreatePipeline` (419 lines after one extraction)

Ordered steps:

1. `PropRootSignatureDescription` — done (`a8c46f3`).
2. `TerrainRootSignatureDescription` (the terrain/water description block).
3. `CompileTerrainShaders` + `TerrainInputElements` + `CreateTerrainPipelines` +
   `CreateBakePipeline`.
4. `CreateShadowPass` + `CreateShadowMapBindings` (keep the `stage` reassignment between them in
   the parent).
5. `CreatePropPipelines` with `PropPixelSource` + `PropInputElements`; keep the prop/decal
   mutation order inside one method.
6. The cluster `if` stays inline (fail-soft, catches everything itself).

Order constraints:

- `_shadowPass.Initialize` before `WriteShadowMapSrv(6, _shadowPass.Map)`.
- `_props.RootSignature` before any prop PSO/description use.
- Terrain bytecode and input elements before the terrain and bake PSOs.
- `_terrainPipeline` before the command list is created.
- Prop PSO mutation order: opaque → two-sided → decal pixel shader → terrain decal → water-stencil
  decal.
- `PC.CreateRootSignature` before `PC.CreatePipelines`; same for the eye-adaptation pass.

The dead `staticSamplers` block is a separate cleanup (`docs/REFACTOR-NOTES.md` §1).

## `PropModels.PlacementLoad.LoadPlacements` (459 lines)

The 30 scalar tallies + 11 collections are shared by the whole placement loop, so the safe order is:

1. `DecodePlacementMesh(source, part, out meshError)` — the decal/`TryFind`/`Read` block, no tallies,
   no log, no `continue`.
2. `ReportGraphicMissing(configPath, graphic, reportedConfigs, missingFiles, unresolved)` — the
   `graphic.Missing` classification; keep `PlacementGraphic.Resolve` and the cache store in the
   caller so first-sight order is unchanged.
3. `ComposePlacementInstance(placement, part, placementScale, placementRotation)` — the pure
   transform tuple.

Do not extract the material-group body or the instance emission until the counters are grouped: both
mutate 15-25 tallies and would otherwise need a 40-parameter signature.

Hazards:

- Five `continue`s: part-level at the invisible and decode-failure tests, material-group-level at
  cutout, no-UV and no-texture. A helper must return an outcome the caller `continue`s on at the
  same loop level.
- `modelIndices` lifecycle spans the cache lookup, the store and the emission; keep them in the loop.
- `models.Add` order fixes model indices; `placementOrigins[allInstances.Count]` must be written
  before the matching `allInstances.Add`.
- `PlacementGraphic.Resolve` logs from inside and must fire once per config in placement order.
- `reportedConfigs` is first-writer-wins across three sites; do not reorder the Adds.

## `Dx12Viewer.RecordFrame` (433 lines)

Phase map (line numbers at `cce9936`, shift as phases move): prologue/reset (inline only, holds the
caller's fence contract), residency/camera (425-440), pre-scene technique set (444-464), reflection
(466-475), scene target bind (477-501), draw state/camera (503-529), opaque set (531-569), sky
(571-606), water (608-746), decals/waterfalls (748-764), MSAA resolve (769-776, now
`ResolveMsaaTarget`), aerial perspective (778-791), eye adaptation (792-793), post + GPU timer
resolve (795-809), overlay (811-815), output copy/present (817-848), submit (850-853, inline only).

Suggested order: `DrawSky(viewProjection)`, `RecordReflections()`, `CopyFrameOutput(bool readback)`,
`DrawDecalsAndWaterfalls(vp, frustum, screenshot)`, `BindSceneTarget()`/`SetSceneDrawState()`, and
`RecordWaterPasses(rtv, dsv, aspect, viewProjection)` last.

Hazards:

- No fence wait inside `RecordFrame`: callers wait before it and signal after.
- Command-list lifetime: reset at the top, close + execute + `DrainValidation` at the bottom.
- GPU marks must stay in enum order; `GpuTimers.Resolve` follows the last mark.
- Never split a resource-transition pair (`_sceneColor`, `_msaaColor`, `_depth`, shadow map,
  `_sceneColorCopy`, back buffer).
- The water block rebinds the root signature/heap/table at its end; keep that state exactly.
- Closures in the technique sets capture locals; pass them explicitly.
- `readback |= screenshot` happens before the overlay/output branches; pass the final value.
- P0 (prologue) and P16 (submit) stay inline: they are the frame acquire/submit contract.

## `IslandReferenceAudit` (1,313 lines)

The class is already `public static partial`, so every extraction is a verbatim move into a new part
with unchanged nested names and no call-site churn. Order:

1. `Totals`/`KindTotals` → `IslandReferenceAudit.Totals.cs` — **done 2026-11-15**.
2. `Census` + `FieldRow` (961-1072) → `IslandReferenceAudit.Census.cs` — **done 2026-11-15**.
3. `IslandRun` whole (388-896) → `IslandReferenceAudit.IslandRun.cs` — **done 2026-11-15** (the
   primary constructor stayed with the moved type; no other part names it).
4. Per-kind splits inside `IslandRun`: material set + ambient, prop files, placements, ground objects +
   map images and **documents + census done 2026-11-15** (`IslandRun` is partial; parts: Materials
   168, Documents 106, Props 80, World 78, Placements 70; the remaining IslandRun.cs is 67 lines with
   `Audit`/`CsvRows`/`Add`/`Resolve`). Main core: `Families` **done**, `Report` and text helpers
   **done 2026-11-15** (core **123 lines**: class doc + `Run`; Report 119, Text 87, Families 56,
   Tables 264; the IslandRun parts are separate). **The reference-audit split is complete.**
5. Static tables (40-297) can move early; keep `ReferencedExtensions` with its readers/writers.

Hazards: CSV row order = island order × per-island kind order; report samples are first-encounter
order; the first 20 failures print in island order; `ReferencedExtensions` is static mutable state;
the invariant culture must be set before any `:N0`; CSV and unresolved CSV use different newline
semantics (`WriteAllText` vs `WriteAllLines`).

## `IslandScaleAudit` (1,150 lines)

Already `public static partial` (required by its `[GeneratedRegex]` partial method, which must stay in
exactly one part), so every extraction is a verbatim move with no call-site edits. Order:

1. `ScaleRow` + `OversizedProp` → `IslandScaleAudit.Rows.cs` — **done 2026-11-15**.
2. `Weighted` → `.Weighted.cs` — **done 2026-11-15**; `PropWorld`/`PropAggregate`/`Population` →
   `.State.cs` — **done 2026-11-15** (core 942).
3. `Min`/`Max`/`Mean`/`Pearson`/`N`/`Corr`/`Triple`/`Quote` → `.Text.cs` — **done 2026-11-15**;
   `Csv` → `.Csv.cs` — **done 2026-11-15**; `Report` + `AddCorrelation` → `.Report.cs` — **done
   2026-11-15** (core 587).
4. `Audit` + scale parsers → `.Measure.cs` — **done 2026-11-15**; `Oversized`/`MeshFiles`/`RegionOf`/
   `ResolvePath`/`Decode` + the generated-regex method → `.PropWorldTest.cs` — **done 2026-11-15**
   (core **111 lines**: usings, class doc, tables, `Run`). **The scale-audit split is complete.**

Hazards: CSV row order and floating-point summation order follow island enumeration order (Pearson,
Mean/Weighted sums); the oversized Top-5 tie-break has no final key, so insertion order decides ties;
no static mutable state; `Population` must stay one instance per run.
