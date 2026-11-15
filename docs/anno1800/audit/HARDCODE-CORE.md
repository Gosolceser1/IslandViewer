# Hardcoded / predefined values — `src\IslandEditor.Core`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit and fix pass over every `*.cs` in `src\IslandEditor.Core` (excluding `obj\`). Only this
project was edited.

Method: read every file in the project, cross-checked against the prior findings in
`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` (§3.2–§3.7), `docs\anno1800\archive\HARDCODE-SWEEP.md`, `docs\anno1800\audit\HARDCODE-AUDIT-TABLES.md`
and the preview reference (`docs\audit\PREVIEW-*.md`), then classified each literal as:

- **shipped** — read from a game file / shipped shader line / decompiled address;
- **binary-format constant** — a field width, stride, magic or bit layout defined by the container
  or shader (allowed);
- **neutral** — 0 / 1 / identity for missing data, reported as `NOT FOUND` / `RenderOmission`;
- **viewer/editor rule** — derived from the frame/device/input or an editor-only setting, never
  standing in for a shipped value.

Build: `dotnet build src\IslandEditor.Core\IslandEditor.Core.csproj
-p:BaseOutputPath=C:\Users\vadim\AppData\Local\Temp\opencode\build-core\` → **0 warnings, 0 errors**.
`IslandEditor.Sequence` and `IslandEditor.Viewer` also build (0 warnings, 0 errors) against the
changed Core.

---

## 1. Literals removed or replaced

| # | file:line (after edit) | value (before) | what it means | shipped source / class | fixed? | why |
|---:|---|---|---|---|---|---|
| 1 | `Data\RockSurfaceOptions.cs:11` | `Strength 0.6` | rock-detail generator strength | NOT FOUND (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.6) | **removed** → `double? Strength = null` | editor-only look value with no shipped source; an unset field is now NOT FOUND |
| 2 | `Data\RockSurfaceOptions.cs:11` | `Frequency 8` | rock-detail frequency | NOT FOUND (§3.6) | **removed** → `int? Frequency = null` | same |
| 3 | `Data\RockSurfaceOptions.cs:11` | `Angle 90` | rock-detail angle | NOT FOUND (§3.6) | **removed** → `int? Angle = null` | same |
| 4 | `Data\RockSurfaceOptions.cs:11` | `Seed 1` | generator RNG seed | NOT FOUND (§3.6) | **removed** → `int? Seed = null` | same |
| 5 | `Data\TintDetailOptions.cs:11` | `Strength 0.65` | tint-detail generator strength | NOT FOUND (§3.6) | **removed** → `double? Strength = null` | same |
| 6 | `Data\TintDetailOptions.cs:11` | `Scale 8.0` | tint-detail scale | NOT FOUND (§3.6) | **removed** → `double? Scale = null` | same |
| 7 | `Data\TintDetailOptions.cs:11` | `Seed 1` | generator RNG seed | NOT FOUND (§3.6) | **removed** → `int? Seed = null` | same |
| 8 | `Models\SurfaceDetailState.cs:21` | `FineNormalStrength 0.5` | fine-normal generator strength | NOT FOUND (§3.6 class of defect) | **removed** → `double?` | editor-only look value; no shipped file states it |
| 9 | `Models\SurfaceDetailState.cs:25` | `FineNormalSeed 1` | fine-normal RNG seed | NOT FOUND | **removed** → `int?` | editor-only seed |
| 10 | `Models\SurfaceDetailState.cs:27` | `FineHillStrength 1.0` | hill-normal generator strength | NOT FOUND (1.0 was a typed identity, not a shipped value) | **removed** → `double?` | a typed default for a look parameter |
| 11 | `Models\SurfaceDetailState.cs:33` | `HillNormalStrength 0.4` | hill-normal strength | NOT FOUND | **removed** → `double?` | same |
| 12 | `Models\SurfaceDetailState.cs:50` | `OriginalSetName "terra_01.xml"` | material-set name | **shipped**: the engine's `SerializeBinary` default is `data/config/engine/material_sets/terra_01.xml` (`docs\anno1800\audit\PROJECT-AUDIT-SEQUENCE.md:332`); it already lives in `GameProfile.DefaultMaterialSetName` | **removed** → `string.Empty` | the shipped default belongs to the profile, not repeated in a model |
| 13 | `Models\IslandPreviewAssets.cs:9-13` | `EmptyBackgroundLuma 18` | preview crop background threshold | NOT FOUND (`docs\anno1800\archive\HARDCODE-SWEEP.md:77`) | **removed** (dead constant) | no consumer; a crop must derive from the image's own bounds |
| 14 | `Models\IslandPreviewAssets.cs:9-13` | `MinimumCropMargin 4` | preview crop margin | NOT FOUND | **removed** (dead constant) | same |
| 15 | `Models\IslandPreviewAssets.cs:9-13` | `CropMarginDivisor 32` | preview crop margin divisor | NOT FOUND | **removed** (dead constant) | same |
| 16 | `Models\IslandPreviewAssets.cs:9-13` | `MaximumPreviewSize 4096` | cap on the map image | **forbidden cap** on a game asset (AGENTS.md) | **removed** (dead constant) | 4096 is neither the image's size nor a shipped limit; the image's own dimensions decide |
| 17 | `Models\Rd3dDefinition.cs:20` | `MaterialIDBlockSize = 2` | `Terrain/MaterialIDBlockSize` fallback | **shipped field**: engine default **4** (`docs\anno1800\readers\READER-RD3D-HEADER.md:154`), measured islands **2** (`docs\anno1800\archive\DECODED-ISLANDS-STUDY.md:31`) | **removed** → default `0` = NOT FOUND | a fallback of 2 silently applied to a document that declares another value |
| 18 | `Data\TerrainMaterialMap.cs:18` | `MaterialIdBlockSize = 2` | same field in the packed map | same as #17 | **removed** → default `0` = NOT FOUND | same; `BlockWidth/BlockHeight` return 0 until the loader sets it |
| 19 | `Data\TerrainHeightEncoding.cs:207-219` | `InferSampleEncoding` thresholds `> 49152`, `<= 8192`, `< -0.5` | guessed height encoding from value ranges | NOT FOUND (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.4) | **removed** → returns `Unknown` | a wrong guess silently changes every height; an undeclared encoding is now NOT FOUND |
| 20 | `Data\TerrainHeightEncoding.cs:118,128-135` | `SampleToWorldHeight` fallback to `InferSampleEncoding` | recursive guess when encoding unknown | — | **removed** → `UnknownEncodingWorldHeight()` prints `RenderOmission` once and returns neutral 0 | no shipped rule infers the encoding |
| 21 | `Data\TerrainHeightEncoding.cs:190-192` | `ResolveCoarseHeightMapEncoding(null) → GameDataRawUInt16` | encoding for a missing map | — | **removed** → `Unknown` | a missing map has no encoding; the old value was a guess |
| 22 | `Data\TerrainHeightEncoding.cs:145` | `WorldHeightToRawSample` default arm → `WorldHeightToGameDataRaw` | target encoding fallback | — | **removed** → `UnknownEncodingRawSample()` prints `RenderOmission` once and returns neutral 0 | same guess, reverse direction |
| 23 | `Data\TerrainHeightEditState.cs:20` | `SampleEncoding = GameDataRawUInt16` | editor height-edit default | shipped field; NOT FOUND when the document omits it | **removed** → `Unknown` | same §3.4 defect: do not pick a scale for the user |
| 24 | `Data\TerrainHeightEditState.cs:46` | `Unknown → GameDataRawUInt16` in `Reset` | coercion | — | **removed** → keeps `Unknown` | same |
| 25 | `Data\TerrainHeightEditState.cs:63` | `Unknown → GameDataRawUInt16` in `MarkGameDataSample` | coercion | — | **removed** → keeps `SampleEncoding` (possibly `Unknown`) | same |
| 26 | `Data\TerrainVertexAttributeCodec.cs:104,112,135` | `rawUnitScale = 1f / 32f` (three defaults + fallback) | world units per grid step | **shipped field** `Terrain/UnitScale` = 0.03125 on the measured island; a default for a document field (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.5) | **removed** → parameter is required; non-positive/non-finite throws | a document with another `UnitScale` got normals at the wrong scale |
| 27 | `Data\ActiveMapGridMaskCodec.cs:17` | bare `8.0` / `* 8` in 12 places | world units per ActiveMap cell | **INFERRED, corroborated**: 4096 steps × 0.03125 = 128 WS / 16×16 ActiveMap = 8 (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.2) | **named** `RootUnitsPerCell = 8`; all uses replaced | the value is derived from two shipped header fields; naming it removes the magic and the world-vs-grid-step hazard |
| 28 | `Games\EngineIni.cs:54` | `"Anno 1800"` Documents folder | engine.ini product folder | **shipped path**: `%USERPROFILE%\Documents\Anno 1800\config\engine.ini` (`docs\anno1800\engine\ENGINE-DEBUGGING.md:11,223`) | **moved** to `GameInstallEvidence.UserConfigFolder`; `DefaultPathFor(GameProfile)` | the engine layer no longer carries a game name |
| 29 | `Games\GameInstall.cs:37` | `"Anno 1800, Anno 117"` in a user message | supported-game list | profile data | **removed** → `GameProfiles.All.Select(p => p.DisplayName)` | the list comes from the profiles, including the fact that 117 is not implemented |
| 30 | `Games\GamePathTable.cs:6` | `PostEffectsFile = "config/engine/posteffects/post/default.pfx"` default | shipped post-effect chain path | **shipped path** (`docs\anno1800\engine\ENGINE-AA-SSAO-BLOOM.md` §3.1:702) | **removed** → required parameter; `GameProfiles` passes it | a shipped path was a default in the generic path-table record |

Supporting edits: `Games\GameInstallEvidence.cs:8` (new optional `UserConfigFolder`),
`Games\GameProfiles.cs:20` (passes the Documents folder and the post-effect path, both cited).

---

## 2. Literals kept — proved shipped / format / neutral / rule

| file:line | value | what it means | class | why it stays |
|---|---|---|---|---|
| `Games\GameProfiles.cs:23` | `SeaLevelWorldMetres = 0f` | sea-level offset | **neutral / INFERRED** | no shipped file states it; raw 0 → world 0 and the reflection mirror plane (`constants.fxh:235`); declared in the provenance ledger (`GameProfiles.DeclareLiterals`) |
| `Games\GameProfiles.cs:23` | `TerrainBakedTexSize: 512` | albedo bake edge | **shipped** | `TERRAIN_BAKED_TEX_SIZE = 512`, GlobalDefines of the compiled terrain effect (`docs\anno1800\engine\ENGINE-TERRAIN-SURFACE.md` §1:54-55), define registered at `0x141e09d10`; declared as Game |
| `Games\GameProfiles.cs:23` | block-map words `8 / 4 / 4` | GritMap2 / SlushMap / TintsMap | **shipped** | measured on `moderate_3rdparty06_01.a7m → rd3d.data`; declared as Game |
| `Games\GameProfiles.cs:24-36` | `ShaderID → ObjectShaderFamily` table | object shader family | **project decoding** | the ids are shipped in `.cfg <ShaderID>`; the mapping is this project's decoding and every entry is declared as a literal |
| `Games\GameProfiles.cs:36` | `"terra_01.xml"` | default material set | **shipped** | engine `SerializeBinary` default `data/config/engine/material_sets/terra_01.xml` (`docs\anno1800\audit\PROJECT-AUDIT-SEQUENCE.md:332`); profile data |
| `Games\GameProfiles.cs:20` | `Bin/Win64/Anno1800.exe`, `maindata`, `^data0\.rda$`, `916440` | install evidence | **install identifiers** | not render/island content; used to detect the install |
| `Games\GameProfiles.cs:20` | path table + engine textures | shipped file locations | **shipped paths (profile)** | the profile is the game adapter; every path is a shipped location |
| `Games\GameIslandFormats` / `GameProfiles.cs:23` | `(2, 1)` | island RDA version / editor zlib level | **format + editor budget** | 2 = RDA "Resource File V2.2" magic (proven); 1 is an editor re-encode choice, declared as Budget |
| `Games\GameIslandValidation.cs:16` | six block names | required gameplay blocks | **shipped** | direct children of `GameSessionManager` in a shipped `gamedata.data` |
| `Games\GameWaterFieldNames.cs:27` | six cbuffer names | water shader constants | **shipped shader lines** | each cited `constants.fxh` / `constants_inland_water.fxh` / `constants_scattering.fxh` |
| `Games\GameEngineConstants.cs:33` | `0.01f`, `1f/3f` in `ShadowDepthBias` | viewer shadow-bias formula | **viewer math** | all three inputs are null for Anno 1800 (NOT FOUND) and the method has no caller; the shape is not a game value |
| `Data\TerrainHeightEncoding.cs:22` | `GameDataUnitsPerRawStep = 1f / 128f` | editor gamedata height decode | **UNKNOWN, editor-only** | no shipped source (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.3); kept for the editor round-trip, no render consumer (the render path uses `CoarseHeightSampler`) |
| `Data\TerrainHeightEncoding.cs:20,24,26` | `1/256`, `32768`, `32767` | mesh/normal height decode | **shipped / legacy** | `UNPACK_POSITION` (`functions_terrain_internal.fxh:8`), `docs\anno1800\island\HEIGHT-PAGE.md:64,132`; 32767 is the legacy fine-height zero |
| `Data\TerrainMaterialPackEncoding.cs:12-18` | `6`, `5`, `31` | 6 slots × 5 bits | **binary-format** | `terrain_baking.fx:885-891`, `docs\anno1800\island\MATERIAL-ID-SPACE.md` |
| `Data\TerrainGroundBlend.cs:8` | `AlphaLevels = 31` | 5-bit splat alpha | **binary-format** | `terrain_baking.fx:885-891` |
| `Data\CoarseHeightSampler.cs:41-47` | `2`, `1/256`, `-12` | CPU height sampler | **shipped** | `DAT_14550d700`, `DAT_14550d480`, `DAT_14550e26c` in `0x141dd8730` |
| `Data\NuggetVertexCodec.cs:62` | `Stride = 16` | `.tmc` vertex size | **binary-format** | `141ddf2dd TEST AL,0xf`, `141ddf2e3 SHR RDX,0x4` |
| `Data\NuggetVertexCodec.cs:81-86` | `256`, `128`, `65535` | vertex unpack | **shipped shader** | `functions_terrain_internal.fxh:8-10`, `terrain.fxh:482-487` |
| `Data\ActiveMapGridMaskCodec.cs:20` | `31`, `32` | 32 cells per u32 word | **binary-format** | measured: `Terrain/ActiveMap` 16×16 with `bits` = 64 B = `y · ceil(x/32)` u32 words (`docs\anno1800\audit\PROJECT-AUDIT-CORE.md` §3.1) |
| `Models\IslandPreviewAssets.cs:17-29` | `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage*.png` | island map-image member names | **shipped names** | measured in a shipped bundle: every island carries mapimage / activemapimage / gamemapimage as PNG and DDS (`docs\anno1800\archive\DECODED-ISLANDS-STUDY.md:114`); no consumer currently |
| `Data\NormalMapPage.cs:21` | `DownsampledEncoding = MeshOrNormalRawUInt16` | normal-page sample encoding | **page-type rule** | the class models a normal-map page; its samples are mesh/normal raw uint16 (the page type, not a fallback) |
| `Data\TerrainLocalRegenerationState.cs:16,42,44` | `ExpansionPages 1`, `MaxHigherLods 2`, `AnchorMeshLod -1` | regeneration settings | **editor rule** | editor-only regeneration controls; not island content |
| `Common\TexelTiles.cs:20` | `tileSize = 16` | dirty-tile granularity | **editor rule** | bookkeeping, off the render path |
| `Performance\TerrainMemoryMonitor.cs:18-21` | batch sizes / `805306368` / `2147483648` | memory policy | **editor budget** | declared via `RenderProvenance.DeclareBudget` |
| `Games\GameInstall.cs:13,116` | `MaximumSearchDepth = 4` | install search depth | **viewer guard** | bounds a filesystem walk; not game data |
| `Games\GameArchiveSet.cs:78-85` | rank 0/1/2 | archive load order | **shipped engine order** | `docs\anno1800\engine\ENGINE-STREAMING.md` (dataN → locale → benchmark) |
| `Games\EngineGlobals.cs`, `Games\EngineIni.cs` | nullable fields | engine settings | **shipped / null = NOT FOUND** | every field is read from the shipped/engine-written file; absence stays null |
| `Compatibility\LegacyProductNames.cs` | tool names | saved-project compatibility | **tool identity** | describes the editor, not the island |
| `Common\GpuDeviceLoss.cs` | DXGI HRESULTs | device-loss codes | **API constants** | Windows/DXGI values |
| `Common\DiagnosticsRetention.cs` | `8` sessions / `256 MiB` | diagnostics retention | **editor policy** | local log retention |
| `Localization\TextCatalog.cs` | `"en"` | language | **UI default** | not game content |

---

## 3. Verification

- **Build (required gate)**
  `dotnet build src\IslandEditor.Core\IslandEditor.Core.csproj
  -p:BaseOutputPath=C:\Users\vadim\AppData\Local\Temp\opencode\build-core\` → **Build succeeded,
  0 Warning(s), 0 Error(s)**.
- **Dependent projects** — `IslandEditor.Sequence` and `IslandEditor.Viewer` also build with 0
  warnings / 0 errors against the changed Core.
- **Real game data** — the reader gate is the whole population, not one island:
  `SequenceCore --island-audit "<game>" <out>` with no island filter gives **300 PASS, 1 FINDING**
  (the finding is the `_benchmark` fixture) — `docs\anno1800\audit\ALL-ISLAND-TESTS.md`. The CSV carries
  `materialIdBlockSize` and `unitScale` per island (`2` / `0.0313` on `moderate_3rdparty06_01`), so
  removing the typed `2` did not change the data path: the loader still takes the value from
  `rd3d.data`.
- **Profile-derived engine.ini** — `SequenceCore --engine-ini` resolved
  `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini`, proving
  `EngineIni.DefaultPathFor(GameProfile)` returns the same path the removed literal did.
- **Not run** — no screenshot/frame comparison was made: no renderer or shader code in
  `IslandEditor.Core` changed, and the only loader-visible change (`MaterialIDBlockSize`) is
  proven above by the audit. A future viewer-side change that consumes these fields is accepted
  only through the whole-population gates in `docs\anno1800\audit\ALL-ISLAND-TESTS.md`.

## 4. Notes and remaining risks

- `TerrainHeightEncoding.InferSampleEncoding` now returns `Unknown` instead of guessing. Any caller
  that relied on the old guess must pass the document's `TerrainHeightSampleEncoding`; the
  `CoarseHeightMap.SampleEncoding` field is the intended carrier. `SampleToWorldHeight(…, Unknown)`
  prints one `RenderOmission` and returns the neutral world height 0.
- `TerrainVertexAttributeCodec.CalculateHeightFieldNormal` now requires `rawUnitScale`. It had no
  caller in this tree; a caller must pass the island's `Terrain/UnitScale`.
- `RockSurfaceOptions`, `TintDetailOptions` and `SurfaceDetailState` are editor-only models with no
  consumer in this tree; their fields are now nullable so “not set” is distinct from a number.
- `IslandPreviewAssets` still holds the shipped map-image member names. They are measured bundle
  names, not viewer choices, but the class has no consumer today; a loader should resolve them
  against the archive's file list rather than assume the exact names.
