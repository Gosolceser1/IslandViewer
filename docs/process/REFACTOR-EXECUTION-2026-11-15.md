# Refactor execution plan — 2026-11-15

Status: current
Last verified: 2026-11-15

The project has no version control and ~20 GB of generated data mixed into the source tree. This plan
fixes that in five phases. **Behaviour must not change**: every phase builds with 0 warnings, keeps
`dotnet test -c Release` green (477/477), and renders the same frames to the same hashes before it is
accepted.

Frame hashes used as the gate (from `docs/audit/OCEAN117-GPU-2026-11-14.md` §3 and
`docs/audit/PERF-BASELINE-2026-11-14.md`):

```
117 water A/B   GPU B61F26D4869C   CPU 2CAC85284354   (--scene-time 12.5, celtic_island_large_01)
117 population  tools/render-gate.ps1 → 145/145 islands, exit 0 + DX12 frame, 13 world sizes
1800 smoke      ISLAND_FRAME_BENCH=200 --size 1280x720 → frame line + screenshot
```

## Coding standard (Clean Code, R. C. Martin — summary by wojteklu, applied)

| rule | how it is applied here |
|---|---|
| keep it simple | a pass does one thing; no catch-all `if`s for two games |
| root cause | a wrong pixel is traced to the data/reader/shader that produced it, never patched by a constant |
| polymorphism over `if/else`/`switch` | the per-game renderer becomes a type (Anno1800Renderer / Anno117Renderer), not `if (profile.Id == …)` in a pass |
| separate multi-threading | the loading screen, log writer and worker pool each own their thread and their state; no shared mutable state without a documented owner |
| dependency injection, Law of Demeter | a pass receives the resources it draws; it does not reach through `Dx12Viewer`'s fields |
| descriptive, searchable names | `_propDump` not `_pd`; no Hungarian prefixes |
| magic numbers → named constants | every game value comes from `GameProfile`/shipped data; a viewer rule is a named `const` with the reason in its name |
| no flag arguments | split `Draw(x, bool shadow)` into `DrawShadow`/`DrawOpaque` |
| small functions, one thing | target < 60 lines; the long ones are the first split targets |
| comments explain intent | no restating the code; shipped `file:line` evidence is a comment of record |
| vertical structure | declarations near use, related functions adjacent, downward call order |
| boundary conditions in one place | clamping/eviction/LOD thresholds live in one type, not in every call site |

## Phases

### Phase 1 — version control + frame gate — DONE (2026-11-15)

```
f2627ac  Baseline before refactor: current viewer state        1320 files
b327d8c  Ignore vendored third_party binaries
9bf5bdd  Ignore every binary input (exe/dll/pdb/bndb/archives)
75f156b  Ignore disassembler/capture databases and python caches
5d54785  Track the analysis tooling scripts                    216 files, 1.3 MB
```
1,536 tracked files, `.git` 20.7 MiB, 0 binaries in HEAD. Frame gate: `tools/render-gate.ps1`
(already used for the 117 population gate).

### Phase 2 — generated data out of the tree — DONE, then deleted (2026-11-15)

The refactor brief of 2026-11-15 superseded the archive plan: **delete regenerable data, do not
archive it.** The junctions at `work/`, `reference/`, `dist/`, `external/` and `workspace/` were
removed, and the archive entries were deleted. Measured ledger:
`docs/audit/STORAGE-CLEANUP-2026-11-15.md`.

| dir | size | outcome |
|---|---:|---|
| `dist` | 253.9 MB / 421 files | deleted (published build, regenerable) |
| `workspace` | 128.0 MB / 809 files | deleted (scratch runs) |
| `work` | 7,550.5 MB / 11,770 files | deleted (snapshots, repeated test runs; findings live in `docs/`) |
| `reference` | 863.8 MB / 98,499 files | deleted (extracted assets/shaders, re-extractable) |
| `external` | 262.2 MB / 1,045 files | kept (third-party guide, not regenerable) |
| `src`/`tests` `bin`/`obj` | 96.2 MB | rebuildable; delete with `dotnet clean` after the in-flight build |

The source tree now contains no generated data directory. The small `cleanup-gates` evidence folder
(fingerprints, current binary, frame baselines) stays outside the repository.

