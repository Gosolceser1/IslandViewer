# Hardcode sweep — streaming / render-data path

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Agent: hardcode-sweep subagent, 2026-11-04.
Scope (files this agent owns and edited): `src/IslandEditor.Viewer/Terrain/Terrain.cs`, `TintAtlas.cs`,
`Probe.cs`, `Camera.cs`, `EngineCameraPreset.cs`, `src/IslandEditor.Sequence/IslandSceneLoader.cs`,
`IslandPlacementAssets.cs`, `src/IslandEditor.Core/**` except `TerrainVertexAttributeCodec.cs` and
`ActiveMapGridMaskCodec.cs`. (`WaterPlane.cs` does not exist; the `WaterPlane` record lives in
`Water.cs`, which is not on the ownership list — it was scanned, found clean, and left untouched.)

Scan basis: `rg` for numeric literals (`\d+\.\d+f`, `= *\d+`, known suspects `0.03125 / 128 / 4096 /
8192 / 32 / 512 / 80 MiB`) over every owned file, then a full read of each hit's owning function;
every retained game value must cite a shipped file field, a shipped shader `file:line`, or a
decompiled `address + line` (AGENTS.md). Findings in files this agent does not own are listed as
recipes at the end, not edited.

Verdict counts: **invented → removed/replaced: 3 sites (6 values)** · **shipped, cited: 19** ·
**neutral / viewer-rule, kept + commented: 14 groups** · **already-labelled omissions confirmed: 3**.

---

## 1. Invented values removed or replaced

| value | file:line (before) | verdict | action + source now | scan basis |
|---|---|---|---|---|
| `mesh.StreamBudgetBytes = totalBytes × StreamCacheFactor` + field `StreamBudgetBytes` | `Terrain.cs:127,905` | **invented formula** (docs/anno1800/audit/INVENTED-AUDIT.md P1-8: the engine's rule is a hard budget; factor × *viewer* chunk bytes is a viewer formula over a byte count that is not the engine's) | Field and product **removed** (no consumer existed). `Terrain.cs:925-932` now prints the shipped factor (`enginesettings/default.xml <TerrainCacheSizeFactor>`, 1.55 UltraHigh) *as data*, states its use against the hard budget is not traced (docs/anno1800/engine/ENGINE-STREAMING.md §8), and names the applied budget: engine 80 MiB (`0x14f9937f0`, `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`, LRU eviction; docs/anno1800/engine/ENGINE-STREAMING.md:47,259-287), applied by `Dx12Viewer.EngineResidencyBudget`, `--stream-budget` overrides | grep `StreamBudgetBytes` tree-wide: only Terrain.cs produced it; nothing consumed it |
| `MultiscatterMinMuS = -0.25f`, `MultiscatterSphereSamples = 64`, `StarLight = 0.0005`, `SunAngularRadius = 0.004675f` | `GameAtmosphereConstants.cs:7-15` | **invented** (Hillaire-reference sky values typed in; no shipped source) | **Removed.** Repo-wide grep for `0.004675 / SunAngularRadius / StarLight / MultiscatterSphereSamples`: zero hits outside this file — no doc, no shader, no address cites them, and the record itself has no consumer (`Atmosphere` is never populated). Neutral default until recovered: no term. Removal is recorded in the file header. **2026-11-04:** the record itself and `GameProfile.Atmosphere` were deleted too — its remaining fields (transmittance LUT, multiscatter LUT size, sky-cube face size, ozone fractions) are the Hillaire model's shape, not anything recovered from the engine; the recovered sky path is `SkyAtmosphere.cs`, which reads the shipped ambient document graphs. | rg over repo + shipped shader set; grep for consumers of `GameAtmosphereConstants` |
| comment "TERRAIN_BAKED_TEX_SIZE: shipped 512, not wired yet" / "NOT WIRED … outside this pass" | `GameProfiles.cs:23`, `GameEngineConstants.cs:21-29` | stale (no longer truthful after wiring) | Updated to PROVEN 512, WIRED, with the fxo/address citation; 512 declared `DeclareGame("game.terrain_baked_tex_size", …)` in the provenance ledger (`GameProfiles.cs:71-78`) | this sweep |

Note: `GameDataUnitsPerRawStep = 1/128` (`TerrainHeightEncoding.cs:16`) was scanned and is
**UNKNOWN, not proven** — docs/anno1800/audit/PROJECT-AUDIT-CORE.md §3.3 already established no shipped source
(rg over docs for `1/128`/`0.0078125`/`GameDataRaw`: nothing; HEIGHT-PAGE.md documents only 1/256).
It is the *editor-side* gamedata decode; the viewer render path samples heights through
`CoarseHeightSampler`, the proven 1/256 port of `0x141dd8730` (`DAT_14550d700`/`DAT_14550d480`).
Kept for the editor round-trip, now flagged UNKNOWN in a comment (`TerrainHeightEncoding.cs:8-15`)
so no consumer mistakes it for a proven scale. No render-path value depends on it.

