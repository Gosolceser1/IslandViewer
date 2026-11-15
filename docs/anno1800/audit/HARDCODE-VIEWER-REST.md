# Hardcode audit — viewer files not owned by the terrain/render agent

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Agent: `hardcode-viewer-rest` subagent, 2026-11-06.
Scope: every `src/IslandEditor.Viewer/*.cs` **except** `Dx12Viewer.cs`, `Terrain.cs`,
`TerrainMaterialColors.cs`, `TintAtlas.cs`, `Program.cs`, `ViewerApp.cs`, `Water.cs` (owned by
another agent; not edited, not re-reviewed).

Scan basis: full read of `PropModels.cs`, `PlacementGraphic.cs`, `RdmMesh.cs`, `PropDescriptor.cs`,
`PropTerrainHeight.cs`, `ObjectConfig.cs`, `TerrainHeightPages.cs`, `TerrainNormals.cs`,
`TerrainGritMap.cs`, `SkyPass.cs`, `ShadowPass.cs`, `SkyAtmosphere.cs`, `AmbientSettings.cs`,
`Camera.cs`, `EngineCameraPreset.cs`, `EngineQualitySettings.cs`, `DdsTexture.cs`,
`GpuTextureDecode.cs`, `ShippedPost.cs`, `BloomSettings.cs`, `EyeAdaptationSettings.cs`,
`ColorGradingLut.cs`, `SkyCube.cs`, `FailureMarkers.cs`, `SoftwareRasterizer.cs`, `Probe.cs`,
`TextOverlay.cs`, `PngWriter.cs`, `DebugLog.cs`, `Win32Window.cs`; then `rg` for numeric literals
(`\d+\.\d+f`, `= *\d+`, `"data/…"`), for `?? <default>` fallbacks, and for `Vector3.One/Zero`
material defaults. Every retained game value cites a shipped file field, a shipped shader
`file:line`, or a decompiled `address + line` (AGENTS.md). Every retained non-game value is labelled
as a **viewer rule** or a **neutral identity**.

The previous sweep (`docs/anno1800/archive/HARDCODE-SWEEP.md` §3) already audited `Camera.cs` / `EngineCameraPreset.cs`
start-state defaults and kept them as viewer controls; this audit confirms that verdict and only
removed the *duplicate copies* of those literals.

Verdict counts: **invented values removed or replaced: 4 sites** · **silent defaults now reported:
4 sites** · **typed/duplicated structural constants made single-source or document-driven: 5
sites** · **documentation/citation-only fixes: 2** · **dead hardcoded path removed: 1** ·
**shipped values kept with a citation: 25 rows** · **viewer rules / neutral identities kept and
labelled: 30 rows**.

---

## 1. Fixed — invented or silently-defaulted values