### Standards pass — 2026-11-15

The repository had no formatting declaration, so `dotnet format` and the tree disagreed on every
file. Added and applied:

- `.gitattributes`: `* text=auto eol=lf`; CRLF only for `.cmd`/`.bat`; binary assets marked.
- `.editorconfig`: `charset = utf-8`, `end_of_line = lf`, tabs with width 4 for C#; spaces for
  JSON/XML/Markdown/csproj; generated trees (`docs/`, `external/`, `third_party/`, `tools/ghidra*`)
  excluded.
- 331 tracked text files converted CRLF→LF; 16 files that carried a UTF-8 BOM had it removed; 1 file
  reflowed where trailing comments caused horizontal alignment.

Gates after the pass: build **0 warnings / 0 errors**, tests **484/484**, and
`dotnet format … whitespace --verify-no-changes` **exit 0** over all projects. The audit with the
full measurement and the remaining work is `docs/process/CLEAN-CODE-AUDIT-2026-11-15.md`.

### Code splits — started 2026-11-15

| step | change | gate |
|---|---|---|
| 1 | `PropScene.Load` 1,130 → 992 lines; the 117 `.cfg` document branch moved to `PropModels.CfgLoad.cs` (`LoadCfgDocument`, 208 lines) | 484/484 tests; 145/145 Anno 117 `--dump-props` fingerprints byte-identical; 4 Anno 1800 islands identical |
| 2 | `PropScene.Load` 992 → 832 lines; the 1800 `.prp` branch moved to `PropModels.PrpLoad.cs` (`LoadPrpDocument`, 278 lines) | same gate: 145/145 117 identical to the step-1 fingerprint; 6 sample islands identical |
| 3 | `PropScene.Load` 832 → 330 lines; placement resolution and report moved to `PropModels.PlacementLoad.cs` (`LoadPlacements`, 514 lines) | same gate: 145/145 117 identical to the step-2 fingerprint; 6 sample islands identical |
| 4 | placement logging moved out of `LoadPlacements` into `PlacementReport.Write` (104 lines); `LoadPlacements` 514 → 458 | same gate: 145/145 117 identical to the step-3 fingerprint; 6 sample islands identical |
| 5 | renderer: `CreatePipeline` 498 → 419 lines; the pure prop root-signature description moved to `PropRootSignatureDescription()` (82 lines) | build 0/0, tests 484/484, both frame baselines byte-identical (1800 `88DED0E2…`, 117 `4322A9C1…`) |
| 6 | renderer: `CreatePipeline` 419 → 265 lines; the terrain/water description moved to `TerrainRootSignatureDescription()` (158 lines) | same frame gate: both baselines byte-identical |
| 7 | renderer: `CreatePipeline` 265 → 211 lines; terrain shaders, input elements, terrain/reflection PSOs and bake PSO moved to four methods | same frame gate: both baselines byte-identical |
| 8 | renderer: `CreatePipeline` 211 → 137 lines; prop pixel source, prop input elements and the whole prop/decal PSO family moved to three methods | same frame gate: both baselines byte-identical |
| 9 | renderer: `CreatePipeline` 137 → 132 lines; shadow pass creation and map bindings split, with the pass passed explicitly to the binding method | same frame gate: both baselines byte-identical |
| 10 | renderer: dead `staticSamplers` block deleted (69 lines); `CreatePipeline` is 64 lines | build 0/0, tests 484/484, both frame baselines byte-identical |
| 11 | loader: `LoadPlacements` 459 → 444 lines; placement mesh decode moved to `DecodePlacementMesh` | 145/145 117 fingerprints byte-identical to step 4; 4 Anno 1800 sample islands identical |
| 12 | loader: `LoadPlacements` 444 → 431 lines; missing-file classification and transform composition moved to two helpers | 145/145 117 fingerprints byte-identical to step 5; 4 Anno 1800 sample islands identical |
| 13 | frame: `RecordFrame` 440 → 433 lines; the MSAA resolve block moved to `ResolveMsaaTarget()` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 14 | frame: `RecordFrame` 433 → 403 lines; the sky switch, throw and GPU mark moved to `DrawSky(viewProjection)` | same frame gate: both baselines byte-identical |
| 15 | frame: `RecordFrame` 403 → 398 lines; the reflection pass, blur and both marks moved to `RecordReflections()` | same frame gate: both baselines byte-identical |
| 16 | frame: `RecordFrame` 398 → 367 lines; the readback/WPF/present copy arms moved to `CopyFrameOutput(readback)` | same frame gate: both baselines byte-identical |
| 17 | frame: `RecordFrame` 367 → 355 lines; the decal pass, terrain decals and waterfalls moved to `DrawDecalsAndWaterfalls(vp, frustum, screenshot)` | same frame gate: both baselines byte-identical |
| 18 | frame: `RecordFrame` 355 → 334 lines; the scene-target bind/clear moved to `BindSceneTarget()` returning `(Rtv, Dsv)` | same frame gate: both baselines byte-identical |
| 19 | frame: `RecordFrame` 334 → 308 lines; viewport/root state, camera matrices, frustum and node selection moved to `SetSceneDrawState()` | same frame gate: both baselines byte-identical |
| 20 | frame: `RecordFrame` 308 → 170 lines; the whole water phase moved to `RecordWaterPasses(rtv, dsv, aspect, viewProjection)` | same frame gate: both baselines byte-identical |
| 21 | audits: `IslandReferenceAudit` gained a `Totals.cs` partial (59 pure lines); no call site changed | 484/484; full `--island-refs` CSV/report/unresolved hashes byte-identical |
| 22 | audits: `Census` + `FieldRow` → `IslandReferenceAudit.Census.cs` (118 lines); main file 1,251 → 1,137 | full `--island-refs` 301 islands: three outputs byte-identical, exit 0 |
| 23 | audits: whole nested `IslandRun` → `IslandReferenceAudit.IslandRun.cs` (521 lines); main file 1,137 → 625 | full `--island-refs` 301 islands: three outputs byte-identical, exit 0 |
| 24 | tint: `TintAtlas.Build` 345 → 327 lines; neutral atlas allocation/fill moved to `CreateNeutralAtlas` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 25 | audits: `IslandRun` partial; material/ambient methods → `IslandReferenceAudit.IslandRun.Materials.cs` (168 lines), part 521 → 365 | full `--island-refs` 301 islands: three outputs byte-identical |
| 26 | audits: prop-file methods → `IslandReferenceAudit.IslandRun.Props.cs` (80 lines), part 365 → 292 | full `--island-refs` 301 islands: three outputs byte-identical |
| 27 | audits: placement methods → `IslandReferenceAudit.IslandRun.Placements.cs` (70 lines), part 292 → 229 | full `--island-refs` 301 islands: three outputs byte-identical |
| 28 | device init: `Dx12Viewer.Initialize` 302 → 294 lines; descriptor heaps moved to `CreateDescriptorHeaps()` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 29 | audits: ground objects + map images → `IslandReferenceAudit.IslandRun.World.cs` (78 lines), part 229 → 162 | full `--island-refs` 301 islands: three outputs byte-identical |
| 30 | device init: `Dx12Viewer.Initialize` 294 → 275 lines; adapter budget query moved to `ApplyAdapterBudgets(adapter)` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 31 | audits: documents + census methods → `IslandReferenceAudit.IslandRun.Documents.cs` (106 lines), part 162 → 67 | full `--island-refs` 301 islands: three outputs byte-identical |
| 32 | device init: `Dx12Viewer.Initialize` 275 → 268 lines; queue/timers/uploader/adapter moved to `CreateQueueAndTimers(adapter)` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 33 | audits: `Families` + `FamilyRow` + `IslandFolder` → `IslandReferenceAudit.Families.cs` (56 lines); core 625 → 577 | full `--island-refs` 301 islands: three outputs byte-identical |
| 34 | device init: `Dx12Viewer.Initialize` 268 → 236 lines; swap chain/presenter moved to `CreateSwapChainOrPresenter(adapter)` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 35 | audits: `Report` → `.Report.cs` (119), six text helpers → `.Text.cs` (87); core 577 → 386 | full `--island-refs` 301 islands: three outputs byte-identical |
| 36 | device init: `Dx12Viewer.Initialize` 236 → 233 lines; depth buffer/DSV/SRV/copy moved to `CreateDepthResources()` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 37 | audits: static tables → `.Tables.cs`, core 386 → 123 lines (class doc + `Run`), unused usings removed | full `--island-refs` 301 islands: three outputs byte-identical |
| 38 | device init: `Dx12Viewer.Initialize` 233 → 226 lines; allocators/list/fence/load batch moved to `CreateCommandInfrastructure()` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 39 | materials: `TerrainMaterialColors.Load` 324 → 289 lines; map statistics and grit selection moved to helpers | build 0/0, tests 484/484, both frame baselines byte-identical |
| 40 | audits: `IslandScaleAudit` rows → `.Rows.cs` (34 lines); core 1,150 → 1,122 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 41 | audits: `Weighted` → `.Weighted.cs` (84 lines); core 1,122 → 1,042 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 42 | device init: `Dx12Viewer.Initialize` 226 → 132 lines; debug layer + device creation moved to `AcquireDebugLayer()` / `CreateDevice(...)` | build 0/0, tests 484/484, both frames identical, `--debug-device` smoke passed |
| 43 | audits: `PropWorld`/`PropAggregate`/`Population` → `.State.cs` (105 lines); core 1,042 → 942 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 44 | materials: `Load` 289 → 273 lines; surface layers and coverage maps moved to helpers | build 0/0, tests 484/484, both frame baselines byte-identical |
| 45 | audits: statistics/format helpers → `.Text.cs` (54 lines); core 942 → 894 | full `--scale-audit` 301 islands: CSV and report byte-identical; full tests build green after the concurrent viewer edit landed |
| 46 | tint: `TintAtlas.Build` 327 → 311 lines; lattice setup moved to `CreateTintLattice(...)` | build 0/0, tests 484/484, both frame baselines byte-identical |
| 47 | audits: `Csv` → `.Csv.cs` (48 lines); core 894 → 853 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 48 | audits: `Report` + `AddCorrelation` → `.Report.cs` (273 lines); core 853 → 587 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 49 | audits: measure group → `.Measure.cs` (271 lines); core 587 → 327 | full `--scale-audit` 301 islands: CSV and report byte-identical |
| 50 | audits: prop-world test group → `.PropWorldTest.cs` (227 lines); core 327 → 111, unused usings removed | full `--scale-audit` 301 islands: CSV and report byte-identical |