## 2. Shipped values kept, citation confirmed (owned files)

| value | file:line | source | scan basis |
|---|---|---|---|
| residency budget 80 MiB (log line only; the constant lives in Dx12Viewer) | `Terrain.cs:925-932` | `0x14f9937f0` / `0x14f993842 CMP [RDI+0x24],0x5000000` (.text1); docs/anno1800/engine/ENGINE-STREAMING.md:47,259-287 | corpus grep (`.text1` not in corpus; disasm line quoted in ENGINE-STREAMING.md) |
| `TerrainCacheSizeFactor` 1.05…1.55 | `Terrain.cs:338`, printed at `:932` | `data/config/engine/enginesettings/default.xml:8,25,42,59,76` `<TerrainCacheSizeFactor>` (read from the live index) | read of the shipped file |
| tint/height page world span `PageSize·2^L·UnitScale` | `Terrain.cs:187-195` (`TintPageWorld`), `TintSpanByLevel` `:383` | rd3d `Terrain/PageSize`, `Terrain/UnitScale`; audit identity *height AND tint page grid = GridWidth/(PageSize·2^L)* (`IslandGeometryAudit.cs:33,270-291`, `heightGridOk`/`tintGridOk` on all 301 installed islands) | IslandGeometryAudit (read-only) + comment assert already in place |
| mesh page span `NodesPerMeshCluster·NodeSizeWS(L)` | `Terrain.cs:172-176` (`PageWorld`) | rd3d `Terrain/NodesPerMeshCluster`, `Terrain/Levels/None/NodeSizeWS`; audit identity *mesh page grid = ceil(LevelSize/NodesPerMeshCluster)* (`IslandGeometryAudit.cs:31,236`) | same |
| tile grid `cellsX/Z = ceil(LevelSize/NodesPerMeshCluster)` | `Terrain.cs:362-363` | shipped `LevelSizeX/Z` read verbatim (never recomputed from a typed island size); the audit's *LOD grid = ceil(GridWorld/NodeSizeWS)* holds for the shipped `LevelSize` on every island (`IslandGeometryAudit.cs:207-224`) | same |
| chunk partition span = finest page span | `Terrain.cs:873-880` (`Partition(mesh, mesh.FinestPageSpan)`) | rd3d-derived; comment `:866-872` states the install ships 2048…24576-cell grids, so no fixed tile count | read |
| `.tmc` stride 16 | `Probe.cs:81,90` (now `NuggetVertexCodec.Stride`), `NuggetVertexCodec.cs:62` | `CTerrainMeshPage::Deserialize 0x141ddecd0`: `141ddf2dd TEST AL,0xf` / `141ddf2e3 SHR RDX,0x4` | citation added this sweep |
| height decode `raw/256 − 128` | `Probe.cs:92-97`, `NuggetVertexCodec.cs:81`, `TerrainHeightEncoding.cs:9,19` | `functions_terrain_internal.fxh:8` `UNPACK_POSITION`; docs/anno1800/island/HEIGHT-PAGE.md:64,132 | citation added this sweep |
| `UnitScale` everywhere (never 0.03125) | `Terrain.cs:206,378-379`, `Probe.cs:99-101` | rd3d `Terrain/UnitScale`; Probe comment explicitly rejects the 4096-grid literal | read |
| coarse-height sampler 2 texels/unit, 1/256 per step, −12 missing | `CoarseHeightSampler.cs:41,44,47` | `DAT_14550d700` (0.5f), `DAT_14550d480` (1/256), `DAT_14550e26c` (−12.0f) in `0x141dd8730` | already cited; verified |
| sea level world Y 0 | `Terrain.cs:985-989` | **INFERRED 0**, declared in the provenance ledger (`GameProfiles.cs:69`, `GameEngineConstants.cs:8-16`: raw 0 → world 0 + reflection mirror plane, `constants.fxh:235`); 0 is also the neutral default | ledger grep |
| camera preset Height/Pitch/Fov/MinPitch/MaxPitch/zoom ladder | `EngineCameraPreset.cs` (whole file) | `data/config/game/camera.xml` fields; reader offsets `0x140b502e0` (+0x1c…+0x3c), `0x1413e57d0` (`eye = focus − direction·Height`) | read |
| tint neutral (128,128,128) | `TintAtlas.cs:104-112` | `UncompressTintColor`, `functions_terrain.fxh:95-126`; docs/anno1800/island/TINT-COMPOSITION.md | already cited |
| rd3d block-map words/block 8/4/4 | `GameProfiles.cs:23`, ledger `:61-64` | measured on shipped `moderate_3rdparty06_01.a7m → rd3d.data` (GritMap2 64×64×8, SlushMap 64×64×4, TintsMap 128×128×4) | ledger comment |
| RDA format 2 | `GameProfiles.cs:23` | RDA "Resource File V2.2" magic (comment in place) | read |
| 916440 | `GameProfiles.cs:20` | Steam AppId — an identifier, not a render value | read |
| quality LOD distances / compiled fallback 20/60/140/200/400 | `EngineQualitySettings.cs:69,171-181` (not owned; scanned) | shipped XML + `0x141C720F0`; cited in file | read |
| prop placement transforms, GUIDs, variations | `IslandPlacementAssets.cs` (whole file) | `assets.xml` + `.cfg`/`.prp` chain; nothing invented, absence classified | read |
| page-set Flag bitmaps (height/tint grids read, not computed) | `IslandSceneLoader.cs:542-598` | rd3d `…/Flags` `width`/`height`/`map` attributes | read |