| # | file:line (after) | value | what it means | shipped source / verdict | action + why |
|---|---|---|---|---|---|
| 1 | `SoftwareRasterizer.cs:20` | `Background = (140, 173, 209)` → `(0, 0, 0)` | clear colour the CPU fallback paints behind terrain/water | **no shipped source.** No file states the engine's render-target clear; the GPU frame is fully covered by the sky pass (`SkyPass.cs:568`), and `Dx12Viewer.ClearColor` is black. `(140,173,209)` was a typed sky blue. | **fixed**: clear to the viewer's own clear `(0,0,0)` and print `RenderOmission software rasterizer background` (`SoftwareRasterizer.cs:38`). Verified in the `--software` run log. |
| 2 | `SoftwareRasterizer.cs:80` | water plane `Y = 0f` (×6 corners) | sea level the software water quad is drawn at | declared provenance constant `game.sea_level_world_metres` = `GameEngineConstants.SeaLevelWorldMetres` (INFERRED 0, `GameProfiles.cs:69`, ledger row) | **fixed**: read the declared constant instead of a typed `0f`, so the value is traceable and cannot drift from the GPU water pass. |
| 3 | `Camera.cs:38-43` | `StartPitch 0.875`, `StartDistance 100`, `StartFieldOfView 0.55`, `StartSceneRadius 100`, `StartMinDistance 0.5`, `StartMaxDistance 100000` | pre-preset camera start state | **viewer controls**, previously audited (`docs/anno1800/archive/HARDCODE-SWEEP.md:70`); the shipped `camera.xml` default preset replaces Pitch/FOV/distance/zoom range in `ViewerApp.cs:19-40` and its absence is a printed omission | **fixed (duplication only)**: one named constant per value. `Frame()` repeated `Pitch = 0.875f` and `_goalFieldOfView = 0.55f` literally (`Camera.cs:106,125`); both now use the single constants, so the start state cannot diverge. Values unchanged. |
| 4 | `Camera.cs:26`, `EngineCameraPreset.cs:88-89` | `PitchLimit 1.5533` duplicated as `±1.5533f` | pole guard used when a shipped `<Preset>` omits MinPitch/MaxPitch | **viewer rule** (just under ±90°); the shipped attributes win whenever present | **fixed**: `OrbitCamera.PitchLimit` is now `public const` and `EngineCameraPreset` uses `±OrbitCamera.PitchLimit`; the second copy is gone. |
| 5 | `TerrainGritMap.cs:62,65` | `TexelsPerBlock = 4`, `BlockBytes = 16` | island grit-map geometry | `4×4 texels / 16 B` is the **BC5 block format**, not an island value; the island's own ratio is in `GritMapWidth/GritMapHeight` vs `GritMap2/width/height` | **fixed**: renamed to `Bc5TexelsPerBlock` / `Bc5BlockBytes` (format constants) and the island ratio is now **derived** from the two shipped grids (`TerrainGritMap.cs:226-236`), then only accepted when it equals the BC5 block edge. An island with a different ratio now reports it instead of being forced through 4. |
| 6 | `ObjectConfig.cs:33` | `DefaultDiffuseTexture = "data/graphics/effects/default_model_diffuse.png"` | a "default diffuse" path constant | **dead**: no reader, no consumer (`rg DefaultDiffuseTexture` → definition only) | **removed**. A typed shipped path that nothing reads is a future silent default. |
| 7 | `ObjectConfig.cs:259-266` | `DIFFUSE_ENABLED ?? "1"` | a `.cfg` MATERIAL with no `DIFFUSE_ENABLED` key samples its diffuse | **no engine reader found** for the absent-key case; 1 is the reference preview's behaviour | **fixed**: kept as the assumption but now printed once as `RenderOmission .cfg material DIFFUSE_ENABLED` when a MATERIAL omits the key (it does not fire on `moderate_3rdparty06_01`: all materials declare it). |
| 8 | `PropDescriptor.cs:112,148-153` | `cDiffuseColor ?? Vector3.One` | prop albedo when a `.prp` `<Material>` omits the key | neutral identity (1,1,1); no shipped value to read | **fixed (reporting)**: a missing `cDiffuseColor` now prints `RenderOmission prop albedo` once per process instead of being applied silently. |
| 9 | `PropModels.cs:100,106,168` | `PropMaterial.Default` when a `.prp` declares no `<Material>` | flat white/opaque prop | neutral identity; nothing shipped says what to bind | **fixed (reporting)**: counted (`propsWithoutMaterial`) and printed as `RenderOmission props without a material`. Does not fire on this island (103/103 descriptors carry a material). |
| 10 | `SkyAtmosphere.cs:400-419` | `Parse() → 0f` on a non-numeric graph value | a shipped atmosphere graph number that does not parse | neutral identity 0 | **fixed**: now prints `NOT FOUND atmosphere value '<text>' in <graph> <lane> is not a number; using 0`, once per value — the same rule `AmbientSettings.Parse` (`AmbientSettings.cs:276`) already applied. |
| 11 | `EngineQualitySettings.cs:249-275,430` | `new float[5]`, `for lod < 5`, `d[0]..d[4]` | LOD ladder length | the document declares the ladder (`<LOD0>..<LOD4>` in `enginesettings/default.xml:3-77`) | **fixed**: every `<LODn>` is read into a `SortedDictionary<int,float>`; a gap or unparsable entry prints `NOT FOUND … LOD index(es) n …`, and `Describe` joins whatever the tier ships. No typed count remains. |
| 12 | `EngineQualitySettings.cs:176` | `return 5` past the ladder | engine's "not drawn" LOD sentinel | `FUN_141e50380` scans 5 slots and returns 5 when none matched | **fixed**: `NotDrawnLevel` names the sentinel for an invalid tier; past a valid ladder the method returns that ladder's own length (5 on the shipped document). |
| 13 | `EngineQualitySettings.cs:430` | `TierOrder[tier]` | tier label | `TierOrder` is an **INFERRED** English name table (`:398`, reported by the caller) | **fixed**: a document with more tiers than labels now falls back to its own `QualityLevelN` name instead of throwing. |
| 14 | `GpuTextureDecode.cs:39-45` | `SampleSize = 256` (doc said "64×64") | readback target edge for a block surface | **viewer rule**: a readback size; the engine samples the full-resolution block texture and never reads it back | **fixed (documentation)**: labelled a viewer rule and the stale `64×64` text corrected; value unchanged. |
| 15 | `PlacementGraphic.cs:41` | `MaxPropDepth = 4` | `PROP` nesting bound | **viewer guard**, matching the reference preview (`desktopmodels.py:23 MAX_DEPTH=4`, `docs/anno1800/preview/PREVIEW-MODULE-INVENTORY.md`) | **fixed (citation)**: cites the reference bound and states that every truncation is reported by `Resolve`'s missing list. |

