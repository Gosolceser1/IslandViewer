# Anno 1800 — viewer literals, fallbacks and stand-ins (code audit)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-24 (newest sources: `audit/ANNO1800-TYPED-FALLBACKS-2026-11-24.md`, `audit/PROJECT-AUDIT-TOOLS.md` tooling note); §1.1 typed-value status re-grepped in `src/` (read-only) on 2026-11-27
Supersedes: `anno1800/archive/HARDCODE-SWEEP.md`, `anno1800/archive/testings/VIEWER-SUPPORT.md`,        Superseded by: -
`anno1800/audit/ANNO1800-TYPED-FALLBACKS-2026-11-24.md`, `anno1800/audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md`,
`anno1800/audit/DATA-VS-CODE-VIEWER.md`, `anno1800/audit/DEBUGGER-AUDIT.md`, `anno1800/audit/HARDCODE-AUDIT-2026-11-07.md`,
`anno1800/audit/HARDCODE-CORE.md`, `anno1800/audit/HARDCODE-FORMATS.md`, `anno1800/audit/HARDCODE-SEQUENCE.md`,
`anno1800/audit/HARDCODE-VIEWER-REST.md`, `anno1800/audit/INVENTED-AUDIT.md`, `anno1800/audit/PROJECT-AUDIT-CORE.md`,
`anno1800/audit/PROJECT-AUDIT-SEQUENCE.md`, `anno1800/audit/PROJECT-AUDIT-TOOLS.md`, `anno1800/audit/READER-AUDIT.md`,
`anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md`
Primary elsewhere (generated listings, kept as files, summarised in §11, not pasted):
`anno1800/audit/HARDCODE-AUDIT.md` (1,513 rows, `tools/projects/HardcodeAudit`), `anno1800/audit/HARDCODE-AUDIT-TABLES.md`
(644 rows, same tool, later run), `anno1800/audit/PREDEFINED-VALUES.md` (520 literals, `tools/projects/PredefinedTrace`).
Regenerate them with the tools rather than editing them. Also the stand-in audit data `audit/standin-audit-2026-11-07/sites.tsv`
and `literals.tsv`, and `audit/OMISSION-BASELINE-2026-11-07.json`.
Ledger rows: none yet — proposed rows in §Z

**What this document is.** Every source is a point-in-time audit of the viewer's own code (`src/IslandEditor.*`,
`tools/`), not a statement about the engine. A `src/...cs:NNN` cite is a **dated reference** to the tree on the
audit's date; line numbers drift. Engine facts the audits cite (addresses, shipped file fields, data counts) are kept
with their labels; their subject documents are `ANNO1800-07-ISLAND-DOCUMENTS.md`, `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`,
`ANNO1800-09-TERRAIN-PAGES-MESH.md`, `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`, `ANNO1800-12-PROPS-RENDER.md`,
`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`, `ANNO1800-04-RDM-MESH-SKELETON.md`, `water/ANNO1800-WATER.md`.