The next step is the per-placement extraction inside `LoadPlacements`, then `Sequence.Program.Main`
(874 lines); each step repeats the same characterization gate
(`CLEAN-CODE-AUDIT-2026-11-15.md` §7).

### Phase 3 — split the engines

`src/IslandEditor.Viewer` (222 files) carries both games behind scattered `if game == …` checks. Target:

```
src/IslandEditor.Viewer.Shared/     passes, DX12 plumbing, camera, input, logging, loading screen
src/IslandEditor.Viewer.Anno1800/   forward renderer: terrain/cluster/prop/shadow/water chain
src/IslandEditor.Viewer.Anno117/    deferred renderer: G-buffer, hi-Z, tiled/clustered resolve, ocean
```

The contracts for both already exist (`docs/anno1800/engine/ENGINE-RENDER-CONTRACT.md`,
`docs/anno117/ENGINE-117-RENDER-CORE.md`) and are the specification each renderer is built against.
No shared abstraction is introduced unless both games' own bytes agree on it.

### Phase 4 — one class per pass

`Dx12Viewer` spans 22 files and every pass reaches into its shared state. Target: a pass type per pass
(`TerrainPass`, `PropPass`, `ShadowPass`, `WaterPass`, `OceanPass117`, `SkyPass`, `PostChain`,
`OverlayPass`), each with an explicit `Record(in FrameContext)`; `Dx12Viewer` keeps device/queue/frame
ownership only.

### Phase 5 — tools and docs

One document per topic, one set of assistant rules (`.opencode/`, `.claude/`, `.cursor/`, `AGENTS.md`
currently overlap and can contradict), and the 387 Python scripts under `tools/` reduced to the ones a
document actually cites.

## Report format per phase

```
commit:        <sha> <subject>
build:         0 warnings / 0 errors
tests:         477/477
frames:        <hash before> == <hash after> (or the diff and why)
sizes:         files / bytes before → after
not done:      <items with the reason>
```