---

## 2. Kept — shipped value with a citation

| file:line | value | what it means | source |
|---|---|---|---|
| `ShadowPass.cs:43` | `MapSize 2048` | shadow-map edge in texels | `141e9da70` writes `+0x1e4 = 0x800`, `+0x1e8 = 0x800`; `141ea05d0` copies them into the descriptor |
| `ShadowPass.cs:56` | `ShadowNearPlane 1.0` | ortho near | `shadow.fx:449 const float shadowNearPlane = 1.0;` |
| `ShadowPass.cs:59` | `ShadowFarPlane 800.0` | ortho far | `shadow.fx:450 const float shadowFarPlane = 800.0;` |
| `ShadowPass.cs:65` | `LightSpaceZPadding 10.0` | AABB z pad | `shadow.fx:433 float zOffset = 10.0;` (used `:439-440`) |
| `ShadowPass.cs:72` | `DepthBiasCoefficient 0.0004` | depth-compare bias | `functions_shadow.fxh:312 zBias = 0.0004 * AbsPow(avgLength, 1/3)` |
| `ShadowPass.cs:79` | `MaxShadowDistanceWS 500.0` | shadow reach | `functions_shadow.fxh:12 #define MAX_SHADOW_DISTANCE_WS 500.0` |
| `ShadowPass.cs:86` | `CascadeOverlapFactor 1.1` | partition overlap | `functions_shadow.fxh:23 #define SHADOW_CASCADE_OVERLAP_FACTOR 1.1` |
| `ShadowPass.cs:97,100` | `44` / `56` B strides | terrain / prop vertex layout | the viewer's own `Dx12Viewer` layouts (`:1646-1652`, `:1780-1789`); a device/layout rule, not a game value |
| `SkyPass.cs:347` | `cloudIntensity 2.0` | cloud scale | `sky.fx:228 const float cloudIntensity = 2.0;` |
| `SkyPass.cs:82` | `Bc3BlockBytes 16` | BC3 block size | D3D block-compression layout |
| `SkyPass.cs:22-24` HLSL | `0.0001`, `2.2`, `4.0`, `0.3`, `16.0`, `30.0`, `64.0`, `0.86`, `1.2`, `2.5`, `3.0`, `0.8`, `0.5` | sky/cloud maths | the shader body is the shipped `sky.fx` / `include/functions_sky.fxh` / `functions_scattering.fxh` ported line-by-line; each block carries its `file:line` in the source |
| `SkyAtmosphere.cs:32` | `ScalarGraphGrey 0.627451` | constant grey the scalar graphs carry in rgb | shipped ambient document format (`moderate_global_03.xml:153-157`); asserted per key and reported if broken |
| `AmbientSettings.cs:74` | `Gamma 2.2` | `pow(rgb, 2.2)` | `DAT_14550da78` (engine's gamma constant) |
| `AmbientSettings.cs:324-327` | `Sunrise 0.25`, `Sundown 0.75`, `DipHalfWidth 1/13`, day/dawn/night indices | prefiltered-cube selection | `functions_pbr_lighting.fxh:21-36` / `PrefilteredCubeSelection.Select` |
| `ObjectConfig.cs:33` | `DiffuseDisabledValue 0.5` | model shader's constant when `DIFFUSE_ENABLED=0` | `include/model_common.fxh:325,361` |
| `ObjectConfig.cs:36` | `ModelAlphaRef 0.3` | model cutout threshold | `include/model_materials.fxh:39 #define ALPHA_REF 0.3` |
| `ColorGradingLut.cs:21` | `Size 32` | 32³ grade table | shipped LUT chart layout (`0,0)-(1024,32)` = 32 slices of 32×32, `docs/anno1800/engine/ENGINE-ATMOSPHERE.md §4.3`); the D3D `Texture3D` dimension. Not changed because `Dx12Viewer.cs:3243` consumes it as a compile-time size |
| `ShippedPost.cs:92` | `BlueNoiseSize 32` | blue-noise texture edge | `constants.fxh:11 BLUE_NOISE_TEX_SIZE 32` |
| `ShippedPost.cs:89` | `BlueNoisePath` | blue-noise source | `IslandRenderDependencies.BlueNoisePath` (engine literal `0x14520a9c0`) |
| `FailureMarkers.cs:37` | `ConfigPath` | failure-highlight config | engine-written `engine.ini` `Debugging/FailureConfigFileName` (`docs/anno1800/engine/ENGINE-DEBUGGING.md §1`) |
| `DdsTexture.cs:19,44-45,52-56` | `128`, `0x20534444`, `0x30315844`, DXGI 70-84, `DXT1/3/5/ATI1/ATI2` | DDS header/format identifiers | the DDS format itself + engine loader `0x141db9090` (quoted in-file `:336-343`) |
| `EngineQualitySettings.cs:69` | `[20,60,140,200,400]` | compiled LOD fallback | `0x141C720F0` (cited in-file). **Unused by design** — the document's values are used, and a missing document returns null with `NOT FOUND`; kept only as the documented compiled default |
| `EngineQualitySettings.cs:398` | `TierOrder` names | tier label table | **INFERRED** from the LOD numbers (the document names tiers `QualityLevel0..4` only); reported as an omission by the caller. Label only — never used to pick a distance |
| `PropTerrainHeight.cs:49` | `"Terrain/CoarseHeightMap"` | the field tag | `rd3d` element written by `CTerrainIsland::SerializeBinary 0x141dd6890` |
| `TerrainHeightPages.cs:33-34` | `PageSize + 2·Border` | stored page grid | rd3d `Terrain/PageSize`, `Terrain/HeightPageBorderTexels`; destination size `FUN_141dd4610` lines 4995-4996 |

---

## 3. Kept — viewer rule or neutral identity (labelled, never content)

| file:line | value | classification | why it may stay |
|---|---|---|---|
| `Camera.cs:27-29` | `OrbitSensitivity 0.008`, `ZoomStep 0.88`, `Damping 14` | viewer controls | input feel; class doc already says so. No shipped input-sensitivity value exists |
| `Camera.cs:132-133` | `radius·0.02 / 0.25`, `radius·20 / 100` | viewer zoom limits | derived from the measured scene radius; the shipped `camera.xml` Min/MaxZoomPreset heights replace them (`ViewerApp.cs:30,35`) |
| `Camera.cs:162` | `FitDistance` floor `2f` | viewer rule | frame-derived guard; now commented. Prevents a degenerate build from putting the eye on the target |
| `Camera.cs:201,210` | `NearPlane` `0.02 / 0.01 / 0.05`; `FarPlane` `×10`, `+6·r` | viewer projection rules | the near/far **pair** is the engine's `cProjDesc` (`constants.fxh:218`) but the fractions are depth-precision heuristics; the engine's runtime values were not recovered. Documented in-file |
| `Camera.cs:152` | `HeightToDistanceScale` floor `0.05` | viewer rule | guards `Height/cos(pitch)` near the pole |
| `EngineCameraPreset.cs:53` | `GamePath "data/config/game/camera.xml"` | shipped path, duplicated | equals `GamePathTable.CameraFile` + `DataFolder`; stated here because `Load` has no profile parameter (the caller is `Program.cs`, owned by another agent). Documented as such |
| `EngineCameraPreset.cs:82` | shipped `Height/Pitch/Fov/MinPitch/MaxPitch` | shipped values | read from the document; reader offsets `0x140b502e0` |
| `SkyPass.cs:735-736` | sphere `48×24` | viewer rule | the engine's sphere generator was not recovered; the shader normalises per vertex and per pixel, so only interpolation changes. Printed as `RenderOmission sky sphere tessellation` |
| `SkyPass.cs:830` | dummy cube `4×4 BC3` | descriptor placeholder | never sampled (only bound behind a `cSkyParams` flag); keeps the SRV valid |
| `SkyAtmosphere.cs:257-280` | `RelativeCameraHeight 0`, `CameraHeightFactor 1`, `SunCosOuterAngle 0`, `SunFalloff 1`, `SunFactor 0`, `Factor 0`, `TimeOfDay (t,1,0,0)`, `DayNight (0,0,1,0)` | neutral identities | producers not recovered (session clock / sun disc); each is named in a `RenderOmission` in `ReportOmissions` (`:302-304`) |
| `AmbientSettings.cs:85` | `variance ?? Vector3.One` | neutral identity | a missing variance is the multiplicative identity; the graph itself still comes from the document |
| `AmbientSettings.cs:374` | `LightingGraph.Evaluate` empty → `Vector3.One` | neutral identity | an empty graph is a document defect; the caller reports the missing graph |
| `PropDescriptor.cs:112-116,206` | `cDiffuseColor ?? 1`, `cAlphaRef ?? 0`, `cEmissiveColor ?? 0`, `PropMaterial.Default` | neutral identities | each missing-key case is now reported (§1 rows 8-9); the record itself is documented |
| `ObjectConfig.cs:111,153-159,197-212` | `DefaultMaterial`; `Position/Scale ?? 0/1`, `Rotation ?? identity`; identity when no `ORIENTATION_TRANSFORM` | neutral identities | "declares none" *is* the identity transform for a `MODEL`/`PROP`; `PlacementGraphic`'s doc states it and the identity is the engine's own no-transform case |
| `PropModels.cs:445,476` | `1e-6f` | numeric precision | comparison tolerance for the alpha-ref and non-unit-scale reports; never a rendered value |
| `RdmMesh.cs:107-116,312` | storage/semantic enums (`3/5/6/7`, `0..4`), index elementType default `3` | binary-format constants | the file's own format descriptor vocabulary (`FUN_144286700:5037-5055`); a missing index-format payload is the u16 default the shipped files use |
| `RdmMesh.cs:579-581,605-608` | `2f/255f - 1f` | packed-vector decode | **UNKNOWN divisor**, inferred from the shipped normals (mean dot 0.876 vs 0.639); printed once as `RenderOmission prop normals`. `+Y` fallback for a degenerate normal is reported per mesh |
| `TerrainNormals.cs:61` | `TexelWorldSize = 1/TexelsPerWorldUnit` | derived | no literal: from `CoarseHeightSampler.TexelsPerWorldUnit` (`DAT_14550d700` = 0.5f) |
| `TerrainHeightPages.cs:370` | `missing.Count < 8` | log cap | how many missing page paths the log lists; the full count is printed separately |
| `PropTerrainHeight.cs:53-57` | `(width−1)/2` | derived | from `CoarseHeightSampler.TexelsPerWorldUnit` (shipped 2 texels/unit) |
| `GpuTextureDecode.cs:37,45` | `Dx10HeaderBytes 148`, `SampleSize 256` | format constant + viewer rule | DDS DX10 header size; readback size labelled (§1 row 14) |
| `SoftwareRasterizer.cs:259` | `1/2.2` | shipped shader tail | `LinearToGamma`, `include/functions.fxh:107-109` / `posteffect_aa_bloom.fx:465`; comment added |
| `SoftwareRasterizer.cs:237` | `0.701/0.172/0.357/0.886` | shipped shader | `psTerrain`'s signed-chroma tint decode (`docs/anno1800/island/TINT-COMPOSITION.md`), already cited in-file |
| `TextOverlay.cs:11-15` | atlas cells `12×22`, font `-18` | tooling | a debug HUD rasterised at run time; no glyph bitmap is hardcoded |
| `PngWriter.cs:28-37` | PNG signature/IHDR bytes | file-format constants | the PNG format |
| `DebugLog.cs:129,312-333` | `MaxLines 2048`, console sizes | tooling/UI | log buffer and console placement; no render effect |
| `Win32Window.cs:15-18,586-587` | `SW_*`, `IDC_ARROW`, `BLACK_BRUSH`, min track `640×360` | Win32/UI constants | window management, not island content |
| `Probe.cs:81,92-97` | stride `NuggetVertexCodec.Stride`, `raw/256−128` | shipped decode | `CTerrainMeshPage::Deserialize 0x141ddecd0`; `functions_terrain_internal.fxh:8` |
| `BloomSettings.cs` / `EyeAdaptationSettings.cs` | none (all values read from the ambient document / constructor immediates) | — | `EyeAdaptationSettings` cites every field to `FUN_141e83f50` immediates; `BloomSettings` reads `BloomBias/BloomBrightness/PostBlur` from the shipped document |
| `SkyCube.cs:23-25` | `DdsMagic`, `HeaderBytes 128`, `FourCcHalf 0x71` | format constants | the shipped 16×16 RGBA16F cube header (verified from the file) |

---

## 4. Not changed, with reason

| file:line | issue | reason |
|---|---|---|
| `EngineCameraPreset.cs:53` | shipped path duplicated from `GamePathTable.CameraFile` | fixing it needs a `GameProfile` parameter on `Load`; the only caller is `Program.cs`, owned by another agent. Documented at the constant instead |
| `ColorGradingLut.cs:21` | `Size` is a compile-time constant | `Dx12Viewer.cs:3243` uses `ColorGradingLut.Size` for a `const int`; converting it to an instance value would require editing an unowned file. It is the shipped 32³ table layout, so it is not an invented number |
| `FailureMarkers.cs:189` | `Float()` returns `0f` for an unparsable shipped config value | the box is drawn from the `.rdm` mesh, not from the config extent (`Report` prints `NOT FOUND` when the config extent disagrees), so a 0 here changes no pixel. Recorded rather than changed to avoid a second reporting path for a debug asset |
| `RdmMesh.cs:579` | packed-normal divisor `255` | already labelled UNKNOWN + `RenderOmission`; no address or shipped prop shader exists to settle it (`docs/anno1800/audit/READER-AUDIT.md §1.2 row 8`) |

---

## 5. Verification

Build (the exact command from the task):

```
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -p:BaseOutputPath=C:\Users\vadim\AppData\Local\Temp\opencode\build-viewer-rest\
→ Build succeeded. 0 Warning(s), 0 Error(s)
```

(Two earlier attempts failed on **other agents' concurrent WIP** — `src/IslandEditor.Core/Data/TerrainHeightEncoding.cs`
and `src/IslandEditor.Sequence/IslandSceneLoader.cs`; neither file is owned or touched by this audit.
The retry after their edits settled built clean.)

Headless run against the real `<game>\maindata` (`moderate_3rdparty06_01`, 1280×720):

- `camera   default preset 9  height 60, pitch 0.875 rad (MinPitch -0.375 MaxPitch 1.4), vertical FOV 0.55 rad  from data/config/game/camera.xml`
  — the shipped preset still wins, unchanged by the constant refactor.
- `quality  UltraHigh … LOD 30/60/100/200/600` and the other four tiers — the document-driven
  ladder parses to the identical numbers, with no `NOT FOUND … LOD index(es)` line (no gaps).
- `coverage grit/cliff 256x256 from 64x64 BC5 block(s) …` — the derived `4×4` ratio accepts the
  shipped raster (256/64 = 4) and the payload length check passes.
- `props    PropGrid 103 prop file(s), 103 descriptor(s), 103 .rdm mesh(es), 2,350 instance(s)`
  with no `RenderOmission props without a material` — every shipped descriptor carries a material.
- `placement .cfg material: … 1 with DIFFUSE_ENABLED=0` and no
  `RenderOmission .cfg material DIFFUSE_ENABLED` — every shipped material declares the key.
- Screenshot `1,059,596 B`, `DX12 1280x720 non-clear 921,600/921,600 (100.0 %)`.

`--software` run (640×360):

- `RenderOmission  software rasterizer background: the engine's render-target clear colour is not recovered; the fallback clears to the viewer's own clear (0,0,0) …`
- `SOFTWARE 640x360 non-background 230,400/230,400 (100.0 %)`, screenshot `98,281 B` — the water quad
  covers the frustum, so the clear colour never reaches the image; the sea-level constant is used
  for the quad's Y.

## 6. Files changed

| file | change |
|---|---|
| `src/IslandEditor.Viewer/Rendering/SoftwareRasterizer.cs` | background neutral + `RenderOmission`; water Y from `GameEngineConstants.SeaLevelWorldMetres`; gamma citation |
| `src/IslandEditor.Viewer/Window/Camera.cs` | six start-state literals → named constants; duplicated Pitch/FOV removed; `PitchLimit` public; FitDistance floor comment |
| `src/IslandEditor.Viewer/Window/EngineCameraPreset.cs` | `±OrbitCamera.PitchLimit`; `GamePath` provenance comment |
| `src/IslandEditor.Viewer/Terrain/TerrainGritMap.cs` | BC5 format constants; texels-per-block derived from the shipped grids |
| `src/IslandEditor.Viewer/ObjectConfig.cs` | dead `DefaultDiffuseTexture` removed; `DIFFUSE_ENABLED` absent-key report |
| `src/IslandEditor.Viewer/PropDescriptor.cs` | missing `cDiffuseColor` report |
| `src/IslandEditor.Viewer/PropModels.cs` | props without `<Material>` counted + reported |
| `src/IslandEditor.Viewer/Environment/SkyAtmosphere.cs` | unparsable shipped number → `NOT FOUND` + neutral 0 |
| `src/IslandEditor.Viewer/Environment/EngineQualitySettings.cs` | document-driven LOD ladder; `NotDrawnLevel`; dynamic `Describe`; safe tier label |
| `src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs` | `SampleSize` labelled a viewer rule; stale 64×64 doc corrected |
| `src/IslandEditor.Viewer/PlacementGraphic.cs` | `MaxPropDepth` citation |
| `docs/anno1800/audit/HARDCODE-VIEWER-REST.md` | this file |
