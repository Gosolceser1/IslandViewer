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