**Column rules for the distilled tables (§2, §3, §5–§10, §12; condensing pass 2026-11-27).** Each source subheading is a
bold row; each finding is one row: *literal / finding* (the source's literal and its one-line verdict), *file:line* (as of
the audit date; drifts), *status* (`fixed` / `open` / `kept` = verified, no defect / `unknown` = not re-checked; taken from
the source's own wording or subheading, or marked "re-grep 2026-11-27" where it was re-checked in the tree read-only), and
*engine fact / evidence* (every address, shipped field, shader line and count the row relied on, with its label
CONFIRMED / PROVEN / INFERRED / MEASURED / NOT FOUND where the source gave one). Prose lines whose tokens are all carried
elsewhere were dropped; the full prose stays in the archived sources under `anno1800/archive/superseded-2026-11-27/`.
Engine facts the history depends on (the `0x8f` TERRAIN_SET_NODE_DATA chain, `MinY` trunc / `MaxY` `ceilf` `0x14499c1dc`,
the `CTerrainMeshClusterTree` layout at `island+0x148`, the 2,604,348-node live read) are kept **verbatim** in §3 "4.A".

Order: §1–§2 are the **current** lists (2026-11-24). §3 onward are the 2026-11-03..11-08 audits, kept as **history**
with a status per row: *fixed* (the source or a later source says so), *open* (no later fix recorded), *unknown*
(not re-checked). Where a row was re-grepped on 2026-11-27 it says so.

## 0. Section map

Condensed 2026-11-27: §1, §4, §C, §O, §N, §Z hand-written; §2, §3, §5–§10, §12 rebuilt from the 2026-11-27 digest as one table per audit area (column rules above). Document went from 2,905 to 1,683 lines; the gate (`coverage.py`) stays at 0 missing.

| source (date) | § here |
|---|---|
| `audit/ANNO1800-TYPED-FALLBACKS-2026-11-24.md` (2026-11-24) — intro, "Typed values (remove)", "Neutral identities (keep only if logged)" | §1.0, §1.1, §1.2 |
| `audit/PROJECT-AUDIT-TOOLS.md` (2026-11-07, tooling note 2026-11-24) — §0 verdicts, §1 hardcode audits, §2 build config (2.1–2.3), §3 `tools\annore` (3.1–3.7), §4 ShaderAudit, §5 DdsAudit, §6 SoundAudit/RdaConsole/FileDbDiff, §7 VisualTest.ps1 (7.1–7.4), §8 path tables, §9 correct-as-is | §2.0–§2.9 (same numbering) |
| `audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md` (2026-11-08) — §1 method, §2 defects, §3 run-time codes, §4.A/A′/B/C/D, §5 126 literals, §6 next | §3.1–§3.8 |
| `audit/DATA-VS-CODE-VIEWER.md` (2026-11-08) — §1 sample, §2 stale report, §3 categories, §4 exe evidence, §5 per file, §6 what must change, §7 open | §4.1–§4.7 |
| `audit/READER-AUDIT.md` (2026-11-07) — §0 risk table, §1 RdmMesh, §2 PropDescriptor, §3 PropModels, §4 terrain materials, §5 TintAtlas, §6 quality/ambient, §7 clean, §8 repro, §9 not covered | §5.0–§5.9 |
| `audit/VIEWER-VS-PREVIEW-AUDIT.md` (2026-11-08) — Sources, Summary, §1–§10, Prioritized discrepancies | §6.0–§6.11 |
| `audit/INVENTED-AUDIT.md` (2026-11-03/07) — §0 evidence base, top three, already gone, P0-1..P0-9, P1-1..P1-12, P2-1..P2-4 | §7.0–§7.4 |
| `audit/HARDCODE-AUDIT-2026-11-07.md` — Fixed, Verified legitimate, Not established, Verification | §8.1 |
| `archive/HARDCODE-SWEEP.md` (2026-11-07) — §1–§7 | §8.2 |
| `audit/HARDCODE-CORE.md` (2026-11-07) — §1–§4 | §8.3 |
| `audit/HARDCODE-FORMATS.md` (2026-11-07) — §1, §2.1–§2.10, §3–§7 | §8.4 |
| `audit/HARDCODE-SEQUENCE.md` (2026-11-07) — Verification, Fixed, Kept (4 groups), Not changed, Behaviour changes | §8.5 |
| `audit/HARDCODE-VIEWER-REST.md` (2026-11-07) — §1–§6 | §8.6 |
| `audit/PROJECT-AUDIT-CORE.md` (2026-11-07) — §0–§5 | §9.1 |
| `audit/PROJECT-AUDIT-SEQUENCE.md` (2026-11-07) — §0 (incl. boot order), §1.1–§1.4, §2, §3 | §9.2 |
| `audit/DEBUGGER-AUDIT.md` (2026-11-06/07) — §0–§6 | §10 |
| `audit/HARDCODE-AUDIT.md`, `audit/HARDCODE-AUDIT-TABLES.md`, `audit/PREDEFINED-VALUES.md` (generated) | §11 (summary + link) |
| `archive/testings/VIEWER-SUPPORT.md` (2026-11-07) — baseline, matrix, implemented, missing, NOT FOUND, build | §12 |

---

## 1. Current list — typed fallbacks (`x ?? <number>`), 2026-11-24

### 1.0 Rule and counts

Every `x ?? <number>` in `src/` was listed: when the data does not arrive, the code uses its own number.
**7 typed values** must be removed (NOT FOUND + neutral, or read the real field); **166 neutral identities**
(0/1/-1) are allowed only if the gap is logged. Fixed before the list: the 19 in `Passes/WaterPass.cs` (`cbOceanFFT`).
Verdict letters: (a) not content, (b) absence already reported (line cited), (c) shipped default now a named
constant, (d) report added. Line numbers are those of the original scan; several files shifted since. Rows marked
NOTE keep the neutral value although the shipped annotation default differs.

### 1.1 Typed values (remove) — with 2026-11-27 re-grep

| file:line (2026-11-24) | value | verdict 2026-11-24 | re-grep 2026-11-27 (read-only) |
|---|---|---|---|
| `src/IslandEditor.Viewer/Passes/WaterPass.cs:804` | 16 (`_fft?.TexelLengthX2 ?? 16f`) | handled (fixed) | **fixed**: now `?? 0f` at `WaterPass.cs:873` and `:522` |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:258` | 0.3 (`ShadowAlphaRef`) | handled (c) `prop_plant.fx:134-140` | **fixed (c)**: `ShippedShadowAlphaRefDefault = 0.3f` (`Dx12Viewer.Props.cs:29`, used at :287) |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:279` | 4 (`TerrainRepetition`) | handled (c) `prop_terrain.fx` default 4 | **fixed 2026-11-29**: named `ShippedTerrainRepetitionDefault = 4f` (`Dx12Viewer.Props.cs`, cited to `prop_terrain.fx:136-143`), used at the call site |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:132` | 2 (shader quality) | handled: viewer setting | unchanged |
| `src/IslandEditor.Viewer/Water/RiverMesh.cs:273` | 3 (`spline.RenderFlags ?? 3`) | (c) exe default, handled by coordinator | unchanged at `RiverMesh.cs:275`; also `Dx12Viewer.ShippedInlandWater.cs:368` (comment cites `FUN_140da6080` / `FUN_14105e000`); `InlandWaterConstants117.cs:85` uses a named `DefaultRenderFlags` |
| `src/IslandEditor.Viewer/Window/Win32Window.cs:38` | 100 (window X) | handled: viewer setting | unchanged |
| `src/IslandEditor.Viewer/Window/Win32Window.cs:39` | 100 (window Y) | handled: viewer setting | unchanged |

### 1.2 Neutral identities (keep only if logged) — 166 rows grouped by verdict

Full per-line code is in the source; here each row keeps its file:line and value. Decisions still open on
2026-11-24 (NOTE rows): decal `AlignOnWater` (shipped default 2, `prop_decal.fx:97-105`) and `DepthBias` (0.1,
`prop_decal.fx:108-114`) — **re-grep 2026-11-27: both now use `ShippedDecalAlignOnWaterDefault = 2f` /
`ShippedDecalDepthBiasDefault = 0.1f`** (`Dx12Viewer.Props.cs:32,35`, used at :266-267), so that decision was taken;
`.prp` `cAlphaRef` (annotation default 0.3, `prop_plant.fx:125-131`, not applied — RenderOmission "prop alpha
reference" count `PropDescriptor.MaterialsWithoutAlphaRef`); `model_water.fx` defaults (`cFlowNormalIntensity` 1.0,
`cWaterDistortion` 0.5, `cWaterDepthFade` 0.05, not applied — ModelWater/Flipbook not rendered). Other shipped
defaults named as constants: `ShippedDecalOpacityDefault` = 1 (`prop_decal.fx:66-72`), `ShippedGlossinessFactorDefault`
= 1 (`model_materials.fxh:89-95`), `ShippedNormalSkirtHeightDefault` = 0 (`prop_terrain.fx:101-107`); river
`RenderOrder` default 0 at `+0x24` (`FUN_140da6080`). UNDECIDED: river knot `Width ?? 0f` with no report
(`InlandWaterVertex117.cs:140`, `RiverSpline.cs:83-84`, unchanged 2026-11-27). Report lines the verdicts cite:
`Program.Viewer.cs:322` ("NOT FOUND  terrain geometry"), `Program.Viewer.cs:589`, `Program.Viewer.cs:305`,
`AmbientSettings.cs:439`, `SkyAtmosphere.Report.cs:41` / `:58`, `TerrainBuilder.Ambient.cs:131`, `:137`,
`TerrainBuilder.Ambient.cs:195-198` (RO-AMBIENT-FIELD), `TerrainBuilder.HeightSources.cs:96-99`
(`GameEngineConstants.NeutralConstants`), `TerrainBuilder.HeightSources.cs:152` (height bump),
`Dx12Viewer.Waterfalls.cs:69` (MovieFPS reader default -1), `Dx12Viewer.WaterfallVolumeLines.cs:200`,
`InlandWaterConstants117.cs:109-114` (`UnrecoveredFields`), `GameProfiles.Anno117.cs:138-145` (Anno 117 profile rows,
see `docs/anno117/`). Codes added by this pass: RO-WATER-FFT `water.fft.117.patch`, RO-PROP `prop.decal.defaults`,
RO-TERRAIN `terrain.grit`, RO-WATER `water.waterfall.emitter`, "placement transform" (`ObjectConfig.AbsentTransformNodes`,
`PropModels.PlacementReport.cs`).

| verdict (2026-11-24) | n | rows (`file:line` (value)) |
|---|---:|---|
| (a) not content: count of a decoded mask | 1 | `src/IslandEditor.Core/Data/ActiveMapGridMaskCodec.cs:36` (0) |
| (b) profile states the value (GameProfiles.Anno117.cs:138-145); `??` only unwraps the nullable for RenderProvenance.DeclareGame | 4 | `src/IslandEditor.Core/Games/GameProfiles.Anno117.cs:209` (0), `src/IslandEditor.Core/Games/GameProfiles.Anno117.cs:212` (0), `src/IslandEditor.Core/Games/GameProfiles.Anno117.cs:213` (0), `src/IslandEditor.Core/Games/GameProfiles.Anno117.cs:214` (0) |
| (a) not content: byte count | 1 | `src/IslandEditor.Formats/Savegame/SavegameContainer.cs:135` (0) |
| (a) not content: audit/corpus tool | 1 | `src/IslandEditor.Sequence/IslandCorpus.cs:78` (0) |
| (a) not content: audit tool | 23 | `src/IslandEditor.Sequence/IslandGeometryAudit.cs:193` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:194` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:195` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:198` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:199` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:371` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:373` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:375` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:376` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:377` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:378` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:379` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:380` (0), `src/IslandEditor.Sequence/IslandGeometryAudit.cs:381` (0), `src/IslandEditor.Sequence/IslandWaterAudit.cs:162` (0), `src/IslandEditor.Sequence/IslandWaterAudit.cs:163` (0), `src/IslandEditor.Sequence/IslandWaterAudit.cs:164` (0), `src/IslandEditor.Sequence/IslandWaterAudit.cs:165` (0), `src/IslandEditor.Viewer/App/CfgAudit.cs:120` (0), `src/IslandEditor.Viewer/App/CfgAudit.cs:121` (0), `src/IslandEditor.Viewer/App/CfgAudit.cs:122` (0), `src/IslandEditor.Viewer/App/CfgAudit.cs:123` (0), `src/IslandEditor.Viewer/App/CfgAudit.cs:125` (0) |
| (a) not content: audit report text | 1 | `src/IslandEditor.Sequence/IslandScaleAudit.Report.cs:200` (1) |
| (b) absent rd3d header fields printed by the reader cross-check (Program.Viewer.cs:589 "NOT FOUND in the document by both readers") | 1 | `src/IslandEditor.Sequence/IslandSceneLoader.cs:52` (0) |
| (a) not content: capture counter | 1 | `src/IslandEditor.Sequence/SceneCapture.cs:81` (0) |
| (a) not content: byte/text lengths of a decoded field | 2 | `src/IslandEditor.Sequence/WaterfallEffect.cs:474` (0), `src/IslandEditor.Sequence/WaterfallEffect.cs:678` (0) |
| (a) not content: user Engine.ini display gamma (viewer setting) | 1 | `src/IslandEditor.Viewer/App/Program.Viewer.cs:82` (1.0) |
| (a) not content: byte lengths for a report | 2 | `src/IslandEditor.Viewer/Assets/LowPolyData.cs:204` (0), `src/IslandEditor.Viewer/Assets/LowPolyData.cs:205` (0) |
| (b) AmbientSettings.cs:439 "<AmbientLightFactor> absent -> the neutral identity 1" | 1 | `src/IslandEditor.Viewer/Environment/AmbientSettings.cs:171` (1) |
| (a) not content: adapter index (device choice) | 1 | `src/IslandEditor.Viewer/Environment/EngineAdapter.cs:16` (0) |
| (d) added Log.Omission RO-WATER-FFT water.fft.117.patch (OceanFftConstants.From117) | 1 | `src/IslandEditor.Viewer/Environment/OceanFftConstants.cs:221` (1) |
| (b) only reached when OffshoreWave* present path; absence now reported by water.fft.117.patch | 1 | `src/IslandEditor.Viewer/Environment/OceanFftConstants.cs:238` (0) |
| (b) SkyAtmosphere.Report.cs:41 prints <Rain>/<Snow> "absent", :58 RenderOmission atmosphere weather terms | 1 | `src/IslandEditor.Viewer/Environment/SkyAtmosphere.Loading.cs:146` (0) |
| (b) SkyAtmosphere.Report.cs:41 prints <SlopeScatteringFactor> "absent" | 1 | `src/IslandEditor.Viewer/Environment/SkyAtmosphere.Loading.cs:150` (1) |
| (b) WaterSettings.cs ViewDepth check `ambient.ViewDepth is null or <= 0f` reports it | 1 | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:53` (0) |
| (b) WaterSettings.cs Log.Omission RO-WATER water.absorption | 2 | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:71` (0), `src/IslandEditor.Viewer/Environment/WaterSettings.cs:72` (0) |
| (b) `_fft` is null only when OceanFftConstants.From returns null after its NF-WATER-FFT NotFound line | 19 | `src/IslandEditor.Viewer/Passes/WaterPass.cs:291` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:294` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:801` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:802` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:803` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:805` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:806` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:809` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:810` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:811` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:812` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:813` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:814` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:815` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:817` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:818` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:819` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:821` (0), `src/IslandEditor.Viewer/Passes/WaterPass.cs:822` (0) |
| (b) WaterSettings.cs Log.Omission RO-WATER water.caustics | 1 | `src/IslandEditor.Viewer/Passes/WaterPass.cs:339` (0) |
| (a) not content: quality tier index / instance-node sentinel | 2 | `src/IslandEditor.Viewer/Rendering/Clusters/Dx12Viewer.Clusters.cs:122` (0), `src/IslandEditor.Viewer/Rendering/Clusters/Dx12Viewer.Clusters.cs:318` (-1) |
| (a) not content: counter / screenshot clock (viewer setting) | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Frame.cs:272` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Frame.cs:1072` (0.0) |
| (a) not content: counter | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:202` (0), `src/IslandEditor.Viewer/PropModels.CfgLoad.cs:203` (0) |
| (c) ShippedDecalOpacityDefault = 1 (prop_decal.fx:66-72 default 1.0) | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:238` (1) |
| (d) added Log.Omission RO-PROP prop.decal.defaults (count); NOTE shipped default is 2 (prop_decal.fx:97-105), neutral 0 kept - decision open | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:239` (0) |
| (d) added Log.Omission RO-PROP prop.decal.defaults (count); NOTE shipped default is 0.1 (prop_decal.fx:108-114), neutral 0 kept - decision open | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:240` (0) |
| (c) ShippedGlossinessFactorDefault = 1 (model_materials.fxh:89-95 default 1.0) | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:346` (1) |
| (a) not content: quality tier index | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:620` (0) |
| (b) `_terrain` null only without a terrain build ("NOT FOUND  terrain geometry", Program.Viewer.cs:322); fields themselves reported in TerrainBuilder.Ambient.cs/HeightSources.cs | 6 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1000` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1004` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1005` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1006` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1292` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1293` (0) |
| (b) `_terrain` null only without a terrain build (Program.Viewer.cs:322); ambient fields reported in TerrainBuilder.Ambient.cs (RO-AMBIENT-FIELD line, NOT FOUND <SunAO>.., <InvertCloudShadows>) | 8 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:278` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:592` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:593` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:621` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:622` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:623` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:690` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:735` (0) |
| (a) not content: tier sentinel | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedTerrainBakeLive.cs:66` (-1) |
| (b) profile constants; absent ones printed by GameEngineConstants.NeutralConstants (TerrainBuilder.HeightSources.cs:96-99) and the bump RenderOmission | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedTerrainDraw.cs:120` (0) |
| (b) page layout absent only without a terrain build (Program.Viewer.cs:322) | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:33` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:34` (0) |
| (a) not content: view-distance tier sentinel | 4 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:231` (-1), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:260` (-1), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:269` (-1), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:1322` (-1) |
| (d) added Log.Omission RO-TERRAIN terrain.grit when the material set has no grit layer | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:844` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:845` (0) |
| (b) Dx12Viewer.Terrain.cs "NOT FOUND  terrain bake pool ... factor" line | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs:1323` (0) |
| (b) TerrainBuilder.Ambient.cs: "NOT FOUND  ambient time of day" (lerp) / EnvironmentRotation declared via RenderProvenance only when present; `_terrain` null = Program.Viewer.cs:322 | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Textures.cs:37` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Textures.cs:43` (0) |
| (b) `_terrain` null only without a terrain build (Program.Viewer.cs:322) | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs:581` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs:582` (0) |
| (b) Dx12Viewer.Waterfalls.cs:69 reader default -1 for absent MovieFPS takes the movie-speed branch; 0 only for a null material | 1 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Waterfalls.cs:284` (0) |
| (b) Dx12Viewer.WaterfallVolumeLines.cs:200 prints LineLength/LineTiling "NOT FOUND" | 2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.WaterfallVolumeLines.cs:452` (0), `src/IslandEditor.Viewer/Rendering/Dx12Viewer.WaterfallVolumeLines.cs:453` (0) |
| (b) TerrainBuilder.Ambient.cs:195-198 RenderOmission post/lighting ambient field(s) (RO-AMBIENT-FIELD) | 5 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:73` (1), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:74` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:75` (1), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:76` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:78` (0) |
| (b) TerrainBuilder.Ambient.cs:137 NOT FOUND <SunAO>/<AOIntensity>/<SpecOcclusionIntensity> | 3 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:108` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:109` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:110` (0) |
| (b) TerrainBuilder.Ambient.cs:131 NOT FOUND <InvertCloudShadows> / RenderOmission cloud shadows | 1 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Ambient.cs:114` (0) |
| (a) not content: quality tier index (reported by Program.Viewer.cs:305 when no tier) | 1 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.Header.cs:86` (0) |
| (b) TerrainBuilder.HeightSources.cs:152 RenderOmission terrain height bump | 1 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.HeightSources.cs:125` (0) |
| (b) profile constants; absent ones printed by GameEngineConstants.NeutralConstants (TerrainBuilder.HeightSources.cs:96-99) | 4 | `src/IslandEditor.Viewer/Terrain/TerrainBuilder.HeightSources.cs:129` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.HeightSources.cs:130` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.HeightSources.cs:131` (0), `src/IslandEditor.Viewer/Terrain/TerrainBuilder.HeightSources.cs:149` (0) |
| (a) not content: array dimensions of a derived grid | 2 | `src/IslandEditor.Viewer/Terrain/TintAtlas.cs:547` (0), `src/IslandEditor.Viewer/Terrain/TintAtlas.cs:548` (0) |
| (b) 117 inland fields; UnrecoveredFields list (InlandWaterConstants117.cs:109-114) printed as omissions | 1 | `src/IslandEditor.Viewer/Water/InlandWaterConstants117.cs:119` (0) |
| UNDECIDED: knot Width absent -> 0, no report found | 3 | `src/IslandEditor.Viewer/Water/InlandWaterVertex117.cs:140` (0), `src/IslandEditor.Viewer/Water/RiverSpline.cs:83` (0), `src/IslandEditor.Viewer/Water/RiverSpline.cs:84` (0) |
| (c) exe default, handled by coordinator (FUN_140da6080 RenderOrder default 0, +0x24) | 1 | `src/IslandEditor.Viewer/Water/RiverFlowMap.cs:348` (0) |
| (d) added Log.Omission RO-WATER water.waterfall.emitter (counts per scene) | 3 | `src/IslandEditor.Viewer/Water/WaterfallScene.cs:252` (1), `src/IslandEditor.Viewer/Water/WaterfallScene.cs:254` (1), `src/IslandEditor.Viewer/Water/WaterfallScene.cs:255` (1) |
| (b) absent material -> not additive; the waterfall material NOT FOUND is reported by the effect loader (not verified per field) | 1 | `src/IslandEditor.Viewer/Water/WaterfallScene.cs:263` (0) |
| (a) not content: UI | 1 | `src/IslandEditor.Viewer/Window/SettingsPanel.cs:213` (-1) |
| (d) added RenderOmission "placement transform" count (ObjectConfig.AbsentTransformNodes, PropModels.PlacementReport.cs) | 15 | `src/IslandEditor.Viewer/ObjectConfig.cs:387` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:394` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:396` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:397` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:398` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:399` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:400` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:576` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:577` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:578` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:589` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:591` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:592` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:593` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:594` (1) |
| (b) ModelWater/Flipbook not rendered; ObjectConfig.cs RenderOmission model-water material (per config). NOTE shipped model_water.fx defaults differ (cFlowNormalIntensity 1.0, cWaterDistortion 0.5, cWaterDepthFade 0.05) - not applied | 11 | `src/IslandEditor.Viewer/ObjectConfig.cs:672` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:673` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:674` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:675` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:676` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:677` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:680` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:681` (1), `src/IslandEditor.Viewer/ObjectConfig.cs:682` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:683` (0), `src/IslandEditor.Viewer/ObjectConfig.cs:684` (1) |
| (a) not content: loop bound of an authored list (absent = no colours) | 1 | `src/IslandEditor.Viewer/PropDescriptor.cs:163` (0) |
| (d) added RenderOmission "prop alpha reference" count (PropDescriptor.MaterialsWithoutAlphaRef); NOTE annotation default 0.3 (prop_plant.fx:125-131) not applied - decision open | 1 | `src/IslandEditor.Viewer/PropDescriptor.cs:235` (0) |
| (c) ShippedNormalSkirtHeightDefault = 0 (prop_terrain.fx:101-107 default 0.0) | 1 | `src/IslandEditor.Viewer/PropDescriptor.cs:253` (0) |

---

## 2. Current — tools and build configuration, 2026-11-07 (tooling note 2026-11-24) (`audit/PROJECT-AUDIT-TOOLS.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Companion document: `docs\anno1800\audit\INVENTED-AUDIT.md` covers `src\IslandEditor.Viewe… |  | open | `src\IslandEditor.Viewer` |
| **0. Verdict summary** | | | |
| **`tools\projects\` + `tools\projects\`** — Both exist and produce `docs/anno1800/audit/HARDCODE-AUDIT.md`, `docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md` and `docs/anno1800/audit/PREDEFINED-VALUES.md`. N… |  | open |  |
| `tools\annore\*` (PyGhidra layer) — Sound method, several absolute user paths, one cache bug that silently defeats `--raw`. |  | open |  |
| `tools\annore\apply_types.py` — Absolute paths; struct fields cite a "supplied field map", not an address or a file. |  | open |  |
| `tools\projects\ShaderAudit` — Clean on the parsing side; one hardcoded game path, one silent fallback, swallowed decode failures. |  | open |  |
| `tools\projects\DdsAudit` — **Two DXGI format labels are wrong — one of them names a format that does not exist.** |  | open |  |
| `tools\projects\`, `tools\projects\` — Silent `maindata` fallback; hardcoded shipped-path prefixes. |  | open |  |
| `tools\FileDbDiff` — Three absolute Steam paths with no env override; a hardcoded archive count. |  | open |  |
| `docs\anno1800\reference\testings\VisualTest.ps1` — **Repeats a failure AGENTS.md records verbatim: a hand-written PNG decoder.** Its PASS/FAIL gate is three invented thresholds. |  | gone — `VisualTest.ps1` not in the tree (git ls-files, re-grep 2026-11-27; was open) |  |
| `*.csproj` / build config — No absolute paths in any csproj. No `Directory.Build.props`, no `.editorconfig`, no `global.json`, no CI, no build wrapper. Two csproj files carry a dead condit… |  | open |  |
| **1. The hardcode audits** | | | |
| There is **no CI and no build step** that runs either tool, and no `.github`/`*.yml` workf… | VisualTest.ps1:15, VisualTest.ps1:172, VisualTest.ps1:184, file_db_diff.py:703, live_read.py:90-91 | open | `third_party\`; `data\script\` |
| **2. Build configuration** | | | |
| **2.1 Absolute paths in csproj — none** | | | |
| `src\IslandEditor.Formats\IslandEditor.Formats.csproj` — `third_party\AnnoMods.BBDom.dll`… |  | open | `$(MSBuildThisFileDirectory)..\..\third_party\`; `MSBuildThisFileDirectory`; `src\IslandEditor.Sequence\`; `src\IslandEditor.Viewer\`; `..\..\third_party\*.dll`; `dxcompiler.dll`; `dxil.dll`; `CopyToOutputDirectory` |
| **2.2 Missing configuration files** | | | |
| `Directory.Build.props` — absent |  | open | `LangVersion`; `Nullable`; `AllowUnsafeBlocks`; `Platforms` |
| `Directory.Build.targets` — absent |  | open |  |
| `.editorconfig` — absent |  | open | `Nullable` |
| `global.json` — absent | tools\projects\DdsAudit\obj\project.assets.json:64 | open | `TargetFramework`; `net10.0`; `11.0.100-rc.3.26522.148` |
| `NuGet.config` — absent |  | open | `%APPDATA%\NuGet\NuGet.Config` |
| CI — absent | docs\anno1800\process\BUILD.md:20 | open |  |
| **2.3 Per-project drift** | | | |
| `src\IslandEditor.Core\IslandEditor.Core.csproj:7` and… |  | open | `src\IslandEditor.Formats\IslandEditor.Formats.csproj:7`; `<Nullable>annotations</Nullable>` |
| `src\IslandEditor.Core\IslandEditor.Core.csproj:17` — `<ItemGroup>` with no children;… |  | open | `tools\projects\\ShaderAudit.csproj:12-16`; `tools\projects\\SoundAudit.csproj:12-16` |
| two `ProjectReference` entries, the first pointing at `..\..\IslandEditor.Formats\…` (a pa… |  | open | `src\`; `..\..\src\IslandEditor.Formats\…`; `Condition="Exists(...)"`; `ItemGroup`; `IslandEditor.Formats`; `DdsAudit.csproj:13`; `RdaConsole.csproj:13-14` |
| `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:44` — `<PackageReference Include="StbI… |  | open | 2.30 |
| **3. `tools\annore\` — the Ghidra/PyGhidra layer** | | | |
| The method here is the strongest in the repo: `ghidra_session.py:19-25` states and relies… | ghidra_session.py:19-25, ghidra_session.py:299-301, ghidra_cli.py:288 | open |  |
| **3.1 Hardcoded absolute user paths** | | | |
| — **Fix:** derive it, as `ghidra.ps1:61-62` already does correctly:… | ghidra.ps1:61-62, tools\annore\ghidra_session.py:48 | open |  |
| **`tools\annore\apply_types.py:44-45`** | tools\annore\apply_types.py:44-45 | open |  |
| — two absolute paths, **and unlike `ghidra_session.py` there is no environment override at… | apply_types.py:49 | open | `GHIDRA_INSTALL_DIR` |
| — **Fix:** `import ghidra_session` and use `gs.install_dir()` / `gs.project_root()`, and o… |  | open | `GHIDRA_INSTALL_DIR` |
| **`tools\annore\parse_fileio.py:299`** | tools\annore\parse_fileio.py:299 | open |  |
| If the trace recorded a different casing or a different install root, `rel` becomes the wh… | tools\annore\parse_fileio.py:53 | open | `os.path.getsize`; `os.path.commonpath` |
| **`tools\annore\ghidra.ps1:63`** | tools\annore\ghidra.ps1:63 | open |  |
| correctly overridable by `ANNO_PROJECT_ROOT` / `--root`, and `ghidra.ps1:61-62` derives th… | ghidra.ps1:61-62 | open | `$PSScriptRoot` |
| **3.2 `--raw` is silently ignored on a cache hit** | | | |
| **`tools\annore\ghidra_session.py:323-327`** | tools\annore\ghidra_session.py:323-327 | fixed 2026-11-29 — the cache key is `(entry, eliminate_unreachable)`, so `--raw` no longer returns the default entry's result; `timeout` is still not part of the key |  |
| The cache key is the entry point alone. It does not include `eliminate_unreachable` or `ti… | ghidra_cli.py:95-97 | open | `timeout`; `use_cache`; `True` |
| same session returns the **first** result and reports it as if `--raw` had been applied. T… |  | open | `.text1`; `use_cache=False` |
| **3.3 Silent output swallowing in the headless fallback** | | | |
| **`tools\annore\ghidra.ps1:169-176`** | tools\annore\ghidra.ps1:169-176 | open |  |
| Every line that is not prefixed `AnnoTool.java>` and does not contain `ERROR`/`Exception`… |  | open | `$script:ToolExit`; `$LASTEXITCODE`; `analyzeHeadless` |
| **3.4 Documentation / code divergence** | | | |
| **`tools\annore\ghidra.ps1:79`** — default project is `'ghproj_anim'`; `ghidra_session.py:… | tools\annore\ghidra.ps1:79, ghidra_session.py:49, AGENTS.md:75, AGENTS.md:76, ghidra_session.py:53 | open | `"ghproj_anim"`; `ghproj`; `ghproj_anim` |
| **`tools\annore\ghidra_session.py:111`** — `if n.lower() == "anno1800": return n` — hardco… | tools\annore\ghidra_session.py:111 | open | `find_project_name`; `.gpr` |
| **`tools\annore\ghidra_cli.py:318`** — the corpus header is written as… | tools\annore\ghidra_cli.py:318, AGENTS.md:94, ghidra_cli.py:625, tools\annore\ghidra_cli.py:598 | open | `Session.hex`; `corpus`; `named.c`; `all.c` |
| `range_*.c`). `grep --file renderer` therefore always reports "no corpus files". — **Fix:*… | tools\annore\ghidra_cli.py:700-705 | open | `--functions`; `--headers`; `continue`; `--limit` |
| **3.5 `apply_types.py` — field provenance is a "map", not an address** | | | |
| **`tools\annore\apply_types.py:129-144, 156-168, 178-186, 192-208`** — every field comment… | tools\annore\apply_types.py:129-144, AGENTS.md:108-111, apply_types.py:22-28, AGENTS.md:31 | open | `file:line`; `"map"`; `:367-374`; `FUN_141c3f7b0`; `CEngineSettings`; `unknown_XX` |
| **`tools\annore\apply_types.py:378`** — calls… | tools\annore\apply_types.py:378 | kept | `:25`; 0x141dab7f0; FUN_141dab7f0 |
| **`tools\annore\apply_types.py:375`** — `--apply-3f7b0` is a real flag but is absent from… | tools\annore\apply_types.py:375, tools\annore\apply_types.py:321 | kept | `proj.close()`; `except`; `:382`; `:336`; `:384`; `Exception` |
| (e.g. `KeyboardInterrupt`) leaves the project open. — **Fix:** `try/finally`. |  | open |  |
| **3.6 `atmosphere_eval.py` — a clamp that is not in the stated contract** | | | |
| **`tools\annore\atmosphere_eval.py:1-5`** cites `0x141fc95f0`, `0x141fc97e0` and `0x141c6e… | tools\annore\atmosphere_eval.py:1-5 | open | `0x141c6e610`; `0x14` |
| **`tools\annore\atmosphere_eval.py:69-72`** — `var(name)` is… | tools\annore\atmosphere_eval.py:69-72 | open | `parse_graph` |
| **`tools\annore\atmosphere_eval.py:64-66`** — `sys.argv[1]`, `[2]` and… | tools\annore\atmosphere_eval.py:64-66 | open | `re.search(...).group(1)`; `<Time>`; `argparse` |
| **`tools\annore\atmosphere_eval.py:94-97`** — for `AmbientGraph` / `DiffuseGraph` / `SunCo… | tools\annore\atmosphere_eval.py:94-97 | open | `SunColorGraph` |
| it prints both `eval_scalar` and `eval_float4` without saying which one the engine's ambie… |  | open |  |
| **3.7 `live_read.py` — the best-cited file, two invented thresholds** | | | |
| **`tools/annore/live_read.py:7-41`** — every address constant at `:65-88` has an evidence… | tools/annore/live_read.py:7-41 | open | `FUN_141e678a0`; `DAT_1462bc5e8`; `FUN_141d37919`; `0x390`; `DAT_1462bc5f8`; `FUN_141c719f0`; `:1-5`; `OpenProcess`; `ReadProcessMemory`; `VirtualQueryEx`; `EnumProcessModules`; `tools\`; DAT_1462bc7d0 |
| **`tools/annore/live_read.py:90-91`** | tools/annore/live_read.py:90-91 | open |  |
| ANCHOR_AMPLITUDE = 0.25 # 18 shipped ambient docs use 0.25 / 12.0… |  | open | `load_ambient_docs()` |
| **`tools/annore/live_read.py:245-246, 258, 266-267, 273`** — identification tolerances… | tools/annore/live_read.py:245-246 | open | `5e-4`; `2e-4`; `1e-4`; `1e-3`; `0.02`; `:249-256` |
| When `identify_doc` fails it correctly returns `None` and prints `no shipped match` (`:565… |  | open | `:565`; `2e-4`; 3000 |
| **`tools/annore/live_read.py:42-44, 102`** — the 2 GB scan budget and `DEFAULT_SCAN_BYTES… | tools/annore/live_read.py:42-44 | open |  |
| **`tools/annore/parse_fileio.py:59-61`** — `convert()` reuses any existing non-empty `.csv… | tools/annore/parse_fileio.py:59-61 | open | `.csv` |
| without checking it was produced from the same `.etl` (no mtime, no size, no hash). Re-run… | tools/annore/parse_fileio.py:88, tools\annore\parse_fileio.py:216, tools\annore\query_demo.py:14 | fixed | `cols[9]`; `cols[16]`; `cols[-8]`; `cols[-6]`; `cols[-3]`; `tracerpt`; 4096 |
| **4. `tools\projects\ShaderAudit`** | | | |
| Good: `Disassembler.cs:6-9` states the policy ("nothing is reimplemented here, because the… | Disassembler.cs:6-9, Disassembler.cs:67-86, EffectFile.cs:18-23, tools\projects\ShaderAudit\Program.cs:31-36 | open | `fxc.exe`; `dxc.exe`; `PATH`; `EffectFile/Shaders/None`; `EffectFile/GlobalDefines` |
| `DdsAudit\Program.cs:53-57`, `SoundAudit\Program.cs:26-29` and `RdaConsole\Program.cs:72-7… | DdsAudit\Program.cs:53-57, SoundAudit\Program.cs:26-29, RdaConsole\Program.cs:72-76, tools\projects\ShaderAudit\Program.cs:83 | open |  |
| **`tools\projects\ShaderAudit\Program.cs:94-98`** | tools\projects\ShaderAudit\Program.cs:94-98 | open |  |
| (`:104`). A file that fails for a *decoder* reason and one that fails because it is not an… | DdsAudit\Program.cs:95 | open | `.fxo` |
| **`tools\projects\ShaderAudit\EffectFile.cs:101-102`** | tools\projects\ShaderAudit\EffectFile.cs:101-102 | open |  |
| — when `ByteCodeSize` is present it is stored but **never compared** to `bytes.Length`, so… | Program.cs:138 | open | `ByteCode`; `SourceHash`; 0000000000000000 |
| **5. `tools\projects\DdsAudit`** | | | |
| **`tools\projects\DdsAudit\Program.cs:143-148`** | tools\projects\DdsAudit\Program.cs:143-148 | open |  |
| **`tools\projects\DdsAudit\Program.cs:204`** — `DdsHeader(string Format, int Width, int Height, int… | tools\projects\DdsAudit\Program.cs:204 | open |  |
| **6. `tools\projects\`, `tools\projects\`, `tools\FileDbDiff`** | | | |
| **`tools\projects\SoundAudit\Program.cs:26-29`** — the same silent `maindata = gameFolder` fallback… | tools\projects\SoundAudit\Program.cs:26-29 | open |  |
| **`tools\projects\RdaConsole\Program.cs:72-76`** — same silent `maindata` fallback. | tools\projects\RdaConsole\Program.cs:72-76 | open |  |
| **`tools\projects\RdaConsole\Program.cs:92`** | tools\projects\RdaConsole\Program.cs:92 | open |  |
| only as an optional salt input to `GameFileChecksum.Verify` and degrades to `null` when ab… | tools\projects\RdaConsole\Program.cs:168 | open | `data<N>` |
| — **Fix:** one shared helper that tries `ANNO1800_DIR`, then the two standard Steam roots,… | file_db_diff.py:717-728 | open |  |
| `min(args.data_archives, len(result.archives))`. `result.archives` already knows the real… | tools\FileDbDiff\file_db_diff.py:705 | open | `merged_data`; `:746`; `None`; `data*` |
| `--subtree` default `"data/config/engine/ambientsettings/local"` — a hardcoded shipped pat… | tools\FileDbDiff\README.md:45-56 | open | `tools\`; 1,048,916; 441,372; 606,849; 70,852 |
| **7. `docs\anno1800\reference\testings\VisualTest.ps1` — the visual gate** | | | |
| **7.1 A hand-written PNG decoder — the failure AGENTS.md records verbatim** | | | |
| **`docs\anno1800\reference\testings\VisualTest.ps1:45-121`** — `Read-Png` is a from-scratc… | docs\anno1800\reference\testings\VisualTest.ps1:45-121, AGENTS.md:120 | open | `IDAT`; `ZLibStream`; `StbImageSharp` |
| (`src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:44`). The test harness therefore deco… |  | open | `:180-182`; `$decodeError` |
| **7.2 The PASS/FAIL thresholds are invented** | | | |
| `:172` — `$sizeOk = $bytes -gt 20480` (20 KB) |  | open |  |
| `:184` — `$coverageOk = $coverage.Fraction -gt 0.01` (1 % of pixels) |  | open |  |
| **7.3 Hardcoded island names and game folder** | | | |
| — three island names typed in. They are a test *fixture*, and `-Islands` overrides them, s… | docs\anno1800\island\ISLAND-PAGES.md:8, docs\anno1800\process\BUILD.md:40, docs\anno1800\reference\testings\VisualTest.ps1:12 | open |  |
| **7.4 Viewer output is filtered before it is recorded** | | | |
| **`docs\anno1800\reference\testings\VisualTest.ps1:160-161`** | docs\anno1800\reference\testings\VisualTest.ps1:160-161 | open |  |
| first. That is reasonable housekeeping for a chatty library, but the filter is a `-notmatc… |  | open | `-notmatch` |
| **8. Cross-cutting: hardcoded game paths** | | | |
| `tools\annore\ghidra_session.py:47` — `C:\Users\vadim\…\tools\ghidra_12.2_PUBLIC` | tools\annore\ghidra_session.py:47 | open | `__file__` |
| `tools\annore\ghidra_session.py:48` — `C:\Users\vadim\AppData\Local\Temp\opencode\annore` | tools\annore\ghidra_session.py:48 | open | `tempfile.gettempdir()` |
| `tools\annore\apply_types.py:44` — same Ghidra path | tools\annore\apply_types.py:44 | open | `ghidra_session.install_dir()` |
| `tools\annore\apply_types.py:45` — `…\ghproj_renderers` | tools\annore\apply_types.py:45 | open | `ghidra_session.project_root()` |
| `tools\annore\parse_fileio.py:53` — `steamapps\common\anno 1800` | tools\annore\parse_fileio.py:53 | open | `--install` |
| `tools\annore\parse_fileio.py:297` — `C:\Program Files (x86)\Steam\…\Anno 1800` | tools\annore\parse_fileio.py:297 | open | `--game-root` |
| `tools\FileDbDiff\format_audit.py:19` — `…\maindata\file.db` | tools\FileDbDiff\format_audit.py:19 | open | `--file` |
| `tools\FileDbDiff\filedb_layout_probe.py:27` — `…\maindata\file.db` | tools\FileDbDiff\filedb_layout_probe.py:27 | open | `--file` |
| `tools\FileDbDiff\filedb_path_lookup.py:38` — `…\maindata\file.db` | tools\FileDbDiff\filedb_path_lookup.py:38 | open | `--file` |
| `tools\FileDbDiff\file_db_diff.py:719-720` — two Steam roots | tools\FileDbDiff\file_db_diff.py:719-720 | open | `ANNO1800_DIR` |
| `docs\anno1800\reference\testings\VisualTest.ps1:12` — `…\Anno 1800` | docs\anno1800\reference\testings\VisualTest.ps1:12 | gone — `VisualTest.ps1` not in the tree (git ls-files, re-grep 2026-11-27; was open) | `-GameFolder` |
| `tools\projects\ShaderAudit\Program.cs:83` — `data/shaders/cache/` | tools\projects\ShaderAudit\Program.cs:83 | open | `--prefix` |
| `tools\projects\SoundAudit\Program.cs:135` — `data/sound/` | tools\projects\SoundAudit\Program.cs:135 | open | `--prefix` |
| `tools\FileDbDiff\file_db_diff.py:705` — `data/config/engine/ambientsettings/local` | tools\FileDbDiff\file_db_diff.py:705 | open | `--subtree` |
| `tools\annore\live_read.py:90-91` — `0.25` / `12.0` scan anchors | tools\annore\live_read.py:90-91 | open | `:216` |
| `tools\FileDbDiff\file_db_diff.py:703` — 34 archives | tools\FileDbDiff\file_db_diff.py:703 | open | `result.archives` |
| `docs\anno1800\reference\testings\VisualTest.ps1:15` — three island names | docs\anno1800\reference\testings\VisualTest.ps1:15 | gone — `VisualTest.ps1` not in the tree (git ls-files, re-grep 2026-11-27; was open) |  |
| `docs\anno1800\reference\testings\VisualTest.ps1:172, 184` — 20480 bytes / 1 % | docs\anno1800\reference\testings\VisualTest.ps1:172 | gone — `VisualTest.ps1` not in the tree (git ls-files, re-grep 2026-11-27; was open) |  |
| `tools\annore\atmosphere_eval.py:37-49` — end clamp | tools\annore\atmosphere_eval.py:37-49 | open | `0x141fc95f0` |
| **9. What is correct and should not be "fixed"** | | | |
| `tools\annore\ghidra_session.py:19-25` — the transient-project read-only guarantee is stat… | tools\annore\ghidra_session.py:19-25 | fixed | `:53`; `:116-117`; `symbolise`; `ghproj` |
| `tools\annore\ghidra_session.py:299-301` — implements AGENTS.md item 7 (unreachable-code… | tools\annore\ghidra_session.py:299-301, tools\annore\ghidra.ps1:61-62 | fixed | `Ghidra\`; `support\` |
| `tools\annore\live_read.py:1-41` — address constants with per-chain evidence; and the file… | tools\annore\live_read.py:1-41, AGENTS.md:40 | fixed |  |
| `tools\annore\parse_fileio.py:34-41` — an explicit "what the trace CAN and CANNOT show" se… | tools\annore\parse_fileio.py:34-41 | fixed | 172,089; 2,207 |

## 3. History — stand-in audit, 2026-11-07/08 (`audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **1. Method and coverage** | | | |
| every marker line in the viewer source (`RenderOmission`, `NOT FOUND`, `INFERRED`, `UNKNOWN`, `viewer rule`) — `python -I tools/viewer_standin_audit.py src/IslandEditor.Viewer <out>` |  | unknown | NOT FOUND/INFERRED/UNKNOWN — `standin-audit-2026-11-07/sites.tsv`; `Log.Codes` |
| every numeric literal (`.cs` **and** `.hlsl`) on a line with no citation within the 3 lines above — same script |  | unknown |  |
| each literal looked up in the shipped shader source (`data/shaders`, 89 `.fx` + 67 `.fxh`, extracted to `%TEMP%\opencode\gameshaders`) — `python -I tools/shader_literal_check.py` |  | fixed | `standin-audit-2026-11-07/literals.tsv` |
| the run-time codes over the population — `OMISSION-BASELINE-2026-11-07.json` |  | unknown |  |
| **2. Defects found by this audit (fixed in the working tree, builds in the scratch folder only)** | | | |
| every static sampler had `MaxLOD = 0` — 17 samplers in `Dx12Viewer.Pipelines.cs`, `PostChain.cs`, `ShadowPass.Gpu.cs`, `SkyPass.cs` | include/defines.fxh:236-243 | fixed | `DEFINESAMPLER`; `specMip`; `Terrain.hlsl`; `float.MaxValue` |
| textures created with the Vortice default `mipLevels = 0` (= full chain) and only level 0 written — 13 calls (`TintAtlas` upload, post/scene/bright targets, shadow map, terrain id/alpha/param textures, R32 height, overlay, decoder) |  | fixed | `ResourceDescription.Texture2D` |
| baked terrain read at level 0 with no filter — `Terrain.hlsl` baked branch | terrain.fxh:1060, defines.fxh:215, terrain_baking.fx:679-684 | open | NOT FOUND — `SAMPLETEXTURE2DARRAY_UPSCALED`; `desc+0x18`; `ENGINE-TERRAIN-BAKE-ARRAYS.md`; `psGenerateMip`; `SampleBias(anisoMirror)`; `cUpscaleMipBias` |
| height bump sampled at world positions, level 0, fixed intensity — `Terrain.hlsl` baked branch | terrain.fxh:900-916, terrain.fxh:150-153, constants.fxh:355 | fixed | `normalIntensity`; `cLinearMirrorSampler`; 1172; 1185 |
| **3. The run-time codes over all 301 islands** | | | |
| RO-ATMOSPHERE — 301 |  | unknown | `cScatteringFactor`; `cScatteringIntensity`; `Start`; `cDayNight`; `cTimeOfDay`; `cbScattering+0x60`; `state+0x7f0` |
| RO-BLOOM — 301 |  | unknown | `g_ColorInput` |
| RO-CUTOUT-VOLUME — 301 |  | unknown | `CUT_OUT_WATER/TERRAIN` |
| RO-PLACEMENT-SHADING — 301 |  | unknown | `Direction` |
| RO-PROP — 301 |  | open | UNKNOWN — `.rdm` |
| RO-TERRAIN-NORMALS — 301 |  | open | `csComputeNormalMap` |
| RO-WATER — 301 |  | unknown | `cUVScale`; `cUVOffset`; `cDisplacementScale` |
| RO-PROP-SET — 300 |  | unknown | `prop_sets.xml`; 0x141e03c50 |
| RO-PROP-TERRAIN-HEIGHT — 262 |  | unknown | `positionY_OS`; `data3.y` |
| RO-MATERIAL — 260 |  | unknown | `.prp`; `<ObjectFileName>`; `.rdm`; `Materials[0]` |
| NF-PROP-RESOURCE — 255 |  | unknown | `flower_earth_diff.psd` |
| RO-FLOWERS — 227 |  | unknown | `flowers_*.prp` |
| RO-ALPHAREF — 212 | model_materials.fxh:39 | unknown | `cAlphaRef` |
| RO-DIFFUSE-ENABLED — 187 |  | unknown | `<DIFFUSE_ENABLED>` |
| **4. Every stand-in, grouped by who must deliver the real value** | | | |

**4.A Reader gaps — the value is in the shipped file (checked in the real data); the reader does not read it** — engine facts kept verbatim (labels as the source)


- per-node height range: `rd3d.data` `Terrain/Levels/None/MinYArray` and `MaxYArray` (`width`, `height`, `map` of int16 world units, one per node), plus `HasMeshArray` · **MEASURED 2026-11-07** with `SequenceCore --dump-island` + `--doc-save`, level 0, 6 islands: `moderate_3rdparty06_01` 16,384 nodes, 16,166 non-zero, MinY −8..19 / MaxY −8..20 (the viewer's own vertex bounds are −8.002..19.839); `moderate_l_01` 147,456 / 147,027, −8..33 / −8..34; `colony01_l_04_river_01` 102,400 / 101,770, −8..37 / −8..39; `colony02_l_01` 102,400 / 100,854, −8..25 / −8..27; `moderate_dst_08` 4,096 / 4,096, −8..−1; `benchmark_island` (the fixture) has no arrays. 5 of 6 sampled, not the population · min/max of the viewer's own built vertices, binned per node · `Terrain/TerrainNodeSelection.cs` `BuildBounds`; feeds the LOD error term P and the node culling box
- Correction to `READER-NODE-TREE.md` §4.3: its "the shipped files contain no `MinYArray`/`MaxYArray`" came from
- one `rd3d.xml` export of `benchmark_island`; the shipped `rd3d.data` of the other five sampled islands
- **What the engine uses at run time (Ghidra, `ghproj_anim`, 2026-11-07):** the runtime node heights are
- name table entry [0x8f] at 0x1451f1188 -> pointer 0x1451e6660 = "TERRAIN_SET_NODE_DATA"
- 0x141c53648[0x8f] = 0x141c4bf6d                     dispatcher case: 4-byte RVA table, index 143
- 0x141c4bf6d                                         8 payload reads through queue vtable+0x50
- 0x141c4c130  mov edx,[rax]                          the node index (one of the seven values)
- 0x141c4c135  CALL 0x141c648c0                       handler (.pdata 1c648c0..1c6499b), its only caller
- 0x141c648c0  cmp edx,-1                             -1 = no node; else node array [rcx+0x178]
- 0x141c64983  CALL 0x141dd9c60                       only caller of the node writer
- 0x141dd9c60  node+0x28 = (short)(int)f[0]; node+0x2a = (short)round(f[1])   f = the payload's float block;
- 0x141c64988  mov rax,[rip+…]; 0x141c6498f mov byte [rax+0x1d8],1   gTerrainScene flag
- The jump table is **4-byte RVAs**, not 8-byte pointers: index `0x8f` is entry 143, and the RVA
- `0x1c4bf6d` occurs exactly once in the image (at the table). The name-table entry is a pointer to the
- string at `0x1451e6660`; `0x1451f1188` is the entry, not the string.
- poster of opcode 0x8f — none of the 28 `MOV EDX,0x8f` sites (`BA 8F 00 00 00`) calls queue slot `0x30`
- poster is read, it is **not established** whether the floats are the shipped `MinYArray`/`MaxYArray` or are
- 5 direct `call 0x141c36620` (`CMessageQueue::Begin`) sites in the whole image: **0** with `edx=0x8f`
- 50 code references to the command-stream root `0x1462d6d58` (`REX.W 8B` RIP-relative loads): **0**
- with `edx=0x8f` within 300 bytes.
- `ECX` / `R8D` / `R9D` immediate variants near a queue call (`FF /2 [reg+0x30]`, including the SIB
- form `FF 54 24 30`) or near `call 0x141c626a0`: **0**.
- No qword reference to the string `0x1451f1188` or to the name table `0x1451f0d10` (the entries are
- So the opcode is either staged on the stack and loaded into `edx` later, or the message is posted by a
- (`0x1447691d9`, `0x14478e642`, `0x144ac4de2`, `0x159479028`) fall inside a preceding instruction; none
- `MinYArray`/`MaxYArray` value was compared with the min/max of the same island's shipped
- `Terrain/CoarseHeightMap` over the node's texels (both from one `rd3d.data`, extracted from the game's
- archives with `SequenceCore --dump-island` + `--doc-save`; height decode = signed int16 × 1/256, the
- engine's `0x141dd8730` / `DAT_14550d480 = 0x3b800000`, as `CoarseHeightSampler` ports it). Script:
- `minycross.py` (session scratch). 372,736 nodes over 5 islands (`moderate_3rdparty06_01`, `moderate_dst_08`,
- `moderate_l_01`, `colony01_l_04_river_01`, `colony02_l_01`):
- `MinY` · truncate toward zero · 100.0 % (a handful +1 on `colony01_l_04_river_01`) · 100 %
- `MinY` · floor · 35–67 % · 100 %
- `MaxY` · round · 47–71 % · 100 %
- `MaxY` · **ceil** · **99.8–100 %** · 100 %
- The engine writes the same two rules at run time: `141dd9df6 CVTTSS2SI` (truncate) for `MinY`, and
- `141dd9e04 CALL 0x14499c1dc` for `MaxY`, which is **`ceilf`**, not a rounding: for |x| < 1 it returns
- −0.0 (negative) or `[0x14550d868]` = 1.0 (positive); otherwise it clears the fraction bits
- fraction (`14499c25a ADDSS`). `READER-NODE-TREE.md` calls it "round" — that is wrong.
- trunc(min)`, `MaxY = ceil(max)`, world units). Still open: whether the `0x8f` payload floats at run time
- render loop, `AGENTS.md`).**
- end · `0x141dd9c60` stores node mesh + MinY/MaxY; only caller `0x141c648c0`; only caller `0x141c4c135` (case `0x8f`) · `refs`, `callargs`, jump table
- mesh source · the `.tmc` mesh reader `0x141ddcbe0` (→ `0x141ddbe80` → `0x141e238b0` → `0x141ddecd0`) is reached only through the pointer slot `0x1451fa488` · `dossier 0x141ddcbe0` callers: one qword slot
- its class · slot `0x1451fa488` = slot 5 (`+0x28`) of the vtable at **`0x1451fa460`**; that base is loaded by `LEA` at `0x141dd5b46` (in `CTerrainIslandCtor 0x141dd5980`), `0x141dd5ef7` (in `0x141dd5d20`), `0x141ddc544` (in `0x141ddc530`, 95 B) and `0x141ddc59d` (in `0x141ddc590`, 61 B) · `refs` on slots `0x1451fa428..0x1451fa488`, `.pdata` lookup
- the object · **`CTerrainMeshClusterTree`**, a member of the island at **`island+0x148`**: `141dd5abf LEA R14,[RSI+0x148]`, base name string set from `0x145201d78` ("CTerrainMeshClusterTree", `141dd5b2d MOV R8D,0x17` / `141dd5b3d CALL 0x14004f460`), then `141dd5b4d MOV [R14],0x1451fa460` · `CTerrainIslandCtor 0x141dd5980`
- its size and teardown · `0x141ddc530` = vtable slot 0, the **scalar deleting destructor** (`HeapFree(this, 0x80)` → object 0x80 B); `0x141ddc590` = the destructor body (resets to base vtable `0x1452a4d98`, frees the string at `+0x8` and the tree at `+0x28`); `0x141dd5d20` is the island-side teardown that runs it inline · `dossier` C + `141dd5ef7`
- node mesh from the tree · `0x141dd9c60`, when the node has no mesh object (`node+0x18 == 0`), calls `0x141ddda30(island+0x148, x/cluster, z/cluster)`; `0x141ddda30` builds the node's mesh record from cluster data already in the tree (`141dddcbf CALL MemcpyBytes`) and does **not** call the `.tmc` reader slot · `dossier 0x141ddda30`
- island load order · `CTerrainIsland::SerializeBinary 0x141dd6890`: `141dd6fd0 CALL 0x141de1aa0(island+0xf8, [island+0xa4], [island+0xa8])` (build node levels), `141dd6fdf CALL 0x141de37e0(island+0xf8, doc)` (level records; its parse arm `0x141de0c00` copies `MinYArray`/`MaxYArray` into `node+0x28/+0x2a`, `READER-NODE-TREE.md`), then `141dd6ff6 CALL 0x141ddc5d0(island+0x148, island)` (cluster tree set-up, not yet read) · `verify 0x141dd6890`
- how mesh pages are loaded · the `.tmc` reader `0x141ddcbe0` is a **load-completion callback** (reads the file bytes from `request+0x38`, the page from `request+0x58`; `READER-TMC-MESH.md` §2), reached through `CTerrainMeshClusterTree` vtable slot `+0x28`. The request is `0x141dde030(page, x, y, level, immediate)` → path `<root>/meshes/<level>/<x>x<y>.tmc`. Its only 3 callers (`refs`): `0x141de2e1e` and `0x141de2f91` inside `CreateTerrainQuadNode` (`.pdata 1de252a..1de37a6`) — **on demand**, when the LOD walk reaches a node whose mesh is not ready — and `0x141ddce60` inside `0x141ddcd00` · `refs 0x141dde030`, `.pdata`
- preload rule · `0x141ddcd00` sets the prefix `"/meshes/"` (`0x145201d60`) and, for every level `L` of the tree's level table (`page+0x48`, stride `0x28`), requests **every** page with `immediate = 1` when `(uint)((NodeSize << L) * UnitScale + 0.5) > 0x7f` (`island+0xac` NodeSize, `island+0xb0` UnitScale) **or** `L` is the last level · `dossier 0x141ddcd00` (decompiled; the comparison is to be confirmed at instruction level)
- no direct caller of the reader slot · an instruction-aligned scan of all **8,706** `.pdata` functions in `0x141c00000..0x141f00000` found **0** `CALL [reg+0x28]` within 48 bytes of a `+0x148` operand — consistent with the reader being a load callback, not a direct call · `find_slot28.py` (session scratch)
- every queue post in the main code · an instruction-aligned scan of **all 270,709** `.pdata` functions in `0x140001000..0x145000000` for `CALL [r+0x30]` (begin) → N × `CALL [r+0x38]` (append) → `CALL [r+0x40]` (submit) found **360** posts; 345 load a literal opcode (calibrated: `CutTree 0x1408d59c0` = `MOV EDX,0x76`, 2 appends). They include the session messages `0x7f..0x89`, `0x9f` and `0xa5/0xa6`, but **no** terrain data message (`0x8c..0x97`) and none with 8 appends · `find_posters.py` → `posters.tsv` (session scratch)
- the 28 `MOV EDX,0x8f` sites · 26 in `.text` are instruction-aligned but none is a post (a library error reporter `0x144ac8ba0`, a script table near `0x1426…`, a `[RAX+0x160]` setter); the 2 in `.text1` (`0x14fe7594b`, `0x1560e4a82`) have no `.pdata` and sit in the **obfuscated** function `FUN_14fd659f0` (`XOR EDX,0x1b19eeff` / `XOR EDX,0xe38a26fd`, stack `NOT`/`RCR`/`ROL` chains) · `after_8f.py`, `disasm`
- **Conclusion (INFERRED, from the absence in 270,709 plain functions and the obfuscation seen in `.text1`):** the
- protected `.text1` region, where opcodes are computed through obfuscated arithmetic. Static constant and
- shape searches cannot reach it. **Next method: live read-only** (`ReadProcessMemory`, method 10) — read the
- render queue buffers of a running session and decode the `0x8f` messages' payload float blocks, then
- compare their MinY/MaxY with the island's shipped `MinYArray`/`MaxYArray`. That settles the open question
- without finding the poster. The CMessageQueue vtable (`0x1451f1a60`, 11 slots) is
- `0x141c361f0 0x141c36120 0x141c362b0 0x141c36300 0x141c36360 0x141c363d0 0x141c36620 0x141c36680 0x141c366e0 0x141c36720 0x141c367a0`.
- (CONFIRMED by the call order; the array-to-node copy is CONFIRMED in `READER-NODE-TREE.md` for the parse arm).
- `0x8f` later rewrites the same two shorts from its payload; whether that payload carries the same values is
- Corrected: the earlier hypothesis that `0x141ddc530`/`0x141ddc590` construct the object was wrong — both are
- destructors; the object is built inline in `CTerrainIslandCtor`. **Next step:** who calls
- `CTerrainMeshClusterTree` vtable `+0x28` (the `.tmc` read) — that is the load of the island's mesh clusters —
- and from there, which game-side function posts `0x8f`.
- `live_nodes.py` read 7.5 GB of private RW memory with `ReadProcessMemory` and found 6,028,275 terrain node
- records by their proven shape (0x30-byte records; key `+0x2c` = x · z<<11 · level<<22, consecutive within a
- row; `MinY`/`MaxY` int16 at `+0x28`/`+0x2a`). A scratch tool read every shipped island's `rd3d.data` from
- `maindata` (**300 of 301** carry `MinYArray`/`MaxYArray`; the exception is the `benchmark_island` fixture).
- islands identified in memory · 59 (22 Old World `moderate_*`)
- live nodes compared · 2,604,348
- nodes exactly equal to the shipped `MinY`/`MaxY` · **100.0000 %** (0 differ; 0 tables unmatched)
- island's shipped `MinYArray`/`MaxYArray`. Whatever the `0x8f` payload carries, it leaves these values
- unchanged on every node examined. The viewer now uses the same arrays (`TerrainNodeSelection`).


| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **4.A′ Not reader gaps — the bytes are in the file, but their *meaning* is decided by engine code** | | | |
| `.rdm` packed vertex normal — the packed bytes | Assets/RdmMesh.Attributes.cs:132,161 | open | UNKNOWN — `Assets/RdmMesh.Attributes.cs:132,161` |
| `.rdm` mesh-instance record when count/stride do not fit — the record | Assets/RdmMesh.Instances.cs:78,84 | open | `Materials[0]`; `Assets/RdmMesh.Instances.cs:78,84` |
| `.rdm` fields of unknown meaning — the fields | Assets/RdmMesh.cs:20 | open |  |
| placement `Direction` — one scalar | PropModels.cs:827 | open |  |
| camera config `Pitch` — the XML value | App/ViewerApp.cs:50 | open |  |
| sea level — nothing (no file states an offset) | Terrain/TerrainBuilder.Colors.cs:47, NearPath.cs:89 | open | INFERRED |
| `.ctt` height normalisation — the page texels | Terrain/TerrainHeightPages.Sampling.cs:70 | open | INFERRED |
| `.a7me` chunk list — the list |  | open |  |
| **4.B Exe gaps — the engine computes the value; the code is not reversed** | | | |
| `cUpscaleMipBias` (`constants.fxh:146`) — 0 | constants.fxh:146 | open | `Terrain.hlsl` |
| light direction producer; `LightBoundToCamera` azimuth — measured live rule, view azimuth −75.55° | Rendering/Dx12Viewer.cs:248, Dx12Viewer.Frame.cs:68 | open |  |
| sun disc `state+0x868/0x86c/0x870` — measured live 0.99639 / 283.624 | Environment/SkyAtmosphere.cs:77-79 | open |  |
| `cScatteringFactor`, `cScatteringIntensity`, `cScatteringStart` — 1/far, graph×variance | Environment/SkyAtmosphere.Report.cs:15-26 | open |  |
| `cDayNight`, `cTimeOfDay`, `cMtxSkyRotDay/Night` — neutral day, identity |  | open | `SkyPass` |
| eye-adaptation gate `[CPostEffectManager+0x330]` — off | Dx12Viewer.PostEffects.cs:56 | open |  |
| `g_ColorInput` format — R16G16B16A16_FLOAT | Dx12Viewer.PostEffects.cs:386 | open |  |
| shadow partitions, map format, projection, depth range, caster state — 1 partition, D32, geometry AABB, raw ortho, opaque state | Passes/ShadowPass.Gpu.cs:53-61 | open |  |
| water `cUVScale`, `cUVOffset`, `cDisplacementScale`, `cWaveTime` — waves not sampled | Environment/Water.cs:111 | open |  |
| prop `positionY_OS` producer — 0 | PropModels.cs:940-941 | open |  |
| camera eye-raise against terrain (`MinFromHeight`, `MinTerrainDistance` are shipped) — no clamp | App/ViewerApp.cs:53 | open |  |
| camera zoom easing curve — 99 % in `ZoomDuration` | Window/Camera.cs:111 | open |  |
| engine default for an absent `<DIFFUSE_ENABLED>` — 1 | ObjectConfig.cs:316 | open |  |
| terrain LOD `cam+0x3c` — the view pitch (INFERRED from live reads) | TerrainNodeSelection.cs:112 | open | INFERRED |
| bake target id 6 format; bake queue order — R8G8B8A8; nearest first | TerrainBakeTargets.cs:58, TerrainBakePool.cs:51 | open |  |
| MSAA mode order; adapter index meaning; quality index order — INFERRED orders | Dx12Viewer.cs:160,183,190, EngineAdapter.cs:11, EngineQualitySettings.cs:213 | open | INFERRED — `Dx12Viewer.cs:160,183,190` |
| `<SkyBoxPath>` → `cCloudBoxSparse`; what binds `cCloudBoxDense` — INFERRED pairing; UNKNOWN | SkyPass.cs:243,264 | open | INFERRED/UNKNOWN — `SkyPass.cs:243,264` |
| sky sphere generator — 48×24 UV sphere |  | open | `Passes/SkySphereMesh.cs` |
| **4.C Features not implemented — nothing is substituted, the content is simply not drawn** | | | |
| **4.D Viewer constructions still in the code — no game source; candidates for removal or replacement** | | | |
| near terrain grid with a 600,000-vertex budget — **removed 2026-11-08** | terrain.fxh:733-745 | fixed | `BuildNearPath` |
| water quad unbounded to the far plane; the shelf fade was **removed 2026-11-08** — `Passes/WaterPass.cs` |  | unknown |  |
| shadow map cache and geometry-AABB fit — `Dx12Viewer.Frame.cs:279`, `ShadowPass.Gpu.cs:55` | Dx12Viewer.Frame.cs:279, ShadowPass.Gpu.cs:55 | unknown |  |
| screenshot fit distance; camera start state, `PitchLimit` fallback, orbit sensitivity, zoom step, damping, 2-unit radius floor — `App/ViewerApp.cs:34`, `Window/Camera.cs:26-40,168,224` | App/ViewerApp.cs:34, Window/Camera.cs:26-40,168,224 | unknown | `MinPitch`; `MaxPitch` |
| bake slices RGBA8 ×2 at 512² (engine: BC1/BC4 ×4, height/spec at 256² with 2 levels) — `Passes/TerrainBakeTargets.cs`, `Dx12Viewer.Terrain.cs` |  | unknown |  |
| cliff normal in world space with the (X, Z, Y) frame; terrain normals without the mesh TBN — `TerrainMaterialColors.SlopeLayers.cs:64`, `TerrainBuilder.Colors.cs:76` | TerrainMaterialColors.SlopeLayers.cs:64, TerrainBuilder.Colors.cs:76 | unknown |  |
| zero-length `.rdm` normal → +Y — `Assets/RdmMesh.Attributes.cs:86` | Assets/RdmMesh.Attributes.cs:86 | unknown |  |
| prop without `<Material>` → neutral white, opaque, single-sided — `PropModels.cs:310,811` | PropModels.cs:310,811 | unknown |  |
| wave period `sqrt(2πL/9.81)` — `Terrain/TerrainBuilder.Ambient.cs:157` | Terrain/TerrainBuilder.Ambient.cs:157 | unknown |  |
| software rasterizer clear colour and YCC constants — `Rendering/SoftwareRasterizer.cs:38,237` | Rendering/SoftwareRasterizer.cs:38,237 | unknown |  |
| height-page cache kept for the whole load; transfer batch cap = ¼ of physical memory — `TerrainHeightPages.Cache.cs:5`, `Dx12Viewer.cs:1021` | TerrainHeightPages.Cache.cs:5, Dx12Viewer.cs:1021 | unknown |  |
| **5. The 126 literals that occur in no shipped shader** | | | |
| line-number comments citing the shipped `.fx` (`// :141`) — ~60 |  | unknown | `Shaders/Post.hlsl`; `Shaders/Prop.hlsl` |
| file-format offsets and enum values — ~25 |  | unknown | 5768 |
| exe `.rdata` values cited in a doc comment above the scan window — ~5 |  | unknown | `DAT_14550de54`; `2,304,000`; `0x14550e010`; `425,984` |
| live-measured values — 3 |  | unknown | 0.99639; 283.624; 75.55 |
| viewer constructions — ~10 |  | unknown | 9.81 |
| **6. What to do next (owner per line)** | | | |

## 4. History — data vs code, 2026-11-08 (`DATA-VS-CODE-VIEWER.md`)

Every literal under `src/` still unproven for a game/render value; companion `audit/data-vs-code-viewer.tsv` (100 rows:
74 `code-shape`, 13 `data`, 7 `engine-constant`, 4 `viewer-rule`, 2 `missing-data`; no `engine-default`). Sample: 445
files / 517 literals (`tools\projects\PredefinedTrace` rerun); committed `PREDEFINED-VALUES.md` (2026-11-07 12:20) 360 literals /
3 "unproven"; rerun 517 / 245 cited / 233 shape / 39 unproven / 121 files — 38 of the 39 are shape, one engine constant.
Categories: `data`, `engine-default`, `engine-constant`, `viewer-rule`, `code-shape`, `missing-data`.

**Exe evidence (CONFIRMED at instruction boundaries, `tools\annore\re\exe_bytes.py --disasm/--f32`, image base `0x140000000`):**

| address | instruction / value | proves |
|---|---|---|
| `0x141e9dbce` (+ `0x141e9dbc4`) | `mov dword [rbx+0x1e8], 0x800` / `+0x1e4` | `ShadowPass.MapSize = 2048` final constructor value |
| `0x141e9dac0` / `0x141e9daca` | `mov [rbx+0x1e4], 0x600` / `[rbx+0x1e8], 0x600` | same constructor (head `141e9da70`) writes 0x600 first, 0x800 260 B later |
| `0x141ea0604` / `0x141ea060e` | `mov eax,[r14+0x1e4]` / `[r14+0x1e8]` | shadow descriptor copies those fields (`ShadowPass.cs:41-42`) |
| `0x14f993842` | `cmp dword [rdi+0x24], 0x5000000` (+ `jle 0x14f99394f`) | `EngineResidencyBudget` 80 MiB |
| `0x14550da78` | f32 `2.200000047683716` (`0x400ccccd`) | `AmbientSettings.Gamma = 2.2f` |
| `0x14550d700` | f32 0.5 | `CoarseHeightSampler.TexelsPerWorldUnit` 2 texels/WS |
| `0x14550de70` | f32 256.0 | `256` in `cNormalScale` |
| `0x14550f3d0` | f32 0,1,0,1 | single-partition shadow division (`ShadowPass.cs:23`) |
| `0x141da64db` | `mov eax,0x270f` (+ `cmovne` `0x141da64e0`) | `EngineBakeLimitBypass = 9999` |
| `0x1451f17f0` + 8·5 | 9-entry table SimplePBR, Plant, Grass, Pebble, Arctic, Decal, Terrain, Decal Detail, Impostor; slot 5 → `0x1451e8d14` "Decal" | `DecalPropType = 5` |
| `0x141d4627e` | `mov dword [rbx+0x23c], 2` in `CDevice3D12::SetupSwapChain` `0x141d461d0` | `FrameCount = 2` |
| `0x141d60fda` | `movss xmm0,[rip+0x37ac886]` | boundary only; value not established |

Not verified (leads): `0x141e98a02` (`MSAA_ENABLED / AA_SAMPLES`, reads `[rax+0x60]`), `0x141e59b0`
(`RENDERENGINE_SET_CLEARCOLOR`, a thunk in `.xtext`), `0x141ee6030` / `0x141e678a0` (`cDarkeningFactor`/`cGammaAdjust` = 1.0,
`Dx12Viewer.PostEffects.cs:43-53`), `0x141ebc8b0` (425,984 B slice set; consistent with Diffuse/Normal 512² × 3 mips 172,032 B
each + Height/Spec 256² × 2 mips 40,960 B each), `FUN_141dd4610` (`CHeightPage`), descriptor build `0x141ea05d0`
(`ShadowPass.MapFormat = D32_Float` vs `RT_SHADOW_DEPTH` UNKNOWN).

**Findings and status (re-checked by the source 2026-11-08: items 1–7 done):** (1) `Dx12Viewer.Frame.cs:183` white ambient
`_hasLight ? _ambientShare : Vector3.One` contradicting `TerrainBuilder.Ambient.cs:55` — fixed (upload unconditionally;
`functions_pbr_lighting.fxh:54`, `functions_lighting_base.fxh:1006`); (2) `_cliffSlope = 2f` (`Dx12Viewer.cs:390`; shipped
`<CliffSlope>0.150000` `terra_01.xml:10`; overwritten at `Dx12Viewer.Terrain.cs:1182,1191`, read `Dx12Viewer.Frame.cs:208`) —
fixed; (3) `SkyPass.cs:53` `FrameCount = 3` vs `Dx12Viewer.cs:30` 2 — fixed; (4) `IslandPlacementAssets.cs:44`
`MaxChainFiles = 64` silent drop at `:659` — fixed (`ReadGraphic` prints NOT FOUND, `UnreadReferences`); (5) stale cites
`ShadowPass.cs:97,100` → `Dx12Viewer.cs:1646-1652` / `:1780-1789`, `Dx12Viewer.cs:398-400` — fixed; (6) exact
`MapSize` cite — fixed; (7) `PredefinedTrace` taught `Version`, `Sample`, `Buckets`, `Slot`, `Meta`, `Storage`, `Pixel`,
`Click`, `Mips`, `Bypass` and report regenerated — done. Code-shape verdicts: `IslandEditor.Dds/Program.cs:255`
`FailureSampleLimit = 50` (`:253-254`), `RdaFileSystemIndexFile.cs:15` `Version = 1` (`Magic = "RDAFSIDX"` `:13`, `:21`, `:59`,
`:61`). Other per-file verdicts: `ScatteringRegisterCount = 28` (`constants_scattering.fxh:18-33`), `SkySphereMesh` 48×24
(`SkyPass.cs:492`), `EngineBakeMips = 3`, `* 256f - 128f` = `UnpackTerrainHeightSample`, `BakedTexSize / 256f`
(`terrain.fxh:907-916`), `Sunrise 0.25`/`Sundown 0.75`/`1/13` (`functions_pbr_lighting.fxh:21-36`), `ClickSlopPixels = 3`
(`:191`), `GpuMarks = 9` (`:101`), `1e-8f` (`:93`), `0.5f` (`:345`), `<TerrainCacheSizeFactor>` read
(`Dx12Viewer.Terrain.cs:195-204,1292`). Slush not a gap: `BlendTerrainSlush` no caller, `cSlush*` unused
(`06_psTerrain.asm:126-128`).

Further §4 detail (2026-11-08): field defaults `_ambientShare = Vector3.Zero` / `_diffuseShare = Vector3.One` at `Dx12Viewer.cs:386-387`; `_cliffSlope` writes `Dx12Viewer.Terrain.cs:1182/1191` (`0f`, `cliff.Slope` from `TerrainMaterialColors.LoadSlopeLayer`), `CreateCliffTexture` runs in `Initialize`; `SkyPass.FrameCount` now derives from `Dx12Viewer.FrameCount`; walk-guard fix adds to `graphic.Missing` / not `NotDrawable`; `ShadowPass.cs:46-53` `MapFormat`; `RootConstantDwords`, `RdmMesh.*` offsets, `ChooseMsaaSamples`; `RENDERENGINE_SET_CLEARCOLOR` bytes are a `push`/`pop` thunk; `FUN_141ebc8b0` slice set, `0x141dd…` `CHeightPage`; slush fields `SlushDiffuseTexture`/`SlushNormalTexture`/`SlushHeightTexture` are `[unused]`; grit ratio `Terrain/GritMapWidth` vs `GritMap2/width`; files read in full: 21 files, 11,795 lines (`Dx12Viewer.cs` 1,282); code-shape cites `src/IslandEditor.Dds/Program.cs:255` (`IslandEditor.Dds\Program.cs:255`), `src/IslandEditor.Formats/Archive/RdaFileSystemIndexFile.cs:15`. Source did not modify `docs/anno1800/engine/INDEX.md` or `docs/anno1800/engine/ENGINE-DATA-VS-CODE.md`. Category evidence forms: `<file>\<member>` + field, or `<shader>:<line>`. HARDCODE-SEQUENCE scope: `src\IslandEditor.Sequence\*.cs`.

---

## 5. History — reader audit vs the decompiled engine, 2026-11-07 (`audit/READER-AUDIT.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Game: 1800 Topic: audit… |  | unknown | `annore\corpus\range_144280000_1442a0000.c`; `renderer.c`; `named.c`; `ghproj_stream` |
| Every byte-level claim was re-measured on the 730 `.rdm` files extracted under… |  | unknown | `%TEMP%\opencode\app-build3\workspace\rda-resources\68944D96…\`; `%TEMP%\opencode\annore\` |
| **0. Risk table** | | | |
| 1 — `.prp` | PropDescriptor.cs:113,115,116 | fixed | `PropDescriptor.cs:113,115,116`; `cAlphaRef`; `GLOW_ENABLED`; `cEmissiveColor`; `RenderOmission`; `SimplePBR` |
| 2 — terrain map | TerrainMaterialColors.cs:438 | unknown |  |
| 3 — `.rdm` | RdmMesh.cs:579 | unknown | `2b/255-1`; `RenderOmission` |
| 4 — `.rdm` | RdmMesh.cs:479-485 | unknown | `interpretation@+8` |
| 5 — `.rdm` | RdmMesh.cs:526 | open | `Vector3.Zero` |
| 6 — `.rdm` | RdmMesh.cs:238 | unknown | `:431`; `0x2C`; `0x30` |
| 7 — lighting | AmbientSettings.cs:63-74 | unknown | `+0x88`; `+0x8c` |
| 8 — quality | EngineQualitySettings.cs:69 | unknown | `CompiledDefaultLodDistances` |
| 9 — quality | EngineQualitySettings.cs:398, Terrain.cs:539 | unknown | `"UltraHigh"`; `engine.ini`; `QualitySetting` |
| 10 — `.rdm` | RdmMesh.cs:629 | unknown |  |
| 11 — `.prp` | PropModels.cs:145-160 | unknown | `<stem>.prp` |
| 12 — tint | SoftwareRasterizer.cs:237 | unknown |  |
| **1. `RdmMesh.cs` — the `.rdm` reader** | | | |
| **1.1 Proven (do not re-derive)** | | | |
| `RdmMesh.cs:70-72` — root at `+0x10`, count `+0x14`, stride `+0x18` | RdmMesh.cs:70-72, range_144280000_1442a0000.c:5529-5536, ENGINE-STREAMING.md:344-358 | kept | `0x144287560`; `0x144288360` |
| `:79` — `meta = root+0x04` |  | kept | `0x144287560:5592-5603`; `uStack_130._4_4_`; `FUN_144288e80` |
| `:87-92` — meta `+0x00` modelName, `+0x04` vertIds, `+0x08` indexFormat, `+0x0C` vertex, `+0x10` index, `+0x14` meshInfo |  | kept | `FUN_144286700`; `0x144286700`; `param_3[3]`; `meta+0x44`; `:4877-4887`; `param_3[4]`; `meta+0x48`; `:4888-4898`; `param_3[0]`; `:4904`; `param_3[1]`; `:4940`; `param_3[2]`; `:4976`; `param_3[5]`; `:5007`; `FUN_144286be0`; `0x144286be0:5141,5164,5182` |
| `:94-96` — `count` at `payload-8`, `stride` at `payload-4` |  | kept | `FUN_144284610`; `0x144284610:3160-3163`; `0x144287560` |
| `:108-124` — descriptor list = `u32(vertIds payload)` → `(count,stride)` container of 16-byte records; `stride = Σ size(type)·count` |  | kept | `FUN_144289e70`; `0x144289e70:7423-7463`; `record+0x00`; `meta+0x20`; `FUN_1423a4200`; `0x1423a4200:28` |
| `:199` — descriptor = `semantic@+0`, `type@+4`, `interpretation@+8`, `count@+0xC` |  | kept | `0x1423a4200:28`; `0x1423a4140:69`; `FUN_1423a4330`; `0x1423a4330:47`; `param_5[0]`; `+0x00`; `0,1,2,3,4,…` |
| `:352-362` — `3→2 B, 5→4 B, 6→2 B, 7→4 B` |  | kept | `DAT_1454daf50`; `[1,1,2,2,4,4,2,4,8,4]`; `0x1454daf50` |
| `:126` — `indexFormat payload` first `u32` = element type |  | kept | `FUN_144286700:4994-5003`; `meta+0x40`; `0x144286be0:5179` |
| `:142-143` — meshInfo `start@+0`, `count@+4`, `material@+8` | renderer.c:132872 | kept | `FUN_144286700:5037-5055`; `0xC`; `meta+0x60`; `rd3d::CLowPolyData::Add`; `0x141cd9050` |
| `:184-185` — boundsMin `meta+0x1C`, boundsMax `meta+0x28` |  | kept | `FUN_14239bd60`; `0x14239bd60:123-156`; `meta+0x7C/+0x80/+0x84`; `meta+0x88/+0x8C/+0x90`; `FUN_144286700:4899-4903`; `+0x1C..+0x30` |
| `:306-322` — format name byte counts (`N4b` for `type 5, count 1`) |  | kept | `tree_city_cypress_01_lod0`; `[1,5,6,1]`; `.prp`; `[5,5,2,1]`; `C4b` |
| **1.2 Assumed / defective** | | | |
| RdmMesh.cs:479-485 — "storage != F32 means packed bytes, decoded 2b/255-1" — the interpret… | RdmMesh.cs:479-485, out_cvt2.c:96-118 | open | `*(int*)(param_1+0x24)`; `LAB_1423adfd0`; `FUN_1423adfe0`; FUN_14239c860; 0x14239c860 |
| `dot(vertexN, faceN)` = **0.876** for `2b/255-1` and `(b-128)/127`, **0.639** for `2b/127-… |  | open | `2b/127-1`; `b/127-1` |
| RdmMesh.cs:629 — model-name hop (`count == 1 && stride != 1` → follow `u32(payload)`) — en… | RdmMesh.cs:629 | open | `count`; `stride`; FUN_144284850; 0x144284850; 3316; 3329 |
| **2. `PropDescriptor.cs` — the `.prp` tokeniser** | | | |
| (per-material keys, corpus `renderer.c:101851`). | renderer.c:101851 | unknown |  |
| **2.1 Proven** | | | |
| `:30-31` — root element `Prop`, children by name |  | kept | `cypress_tree_01.prp`; `<Prop><Type>…`; `0x141f05280`; `VertexFormat`; `MeshFileName` |
| `:32` — `MeshFileName` | renderer.c:502739 | kept | `FUN_140077c70(param_2,"MeshFileName",param_1+0x48)` |
| `:75` — `VertexFormat` | renderer.c:502738 | kept | `FUN_140077b40(param_2,"VertexFormat",param_1+0x238)` |
| `:59-69` — `Colors/Count/Color<i>.r/g/b` | renderer.c:502896, PROP-MODELS.md:162-165 | kept | `FUN_14008c250(param_2,"Colors",0)`; `:502899`; `"Count"`; `Color%d.r/g/b`; `+i*0x10` |
| `:74` — `Type` | PROP-MODELS.md:167 | kept | `0x141f05280`; `param_1+0x18` |
| `:48-50` — `cPropDiffuseTex`, `cModelDiffTex`, `cPropNormalTex`, `cModelNormalTex`, `cModelMetallicTex` | renderer.c:129459,129554,129637 | kept | `0x51EBF48`; `0x51E9B98`; `0x52097D0`; `0x51EBEE0`; `0x51EBF00`; `FUN_141e60ef0`; `FUN_141cd5930`; `0x141cd5b20`; `0x141cd5d10`; `xref`; `renderer.c:129459,129554,129637`; `:397978` |
| `:53` — `DOUBLE_SIDED` | renderer.c:132562 | kept | `rd3d::CLowPolyData::Add`; `0x141cda081` |
| `:147-189` — the `</>`-terminated grammar | PROP-MODELS.md:73-83 | kept | `.prp`; `XDocument` |
| **2.2 Assumed / defective** | | | |
| PropDescriptor.cs:113 — `cAlphaRef` — UNKNOWN key. Scan: all 430,808,600 bytes of Anno1800… | PropDescriptor.cs:113 | open | UNKNOWN — `AlphaRef`; `DetailAlphaRef`; 0x51EA646 |
| PropDescriptor.cs:115 — `GLOW_ENABLED` — same scan → 0 hits (ASCII and UTF-16LE); `GLOW` o… | PropDescriptor.cs:115 | open | `PHOENIX_BEGIN_EFFECT_GLOW` |
| The fields **are** in the shipped data (`cypress_tree_01.prp` has `<cAlphaRef>0.738000</>`… | renderer.c:101861-101918 | open | `0x141ca9ff0`; `"DIFFUSE_ENABLED"`; `"HEIGHT_MAP_ENABLED"`; `"USE_DISPLACEMENT_MAPPING"`; `"ALPHA_BLEND_ENABLED"`; FUN_14004f950 |
| The viewer now reports each key once (`PropDescriptor.ReportOnce`, a `RenderOmission` nami… | include/model_materials.fxh:39, Dx12Viewer.cs:3095, Dx12Viewer.cs:962-963 | open | `SimplePBR`; `cAlphaRef`; `GLOW_ENABLED`; `cEmissiveColor`; `ALPHA_BLEND_ENABLED`; `0x141ca9ff0:101900-101930` |
| PropDescriptor.cs:179-186 — the tokeniser decides "leaf" by testing for `</>` at the next… | PropDescriptor.cs:179-186 | open |  |
| PropModels.cs:145-160 — prefers `<stem>.prp` over the declared file — not engine behaviour… | PropModels.cs:145-160, ENGINE-STREAMING.md:479-484 | open | 0x141e91ed0 |
| **3. `PropModels.cs` — the prop chain** | | | |
| PropModels.cs:108-123 — the .rdm's own meshInfo material index is now consulted: `Material… | PropModels.cs:108-123 | unknown | `Materials[mesh.MaterialIndex]` |
| when the index is in range, otherwise `Materials[0]` plus a RenderOmission. When a .rdm ca… | PropModels.cs:137-139 | unknown |  |
| material index is exposed by `RdmMesh.MaterialIndex` (`RdmMesh.cs:58`) and by… | RdmMesh.cs:58, RdmMesh.cs:80, PropModels.cs:713-722 | open | NOT FOUND — `RdmMeshInstance`; `<psd>`; `<png>`; `<stem>_0.dds`; `<stem>_{diff,norm,height}_{0,1,2}.dds`; `TryFind`; `PropScene`; 1024 |
| **4. Terrain materials — the per-pixel splat path** | | | |
| **4.1 Proven** | | | |
| `Dx12Viewer.cs:387-392` — `alpha[k]/31` — 5-bit weights | Dx12Viewer.cs:387-392, functions_terrain_internal.fxh:431 | kept | `01_psBakeSplat.asm:206-220`; `*0.032258` |
| `Dx12Viewer.cs:401-412` — bilinear over the four neighbouring material texels | Dx12Viewer.cs:401-412, functions_terrain_internal.fxh:107-168 | kept |  |
| `Dx12Viewer.cs:434` — `uv = islandXZ / Repetition` | Dx12Viewer.cs:434, terrain_baking.fx:77-137, ENGINE-TERRAIN-SURFACE.md:391 | kept |  |
| `Dx12Viewer.cs:496` — map texel = `world.xz * padding2` (the map spans the whole island grid) | Dx12Viewer.cs:496, ENGINE-TERRAIN-SURFACE.md:428 | kept |  |
| `Dx12Viewer.cs:556` — a 0.02 threshold exists, applied per material | Dx12Viewer.cs:556, terrain_baking.fx:298 | kept | `01_psBakeSplat.asm:346-348` |
| `TintAtlas.cs:196-206` — neutral encoded tint texel | TintAtlas.cs:196-206 | kept |  |
| **4.2 Current behaviour and the remaining gaps** | | | |
| `Repetition` and the world-space normal transform; the cliff normal is composited from `Gr… |  | open | `GritMap2.g` |
| Two gaps remain. The normal-space gap is printed as a `RenderOmission`; the material-map m… | TerrainMaterialColors.cs:731, terrain.fxh:1090-1187, TerrainMaterialColors.cs:438, Dx12Viewer.cs:496, ENGINE-TERRAIN-SURFACE.md:428 | open | `MaterialIdBlockSize` |
| TerrainMaterialColors.cs:867 — `Average()` (texels with alpha < 128 excluded) is the viewe… | TerrainMaterialColors.cs:867, Terrain.cs:1650 | open | 1650 |
| **5. `TintAtlas.cs` — tint atlas layout** | | | |
| **5.1 Proven** | | | |
| `:196-206` — neutral encoded texel is `(128,128,128)`, alpha opaque | TINT-COMPOSITION.md:126-138 | kept | `2*c`; `:239-245` |
| `:109-267` — one whole-island atlas: every shipped level is drawn at its own world rectangle, coarsest first, finest overwrites | TINT-COMPOSITION.md:57 | kept | `TintAtlas.Build` |
| `:155-178` — the atlas uses the finest shipped level whose edge fits the D3D12 16384 max 2D texture edge (768 WS → level 1, 12288×12288) | TintAtlas.cs:159-174 | kept |  |
| `:53` — bilinear **before** decode | TINT-COMPOSITION.md:227 | kept |  |
| `:267-283` — mean is the *encoded* mean, labelled "(128 = neutral)" | TINT-COMPOSITION.md:251 | kept |  |
| `:36-53` — bilinear with clamped edges | functions_terrain.fxh:488 | kept | `cLinearMirrorSampler`; `[0,1]` |
| **5.2 Assumed / defective (downstream of the atlas)** | | | |
| The GPU decode is faithful. `psTerrain` `:384-393` (TINT-COMPOSITION.md:96-106) is… | TINT-COMPOSITION.md:96-106, Dx12Viewer.cs:97-114 | open | `*0.5+0.5`; 0.701; 0.886; 0.172; 0.357; 1.402; 1.772; -0.344; -0.172; -0.714; -0.357 |
| SoftwareRasterizer.cs:230-240 — collapses the per-channel YCC decode to one scalar `gain =… | SoftwareRasterizer.cs:230-240 | open |  |
| Measured impact: over all 821 shipped pages `\|chroma\| ≤ 0.03` (TINT-COMPOSITION.md:154), s… | TINT-COMPOSITION.md:154, SoftwareRasterizer.cs:237, Dx12Viewer.cs:679-681, terrain.fxh:1403 | open | `mul_sat`; `psTerrain:394` |
| **6. `EngineQualitySettings.cs` / `AmbientSettings.cs` — graph and settings parsing** | | | |
| **6.1 `EngineQualitySettings` — proven** | | | |
| `:77-93` — `level = first i with dist² < d[i]²`, `5` = not drawn |  | kept | `FUN_141e50380`; `0x141e50380:18-30`; DAT_1462bc5e8 |
| `:128-153` — `QualityLevel0..4`, `LODDistances/LOD0..4`, `ViewDistance`, `TerrainCacheSizeFactor` |  | kept | `enginesettings.xml`; `<LOD0>…</LOD0>`; `.prp` |
| **6.2 `EngineQualitySettings` — assumed / defective** | | | |
| EngineQualitySettings.cs:77-93 — the rule omits four further decisions that live in the sa… | EngineQualitySettings.cs:77-93 | open | `*(int*)(+0x80)`; `+0x9c`; `10000.0` |
| **6.3 `AmbientSettings` — proven** | | | |
| `:63-74` — `pow(graph(t) * variance, 2.2)` | renderer.c:65146, renderer.c:65160-65167 | kept | `FUN_141c719f0`; `0x141c719f0`; `:65154`; `lVar7+0x1e4`; `0x141e79570`; `2.2f`; `0x14550da78` |
| `:291-316` — interpolate `rgb*a`, clamp at both ends | renderer.c:635497 | kept | `FUN_141fc95f0`; `0x141fc95f0` |
| `:111-113` — `<Time>`, `<AmbientVariance>`, `<DiffuseVariance>` from the **local** document | renderer.c:64592 | kept | `FUN_141c70b20`; `0x141c70b20`; `"GlobalName"`; `"TimeEnabled"`; `+0x88`; `"AmbientVariance"`; `+0xa0`; `"DiffuseVariance"`; `+0xc0` |
| `:128-130` — `<AmbientGraph>` then `<DiffuseGraph>` then `<Atmosphere>` bound the sections |  | kept | `moderate_global_03.xml` |
| `:184-185` — `<t>/<c.r>/<c.g>/<c.b>/<c.a>` key shape |  | kept |  |
| `:110-154` — every field name read |  | kept | `Moderate_01.xml` |
| **6.4 `AmbientSettings` — assumed / defective** | | | |
| AmbientSettings.cs:63-74 — the area crossfade is missing. 0x141c719f0:65159 and :65170-652… | AmbientSettings.cs:63-74 | open | `*(char*)(param_1+0x88)`; `+0x8c`; 65200 |
| AmbientSettings.cs:84-91 — `TowardLight = -LightDirection` — correctly labelled in the cod… | AmbientSettings.cs:84-91, ENGINE-LIGHTING.md:210-216 | open | `cbPerFrame+0x130`; `+0x140` |
| AmbientSettings.cs:158-175,213-224 — `Rgb()`/`Vector()` require `<r><g><b>` in that exact… | AmbientSettings.cs:158-175,213-224 | open | NOT FOUND |
| **7. What is clean (so it is not re-audited)** | | | |
| `.rdm` block framing, all six meta offsets, the descriptor record (`semantic/type/interp/c… |  | kept | `semantic/type/interp/count`; `0x144287560`; `0x144286700`; `0x144286be0`; `0x144289e70`; `0x1423a4200`; `0x1423a4140`; `0x14239bd60`; `0x1454daf50` |
| The `.rdm` version byte is checked: a version other than 1 is rejected with… | RdmMesh.cs:196-204 | kept |  |
| (`RdmMesh.cs:312-318`), and a u32 block whose indices exceed 65535 is uploaded as `R32_UIN… | RdmMesh.cs:312-318 | kept | `R32_UINT` |
| (`RdmMesh.cs:500-514`). | RdmMesh.cs:500-514 | kept |  |
| **8. Reproductions** | | | |
| (`%TEMP%\opencode\annore\rdmdump.py`) and over `Moderate_01.xml` / `moderate_global_03.xml… |  | unknown | `moderate_global_03.xml` |
| The current code decodes `P4h_N4b_G4b_B4b_T2h_C4b_C4b` for `tree_city_cypress_01_lod0`, ma… |  | unknown | `.prp`; `VertexFormat`; `P4h_N1b_G1b_B1b_T2h_C1b_C1b`; `count*4` |
| **9. Not covered here (needs its own pass)** | | | |
| `TerrainMaterialMap` / `IslandMaterialSet` (in `IslandEditor.Core` / `IslandEditor.Sequenc… |  | unknown | `IslandEditor.Sequence`; `MaterialIDs2`; `MaterialAlphas2`; `TerrainMaterialColors`; `TerrainMesh`; `CellPages`; `PageSpanByLevel`; `TintPageSize`; `TintAtlas` |

## 6. History — viewer vs reference preview, 2026-11-08 (`audit/VIEWER-VS-PREVIEW-AUDIT.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **Sources** | | | |
| `…\pydecomp\dis\othergames__island1800.dis.txt` — `anno2070_to_117\othergames\island1800.py` |  | unknown | `.a7m` |
| `…\pydecomp\dis\islands__islandview.dis.txt` — `anno2070_to_117\islands\islandview.py` |  | unknown | `coverage`; `weights`; `albedo` |
| `…\pydecomp\dis\islands__islandgrid.dis.txt` — `anno2070_to_117\islands\islandgrid.py` |  | unknown | `HEIGHT_UNITS` |
| `moderate_3rdparty06_01` island decoded at… |  | unknown | `rd3d.xml`; `gamedata.xml`; `_gamedata/…`; `workspace\diagnostics\frame-4k.log`; `frame-non3p-4k.log`; `Repetition`; `.fx`; `.fxh`; `terrain_baking.fx` |
| / `functions_terrain.fxh` line number below is inherited from `docs\anno1800\engine\TERRAI… | docs\anno1800\engine\TERRAIN-BAKE.md:109-131, docs\anno1800\engine\ENGINE-TERRAIN-SPLAT.md:159-185 | unknown |  |
| **Summary table** | | | |
| 1 — `.a7m` members | island1800.py:69-74, IslandSceneLoader.cs:40-41, IslandCatalog.cs:60-74 | unknown | `Island1800.__init__`; `RdaArchive`; `gamedata.data`; `rd3d.data`; `.a7minfo`; `<bundle>\\|rd3d.data`; `<bundle>\\|gamedata.data` |
| 2 — Height scale | island1800.py:79, islandgrid.py:10,45-46, CoarseHeightSampler.cs:44, HeightPageTerrain.cs:63, NuggetVertexCodec.cs:81, TerrainHeightEncoding.cs:11 | unknown | `raw/64`; `heights()`; `:102`; `/HEIGHT_UNITS`; `islandgrid.py:10,45-46`; `1f/256f`; `256f`; `1/128` |
| 3 — `size=(width-1)/2`, material-map world mapping | island1800.py:80, islandview.py:203, TerrainMaterialColors.cs:431-432, Dx12Viewer.cs:5386 | unknown | `size=(w-1)//2`; `mgrid/(n/size)`; `world/(GridWidth·UnitScale)·mapWidth` |
| 4 — Material-map shapes / block / 6×5-bit | island1800.py:92-98, TerrainMaterialMap.cs:22-28,33-34, TerrainMaterialPackEncoding.cs:79-87, Dx12Viewer.cs:374-390 | unknown | `(m,m)`; `(n,n)`; `TerrainMaterialMap.cs:22-28,33-34` |
| 5 — Material set choice | island1800.py:83-84, IslandSceneLoader.cs:488-493, GameProfiles.cs:36 | unknown | `:28`; `terra_01.xml` |
| 6 — Diffuse/normal/spec resolution | islandview.py:144, IslandSceneLoader.cs:534-549, TerrainMaterialColors.cs:297-362, Dx12Viewer.cs:5433-5457 | fixed | `.psd`; `_0.dds`; `:153`; `:154`; `convert('RGB')`; `_N.dds`; `DdsTexture`; `GpuTextureDecode` |
| 7 — Object groups | island1800.py:29,122-128, GameDataTree.cs:69-97 | open | `island1800.py:29,122-128`; `GameObject`; `EditorObject`; `NaturePreset`; `Prop`; `AreaManagerData`; `AreaObjectManager`; `None` |
| 8 — Material composite | islandview.py:178-192, Dx12Viewer.cs:395-407 | unknown | `weights()`; `alpha[0]=1`; `:195-217`; `albedo()`; `:524`; `BlendSplat`; `:511-529`; `terrain_baking.fx` |
| 9 — Map images | IslandSceneLoader.cs:87-115, IslandScene.cs:37-48 | unknown | `.dis.txt` |
| **1. `.a7m` member reading** | | | |
| Reference `_members(a7m)` (`island1800.py:50-57`, dis L399-474) writes the bundle to a… | island1800.py:50-57 | unknown | `NamedTemporaryFile(suffix='.a7m')`; `RdaArchive(name)`; `__init__`; `members['gamedata.data']`; `:72` |
| and `members['rd3d.data']` (`:73`). Note the info document is **not** a member: `:74` read… | IslandSceneLoader.cs:40-41, ArchiveGameDataSource.cs:31-49, docs\anno1800\engine\ENGINE-FILE-RULES.md:60 | unknown | `.a7m`; `"\|gamedata.data"`; `IGameDataSource`; `RdaFileSystem`; `…a7m\|member`; `frame-4k.log:48`; `…moderate_3rdparty06_01.a7m\|rd3d.data`; `.a7minfo` |
| **2. Height scale — **raw/256 in every path, no divisor defect** | | | |
| island1800.py:79 hm = np.frombuffer(ch.find('map').data, '<i2').reshape(w,w).astype(float3… | island1800.py:79, island1800.py:100-102, islandgrid.py:10 | open | `game_heights()`; `:104-108` |
| coarse map constant — `src\IslandEditor.Core\Data\CoarseHeightSampler.cs:44` | src\IslandEditor.Core\Data\CoarseHeightSampler.cs:44 | open |  |
| coarse nearest — `CoarseHeightSampler.cs:65` | CoarseHeightSampler.cs:65 | open |  |
| coarse bilinear — `CoarseHeightSampler.cs:107` | CoarseHeightSampler.cs:107 | open |  |
| prop sampler — `PropTerrainHeight.cs:80` | PropTerrainHeight.cs:80 | open |  |
| coarse → GPU texture — `Dx12Viewer.cs:6079` | Dx12Viewer.cs:6079 | open |  |
| `.ctt` page — `TerrainHeightPages.cs:145` | TerrainHeightPages.cs:145 | open |  |
| page constants — `HeightPageTerrain.cs:59,63` | HeightPageTerrain.cs:59,63 | open | 32768 |
| `.tmc` mesh vertex — `NuggetVertexCodec.cs:81` | NuggetVertexCodec.cs:81 | open |  |
| `grep` over all of `src` for `/ 64f`, `/64`, `/ 128f`, `128f` finds **no height scaling at… | Probe.cs:101,108 | open | `Probe.cs:101,108` |
| `Terrain.cs:1178` → `TerrainHeader.ReportHeightAgreement` (`Terrain.cs:354-402`). **A wron… | Terrain.cs:1178, Terrain.cs:354-402, Terrain.cs:1225-1238, TerrainHeightPages.cs:138-146 | open | `.ctt` |
| **3. `size = (width-1)/2` and the material-map world mapping** | | | |
| island1800.py:80 self.size = (w - 1) // 2 # w = CoarseHeightMap/width… | island1800.py:80, island1800.py:81, islandview.py:203, TerrainMaterialColors.cs:431, TerrainMaterialColors.cs:432, Dx12Viewer.cs:5386 | unknown | 5386 |
| `gridX = GridWidth — UnitScale` (`Dx12Viewer.cs:5383`), so ours is `texel = world | Dx12Viewer.cs:5383 | unknown |  |
| island — `.a7minfo` `MapSize` |  | unknown | `GridWidth·UnitScale`; `CoarseHeightMap/width`; `(w−1)/2`; `MaterialMapWidth` |
| `moderate_3rdparty06_01` — 128×128 WS |  | unknown | 0.03125; 4096 |
| `moderate_l_01` — 384×384 WS |  | unknown | 0.03125; 12288 |
| (sources: `rd3d.xml:4,7,8` and `rd3d.xml:289` of the decoded island; `frame-4k.log:1,20` a… | rd3d.xml:4,7,8, rd3d.xml:289, CoarseHeightSampler.cs:140-143 | unknown | `frame-non3p-4k.log:1,20` |
| **4. Material-map shapes, block size, 6×5-bit packing** | | | |
| Reference `material_maps()` (`island1800.py:88-98`, dis L916-1022):… | island1800.py:88-98, islandview.py:158-165 | unknown | `matid.dds`; `matalpha.dds`; `<u4`; `(m,m)`; `(n,n)` |
| Slots: `coverage()`/`weights()` take `(word >> 5·s) & 31` for `s = 0..5`, alpha `/31` |  | unknown |  |
| (`islandview.py:174-175`, dis L2032-2092). | islandview.py:174-175 | unknown |  |
| Ours: `TerrainMaterialMap.cs:22-28` (`BlockWidth = ceil(Width/BlockSize)`,… | TerrainMaterialMap.cs:22-28, TerrainMaterialPackEncoding.cs:79-87, Dx12Viewer.cs:378-390 | unknown | `:33-34`; `PackedMaterialIds[GetMaterialIdBlockIndex]`; `PackedMaterialAlphas[GetAlphaIndex]` |
| Measured: `material map 256x256 block 2 ids 16384/16384 alphas 65536/65536` (`frame-4k.log… |  | unknown | `frame-4k.log:20` |
| **5. Material set choice** | | | |
| (`island1800.py:83-84`, `:28`). `islandview.py:108` is the 117 variant and always decodes… | island1800.py:83-84, islandview.py:108, IslandSceneLoader.cs:155, IslandSceneLoader.cs:494-501, GameProfiles.cs:36, GameProfiles.cs:20 | unknown | `IslandSceneHeader.MaterialSetFileName`; `MaterialSetsFolder`; `config/engine/material_sets`; `data/config/engine/material_sets/terra_01.xml` |
| islands carry the field as a complete game path, 98 carry nothing (`SequenceVerification.c… | SequenceVerification.cs:70-88 | unknown |  |
| `moderate_3rdparty06_01` is in the 98: `Select-String MaterialSetFileName` over its `rd3d.… |  | unknown | `rd3d.xml`; `frame-4k.log:22` |
| name is resolved as `paths.GamePath(named)` → `data/<name>.xml`, not… |  | unknown | `paths.GamePath(paths.MaterialSetFile(named))`; `data/config/engine/material_sets/<name>.xml` |
| `GamePathTable.MaterialSetFile` exists precisely for this (`GamePathTable.cs:108-112`: "Mo… | GamePathTable.cs:108-112, SequenceVerification.cs:77, TerrainMaterialColors.cs:203-207, Terrain.cs:1202-1217 | unknown | `source.TryFind`; `ReadMaterialSet`; `TerrainMaterialColors.Load`; `null` |
| **6. Material diffuse / normal / spec texture resolution** | | | |
| Reference `texture(psd_path, size=128)` (`islandview.py:136-156`, dis L1674-1800):… | islandview.py:136-156 | open | `dds_to_png` |
| (`:150-153`) — **note `convert('RGB')`: the reference throws the diffuse alpha away**;… | islandview.py:206, IslandSceneLoader.cs:534-549, TerrainMaterialColors.cs:297-311 | unknown | `m['diffuse']`; `DiffuseFileName`; `HeightFileName`; `SpecFileName`; `NormalFileName`; `<stem>_N.dds`; `DdsTexture`; `GpuTextureDecode`; `:332-343`; `:353-362` |
| (`Dx12Viewer.cs:5433-5457`), and the log prints the source edge next to the array edge. Ou… | Dx12Viewer.cs:5433-5457, Dx12Viewer.cs:524 | unknown |  |
| **7. Objects — which groups are read** | | | |
| Reference (`island1800.py:29`, `:119-129`, `_object` `:132-141`):… | island1800.py:29, GameDataTree.cs:69-97 | open | `AreaObjectManager`; `<objects>/<None>`; `moderate_3rdparty06_01`; `gamedata.xml`; `<objects>`; `GameObject`; `EditorObject`; `Prop`; `<AreaManagerData>`; `<None>`; 1,264 |
| (`gamedata.xml:3283`, `:3288`, `:5994`), no `NaturePreset`. Both readers take all 5; the r… | gamedata.xml:3283 | unknown | `<Position>`; `:126`; `<group>/objects`; `<Group>/objects`; `AreaObjectManager`; `guid`; `:136`; `Position`; `:137`; `Mesh/Orientation`; `:133`; `<4f`; `Mesh/Scale`; `Prop`; `Color` |
| **8. Material composite — ours is the engine's, the reference is the approximation** | | | |
| islandview.py:178-192 weights(): alpha[0] = 1… | islandview.py:178-192, islandview.py:195-217 | unknown |  |
| (`coverage()` `islandview.py:167`: "no layering: the game sums a material's alphas over th… | islandview.py:167, Dx12Viewer.cs:395-407 | unknown |  |
| (id == materialID) — alpha/31 | functions_terrain_internal.fxh:147-170 | unknown |  |
| Dx12Viewer.cs:303-306 BlendSplat(a, cov, s) = saturate(s·(saturate(a)-1) + (s+1)·cov) | Dx12Viewer.cs:303-306 | unknown |  |
| Dx12Viewer.cs:511-529 for each slot in set order:… | Dx12Viewer.cs:511-529, docs\anno1800\engine\TERRAIN-BAKE.md:109-131, docs\anno1800\engine\ENGINE-TERRAIN-SPLAT.md:159-185, TerrainMaterialColors.cs:69-72,369-374, Dx12Viewer.cs:482-504 | unknown | `terrain_baking.fx`; `TerrainMaterialColors.cs:69-72,369-374` |
| (`Dx12Viewer.cs:531-586`), so "rocks look different from the preview" is likewise expected… | Dx12Viewer.cs:531-586 | unknown |  |
| **9. Map images** | | | |
| The reference reads **none** of them: `activemapimage`, `gamemapimage`, `mapimage` produce… | IslandSceneLoader.cs:87-115, IslandPreviewAssets.cs:5-13 | unknown | `.dis.txt`; `Select-String`; `activemapimage.png`; `gamemapimage_0.dds`; `mapimage_0.dds`; `mapimage*.png`; `pageFolder`; `GameIsland.PageFolder` |
| Folder confirmed: `GameIsland.cs:68` builds `directory + "/_gamedata/" + name + "/"`, i.e.… | GameIsland.cs:68, island1800.py:67-68 | unknown | `_gamedata/<island>/`; `gamedata_dir`; 2,163,558; 1,398,276; 76,722; 349,700 |
| _gamedata/moderate_3rdparty06_01/mapimage.png 475,804 B… | IslandScene.cs:31-36 | unknown | `activemapimage_0.dds`; `gamemapimage.png`; 349,700 |
| **10. Fields the reference reads that we do not** | | | |
| `GameSessionManager/TerrainManager/HeightMap` → `Width`, `HeightMap` (int16, `reshape(-1, Width)`, `/HEIGHT_SCALE/2` = raw/512) — `island1800.py:104-108` (dis L1089-1137) | island1800.py:104-108, IslandGeometryAudit.cs:322-326 | unknown | `Height`; `game_heights` |
| `GameSessionManager/WorldManager/Water` bit grid (land mask) — `island1800.py:82` → `self.land` | island1800.py:82 | unknown | `src`; `land`; `check_rivers`; `check_coast_area`; `check_herds`; `page_deviation`; 7812 |
| `.a7minfo` `ActiveMapRect` (`<4i` x0,x1,z0,z1) — `island1800.py:110-112` | island1800.py:110-112, IslandCatalog.cs:80-102 | unknown | `MapSize`; `ActiveMapGrid/x,y`; `Version/…/FileVersion`; `MapSource/SourceMap`; `size_class()` |
| object `DynamicVariation/ConfigFilename` (utf-16-le) — `island1800.py:133`, `:140` → the object's `cfg` | island1800.py:133, GameDataTree.cs:106-124 | unknown | `Prop`; `Mesh`; `IslandAssetIndex.Resolve`; `:144-207`; `Variation` |
| Also read by the reference and read by us: `Terrain/CoarseHeightMap/{width,map}`,… | PropDescriptor.cs:109-110 | unknown | `Terrain/MaterialMapWidth`; `MaterialIDBlockSize`; `MaterialIDs2`; `MaterialAlphas2`; `Terrain/MaterialSetFileName`; `<ID>`; `<FileName>`; `<Repetition>`; `<AlphaSharpness>`; `<DiffuseFileName>`; `*FileName`; `.prp`; `MeshFileName`; `cModel*/cProp*`; `assets.xml`; `<GUID>`; `<Filename>` |
| `<Template>`/`<Name>` (`IslandAssetIndex.cs:120-135`). | IslandAssetIndex.cs:120-135 | unknown |  |
| **Prioritized discrepancies** | | | |
| **P1 — `IslandSceneLoader.cs:500`: a bare `Terrain/MaterialSetFileName` resolves to `data/… | IslandSceneLoader.cs:500 | open | `data/<name>.xml` |
| Fix: replace `paths.GamePath(named)` with `paths.GamePath(paths.MaterialSetFile(named))` (… | SequenceVerification.cs:84, GamePathTable.cs:108-112 | open | NOT FOUND — `TerrainMaterialColors.Load`; `null` |
| The reference tries `AreaObjectManager/<group>/objects` **then** `<group>/objects` |  | open |  |
| (`island1800.py:125`). Fix location: add the fallback when enumerating containers. Impact:… | island1800.py:125 | open | `AreaObjectManager`; `gamedata.xml` |
| **P3 — `DynamicVariation/ConfigFilename` is not read (`GameDataTree.cs:106-124`,… | GameDataTree.cs:106-124, IslandAssetIndex.cs:144-207 | open |  |
| The reference uses it as the object's config (`island1800.py:133,140`), overriding the ass… | island1800.py:133,140, TerrainMaterialColors.cs:1376-1377,1400,1407, islandview.py:121-122 | open | `TerrainMaterialColors.cs:1376-1377,1400,1407`; `<Repetition>`; `<AlphaSharpness>`; `'4'`; `'1'`; `BlendSplat` |
| (`frame-4k.log:60`, 28/28 terrain materials of `terra_01.xml`), so this is latent, not cur… |  | open | `TerrainManager/HeightMap`; `WorldManager/Water`; `ActiveMapRect` |
| > Decoding all **301** `.a7minfo` shows the order is **`x0, y0, x1, y1`** (interleaved): v… |  | open | `docs/anno1800/engine/engine-a7minfo-activemaprect.tsv`; `terrain_baking.fx`; `weights()` |

## 7. History — invented detail in the viewer, 2026-11-03/07 (`audit/INVENTED-AUDIT.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **0. Evidence base actually used** | | | |
| shipped HLSL **source** — `RdaConsole extract "<game>" "data/shaders/fx"` and `"data/shaders/include"` → `%TEMP%\opencode\inv-audit\shaders` |  | unknown | `.fx`; `.fxh`; 1,357,107; 927,294 |
| shipped ambient XML — `RdaConsole extract … "data/config/engine/ambientsettings/local"` + `global` |  | unknown |  |
| shipped material set — `RdaConsole read … data/config/engine/material_sets/terra_01.xml` |  | unknown | 11,606 |
| shipped quality tiers — `RdaConsole read … data/config/engine/enginesettings/default.xml` |  | unknown | 3,863 |
| decompiled addresses — the existing docs (`ENGINE-LIGHTING`, `ENGINE-STREAMING`, `ENGINE-WATER`, `ENGINE-PROP-SHADING`, `ENGINE-TERRAIN-SURFACE`, `TINT-COMPOSITION`, `ENGINE-ATMOSPHER… |  | unknown | `ENGINE-ATMOSPHERE`; `renderer.c`; `0x…` |
| concurrently (`EngineQualitySettings.cs` changed while this audit was being written), so p… |  | unknown | `PSMain`; `PropPS`; `WaterPS`; `_lightScale`; `_cliffSlope`; `TierOrder`; `SampleMaterialTextures`; `LoadSlopeLayer`; `Average` |
| **If only three things get fixed** | | | |
| literal `(0.30, 0.37, 0.40)` at `functions_pbr_lighting.fxh:356-360`; using it is a two-li… | functions_pbr_lighting.fxh:356-360, posteffect_aa_bloom.fx:409-413, Moderate_01.xml:95, posteffect_aa_bloom.fx:476 | fixed | `1/max(ambient+diffuse)`; `RenderOmission`; `<ToneMappingEnabled>` |
| **Already gone (do not reintroduce)** | | | |
| `0.4507…` ambient, and the `saturate((slope − 0.15) — 5)` cliff mask (replaced by a hardcoded |  | fixed |  |
| `PngWriter.cs` is a PNG *writer* for screenshots, not a decoder; the LUT *reader* uses… | ColorGradingLut.cs:43 | fixed | `StbImageSharp` |
| **1. P0 — game-content inventions that change the picture** | | | |
| **P0-1** — the tint is decoded per channel by `UncompressTintColor` (`functions_terrain.fx… | functions_terrain.fxh:95-126, functions_pbr_lighting.fxh:367-370 | open | `EnvIrradiance`; `GetAnalyticalLighting` |
| **P0-4** — `1/max(ambient+diffuse)` is gone; `lightScale` is now a presence bit for the ti… | Dx12Viewer.cs:659-662 | fixed |  |
| **P0-8** — the tone map is gated on `post1.w` = `<ToneMappingEnabled>` (`Dx12Viewer.cs:135… | Dx12Viewer.cs:1352 | open |  |
| **P0-1 — the tint decode is collapsed to a scalar gain (loses chroma, loses the per-channel clamp)** | | | |
| `include/functions.fxh:900-913` `YCCtoRGB` (`r = y + 1.402·cr`, `g = y − 0.344·cb − 0.714·… | include/functions.fxh:900-913, terrain.fxh:1415, functions_terrain.fxh:145-154 | open | 1.772 |
| **Impact today is small but real:** on the shipped pages R and B are pinned at 0.48–0.52… |  | open | `TINT-COMPOSITION.md`; `max(...)`; 0.03 |
| **Same defect in the CPU path:** `SoftwareRasterizer.cs:211-221`. | SoftwareRasterizer.cs:211-221 | open |  |
| **P0-2 — the terrain shade is `ambient + diffuse·N·L`; the engine's ambient is `(0.30, 0.37, 0.40) · albedo · cLgtAmbient` through a BRDF** | | | |
| `Dx12Viewer.cs:104-105` — `float ndl = saturate(dot(n, lightOrColor)); float3 shade = (amb… | Dx12Viewer.cs:104-105 | open |  |
| **Real source — PROVEN:** `include/functions_pbr_lighting.fxh:356-360` — | include/functions_pbr_lighting.fxh:356-360 | open | PROVEN |
| (`functions_pbr_lighting.fxh:292-…`), called from `functions_lighting_base.fxh:257`, insid… | functions_pbr_lighting.fxh:292, functions_lighting_base.fxh:257, functions_lighting_base.fxh:156, terrain.fxh:1560 | open | `PbrLighting` |
| **P0-3 — the prop shade is the same invented `ambient + diffuse·N·L`** | | | |
| `Dx12Viewer.cs:198-199` — `float ndl = saturate(dot(n, lightDirection.xyz)); float3 shade… | Dx12Viewer.cs:198-199 | open | `:145-147` |
| **Real source — PROVEN:** prop shading is the same `PbrLighting` stack, not a Lambert term… | prop_plant.fx:626, prop_simple_pbr.fx:236, model_common.fxh:621 | open | PROVEN — `psPbrDefault(...)` |
| (`prop_simple_pbr.fx:328` → `model_materials.fxh:39` `#define ALPHA_REF 0.3`). | prop_simple_pbr.fx:328, model_materials.fxh:39 | open |  |
| **P0-4 — `1/max(ambient+diffuse)` light scale** | | | |
| `Terrain.cs:612` (log line) and `Dx12Viewer.cs:667-669` — `_lightScale = 1/max(ambient+dif… | Terrain.cs:612, Dx12Viewer.cs:667-669, Dx12Viewer.cs:105 | open | `:199`; `AGENTS.md` |
| **Real source — PROVEN:** `fx/posteffect_aa_bloom.fx:409-413` — `if (cUseEyeAdaptation) co… | fx/posteffect_aa_bloom.fx:409-413 | open | PROVEN |
| **P0-5 — the whole fog model** | | | |
| `Terrain.cs:69-70` (`FogColor`/`FogDensity`), `Terrain.cs:616-617` (filled from… | Terrain.cs:69-70, Terrain.cs:616-617, Dx12Viewer.cs:36-39 | open | `<WeatherFogColor>`; `<WeatherFogDensity>`; `cameraPosition`; `fogDensity`; `fogColor`; `:285-286`; `:1405-1409`; `PSMain` |
| `extinction = 1 − amount`, `inscattering = amount·sky`), applied at `functions_scattering.… | functions_scattering.fxh:119-128 | open |  |
| **P0-6 — the cliff layer is sampled with the wrong tiling and multiplied by a hardcoded zero** | | | |
| `Dx12Viewer.cs:111-113` — `float cliffWeight = 0.0f; float4 cliffA = cliffTex.Sample(tintS… | Dx12Viewer.cs:111-113 | open |  |
| `Dx12Viewer.cs:288` — `private float _cliffSlope = 2f;` (invented default; uploaded at `:1… | Dx12Viewer.cs:288 | open | `:1411` |
| Shipped values (`terra_01.xml:2-16`, **PROVEN**): `GritTiling 4.0`, `GritAlphaSharpness 8.… | terra_01.xml:2-16 | open | PROVEN — 0.15 |
| **P0-7 — the water surface is a flat quad of the deep colour, with no exposure and no tone map** | | | |
| `Dx12Viewer.cs:137-140` — `WaterPS` returns `pow(saturate(lightOrColor), 1/2.2)`; `Water.c… | Dx12Viewer.cs:137-140, Water.cs:55-58 | open | `lightOrColor`; `<Water><WaterColorDeep>` |
| **Real source — PROVEN:** `fx/water_ocean.fx:443-449` — | fx/water_ocean.fx:443-449 | open | PROVEN |
| (`ENGINE-WATER.md` §7 D requires it); (b) the water pass skips the exposure + `ToneMapping… | Dx12Viewer.cs:116-123, posteffect_aa_bloom.fx:465-478 | open | `ToneMappingLite`; `psBloomCombineAA` |
| **P0-8 — `<ToneMappingEnabled>` is ignored** | | | |
| `Terrain.cs:613-615` — `mesh.Exposure = ambient?.Exposure ?? 1f; mesh.ToneMapMaxLinear = …… | Terrain.cs:613-615, Dx12Viewer.cs:116-123 | open |  |
| **Real source — PROVEN:** `fx/posteffect_aa_bloom.fx:476` — `if (cToneMappingEnabled) colo… | fx/posteffect_aa_bloom.fx:476, data/config/engine/ambientsettings/local/Moderate_01.xml:95 | open | PROVEN — `<ToneMappingEnabled>1</>` |
| The tone map itself (`Dx12Viewer.cs:118-123`) is **correct** — it matches… | Dx12Viewer.cs:118-123, posteffect_aa_bloom.fx:41-59 | open | `LinearToGamma`; `×cExposure`; `ToneMappingLite` |
| **P0-9 — cull mode is `CullNone` everywhere; the engine default is back-face** | | | |
| `Dx12Viewer.cs:552` (terrain PSO), `:574` (water), `:625` and `:635-636` (both prop PSOs). | Dx12Viewer.cs:552 | open |  |
| `Dx12Viewer.cs:635-636` is additionally a no-op: `_propPipelineTwoSided` is created from t… | Dx12Viewer.cs:635-636 | open | `propDescription`; `CullNone`; `mesh.DoubleSided`; `:938` |
| (`RD3D-PASSBIND.md:484`, `ENGINE-PROP-SHADING.md:216`, `RD3D-PSO-CACHE.md` `+0x1cc` = 0). | RD3D-PASSBIND.md:484, ENGINE-PROP-SHADING.md:216 | open |  |
| Plant is the exception and it is **PROVEN**: `fx/prop_plant.fx:1051,1062,1073,1085,1097` | fx/prop_plant.fx:1051,1062,1073,1085,1097 | open | PROVEN |
| **2. P1 — invented defaults and fallbacks (numbers typed in)** | | | |
| **P1-1 — `_cliffSlope = 2f`** | | | |
| `Dx12Viewer.cs:288` — invented slope threshold, 13× the shipped `<CliffSlope>0.15` — **rea… | Dx12Viewer.cs:288, terra_01.xml:10, TerrainMaterialColors.cs:472,501 | open | `<CliffSlope>0.150000</>`; `TerrainMaterialColors.SlopeLayer.Slope`; `TerrainMaterialColors.cs:472,501` |
| **P1-2 — tone-map fallbacks borrowed from one island** | | | |
| `Terrain.cs:63-64` — `ToneMapMaxLinear = 0.8f`, `ToneMapWhite = 1.3f` as the **defaults**,… | Terrain.cs:63-64, Moderate_01.xml:96-97 | open | `Moderate_01`; `<ToneMappingMaxLinear>`; `<ToneMappingWhite>`; `RenderOmission`; `0.8/1.3` |
| **P1-3 — ambient forced to white when the light *direction* is missing** | | | |
| `Dx12Viewer.cs:1391-1392` — `Vector3 ambient = _hasLight ? _ambientShare : Vector3.One; Ve… | Dx12Viewer.cs:1391-1392, functions_pbr_lighting.fxh:54, functions_lighting_base.fxh:1006, Terrain.cs:610, Terrain.cs:747-748 | open | `<LightDirection>`; `cLgtAmbient`; `cLgtDirection` |
| **P1-4 — `Time ?? 0.5f`** | | | |
| `AmbientSettings.cs:68` — `graph.Evaluate(Time ?? 0.5f)` — a made-up time of day. — **real… | AmbientSettings.cs:68, Moderate_01.xml:4 | open | `<Time>`; `<Time>0.447917</>`; `RenderOmission` |
| **P1-5 — `WeatherFogColor`/`WeatherFogDensity` as "fog"** | | | |
| `AmbientSettings.cs:142-143` — parses the weather-fog bank fields into the (dead) fog cons… | AmbientSettings.cs:142-143, Moderate_01.xml:64-65 | open | `ENGINE-ATMOSPHERE.md` |
| **P1-6 — water colour parse returns black on failure** | | | |
| `Water.cs:82-85` — `Parse` returns `0f` when `float.TryParse` fails, so a malformed `<Wate… | Water.cs:82-85, Moderate_01.xml:84-86, Water.cs:50-54 | fixed? INFERRED — `Water.cs` not in the tree; `src/IslandEditor.Sequence/AmbientWater.cs:260` returns `null` on a failed `float.TryParse` (re-grep 2026-11-27; was open) | NOT FOUND — `<WaterColorDeep>`; 0.054902; 0.160784; 0.270588 |
| **P1-7 — the material average samples every texel** | | | |
| `TerrainMaterialColors.Average()` no longer tests `alpha >= 128`: every texel is averaged,… | terrain_baking.fx:317-320 | open | `Average()`; `MaxSamplesPerTexture` |
| **P1-8 — the stream budget is the engine's hard 80 MiB** | | | |
| (1.05/1.15/1.25/1.40/1.55, `enginesettings/default.xml:8,25,42,59,76`) is reported as data… | enginesettings/default.xml:8,25,42,59,76 | open | `TerrainMesh.StreamBudgetBytes` |
| **P1-10 — a zero-length packed normal becomes +Y** | | | |
| `RdmMesh.cs:282` — `return normal.LengthSquared() > 1e-6f ? Vector3.Normalize(normal) : Ve… | RdmMesh.cs:282, RdmMesh.cs:271-283 | open | NOT FOUND/PROVEN — `PROP-MODELS.md`; `RenderOmission` |
| **P1-11 — `SkyCube` claims to be the source of the ambient colour** | | | |
| `SkyCube.cs:6-8` — "Averages the ambient document's diffuse sky cubemap, which is the engi… | SkyCube.cs:6-8, functions_pbr_lighting.fxh:356-360 | open | `ENGINE-LIGHTING.md`; `0x141c719f0`; `0x141e79570`; `0x141e678a0`; `USE_COMPLEX_LIGHTING` |
| **P1-12 — `EngineQualitySettings.TierOrder` names are labelled inferred** | | | |
| `EngineQualitySettings.cs:398` (`TierOrder`) — `["Low","Medium","High","VeryHigh","UltraHi… | EngineQualitySettings.cs:398, enginesettings/default.xml:3,20,37,54,71 | open | `["Low","Medium","High","VeryHigh","UltraHigh"]`; `QualityLevel0..4`; `enginesettings/default.xml:3,20,37,54,71` |
| **3. P2 — omissions that are false, and omissions that are missing** | | | |
| **P2-1 — the colour-grading LUT is sampled** | | | |
| `ColorGradingLut` decodes the shipped LUT (`StbImageSharp`, the `(0,0)-(1024,32)` rect) an… | posteffect_aa_bloom.fx:41-59 | open | `ToneMappingLite`; `AmbientSettings.LutPath` |
| **P2-2 — the light-colour omission contradicts the shader** | | | |
| **P2-3 — no omission for the water pass** | | | |
| **P2-4 — no omission for the clear colour** | | | |
| `Dx12Viewer.cs:212-218` — the comment says the clear colour "is reported as a `RenderOmiss… | Dx12Viewer.cs:212-218 | open | `RenderOmission`; `Console.WriteLine`; `:110`; `:215`; `ENGINE-ATMOSPHERE.md` |
| **P2-5 — no omission for the prop families** | | | |
| `PropDescriptor.cs:48-55` parses `NormalPath`, `MetallicPath`, `Glow`, `Emissive`, and `Pr… | PropDescriptor.cs:48-55, PropModels.cs:91-95, PropDescriptor.cs:58-70 | open | `Colors`; `ENGINE-PROP-SHADING.md` |
| **P2-6 — no omission for the software fallback** | | | |
| **P2-7 — the terrain splat uses the engine's per-material clip and `BlendSplat`** | | | |
| **P2-8 — material diffuse UV follows the engine's V orientation** | | | |
| `Dx12Viewer.SampleMaterialTextures` maps world XZ to `positionWS / Repetition` with `texCo… | fx/terrain_baking.fx:317-320 | open | `texCoord.y`; `:82`; `(1,-1)` |
| **P2-9 — the `cliffWeight` comment claims the slope factor is the only blocker** | | | |
| `Dx12Viewer.cs:106-110` — accurate about `GritMap2`, but it does not mention that the tili… | Dx12Viewer.cs:106-110 | open | `CliffSlope`; 0.15 |
| **P2-10 — tint atlas mean is printed in encoded units** | | | |
| **4. P3 — viewer-only, keep (explicitly cleared)** | | | |
| `Camera.cs` — `PitchLimit`, `OrbitSensitivity`, `ZoomStep`, `Damping`, neutral yaw 0, derived fallback fit and near/far — editor camera controls are viewer-only. When `data/config/game/camera.xml` is available, `EngineCameraPreset` supplies default `Height`, `Pitch` and `Fov`; yaw … |  | kept |  |
| `Camera.cs:121,134` — pan in world units per pixel — derived from FOV and viewport height, standard projection math | Camera.cs:121,134 | kept |  |
| `Dx12Viewer.cs:25-48,149-159` — the 48-dword `cbuffer Camera` and the 52-dword `cbuffer PropConstants` — viewer ABI. The **values** in them must trace (and P0-1/2/3/4/8 say which do not). Fix the stale class doc at `:18` ("20 root constants") | Dx12Viewer.cs:25-48,149-159 | kept |  |
| `Dx12Viewer.cs:539-545` — 44-byte terrain vertex (`POSITION/COLOR/TEXCOORD/NORMAL`) — viewer vertex format; the engine's is a different page payload | Dx12Viewer.cs:539-545 | kept |  |
| `Dx12Viewer.cs:973-1000` — `ExtractFrustum` / `SphereInFrustum` — standard view-projection plane extraction, no game constant | Dx12Viewer.cs:973-1000 | kept |  |
| `Dx12Viewer.cs:928-936,1032-1065` — prop sphere cull and camera-driven chunk residency — the engine culls on the GPU (`prop_culler.fx`, a compute shader) and streams 80 MiB by LRU; the viewer's *mechanism* is its own, the *budget* is P1-8 | Dx12Viewer.cs:928-936,1032-1065 | kept |  |
| `Dx12Viewer.cs:1744-1815` — double-click unproject + Möller–Trumbore — editor picking | Dx12Viewer.cs:1744-1815 | kept |  |
| `Dx12Viewer.cs:1660-1731,1817-1820` — mouse/keyboard/wheel handlers; `Win32Window.cs`, `ViewerApp.cs`, `Program.cs`, `Probe.cs` — harness | Dx12Viewer.cs:1660-1731,1817-1820 | kept |  |
| `TintAtlas.Build` — the D3D12 16384 max 2D texture edge — a hardware limit used only to **reject** the finest shipped tint level whose whole-island atlas cannot exist as one texture; the chosen level and the page grid … |  | kept | `TerrainMesh.TintSpanByLevel`; `TINT-COMPOSITION.md` |
| `TintAtlas.cs:199-207` — fill 128 — **not** invented: it is the neutral encoded texel (`TINT-COMPOSITION.md` §3, `functions_terrain.fxh:105` `*0.5+0.5`) | TintAtlas.cs:199-207, functions_terrain.fxh:105 | kept |  |
| `Terrain.cs:751` — magenta `(1,0,1)` `MissingData` — declared diagnostic sentinel, printed as `RenderOmission` (`Terrain.cs:765,820`). Keep, but it does appear in screenshots | Terrain.cs:751, Terrain.cs:765,820 | kept |  |
| `Terrain.cs:66-67,747-748` — `AmbientShare = 0`, `DiffuseShare = 1` defaults — the neutral structure when the graph did not resolve; printed (`:610`) | Terrain.cs:66-67,747-748 | kept |  |
| `Terrain.cs:61` — `Exposure = 1f` — multiplicative identity, i.e. the allowed neutral default | Terrain.cs:61 | kept |  |
| `Water.cs:66-70` — one-grid-width water margin — declared at `:66-68` and printed at `:78`; the engine ocean is unbounded (`water_ocean.fx:1047` camera-centred patch) | Water.cs:66-70, water_ocean.fx:1047 | kept |  |
| `SoftwareRasterizer.cs:12` — background `(140,173,209)` — same viewer clear colour as `Dx12Viewer.cs:218`; needs the P2-4 omission, then fine | SoftwareRasterizer.cs:12, Dx12Viewer.cs:218 | kept |  |
| `RdmMesh.cs:108-233` — descriptor-driven vertex layout, `2·b/255−1` packed vectors, index element type 3 — **engine-derived**: `PROP-MODELS.md` §4.4 (semantic/storage/interpretation/count, strides 24/32, byte-exact example) | RdmMesh.cs:108-233 | kept |  |
| `PropDescriptor.cs:27-80` — `.prp` pseudo-XML tokeniser and element names — **engine-derived**: `FUN_141f05280` / `FUN_141ca9ff0` read these exact keys (`PROP-MODELS.md` §3.3, `ENGINE-PROP-SHADING.md` §12) | PropDescriptor.cs:27-80 | kept |  |
| `EngineQualitySettings.Load` (`:118-164`) — LOD/tier parsing — **engine-derived**: `enginesettings/default.xml` fields + the `FUN_141e50380` distance rule cited at `:33-39,68-76` |  | kept |  |
| `EngineQualitySettings.CompiledDefaultLodDistances` (`:46`) — `20/60/140/200/400` — cited to `0x141C720F0`; used only when the document is absent |  | kept |  |
| `AmbientSettings.cs:289-313` — `Evaluate` clamps `t` at the ends — the engine does not clamp `f` (`ENGINE-LIGHTING.md` §2); clamping is a guard against the engine's own out-of-range read. Keep, note it | AmbientSettings.cs:289-313 | kept |  |
| **5. UNKNOWN — could not prove, do not fill in** | | | |
| the value of `cExposureBuffer[0]` (the engine's brightness normaliser) — only the consumer is proven (`posteffect_aa_bloom.fx:409-413`); no doc or config field carries it | posteffect_aa_bloom.fx:409-413 | open | UNKNOWN — `RenderOmission` |
| the absolute sea level / whether the ocean plane is exactly `y = 0` — `cMtxOceanWorld` places the grid (`water_ocean.fx:86`) but its height offset was not recovered; `y = 0` is used as the reflection mirror (`ENGINE-WATER.md` §7 B… | water_ocean.fx:86, constants.fxh:235, ENGINE-SHADOWS.md:292, Terrain.cs:755, Dx12Viewer.cs:700-708 | open | INFERRED |
| `GritMap2`/`SlushMap` int16 → `.r`/`.g` coverage — `ENGINE-TERRAIN-SURFACE.md` §5.4 / §11: 64×64 blocks, 8 and 4 int16 words measured, word→(texel, channel) not recovered |  | open | UNKNOWN |
| `cWaterQuality`, `cGridLen`, `cDisplacementScale` — `ENGINE-WATER.md` §8.7 |  | open | UNKNOWN |
| `cGammaAdjust` (the final `GammaAdjust` of the post chain) — `ENGINE-ATMOSPHERE.md` §4.2: not in `enginesettings/default.xml` |  | open | UNKNOWN |
| whether the ambient tier vector at `settings+0x198` is ever copied into `+0x90` — `EngineQualitySettings.cs:36-38` states it is open | EngineQualitySettings.cs:36-38 | open | UNKNOWN |
| the `EngineQualitySettings` tier *names* — see P1-12 |  | open | INFERRED |
| **6. Reproduction** | | | |

## 8.1. History — hardcode audit and fixes, 2026-11-07 (`audit/HARDCODE-AUDIT-2026-11-07.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **Fixed** | | | |
| `PlacementGraphic.Walk` `visited` — one set for the whole placement: a PROP/FILE whose file a sibling already used was **skipped** |  | open | `data/graphics/buildings/special/harbor_01/harbor_01.cfg`; `PROP`; `barrel_pile_01.prp`; -1.102739; -1.208055; 0.829293; -1.307575; 1,165; 20,624; 31,395; 1,408; 1,241 |
| bake pool `_bakeSlices <= 2048` — silent `NOT FOUND` with a misleading message |  | open | NOT FOUND — `Texture2DArray`; `D3D12_REQ_TEXTURE2D_ARRAY_AXIS_DIMENSION`; `D3D12MaxArraySlices`; `RenderOmission` |
| `Dx12Viewer` node selection / bake: `TerrainCacheFactor(tier) ?? 1f` — silent neutral factor |  | open | NOT FOUND — `TerrainCacheSizeFactor`; `enginesettings/default.xml`; `settings+0xb0`; `TerrainCacheFactorOrReport`; 1.05; 1.15; 1.25; 1.40; 1.55 |
| bake budget — 1068 slices in the docs (constructor defaults) |  | fixed | `settings+0x164`; `+0xb0`; `LIVE-READ-2026-11-07.md`; `0x141eba893`; `0x141eba8a1`; 1.55; 209,715,200 |
| **Verified legitimate (no change)** | | | |
| shadow map 2048 — `ShadowPass.MapSize` |  | open | `141e9da70`; `0x800`; `+0x1e4/+0x1e8`; `141ea0604`; `RT_SHADOW_DEPTH` |
| 16384 — `Program.cs:208` `D3D12MaxTextureEdge` | Program.cs:208 | kept | `TintAtlas` |
| 0..65535, 0..255, 0..31 clamps — `TerrainHeightEncoding`, `TerrainVertexAttributeCodec`, `TerrainMaterialPackEncoding`, `TerrainGroundBlendRules:164` | functions_terrain_internal.fxh:62-68 | kept |  |
| ambient `?? 1f / ?? 0f` — `Terrain.cs:1139-1172` | Terrain.cs:1139-1172 | open | NOT FOUND — `missingAmbient`; `<Time>` |
| 512 / 1200 / 2,304,000 — `TerrainNodeSelection.PixelScale` |  | kept | `.rdata`; `0x14550ded0`; `0x14550df24`; `0x14550e010`; `const` |
| `MeasuredLodBias = -0.3`, `MeasuredBakesPerFrame = 5`, `MeasuredBakeBudget` — `Dx12Viewer` |  | kept | `settings+0x16c`; `+0x170`; `+0x164` |
| exit codes, thread-pool sizes, divide-by-zero guards — Sequence tools, `TerrainMemoryMonitor`, various |  | kept |  |
| **Not established (open)** | | | |
| `ShadowAlphaRef ?? 0.3f` (Plant), `0.3f` (SimplePBR) — `Dx12Viewer.cs:4328` | Dx12Viewer.cs:4328, include/model_materials.fxh:39 | open | UNVERIFIED |
| `/ 32.0` (three times) — `ActiveMapGridMaskCodec.ApplyWorldBounds:466-469` |  | open | UNVERIFIED |
| writer of the 200 MiB bake budget — `settings+0x164` |  | open | `.text`; `enginesettings`; `.text1` |
| **Verification** | | | |
| Build: `IslandEditor.Viewer` Release, 0 warnings, 0 errors (built to a separate folder whi… |  | unknown | `harbor_01.cfg`; `--dump-props`; `%TEMP%\opencode\gate-2026-11-07-bake\` |

## 8.2. History — hardcode sweep, streaming/render-data path, 2026-11-07 (`archive/HARDCODE-SWEEP.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Game: 1800 Topic: archive… |  | unknown | `src/IslandEditor.Viewer/Terrain/Terrain.cs`; `TintAtlas.cs`; `Probe.cs`; `Camera.cs`; `EngineCameraPreset.cs`; `src/IslandEditor.Sequence/IslandSceneLoader.cs`; `IslandPlacementAssets.cs`; `src/IslandEditor.Core/**`; `TerrainVertexAttributeCodec.cs`; `ActiveMapGridMaskCodec.cs`; `WaterPlane.cs`; `WaterPlane`; `Water.cs` |
| Scan basis: `rg` for numeric literals (`\d+\.\d+f`, `= *\d+`, known suspects `0.03125 / 12… |  | unknown | 4096 |
| **1. Invented values removed or replaced** | | | |
| `mesh.StreamBudgetBytes = totalBytes × StreamCacheFactor` + field `StreamBudgetBytes` — `Terrain.cs:127,905` | Terrain.cs:127,905, Terrain.cs:925-932, docs/anno1800/engine/ENGINE-STREAMING.md:47,259-287 | fixed | `0x14f9937f0`; `Dx12Viewer.EngineResidencyBudget`; `--stream-budget`; 0x14f993842; 0x5000000; 1.55; 47,259 |
| `MultiscatterMinMuS = -0.25f`, `MultiscatterSphereSamples = 64`, `StarLight = 0.0005`, `SunAngularRadius = 0.004675f` — `GameAtmosphereConstants.cs:7-15` | GameAtmosphereConstants.cs:7-15 | fixed | `Atmosphere`; `GameProfile.Atmosphere`; `SkyAtmosphere.cs`; `GameAtmosphereConstants` |
| comment "TERRAIN_BAKED_TEX_SIZE: shipped 512, not wired yet" / "NOT WIRED … outside this pass" — `GameProfiles.cs:23`, `GameEngineConstants.cs:21-29` | GameProfiles.cs:23, GameEngineConstants.cs:21-29, GameProfiles.cs:71-78 | fixed | PROVEN |
| Note: `GameDataUnitsPerRawStep = 1/128` (`TerrainHeightEncoding.cs:16`) was scanned and is… | TerrainHeightEncoding.cs:16 | fixed | `1/128`; `0.0078125`; `GameDataRaw` |
| Kept for the editor round-trip, now flagged UNKNOWN in a comment (`TerrainHeightEncoding.c… | TerrainHeightEncoding.cs:8-15 | open | UNKNOWN |
| **2. Shipped values kept, citation confirmed (owned files)** | | | |
| residency budget 80 MiB (log line only; the constant lives in Dx12Viewer) — `Terrain.cs:925-932` | Terrain.cs:925-932, docs/anno1800/engine/ENGINE-STREAMING.md:47,259-287 | kept | `0x14f9937f0`; `.text1`; 0x14f993842; 0x5000000; 47,259 |
| `TerrainCacheSizeFactor` 1.05…1.55 — `Terrain.cs:338`, printed at `:932` | Terrain.cs:338, data/config/engine/enginesettings/default.xml:8,25,42,59,76 | kept | `data/config/engine/enginesettings/default.xml:8,25,42,59,76`; `<TerrainCacheSizeFactor>` |
| tint/height page world span `PageSize·2^L·UnitScale` — `Terrain.cs:187-195` (`TintPageWorld`), `TintSpanByLevel` `:383` | Terrain.cs:187-195, IslandGeometryAudit.cs:33,270-291 | kept | `Terrain/PageSize`; `Terrain/UnitScale`; `IslandGeometryAudit.cs:33,270-291`; `heightGridOk`; `tintGridOk` |
| mesh page span `NodesPerMeshCluster·NodeSizeWS(L)` — `Terrain.cs:172-176` (`PageWorld`) | Terrain.cs:172-176, IslandGeometryAudit.cs:31,236 | kept | `Terrain/NodesPerMeshCluster`; `Terrain/Levels/None/NodeSizeWS`; `IslandGeometryAudit.cs:31,236` |
| tile grid `cellsX/Z = ceil(LevelSize/NodesPerMeshCluster)` — `Terrain.cs:362-363` | Terrain.cs:362-363, IslandGeometryAudit.cs:207-224 | kept | `LevelSizeX/Z`; `LevelSize` |
| chunk partition span = finest page span — `Terrain.cs:873-880` (`Partition(mesh, mesh.FinestPageSpan)`) | Terrain.cs:873-880 | fixed | `:866-872`; 2048; 24576 |
| `.tmc` stride 16 — `Probe.cs:81,90` (now `NuggetVertexCodec.Stride`), `NuggetVertexCodec.cs:62` | Probe.cs:81,90, NuggetVertexCodec.cs:62 | kept | 0x141ddecd0 |
| height decode `raw/256 − 128` — `Probe.cs:92-97`, `NuggetVertexCodec.cs:81`, `TerrainHeightEncoding.cs:9,19` | Probe.cs:92-97, NuggetVertexCodec.cs:81, TerrainHeightEncoding.cs:9,19, functions_terrain_internal.fxh:8, docs/anno1800/island/HEIGHT-PAGE.md:64,132 | kept | `UNPACK_POSITION`; 64,132 |
| `UnitScale` everywhere (never 0.03125) — `Terrain.cs:206,378-379`, `Probe.cs:99-101` | Terrain.cs:206,378-379, Probe.cs:99-101 | kept | `Terrain/UnitScale`; 4096 |
| coarse-height sampler 2 texels/unit, 1/256 per step, −12 missing — `CoarseHeightSampler.cs:41,44,47` | CoarseHeightSampler.cs:41,44,47 | kept | `DAT_14550d700`; `DAT_14550d480`; `DAT_14550e26c`; `0x141dd8730` |
| sea level world Y 0 — `Terrain.cs:985-989` | Terrain.cs:985-989, GameProfiles.cs:69, GameEngineConstants.cs:8-16, constants.fxh:235 | open | INFERRED |
| camera preset Height/Pitch/Fov/MinPitch/MaxPitch/zoom ladder — `EngineCameraPreset.cs` (whole file) |  | kept | `data/config/game/camera.xml`; `0x140b502e0`; `0x1413e57d0` |
| tint neutral (128,128,128) — `TintAtlas.cs:104-112` | TintAtlas.cs:104-112, functions_terrain.fxh:95-126 | kept | `UncompressTintColor` |
| rd3d block-map words/block 8/4/4 — `GameProfiles.cs:23`, ledger `:61-64` | GameProfiles.cs:23 | kept |  |
| RDA format 2 — `GameProfiles.cs:23` | GameProfiles.cs:23 | kept |  |
| 916440 — `GameProfiles.cs:20` | GameProfiles.cs:20 | kept |  |
| quality LOD distances / compiled fallback 20/60/140/200/400 — `EngineQualitySettings.cs:69,171-181` (not owned; scanned) | EngineQualitySettings.cs:69,171-181 | kept | `0x141C720F0` |
| prop placement transforms, GUIDs, variations — `IslandPlacementAssets.cs` (whole file) |  | kept | `assets.xml`; `.cfg`; `.prp` |
| page-set Flag bitmaps (height/tint grids read, not computed) — `IslandSceneLoader.cs:542-598` | IslandSceneLoader.cs:542-598 | kept | `…/Flags`; `width`; `height`; `map` |
| **3. Neutral / viewer-rule values kept (comments added where missing)** | | | |
| 44 B / 4 B chunk byte size — `Terrain.cs:38` | Terrain.cs:38 | kept | `TerrainVertex` |
| epsilons 1e-4 / 1e-3 / 0.001 / ×1000 dedup quantisation — `Terrain.cs:474,476,514,521,529,835,844` | Terrain.cs:474,476,514,521,529,835,844 | kept | `:501-507` |
| `Exposure ?? 1`, `ToneMapWhite ?? 1`, `ToneMapMaxLinear ?? 0`, ambient 0 / diffuse 1, magenta sentinel — `Terrain.cs:91-94,702-705,977-984` | Terrain.cs:91-94,702-705,977-984 | open | NOT FOUND |
| tint atlas cap 8192 — `TintAtlas.cs:91-94` | TintAtlas.cs:91-94 | kept | `:99` |
| camera start defaults Pitch 0.875 / Distance 100 / FOV 0.55 / SceneRadius 100 / Min 0.5 / Max 100000; Frame factors 0.02·r / 0.25 / 20·r / 1… — `Camera.cs:29-52,109-118,129` | Camera.cs:29-52,109-118,129, ViewerApp.cs:19-40, ViewerApp.cs:44 | kept |  |
| NearPlane 0.02/0.01/0.05, FarPlane ×10 / +6·r — `Camera.cs:167-186` | Camera.cs:167-186, constants.fxh:218 | kept | `cProjDesc` |
| orbit sensitivity 0.008 / zoom step 0.88 / damping 14 / PitchLimit ±1.5533 — `Camera.cs:22-25` | Camera.cs:22-25 | kept |  |
| preset fallback ±1.5533 when MinPitch/MaxPitch absent — `EngineCameraPreset.cs:79-83` | EngineCameraPreset.cs:79-83 | kept |  |
| `PropIndexSize = 4` — `IslandSceneLoader.cs:23-24` | IslandSceneLoader.cs:23-24 | kept | `PropGrid/Instances/None/Index` |
| `MaxChainFiles = 64` — `IslandPlacementAssets.cs:30` | IslandPlacementAssets.cs:30 | kept |  |
| `TexelTiles` tileSize 16 default — `TexelTiles.cs:20` | TexelTiles.cs:20 | kept |  |
| `IslandPreviewAssets` 18 / 4 / 32 / 4096 — `IslandPreviewAssets.cs:19-25` | IslandPreviewAssets.cs:19-25 | kept |  |
| `TerrainHeightEncoding` 32767 `LegacyFineHeightRawZero`, `GameFileChecksum.MaximumSaltDistance` (Formats, not owned) — `TerrainHeightEncoding.cs:20` | TerrainHeightEncoding.cs:20 | kept |  |
| **4. Known labelled omissions — confirmed still truthful (task item 3)** | | | |
| water plane extent — `ViewerApp.cs:78` | ViewerApp.cs:78 | kept |  |
| camera Height horizontal-offset — `ViewerApp.cs:38` | ViewerApp.cs:38 | kept | 0x1413e57d0; 0x1413e5abc |
| MinFromHeight/MinTerrainDistance clamp — `ViewerApp.cs:40` | ViewerApp.cs:40 | kept |  |
| **5. Streaming-path identity assertions (task item 4)** | | | |
| Owned code follows the audit-proven identities (`IslandGeometryAudit.cs:31-36`) and says s… | IslandGeometryAudit.cs:31-36, Terrain.cs:364-365, Terrain.cs:362-363, Terrain.cs:129-139,178-195, TintAtlas.cs:14-22, Terrain.cs:321-352 | unknown | `LevelSizeX/Z`; `ceil(LevelSize/NodesPerMeshCluster)`; `GridWidth/(PageSize·2^L)`; `Terrain.cs:129-139,178-195`; `UnitScale`; `enginesettings`; `HasMeshArray` |
| residency in `Dx12Viewer.UpdateResidency` (`:3844-3877`, not owned) is a pure function of… |  | unknown |  |
| **6. Notes on files this agent does not own** | | | |
| 1. **`src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs:46,538`** (INVENTED-AUDIT P… | src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs:46,538, terrain_baking.fx:317-320, terrain.fxh:1264 | fixed | `Average()`; `MaxSamplesPerTexture`; `:1161`; `docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md` |
| 2. **`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs:34-37`** — `EngineResidencyBudget =… | src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs:34-37 | unknown | `0x14f9937f0` |
| **7. Verification** | | | |
| Headless game-folder smoke check (`moderate_3rdparty06_01`, `--screenshot …\sweep-agent.pn… |  | unknown | 2,011,804 |
| Note: the final in-tree `-t:Rebuild` collided repeatedly with concurrent agents' running… |  | unknown | `bin\…\IslandViewer.exe` |

## 8.3. History — hardcode audit IslandEditor.Core, 2026-11-07 (`audit/HARDCODE-CORE.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Game: 1800 Topic: audit… |  | unknown | `*.cs`; `src\IslandEditor.Core`; `obj\`; `docs\anno1800\audit\PROJECT-AUDIT-CORE.md`; `docs\anno1800\archive\HARDCODE-SWEEP.md`; `docs\anno1800\audit\HARDCODE-AUDIT-TABLES.md` |
| and the preview reference (`docs\audit\PREVIEW-*.md`), then classified each literal as:… |  | open | NOT FOUND — `RenderOmission`; `IslandEditor.Sequence`; `IslandEditor.Viewer` |
| **1. Literals removed or replaced** | | | |
| 1 — `Data\RockSurfaceOptions.cs:11` | Data\RockSurfaceOptions.cs:11 | fixed | NOT FOUND — `docs\anno1800\audit\PROJECT-AUDIT-CORE.md` |
| 2 — `Data\RockSurfaceOptions.cs:11` | Data\RockSurfaceOptions.cs:11 | fixed | NOT FOUND |
| 3 — `Data\RockSurfaceOptions.cs:11` | Data\RockSurfaceOptions.cs:11 | fixed | NOT FOUND |
| 4 — `Data\RockSurfaceOptions.cs:11` | Data\RockSurfaceOptions.cs:11 | fixed | NOT FOUND |
| 5 — `Data\TintDetailOptions.cs:11` | Data\TintDetailOptions.cs:11 | fixed | NOT FOUND — 0.65 |
| 6 — `Data\TintDetailOptions.cs:11` | Data\TintDetailOptions.cs:11 | fixed | NOT FOUND |
| 7 — `Data\TintDetailOptions.cs:11` | Data\TintDetailOptions.cs:11 | fixed | NOT FOUND |
| 8 — `Models\SurfaceDetailState.cs:21` | Models\SurfaceDetailState.cs:21 | fixed | NOT FOUND — `double?` |
| 9 — `Models\SurfaceDetailState.cs:25` | Models\SurfaceDetailState.cs:25 | fixed | NOT FOUND — `int?` |
| 10 — `Models\SurfaceDetailState.cs:27` | Models\SurfaceDetailState.cs:27 | fixed | NOT FOUND — `double?` |
| 11 — `Models\SurfaceDetailState.cs:33` | Models\SurfaceDetailState.cs:33 | fixed | NOT FOUND — `double?` |
| 12 — `Models\SurfaceDetailState.cs:50` | Models\SurfaceDetailState.cs:50, docs\anno1800\audit\PROJECT-AUDIT-SEQUENCE.md:332 | fixed | `SerializeBinary`; `data/config/engine/material_sets/terra_01.xml`; `GameProfile.DefaultMaterialSetName`; `string.Empty` |
| 13 — `Models\IslandPreviewAssets.cs:9-13` | Models\IslandPreviewAssets.cs:9-13, docs\anno1800\archive\HARDCODE-SWEEP.md:77 | fixed | NOT FOUND |
| 14 — `Models\IslandPreviewAssets.cs:9-13` | Models\IslandPreviewAssets.cs:9-13 | fixed | NOT FOUND |
| 15 — `Models\IslandPreviewAssets.cs:9-13` | Models\IslandPreviewAssets.cs:9-13 | fixed | NOT FOUND |
| 16 — `Models\IslandPreviewAssets.cs:9-13` | Models\IslandPreviewAssets.cs:9-13 | fixed | 4096 |
| 17 — `Models\Rd3dDefinition.cs:20` | Models\Rd3dDefinition.cs:20, docs\anno1800\readers\READER-RD3D-HEADER.md:154, docs\anno1800\archive\DECODED-ISLANDS-STUDY.md:31 | fixed | NOT FOUND — `Terrain/MaterialIDBlockSize` |
| 18 — `Data\TerrainMaterialMap.cs:18` | Data\TerrainMaterialMap.cs:18 | fixed | NOT FOUND — `BlockWidth/BlockHeight` |
| 19 — `Data\TerrainHeightEncoding.cs:207-219` | Data\TerrainHeightEncoding.cs:207-219 | fixed | NOT FOUND — `InferSampleEncoding`; `docs\anno1800\audit\PROJECT-AUDIT-CORE.md`; `Unknown`; 49152; 8192 |
| 20 — `Data\TerrainHeightEncoding.cs:118,128-135` | Data\TerrainHeightEncoding.cs:118,128-135 | fixed | `SampleToWorldHeight`; `InferSampleEncoding`; `UnknownEncodingWorldHeight()`; `RenderOmission` |
| 21 — `Data\TerrainHeightEncoding.cs:190-192` | Data\TerrainHeightEncoding.cs:190-192 | fixed | `Unknown` |
| 22 — `Data\TerrainHeightEncoding.cs:145` | Data\TerrainHeightEncoding.cs:145 | fixed | `WorldHeightToRawSample`; `WorldHeightToGameDataRaw`; `UnknownEncodingRawSample()`; `RenderOmission` |
| 23 — `Data\TerrainHeightEditState.cs:20` | Data\TerrainHeightEditState.cs:20 | fixed | NOT FOUND — `Unknown` |
| 24 — `Data\TerrainHeightEditState.cs:46` | Data\TerrainHeightEditState.cs:46 | fixed | `Reset`; `Unknown` |
| 25 — `Data\TerrainHeightEditState.cs:63` | Data\TerrainHeightEditState.cs:63 | fixed | `MarkGameDataSample`; `SampleEncoding`; `Unknown` |
| 26 — `Data\TerrainVertexAttributeCodec.cs:104,112,135` | Data\TerrainVertexAttributeCodec.cs:104,112,135 | fixed | `Terrain/UnitScale`; `docs\anno1800\audit\PROJECT-AUDIT-CORE.md`; `UnitScale`; 0.03125 |
| 27 — `Data\ActiveMapGridMaskCodec.cs:17` | Data\ActiveMapGridMaskCodec.cs:17 | fixed | INFERRED — `8.0`; `docs\anno1800\audit\PROJECT-AUDIT-CORE.md`; 0.03125; 4096 |
| 28 — `Games\EngineIni.cs:54` | Games\EngineIni.cs:54, docs\anno1800\engine\ENGINE-DEBUGGING.md:11,223 | fixed | `docs\anno1800\engine\ENGINE-DEBUGGING.md:11,223`; `GameInstallEvidence.UserConfigFolder`; `DefaultPathFor(GameProfile)` |
| 29 — `Games\GameInstall.cs:37` | Games\GameInstall.cs:37 | fixed |  |
| 30 — `Games\GamePathTable.cs:6` | Games\GamePathTable.cs:6 | fixed | `docs\anno1800\engine\ENGINE-AA-SSAO-BLOOM.md`; `GameProfiles` |
| Supporting edits: `Games\GameInstallEvidence.cs:8` (new optional `UserConfigFolder`),… | Games\GameInstallEvidence.cs:8, Games\GameProfiles.cs:20 | fixed |  |
| **2. Literals kept — proved shipped / format / neutral / rule** | | | |
| `Games\GameProfiles.cs:23` — `SeaLevelWorldMetres = 0f` | Games\GameProfiles.cs:23, constants.fxh:235 | open | INFERRED — `GameProfiles.DeclareLiterals` |
| `Games\GameProfiles.cs:23` — `TerrainBakedTexSize: 512` | Games\GameProfiles.cs:23 | kept | `docs\anno1800\engine\ENGINE-TERRAIN-SURFACE.md`; `0x141e09d10` |
| `Games\GameProfiles.cs:23` — block-map words `8 / 4 / 4` | Games\GameProfiles.cs:23 | kept |  |
| `Games\GameProfiles.cs:24-36` — `ShaderID → ObjectShaderFamily` table | Games\GameProfiles.cs:24-36 | kept |  |
| `Games\GameProfiles.cs:36` — `"terra_01.xml"` | Games\GameProfiles.cs:36, docs\anno1800\audit\PROJECT-AUDIT-SEQUENCE.md:332 | kept | `SerializeBinary`; `data/config/engine/material_sets/terra_01.xml` |
| `Games\GameProfiles.cs:20` — `Bin/Win64/Anno1800.exe`, `maindata`, `^data0\.rda$`, `916440` | Games\GameProfiles.cs:20 | kept |  |
| `Games\GameProfiles.cs:20` — path table + engine textures | Games\GameProfiles.cs:20 | kept |  |
| `Games\GameIslandFormats` / `GameProfiles.cs:23` — `(2, 1)` | GameProfiles.cs:23 | kept |  |
| `Games\GameIslandValidation.cs:16` — six block names | Games\GameIslandValidation.cs:16 | kept | `GameSessionManager`; `gamedata.data` |
| `Games\GameWaterFieldNames.cs:27` — six cbuffer names | Games\GameWaterFieldNames.cs:27 | kept | `constants.fxh`; `constants_inland_water.fxh`; `constants_scattering.fxh` |
| `Games\GameEngineConstants.cs:33` — `0.01f`, `1f/3f` in `ShadowDepthBias` | Games\GameEngineConstants.cs:33 | open | NOT FOUND — 1800 |
| `Data\TerrainHeightEncoding.cs:22` — `GameDataUnitsPerRawStep = 1f / 128f` | Data\TerrainHeightEncoding.cs:22 | open | UNKNOWN — `docs\anno1800\audit\PROJECT-AUDIT-CORE.md`; `CoarseHeightSampler` |
| `Data\TerrainHeightEncoding.cs:20,24,26` — `1/256`, `32768`, `32767` | Data\TerrainHeightEncoding.cs:20,24,26, functions_terrain_internal.fxh:8, docs\anno1800\island\HEIGHT-PAGE.md:64,132 | kept | `UNPACK_POSITION`; `docs\anno1800\island\HEIGHT-PAGE.md:64,132` |
| `Data\TerrainMaterialPackEncoding.cs:12-18` — `6`, `5`, `31` | Data\TerrainMaterialPackEncoding.cs:12-18, terrain_baking.fx:885-891 | kept | `docs\anno1800\island\MATERIAL-ID-SPACE.md` |
| `Data\TerrainGroundBlend.cs:8` — `AlphaLevels = 31` | Data\TerrainGroundBlend.cs:8, terrain_baking.fx:885-891 | kept |  |
| `Data\CoarseHeightSampler.cs:41-47` — `2`, `1/256`, `-12` | Data\CoarseHeightSampler.cs:41-47 | kept | `DAT_14550d700`; `DAT_14550d480`; `DAT_14550e26c`; `0x141dd8730` |
| `Data\NuggetVertexCodec.cs:62` — `Stride = 16` | Data\NuggetVertexCodec.cs:62 | kept | `.tmc` |
| `Data\NuggetVertexCodec.cs:81-86` — `256`, `128`, `65535` | Data\NuggetVertexCodec.cs:81-86, functions_terrain_internal.fxh:8-10, terrain.fxh:482-487 | kept |  |
| `Data\ActiveMapGridMaskCodec.cs:20` — `31`, `32` | Data\ActiveMapGridMaskCodec.cs:20 | kept | `Terrain/ActiveMap`; `bits`; `docs\anno1800\audit\PROJECT-AUDIT-CORE.md` |
| `Models\IslandPreviewAssets.cs:17-29` — `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage*.png` | Models\IslandPreviewAssets.cs:17-29, docs\anno1800\archive\DECODED-ISLANDS-STUDY.md:114 | kept |  |
| `Data\NormalMapPage.cs:21` — `DownsampledEncoding = MeshOrNormalRawUInt16` | Data\NormalMapPage.cs:21 | kept |  |
| `Data\TerrainLocalRegenerationState.cs:16,42,44` — `ExpansionPages 1`, `MaxHigherLods 2`, `AnchorMeshLod -1` | Data\TerrainLocalRegenerationState.cs:16,42,44 | kept |  |
| `Common\TexelTiles.cs:20` — `tileSize = 16` | Common\TexelTiles.cs:20 | kept |  |
| `Performance\TerrainMemoryMonitor.cs:18-21` — batch sizes / `805306368` / `2147483648` | Performance\TerrainMemoryMonitor.cs:18-21 | kept | `RenderProvenance.DeclareBudget` |
| `Games\GameInstall.cs:13,116` — `MaximumSearchDepth = 4` | Games\GameInstall.cs:13,116 | kept |  |
| `Games\GameArchiveSet.cs:78-85` — rank 0/1/2 | Games\GameArchiveSet.cs:78-85 | kept | `docs\anno1800\engine\ENGINE-STREAMING.md` |
| `Games\EngineGlobals.cs`, `Games\EngineIni.cs` — nullable fields |  | open | NOT FOUND |
| `Compatibility\LegacyProductNames.cs` — tool names |  | kept |  |
| `Common\GpuDeviceLoss.cs` — DXGI HRESULTs |  | kept |  |
| `Common\DiagnosticsRetention.cs` — `8` sessions / `256 MiB` |  | kept |  |
| `Localization\TextCatalog.cs` — `"en"` |  | kept |  |
| **3. Verification** | | | |
| `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini`, proving… |  | fixed | `EngineIni.DefaultPathFor(GameProfile)` |
| **4. Notes and remaining risks** | | | |
| `TerrainHeightEncoding.InferSampleEncoding` now returns `Unknown` instead of guessing. Any… |  | unknown | `TerrainHeightSampleEncoding`; `CoarseHeightMap.SampleEncoding` |
| `TerrainVertexAttributeCodec.CalculateHeightFieldNormal` now requires `rawUnitScale`. It h… |  | unknown | `Terrain/UnitScale` |

## 8.4. History — hardcode audit Formats and Dds, 2026-11-07 (`audit/HARDCODE-FORMATS.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **1. Fixed — literals removed, replaced or de-duplicated** | | | |
| 1 — `FileDb\HeightPageTerrain.cs:186` | FileDb\HeightPageTerrain.cs:186 | fixed | `ScaleFactor[3]`; `0x1451fd3b0`; `0x51FC9B0`; `docs/anno1800/readers/READER-CTTPAGE.md`; `EngineScaleFactors`; `1.0`; 2048; 1024 |
| 2 — `FileDb\HeightPageTerrain.cs:189` | FileDb\HeightPageTerrain.cs:189 | fixed | `QuantBits[3]`; `0x1451fd3c8`; `0x51FC9C8`; `EngineQuantBits`; `QuantBits` |
| 3 — `FileDb\HeightPageTerrain.cs` (removed) |  | fixed | `1_000_000f`; `1_000_000.0`; `float`; `double`; `ScaleFactor`; `ctt`; 0x141dd11e0 |
| 4 — `Dds\Program.cs:16` | Dds\Program.cs:16 | fixed | `dds.h`; `sizeof(DDS_HEADER)`; `sizeof(DDS_HEADER_DXT10)`; `DdsHeader.ProbeLength` |
| 5 — `Archive\RdaDirectory.cs` |  | fixed | `792`; `784`; `560`; `520`; `docs/anno1800/engine/ENGINE-ARCHIVE.md`; `HeaderSize`; `FirstBlockOffsetPosition`; `BlockHeaderSize`; `EntrySize`; `PathSize`; 0x140076d80; 0x140076ea0; 0x14007e480 |
| 6 — `Archive\RdaDirectory.cs:26-29` | Archive\RdaDirectory.cs:26-29 | fixed | `BlockEntryCountOffset`; `BlockCompressedSizeOffset`; `BlockUncompressedSizeOffset`; `BlockNextOffset` |
| 7 — `Archive\RdaDirectory.cs:32` | Archive\RdaDirectory.cs:32 | fixed | `ResidentSizesSize`; `ReadResidentBuffer` |
| 8 — `Archive\RdaMemberReader.cs:14` | Archive\RdaMemberReader.cs:14 | fixed | `1048576L`; `CopyTo`; `CopyChunkSize` |
| 9 — `Archive\RdaKeyStream.cs:53-57` | Archive\RdaKeyStream.cs:53-57 | fixed | `1908874353`; `214013`; `2531011`; `0x7FFF`; `Keys`; `srand(0x71C71C71)`; `rand()`; `0x6B095`; `docs/anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md`; `Seed`; `Multiplier`; `Increment`; `ResultShift`; `ResultMask` |
| 10 — `Archive\RdaFileSystemIndexFile.cs:15` | Archive\RdaFileSystemIndexFile.cs:15 | fixed | `Write`; `Read`; `Version` |
| 11 — `FileDb\FileDbDocument.cs:212,217,268,274,297,298` | FileDb\FileDbDocument.cs:212,217,268,274,297,298 | fixed | `32768`; `"None"`; `FUN_1400988b0`; `docs/anno1800/readers/READER-FILEDB.md`; `FileDbNames.None`; `.NoneTagId`; `.NoneAttributeId`; `FileDbNames` |
| 12 — `Archive\GameFileDatabase.cs:76,79,89,92` | Archive\GameFileDatabase.cs:76,79,89,92 | fixed | `-0x08`; `FooterWord`; `MinimumDocumentSize`; `MaximumDictionaryEntries`; `HashBufferBytes` |
| 13 — `Archive\GameFileDatabase.cs:83-84` | Archive\GameFileDatabase.cs:83-84 | fixed | `len-0x10`; `len-0x0C`; `TagTableOffsetFromEnd`; `AttributeTableOffsetFromEnd` |
| 14 — `Archive\GameFileDatabase.cs:299-302` | Archive\GameFileDatabase.cs:299-302 | fixed | `600000`; 600,000 |
| 15 — `Archive\GameFileChecksum.cs:64` | Archive\GameFileChecksum.cs:64 | fixed | `FileStream`; `StreamBufferBytes`; 1024 |
| 16 — `FileDb\FileDbField.cs:64,284` | FileDb\FileDbField.cs:64,284 | fixed | `ElementChars`; `ShortenLength` |
| 17 — `FileDb\FileDbSchemaLibrary.cs:18,21,41,56` | FileDb\FileDbSchemaLibrary.cs:18,21,41,56 | fixed | `"IslandEditor.Formats.FileDb.Schemas."`; `ResourcePrefix`; `IdentityHexLength` |
| 18 — `FileDb\FileDbXmlConverter.cs:438,450` | FileDb\FileDbXmlConverter.cs:438,450 | fixed | `200`; `"Content"`; `ReportedPathLimit`; `RootName` |
| 19 — `Savegame\SavegameContainer.cs:47,108` | Savegame\SavegameContainer.cs:47,108 | fixed | `0x78`; `ZlibCmfDeflate32K`; 1950 |
| 20 — `Savegame\SavegameContainer.cs:144` | Savegame\SavegameContainer.cs:144 | fixed | `0xFFFF`; `FileDbNames.NoneTagId`; `ushort.MaxValue` |
| **2. Kept — binary-format constants (with citation)** | | | |
| **2.1 `Archive\RdaDirectory.cs` — RDA V2.2 container** | | | |
| `:16` — `"Resource File V2.2"` |  | unknown | `+0x000`; `docs/anno1800/engine/ENGINE-ARCHIVE.md`; `V2.0`; 0x140076d80 |
| `:18` — `784` (`0x310`) |  | unknown | `Rda_ReadHeader`; `+0x310` |
| `:20` — `792` (`0x318`) |  | unknown | `Rda_ReadHeader` |
| `:24` — `32` |  | unknown | 0x140076ea0 |
| `:40` — `560` (`0x230`) |  | unknown | 0x14007e480 |
| `:140-147` — `520/528/536/544` |  | unknown | `maindata\data0.rda`; `data1.rda`; `+544`; `1526811513`; 57,000 |
| **2.2 `Archive\RdaKeyStream.cs` — XOR stream** | | | |
| `:14` — `1908874353` (`0x71C71C71`) |  | unknown | `srand`; `0x6B095`; `FUN_14006ba80` |
| `:16` — `214013` (`0x343FD`) |  | unknown | `rand()` |
| `:18` — `2531011` (`0x269EC3`) |  | unknown | `rand()` |
| `:22` — `0x7FFF` |  | unknown |  |
| **2.3 `Archive\GameFileDatabase.cs` — FileDB index** | | | |
| `:41` — `"file.db"` |  | unknown | `"maindata/file.db"`; `0x1450551f8`; `0x50547F8`; 0x1400e0db0 |
| `:70` — `0xFFFFFFFE` |  | unknown | 0x140099120 |
| `:71` — `0xFFFFFFFD` |  | unknown |  |
| `:76` — `8` |  | unknown | `len-8`; `-0x08` |
| `:79` — `8 + 24` |  | unknown | 0x140098f20 |
| `:92` — `4 MiB` |  | unknown | `RenderProvenance.DeclareBudget` |
| **2.4 `Archive\GameFileChecksum.cs`** | | | |
| `:48` — `"checksum.db"` |  | unknown | `0x1450551c8`; `0x50547DA` |
| `:49` — `"file.db"` |  | unknown | `0x1450551f8` |
| `:50` — `"checksum.db"` |  | unknown | `0x50547DA` |
| `:54` — `4096` |  | unknown | 0x50547DA; 0x5054758 |
| `:59` — `32` |  | unknown | `5443083368c9be33b50e3fdb3a8fa287`; `0x5054758` |
| **2.5 `FileDb\FileDbDocument.cs` / `FileDbField.cs`** | | | |
| `FileDbDocument.cs:18,20` — `8`, `12` | FileDbDocument.cs:18,20 | unknown | `"RIFF"`; `.ani` |
| `FileDbDocument.cs:248` — `6`, `-4` | FileDbDocument.cs:248 | unknown | `FileDb_ParseFooter` |
| `FileDbField.cs:36,40,45,48` — `1/2/4/8` | FileDbField.cs:36,40,45,48 | unknown | `FUN_140099a40`; `0x1400997c0`; `0x140099680`; 0x14009da60 |
| **2.6 `FileDb\HeightPageTerrain.cs`** | | | |
| `:59` — `32768` |  | unknown | `docs/anno1800/island/HEIGHT-PAGE.md` |
| `:63` — `256f` |  | unknown | `docs/anno1800/island/HEIGHT-PAGE.md`; DAT_14550d480; 0x3b800000 |
| `:186` — `2048/1024/512` |  | unknown | `ScaleFactor[3]`; `0x1451fd3b0`; `0x51FC9B0` |
| `:189` — `6/7/8` |  | unknown | `QuantBits[3]`; `0x1451fd3c8`; `0x51FC9C8` |
| `:161` — `0..65535` |  | unknown | `ctt.xml`; `//Downsampled/map`; `UInt16` |
| `:241` — `1..16` |  | unknown | `2^(q-1)`; `int` |
| **2.7 `Savegame\SavegameContainer.cs`** | | | |
| `:37` — `792` |  | unknown | `.rda`; 0x140076d80 |
| `:38` — `32` |  | unknown | 0x140076ea0 |
| `:47` — `0x78` |  | unknown | 1950 |
| **2.8 `IslandEditor.Dds\DdsHeader.cs` — DDS, `dds.h`** | | | |
| `:21` — `0x20534444` |  | unknown | `DDS_MAGIC`; `dds.h`; `0x141db90f7` |
| `:22` — `124` |  | unknown | `sizeof(DDS_HEADER)`; `dds.h`; `0x141db9179` |
| `:23` — `32` |  | unknown | `sizeof(DDS_PIXELFORMAT)`; `dds.h` |
| `:24` — `4 + 124` |  | unknown | `dds.h` |
| `:25` — `20` |  | unknown | `sizeof(DDS_HEADER_DXT10)`; `dds.h` |
| `:29-41` — `0x00800000`, `0x200`, `0x200000`, `0x1`, `0x2`, `0x4`, `0x40`, `0x200`, `0x20000`, `0x4` |  | unknown | `DDSD_*`; `DDSCAPS2_*`; `DDPF_*`; `D3D10_RESOURCE_MISC_TEXTURECUBE`; `dds.h`; `d3d10.h`; `0x141db926b`; `0x141db927c`; `0x141db928a` |
| `:109-129,156-159` — `4,8,12,…,140` |  | unknown | `DDS_HEADER`; `DXT10`; `dds.h`; `docs\anno1800\readers\DDS-READER.md` |
| `:251,255,259,263` — `0x41`, `0x40`, `32`, `24`, `8` |  | unknown | `0x141db9601`; `0x40/0x20`; `0x141db9612`; `0x18`; `0x141db9623`; `0x8`; `0x141db9633` |
| `:134-137,143,160` — `1` |  | unknown | `dds.h`; `0x141db92ff` |
| **2.9 `IslandEditor.Dds\DdsFormatTables.cs`** | | | |
| `:16-135` — `0..118` |  | unknown | `DXGI_FORMAT`; `dxgiformat.h` |
| `:144-199` — `0..199` |  | unknown | `D3DFORMAT`; `d3d9types.h`; `MAKEFOURCC` |
| `:206-220` — 14 FourCC strings |  | unknown | `dwFourCC`; `dds.h`; `d3d9types.h`; `ATI1/BC4U/ATI2/BC5U` |
| `:244-249` — `0..4` |  | unknown | `D3D10_RESOURCE_DIMENSION`; `d3d10.h` |
| `:284-325` — engine enum per DXGI |  | unknown | `EngineAcceptsDxgi`; `0x141db9090` |
| `:335-379` — 45 dwords |  | unknown | `EngineFormatToDxgi`; `DAT_1451f5920`; `0x51F4F20` |
| **2.10 `IslandEditor.Dds\Program.cs`** | | | |
| `:20` — `"maindata"` |  | unknown | `"maindata/file.db"`; `0x1450551f8`; `maindata` |
| `:23` — `20000` |  | unknown |  |
| `:329` — `1024^3` |  | unknown |  |
| **3. Values deliberately **not** invented** | | | |
| `HeightPageTerrainDecoder.Decode` — a band has no `ScaleFactor`/`QuantBits` **and** the band index is outside the 3-entry engine table |  | unknown | `HeightPageTerrain.Omissions`; `RenderOmission`; `Describe()` |
| `HeightPageTerrainDecoder.ReadScaleFactor` — a present field is not a positive finite number, or has an unsupported width |  | unknown | `InvalidOperationException` |
| `DdsHeader.Classify` — DXGI/FourCC/mask vocabulary cannot name the format |  | open | NOT FOUND |
| `DdsHeader.Classify` — non-contiguous mask, or mask total > `dwRGBBitCount` |  | open | NOT FOUND |
| **4. Documentation defect found while measuring (not a code change)** | | | |
| `docs\anno1800\engine\ENGINE-BOOT-ORDER.md` §8 says the RDA directory entry is… |  | open | `maindata\data0.rda`; `maindata\data1.rda`; `data1.rda`; `+0x220`; `1526811513`; `data0.rda`; 57,000 |
| `RdaDirectory.ReadEntry` has always used. The code was **not** changed; the doc line shoul… |  | open | 57,294 |
| **5. Verification runs** | | | |
| 4. `SequenceCore.exe --height-page` on three shipped `.ctt` pages extracted from the live… |  | unknown | `moderate_3rdparty06_01`; `0x2`; `0x3`; `colony02_3rdparty10_01`; `10x10`; `2048/q6`; `1024/q7`; `512/q8`; `QuantBits`; `0x1451fd3c8` |
| **6. Top 15 — removed or proved** | | | |
| 10. `0x71C71C71`, `0x343FD`, `0x269EC3`, `>>16`, `&0x7FFF` — `MOV ECX` at file `0x6B095`,… |  | fixed | `rand()` |
| 11. `0xFFFFFFFE/0xFFFFFFFD`, footer word `8`, table offsets `16/12`, minimum `32` — FileDB… |  | fixed | `checksum.db`; `file.db`; `0x50547DA`; `0x50547F8`; `0x5054758` |
| 14. DDS `0x20534444`, `124`, `32`, `20`, `148`, all `DDSD_*`/`DDPF_*`/`DDSCAPS2_*` flags —… |  | fixed | `dds.h`; `0x141db90f7..0x141db9633` |
| **7. Open** | | | |
| `HeightPageTerrain.Omissions` is populated and printed by… |  | unknown | `HeightPageTerrainDecoder.Describe`; `IslandEditor.Viewer\TerrainHeightPages.cs`; `IslandEditor.Sequence`; `RenderOmission` |
| `DdsHeader` still reads the `DDS_HEADER` fields through numeric offsets (`bytes[76..]`, …)… |  | unknown | `dds.h`; `docs\anno1800\readers\DDS-READER.md`; `GameFileDatabase`; `ArchiveFiles`; `file.db`; `maindata/…`; `…\maindata`; `ArchiveNames` |
| `FileDbSchema.Parse` matches the element names of **our own embedded schema XML** (`Field`… |  | unknown | `Document`; `XmlName`; `Path`; `Type`; `List`; `SizeField` |

## 8.5. History — hardcode audit Sequence, 2026-11-07 (`audit/HARDCODE-SEQUENCE.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **neutral** — identity for missing data (0 / 1 / identity), now printed as `NOT FOUND`/`RenderOmission` |  | open | NOT FOUND |
| **Verification** | | | |
| `--boot`: `checksum.db ... 32 B` (now read from the file, not typed) and the same user-con… |  | unknown |  |
| `--island-origin colony01_m_06`: bundle and all 417 pages in `data24.rda`, 0 pages in a la… | docs\anno1800\engine\ARCHIVE-ORDER.md:131-134 | unknown |  |
| **Fixed** | | | |
| `Program.cs:102-103` — `page.Archive >= 22` | Program.cs:102-103, docs\anno1800\engine\ARCHIVE-ORDER.md:26-28 | fixed | `data22+`; `file.db`; `ArchiveFiles` |
| `Program.cs:192-226` — `file.Archive >= 22` | Program.cs:192-226 | fixed | `--latest-audit`; `.a7m`; `file.db` |
| `Program.cs:629-630` — `Bin/Win64/Anno1800.exe` | Program.cs:629-630, GameProfiles.cs:20 | fixed | `install.Profile.Install.ExecutableUnder(gameFolder)`; `Verify()`; `ExecutableMissing`; `Directory.Exists` |
| `StreamingSequence.cs:64-65` — `Bin/Win64/Anno1800.exe` | StreamingSequence.cs:64-65, GameProfiles.cs:20 | fixed | `Program.cs` |
| `StreamingSequence.cs:105-106` — `bootRead == 3`, `"{bootRead}/3"` | StreamingSequence.cs:105-106 | fixed | `bootDocuments.Length` |
| `StreamingSequence.cs:133` — `nested.Files.Count == 2` | StreamingSequence.cs:133, docs\anno1800\island\ISLAND-PAGES.md:15 | fixed | `.a7m` |
| `GameBootSequence.cs:90` — `Documents\Anno 1800\config\engine.ini` | GameBootSequence.cs:90, EngineIni.cs:9-11,50-54 | fixed | `EngineIni.cs:9-11,50-54`; `EngineIni.DefaultPath` |
| `GameArchiveFiles.cs:91-96` — `32, 32` | GameArchiveFiles.cs:91-96 | fixed | `checksum.db` |
| `SessionAudit.cs:35,44,86` — `GameProfiles.Anno1800.FileDb` | SessionAudit.cs:35,44,86 | fixed | `.a7tinfo`; `.a7minfo`; `GameInstall.Detect(gameFolder).Profile.FileDb` |
| `NameCatalog.cs:39,57` — `GameProfiles.Anno1800.FileDb` | NameCatalog.cs:39,57 | fixed |  |
| `IslandRenderDependencies.cs:21` — `data/config/game/camera.xml` (`CameraConfigPath`) | IslandRenderDependencies.cs:21, GameProfiles.cs:20, docs\anno1800\engine\ENGINE-SEQUENCE-CONFIG.md:62 | fixed | `0x1450e0d30`; `profile.Paths.GamePath(profile.Paths.CameraFile)` |
| `HeightFieldCheck.cs:253-275` — silent `return 1f` | HeightFieldCheck.cs:253-275 | fixed | NOT FOUND — `NodeSizeWS` |
| `HeightFieldCheck.cs:204-210` — `127.9f, 127.9f` | HeightFieldCheck.cs:204-210 | fixed | `mapWidth/mapHeight`; `CoarseHeightSampler.TexelsPerWorldUnit` |
| `SequenceVerification.cs:51-56` — `unitScale != "0"`, `mapWidth != "0"` | SequenceVerification.cs:51-56 | fixed | `"0.000000"`; `"0.0"` |
| `IslandSceneLoader.cs:59` — `/4 resolved` | IslandSceneLoader.cs:59, Core\Models\IslandPreviewAssets.cs:25 | fixed | `IslandPreviewAssets.Preference`; `IslandPreviewAssets.Preference.Length` |
| `IslandSceneLoader.cs:96-118` — `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage` | IslandSceneLoader.cs:96-118, Core\Models\IslandPreviewAssets.cs:17-23 | fixed | `MapImagePngPattern` |
| `IslandSceneLoader.cs:134-136,176-178` — `?? 0f`, `?? 0` | IslandSceneLoader.cs:134-136,176-178 | fixed | NOT FOUND — `UnitScale`; `GridWidth/Height`; `OrNeutral(...)`; `:691` |
| `IslandCorpus.cs:46,72,108-109,126-128` — `?? 0f`, `?? 0` | IslandCorpus.cs:46,72,108-109,126-128 | open | NOT FOUND |
| `IslandPlacementAssets.cs:328,416,443` — alpha `1f` for a three-component colour | IslandPlacementAssets.cs:328,416,443 | open | `Vector4.One` |
| `IslandDump.cs:174-190` — `128`, offsets `12/16/84`, `"DDS "` | IslandDump.cs:174-190, src\IslandEditor.Dds\DdsHeader.cs:24 | fixed | `:116-117`; `:122`; `0x80`; `0x141db9179` |
| **Kept and proven** | | | |
| **Binary-format constants** | | | |
| `IslandPages.cs:56` — `HeaderSize = 8` | IslandPages.cs:56, IslandPages.cs:46-52 | unknown | `_CTT` |
| `IslandPages.cs:59` — `_CTT` | IslandPages.cs:59 | unknown |  |
| `IslandPages.cs:176-184` — `NuggetVertexCodec.Stride`, `2` | IslandPages.cs:176-184 | unknown | `0x141ddf2dd`; `0x141ddf2e3`; `0x141cf8770`; `Measure` |
| `IslandPages.cs:219-299` — v1 `u16 id`, v2/3 `int32 size + int32 id`, `0x8000` attribute flag, 7-bit length | IslandPages.cs:219-299 | unknown | `FileDbDocument`; `:206-211` |
| `IslandSceneLoader.cs:25` — `PropIndexSize = 4` | IslandSceneLoader.cs:25 | unknown | `PropGrid/Instances/None/Index` |
| `IslandSceneLoader.cs:643` — `>> 3`, `& 7`, `1` | IslandSceneLoader.cs:643 | unknown | `HasMeshArray`; `:617-643` |
| `IslandSceneLoader.cs:744-757` — `4`, `1` | IslandSceneLoader.cs:744-757 | unknown | `Int`; `Single`; `Bool` |
| `IslandPlacementAssets.cs:163,201,270,275` — `24`, `32` | IslandPlacementAssets.cs:163,201,270,275 | unknown |  |
| `IslandCatalog.cs:80-82` — `4`, `8` | IslandCatalog.cs:80-82 | unknown | `MapSize`; `.a7minfo` |
| `SessionAudit.cs:207-215` — `8`, `1`, `4` | SessionAudit.cs:207-215 | unknown | `.a7tinfo` |
| `IslandDump.cs:181` — `BaseLength = 128` | IslandDump.cs:181 | fixed |  |
| `Program.cs:483-494` — `/256f`, `+32768` | Program.cs:483-494, HeightFieldCheck.cs:16-23 | unknown | `CoarseHeightSampler`; `0x141dd8730` |
| `HeightFieldCheck.cs:137` — `+128f`, `*256f` | HeightFieldCheck.cs:137 | unknown |  |
| `HeightFieldCheck.cs:200-201` — `1/256`, `2` | HeightFieldCheck.cs:200-201 | unknown | `0x141dd8730` |
| `StreamingSequence.cs:55` — `Version is 2 or 3` | StreamingSequence.cs:55 | unknown | `file.db`; `GameFileDbFormat`; `[1,2,3]`; `GameFileDatabase` |
| **Shipped names, paths and schema fields** | | | |
| `GameBootSequence.cs:36` — `benchmark.rda` | GameBootSequence.cs:36 | unknown | `0x1400e0f28`; `0x1450552e0` |
| `IslandRenderDependencies.cs:20` — `data/graphics/effects/noise/blue_noise_32_0.dds` | IslandRenderDependencies.cs:20 | unknown | `0x14520a9c0` |
| `IslandRenderDependencies.cs:94-103` — 7 `*Texture` slots | IslandRenderDependencies.cs:94-103, docs\anno1800\reference\testings\TERRAIN-MATERIAL-SET.md:19-28 | unknown |  |
| `IslandSceneLoader.cs:542-546` — `DiffuseFileName`, `HeightFileName`, `SpecFileName`, `NormalFileName` | IslandSceneLoader.cs:542-546, docs\anno1800\engine\TERRAIN-BAKE.md:233-236 | unknown |  |
| `IslandSceneLoader.cs:405-417` — `graphics`, `config`, `shaders`, `sessions` | IslandSceneLoader.cs:405-417 | unknown | `RegionOf` |
| `IslandSceneLoader.cs:261,428,434,454,461` — `data/` | IslandSceneLoader.cs:261,428,434,454,461 | unknown | `GamePathTable.DataFolder`; `"data"` |
| `GameIsland.cs:15` — `meshes` / `normalmaps`, `.tmc` / `.ctt`, `_gamedata` | GameIsland.cs:15 | unknown | `docs\anno1800\island\ISLAND-PAGES.md` |
| `IslandAssetIndex.cs:85-135` — depth `+1/+2/+3/+5` | IslandAssetIndex.cs:85-135 | unknown | `assets.xml`; 8,802 |
| `IslandAssetIndex.cs:191` — `variation % files.Count` | IslandAssetIndex.cs:191 | unknown |  |
| `IslandPlacementAssets.cs:696` — five `c(?:Model\\|Prop)(?:Diff\\|Normal\\|Metallic)Tex` keys | IslandPlacementAssets.cs:696 | unknown | 4.10 |
| `GameDataTree.cs:44`, `ManagerCatalog.cs:71` — `GameSessionManager/` | GameDataTree.cs:44, ManagerCatalog.cs:71 | unknown | `gamedata.data` |
| `IslandCatalog.cs:74,93` — `.a7minfo`/`.a7m`/`.a7me`, `EditorFile`, `FileVersion` | IslandCatalog.cs:74,93 | unknown |  |
| `GameArchiveFiles.cs:92`, `GameBootData.cs:47-59` — `file.db`, `checksum.db`, `assets.xml`, … | GameArchiveFiles.cs:92, GameBootData.cs:47-59, GameFileDatabase.cs:40, GameFileChecksum.cs:43-44 | unknown |  |
| `IslandPacker.cs:43-260` — `package.xml`, `.prp`→`.brp` | IslandPacker.cs:43-260 | unknown | `docs\anno1800\engine\ENGINE-STREAMING.md`; `IslandPacker` |
| **Viewer / loader / audit rules** | | | |
| `StreamingSequence.cs:29` — `8 MiB` page budget | StreamingSequence.cs:29, docs\anno1800\engine\ENGINE-STREAMING.md:252-259 | unknown | `RenderProvenance.DeclareBudget` |
| `StreamingSequence.cs:37` — `1 MiB` copy chunk | StreamingSequence.cs:37, RdaMemberReader.cs:12 | unknown | 1048576 |
| `StreamingSequence.cs:189` — `+1 MiB` | StreamingSequence.cs:189 | unknown |  |
| `GameBootSequence.cs:31` — `8 MiB` retain limit | GameBootSequence.cs:31 | unknown |  |
| `GameArchiveFiles.cs:19,21` — `.rdaindex`, `500` | GameArchiveFiles.cs:19,21 | unknown |  |
| `GameArchiveFiles.cs:142,158` — `1048576` | GameArchiveFiles.cs:142,158 | unknown |  |
| `IslandGeometryAudit.cs:53` — `1e-3f` | IslandGeometryAudit.cs:53 | unknown |  |
| `IslandGeometryAudit.cs:56` — `VertexPageBudget = 4` | IslandGeometryAudit.cs:56 | unknown |  |
| `IslandGeometryAudit.cs:496-499` — `±1f` | IslandGeometryAudit.cs:496-499 | unknown |  |
| `IslandPlacementAssets.cs:31` — `MaxChainFiles = 64` | IslandPlacementAssets.cs:31 | unknown |  |
| `IslandPlacementAssets.cs:203,218` — `1e-8f` | IslandPlacementAssets.cs:203,218 | unknown |  |
| `IslandGeometryAudit.cs:163,171,265,294,299,460` — `Take(40/5/3/1)` | IslandGeometryAudit.cs:163,171,265,294,299,460 | unknown |  |
| `IslandCorpus.cs:208`, `IslandPacker.cs:240,254`, `LinkageAudit.cs:159`, `ManagerCatalog.cs:114`, `SessionAudit.cs:143`, `Program.cs:227,331… — `Take(100/200/15/3/20/8)`, `25000` | IslandCorpus.cs:208, IslandPacker.cs:240,254, LinkageAudit.cs:159, ManagerCatalog.cs:114, SessionAudit.cs:143, Program.cs:227,331,704, IndexAudit.cs:57 | unknown | `Program.cs:227,331,704` |
| `IslandGeometryAudit.cs:312-313` — `(width − 1) / 2` | IslandGeometryAudit.cs:312-313 | unknown | `MapSize`; `:38-39` |
| `IslandGeometryAudit.cs:408-422` — second int32 of `WorldSize` | IslandGeometryAudit.cs:408-422 | unknown |  |
| `HeightFieldCheck.cs:204` — `MapSize(128, 1f) → 257` | HeightFieldCheck.cs:204 | unknown |  |
| `HeightFieldCheck.cs:224-226` — `0.5f`, `0.12f`, `0.38f` | HeightFieldCheck.cs:224-226 | unknown | `(int)(2x+0.5)`; `1/TexelsPerWorldUnit` |
| `Program.cs:780` — `>= 16` | Program.cs:780 | unknown |  |
| **Neutral identities (now printed)** | | | |
| `IslandSceneLoader.cs:691-699` — `0` / `0f` | IslandSceneLoader.cs:691-699 | open | NOT FOUND |
| `HeightFieldCheck.cs:261-275` — `1f` | HeightFieldCheck.cs:261-275 | open | NOT FOUND |
| `IslandCorpus.cs:108-109,126-128` — `NOT FOUND` CSV cell + count | IslandCorpus.cs:108-109,126-128 | open | NOT FOUND |
| `IslandGeometryAudit.cs:187-190,360-370` — `?? 0` / `?? 0f` | IslandGeometryAudit.cs:187-190,360-370 | unknown | `SilentDefaultFields`; `:99-114`; `:202-205` |
| `IslandPlacementAssets.cs:443` — alpha `1` | IslandPlacementAssets.cs:443 | unknown |  |
| `IslandPlacementAssets.cs:376-430` — `Vector3.One`, `Quaternion.Identity`, `Vector4.One` | IslandPlacementAssets.cs:376-430 | open | `missingScale`; `missingOrientation`; `malformed*`; `IslandGameObject.Read`; `Floats.Scale/Quaternion` |
| `GameIslandPage` / `GameSourceEntry` — `Archive = -1` |  | unknown | `file`; `resident` |
| **Not changed, and why** | | | |
| `Program.cs` `--doc*` probes still use `GameProfiles.Anno1800.FileDb`: they decode one fil… |  | unknown | `SessionAudit`; `NameCatalog` |
| `Path.Combine(gameFolder, "maindata")` appears in the CLI entry points. `maindata` is the… | GameProfiles.cs:20 | unknown | `GameInstallEvidence.ArchiveFolder`; `IslandSceneLoader.RegionOf`; `data/config/...` |
| `docs\anno1800\engine\ARCHIVE-ORDER.md:73` still quotes `islands with pages in data22+ (pa… | docs\anno1800\engine\ARCHIVE-ORDER.md:73 | unknown |  |
| `--latest-audit` now prints the data-derived metric (`98` on this install: pages in an arc… |  | fixed | `GameBootData.Summary()`; `engine.ini`; `file.db`; `benchmark.rda` |
| **Behaviour changes to be aware of** | | | |

## 8.6. History — hardcode audit, other viewer files, 2026-11-07 (`audit/HARDCODE-VIEWER-REST.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Scope: every `src/IslandEditor.Viewer/*.cs` **except** `Dx12Viewer.cs`, `Terrain.cs`,… |  | unknown | `TerrainMaterialColors.cs`; `TintAtlas.cs`; `Program.cs`; `ViewerApp.cs`; `Water.cs`; `PropModels.cs`; `PlacementGraphic.cs`; `RdmMesh.cs`; `PropDescriptor.cs`; `PropTerrainHeight.cs`; `ObjectConfig.cs`; `TerrainHeightPages.cs`; `TerrainNormals.cs`; `TerrainGritMap.cs`; `SkyPass.cs`; `ShadowPass.cs`; `SkyAtmosphere.cs`; `AmbientSettings.cs`; `Camera.cs`; `EngineCameraPreset.cs`; `EngineQualitySettings.cs`; `DdsTexture.cs` |
| `GpuTextureDecode.cs`, `ShippedPost.cs`, `BloomSettings.cs`, `EyeAdaptationSettings.cs`,… |  | unknown | `ColorGradingLut.cs`; `SkyCube.cs`; `FailureMarkers.cs`; `SoftwareRasterizer.cs`; `Probe.cs`; `TextOverlay.cs`; `PngWriter.cs`; `DebugLog.cs`; `Win32Window.cs`; `\d+\.\d+f`; `"data/…"`; `Vector3.One/Zero` |
| **1. Fixed — invented or silently-defaulted values** | | | |
| 1 — `SoftwareRasterizer.cs:20` | SoftwareRasterizer.cs:20, SkyPass.cs:568, SoftwareRasterizer.cs:38 | fixed | `Dx12Viewer.ClearColor`; `(140,173,209)`; `(0,0,0)`; `--software` |
| 2 — `SoftwareRasterizer.cs:80` | SoftwareRasterizer.cs:80, GameProfiles.cs:69 | fixed | INFERRED — `game.sea_level_world_metres`; `GameEngineConstants.SeaLevelWorldMetres` |
| 3 — `Camera.cs:38-43` | Camera.cs:38-43, docs/anno1800/archive/HARDCODE-SWEEP.md:70, ViewerApp.cs:19-40, Camera.cs:106,125 | fixed | `camera.xml`; `Frame()`; `Camera.cs:106,125`; 0.875; 0.55; 100000 |
| 4 — `Camera.cs:26`, `EngineCameraPreset.cs:88-89` | Camera.cs:26, EngineCameraPreset.cs:88-89 | fixed | `±1.5533f`; `<Preset>`; `OrbitCamera.PitchLimit`; `EngineCameraPreset`; `±OrbitCamera.PitchLimit` |
| 5 — `TerrainGritMap.cs:62,65` | TerrainGritMap.cs:62,65, TerrainGritMap.cs:226-236 | fixed | `GritMapWidth/GritMapHeight`; `GritMap2/width/height`; `Bc5TexelsPerBlock`; `Bc5BlockBytes` |
| 6 — `ObjectConfig.cs:33` | ObjectConfig.cs:33 | fixed |  |
| 7 — `ObjectConfig.cs:259-266` | ObjectConfig.cs:259-266 | fixed | `.cfg`; `DIFFUSE_ENABLED`; `moderate_3rdparty06_01` |
| 8 — `PropDescriptor.cs:112,148-153` | PropDescriptor.cs:112,148-153 | fixed | `.prp`; `<Material>`; `cDiffuseColor` |
| 9 — `PropModels.cs:100,106,168` | PropModels.cs:100,106,168 | fixed | `PropMaterial.Default`; `.prp`; `<Material>`; `propsWithoutMaterial` |
| 10 — `SkyAtmosphere.cs:400-419` | SkyAtmosphere.cs:400-419, AmbientSettings.cs:276 | fixed | NOT FOUND — `AmbientSettings.Parse` |
| 11 — `EngineQualitySettings.cs:249-275,430` | EngineQualitySettings.cs:249-275,430, enginesettings/default.xml:3-77 | fixed | NOT FOUND — `d[0]..d[4]`; `<LOD0>..<LOD4>`; `<LODn>`; `SortedDictionary<int,float>`; `Describe` |
| 12 — `EngineQualitySettings.cs:176` | EngineQualitySettings.cs:176 | fixed | `FUN_141e50380`; `NotDrawnLevel` |
| 13 — `EngineQualitySettings.cs:430` | EngineQualitySettings.cs:430 | fixed | INFERRED — `TierOrder[tier]`; `TierOrder`; `:398`; `QualityLevelN` |
| 14 — `GpuTextureDecode.cs:39-45` | GpuTextureDecode.cs:39-45 | fixed | `64×64` |
| 15 — `PlacementGraphic.cs:41` | PlacementGraphic.cs:41, desktopmodels.py:23 | fixed | `PROP`; `docs/anno1800/preview/PREVIEW-MODULE-INVENTORY.md`; `Resolve` |
| **2. Kept — shipped value with a citation** | | | |
| `ShadowPass.cs:43` — `MapSize 2048` | ShadowPass.cs:43 | kept | `141e9da70`; `141ea05d0` |
| `ShadowPass.cs:56` — `ShadowNearPlane 1.0` | ShadowPass.cs:56, shadow.fx:449 | kept |  |
| `ShadowPass.cs:59` — `ShadowFarPlane 800.0` | ShadowPass.cs:59, shadow.fx:450 | kept |  |
| `ShadowPass.cs:65` — `LightSpaceZPadding 10.0` | ShadowPass.cs:65, shadow.fx:433 | kept | `:439-440` |
| `ShadowPass.cs:72` — `DepthBiasCoefficient 0.0004` | ShadowPass.cs:72, functions_shadow.fxh:312 | kept |  |
| `ShadowPass.cs:79` — `MaxShadowDistanceWS 500.0` | ShadowPass.cs:79, functions_shadow.fxh:12 | kept |  |
| `ShadowPass.cs:86` — `CascadeOverlapFactor 1.1` | ShadowPass.cs:86, functions_shadow.fxh:23 | kept |  |
| `ShadowPass.cs:97,100` — `44` / `56` B strides | ShadowPass.cs:97,100 | kept | `Dx12Viewer`; `:1646-1652`; `:1780-1789` |
| `SkyPass.cs:347` — `cloudIntensity 2.0` | SkyPass.cs:347, sky.fx:228 | kept |  |
| `SkyPass.cs:82` — `Bc3BlockBytes 16` | SkyPass.cs:82 | kept |  |
| `SkyPass.cs:22-24` HLSL — `0.0001`, `2.2`, `4.0`, `0.3`, `16.0`, `30.0`, `64.0`, `0.86`, `1.2`, `2.5`, `3.0`, `0.8`, `0.5` | SkyPass.cs:22-24 | fixed | `sky.fx`; `include/functions_sky.fxh`; `functions_scattering.fxh`; `file:line` |
| `SkyAtmosphere.cs:32` — `ScalarGraphGrey 0.627451` | SkyAtmosphere.cs:32, moderate_global_03.xml:153-157 | kept |  |
| `AmbientSettings.cs:74` — `Gamma 2.2` | AmbientSettings.cs:74 | kept | `DAT_14550da78` |
| `AmbientSettings.cs:324-327` — `Sunrise 0.25`, `Sundown 0.75`, `DipHalfWidth 1/13`, day/dawn/night indices | AmbientSettings.cs:324-327, functions_pbr_lighting.fxh:21-36 | kept | `PrefilteredCubeSelection.Select` |
| `ObjectConfig.cs:33` — `DiffuseDisabledValue 0.5` | ObjectConfig.cs:33, include/model_common.fxh:325,361 | kept | `DIFFUSE_ENABLED=0`; `include/model_common.fxh:325,361` |
| `ObjectConfig.cs:36` — `ModelAlphaRef 0.3` | ObjectConfig.cs:36, include/model_materials.fxh:39 | kept |  |
| `ColorGradingLut.cs:21` — `Size 32` | ColorGradingLut.cs:21, Dx12Viewer.cs:3243 | kept | `0,0)-(1024,32)`; `Texture3D` |
| `ShippedPost.cs:92` — `BlueNoiseSize 32` | ShippedPost.cs:92, constants.fxh:11 | kept |  |
| `ShippedPost.cs:89` — `BlueNoisePath` | ShippedPost.cs:89 | kept | `IslandRenderDependencies.BlueNoisePath`; `0x14520a9c0` |
| `FailureMarkers.cs:37` — `ConfigPath` | FailureMarkers.cs:37 | kept | `engine.ini`; `Debugging/FailureConfigFileName` |
| `DdsTexture.cs:19,44-45,52-56` — `128`, `0x20534444`, `0x30315844`, DXGI 70-84, `DXT1/3/5/ATI1/ATI2` | DdsTexture.cs:19,44-45,52-56 | kept | `0x141db9090`; `:336-343` |
| `EngineQualitySettings.cs:69` — `[20,60,140,200,400]` | EngineQualitySettings.cs:69 | open | NOT FOUND — `0x141C720F0` |
| `EngineQualitySettings.cs:398` — `TierOrder` names | EngineQualitySettings.cs:398 | open | INFERRED — `QualityLevel0..4` |
| `PropTerrainHeight.cs:49` — `"Terrain/CoarseHeightMap"` | PropTerrainHeight.cs:49 | kept | `rd3d`; 0x141dd6890 |
| `TerrainHeightPages.cs:33-34` — `PageSize + 2·Border` | TerrainHeightPages.cs:33-34 | kept | `Terrain/PageSize`; `Terrain/HeightPageBorderTexels`; `FUN_141dd4610`; 4995; 4996 |
| **3. Kept — viewer rule or neutral identity (labelled, never content)** | | | |
| `Camera.cs:27-29` — `OrbitSensitivity 0.008`, `ZoomStep 0.88`, `Damping 14` | Camera.cs:27-29 | kept |  |
| `Camera.cs:132-133` — `radius·0.02 / 0.25`, `radius·20 / 100` | Camera.cs:132-133, ViewerApp.cs:30,35 | kept | `camera.xml`; `ViewerApp.cs:30,35` |
| `Camera.cs:162` — `FitDistance` floor `2f` | Camera.cs:162 | kept |  |
| `Camera.cs:201,210` — `NearPlane` `0.02 / 0.01 / 0.05`; `FarPlane` `×10`, `+6·r` | Camera.cs:201,210, constants.fxh:218 | kept | `cProjDesc` |
| `Camera.cs:152` — `HeightToDistanceScale` floor `0.05` | Camera.cs:152 | kept | `Height/cos(pitch)` |
| `EngineCameraPreset.cs:53` — `GamePath "data/config/game/camera.xml"` | EngineCameraPreset.cs:53 | kept | `GamePathTable.CameraFile`; `DataFolder`; `Load`; `Program.cs` |
| `EngineCameraPreset.cs:82` — shipped `Height/Pitch/Fov/MinPitch/MaxPitch` | EngineCameraPreset.cs:82 | kept | `0x140b502e0` |
| `SkyPass.cs:735-736` — sphere `48×24` | SkyPass.cs:735-736 | kept |  |
| `SkyPass.cs:830` — dummy cube `4×4 BC3` | SkyPass.cs:830 | kept | `cSkyParams` |
| `SkyAtmosphere.cs:257-280` — `RelativeCameraHeight 0`, `CameraHeightFactor 1`, `SunCosOuterAngle 0`, `SunFalloff 1`, `SunFactor 0`, `Factor 0`, `TimeOfDay (t,1,0,0)`, `DayNight (0,0,1,0)` | SkyAtmosphere.cs:257-280 | kept | `RenderOmission`; `ReportOmissions`; `:302-304` |
| `AmbientSettings.cs:85` — `variance ?? Vector3.One` | AmbientSettings.cs:85 | open |  |
| `AmbientSettings.cs:374` — `LightingGraph.Evaluate` empty → `Vector3.One` | AmbientSettings.cs:374 | open |  |
| `PropDescriptor.cs:112-116,206` — `cDiffuseColor ?? 1`, `cAlphaRef ?? 0`, `cEmissiveColor ?? 0`, `PropMaterial.Default` | PropDescriptor.cs:112-116,206 | open |  |
| `ObjectConfig.cs:111,153-159,197-212` — `DefaultMaterial`; `Position/Scale ?? 0/1`, `Rotation ?? identity`; identity when no `ORIENTATION_TRANSFORM` | ObjectConfig.cs:111,153-159,197-212 | kept | `MODEL`; `PROP`; `PlacementGraphic` |
| `PropModels.cs:445,476` — `1e-6f` | PropModels.cs:445,476 | kept |  |
| `RdmMesh.cs:107-116,312` — storage/semantic enums (`3/5/6/7`, `0..4`), index elementType default `3` | RdmMesh.cs:107-116,312 | open | `FUN_144286700:5037-5055` |
| `RdmMesh.cs:579-581,605-608` — `2f/255f - 1f` | RdmMesh.cs:579-581,605-608 | open | UNKNOWN — 0.876; 0.639 |
| `TerrainNormals.cs:61` — `TexelWorldSize = 1/TexelsPerWorldUnit` | TerrainNormals.cs:61 | kept | `CoarseHeightSampler.TexelsPerWorldUnit`; `DAT_14550d700` |
| `TerrainHeightPages.cs:370` — `missing.Count < 8` | TerrainHeightPages.cs:370 | open |  |
| `PropTerrainHeight.cs:53-57` — `(width−1)/2` | PropTerrainHeight.cs:53-57 | kept | `CoarseHeightSampler.TexelsPerWorldUnit` |
| `GpuTextureDecode.cs:37,45` — `Dx10HeaderBytes 148`, `SampleSize 256` | GpuTextureDecode.cs:37,45 | kept |  |
| `SoftwareRasterizer.cs:259` — `1/2.2` | SoftwareRasterizer.cs:259, include/functions.fxh:107-109, posteffect_aa_bloom.fx:465 | kept | `LinearToGamma` |
| `SoftwareRasterizer.cs:237` — `0.701/0.172/0.357/0.886` | SoftwareRasterizer.cs:237 | kept | `psTerrain`; `docs/anno1800/island/TINT-COMPOSITION.md` |
| `TextOverlay.cs:11-15` — atlas cells `12×22`, font `-18` | TextOverlay.cs:11-15 | kept |  |
| `PngWriter.cs:28-37` — PNG signature/IHDR bytes | PngWriter.cs:28-37 | kept |  |
| `DebugLog.cs:129,312-333` — `MaxLines 2048`, console sizes | DebugLog.cs:129,312-333 | kept |  |
| `Win32Window.cs:15-18,586-587` — `SW_*`, `IDC_ARROW`, `BLACK_BRUSH`, min track `640×360` | Win32Window.cs:15-18,586-587 | kept |  |
| `Probe.cs:81,92-97` — stride `NuggetVertexCodec.Stride`, `raw/256−128` | Probe.cs:81,92-97, functions_terrain_internal.fxh:8 | kept | 0x141ddecd0 |
| `BloomSettings.cs` / `EyeAdaptationSettings.cs` — none (all values read from the ambient document / constructor immediates) |  | kept | `EyeAdaptationSettings`; `FUN_141e83f50`; `BloomSettings`; `BloomBias/BloomBrightness/PostBlur` |
| `SkyCube.cs:23-25` — `DdsMagic`, `HeaderBytes 128`, `FourCcHalf 0x71` | SkyCube.cs:23-25 | kept |  |
| **4. Not changed, with reason** | | | |
| `EngineCameraPreset.cs:53` — shipped path duplicated from `GamePathTable.CameraFile` | EngineCameraPreset.cs:53 | unknown | `GameProfile`; `Load`; `Program.cs` |
| `ColorGradingLut.cs:21` — `Size` is a compile-time constant | ColorGradingLut.cs:21, Dx12Viewer.cs:3243 | unknown | `ColorGradingLut.Size` |
| `FailureMarkers.cs:189` — `Float()` returns `0f` for an unparsable shipped config value | FailureMarkers.cs:189 | open | NOT FOUND — `.rdm`; `Report` |
| `RdmMesh.cs:579` — packed-normal divisor `255` | RdmMesh.cs:579 | open | UNKNOWN — `RenderOmission` |
| **5. Verification** | | | |
| Screenshot `1,059,596 B`, `DX12 1280x720 non-clear 921,600/921,600 (100.0 %)`. |  | unknown |  |
| `--software` run (640×360):… |  | unknown | 230,400; 98,281 |
| **6. Files changed** | | | |
| `src/IslandEditor.Viewer/Rendering/SoftwareRasterizer.cs` — background neutral + `RenderOmission`; water Y from `GameEngineConstants.SeaLevelWorldMetres`; gamma citation |  | unknown |  |
| `src/IslandEditor.Viewer/Window/Camera.cs` — six start-state literals → named constants; duplicated Pitch/FOV removed; `PitchLimit` public; FitDistance floor comment |  | fixed |  |
| `src/IslandEditor.Viewer/Window/EngineCameraPreset.cs` — `±OrbitCamera.PitchLimit`; `GamePath` provenance comment |  | unknown |  |
| `src/IslandEditor.Viewer/Terrain/TerrainGritMap.cs` — BC5 format constants; texels-per-block derived from the shipped grids |  | unknown |  |
| `src/IslandEditor.Viewer/ObjectConfig.cs` — dead `DefaultDiffuseTexture` removed; `DIFFUSE_ENABLED` absent-key report |  | fixed |  |
| `src/IslandEditor.Viewer/PropDescriptor.cs` — missing `cDiffuseColor` report |  | open |  |
| `src/IslandEditor.Viewer/PropModels.cs` — props without `<Material>` counted + reported |  | unknown |  |
| `src/IslandEditor.Viewer/Environment/SkyAtmosphere.cs` — unparsable shipped number → `NOT FOUND` + neutral 0 |  | open | NOT FOUND |
| `src/IslandEditor.Viewer/Environment/EngineQualitySettings.cs` — document-driven LOD ladder; `NotDrawnLevel`; dynamic `Describe`; safe tier label |  | unknown |  |
| `src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs` — `SampleSize` labelled a viewer rule; stale 64×64 doc corrected |  | unknown |  |
| `src/IslandEditor.Viewer/PlacementGraphic.cs` — `MaxPropDepth` citation |  | unknown |  |
| `docs/anno1800/audit/HARDCODE-VIEWER-REST.md` — this file |  | unknown |  |

## 9.1. History — project audit Core and Formats, 2026-11-07 (`audit/PROJECT-AUDIT-CORE.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **0. Evidence actually used** | | | |
| shipped RDA bytes — `RdaConsole gameindex` / `read` / `find` / `filedb` / `filedb-roundtrip` over `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` |  | unknown | PROVEN |
| raw hex of archive headers — `[System.IO.File]` reads in PowerShell over `maindata\data0.rda`, `data8.rda`, all 38 archives |  | unknown |  |
| a shipped island bundle — `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` → `rd3d.data`, `gamedata.data` |  | unknown |  |
| decompiled corpus — `%TEMP%\opencode\annore\corpus\named.c` + `.index.tsv` (5,121 named functions) |  | unknown |  |
| repo docs that carry addresses — `docs/anno1800/island/HEIGHT-PAGE.md`, `docs/anno1800/engine/ENGINE-BOOT-ORDER.md`, `docs/anno1800/engine/ARCHIVE-ORDER.md`, `docs/anno1800/audit/AUDIT-MATERIAL… |  | unknown | `docs/anno1800/audit/AUDIT-MATERIALS.md` |
| **1. Verdict summary** | | | |
| `Formats\Archive` container (RDA V2.2, `file.db`, checksum) — **sound** — every structural constant checked against the shipped bytes; `checksum.db` verifies |  | unknown |  |
| `Formats\FileDb` (BBDom + schema application) — **sound** — byte-identical round-trip on shipped island documents; schema *types* are inferred from data, not from the engine (§4.1) |  | unknown |  |
| `Formats\Collections`, `Core\Collections` — **sound** — `[CompilerGenerated]` read-only wrappers (`ReadOnlyArray`/`ReadOnlyList`/`ReadOnlySingleElementList`), no game values |  | unknown |  |
| `Core\Games` profile tables — **mostly sourced** — the two paths in §2.1 resolve, the unknown profile values are `null` (NOT FOUND), and `DeclareLiterals` puts the remaining literals in the … |  | open | NOT FOUND |
| `Core\Data` terrain encodings — **mostly proven** (1/256 scale, 5-bit material packing, 16-byte vertex, 8/4/4 block words); two typed scales and two heuristics are not (§3.2–§3.5) |  | unknown |  |
| **2. Game data typed in — findings that can change a path or a number** | | | |
| **2.1 The two profile paths resolve** | | | |
| `UnderwaterHeightMap` is the shipped `…_quarter_0.dds` (the `_0` level of the split-mip la… |  | unknown | `PostEffectsFile`; `config/engine/posteffects/post/default.pfx`; 4,629 |
| `data/config/engine/underwater/underwater.xml` (1,788 B) names the source as… |  | unknown | `…underwater_heightmap_quarter.png`; `_0.dds` |
| The shader half of the `GameEngineTextureSet` comment is PROVEN:… | data/shaders/fx/water_ocean.fx:117-120, src\IslandEditor.Sequence\IslandSceneLoader.cs:209, src\IslandEditor.Viewer\PropModels.cs:157-166 | unknown | PROVEN — `foam01.psd`; `noise_tex_3_16.png`; `noise01.png`; `<stem>_0.dds`; `noise_3d.dds`; `.dds` |
| **2.2 `GamePathTable.MaterialSetFile` accepts a full path** | | | |
| `MaterialSetFile` returns a complete path unchanged and prefixes only a bare file name… | src/IslandEditor.Core/Games/GamePathTable.cs:108-112, Anno1800Island.Rd3d.xml:52 | unknown | `Terrain/MaterialSetFileName`; `data/config/engine/material_sets/<set>.xml`; `…Anno1800Island.Rd3d.xml:52` |
| **2.3 FileDB accepted versions** | | | |
| src\IslandEditor.Core\Games\GameProfiles.cs:12 — AcceptedVersions { 1, 2, 3 } — engine cod… | src\IslandEditor.Core\Games\GameProfiles.cs:12 | unknown |  |
| **2.4 `GameIslandFormats(2, 1)`** | | | |
| src\IslandEditor.Core\Games\GameProfiles.cs:23 — new GameIslandFormats(2, 1) — 2 is the sh… | src\IslandEditor.Core\Games\GameProfiles.cs:23 | open | UNKNOWN — `moderate_3rdparty06_01.a7m`; `tools\projects\RdaConsole\Program.cs`; `EncodeCtt`; `GameProfiles.DeclareLiterals` |
| **2.5 The provenance ledger covers the profile** | | | |
| `RenderProvenance` is the mechanism (`src\IslandEditor.Core\Data\RenderProvenance.cs:35`,… | src\IslandEditor.Core\Data\RenderProvenance.cs:35 | kept | `DeclareGame`; `DeclareProfile`; `DeclareBudget`; `DeclareConstant`; `RenderProvenance.Declare*`; `GameProfiles.DeclareLiterals` |
| (`GameProfiles.cs:48-91`) declares the rd3d word counts, sea level, `TERRAIN_BAKED_TEX_SIZ… | GameProfiles.cs:48-91 | kept | `TERRAIN_BAKED_TEX_SIZE`; `provenance.md` |
| **2.6 `ShaderID → family` table: honest about itself, still typed** | | | |
| src\IslandEditor.Core\Games\GameProfiles.cs:16-27 — 11 entries {0,1,2,6,7,8,9,14,16,17,18}… | src\IslandEditor.Core\Games\GameProfiles.cs:16-27, src\IslandEditor.Core\Games\GameObjectShaders.cs:5-8 | open | UNKNOWN — `<ShaderID>`; `.cfg`; `null`; `UnknownShader` |
| **2.7 `GameWaterFieldNames`** | | | |
| src\IslandEditor.Core\Games\GameProfiles.cs:30 — 5 "engine no file" field names + "cScatte… | src\IslandEditor.Core\Games\GameProfiles.cs:30 | unknown | `docs/anno1800/audit/INVENTED-AUDIT.md`; `docs/anno1800/engine/ENGINE-WATER.md` |
| **3. Typed values in `Core\Data` (encodings, strides, enums)** | | | |
| **3.1 PROVEN — do not re-audit** | | | |
| `TerrainHeightEncoding.cs:9` `MeshAndNormalUnitsPerRawStep = 0.00390625` (= 1/256) — `docs/anno1800/island/HEIGHT-PAGE.md:33` — the engine constant `DAT_14550d480 == 0x3b800000` = 1/256; `CoarseHeightSampler.cs:44` asserts it in `HeightFieldChec… | TerrainHeightEncoding.cs:9, docs/anno1800/island/HEIGHT-PAGE.md:33, CoarseHeightSampler.cs:44, HeightFieldCheck.cs:200 | kept |  |
| `TerrainHeightEncoding.cs:13` `MeshAndNormalRawWorldZero = 32768` — `docs/anno1800/island/HEIGHT-PAGE.md:132` `world = heightRaw/256 − 128` → raw 32768 is world 0 | TerrainHeightEncoding.cs:13, docs/anno1800/island/HEIGHT-PAGE.md:132 | kept |  |
| `TerrainMaterialPackEncoding.cs:11-15` 6 slots / 5 bits / 31 — `docs/anno1800/audit/AUDIT-MATERIALS.md` §4 unpacked `MaterialIDs2` independently (6×5-bit per u32) and matched the editor on 301/301 islands; measured here: `M… | TerrainMaterialPackEncoding.cs:11-15 | kept | 16,384; 65,536 |
| `NuggetVertexCodec.cs:14` `Stride = 16` — class comment records the proof (30,554-vertex page decodes to unit normals); consistent with `docs/anno1800/island/HEIGHT-PAGE.md` LOD-2 vertex count for the s… | NuggetVertexCodec.cs:14 | kept |  |
| `Rd3dBlockMapFormat` 8 / 4 / 4 words per block — **measured here** on `moderate_3rdparty06_01`: `GritMap2` 64×64×8 = 32,768 int16, `SlushMap` 64×64×4 = 16,384, `TintsMap` 128×128×4 = 65,536 — each exactly the … |  | kept |  |
| `GameIslandValidation.RequiredGameplayBlocks` (6 names) — **measured here**: all six are direct children of `GameSessionManager` in a shipped `gamedata.data` |  | kept |  |
| `ActiveMapGridMaskCodec` 32 cells/word — **measured here**: `Terrain/ActiveMap` 16×16 with `bits` = 64 B = `y |  | kept |  |
| **3.2 `RootUnitsPerCell = 8` — corroborated, but the name and the parameter names disagree** | | | |
| src\IslandEditor.Core\Data\ActiveMapGridMaskCodec.cs:10 — RootUnitsPerCell = 8 — game data… | src\IslandEditor.Core\Data\ActiveMapGridMaskCodec.cs:10 | open | INFERRED — `4096`; `ActiveMap`; `IsRootPointActive`; `IsWorldPointActive`; `rootX`; `rootY`; `src\`; 0.03125 |
| **3.3 `GameDataUnitsPerRawStep = 1/128` — no source** | | | |
| src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:11 — GameDataUnitsPerRawStep = 1f / 12… | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:11, ENGINE-ATMOSPHERE.md:441 | open | UNKNOWN — `docs\*.md`; `1/128`; `0.0078125`; `GameDataRaw`; `docs/anno1800/island/HEIGHT-PAGE.md` |
| `src\IslandEditor.Core\Games\GameEngineConstants.cs:7-9` to justify `SeaLevelWorldMetres =… | src\IslandEditor.Core\Games\GameEngineConstants.cs:7-9 | unknown |  |
| **3.4 Two encoding heuristics that guess instead of reporting** | | | |
| src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:178-214 — InferSampleEncoding — engine… | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:178-214 | unknown | `InferSampleEncoding`; `GameDataRawUInt16`; 49152; 8192 |
| (`:209-213`), so the `num4 > 0` test changes nothing. Per `AGENTS.md` the correct behaviou… |  | open | `Unknown`; `SampleToWorldHeight`; `ResolveCoarseHeightMapEncoding` |
| **3.5 Typed defaults for shipped fields** | | | |
| src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:169,171 — DefaultScaleFactor = 1f, De… | src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:169,171, docs/anno1800/island/HEIGHT-PAGE.md:127-128 | open | NOT FOUND — `HeightMap/Deltas/None/ScaleFactor`; `QuantBits`; `…Anno1800Island.HeightPage.xml`; `AGENTS.md`; `HeightPageTerrain.Reconstruct`; `:96` |
| **3.6 Editor-only defaults presented as if they were content** | | | |
| src\IslandEditor.Core\Data\RockSurfaceOptions.cs:4 — Strength 0.6, Frequency 8, Angle 90,… | src\IslandEditor.Core\Data\RockSurfaceOptions.cs:4, src\IslandEditor.Core\Data\TintDetailOptions.cs:4, Models\SurfaceDetailMaterial.cs:11, Models\SurfaceDetailState.cs:32 | open | NOT FOUND — 0.65 |
| **3.7 Enums that are pure viewer vocabulary (allowed)** | | | |
| `FileKind`, `GroundObjectKind`, `MeshPageWriteKind`, `GroundSplatCurve`, `GroundCoverageFi… |  | unknown | `GroundCoverageFilter`; `TerrainHeightSampleEncoding`; `MaterialMapStorageKind`; `GameRendererKind`; `GameId`; `ObjectShaderFamily`; `FileDbValueType`; `FileDbDocumentKind`; `Type="Int32"` |
| **4. Silent mis-parse risk** | | | |
| **4.1 Schema *types* are inferred from data, and the round-trip guard does not validate them** | | | |
| src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.*.xml:2-4 — "G… | src\IslandEditor.Formats\FileDb\FileDbDocument.cs:63, FileDbField.cs:151 | open | INFERRED — `workspace\filedb-port\infer-1800.txt`; `workspace\`; `diagnostics\`; `FileDbDocument.Read`; `FileDbField.Format`; `:213`; `:223` |
| OK gamedata.data: 685,240 bytes, 2,128,411 XML chars, 0 changed, 0 structural, content-ide… |  | unknown | `Int16`; `UInt16`; `UInt8`; `Int8`; 1,334,376; 2,614,890 |
| A wrong type is therefore silent in exactly the way `AGENTS.md` cares about — it changes e… | docs/anno1800/island/HEIGHT-PAGE.md:29-35 | open | `Terrain/CoarseHeightMap/map`; `Int16`; `0x141dd8730`; `docs\` |
| **4.2 `FileDbNames.NoneTagId = 1` / `NoneAttributeId = 32768`** | | | |
| src\IslandEditor.Formats\FileDb\FileDbNames.cs:7,9 and FileDbDocument.cs:158-166 — a node… | src\IslandEditor.Formats\FileDb\FileDbNames.cs:7,9, FileDbDocument.cs:158-166, GameFileDatabase.cs:43 | open | UNKNOWN — `GameFileDatabase`; `ListId`; `32768`; `FirstAttributeId`; `StringId`; `:44-45`; `None` |
| **4.3 `GameFileDatabase` resident-record interpretation** | | | |
| src\IslandEditor.Formats\Archive\GameFileDatabase.cs:310-316 — memory-resident records: Of… | src\IslandEditor.Formats\Archive\GameFileDatabase.cs:310-316, docs/anno1800/engine/ENGINE-BOOT-ORDER.md:304-310, RdaFileSystemReader.cs:60-92 | unknown | PROVEN — `Flags`; `ArchiveFileIndex`; `ResidentBufferIndex`; `data8.rda`; `flags=4` |
| **4.4 8 unidentified bytes in every 560-byte RDA directory record** | | | |
| src\IslandEditor.Formats\Archive\RdaDirectory.cs:22,24 and :113-121 — EntrySize 560 = path… | src\IslandEditor.Formats\Archive\RdaDirectory.cs:22,24 | open | UNKNOWN — `flags=4`; `flags=0` |
| **4.5 Entry path scan stops at the first zero *word** | | | |
| src\IslandEditor.Formats\Archive\RdaDirectory.cs:115-120 — path length = first index where (b[i] — b[i+1]) == 0, stepping 2 — engine code — sound, worth a note | src\IslandEditor.Formats\Archive\RdaDirectory.cs:115-120 | unknown |  |
| **5. Comments and docs that assert more than the code proves** | | | |
| **5.1 One wrong symbol name in an address citation** | | | |
| src\IslandEditor.Formats\Archive\GameFileDatabase.cs:147,179 — "CFileIO_LoadAndHash (0x140… | src\IslandEditor.Formats\Archive\GameFileDatabase.cs:147,179, GameFileDatabase.cs:182 | open | `%TEMP%\opencode\annore\corpus\named.c.index.tsv`; 0x14009c4b0 |
| **5.2 Three citations of documents that do not exist in the repo** | | | |
| src\IslandEditor.Core\Games\GameEngineConstants.cs:9 — "docs/GAME-WATER-REGIONS.md §6" — m… | src\IslandEditor.Core\Games\GameEngineConstants.cs:9, src\IslandEditor.Core\Games\GameEngineConstants.cs:16, src\IslandEditor.Core\Games\GameObjectShaders.cs:5 | open | `docs\`; `.md`; `Select-String`; `docs\*.md`; `GameEngineConstants.cs`; `SeaLevelWorldMetres`; `ShadowDepthBias*`; `TerrainBakedTexSize` |
| `MaxRiverFlowSpeed` as NOT FOUND and uses 0/null — so the three dangling citations are the… |  | open | NOT FOUND — `ENGINE-WATER.md`; `ENGINE-TERRAIN-SURFACE.md` |
| **5.3 `GamePathTable` is largely unread** | | | |
| Measured (grep for `.<Member>` outside `GamePathTable.cs`): `PostEffectsFile`, `PostEffect… |  | unknown | `PostEffectsPattern`; `ColorGradingPattern`; `SkyCubeFolder`; `TerrainMaterialsFolder`; `EngineGlobalsFile`; `SharedFolder`; `EngineTextures`; `ModdedIslandPoolFolder`; `AmbientGlobalFolder` |
| **5.4 Fallback index drops the four locale archives** | | | |
| src\IslandEditor.Core\Games\GameInstall.cs:15-21 (Archives()) + GameProfiles.cs:12 pattern… | src\IslandEditor.Core\Games\GameInstall.cs:15-21, GameProfiles.cs:12 | unknown | `data0…data33`; `de_de0`; `en_us0`; `fr_fr0`; `ru_ru0`; `file.db`; `ArchiveFiles` |
| `GameArchiveFiles.cs:73` uses `install.Archives()` only when `file.db` is absent, so the n… | GameArchiveFiles.cs:73 | unknown | `de_de0.rda` |
| **5.5 Unused constant** | | | |
| src\IslandEditor.Formats\FileDb\FileDbField.cs:62 — private const int ElementChars = 32 —… | src\IslandEditor.Formats\FileDb\FileDbField.cs:62 | unknown |  |
| **6. Decoders that the shipped data never exercises** | | | |
| src\IslandEditor.Formats\Archive\RdaStoredBytes.cs:9-32 (zlib inflate + decrypt branch) an… | src\IslandEditor.Formats\Archive\RdaStoredBytes.cs:9-32, RdaKeyStream.cs:9-13 | unknown | 0x71C71C71; 1908874353; 612,148 |
| `0` (plain) — 5,163 |  | unknown |  |
| `8` (deleted) — 606,981 |  | unknown |  |
| `file.db` record whose `Flags` carry bit 0/1 (not enumerated in this pass). Two consequenc… |  | unknown | `RdaKeyStream`; `rand()`; `ZipArchiveReader`; `System.IO.Compression.ZipArchive` |
| (`ZipArchiveReader.cs:47`) rather than a hand-written decoder, and it declares its four pi… | ZipArchiveReader.cs:47 | unknown |  |
| **7. UNKNOWN — do not fill in** | | | |
| `TerrainHeightEncoding.GameDataUnitsPerRawStep = 1/128` — grep `docs\*.md` for `1/128`, `0.0078125`, `GameDataRaw`; read `docs/anno1800/island/HEIGHT-PAGE.md` end to end (only 1/256 documented) |  | open | UNKNOWN |
| `NormalMapMeshLodLimit = 5` — counted `AllNormalMapLevels` (base + 4) and `Terrain/Levels` (8) in a shipped rd3d; read `docs/anno1800/island/HEIGHT-PAGE.md` LOD table (5 rows) |  | open | UNKNOWN |
| `ModInfoGameVersion = 7`, `IslandContainerGuid = "112140"` — the 34 shipped `modinfo.json` files; `docs\*.md`; grep `src\` for the literal |  | open | UNKNOWN |
| `FileDbNames.NoneTagId = 1` / `NoneAttributeId = 32768` — searched for a shipped document containing a node named `None` |  | open | UNKNOWN |
| the salt heuristic in `GameFileChecksum` (32 hex chars within 4,096 B before wide `checksum.db`) — end-to-end verification (§1) |  | open |  |
| **8. What this audit did **not** change** | | | |
| `src\` is untouched. The following are explicitly cleared as engine code, not inventions:… | Formats\Archive\RdaDirectory.cs:14-24, Formats\Archive\GameFileChecksum.cs:46-47,51-140, Formats\Archive\RdaFileSystem.cs:47-110 | unknown | `data0.rda`; `data8.rda`; `Formats\Archive\GameFileChecksum.cs:46-47,51-140`; `Verify`; `:51`; `Compute`; `:84`; `FindSalt`; `GameFileDatabase.cs`; `file.db` |
| (442,067 live, 606,849 tombstones, 5,278 resident, 38 archives, md5 `4e72cc88…`), and the… |  | unknown | 436,789 |
| 442,067 with `stale 0 missing 0` (`docs\anno1800\engine\ARCHIVE-ORDER.md:38-58`). | docs\anno1800\engine\ARCHIVE-ORDER.md:38-58 | open |  |
| `Formats\FileDb\FileDbDocument.cs:63` — the refuse-if-not-byte-identical guard; this is th… | Formats\FileDb\FileDbDocument.cs:63 | unknown | `Formats\Collections\*`; `Core\Collections\*`; `[CompilerGenerated]`; `Core\Common\*`; `Core\Validation\*`; `Core\Performance\*` |
| `Games\GameInstall.cs`, `SteamLibraryGames.cs` — filesystem/Steam discovery; the one game… |  | unknown | `steamapps\appmanifest_916440.acf`; `Bin/Win64/Anno1800.exe`; `maindata`; `data0.rda` |
| **9. Reproduction** | | | |

## 9.2. History — project audit Sequence, 2026-11-07 (`audit/PROJECT-AUDIT-SEQUENCE.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| Game: 1800 Topic: audit… |  | unknown | `.cs`; `src\IslandEditor.Sequence`; `src\IslandEditor.Core\Data\*`; `src\IslandEditor.Formats\FileDb\*`; `src\` |
| **0. Evidence and provenance** | | | |
| **[bin]** — verified in this session against Ghidra output that is on disk: `annore\corpus\named.c` (45 MB, `dumpall … named`) |  | kept |  |
| **[shipped]** — verified in this session against a file that ships with the game or is embedded in the project (shader `.fxh`, FileDB schema XML) — read directly |  | kept |  |
| **[run]** — verified against a recorded run output quoted in `docs\` or `docs\reference\testings\` |  | kept |  |
| **[doc]** — taken from a project note that cites an address I did **not** re-decompile in this session (`.text1` functions are absent from the corpus dump) |  | kept |  |
| (`0x14f9…`) could not be checked here at all. |  | kept |  |
| **What the binary says about the boot order (first-hand)** | | | |
| `corpus\named.c`, function `boot_load_filedb_and_config` (`0x1400e0db0`, header at line 98… |  | unknown | FUN_140051850; 9827; 9873; 9887; 9890; 9893; 9896 |
| **1. Findings** | | | |
| **1.1 Checks that cannot fail, or test something else** | | | |
| **S-06 — MEDIUM | StreamingSequence.cs:29 | unknown | `:137` |
| **S-07 — MEDIUM | PageResidency.cs:52-83 | unknown |  |
| *Source:* **[doc]** `docs\anno1800\engine\ENGINE-STREAMING.md:261-286`. Acknowledged in `:… | docs\anno1800\engine\ENGINE-STREAMING.md:261-286 | unknown | `:543-545`; `Terrain/Levels` |
| **S-08 — MEDIUM | LinkageAudit.cs:109-113 | unknown | `scene.PageFolder` |
| *Fix:* `index.TryFind` first; count `local`, `local-missing` and `shared` separately. |  | open |  |
| **S-10 — MEDIUM | SessionAudit.cs:178-221 | unknown | `ReadTemplate`; `MapTemplate/ElementCount` |
| (line 181) and reports it beside `elements.Count` in the table, but never fails the templa… |  | open | `MapTemplate/TemplateElement/Element`; `MapTemplate` |
| **S-13 — LOW | HeightFieldCheck.cs:80-84 | unknown | `:231` |
| **1.2 Silent omissions and silent substitutions** | | | |
| **S-16 — MEDIUM | IslandSceneLoader.cs:230-232 | unknown | `Color` |
| **S-17 — MEDIUM | IslandSceneLoader.cs:226 | unknown |  |
| **S-18 — MEDIUM | IslandSceneLoader.cs:485-495 | unknown | `IslandAmbient.cs` |
| *Source:* **[doc]** `docs\anno1800\engine\ENGINE-ATMOSPHERE.md:263-266` and `:621-623`; th… | docs\anno1800\engine\ENGINE-ATMOSPHERE.md:263-266, GameBootSequence.cs:58-61 | unknown | `AmbientGlobalFolder` |
| *Fix:* add `GlobalName`/`GlobalPath` to `IslandAmbient`; otherwise no consumer of `IslandS… |  | open | `IslandScene` |
| **S-20 — LOW | IslandSceneLoader.cs:591 | unknown |  |
| `text.Contains(name, OrdinalIgnoreCase)` on `prop_sets.xml`: a substring test, not set mem… |  | open | `grass_moderate_01`; `grass_moderate_011` |
| **S-21 — LOW | IslandSceneLoader.cs:720-732 | unknown | `Floats()` |
| **1.3 Typed game values that belong in the profile** | | | |
| **S-28 — LOW | GameIsland.cs:15 | unknown | `.a7m` |
| `IslandCorpus.cs:31`, `LinkageAudit.cs:32`, `ManagerCatalog.cs:42`, `IslandPacker.cs:34`,… | IslandCorpus.cs:31, LinkageAudit.cs:32, ManagerCatalog.cs:42, IslandPacker.cs:34, Program.cs:86,641 | open | `Program.cs:86,641`; `IslandBundleExtension` |
| **S-30 — LOW | IslandSceneLoader.cs:405 | unknown | `RegionOf` |
| (`graphics\|config\|shaders\|sessions`) as the region marker. It is one candidate in a fallba… |  | unknown | `graphics\|config\|shaders\|sessions` |
| **1.4 Dead code and duplicated rules** | | | |
| `IslandSceneLoader.cs:316`, `LinkageAudit.cs:120-127`, `IslandPacker.cs:117`. One rule, on… | IslandSceneLoader.cs:316, LinkageAudit.cs:120-127, IslandPacker.cs:117 | unknown |  |
| **S-37 — LOW | IslandSceneHeader.cs:5-6 | unknown |  |
| (**[shipped]** `src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Islan… | src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:2-4 | unknown |  |
| **S-38 — LOW | IslandPageStreamer.cs:20-29 | unknown | `byte[]` |
| can mutate the cache), and each decoded page is parsed twice (`IslandPages.cs:110-111` par… | IslandPages.cs:110-111 | unknown | `Info` |
| **2. Verified correct — do not re-litigate** | | | |
| boot read order **assets → properties → templates** — **[bin]** `corpus\named.c:9890,9893,9896`; `GameBootSequence.cs:53-55` uses the *named* fields, so the catalogue order in `GamePathTable` (`templates` before `p… | corpus\named.c:9890,9893,9896, GameBootSequence.cs:53-55 | kept | `properties` |
| 5 bits per material id / alpha, six per u32 — **[shipped]** `include\functions_terrain_internal.fxh:61-68` (mask 31, shifts 0/5/10/15/20/25) and `:79-86` (alphas `/31`). `TerrainMaterialColors.GetCell` and … | include\functions_terrain_internal.fxh:61-68, Dx12Viewer.cs:5458-5466 | kept |  |
| `MaterialIDs2` = one u32 per ID **block**, `MaterialAlphas2` = one u32 per **texel** — **[shipped]** `functions_terrain_internal.fxh:56` (`texelPos /= matIDBlockSize` before the ID fetch) vs `:77` (alpha fetch at the unscaled position). `TerrainMa… | functions_terrain_internal.fxh:56, TerrainMaterialColors.cs:15-30 | kept | `TerrainMaterialMap` |
| `.ctt` = `_CTT` + u32 uncompressed size + zlib, `.tmc` = plain FileDB — **[doc]** `docs\anno1800\island\ISLAND-PAGES.md:26-40, 79-84`, all 63 + 26 pages. `IslandPages.cs:39-46, 262-286` matches, including the size assertion. | docs\anno1800\island\ISLAND-PAGES.md:26-40, IslandPages.cs:39-46 | kept |  |
| `Vertices`/`Indices` element count = bytes/2 — **[shipped]** `…Anno1800Island.MeshPage.xml:12,14` (`Type="Int16" List="true"`). | Anno1800Island.MeshPage.xml:12,14 | kept |  |
| prop instance arity 3/4/3/4 (Position/Rotation/Scale/Color) and quaternion (x,y,z,w) — **[doc]** `docs\anno1800\island\PROP-MODELS.md:455-471`. Inferred from the documents, not from the binary — say so if it is ever quoted as proof. | docs\anno1800\island\PROP-MODELS.md:455-471 | kept |  |
| `Terrain/Levels/None/NodeSizeWS` read as `Int32` — **[shipped]** `…Rd3d.xml:45` (`Type="Int32"`), so `HeightFieldCheck.cs:263` is schema-consistent. | Rd3d.xml:45, HeightFieldCheck.cs:263 | kept |  |
| default material set `terra_01.xml` when the island names none — **[shipped]** `GameProfiles.cs` last ctor argument; **[doc]** `docs\anno1800\reference\testings\HEIGHT-PAGE-PROOF.md:80` — the engine's `SerializeBinary` defaul… | docs\anno1800\reference\testings\HEIGHT-PAGE-PROOF.md:80 | kept | `L"data/config/engine/material_sets/terra_01.xml"`; `IslandSceneLoader.ReadMaterialSet` |
| `.ctt`/`.tmc`/`tintmaps` folder names and `<x>x<y>` naming — **[doc]** `docs\anno1800\engine\ENGINE-STREAMING.md:62-71` (the engine's own format strings) — `GameIsland.cs:15` and `IslandSceneLoader.cs:573-595` match. | docs\anno1800\engine\ENGINE-STREAMING.md:62-71, GameIsland.cs:15, IslandSceneLoader.cs:573-595 | kept |  |
| material-set XML dialect `<Name>value</>` — `IslandSceneLoader.Leaf` reads the same dialect byte-for-byte as the extracted ambient **[shipped]** `annore\Moderate_01.xml:1-25`; all 20 shipped material sets… | annore\Moderate_01.xml:1-25 | kept | `docs\anno1800\audit\AUDIT-MATERIALS.md` |
| `HeightPageReader` / `MeshPageReader` reject wrong magic and size mismatches loudly — `IslandPages.cs:262-286`, `:92-112` — no silent fallback. | IslandPages.cs:262-286 | kept |  |
| **3. Suggested order of work** | | | |

## 10. History — debugger / logging audit, 2026-11-06/07 (`audit/DEBUGGER-AUDIT.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **0. Summary** | | | |
| > - `Console.WriteLine` in the viewer now reaches `Log` through a namespace shim and write… |  | unknown | `events.jsonl`; `run.json`; `summary.json`; `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`; `--no-event-log` |
| > disables it); keys are `file:member:hash(template)`. |  | unknown |  |
| > - Every omission/missing line carries a stable code (`RO-WATER`, `RO-SHADOW`, `RO-ATMOSP… |  | open | `RO-ATMOSPHERE`; `RO-TINT`; `NF-TINT` |
| > tint page gaps are one line plus a per-level `found/drawn/missing` table. |  | open |  |
| > - The near grid now honours the 600,000 **vertex** budget (597,529 vertices) and prints… |  | unknown | `Log.Time("stage")`; `Log.Defaulted`; `Log.Metric`; `Log.Check`; `Log.Output`; `Log.SetResult`; `Log.BeginIsland` |
| > - `summary.json` carries result, wall time, metrics, failed invariants, output hashes, c… |  | unknown | `run.json`; `ISLANDEDITOR_COMMIT`; `SetRunInfo` |
| > - `--debug-device` enables the D3D12 debug layer, creates the DXGI factory with the debu… |  | unknown | `ID3D12InfoQueue`; `d3d12:<MessageID>`; `DXGI_ERROR_DEVICE_RESET`; `crash-<session>.log`; 4090 |
| an engine-format log (console + file + `OutputDebugStringA`) with 8 severity levels,… |  | unknown | `--probe`; `--trace-reader`; `--dump-props`; `--dump-tint`; `--dump-lut`; `--stream-*`; `--failure-markers`; `--bake-edge`; `--software`; `ReaderTrace`; `RenderProvenance`; `DiagnosticsLog`; `StreamingLog` |
| **1. Inventory** | | | |
| `DebugLog` — `src/IslandEditor.Core/Logging/DebugLog.cs:187` | src/IslandEditor.Core/Logging/DebugLog.cs:187 | unknown | `OutputDebugStringA`; `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<machine>_<ts>.log`; 2048 |
| `LogEntry` — `LogEntry.cs:59` | src/IslandEditor.Core/Logging/LogEntry.cs:59 | unknown |  |
| `LogLevel` (viewer) — `LogEntry.cs:16` | src/IslandEditor.Core/Logging/LogEntry.cs:16 | unknown | `EMERGENCY..DEBUG`; `0x145e64870` |
| `LogKind` (viewer) — `LogEntry.cs:33` | src/IslandEditor.Core/Logging/LogEntry.cs:33 | unknown | `Info/Ok/Omission/NotFound/Error` |
| `LogModule` (viewer) — `LogEntry.cs:47` | src/IslandEditor.Core/Logging/LogEntry.cs:47 | unknown | `rd3d/rdsdk/rdui/rdgs/rdto/rdgc/rdnet` |
| prefix attribution — `DebugLog.cs:510` | DebugLog.cs:510 | unknown | `Console.WriteLine` |
| kind classification — `DebugLog.cs:536` | DebugLog.cs:536 | open | NOT FOUND — `StartsWith("RenderOmission")`; `"PASS"` |
| file sink — `DebugLog.cs:355` | DebugLog.cs:355 | unknown |  |
| console sink — `DebugLog.cs:235` | DebugLog.cs:235 | unknown |  |
| noise filter — `DebugLog.cs:551` | DebugLog.cs:551 | unknown | `BBDocument` |
| overlay — `Dx12Viewer.cs:1944`, `:4206` | Dx12Viewer.cs:1944 | unknown |  |
| overlay draw — `Dx12Viewer.cs:4178` | Dx12Viewer.cs:4178 | unknown |  |
| `ReaderTrace` — `src/IslandEditor.Core/Common/ReaderTrace.cs:19` | src/IslandEditor.Core/Common/ReaderTrace.cs:19 | unknown | `--trace-reader` |
| `Probe` — `src/IslandEditor.Viewer/App/Probe.cs` |  | unknown | `--probe` |
| `FailureMarkers` — `src/IslandEditor.Viewer/Rendering/FailureMarkers.cs:234` | src/IslandEditor.Viewer/Rendering/FailureMarkers.cs:234 | unknown | `--failure-markers`; `failure_config.cfg` |
| `RenderProvenance` — `src/IslandEditor.Core/Data/RenderProvenance.cs:35` | src/IslandEditor.Core/Data/RenderProvenance.cs:35 | unknown | `WriteReport`; `provenance.md/.json` |
| `DiagnosticsLog` — `src/IslandEditor.Core/Common/DiagnosticsLog.cs:13` | src/IslandEditor.Core/Common/DiagnosticsLog.cs:13 | unknown |  |
| `StreamingLog` — `src/IslandEditor.Core/Common/StreamingLog.cs:22` | src/IslandEditor.Core/Common/StreamingLog.cs:22 | unknown | `streaming.jsonl` |
| screenshot sidecar — `src/IslandEditor.Viewer/App/ViewerApp.cs:181` | src/IslandEditor.Viewer/App/ViewerApp.cs:181 | unknown | `<png>.log` |
| window placement — `src/IslandEditor.Viewer/Window/Win32Window.cs:502` | src/IslandEditor.Viewer/Window/Win32Window.cs:502 | unknown | `%LOCALAPPDATA%\IslandEditor\...` |
| **Log format** | | | |
| [HH:MM:SS][threadId][ NOTICE] rd3d::CIslandViewer::Load: terrain near grid 602,176 vertex/… |  | unknown |  |
| time: local, seconds only (`LogEntry.Format`, `DebugLog.cs:104`),… | DebugLog.cs:104, DebugLog.cs:391, DebugLog.cs:225, DebugLog.cs:497, DebugLog.cs:152 | unknown | `GetCurrentThreadId`; `CIslandViewer::Load/Render/Configure/Input`; `Info`; `DEBUG` |
| **Interactive keys** | | | |
| `ViewerApp.cs:144` and `Dx12Viewer.cs:4257`: F1 hide log, F2 all/failures, F3 module filte… | ViewerApp.cs:144, Dx12Viewer.cs:4257 | unknown |  |
| **2. What the log cannot answer today** | | | |
| 1. **Which pass cost the frame time?** `_frameMs` is CPU time between two stopwatches; the… |  | unknown | `D3D12GetDebugInterface`; `EnableDebugLayer`; `ID3D12InfoQueue` |
| material-id view. `Dx12Viewer.OnDoubleClick` only does a terrain ray cast. |  | unknown |  |
| **3. Measured weaknesses (evidence)** | | | |
| **`RenderProvenance` is declared but never flushed by the viewer.** `Terrain.cs` calls… | EngineIni.cs:219 | unknown | `DeclareGame`; `BeginScene`; `WriteReport`; `src`; `provenance.md/.json`; `D3D12GetDebugInterface`; `ID3D12Debug`; `InfoQueue`; `LoadRenderDocDLL` |
| **Screenshot sidecar is one line.** `ViewerApp.Report` writes the stats line plus the path… |  | unknown |  |
| **4. Enhancement proposals** | | | |
| **P0 - make failures visible** | | | |
| Enable `D3D12GetDebugInterface`, `EnableDebugLayer`, attach `ID3D12InfoQueue`, drain messa… |  | open | `ERROR`; `WARNING`; `D3D12_MESSAGE_ID` |
| **P1 - make state inspectable** | | | |
| `AppDomain.UnhandledException` + `TaskScheduler.UnobservedTaskException`: write… |  | open | `crash-<session>.log` |
| **P2 - make it a debugger** | | | |
| Load `renderdoc.dll` when `--capture` is passed (the engine ini already has the switch), e… |  | open | `StartFrameCapture`; `EndFrameCapture`; `BeginEvent`; `EndEvent` |
| **Suggested shape** | | | |
| **5. Questions for Claude** | | | |
| 2. How would you make `RenderOmission` machine-checkable without rewriting the ~200… |  | unknown | `Console.WriteLine`; `[CallerFilePath]` |
| 3. Is a JSONL event log enough, or is an in-process event bus (ETW/`EventSource`) better f… |  | unknown |  |
| **6. Reproduction** | | | |

## 12. History — viewer support matrix, 2026-11-07 (`archive/testings/VIEWER-SUPPORT.md`)

Distilled 2026-11-27 from the source digest (column rules: note above §1).

| literal / finding | file:line (as of audit) | status | engine fact / evidence it relied on |
|---|---|---|---|
| **SUPPORTED** — the data is read from the shipped documents and exposed by `src` in a form the renderer can consume |  | unknown |  |
| **PARTIAL** — some of the data is read/exposed, but a required piece is absent, still NOT FOUND, or lives only in a tool/exe that `src` does not reference |  | open | NOT FOUND |
| **MISSING** — no reader or model exists in `src` |  | unknown |  |
| **Audit baseline** | | | |
| B2 ambient — 301/301 PASS |  | unknown | `GlobalAmbientName`; `config/engine/ambientsettings/local/<name>.xml` |
| B3 material set — 301/301 PASS |  | unknown | `rd3d`; `terra_01.xml` |
| B4 materials — 301/301 PASS |  | unknown | `terra_01.xml` |
| B5 textures — 301/301 PASS |  | unknown | `.dds`; `terra_01.xml`; `.psd`; `<stem>_0..4.dds` |
| B7 height pages — 301/301 PASS |  | unknown | `AllNormalMapLevels`; `.ctt` |
| B8 tint pages — 301/301 PASS |  | unknown | `TintMapLevels`; `.dds` |
| B10 tint page size — 301/301 PASS |  | unknown | `Terrain/TintPageSize` |
| B11 props — 285/301 pre-fix, 301/301 after the follow-up |  | unknown | `.prp`; `.brp` |
| B14 prop math — 301/301 PASS |  | unknown | `colony02_m_02`; -0.136 |
| **Support matrix** | | | |
| rd3d header — `<island>.a7m` member `rd3d.data`: `Terrain/GridWidth`, `GridHeight`, `MaterialMapWidth`, `MaterialMapHeight`, `MaterialIDBlockSize`, `TintMapWidth`, `TintMapHe… | src\IslandEditor.Sequence\IslandSceneHeader.cs:8-25 | open | NOT FOUND — `TintMapHeight`; `TintPageSize`; `NodeSize`; `PageSize`; `MinMeshLevel`; `NodesPerMeshCluster`; `UnitScale`; `UsingSplitImageHeightMaps`; `HeightPageBorderTexels`; `MaterialSetFileName`; `null`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadHeader` |
| terrain material map (IDs / alphas / block) — `Terrain/MaterialIDs2` (u32 per ID block, six 5-bit ids), `Terrain/MaterialAlphas2` (u32 per texel, six 5-bit alphas), `Terrain/MaterialIDBlockSize` | src\IslandEditor.Core\Data\TerrainMaterialMap.cs:8-28 | unknown | `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadMaterialMap` |
| tint pages + `TintPageSize` — `Terrain/TintMapLevels/Levels/None/Flags` (one byte per page, per level); `tintmaps/<level>/<x>x<y>.dds`; `Terrain/TintPageSize` | src\IslandEditor.Sequence\IslandTintPageSet.cs:9-33 | unknown | `.dds`; `TintPageSize²`; `src\IslandEditor.Viewer\Terrain\TintAtlas.cs`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadTintPages` |
| height pages (`.ctt`) incl. `Downsampled` / `Deltas` — `normalmaps/<level>/<x>x<y>.ctt`: `_CTT` magic, u32 uncompressed size, zlib; FileDB root `HeightMap`, `HeightMap/Downsampled` (`width`, `height`, `map`), `Heigh… | src\IslandEditor.Sequence\IslandPages.cs:47-76, include\functions_terrain.fxh:207,599 | open | NOT FOUND — `HeightMap/Deltas/None/Data`; `UnpackTerrainNodeHeightMap`; `UnpackTerrainHeightSample`; `include\functions_terrain.fxh:207,599`; 65535 |
| mesh pages (`.tmc`) with 16-byte vertices and indices — `meshes/<level>/<x>x<y>.tmc`: FileDB root `Meshes`, `Meshes/map/None/Vertices` (Int16 list), `Meshes/map/None/Indices` (Int16 list), `UsedMaterialBits` |  | unknown | `src\IslandEditor.Core\Data\NuggetVertex.cs`; `src\IslandEditor.Core\Data\NuggetVertexCodec.cs`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `MeshPages`; `src\IslandEditor.Viewer\Terrain\Terrain.cs`; 30,554 |
| prop grid (files + instances + transforms) — `PropGrid/FileNames/None` (UTF-16 paths); `PropGrid/Instances/None/Index` (int32); `Position` (3 floats), `Rotation` (4 floats), `Scale` (3 floats) | src\IslandEditor.Sequence\IslandPropInstance.cs:13-16 | unknown | `.prp`; `.brp`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadPropGrid`; `ReadPropResources`; `src\IslandEditor.Viewer\PropModels.cs` |
| material set + material descriptors + texture mip chains — `Terrain/MaterialSetFileName` (full path) or profile default `terra_01.xml`; material set `<Material><ID>`, `FileName`, `ObjectFileName`; material document `Dif… | src\IslandEditor.Sequence\IslandMaterialSet.cs:10-14, src\IslandEditor.Sequence\IslandTextureMipChain.cs:8-11 | unknown | `DiffuseFileName`; `HeightFileName`; `SpecFileName`; `NormalFileName`; `<stem>_N.dds`; `.dds`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadMaterialSet`; `ReadTextures` |
| ambient settings — `gamedata.data`: `GameSessionManager/SessionSettings/GlobalAmbientName`; `config/engine/ambientsettings/local/<name>.xml` | src\IslandEditor.Sequence\IslandAmbient.cs:8-12 | unknown | `src\IslandEditor.Viewer\Environment\AmbientSettings.cs`; `<LightDirection>`; `<Water>`; `WaterColorDeep`; `WaterColorShallow`; `ViewDepth`; `RenderOmission`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadAmbient` |
| vegetation prop set — `gamedata.data`: `GameSessionManager/SessionSettings/VegetationPropSetName`; `config/engine/prop_sets/prop_sets.xml` | src\IslandEditor.Sequence\SequenceVerification.cs:103-131, src\IslandEditor.Sequence\IslandVegetationPropSet.cs:8-12 | unknown | `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `ReadVegetation` |
| water infos / flow — `rd3d.data` `WaterInfos` block; `WaterFlow` chunk written next to it | docs\anno1800\engine\ENGINE-SEQUENCE-ISLANDS.md:308-314 | unknown | `src` |
| DDS formats — every `.dds`: `DDS_HEADER` + optional `DDS_HEADER_DXT10`; DXGI_FORMAT, FourCC, D3DFORMAT number, or channel masks | src\IslandEditor.Dds\DdsHeader.cs:77-181, src\IslandEditor.Dds\DdsFormatTables.cs:11-14 | unknown | `src\IslandEditor.Viewer\Assets\DdsTexture.cs`; `GpuTextureDecode.cs`; `CopyTextureRegion`; `E_INVALIDARG`; `src\IslandEditor.Viewer\Assets\GpuTextureDecode.cs` |
| compiled shaders (`.fxo`, DXBC/DXIL) — `data/shaders/cache/*.fxo`: FileDB `EffectFile`, `GlobalDefines`/`LocalDefines`, `Shaders/None` (`Name`, `ByteCodeSize`, `SourceHash`, `ByteCode`), techniques, … | tools\projects\ShaderAudit\EffectFile.cs:49-53, tools\projects\ShaderAudit\Disassembler.cs:17-25, AUDIT-SHADERS.md:393-395, AUDIT-SHADERS.md:424-426 | unknown | `fxc`; `dxc`; `tools\projects\ShaderAudit`; `src` |
| streaming / residency — page index entries, `PageResidency`, `IslandPageStreamer`; editor budget 8 MiB | src\IslandEditor.Sequence\PageResidency.cs:11-90, src\IslandEditor.Sequence\IslandPageStreamer.cs:11-53, src\IslandEditor.Sequence\StreamingSequence.cs:128-198 | fixed |  |
| page LOD sets (flags) — `Terrain/AllNormalMapLevels/Levels/None/Flags`; `Terrain/TintMapLevels/Levels/None/Flags`; `Terrain/Levels/None/HasMeshArray/bits` grouped by `NodesPerMeshClust… | src\IslandEditor.Sequence\IslandPageSet.cs:10-37 | unknown | `NodesPerMeshCluster`; `src\IslandEditor.Sequence\IslandSceneLoader.cs`; `FlagPages`; `MeshPages` |
| session template (`.a7t`) — `*.a7t` bundle, `gamedata.data` member | src\IslandEditor.Sequence\SessionAudit.cs:40, src\IslandEditor.Sequence\NameCatalog.cs:98 | unknown | `.a7tinfo`; `SessionAudit` |
| camera sequences (`.a6cam`) — `data/config/game/meta_background_camera.a6cam`: FileDB v1 `CameraSequence`, `CamerasAtTime`, `Cam`, `AllKeyframes`, `Asset`, `SequenceAction` | docs\anno1800\engine\CAMERA-SEQUENCES.md:58-116, docs\anno1800\engine\CAMERA-SEQUENCES.md:111-116 | open | NOT FOUND — `a6cam`; `src` |
| **What was implemented** | | | |
| `src\IslandEditor.Sequence\IslandScene.cs` — `IslandScene` |  | unknown |  |
| `src\IslandEditor.Sequence\IslandSceneHeader.cs` — `IslandSceneHeader` |  | open | NOT FOUND — `rd3d.data`; `null` |
| `src\IslandEditor.Sequence\IslandPageSet.cs` — `IslandPageSet` |  | unknown | `rd3d` |
| `src\IslandEditor.Sequence\IslandTintPage.cs` — `IslandTintPage` |  | unknown | `tintmaps/<level>/<x>x<y>.dds` |
| `src\IslandEditor.Sequence\IslandTintPageSet.cs` — `IslandTintPageSet` |  | unknown |  |
| `src\IslandEditor.Sequence\IslandPropInstance.cs` — `IslandPropInstance` |  | unknown |  |
| `src\IslandEditor.Sequence\IslandTextureMipChain.cs` — `IslandTextureMipChain` |  | unknown | `.psd`; `_N.dds` |
| `src\IslandEditor.Sequence\IslandMaterial.cs` — `IslandMaterial` |  | unknown |  |
| `src\IslandEditor.Sequence\IslandMaterialSet.cs` — `IslandMaterialSet` |  | unknown |  |
| `src\IslandEditor.Sequence\IslandAmbient.cs` — `IslandAmbient` |  | unknown | `GlobalAmbientName` |
| `src\IslandEditor.Sequence\IslandVegetationPropSet.cs` — `IslandVegetationPropSet` |  | unknown | `VegetationPropSetName`; `prop_sets.xml` |
| `src\IslandEditor.Sequence\IslandSceneLoader.cs` — `IslandSceneLoader` |  | unknown | `rd3d.data`; `gamedata.data` |
| The loader applies one rule for the material set: `Terrain/MaterialSetFileName` wins, the… | src\IslandEditor.Core\Games\GamePathTable.cs:108-111 | open | `null`; `data/`; `GamePathTable.MaterialSetFile` |
| Prop paths are exposed verbatim; the `.prp` → `.brp` fallback is applied when the prop res… |  | unknown | `IslandSceneLoader.ReadPropResources` |
| **Modules still missing** | | | |
| water flow (`WaterInfos`/`WaterFlow` → flow texture) — no reader; the field layout is NOT FOUND |  | open | NOT FOUND |
| vegetation placement (`prop_sets.xml` → instances) — name/file/listed flag only; set contents not parsed |  | open |  |
| session template (`.a7t` → island list/settings) — `.a7t`/`.a7tinfo` are listed by `SessionAudit`; the template body is not interpreted |  | open |  |
| camera sequence playback (`.a6cam`) — no reader; channel order NOT FOUND |  | open | NOT FOUND |
| **NOT FOUND / open data gaps** | | | |
| height-map delta `QuantBits` / `ScaleFactor` formula — **NOT FOUND** (page offset and coarse height are proved; only the fine delta remains) |  | open | NOT FOUND — `include\functions_terrain.fxh` |
| ~~vertex component packing~~ — **RESOLVED** — `NuggetVertexCodec`, proved by unit normals |  | open | `src\IslandEditor.Core\Data\NuggetVertexCodec.cs` |
| mesh `GroundObjects` content — **NOT DECODED** | docs\anno1800\island\ISLAND-PAGES.md:209 | open |  |
| water `WaterInfos` / `WaterFlow` field layout — **NOT FOUND** | docs\anno1800\engine\ENGINE-SEQUENCE-ISLANDS.md:308-314 | open | NOT FOUND |
| `.a6cam` channel order (position / rotation / FOV) — **NOT FOUND** | docs\anno1800\engine\CAMERA-SEQUENCES.md:111-116 | open | NOT FOUND |
| `.a7t` material-set field — **NOT FOUND** — no `.a7t` names a set | docs\anno1800\audit\AUDIT-MATERIALS.md:240 | open | NOT FOUND |
| DXIL in the shader corpus — **sample only** — 48/48 dumped blobs are DXBC, 0 DXIL; the other 520,560 nodes were not checked | AUDIT-SHADERS.md:424-426 | open |  |
| material set for 98 islands (`moderate_*`, `community_*`, `campaign_moderate_*`) — **no document names it**; profile fallback `terra_01.xml` is the only rule | docs\anno1800\audit\AUDIT-MATERIALS.md:232-247 | open |  |
| negative prop scales — legitimate mirroring, not a defect (0 non-finite on 301 islands) |  | open | `docs/anno1800/audit/ALL-ISLAND-TESTS.md` |
| **Build** | | | |

## 11. Generated listings (kept as files, not pasted)

| file | tool | run | counts |
|---|---|---|---|
| `audit/HARDCODE-AUDIT.md` | `tools/projects/HardcodeAudit` | 2026-11-06 | P0 36 / P1 520 / P2 836 / P3 121 = 1,513 |
| `audit/HARDCODE-AUDIT-TABLES.md` | `tools/projects/HardcodeAudit` | 2026-11-07 | P0 33 / P1 183 / P2 360 / P3 68 = 644 |
| `audit/PREDEFINED-VALUES.md` | `tools/projects/PredefinedTrace` | 2026-11-08 regen | 520 literals, 248 cited, 245 shape, 27 UNPROVEN, 123 files |

Severity: P0 unverified fallback on the data path; P1 unverified elsewhere; P2 verified constant that can still clamp
or substitute; P3 no substitution risk. Kinds: coalesce fallback, ternary default, clamp bound, zero guard, switch
case, lookup table. These listings contain no engine facts beyond code literals; regenerate rather than edit.

## C. Corrections

| older claim | newer claim | evidence | dates |
|---|---|---|---|
| `READER-NODE-TREE.md` §4.3: shipped files have no `MinYArray`/`MaxYArray` | 300 of 301 islands carry them (not `benchmark_island`) | `--dump-island` + live read 2,604,348 nodes 100 % equal (§3) | 2026-11-07 |
| `READER-NODE-TREE.md`: MaxY is "round" | `ceilf` (`0x14499c1dc`) | instructions + 372,736-node cross-test (§3) | 2026-11-07 |
| `0x141ddc530`/`0x141ddc590` construct `CTerrainMeshClusterTree` | both destructors; built inline in `CTerrainIslandCtor 0x141dd5980` | dossier (§3) | 2026-11-07 |
| four `mov [rsp+…],0x8f` stack-store posters | mid-instruction false positives | Capstone (§3) | 2026-11-07 |
| `PREDEFINED-VALUES.md` "3 UNPROVEN game/render values" | all three code shape; real defect `Dx12Viewer.Frame.cs:183` missed | §4 | 2026-11-08 |
| `ShadowPass.cs:39` cites constructor head `141e9da70` | writing instructions `0x141e9dbc4`/`0x141e9dbce` | §4 | 2026-11-08 |
| PROJECT-AUDIT-TOOLS §0: "two DXGI labels are wrong" | its §5: table matches the SDK on every used entry | same document; unresolved, §5 is the detailed check | 2026-11-07 |
| PROJECT-AUDIT-TOOLS §2.1 "eleven" project files | §9 "nine" `*.csproj` | count not re-done | 2026-11-07 |
| §2/§2.7 `VisualTest.ps1` findings open (hand PNG decoder, typed island names, 20480 B / 1 % thresholds) | file not in the tree any more | `git ls-files` re-grep | 2026-11-07 → 11-27 |
| §8.6 `Water.cs:82-85` `Parse` returns `0f` on a failed parse (open) | INFERRED fixed: `Water.cs` gone, `AmbientWater.cs:260` returns `null` | re-grep `src/` | 2026-11-07 → 11-27 |
| TYPED-FALLBACKS: decal `AlignOnWater`/`DepthBias` neutral 0 kept, decision open | shipped defaults 2 / 0.1 now named constants | re-grep `Dx12Viewer.Props.cs:32,35` | 2026-11-24 → 11-27 |

## O. Open

- Poster of render opcode `0x8f` — NOT FOUND (scans in §3); INFERRED in `.text1`.
- `cUpscaleMipBias`, `cLgtDirection` producer, `.rdm` normal divisor, `positionY_OS` producer, shadow format — open (§3, §4).
- `TerrainRepetition` was named 2026-11-29 (`ShippedTerrainRepetitionDefault`); river knot `Width ?? 0f` remains unreported (§1.2).
- All §2 tool findings: no fix recorded, except the `VisualTest.ps1` rows (file gone, §C).

## N. Not carried

| tokens | reason |
|---|---|
| per-row code of `HARDCODE-AUDIT.md`, `HARDCODE-AUDIT-TABLES.md`, `PREDEFINED-VALUES.md` | generated listings, kept as files (§11) |
| prose of the §2, §3, §5–§10, §12 sources | condensed into the per-area tables; a prose line was dropped only when every token it carried is present elsewhere in this doc or in another `ANNO1800-*.md`; full prose remains in the archived sources |

Tokens whose backticked form contains `|` (a regex alternation or a `<bundle>|member` path) cannot be written inside a
table cell unescaped; carried here verbatim (sources: `HARDCODE-SEQUENCE.md`, `PROJECT-AUDIT-SEQUENCE.md`,
`VIEWER-VS-PREVIEW-AUDIT.md`), plus five path tokens whose short form the tables carry only inside a longer path:

- `c(?:model\|prop)(?:diff\|normal\|metallic)tex` — texture-slot name regex (§8.5)
- `graphics|config|shaders|sessions` — archive prefix alternation (§9.2)
- `<bundle>\|gamedata.data`, `<bundle>\|rd3d.data`, `…a7m|member`, `…moderate_3rdparty06_01.a7m|rd3d.data` — bundle member paths (§6)
- `fx/terrain_baking.fx:298`, `annore\moderate_01.xml:2`, `tools\FileDbDiff\file_db_diff.py:717-728`, `tools\projects\ShaderAudit\EffectFile.cs:18-23` — cites (§5, §2)

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| viewer typed fallbacks (`?? <number>`) | 0 open (`TerrainRepetition` named `ShippedTerrainRepetitionDefault`, 2026-11-29) | §1.1 re-grep 2026-11-29 | VW |
| river knot Width absent → 0 without report | **fixed 2026-11-29** — the 117 builder prints `RO-WATER water.inland.117.width` (`InlandWaterVertex117.cs`); the 1800 builders filter `Width is >0` and count `SkippedNoWidth` (`RiverMesh.cs:315-323`, `RiverFlowMap.cs:338-345`), so their `?? 0f` is unreachable | §1.2 | VW |
| tools: `--raw` cache-key bug (`ghidra_session.py:323-327`) | fixed 2026-11-29 (key includes `eliminate_unreachable`; `timeout` not keyed) | §2 | DS |
| VisualTest.ps1 hand PNG decoder + invented thresholds | resolved by removal (file not in tree 2026-11-27) | §2, §C | VW |
| `0x8f` TERRAIN_SET_NODE_DATA poster | NOT FOUND | §3 | DS |