## 3. Neutral / viewer-rule values kept (comments added where missing)

| value | file:line | verdict | note |
|---|---|---|---|
| 44 B / 4 B chunk byte size | `Terrain.cs:38` | neutral | derived from `TerrainVertex` layout (11 floats) + u32 index; not a game value |
| epsilons 1e-4 / 1e-3 / 0.001 / ×1000 dedup quantisation | `Terrain.cs:474,476,514,521,529,835,844` | neutral | numeric precision; the ×1000 duplicate-detection key is now commented as viewer precision (`:501-507`) |
| `Exposure ?? 1`, `ToneMapWhite ?? 1`, `ToneMapMaxLinear ?? 0`, ambient 0 / diffuse 1, magenta sentinel | `Terrain.cs:91-94,702-705,977-984` | neutral | each missing-field branch prints NOT FOUND / RenderOmission |
| tint atlas cap 8192 | `TintAtlas.cs:91-94` | viewer GPU budget | now commented: no shipped file states an atlas cap; the downscale prints at runtime (`:99`) |
| camera start defaults Pitch 0.875 / Distance 100 / FOV 0.55 / SceneRadius 100 / Min 0.5 / Max 100000; Frame factors 0.02·r / 0.25 / 20·r / 100; FitDistance floor 2 | `Camera.cs:29-52,109-118,129` | viewer controls | now commented as viewer defaults; the shipped preset replaces all of them (`ViewerApp.cs:19-40`) and its absence is a printed RenderOmission (`ViewerApp.cs:44`) |
| NearPlane 0.02/0.01/0.05, FarPlane ×10 / +6·r | `Camera.cs:167-186` | viewer projection rules | now commented: the engine's runtime near/far were not recovered; the *pair* is the engine's `cProjDesc` (`constants.fxh:218`) but the fractions are viewer-derived |
| orbit sensitivity 0.008 / zoom step 0.88 / damping 14 / PitchLimit ±1.5533 | `Camera.cs:22-25` | viewer controls | class doc: "Interaction sensitivity and damping remain viewer controls"; pole guard |
| preset fallback ±1.5533 when MinPitch/MaxPitch absent | `EngineCameraPreset.cs:79-83` | viewer pole guard | now commented; shipped attributes always win |
| `PropIndexSize = 4` | `IslandSceneLoader.cs:23-24` | format constant | now commented: Int32 width of the shipped `PropGrid/Instances/None/Index` cell |
| `MaxChainFiles = 64` | `IslandPlacementAssets.cs:30` | viewer guard | already commented ("bounds the reference walk so a malformed document cannot loop") |
| `TexelTiles` tileSize 16 default | `TexelTiles.cs:20` | editor bookkeeping | dirty-tile granularity, off the render path |
| `IslandPreviewAssets` 18 / 4 / 32 / 4096 | `IslandPreviewAssets.cs:19-25` | dead editor constants | no consumer (grep); preview-crop editor rules, off the streaming/render path — noted, not changed |
| `TerrainHeightEncoding` 32767 `LegacyFineHeightRawZero`, `GameFileChecksum.MaximumSaltDistance` (Formats, not owned) | `TerrainHeightEncoding.cs:20` | legacy/editor | legacy fine-height raw zero kept as-is; Formats file out of scope |

## 4. Known labelled omissions — confirmed still truthful (task item 3)

| omission | file:line | run-log proof (this sweep) |
|---|---|---|
| water plane extent | `ViewerApp.cs:78` | `RenderOmission water plane: the engine ocean is unbounded and ships no extent; the viewer quad covers 825.6 WS …` |
| camera Height horizontal-offset | `ViewerApp.cs:38` | `RenderOmission camera height: 0x1413e57d0 offsets the eye by Height along a HORIZONTAL direction (the y lane is multiplied by zero at 0x1413e5abc) …` |
| MinFromHeight/MinTerrainDistance clamp | `ViewerApp.cs:40` | `RenderOmission camera terrain constraint: the engine ships MinFromHeight 5.0 and MinTerrainDistance 2.0 …` |

## 5. Streaming-path identity assertions (task item 4)

Owned code follows the audit-proven identities (`IslandGeometryAudit.cs:31-36`) and says so in
comments: LOD/node grid from shipped `LevelSizeX/Z` (`Terrain.cs:364-365`), mesh page grid
`ceil(LevelSize/NodesPerMeshCluster)` (`Terrain.cs:362-363`), height/tint page grid
`GridWidth/(PageSize·2^L)` (`Terrain.cs:129-139,178-195`; `TintAtlas.cs:14-22` — a tint page is
placed by its own world rectangle, never the mesh page span), `UnitScale` from the header
everywhere. No place was found that violates them. LOD *selection* reads the shipped
`enginesettings` LODDistances table (`Terrain.cs:321-352`) with the `HasMeshArray`/page fallback;
residency in `Dx12Viewer.UpdateResidency` (`:3844-3877`, not owned) is a pure function of camera
position + the cited 80 MiB budget — no distance margin or typed cull constant is involved.

## 6. Notes on files this agent does not own

1. **`src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.cs:46,538`** (INVENTED-AUDIT P1-7) — the
   `alpha >= 128` gate is gone from `Average()` (every texel is averaged; the engine samples and
   never averages, `terrain_baking.fx:317-320`) and `MaxSamplesPerTexture` carries a comment
   marking it a viewer sampling budget. The cliff-diffuse → albedo composite is also gone (no
   shipped counterpart: `terrain.fxh:1264`, `:1161`) — see
   `docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md` §3.
2. **`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs:34-37`** — `EngineResidencyBudget = 80 MiB` is
   correctly cited (`0x14f9937f0`).
3. **`src/IslandEditor.Viewer/Environment/Water.cs`** — scanned, clean: the one-grid-width quad margin is
   documented as a viewer approximation (`:84-88`), colour is `<Water><WaterColorDeep>`, every
   missing document prints NOT FOUND, and the extent omission prints in `ViewerApp.cs:78`. The
   `WaterPlane` record lives in `Water.cs`, not in a `WaterPlane.cs` file.

## 7. Verification

- `dotnet build src/IslandEditor.Viewer/IslandEditor.Viewer.csproj -c Release -t:Rebuild` →
  **Build succeeded, 0 warnings, 0 errors** (one retry needed twice while concurrent agents'
  WIP in `RdmMesh.cs`/`Dx12Viewer.cs` was mid-edit — those files are not owned by this sweep).
- Headless game-folder smoke check (`moderate_3rdparty06_01`, `--screenshot …\sweep-agent.png
  --size 1280x720`): screenshot **2,011,804 B**; log carries the new lines —
  `albedo per-pixel material path: 256x256 material map (block 2), 28 material diffuse map(s), 28 normal map(s)`,
  `stream working set … B; shipped TerrainCacheSizeFactor 1.55 …; applied residency budget
  = engine 80 MiB (0x14f9937f0, 0x14f993842 …)` — plus the usual `terrain/lod/placement/framing/
  tint/camera` lines and the three confirmed RenderOmissions.
- Population gates after a renderer/loader change (AGENTS.md): `SequenceCore --island-audit
  "<game>" <csv>` with no island filter (300 PASS + 1 FINDING, the `_benchmark` fixture),
  `IslandViewer --dump-props` over the full island list (`0 unresolved reference(s)` or a
  classified `RenderOmission`), one headless frame per island, and at least one render per world
  size. The single-island screenshot above is a smoke check, not the acceptance run; the gate
  table and reports are in `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.
  Note: the final in-tree `-t:Rebuild` collided repeatedly with concurrent agents' running
  IslandViewer instances (MSB3061 on `bin\…\IslandViewer.exe`); the final build was therefore
  verified with `dotnet build … -c Release -o %TEMP%\opencode\sweepbuild` (Build succeeded,
  0 errors, no project-file change) and the screenshot was run from that output. The earlier
  in-tree rebuild + game-folder screenshot (§7 bullets 1-2) ran on the same sources.
