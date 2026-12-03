# Anno 1800 / Anno 117 viewer — hardcode audit summary (step 1 of the data-driven runtime directive, 2026-11-30)

Four read-only audits of the whole solution (~133k lines). Full tables:
section "Table A: Rendering A-R" below (72 rows), section "Table B: Rendering S-Z, Passes, Water, Environment" below (98), section "Table C: App, Window, Terrain, Assets, Props, EngineConfig, IslandEditor.Rendering" below (~150),
section "Table D: Core, Formats, Dds, Sequence (incl. the file-access stack)" below (114, incl. the file-access stack). Audits are marker/literal searches plus
context reading — extensive, not proven complete.

## Totals (rows; double-tagged rows counted twice)

| category | Rendering A | Rendering B | App/Props/Terrain | Core/Formats/Sequence | total |
|---|---|---|---|---|---|
| HARDCODED-CONTENT | 9 | 9 | 11 | 30 | **59** |
| CITED-ENGINE-CONSTANT | 22 | 22 (+~120 format) | 36 | 22 | **102** |
| VIEWER-RULE | 16 | 20 | 62 | 15 | **113** |
| APPROXIMATION | 12 | 21 | 27 | 19 | **79** |
| SELECTIVE-LOADER | 7 | 6 | 13 | 18 | **44** |
| DISCONNECTED | 6 | 9 | 9 | 10 | **34** |

CITED-ENGINE-CONSTANT is not a defect by itself (exe/shader-cited), but most are *typed copies* — the target is
to read them from data or keep them only as cited binary-format constants.

## Findings grouped by the directive's work order

### Step 2–3 — discovery and asset registry (foundation; blocks everything else)
- **No asset registry.** Every consumer rescans `source.Paths` with its own filter; fallbacks (region, suffix
  match, `_0.dds`, `.prp/.brp`, LOD) are resolved per consumer. (Core #B9)
- **Game profiles compiled in**: install evidence, ~20 content paths, texture paths, manager list, material set,
  cbuffer names (`GameProfiles*.cs`). New game/DLC structure = code change. (Core #1)
- **DLC skipped**: `LoadingSceneData.cs:80-87`, `GraphicsSettingsCatalog.cs:41-48` drop `/dlc`, `/scenario`
  assets.xml; base `assets.xml` path typed 3× (Core #5, #6).
- **Selective archive/index parsing**: file.db unknown tags skipped silently, 117 FNV key dropped, archive names
  lose subfolders, fallback regex ignores new 117 archive families (Core #9–#11).
- **Nested containers**: only `.a7m|member`; no generic nested mount (Core #B7).
- **Formats without readers**: `.rdm` geometry (bounds only), `.rdp`, `.ifo`, images, audio, video, `.pfx`
  (Core #B8).

### Step 4–5 — resource pipeline and dependency resolution
- **Engine resolvers not reproduced**: path normalisation, caches, fallbacks done ad hoc; the viewer's
  `ResolvePath` suffix-match fallback is not engine behaviour (Core #7). Engine side decoded so far:
  `work/engine/ANNO1800-TEXTURE-PIPELINE.md`, `ANNO1800-FILE-RESOLVERS.md`.
- **Typed name lists instead of type checks**: waterfalls found by name "waterfall" (5 places), feedback
  sequence types and particle transformer classes hardcoded (Core #14).
- **Shader allow-lists**: `ShippedShaderStore.Wanted[]`, `ShippedBake.EntryPoints[]` (Render A #65–66).
- **Compiled effect/texture path lists** (cited, not discovered): effect families, water textures, mips/surf/
  grass/reflection effects (Render A #2–8, Render B #1, #5).

### Step 6–7 — data-driven runtime construction, consumers connected
- **Anno 117 drawn through the Anno 1800 renderer** — logged APPROXIMATE (`App/Program.Viewer.cs:161-165`). (App #1)
- **`.cfg` schema is 1800's only, also applied to 117**; 6 node types inferred from field names (App #2).
- **Only some `.cfg` node types drawn** (no PARTICLE/BILLBOARD/LIGHT/SEQUENCE/most transforms); DECAL only when
  Type=Terrain; CLOTH static (App #3).
- **Only 3 prop effect families wired**; the rest + FORCE_ALPHA_BLEND go to viewer `Prop.hlsl` (Render B #6, #8).
- **Disconnected data**: 117 water/atmosphere vocabulary parsed but unused, 117 rivers skipped, splines/WaterFlow
  not drawn in places, profile fields with no consumer, FeedbackParametersGlobal unused, moon/stars/sun disc/
  min sky light/ocean ambient factor not applied, SSR and sky cube off (Render B #27, #30, #50, #60, #64, #81,
  #91; App #13; Core #12).
- **Contradictions**: two LOD rules (substitute vs omit), tint-intensity code vs log (App #4, #14).

### Step 8 — original rendering behaviour
- **Viewer-authored HLSL instead of shipped .fxo**: shadow, sky, eye adaptation, post, waterfalls, props fallback;
  `ISLAND_GAME_SHADERS` defaults to false (Render B #74, #71; App #15).
- **Shadows**: one partition instead of SDSM cascades (Render B #73).
- **Captured / fitted values**: sun-disc scattering 0.99639 / 283.624 / 13, mirror height 0.02, 1800 terrain
  intensities 20 / 7 / 3 / 1.5 / 4.59479 read from game memory (Render B #83, Render A #62, Core #2).
- **Viewer rules in rendering**: ocean coverage 2×far, surf window 256 m, shadow fit, palette pick by position
  hash, dry-patch cull, bake layout 2 targets vs 4, clear colour, IBL cube selection form (Render A #37–#50,
  Render B #19, #54, #88).
- **Camera largely viewer-made** (limits, sensitivity, near/far, camera.xml interpretation; far plane feeds
  scattering) (App #5–#7).

### Step 9 — streaming and lifecycle
- Residency/page budgets cited (80 MiB, 3 pages) but reused as viewer rules; TMMU order sort key not decoded;
  scatter batching 256 chunks viewer rule (Render A #27–28, #69; Render B #15).

### Non-content (keep, low priority)
UI sizes/colours, loading-screen layout, fence timeouts, debug switches — fine as viewer infrastructure, but the
loading-screen art/font paths and AA/game-speed option lists are typed game content (App #8–#9).

## Recommended first moves (step 2 → 4)
1. **Discovery + asset registry** (new): one inventory of every archive member / loose file with origin, format,
   container, duplicates; consumers query it instead of rescanning `source.Paths`. Diagnostics: recognised /
   unsupported formats, duplicates, unreachable files.
2. **file.db parsing complete**: report every unknown tag; keep 117 keys; archive subfolders.
3. **Shared resolver stage per format** from the decoded engine (textures first — EXACT path known), replacing
   the per-consumer fallbacks; every fallback printed.
4. Then, game by game, connect consumers and remove typed lists in the order above.

## Table A: Rendering A-R

_Merged from `work/engine/audit/AUDIT-viewer-rendering-A.md` on 2026-12-01; content unchanged except heading levels._

Scope: `src\IslandEditor.Viewer\Rendering\` Dx12Viewer.A*–R* + all non-Dx12Viewer files (incl. `Clusters\`), ~19.5k lines.
Read-only Explore agent; paths relative to `src\IslandEditor.Viewer\Rendering\`. "Exe:" = citation quoted from source.

Counts: HARDCODED-CONTENT 9 · CITED-ENGINE-CONSTANT 22 · VIEWER-RULE 16 · APPROXIMATION 12 · SELECTIVE-LOADER 7 · DISCONNECTED 6 · total 72

### Hardcoded resource paths / lists
| # | file:line | value | what | origin | consumer | category |
|---|---|---|---|---|---|---|
| 1 | Dx12Viewer.Cutout.cs:40-41 | 5→model_cutout.fx, 4→model_volume_cutout.fx | ShaderID→cutout effect | INFERRED from data | CutoutPass | HARDCODED-CONTENT |
| 2 | Dx12Viewer.EngineOcean.cs:77 | data/shaders/fx/water_ocean.fx | ocean effect | exe literal (not cited in code) | ocean pass | HARDCODED-CONTENT |
| 3 | Dx12Viewer.EngineOceanMips.cs:26 | data/shaders/fx/generate_mips.fx | mip effect | none | mip chain | HARDCODED-CONTENT |
| 4 | Dx12Viewer.EngineOceanSurf.cs:39 | data/shaders/fx/water_physical_waves.fx | surf effect | none | csPhysicalWaves | HARDCODED-CONTENT |
| 5 | Dx12Viewer.MaterialSchema.cs:17 | data/shaders/include/model_materials.fxh | material schema | none; tags-only fallback :26,41 | define-set selection | HARDCODED-CONTENT + fallback |
| 6 | PropGrassEffect.cs:57 | data/shaders/fx/prop_grass.fx | grass effect | none | grass pass | HARDCODED-CONTENT |
| 7 | FailureMarkers.cs:37,99 | effects/failure/failure_config.cfg, stem+"_0.dds" | failure markers | config read; path fixed | markers | HARDCODED-CONTENT |
| 8 | Dx12Viewer.Reflection.cs:70 | "water_reflection" | reflection effect by name | none | tWaterReflection | HARDCODED-CONTENT |
| 9 | ShippedPipelines.cs:436-441 | data/shaders/fx/{effect}.fx | MD5 path template | format convention | variant match | CITED (format) |
| 10 | Dx12Viewer.PropTextureBudget.cs:15,36-39 | _(\d).dds, loop from 2 | downgraded level | Exe 0x141ec1830 | prop textures | CITED |
| 11 | Dx12Viewer.Props.cs:396 | <stem>_lodN.rdm | LOD naming | Exe 0x141e7ec90, 0x141e50380 | prop LOD | CITED |

### Cited engine constants
| # | file:line | value | what | origin | category |
|---|---|---|---|---|---|
| 12 | EngineOcean.cs:483 | -1.0 | perlin sign | .rdata 0x14550e1b0 | CITED |
| 13 | EngineOcean.cs:484 | 0.3 | perlin speed | 0x14550f7e0 | CITED |
| 14 | EngineOcean.cs:462-468 | cUVBase rule (+fallback) | UV base | 0x141d1af47/4f | CITED + fallback |
| 15 | EngineOceanFft.cs:46-72 | 512 / 128 / 8 | FFT sizes | shader/doc | CITED (format) |
| 16 | EngineOceanGradients.cs:42-48 | 512 / 16 / 4 | gradients | shader | CITED |
| 17 | EngineOceanMips.cs:29 | 6 | gradient mips | sub_141d157b0 INFERRED | CITED (INFERRED) |
| 18 | OcclusionVolume.cs:24 | 1 / 0.75 | LSAO | 0x141e87492/9c | CITED |
| 19 | OcclusionVolume.cs:27 | 60 / 8 | probe fade | 0x141e67e8d/97 | CITED |
| 20 | Props.cs:35 | 0.3 | cShadowAlphaRef | prop_plant.fx:134-140 | CITED |
| 21 | Props.cs:43 | 4 | cTerrainTexRepetition | prop_terrain.fx:136-143 | CITED |
| 22 | Props.cs:46,49,52 | 2 / 0.1 / 1 | decal defaults | prop_decal.fx | CITED |
| 23 | Props.cs:55 | 1 | cGlossinessFactor | model_materials.fxh:89-95 | CITED |
| 24 | Props.cs:679 | 5 | decal prop type | PropTypeIndex | CITED |
| 25 | Props.cs:682 | 0.8 | terrain decal bias | decal_pbr.fx:226; 0x141e6860e | CITED |
| 26 | Props.cs:685 | 0.01 | model decal bias | model_decal.fx:57 | CITED |
| 27 | Dx12Viewer.cs:51 | 80 MiB | residency budget | 0x14f9937f0 | CITED |
| 28 | Dx12Viewer.cs:60 | 3 | page builds/update | 0x141dde030, reused for normal pages | CITED + VIEWER-RULE |
| 29 | Dx12Viewer.cs:625 | 1 | cDarkeningFactor | posteffect_aa_bloom.fx:461; 0x141ee6030 | CITED |
| 30 | PostEffects.cs:337-345 | -5 | scattering start | 0x141da3339/66 | CITED |
| 31 | PostEffects.cs:323,348 | camera +0x140/+0x144/+0x14 | near/far/eye | INFERRED | CITED (INFERRED) |
| 32 | PostEffects.cs:489 | (1,0,0), 1 | LUT weights | 0x141ee7980 | CITED |
| 33 | Clusters/ClusterSettings.cs:30-45 | 16m, 4096m, 50MiB, 8, 0x200000, 20 | cluster tree | 0x14550dcc8, 0x14550df6c, FUN_141d12360 | CITED |
| 34 | Clusters/ClusterBuilder.cs:177-183 | 16m, 6m, 0xffff | merge rules | FUN_141cd3160/3a30 | CITED |
| 35 | ModelInstance117.cs:210-211 | 524287 | 117 quaternion packing | 117 format | CITED (format) |
| 36 | ShippedPipelines.cs:26-49 | state keys 0x01..0x28 | fxo states | fxo format | CITED (format) |

### Viewer rules
| # | file:line | value | what | category |
|---|---|---|---|---|
| 37 | EngineOcean.cs:456-457 | 2×FarPlane | ocean coverage | VIEWER-RULE |
| 38 | EngineOceanSurf.cs:37,66-77 | 256 m window | surf window | VIEWER-RULE |
| 39 | Frame.cs:252-256 | light+AABB fit, cached | shadow projection | VIEWER-RULE |
| 40 | Frame.cs:1043,1046 | 120000/15000 ms | fence timeouts | VIEWER-RULE (infra) |
| 41 | Frame.cs:1090,1192 | 1/60, 1/30 s | warm-up/step | VIEWER-RULE |
| 42 | Input.cs:1025-1031 | nearest-sample raise | camera terrain constraint | VIEWER-RULE |
| 43 | Input.cs:117,271,397 | device-lost/resize/picking | UI | VIEWER-RULE |
| 44 | OcclusionVolume.cs:185 | origin 0 = whole island | probe volume | VIEWER-RULE |
| 45 | Dx12Viewer.cs:107-118; SoftwareRasterizer.cs | (0,0,0,1) | clear colour (engine 0x1451e59b0 site not found) | VIEWER-RULE |
| 46 | Dx12Viewer.cs:191,213-228 | 1× clock | game speed (CPauseManager unread) | VIEWER-RULE |
| 47 | Dx12Viewer.cs:331-335,906-918 | MSAA 1×, v-sync off | defaults without ini | VIEWER-RULE |
| 48 | Dx12Viewer.cs:1581; PostEffects.cs:272 | MSAA sample 0 | depth copy | VIEWER-RULE |
| 49 | Dx12Viewer.cs:1613 | 1/4 budget | upload batch | VIEWER-RULE (infra) |
| 50 | PropGrassEffect.cs:481-490; Props PaletteColor | FNV(position) → palette | instance colour | VIEWER-RULE |
| 51 | DebugViews.cs | id-hash palette | debug | VIEWER-RULE (debug) |
| 52 | Overlay/LogPanel/TextOverlay/FrameCap/Input | UI sizes, FPS list | UI | VIEWER-RULE (non-content) |

### Approximations / placeholders
| # | file:line | value | what | category |
|---|---|---|---|---|
| 53 | Placeholders.cs; Dx12Viewer.Placeholders.cs:14-30 | 1×1 zero/flat/cube | registered placeholders | APPROXIMATION |
| 54 | EngineOcean.cs:165-171,389-408 | RGBA16F zero | ocean neutrals | APPROXIMATION |
| 55 | Props.cs:1341-1342 | zero irradiance cubes | missing DiffuseCubePath0/1 | APPROXIMATION |
| 56 | Reflection.cs:59-60,97-98 | colour 0, depth 1 | reflection fallback | APPROXIMATION |
| 57 | Dx12Viewer.cs:453-473 | wave/shadow/scene-colour fallbacks | fallback textures | APPROXIMATION |
| 58 | PostEffects.cs:164-206 | extinction 1, in-scatter 0 | neutral cbScattering | APPROXIMATION |
| 59 | PostEffects.cs:363 | parallax/self-shadow 0 | terrain params (live 7/3/1.5 not read) | APPROXIMATION |
| 60 | Props.cs:725-733 | fade multiplier 1 (engine 0.01) | prop fade | APPROXIMATION |
| 61 | Props.cs:375-376,399 | decal neutrals; LOD min/forced not read | decal/LOD | APPROXIMATION |
| 62 | ReflectionCamera.cs:36 | 0.02 | mirror height, fitted from captures | APPROXIMATION |
| 63 | Dx12Viewer.cs:349-355 | 2 RGBA8 bake targets (engine 4) | bake layout | APPROXIMATION |
| 64 | PropGrassEffect.cs:472-480 | NO_VISIBILITY_CHECK forced | undiscovered mask stand-in | APPROXIMATION |

### Selective loaders
| # | file:line | what | category |
|---|---|---|---|
| 65 | ShippedShaderStore.cs:21+ | `Wanted[]` entry-point allow-list | SELECTIVE-LOADER |
| 66 | ShippedBake.cs:21-29 | 6 entry points | SELECTIVE-LOADER |
| 67 | OcclusionVolume.cs:130 | only prop ProbeGrids summed | SELECTIVE-LOADER |
| 68 | Frame.cs:905-917 | inland water only via RiverDefault/LakeDefault | SELECTIVE-LOADER |
| 69 | Props.cs:222 | TMMU load order (sort key 0x141ceeaa0 not decoded) | SELECTIVE-LOADER |
| 70 | VegDiag.cs:29; EngineOceanReadback.cs:16 | fixed diag modes | SELECTIVE-LOADER (debug) |
| 71 | Props.cs:932-943 | viewer Prop.hlsl for unmatched variants | SELECTIVE-LOADER + APPROXIMATION |

### Disconnected
| # | file:line | what | category |
|---|---|---|---|
| 72 | EngineOceanDebug.cs:72-78; EngineOcean.cs:223 | cUnderwaterHeightMap, cUndiscoveredMask, cCloudBoxDense — no producer | DISCONNECTED |
| — | PostEffects.cs:244-264 | Anno 117 atmosphere never reaches forward cbScattering | DISCONNECTED |
| — | FailureMarkers.cs:162 | config MeshCenter/Extent parsed, ignored on mismatch | DISCONNECTED |
| — | PostEffects.cs:348 | camera+0x14 mapped to eye height (INFERRED) | DISCONNECTED |
| — | Frame.cs:396; Dx12Viewer.cs:785 | terrain adaption drops 1−Color.r (layout lacks colour) | DISCONNECTED |
| — | Dx12Viewer.cs:626 | cGammaAdjust 1 at default | DISCONNECTED |

Note: `GameEngineConstants.SeaLevelWorldMetres` (INFERRED 0, Core\Games\GameEngineConstants.cs:9) feeds the ocean origin.

## Table B: Rendering S-Z, Passes, Water, Environment

_Merged from `work/engine/audit/AUDIT-viewer-rendering-B.md` on 2026-12-01; content unchanged except heading levels._

Scope: `src\IslandEditor.Viewer\` Rendering\Dx12Viewer.S*–Z* (25), Passes\ (15), Water\ (11), Environment\ (26), ~32k lines.
Read-only Explore agent, marker/literal search + context reading (extensive, not proven complete). Format constants grouped.

Counts: HARDCODED-CONTENT 9 · CITED-ENGINE-CONSTANT 22 (+~120 grouped format) · VIEWER-RULE 20 · APPROXIMATION 21 · SELECTIVE-LOADER 6 · DISCONNECTED 9

| # | file:line | value | what | origin | category |
|---|---|---|---|---|---|
| 1 | Water/EngineWaterTextures.cs:27-43 | 13 water texture paths | engine water texture list | string + load-site addresses cited; file↔register pairing INFERRED (:42) | CITED (compiled-in list) |
| 2 | EngineWaterTextures.cs:29,35-37 | caustics, algae(_norm), spray flagged unused | never sampled by shaders | shader inspection; spray bound INFERRED (ShippedWaterEffects:132) | DISCONNECTED |
| 3 | ShippedTerrainBake.cs:63-68 | default_diffuse/height/terrain_spec/normal.png | default terrain maps | PTR_DAT_145f04e58 (0x1451f5b20/…c00/…c60/…ba0) | CITED |
| 4 | Textures.cs:125 | prefiltered_environment_brdf.dds | BRDF LUT | no exe address | HARDCODED-CONTENT |
| 5 | ShippedCloth/Decals/ModelGlass/ModelPbr/ModelWater/Plants/PropGenerate/TerrainBake/WaterfallVolumeLines | data/shaders/fx/{cloth,decal_pbr,model_glass,model_pbr,model_water,prop_plant,prop_generate,terrain_baking,particle}.fx | effect families | no citation for the list | HARDCODED-CONTENT |
| 6 | ShippedSimplePbr.cs:88,97-118 | 3 prop families wired (simple_pbr, terrain, decal_detail) | material class→effect | table 0x1451FD340 | SELECTIVE-LOADER (rest → Prop.hlsl) |
| 7 | ShippedSimplePbr.cs:69,120-122,166 | HeldBack / ISLAND_SHIPPED_<CODE> | family switches | none | VIEWER-RULE |
| 8 | ShippedSimplePbr.cs:175,203,672 | Prop.hlsl fallback | viewer shader | none | APPROXIMATION |
| 9 | Environment/SessionDayTime.cs:24-28 | assets.xml/templates.xml; 24 h; linear map | time of day | 24 cited; map INFERRED | HARDCODED (path) / APPROXIMATION |
| 10 | IrrigationVegetateMask.cs:52-53,97 | river tiles = Source_River | vegetate mask | INFERRED | APPROXIMATION |
| 11 | WaterDebug.cs:239-251 | texture names in report | report text | dup of #1 | HARDCODED (report) |
| 12 | Waterfalls.cs:113; WaterfallVolumeLines.cs:244 | stem+"_0.dds", stem+".dds" | texture name rule | FUN_141ec11f0 cited; ".dds" candidate not engine | CITED (+ extra candidate) |
| 13 | ShippedPropGenerate.cs:36-73 | 8, 128, 2048, 8, 255, 0.4, 32 | scatter params | FUN_141efce70, 141f02923, FUN_141f028c0, 0x14550de68 | CITED |
| 14 | ShippedPropGenerate.cs:539 | buffer = count+1 | sizing | viewer rule | VIEWER-RULE |
| 15 | ShippedPropGenerate.cs:558-559 | 256 chunks/submit | batching | viewer rule | VIEWER-RULE |
| 16 | ShippedPropGenerate.cs:668-669 | AABB half diagonal bound | bound | INFERRED | APPROXIMATION |
| 17 | ShippedPropGenerate.cs:701-703 | sort Z then X | order | viewer rule | VIEWER-RULE |
| 18 | ShippedPropGenerate.cs:395,540 | whole material set; ping-pong dir | scatter | not traced | APPROXIMATION |
| 19 | ShippedPlants.cs:1102-1112 | FNV(position) → palette | vegetation colour | viewer rule | VIEWER-RULE |
| 20 | ShippedPlants.cs:380,386,963,1000; OceanFftConstants.cs:92 | wind (1,0) | wind dir default | neutral | VIEWER-RULE |
| 21 | ShippedPlants.cs:386 | cCloudTex 0 | cloud shadow | not recovered | APPROXIMATION |
| 22 | ShippedPlants.cs:27-43 | root/batch/flags | format | format | CITED (format) |
| 23 | ShippedCloth.cs:295,485 | cbCloth neutral; Y 0 | cloth | not decoded | APPROXIMATION |
| 24 | ShippedDecals.cs:225,389-403 | grey 0.5, alpha 1… | decal rows | neutral | APPROXIMATION |
| 25 | ShippedDecals.cs:227 | one pass for before/after streets | pass order | none | VIEWER-RULE |
| 26 | ShippedDecals.cs:44 | 1024 rows | cap | none | VIEWER-RULE |
| 27 | ShippedInlandSsr.cs:37 | ScreenReflectResFactor 0 (capture 0.5) | SSR | 0x141e6810f NOT FOUND | DISCONNECTED |
| 28 | ShippedInlandWater.cs:649 | river level offset 0 | animation | NOT FOUND | APPROXIMATION |
| 29 | ShippedInlandWater.cs:134 | 8192 heap slots | heap | none | VIEWER-RULE |
| 30 | ShippedSkyCube.cs (EngineSkyCube) | RT_SKY_CUBEMAP read from sub_141eae440 | sky cube | width/height/faces/mips/format read from the exe immediates, format through table 0x1451f5920 | RESOLVED 2026-12-01 |
| 31 | ShippedTerrainBake.cs:44-45 | 4 probe nodes | diag | viewer rule | VIEWER-RULE |
| 32 | ShippedTerrainBake.cs:54-57 | BAKE_HEIGHT_MAP/NORMAL_MAP | variant | 0x141c34f42 ctor default, no quality writer | CITED (hardwired) |
| 33 | ShippedTerrainBake.cs:71; Compress.cs:39-45 | 4 mips, 3 levels, 16, 0.5 B/texel | bake format | desc+0x18, terrain_baking.fx:723, FUN_141ebc8b0 | CITED |
| 34 | ShippedTerrainBake.cs:374 | clear 0 | bake clear | not traced | APPROXIMATION |
| 35 | ShippedTerrainBakeLive.cs:52-53 | 4 dumps | debug | viewer rule | VIEWER-RULE |
| 36 | Terrain.cs:1273,1280 | 425984 B; 0x270f | bake pool | 141da64db | CITED |
| 37 | RenderQualityOptions.cs:6-37 | terrain tier rows; default tier 2, bias 0 | quality | 0x14f8dd560 | CITED + VIEWER-RULE |
| 38 | TextureQuality.cs:15-18 | Low/Medium/High, default 2 | texture tier | viewer default | VIEWER-RULE |
| 39 | EngineQualitySettings.cs:214-216 | Low..UltraHigh order | tier names | INFERRED | APPROXIMATION |
| 40 | EngineQualitySettings.Accessors.cs:26-71; Terrain.cs:206-217 | ∞/1/0 defaults | missing default.xml fields | neutral | APPROXIMATION |
| 41 | Terrain.cs:308 | 117 refinement terms neutral | 117 LOD | not in exe | APPROXIMATION |
| 42 | Terrain.cs:383,429; Water.cs:742 | 1×1 cWaterInfoMap | no WaterInfos | none | APPROXIMATION |
| 43 | Water.cs:746-760; WaterSettings.cs:176 | ring (1,1,0,0) | session grid fill | value 0x141d18d70; ring = viewer stand-in | VIEWER-RULE |
| 44 | Terrain.cs:845 | grit 0 | no grit layer | none | APPROXIMATION |
| 45 | Terrain.cs:951 | bump level = finest node size | normal intensity | viewer rule | VIEWER-RULE |
| 46 | Water.cs:471-515 | surf neutrals t52..t56 | old water table | neutral | APPROXIMATION |
| 47 | Water.cs:121 | one shadow tap | offsets NOT FOUND | none | APPROXIMATION |
| 48 | Water.cs:342 | placeholder noise volume | fallback | none | APPROXIMATION |
| 49 | WaterSettings.cs:174 | camera-centred quad | ocean footprint (old) | viewer rule | VIEWER-RULE |
| 50 | WaterSettings.cs:170-171 | 117 Scatter/Absorption fields | parsed, unused | none | DISCONNECTED |
| 51 | WaterSettings.cs:148 | no absorption if missing | default | none | APPROXIMATION |
| 52 | WaterPass.cs:355 | cbOceanFFT slots 0 | old pass | none | APPROXIMATION |
| 53 | WaterPass.cs:422-427,440 | dry-patch cull | predicate NOT FOUND | none | APPROXIMATION |
| 54 | Water/WaterDryCells.cs:6-27 | 4×4 samples, 8 m | dry test | viewer rule | VIEWER-RULE |
| 55 | WaterPass.cs:392 | cUnderwaterHeightMap | no producer | none | DISCONNECTED |
| 56 | WaterPass.cs:674-703 | zenith/horizon 0 | neutral scattering | none | APPROXIMATION |
| 57 | Water/OceanPatchMesh.cs:121-148 | 128 cells, 64 m, [8..128], ratio 8 | old ocean LOD | settings+0xfc; capture doc | CITED (partly capture) |
| 58 | OceanPatchMesh.cs:251,424,481 | origin/distance/stitch | old ocean mesh | INFERRED | APPROXIMATION |
| 59 | OceanFftConstants.cs:75-86,135-136 | band, 0.1, 4096, 1/256, 1e-8 | FFT | 0x141daa5b0, 0x141dab33a, DAT_14550d410; band = viewer rule | CITED + VIEWER-RULE |
| 60 | OceanFftConstants.cs:150 | 117 wave vocabulary | parsed, unused | none | DISCONNECTED |
| 61 | Water/RiverFlowMap.cs:49-61 | 8, 8, 1 texel/WU | flow map | 0x145207e0c, FUN_141e76f30; texel size from capture | CITED |
| 62 | RiverFlowMap.cs:31-38,169,637 | colour/width alignment | flow | INFERRED | APPROXIMATION |
| 63 | Water/RiverMesh.cs:131-140 | turbidity 1, colour 0xff0a5596 | defaults | FUN_140da6080, FUN_14105e000 | CITED |
| 64 | RiverMesh.cs:245-255; Water.cs:101 | 117 inland colour path | 117 rivers skipped | none | DISCONNECTED / SELECTIVE |
| 65 | Water/RiverSpline.cs:46-65 | 0.001, 0.1, 24 | tessellation | 0x14550d460, 0x14550d580; 24 = guard | CITED + VIEWER-RULE |
| 66 | Water/InlandWaterConstants117.cs:32-63 | offsets, flags 3 | 117 cbuffer | format | CITED (format) |
| 67 | Water/WaterfallScene.cs:104-108 | ParticleGate | emitter selection | 0x141cca420/0x141c952b0 | CITED |
| 68 | WaterfallScene.cs:174,232,251,298 | scale x, primary blend, one strip, defaults 1/white | emitter simplification | not recovered | APPROXIMATION |
| 69 | WaterfallPass.cs:351-359; WaterfallVolumeLines.cs:658 | age from scene clock; desync 0 | engine (ptr&0xfff)%37/37 at 0x141cb48f0 | none | APPROXIMATION |
| 70 | Waterfalls.cs:223-237 | shadow/cloud/cascade/normal omitted | waterfall lighting | none | APPROXIMATION |
| 71 | WaterfallPass.cs:431 | Waterfall.hlsl | viewer shader | none | APPROXIMATION |
| 72 | ShadowPass.cs:48-89 | 2048, 1, 800, 10, 0.0004, 500, 1.1 | shadow | shadow.fx / functions_shadow.fxh / 141ea0604 | CITED |
| 73 | ShadowPass.cs:35; Waterfalls.cs:233 | one partition, no SDSM cascades | shadow | none | APPROXIMATION |
| 74 | ShadowShader.cs, SkyShader.cs, EyeAdaptationPass.cs:111-283, PostChain.cs:138-169 | viewer HLSL | shadow/sky/eye/post | ported, constants cited | APPROXIMATION |
| 75 | PostChain.cs:78,181-218; BloomSettings.cs:26 | bloom 0/1/0 if missing | bloom | CAmbientSettings offsets | APPROXIMATION |
| 76 | SkyPass.cs:256,320 | sky box pairing; night → day | sky | INFERRED, 0x141da35c0 | APPROXIMATION |
| 77 | ReflectionPass.cs:36,43 | 3 mips; mip viewport | reflection | 0x141ec3d44; viewport INFERRED | CITED + APPROXIMATION |
| 78 | TerrainBakePool.cs:59; TerrainBakeTargets.cs:61 | nearest-first; target 6 = RGBA8 | bake | INFERRED | APPROXIMATION |
| 79 | PhysicalAtmosphere.cs:40-66 | 1/π, −0.25, 0.004675, 0.0005; LUT 256×64, 32×32 | atmosphere (117) | fxh cited; LUT sizes viewer choice | CITED + VIEWER-RULE |
| 80 | PhysicalAtmosphere*.cs | cDayNight neutral; sample counts; positional pairing | atmosphere | INFERRED, 0x1422f19d0 | APPROXIMATION |
| 81 | PhysicalAtmosphere.Document.cs:240-253 | distant scatter, moon, stars, min sky light, sun disc | NOT applied | none | DISCONNECTED |
| 82 | SkyAtmosphere.cs:89,98 | param68 0; weather scalar 0 | cbScattering | 0x141da33a2; 0x1462bc7c8 NOT FOUND | APPROXIMATION |
| 83 | SkyAtmosphere.cs:127-131 | 0.99639, 283.624, 13 | sun disc scattering | live capture | HARDCODED-CONTENT |
| 84 | SkyAtmosphere.Document.cs:17 | 0.627451 | graph grey | moderate_global_03.xml:153-157 | CITED (data format) |
| 85 | SkyAtmosphere.Loading.cs; Report.cs | offset correspondence; light dir 0 | scattering | INFERRED (+0xa0) | APPROXIMATION |
| 86 | SkyAtmosphere.cs:107-108 | intensity/falloff by name | computed, not uploaded | none | DISCONNECTED |
| 87 | Environment/SunPath.cs:13-19 | π/20, −π/8, 1440, (t−0.25)/0.5 | sun sweep | 0x141c719f0; progress INFERRED | CITED + APPROXIMATION |
| 88 | AmbientSettings.cs:922-935 | 0.25, 0.75, 1/13 | IBL cube selection | engine 141e67d70; form unconfirmed | APPROXIMATION / HARDCODED |
| 89 | AmbientSettings.cs:183 | 2.2 | gamma | DAT_14550da78 | CITED |
| 90 | AmbientSettings.cs:143,424,441-463,700,766 | light colour mapping, factors | lighting | INFERRED | APPROXIMATION |
| 91 | AmbientSettings.cs:470-481 | moon; cAmbientLightFactorOcean | not implemented | none | DISCONNECTED |
| 92 | Textures.cs:26 | zero diffuse cube | missing cube | none | APPROXIMATION |
| 93 | Environment/GameClock117.cs:37-43,103 | 100 ms, 0.1, 0.5; +0xb4 = 1 | 117 clock | 0x14638c10c, 0x14638c308; +0xb4 NOT FOUND | CITED + APPROXIMATION |
| 94 | ShippedPost.cs:155,218-219; ColorGradingLut.cs:21 | 32; zero cubes; LUT rect | post | constants.fxh:11; doc | CITED + APPROXIMATION |
| 95 | ShippedWaterEffects.cs:132,209 | cDiffuseMap0 ← spray | water effects | INFERRED (0x141d1bc80) | APPROXIMATION |
| 96 | WaterInspect.cs, WaterDebug.cs | slot/file tables | diagnostics | dup | (diagnostic) |
| 97 | various | ISLAND_SHIPPED_DIAG / ISLAND_NO_* switches | debug switches changing content | none | VIEWER-RULE |
| 98 | WaterPass.cs:47-170, TerrainBakeTargets.cs:21-68, … | slots/strides/sizes | layout | RDEF/fx mostly | CITED (format) / VIEWER-RULE |

### 15 most important (agent's ranking)
1. #6 only 3 prop effect families wired; rest → viewer Prop.hlsl.
2. #74 shadow, sky, eye adaptation, post, waterfall = viewer HLSL, not shipped .fxo.
3. #73 one shadow partition instead of SDSM cascades.
4. #5/#1 effect and water-texture path lists compiled in (cited, not resolved at run time).
5. #83 sun scattering constants from a live capture.
6. #88 IBL cube selection unconfirmed form.
7. #19 vegetation colour by position hash.
8. #53/#54 dry-patch cull viewer rule.
9. #49/#43 camera-centred ocean quad (old path); WaterInfos ring fill.
10. #27/#30 SSR and sky cube disabled.
11. #50/#60/#64 Anno 117 water vocabulary parsed but unused; 117 rivers skipped.
12. #81/#91 moon, stars, distant scatter, sun disc, min sky light, ocean ambient factor not applied.
13. #37–#39 quality tier names INFERRED; viewer default tiers.
14. #14–#18 scatter viewer rules.
15. #79/#80 atmosphere LUT sizes and sample counts are viewer choices.

## Table C: App, Window, Terrain, Assets, Props, EngineConfig, IslandEditor.Rendering

_Merged from `work/engine/audit/AUDIT-viewer-app.md` on 2026-12-01; content unchanged except heading levels._

Scope: src/IslandEditor.Viewer/** except Rendering/, Passes/, Water/, Environment/; plus src/IslandEditor.Rendering/** (including its Passes/).
Read-only inventory. Paths relative to src/IslandEditor.Viewer/ unless prefixed "Rendering/" (= src/IslandEditor.Rendering/).
Origin "none" = typed in source with no exe address or data file behind it.
Categories: HC = HARDCODED-CONTENT, CEC = CITED-ENGINE-CONSTANT, VR = VIEWER-RULE, APX = APPROXIMATION, SEL = SELECTIVE-LOADER, DIS = DISCONNECTED.

### A. App/

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| A1 | App/Options.cs:71-72 | width 3840, height 2160 | default window/screenshot size | none | Win32Window.Create, screenshot | VR |
| A2 | App/Options.cs:55,283-285 | game-speed levels 2,3,4 -> 1,2,5 | Anno 117 game-clock speeds | comment "shipped asset GUID 140416"; typed, not read from assets at run time | Options.GameSpeedLevel -> 117 clock | HC |
| A3 | App/Options.cs:446-452 | "1800"/"anno1800"/"117"/"pax-romana"... | game id aliases | none | ResolveGame | VR |
| A4 | App/Options.cs:373-375; App/ViewerSession.cs:97,117 | catalog.Entries.FirstOrDefault() | default island = first .a7minfo index entry (no name hardcoded) | shipped index order | ViewerSession.Resolve (scripted runs) | VR |
| A5 | App/Program.Viewer.cs:21-25; App/Program.cs:155-161 | GameFolderFromEnvironment(); GameInstallLocator default Anno 1800 | default game | env ANNO1800_DIR / launchers | RunViewer, scan | VR |
| A6 | App/Program.Viewer.cs:89-91 | gamma ?? 1.0; 2.2/(gamma-1+2.2) | cGammaAdjust | formula cites "141e68376/141e68393"; 1.0 when engine.ini absent = none | Dx12Viewer.GammaAdjust | CEC + VR |
| A7 | App/Program.Viewer.cs:65-70 | "the viewer defaults apply" | quality when engine.ini/QualitySetting absent | user engine.ini | GameQualityPreset.Current | VR |
| A8 | App/Program.Viewer.cs:72 | AA index 0..3 -> 1<<i | MSAA samples | "applier bounds the index to 3 (0x141c35893)" | MsaaSamples | CEC |
| A9 | App/Program.Viewer.cs:161-165 | Anno 117 drawn with 1800 forward renderer | whole 117 frame | none; logged "APPROXIMATE, not the 117 look" | entire 117 render | APX |
| A10 | App/Program.Viewer.cs:393 | D3D12MaxTextureEdge 16384 | max tint atlas edge | D3D12 limit | TintAtlas.Build | VR |
| A11 | App/Program.Viewer.cs:~421-435,540 | River/Lake/CoastLine splines read; "no pass draws them" | placed water splines | island documents | none (RO-WATER omission) | DIS |
| A12 | App/Program.Viewer.cs:~450 | WaterFlow "still read and never sampled" | river flow field | island rd3d | none | DIS |
| A13 | App/Program.Viewer.cs:~482-485 | waterfalls: "the draw itself is not implemented yet" (comment; may be stale vs Waterfall pass switches) | waterfall .rdp streams | GUID->.cfg->.rdp | counts/omission | DIS (verify) |
| A14 | App/Program.Viewer.cs:~576-580 | yaw = -2*pi*byte/255 | .tmc GroundObjects yaw | "0x141ddf610, 0x14550de68" | AddGroundObjects | CEC |
| A15 | App/ViewerApp.cs:56-63; Window/WpfViewerHost.cs:91-102 | XML Pitch used as +elevation | camera pitch sign | INFERRED (reader 0x140b502e0 stores -Pitch at +0x24) | OrbitCamera.SetPitch | APX |
| A16 | App/ViewerApp.cs:64-69 | MaxDistance = max(preset max zoom, FramingDistance) | zoom-out beyond camera.xml | viewer sphere fit ("viewer rule, printed") | OrbitCamera.MaxDistance | VR |
| A17 | App/ViewerApp.cs:75-80 | Height / cos(Pitch) | orbit radius from ground-plane Height | INFERRED; cites 0x1413e57d0, 0x1413e5abc | camera distance | APX |
| A18 | App/ViewerApp.cs:84 | yaw 0 | camera azimuth | none (camera.xml has no yaw) | camera.Yaw | VR |
| A19 | App/ViewerApp.cs:124-136,372-420 | safe edge 1-2/minAxis; fill clamp 0.1..0.99 | headless screenshot framing | none ("viewer framing rule") | camera.SetDistance | VR |
| A20 | App/ViewerApp.cs:351-372 | vertices with y >= 0 | framing bounds above sea | sea level INFERRED 0 | ScreenshotFitDistance | VR |
| A21 | Window/Camera.cs EnforceTerrainRule; Rendering/ViewerSwitches.cs:45 | ISLAND_CAMERA_TERRAIN_CONSTRAINT default true | camera.xml MinFromHeight/MinTerrainDistance (settings +0x28/+0x2c) refuse a step as sub_1413e46c0 / sub_1413e6020 do | camera.xml + exe | ground = island height pages (engine: session height map sub_140288bc0, coarser) | RESOLVED 2026-12-01 |
| A22 | App/LoadProgress.cs:25-33 | index 12, catalog 16, island 8, terrain 30, tint 8, scene 6, props 14, waterfalls 2, device 4 | load-progress weights | none ("not recovered") | loading bar | VR |
| A23 | App/Probe.cs:109-113 | uh/256-128 >= 0 | above-sea test | decode cites functions_terrain_internal.fxh:8; sea level INFERRED 0 | probe | CEC + APX |
| A24 | App/Program.Vegetation.cs:26-30,277 | type "Plant"/"Grass"/"Pebble"/"Arctic" OR path under props/terrain_props/vegetation/ | vegetation classifier | doc ANNO1800-11 sec 3.2 (no exe addr); path rule none | --veg-inventory | SEL |
| A25 | App/Program.Vegetation.cs:108 | only .prp descriptors | vegetation inventory | none | inventory | SEL |
| A26 | App/AnimationClipAudit.cs:39,181; App/CfgAudit.cs:34 | EndsWith(".rdm"/".cfg") | audit scans by extension | none | audit commands | SEL (tooling) |
| A27 | App/RunRetention.cs:18 | KeepRuns 24 | log retention | none | Prune | VR (tooling) |
| A28 | App/Program.FileCommands.cs:128 | GPU decode for BC7/BC6H | decode fallback | none | --dds commands | VR |
| A29 | App/PlacementCsv.cs:152 | group = two folders after data/graphics | object grouping | none | scan report | VR |
| A30 | App/ViewerApp.cs:283,323-324 | exit codes 4, 5 | process contract | none | exit | VR (tooling) |

### B. Window/

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| B1 | Window/Camera.cs:26; Window/EngineCameraPreset.cs:91-92 | PitchLimit 1.5533 | +-89 deg; fallback Min/MaxPitch when Preset omits them | none | OrbitCamera, EngineCameraPreset | VR |
| B2 | Window/Camera.cs:27-29 | OrbitSensitivity 0.008, ZoomStep 0.88, Damping 14 | input feel/easing | none | input, Update | VR |
| B3 | Window/Camera.cs:38-43 | StartPitch 0.875, StartDistance 100, StartFOV 0.55, StartSceneRadius 100, MinDist 0.5, MaxDist 100000 | pre-preset camera; remain live when camera.xml missing | none | OrbitCamera | VR |
| B4 | Window/Camera.cs:108-113,286-291 | ln(100)/ZoomDuration (99% settle) | zoom easing curve | ZoomDuration from camera.xml (0x140b502e0 +0x1c); curve INFERRED | Update | APX |
| B5 | Window/Camera.cs:157-161 | max(0.05, abs(cos pitch)) | Height->distance guard | none | ViewerApp, Camera:372 | VR |
| B6 | Window/Camera.cs:168-170 | floor 2 WS | min fit distance | none ("Viewer rule") | FitDistance | VR |
| B7 | Window/Camera.cs:226 | max(0.02, min(Distance*0.01, SceneRadius*0.05)) | near plane | none ("runtime near/far not recovered") | projection, cProjDesc.x | APX |
| B8 | Window/Camera.cs:235 | max(near*10, Distance + SceneRadius*6) | far plane; feeds cScatteringFactor (0x141da2ef0/0x141da34d3) | none | projection, scattering | APX |
| B9 | Window/Camera.cs:248-252 | LH view/proj | matrix convention | 0x141fb18e0, 0x141c6d430, 141c6d67f | ViewProjection | CEC |
| B10 | Window/Camera.cs:300-330 | 4-point max-height clamp | terrain constraint method | values camera.xml; method none | ConstrainToTerrain | VR |
| B11 | Window/EngineCameraPreset.cs:56 | "data/config/game/camera.xml" | camera path (duplicate of GamePathTable.CameraFile) | none | Load | HC (path) |
| B12 | Window/Win32Window.Menus.cs:32 | Off/2x/4x/8x -> 1/2/4/8 | AA menu ("shipped choices" typed, not read from SettingsMenu) | none at run time | menu | HC |
| B13 | Window/Win32Window.Menus.cs:36-43 | 1280x720,1600x900,1920x1080,2560x1440,3840x2160 | windowed sizes | none | menu | VR |
| B14 | Window/Win32Window.Menus.cs:56-71 | NotImplementedGraphics (13 rows; e.g. "Lighting Quality: one shipped light graph (Moderate_Global_03 at the local <Time>)") | greyed Graphics items + reasons | hand text w/ exe cites | menu | HC (labels) |
| B15 | Window/Win32Window.Menus.cs:513 | --texture/--terrain/--shader/--msaa | relaunch flags | none | Relaunch | VR |
| B16 | Window/Win32Window.cs:46-52 | fit+centre on primary monitor | first launch placement | none ("Viewer rule") | CreateWindowEx | VR |
| B17 | Window/LoadingScreen.cs:~141-170 | tick count over shipped list; first decodable | loading painting pick | list from assets.xml LoadingScene; pick none ("not recovered") | loading window | VR |
| B18 | Window/LoadingScreen.cs:273-277 | "brush_stroke_top.png"; data/ui/2kimages/main/assets16/brush_stroke_top_0.dds / _bottom_0.dds; drawn also when sceneNames empty | 1800 loading frame bands | hardcoded | BlendBand | HC |
| B19 | Window/LoadingScreen.cs:316 | "data/ui/studio/generated/loadingscene" | compiled loading scene | hardcoded path | scene-name scan | HC (path) |
| B20 | Window/LoadingScreen.cs:439 | data/fonts/kelvinch.ttf, roboto-regular.ttf, roboto-light.ttf | loading fonts | none ("viewer choice") | GDI+ | HC |
| B21 | Window/LoadingScreen.cs:463-470 | "Kelvin"/"Heuristica"/"Roboto"/"Segoe UI"; 30*unit, unit clamp 0.6..3 of 1080 | typography | none | loading text | VR |
| B22 | Window/LoadingScreen.cs:247; :43 | cover crop; repaint 120 ms | layout | none | loading window | VR |
| B23 | Window/LoadingScreen.cs:~127 | text document language = viewer choice | loading tips language | none ("language is user state") | tips | VR |
| B24 | Window/IslandPicker.cs:63,71 | "All folders"/"All regions"; regions from IslandRoleIndex | picker filters | region values from shipped data | picker | VR (UI) |
| B25 | Window/GamePicker.cs:17-21 | GameProfiles.All = {Anno 1800, Anno 117}; Steam/Ubisoft/Epic | supported games | compile-time profiles | picker | HC (profile list) |
| B26 | Window/SettingsPanel.cs:48-49,68,251 | "DirectX 12 (D3D12, shader model 5.1)", "Windowed (WPF D3DImage host)" | panel text | none | settings panel | VR |
| B27 | Window/ObjectInfoWindow.cs:56-66; Window/LogWindow.cs:122 | Segoe UI / Cascadia; 12.5/12/150/110/72/980 | inspector layout | none | UI | VR (UI) |

### C. Terrain/

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| C1 | Terrain/TerrainNodeSelection.cs:108-133 | inline 2304000f, 1200f, 512f | 1800 LOD pixel scale K | 0x141de3b60; 0x14550e010, 0x14550df24, 0x14550ded0; 141de3bcc..141de3bd9 | PixelScale | CEC |
| C2 | Terrain/TerrainNodeSelection.cs:150-152 | w = 0.5+0.5(1-(1-abs(fwd.y))^4) | pitch weight | INFERRED ("cam+0x3c ... sec 11") | Select | APX |
| C3 | Terrain/TerrainNodeSelection.cs:159-160 | node AABB +-1 WS | frustum pad | none | Select | VR |
| C4 | Terrain/TerrainNodeSelection117.cs:92-107 | 1.0, 2.0, 0.001, 2304000, 1200, 512 | 117 node selection | [0x14638c4c8],[0x14638c830],[0x14638bfbc],[0x14638cf10],[0x14638cde8],[0x14638cd9c] | Select117 | CEC |
| C5 | Rendering/ViewerSwitches.cs (ISLAND_TERRAIN_LOD_FLOOR) | max(h,1200) arm | pre-fix A/B | none | PixelScale | VR (diag) |
| C6 | Terrain/TerrainBuilder.MeshPages.cs:29 | max((1<<finest)>>6, 0.25) | skirt drop | terrain.fxh:752-755; 0.25 floor none | mesh | CEC + VR |
| C7 | Terrain/TerrainBuilder.MeshPages.cs:300,310 | *1000 weld key | vertex weld | none | merge | VR |
| C8 | Terrain/TerrainBuilder.Header.cs:78-86 | TierOrder[^1] when engine.ini has no tier; found ?? 0 | quality tier for LOD | TierOrder (Environment/) | finest level | VR |
| C9 | Terrain/TerrainBuilder.Header.cs:64-67,104 | FinestPopulatedLevel() "heuristic" | finest mesh level fallback | none | finestLevel | APX |
| C10 | Terrain/TerrainBuilder.NearPath.cs:114-116 | profile.Engine.SeaLevelWorldMetres = 0 | sea level | INFERRED 0 (ledger game.sea_level_world_metres) | uncovered tiles, framing, probe | APX |
| C11 | Terrain/TerrainBuilder.HeightSources.cs:140-160 | profile.Engine.TerrainBakedTexSize preferred over shipped define; --bake-edge 512..8192 | bake edge | profile constant (compiled) else shipped TERRAIN_BAKED_TEX_SIZE | bake | HC + VR |
| C12 | Terrain/TerrainBuilder.HeightSources.cs:161 | profile.Engine.GlowBrightness ?? 0 | glow brightness | compiled profile constant | mesh.GlowBrightness | HC |
| C13 | Terrain/TerrainBuilder.HeightSources.cs:177 | cTrnRenderParams.x "measured live ... writer not recovered" | NORMAL_MAP_INTENSITY | live capture, not file/exe | bump | APX |
| C14 | Terrain/TerrainBuilder.Ambient.cs:80; ~190 | FogDensity ?? 0; post.fog.r 0 neutral | fog when ambient absent | none | fog | VR |
| C15 | Terrain/TerrainBuilder.Ambient.cs:186-190 | patch length "exe's 4096"; WaveSize role INFERRED | wave size meaning | INFERRED | provenance | APX |
| C16 | Terrain/TintColorSettings.cs:30-39,78 | Identity (gamma 1, scale 1) | tint decode when shader text missing | none ("viewer fallback") | TintAtlas | VR |
| C17 | Terrain/TintColorSettings.cs:44,47,66 | data/shaders/include/functions.fxh, functions_terrain.fxh + regex | tint constants from shipped shader text | shipped text at run time | TintColorSettings | SEL |
| C18 | Terrain/TintAtlas.cs:488-491 | 128,128,128, a 0 | neutral atlas fill | none | atlas | VR |
| C19 | Terrain/TintAtlas.cs:87 | coverage >= 0.5 | covered test | none | Sample | VR |
| C20 | Terrain/TerrainMaterialColors.cs:140 | MaxSamplesPerTexture 65536 | sampling budget | none ("Viewer sampling budget") | mean colour | VR |
| C21 | Terrain/TerrainMaterialColors.cs:21,30 | per-material average colour | software/vertex-colour fallback | none | software path | APX |
| C22 | Terrain/TerrainMaterialColors.SlopeLayers.cs:93,179; PropModels.cs:892 | stem + "_0.dds" | texture level naming | TextureQuality cites 0x141c359bc | resolve | CEC |
| C23 | Terrain/TerrainMaterialColors.SlopeLayers.cs:56 | b < 128 | below-horizon stat | none | log | VR (diag) |
| C24 | Terrain/TerrainMaterialColors.SlopeLayers.cs:147 | only .prp ObjectFileName classified | terrain object files | none | report | SEL |
| C25 | Terrain/HeightPageSynthesis.cs:107,129 | 0.75/0.25; a = -0.5 | upsample kernel | terrain_compress.fx | synthesis | CEC (shader) |
| C26 | Terrain/TerrainHeightPages.Page.cs:75; Sampling.cs:30,70,119-121 | *256 - 128 | height decode | functions_terrain_internal.fxh:8; equivalence INFERRED | heights | CEC + APX |
| C27 | Terrain/TerrainBuilder.Framing.cs:58 | max(diag*0.5, 0.001) | radius floor | none | camera | VR |
| C28 | Terrain/Terrain.cs:88 | TerrainSteps 11 | progress steps | none | LoadProgress | VR (UI) |
| C29 | Terrain/TerrainHeader.cs:80,83 | RequiredVersion 2; NoBoundsMarker -999 | rd3d format | format | header | CEC (format) |
| C30 | Terrain/DecalMesh.cs:12 | MaxCells 255 | decal grid limit | 0x141e6a53b / 0x141e6a547 | DecalMesh | CEC |
| C31 | Terrain/PropTerrainHeight.cs:49; Terrain/TerrainGritMap.cs:48-54 | Terrain/CoarseHeightMap, Terrain/GritMap2, GritMapWidth/Height | FileDB tags | format | readers | CEC (format) |

### D. Props / placement / object config (root files)

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| D1 | ObjectConfig.cs:56 | DiffuseDisabledValue 0.5 | DIFFUSE_ENABLED=0 constant | model shader text (typed) | PropModels.CfgMaterial ~792 | CEC (shader) |
| D2 | ObjectConfig.cs:58-59,1172; PropModels.PlacementLoad.cs:466; PropDescriptor.cs:342 | ModelAlphaRef 0.3; authored cAlphaRef ignored for MODEL | ALPHA_REF | model_materials.fxh:39 (typed) | cutout | CEC |
| D3 | ObjectConfig.cs:138,145,148; PropModels.PlacementLoad.cs:23,26,29 | ShaderID 7 water, 2 glass, 8 pbr (declared twice), 6 decal, 14 icon | ShaderID->effect | table 0x145f246d0 + census (typed) | material dispatch | CEC |
| D4 | ObjectConfig.cs:563-575 | handled {MAIN,FILE,MODEL,PROP,PROPCONTAINER,MATERIAL,ORIENTATION_TRANSFORM,COLOR_TRANSFORM,CLOTH}; others -> nonDrawable | drawable .cfg node subset (PARTICLE, BILLBOARD, LIGHT, SEQUENCE, ANIMATION_TRANSFORM, ... not drawn) | none | Collect | SEL |
| D5 | ObjectConfig.cs:577-579 | CLOTH drawn as static MODEL at rest pose | cloth | none | parts | APX |
| D6 | ObjectConfig.cs:613-614 | DECAL only when Type == "Terrain" | decal subset | none | decals | SEL |
| D7 | ObjectConfig.cs:590-592 | const invisibleAtStart = false | start visibility (moved to ParticleGate 0x141c952b0) | none | ObjectModel | VR |
| D8 | ObjectConfig.cs:159-160,845 | absent transform -> identity | default transform | none ("engine default not recovered") | placement | VR |
| D9 | ObjectConfig.cs:774-784,859-876 | Scale * NonUniformScale | 117 scale pairing | INFERRED from shipped values | ReadOrientation | APX |
| D10 | ObjectConfig.cs:315-330 | text scan ".rdm" with prefix "data/" | undeclared mesh refs | none | report | VR (diag) |
| D11 | ObjectConfig.cs:824-826 | Animations children only ConfigType "ANIMATION" | animation list | format | ReadAnimations | SEL |
| D12 | EngineConfig/EngineConfigSchema.cs:~40-143; EngineConfigLoader.cs:78,175 | 31 ConfigType names (0x145f047c0) + serializer field lists; Proven=false for DAMAGE/BONELINK/OBJECTLINK/DISTANCESCALE/ANIMATION/DAYNIGHT (INFERRED from field names) | Anno 1800 .cfg schema transcribed from exe; applied to every .cfg incl. Anno 117 (no per-game schema) | typed exe addresses | EngineConfigLoader | CEC + APX |
| D13 | PlacementGraphic.cs:76-105 | missing _lodN -> next shipped sibling (LodSibling.Resolve) | LOD substitution | none ("rule was not recovered") | placement parts | VR |
| D14 | PropModels.PlacementLoad.cs:238-245 | comment "no other LOD is substituted; the model is omitted" | contradicts D13 | - | - | DIS (contradiction) |
| D15 | PlacementGraphic.cs:89-95,126 | 117 .fbx -> same-stem .rdm | 117 mesh naming | data census 481/481 (no exe) | mesh resolve | APX |
| D16 | PlacementGraphic.cs:152-159 | .prp accepted only as XmlText | FileDB .prp skipped | none | Walk | SEL |
| D17 | PropModels.cs:155,192-203 | PropGrid descriptors .cfg/.prp only; .brp not drawn | descriptor kinds | none | Load | SEL |
| D18 | PropModels.cs:632-655 | <stem>.prp, else declared, else <stem>.brp | descriptor resolution | none | ResolveDescriptor | VR |
| D19 | PropModels.cs:880-930 | unique basename .dds relocation across archive | texture relocation | none ("viewer resolution rule") | ResolveTexture | VR |
| D20 | PropModels.cs:662-677; PropModels.PlacementLoad.cs:556-557; PropDescriptor.cs:230-240 | FNV-1a of world position | <Colors> per-instance pick | none (RNG seed not recovered, INFERRED) | instance colour | APX |
| D21 | PropModels.cs:780-785 | _lod0 anchor -> _lod{n}.rdm | 117 cfg LOD path | mirrors PropLod 0x141e7ec90 | CfgLevelPath | CEC |
| D22 | PropModels.cs:256 | cTerrainTexRepetition default 4.0 | omitted value | prop_terrain.fx:136-143 (typed) | prop terrain | CEC (shader) |
| D23 | PropDescriptor.cs:56 | EmissiveDefault 2 | cEmissiveColor default | model_materials.fxh:277-286 (typed) | glow | CEC (shader) |
| D24 | PropDescriptor.cs:214 | ShippedNormalSkirtHeightDefault 0 | cNormalSkirtHeight | prop_terrain.fx:101-107 | skirt | CEC (shader) |
| D25 | PropDescriptor.cs:150-160 vs 206-207 | code sets useTerrainTint=false (untinted) but message says "uses 1 (full tint)" | missing cTerrainTintIntensity | none | prop tint | DIS (code/log mismatch) |
| D26 | PropDescriptor.cs:219; PropModels.PlacementReport.cs:127 | missing cAlphaRef -> 0 | alpha ref default | none ("neutral") | cutout | VR |
| D27 | PropDescriptor.cs:336 | missing cDiffuseColor -> neutral | diffuse default | none | albedo | VR |
| D28 | PropModels.PrpLoad.cs:122-127 | PropMaterial.Default white/opaque | no <Material> | none | draw | VR |
| D29 | PropModels.PlacementLoad.cs:684-686 | first GuidVariationList choice; DummyId 0 at origin; start sequence from DefaultFeedbackSequence | feedback actors | pick NOT FOUND / INFERRED (0x144032940, 0x144032270) | actors | APX |
| D30 | PropModels.PlacementLoad.cs:686 | FeedbackParametersGlobal UnitScaleFactor/ClipDistances/NightBehavior, scale element type 9 | not applied | data | none | DIS |
| D31 | PropModels.cs:620-624 | positionY_OS = 0 | instance data3.y | no producer recovered | prop VS | APX |
| D32 | PropModels.cs:292 | Plant wind and air-quality terms not applied | shader terms | - | none | DIS |
| D33 | PropModels.PlacementReport.cs:64-70 | "test_data/" prefix = dev placeholder | classification | none | report | VR |
| D34 | PropModels.PlacementLoad.cs:15-35,165 | ISLAND_PLACEMENT_HIDE / NEAR | diagnostics | none | placement | VR (diag) |
| D35 | PropModels.Vegetation.cs:8-18 | Large/Medium/Small; density from PropGrid instances only | scatter inputs | FUN_141f028c0, propGrid+0x1f8 | ShippedPropGenerate | CEC |

### E. Assets/

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| E1 | Assets/RdmMesh.Attributes.cs:156-205 | 2*b/255 - 1 | packed normal decode | "divisor 255 is UNKNOWN", inferred from data | normals | APX |
| E2 | Assets/RdmMesh.Attributes.cs:27,120,179 | degenerate -> +Y | normal fallback | none ("no engine source") | mesh | VR |
| E3 | Assets/RdmMesh.Reporting.cs:91 | inferred bone records | skeleton block | INFERRED | report | APX |
| E4 | Assets/RdmMesh.Layout.cs, .Descriptors.cs, .Instances.cs, RdmSkeleton.cs, RdmAnimation.cs | offsets 0x04..0x34; semantics 0..7; storage 3/5/6/7 | .rdm layout | format constants | readers | CEC (format) |
| E5 | Assets/LowPolyData.cs:37,58,61 | stride 0x14; UV/65535*MaxUV | .brp LowPolyData | format | clusters | CEC (format) |
| E6 | Assets/TextureDecodeCache.cs:21,28 | 64 MiB, 4 MiB | decode cache | none | cache | VR |
| E7 | Assets/DdsTexture.cs:13; RawDds.cs:20-23; GpuTextureDecode.cs:42-45 | DDS constants; embedded HLSL decoder | DDS | DDS spec | decoders | CEC (format) |

### F. src/IslandEditor.Rendering

| # | file:line | literal / value | represents | origin | consumer | cat |
|---|---|---|---|---|---|---|
| F1 | Rendering/Passes/PropCuller.cs:14-17 | type 7; 240 | decal-detail distance scale | DAT_14550de54 (renderer.c 270426) | PropCuller | CEC |
| F2 | Rendering/Passes/PropCuller.cs:24 | ["grass","bushes","trees","rocks","quay","water"] substring of path | prop categories | UTF-16 table 0x1451f17c0; 0x141f06470 (typed copy) | CategoryOf | CEC |
| F3 | Rendering/Passes/PropCuller.cs:27-34 | NoCategory 6; Trees 2, Rocks 3, Quay 4; NotAProp -1 | category ids | 141f064ac; NotAProp none | cull | CEC / VR |
| F4 | Rendering/Passes/PropCuller.cs:29 | .cfg MODEL distance unscaled | cfg cull scaling | none ("no scaling established") | cull | APX |
| F5 | Rendering/Passes/PropCuller.cs:69 | 540.0 | reference half height | DAT_14550ded8 | screen-size cull | CEC |
| F6 | Rendering/Passes/PropCuller.cs:71-74 | headless: distance culls off | screenshot cull | none ("viewer rule") | cull | VR |
| F7 | Rendering/Passes/PropFadeState.cs:9,16-22 | 800 ms, 600, 0.6 | LOD fade | 141d830e5, 0x14550df00, 141d8301a, 0x14550d74c; timer->FadeState INFERRED | fade | CEC + APX |
| F8 | Rendering/Passes/PropFadeState.cs:103 | 0x9e3779b9 | stagger hash | none | fade | VR |
| F9 | Rendering/Passes/PropLod.cs:10-21 | 5; "_lod0." -> "%ls_lod%u.rdm" | LOD ladder | 141e503b1, 0x14520b630, 0x14520b640 | LevelPath | CEC |
| F10 | Rendering/Passes/PropConstantLayout.cs:10-41 | 56 dwords; TerrainAdaptAbsolute 5 ("next free value") | viewer cbuffer | none ("viewer layout") | prop pass | VR |
| F11 | Rendering/Passes/OcclusionProbeVolume.cs:65-76 | 7 layers; snorm 127; whole island at once (engine streams blocks) | occlusion probe volume | 0x141ef7471, 0x141efb03a, 0x14550f720 | cOcclusionProbeTex | CEC + APX |
| F12 | Rendering/Passes/SkySphereMesh.cs | engine dome sub_141eaea60 (0x21 x 0x21, pi/32, pi/16, 16-bit strip) | sky tessellation | read from the exe | sky | RESOLVED 2026-12-01 |
| F13 | Rendering/Passes/SkyFrameConstants.cs:12 | 84 floats | viewer cbSkyFrame | viewer shader | sky | VR |
| F14 | Rendering/Passes/SkyAmbientDocument.cs:13 | regex "<Name>value</>" | ambient leaf parse | regex on text | sky | SEL |
| F15 | Rendering/Passes/PhysicalAtmosphereShader.cs:20 | "PhysicalAtmosphere.hlsl" | viewer-authored atmosphere | none | 117 sky | HC (viewer shader) |
| F16 | Rendering/Shaders/ShaderSources.cs:13 | embedded viewer HLSL | hand-written shaders in place of shipped .fxo | none | viewer passes | APX |
| F17 | Rendering/ViewerSwitches.cs:72-81 | ISLAND_GAME_SHADERS false, ISLAND_SHIPPED_BAKE false, ISLAND_SHIPPED_INLAND_SSR false, ISLAND_DCLUSTER false | shipped paths off by default | none | renderer | VR |
| F18 | Rendering/ViewerSwitches.cs:62,74-80 | MODEL_ANIM, SHIPPED_TERRAIN/PLANTS/GRASS/MODELPBR/CLOTH/INLAND true | feature defaults | none | renderer | VR |
| F19 | Rendering/Shaders/ShaderBytecodeCache.cs:20 | %LOCALAPPDATA%/IslandEditor/shadercache | cache dir | none | cache | VR (tooling) |
| F20 | Rendering/FrameStats.cs:49,243 | ReportEvery 120 | stats | none | log | VR (tooling) |

### Counts (dual-tagged rows counted under each tag)

| category | count |
|---|---|
| HARDCODED-CONTENT | 11 |
| CITED-ENGINE-CONSTANT | 36 |
| VIEWER-RULE | 62 |
| APPROXIMATION | 27 |
| SELECTIVE-LOADER | 13 |
| DISCONNECTED | 9 |

## Table D: Core, Formats, Dds, Sequence (incl. the file-access stack)

_Merged from `work/engine/audit/AUDIT-core-formats-sequence.md` on 2026-12-01; content unchanged except heading levels._

Scope: `src/IslandEditor.Core`, `src/IslandEditor.Formats`, `src/IslandEditor.Dds`, `src/IslandEditor.Sequence` (all `.cs`, bin/obj skipped). Read-only audit, 2026-11-30.
Line numbers are from the working tree at audit time. "Consumers" were found by grep over all of `src/` (Viewer included).

Categories: **HC** HARDCODED-CONTENT, **CE** CITED-ENGINE-CONSTANT (format constant / exe address / shipped file cited), **VR** VIEWER-RULE, **AP** APPROXIMATION (inferred, measured-not-derived, fallback), **SL** SELECTIVE-LOADER, **DC** DISCONNECTED.

Counts (rows in Part A): HC 30, CE 22, VR 15, AP 19, SL 18, DC 10 — 114 rows.

---

### Part A — Inventory

#### A.1 Game profiles (Core/Games)

| # | file:line | literal / value | represents | origin | consumers | cat |
|---|---|---|---|---|---|---|
| HC-1 | Core/Games/GameProfiles.cs:21 | `Bin/Win64/Anno1800.exe`, `maindata`, confirm `^data0\.rda$`, Steam `916440`, Documents `Anno 1800` | 1800 install evidence | Documents folder cites ENGINE-DEBUGGING.md; rest uncited | GameInstall, GameInstallLocator, SteamLibraryGames, EngineIni | HC |
| HC-2 | Core/Games/GameProfiles.cs:21 | GamePathTable: `config/export/main/asset/{assets,templates,properties}.xml`, `config/engine`, `config/engine/material_sets`, `config/engine/ambientsettings/{local,global}`, `config/engine/enginesettings/default.xml`, `config/engine/prop_sets/prop_sets.xml`, `config/game/camera.xml`, `graphics`, `graphics/landscape/terrain`, `graphics/effects/sky`, `graphics/effects/color_grading`, `sessions/islands/pool/modded`, `config/engine/posteffects/post/default.pfx` | 1800 content layout | measured; only default.pfx cites a doc | IslandSceneLoader, IslandRenderDependencies, GameBootSequence, Default/Streaming/SequenceVerification, LoadingSceneData, Viewer | HC |
| HC-3 | Core/Games/GameProfiles.cs:21-31 | `data/graphics/effects/water/foam01.psd`, `noise/noise_tex_3_16.png`, `noise/noise01.png`, `noise/noise_3d.dds`, `waves_small_xz.dds`, `waves_small_y.dds`; UnderwaterHeightMap null | 1800 engine textures | no exe address for 1800 | Viewer WaterPass, EngineWaterTextures, Dx12Viewer.Water | HC |
| HC-4 | Core/Games/GameProfiles.cs:21 | `TerrainManager, RegrowManager, AreaManager, AreaManagerData, AreaIDs, SpawnAreaPoints` | required gamedata managers | measured | island validation | HC |
| HC-5 | Core/Games/GameProfiles.cs:51 | `terra_01.xml` | default material set | IslandSceneLoader.cs:747 cites 0x1451f5710 | IslandSceneLoader.ReadMaterialSet | HC (cited) |
| HC-6 | Core/Games/GameProfiles.cs:53 | `cDayNight, cWaterQuality, cLgtDirectionUncapped, cLgtCamBoundActive, cInlandWaterHeightOffset`, `cScatteringSunColor` | water cbuffer names | shipped .fxh | Viewer water | HC |
| HC-7 | Core/Games/GameProfiles.Anno117.cs:45-53 | `Bin/Win64/Anno117.exe`, `^provinces_roman\.rda$`, `^provinces_celtic\.rda$`, `3274580` | 117 install evidence | ANNO117-ISLAND-INVENTORY §6.1/§6.3 | GameInstall | HC |
| HC-8 | Core/Games/GameProfiles.Anno117.cs:72-113 | 117 path table (`shared`, `base`, `config/export/assets.xml`, `graphics/library/environment/material_sets`, `config/engine/ambientsettings`, `config/engine/globals.xml`, `config/engine/prop_sets.xml`, `graphics/engine/sky`, `graphics/library/ambient/color_grading`, `config/engine/posteffects/default.pfx`, `[^/]*\.exr`) + textures `data/base/graphics/engine/{water/foam01_0.dds, noise/noise_tex_3_16_0.dds, noise/noise01_0.dds, noise/noise_3d.dds, water/waves_small_y.dds, noise/perlin_noise_and_gradients.dds, environment/rainsplash2_bump.dds}` | 117 layout | §6.4/§6.5; exe UTF-16 0x14559cfe0, 0x145597ca0, 0x145595de0, 0x14559d05c | as HC-2/HC-3 | HC |
| HC-9 | Core/Games/GameProfiles.Anno117.cs:63 | manager list ending `ObjectSpawnManager` | 117 validation | §6.6 | validation | HC |
| HC-10 | Core/Games/GameProfiles.Anno117.cs:183 | `cDayNight, cLgtDirectionUncapped` | 117 water cbuffer names | §6.9 | Viewer | HC |
| HC-11 | Core/Games/GameProfiles.cs:31; Anno117.cs:173 | `GritMap2 8`, `SlushMap 4`, `TintsMap 4`; 117 GritMap2 only | rd3d block map word counts | measured, DeclareGame | rd3d decode, provenance | HC |
| HC-12 | Core/Games/GameBranding.cs:29-41 | 4 x `data/ui/2kimages/main/assets16/logo_large_*_0.dds`; 2 x `logo_anno117paxromana_880x328_0.dds` | logos | read from maindata 2026-11-14 | Viewer GamePicker | HC |
| HC-13 | Core/Games/GameInstallLocator.cs:18,83-84,126-166 | `%LOCALAPPDATA%\IslandEditor\game-folder.txt`; env `ANNO1800_DIR`/`ANNO117_DIR`; Steam/Ubisoft/Epic registry and manifest locations | install discovery | launcher conventions | GameInstallLocator | HC |
| HC-14 | Core/Games/EngineIni.cs:51-64,122-253 | `<Documents>\<game>\config\engine.ini`; ~30 typed keys | user engine.ini | DisableTMMU cites 0x140a6f7a0; others from the shipped file | Viewer (DisableTmmu, LightBoundToCamera), EngineIniCommand | HC |

#### A.2 Engine constants in profiles

| # | file:line | value | represents | origin | consumers | cat |
|---|---|---|---|---|---|---|
| AP-1 | Core/Games/GameEngineConstants.cs:9-17; GameProfiles.cs:31; Anno117.cs:127 | `SeaLevelWorldMetres 0` | sea plane | INFERRED | Viewer water/terrain, provenance | AP |
| AP-2 | Core/Games/GameProfiles.cs:31 | NormalMapIntensity 20, Parallax 7, SelfShadow 3, SelfShadowLength 1.5, GlowBrightness 4.59479 | cTrnRenderParams, cGlowBrightness | MEASURED from live game memory (LIVE-READ-2026-11-06); writer not recovered | Viewer TerrainBuilder, model shading | AP |
| CE-1 | Core/Games/GameProfiles.Anno117.cs:138-154 | TerrainBakedTexSize 512, NormalMapIntensity 128 (=64*512/256), Parallax 3.5, SelfShadow 3.0, Length 1.5 | 117 terrain constants | 117 terrain.fxh:1134-1136,1155,1325; exe 0x1425fcff7/0x1455fafe8. Typed copies of values that ship in files (1800 already reads TERRAIN_BAKED_TEX_SIZE at run time via Viewer ShippedTerrainDefines). GameEngineConstants.cs:24 says 117 "ships no .fx" while this block cites 117 terrain.fxh — inconsistent | Viewer TerrainBuilder | CE |
| AP-3 | Core/Games/GameProfiles.Anno117.cs:160-163 | GlowBrightness neutral 0 | emissive | NOT FOUND, prints RenderOmission | Viewer TerrainBuilder.HeightSources | AP |
| DC-1 | Core/Games/GameEngineConstants.cs:53-62 | ShadowDepthBias*, MaxRiverFlowSpeed | never set by any profile | NOT FOUND | Viewer WaterfallPass / RiverFlowMap read always-null values | DC |
| VR-1 | Core/Games/GameProfiles.cs:31; Anno117.cs:116 | `GameIslandFormats(2, 1)` zlib level 1 | editor re-encode level | editor choice (DeclareBudget) | tools\RdaConsole | VR |
| VR-2 | Core/Games/GameProfiles.cs:31-50 | ShaderID→family `{0 Cloth,1 Model,2 Glass,4/5 Cutout,6 TextureAtlas,7 Water,8 Model,9 Flipbook,14/16/17 Interface,18 LowPoly}`; 117 empty | object shader families | "this project's decoding" | Viewer object renderer | VR |
| CE-2 | Core/Games/EngineTextureName.cs:18-48 | `<stem>_0.dds` | texture name rule | FUN_141ec11f0, 0x14520d238 (1800 only) | IslandRenderDependencies, Viewer | CE |
| CE-3 | Core/Games/GameArchiveSet.cs:78-85 | rank data→locale→benchmark | load order | ANNO1800-08; fallback mode only | GameInstall.Archives | CE |

#### A.3 Binary-format and exe-cited constants

| # | file:line | value | represents | origin | cat |
|---|---|---|---|---|---|
| CE-4 | Formats/Archive/RdaDirectory.cs:16-44 | `Resource File V2.2`, 784, 792, block 32, entry 560, path 520 | RDA V2.2 | Rda_ReadHeader 0x140076d80, Rda_NextBlock 0x140076ea0 | CE |
| CE-5 | Formats/Archive/RdaKeyStream.cs:14-22 | seed 0x71C71C71, MSVC LCG | RDA XOR stream | FUN_14006ba80, file offset 0x6B095 | CE |
| CE-6 | Formats/Archive/GameFileDatabase.cs:66-107 | ids 0/1/0x8000, footers 0xFFFFFFFE/0xFFFFFFFD, word 8, table offsets 16/12, tag/attr names | file.db grammar | 0x140099120; AnnoRDA / FileDBReader specs | CE |
| CE-7 | Formats/Archive/GameFileChecksum.cs:48-61 | `checksum.db`, `checksum_h.db`, salt length 32 | checksum | 0x1400e0db0; the salt itself is read from the exe at run time | CE |
| CE-8 | Formats/Savegame/SavegameContainer.cs:37-49 | 792, 32, +24, 0x78 | .a7s envelope | Rda_ReadHeader | CE |
| CE-9 | Formats/FileDb/HeightPageTerrain.cs:59,63,186,189 | 32768, 256, ScaleFactor {2048,1024,512}, QuantBits {6,7,8} | .ctt decode | exe tables 0x1451fd3b0/0x1451fd3c8 (typed; could be read from the exe) | CE |
| CE-10 | Core/Data/CoarseHeightSampler.cs:41-47 | 2 texels/unit, 1/256, MissingMapHeight -12 | GetHeight port | 0x141dd8730, DAT_14550d700/480/e26c | CE |
| CE-11 | Core/Data/TerrainHeightEncoding.cs:22-28 | 0.00390625, 32768, 32767 | mesh height scale | ANNO1800-09 | CE |
| CE-12 | Core/Data/NuggetVertexCodec.cs:62; MeshPage.cs:63; MeshCluster.cs:9-14 | stride 16, record 0x60 | .tmc mesh page | 0x141ddecd0, 0x141e238b0 | CE |
| CE-13 | Core/Data/TerrainMaterialPackEncoding.cs:12-18; TerrainGroundBlend.cs:8 | 6 slots x 5 bits, max 31; AlphaLevels 31 | material pack | **no citation in the file** | CE (uncited) |
| CE-14 | Core/Paths/BezierPath.cs:57-60 | tangent 1/6, segment min 0.1 | Bezier defaults | 0x14227e2e0/0x14227e2e9 | CE |
| CE-15 | Sequence/GeneratedPropPlacement.cs:16-22,112-116 | MaxRecords 0x17f, SkippedGroundType 1, MinFreeShare 0.33, 65535, 2*pi | generated prop scatter | 141f0316d, 141f03659, 0x14550d644 | CE |
| CE-16 | Sequence/IslandSceneLoader.cs:194-204 | MaterialIDBlockSize default 4 | absent rd3d field | 0x141c72ad3 | CE |
| CE-17 | Sequence/IslandContainers.cs:24-28; GameLoader.cs:406-427,441-443 | `rd3d.data`, `gamedata.data`, `.a7m`->`.a7minfo`, `/_gamedata/<name>/gamemapimage.png`, `%ls%d/%d%s%d.tmc` | island member/sibling names | 0x1450763e0, 0x1450dda78, FUN_1411710e0, FUN_141177b00, 0x145201d38 | CE |
| CE-18 | Sequence/GameBootSequence.cs:36 | `benchmark.rda` | optional archive | 0x1450552e0 | CE |
| CE-19 | Sequence/IslandRenderDependencies.cs:19 | `data/graphics/effects/noise/blue_noise_32.png` | cBlueNoiseTex | UTF-16 0x14520a9c0 | CE (content path) |
| CE-20 | Sequence/PropSetDocument.cs:10-11 | Large/Medium/Small | prop set sections | 0x141e03c50, table 0x1451fa138 | CE |
| CE-21 | Dds/DdsFormatTables.cs:281-388 | EngineAcceptsDxgi, EngineFormatToDxgi (45 dwords) | engine DDS acceptance | 0x141db9090, DAT_1451f5920 | CE |
| CE-22 | Dds/DdsHeader.cs:21-41; DdsFormatTables.cs:14-260 | DDS magic/sizes/flags; DXGI/D3DFORMAT/FourCC tables | DDS protocol | public SDK headers | CE |

#### A.4 Hard-coded content in Sequence (outside the profile)

| # | file:line | literal | represents | origin | consumers | cat |
|---|---|---|---|---|---|---|
| HC-15 | Sequence/AssetMeshVisibility.cs:25; GraphicsSettingsCatalog.cs:40; LoadingSceneData.cs:65 | `data/config/export/main/asset/assets.xml` (3 copies) | 1800 asset doc duplicated beside the profile's AssetsFile | none | visibility, graphics menu, loading screen | HC |
| HC-16 | Sequence/UnderwaterConfig.cs:19; WaterFullRead.cs:204 | `data/config/engine/underwater/underwater.xml` | underwater config, not in the profile | none | water audits | HC |
| HC-17 | Sequence/WaterFullRead.cs:47-77 | 11 water textures (caustics.dds, foam01.psd, perlin_noise.dds, rainsplash2_bump.dds, duckweed/duckweed_norm.psd, algae/algae_norm.psd, particles_spray2.psd, waves_small_xz/y.dds) + 6 .fx + 2 .fxh | water inputs | exe offsets sub_141ec3510 +0x88.. | WaterCommands | HC (cited) |
| HC-18 | Sequence/SettingsDump.cs:59-61 | camera.xml, camera_2kmap.xml, camera_region_view.xml | camera configs | none | SettingsDump | HC |
| HC-19 | Sequence/PhxReader.cs:29 | `data/ui/studio/generated/` | PHX folder | exe template 0x1454cfbf8 | PhxReader, GameLoader | HC |
| HC-20 | Sequence/IslandReferenceAudit.IslandRun.Documents.cs:18; .Tables.cs:115 | `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` | BRDF LUT | none | reference audit | HC |
| HC-21 | Sequence/LoadingSceneData.cs:62,158,214,303,360-377 | `LoadingScene`, `LoadingScreenFolder`, `data/config/gui/`, `texts_metadata.xml`, `texts_english.xml`, language->file table | loading screen + localisation | none | Viewer loading screen | HC |
| HC-22 | Sequence/GraphicsSettingsCatalog.cs:33 | `GraphicSettings` | menu asset id | none | settings | HC |
| HC-23 | Sequence/IslandSceneLoader.cs:175-190 | 16 typed rd3d header fields `Terrain/GridWidth`..`Terrain/MaterialSetFileName` | header | shipped schema | scene loader | HC (typed list) |
| HC-24 | Sequence/IslandSceneLoader.cs:792; IslandRenderDependencies.cs:102-108 | `DiffuseFileName, HeightFileName, SpecFileName, NormalFileName`; `GritDiffuseTexture`..`SubSurfaceTexture` | material slots | ANNO1800-10 | scene loader, deps | HC |
| HC-25 | Sequence/IslandWater.cs:37-76; AmbientWater.cs:112-152 | `WaterInfos`, `WaterFlow`, `GameSessionManager/WorldManager/{Water,RiverGrid}`, kinds `River, Lake, CoastLine`, ~35 typed field names | water fields | shipped docs; unread fields counted | Viewer water, audits | HC |
| HC-26 | Sequence/FeedbackActors.cs:31-34 | `Default, Work, LowProductivity, Cheer, Boosted, Riot, RiotSpecial01..03`; ShowObject 6 | feedback sequences | partial (0x145123a00) | FeedbackActors | HC |
| HC-27 | Sequence/ParticleGate.cs:33-36 | `ORIENTATION_TRANSFORM, DAYNIGHT_TRANSFORM, UNEVENTERRAIN_TRANSFORM` | positional transformers | partly cited | particle gate | HC |
| HC-28 | Core/Models/IslandPreviewAssets.cs:17-29 | `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage*.png` + preference order | preview images | none | IslandSceneLoader.ReadMapImages | HC |
| HC-29 | Sequence/FieldTypeTable.cs:20; IslandEditor.Sequence.csproj:24 | embedded `docs/anno1800/readers/data/ANNO1800-FIELD-TYPES-EXE.tsv` | FileDB field types (1800 only) | exe serializer addresses per row | GameDocumentReader via LoadCommand:109 / ReadAllCommand:59 | HC (typed list) |
| HC-30 | Formats/FileDb/FileDbSchemaLibrary.cs:19; IslandEditor.Formats.csproj:30-41 | 12 embedded schemas `Anno1800Island.*` / `Anno117Island.*` (GameData, HeightPage, IslandInfo, MeshPage, Rd3d, MapTemplate) | typed island schemas | measured on shipped bundles | FileDbDocument, FileDbXmlConverter, island codec | HC (typed list) |

#### A.5 Viewer/editor rules

| # | file:line | rule | origin | cat |
|---|---|---|---|---|
| VR-3 | Core/Games/GameInstall.cs:13,51-56,164 | search depth 4; skip `$*`/`System32`; refuse >1 game; exe cross-check | tool | VR |
| VR-4 | Core/Games/GameProfiles.cs:21; Anno117.cs:67 | ArchivePattern regexes; 117 enumerates `zz_patchfiles`, `(c?dlc\d+_)?(graphics or provinces)..`, `config`, `shared_configs`, `shaders`, `ui`, `infotips`, `script`, `sound`, `video`, `file_browse_patterns` | measured names | VR |
| VR-5 | Sequence/LoadingSceneData.cs:358-377 | language from CurrentUICulture else English | "a viewer choice" | VR |
| VR-6 | Formats/Effects/FxoFamily117.cs:150-164 | build cost: penalise `ENABLE_RTGI/SSR/LOCAL_SHADOWS/RAYTRACED_REFLECTIONS`, prefer `DISABLE_SSAO/LSAO/LSSO_SAMPLING` | "viewer build rule" | VR |
| VR-7 | Sequence/IslandFileAudit.cs:43-47,121-237,298 | DirectoryClasses, extension->reader table, KnownUnknowns `data/config/game/2052503.sp` | classification | VR |
| VR-8 | Sequence/IslandReferenceAudit.Tables.cs:243-254; .Text.cs:44-46 | needed/not-needed verdicts; reference extension whitelist | audit | VR |
| VR-9 | Sequence/LoadCommand.cs:109; ReadAllCommand.cs:59 | field types only for Anno1800 | tool | VR |
| VR-10 | Sequence/IslandCatalog.cs:66-90 | group = `<pack>/<session>` (name prefix before `_`), campaign chapter | UI grouping | VR - **resolved 2026-12-01**: replaced by the engine grouping (RandomIsland region, MapGenerator size class sub_1411713e0, type; or the placing template), FILE-TYPE map section 3 |
| VR-11 | Sequence/IslandAssetIndex.cs:300-325 | Variation % files.Count; negative unresolved; only .cfg/.prp | "engine fallback branch", no address | VR - **resolved 2026-12-01**: engine rule sub_140ca60e0 (unsigned variation, modulo only on the default branch, skins via Object/Skins/SkinList); the .cfg/.prp extension check remains a viewer check |
| VR-12 | Formats/Archive/RdaFileSystemIndexFile.cs:13-15; Sequence/GameArchiveFiles.cs:19-32,156-188 | own `.rdaindex` cache (RDAFSIDX v1) | tool cache, no-file.db mode only | VR |
| VR-13 | Sequence/IslandPlacementAssets.cs:44,570-575 | MaxChainFiles 64; malformed scale -> 1 | guard | VR |
| VR-14 | Sequence/GameDocumentReader.cs:31-48,289-296 | format sniff by magic list | published + measured | VR |
| VR-15 | Formats/ObjectConfigFormat.cs:58-92 | .cfg/.prp/.brp container decided by bytes | measured | VR |

#### A.6 Approximations / inferred / fallbacks

| # | file:line | behaviour | origin | cat |
|---|---|---|---|---|
| AP-4 | Core/Data/ActiveMapGridMaskCodec.cs:11-17 | RootUnitsPerCell 8 | INFERRED | AP |
| AP-5 | Core/Data/ActiveMapGridMaskCodec.cs:334,407-435 | fallbackActiveRect | tool | AP |
| AP-6 | Core/Data/TerrainHeightEncoding.cs:15-24 | GameDataUnitsPerRawStep 1/128 | UNKNOWN | AP |
| AP-7 | Sequence/IslandSceneLoader.cs:632-644 | RegionOf only under graphics/config/shaders/sessions | typed folder list | AP - **resolved 2026-12-01**: removed with the regional texture retry (AP-9) |
| AP-8 | Sequence/IslandSceneLoader.cs:647-670 | ResolvePath exact -> region -> **first index path with the same suffix** | viewer resolver | AP - **resolved 2026-11-30**: exact engine-index lookup only (misses counted) |
| AP-9 | Sequence/IslandSceneLoader.cs:672-719 | mip chain: stem -> regional -> unique basename `_0.dds` anywhere | mirrors Viewer PropModels | AP - **resolved 2026-12-01**: declared stem only (EngineTextureResolver 0x141ebca50 has no regional or basename search); the basename search was already gone |
| AP-10 | Sequence/IslandSceneLoader.cs:444-466; LodSibling.cs:32-60 | `.psd`->`_N.dds`, `.fbx`->`.rdm`, `_lodN` | partly cited | AP |
| AP-11 | Sequence/IslandSceneLoader.cs:511-527; IslandScaleAudit.PropWorldTest.cs:109-119; IslandPacker.cs:113-115; LinkageAudit.cs:119 | `.prp`/`.brp` substitution | tool | AP |
| AP-12 | Sequence/IslandSceneLoader.cs:741-747 | no MaterialSetFileName -> terra_01.xml | 0x1451f5710 | AP |
| AP-13 | Sequence/IslandSceneLoader.cs:384 | PropGrid no Index -> -1, no Position -> 0 | 0x141f366e0 | AP |
| AP-14 | Sequence/IslandPlacementAssets.cs:578-580 | no Orientation -> yaw-only quaternion | "engine fallback", no address | AP - **resolved 2026-12-01**: no Orientation = the Mesh constructor orientation [0x145e64e78] (identity, sub_1410640a0), read from the exe; the render description sub_1410663d0 never uses Direction |
| AP-15 | Sequence/GameIsland.cs:64-75,95-110 | page folder, then suffix search | tool | AP - **resolved 2026-12-01**: engine folder only (FUN_141177b00); all 301 islands have their pages there |
| AP-16 | Sequence/FeedbackActors.cs:14-16,110; ParticleGate.cs:79,126 | default sequence "Default"; INFERRED gating | INFERRED | AP |
| AP-17 | Formats/Archive/GameFileDatabase.cs:371-380,435-437 | absent attribute -> 0; absent ResidentBufferIndex -> 0 | measured writer rule | AP |
| AP-18 | Sequence/UnderwaterConfig.cs:43 | `_0.dds` before `.dds` (opposite order to EngineTextureName) | tool | AP |
| AP-19 | Sequence/GameLoader.cs:286-300,566-589; IslandSceneLoader.cs:616-624 | references by regex `data/[A-Za-z0-9_./-]+` over bytes; any field named *guid* read as int32 GUIDs | heuristic | AP |

#### A.7 Selective loaders

| # | file:line | selection | skipped / effect | cat |
|---|---|---|---|---|
| SL-1 | Sequence/LoadingSceneData.cs:78-87; GraphicsSettingsCatalog.cs:41-48 | main `assets.xml`, excluding paths containing `/dlc` or `/scenario` | DLC/scenario asset docs never read | SL |
| SL-2 | Sequence/LoadingSceneData.cs:158 | one text folder | other localisation folders | SL |
| SL-3 | Core/Games/GameInstall.cs:15-23 + GameArchiveSet.Order | fallback: `*.rda` filtered by the profile regex | non-matching archives silently dropped | SL |
| SL-4 | Formats/Archive/GameFileDatabase.cs:542-595 | only ArchiveMap/FileTree/PathMap/FileMap/ArchiveFiles/ResidentBuffers | other tags -> State.Skipped | SL |
| SL-5 | Formats/Archive/GameFileDatabase.cs:622-623 | archive = `archiveFolder + GetFileName(name)` | directory part of ArchiveFiles names discarded | SL |
| SL-6 | Sequence/IslandSceneLoader.cs:753-766 | material set via `Regex.Split("<Material>")`: ID, FileName, ObjectFileName, GroundType | other fields | SL |
| SL-7 | Sequence/IslandSceneLoader.cs:788-805 | 4 texture slots | other slots | SL |
| SL-8 | Sequence/IslandWater.cs:63-76; AmbientWater.cs:149-152 | fixed field sets | unread fields are counted (not silent) | SL |
| SL-9 | Sequence/IslandPlacementAssets.cs:977-982; IslandWater.cs:311-314; WaterfallEffectAudit.cs:45-91; IslandWaterAudit.cs:46; IslandWaterSplines.cs:64 | name contains `waterfall` | identification by name, not by type | SL |
| SL-10 | Sequence/FxoDocumentAudit.cs:27; WaterFullRead.cs:317; NameCatalog.cs:149 | `data/shaders/fx/*.fx`, `data/shaders/cache/*.fxo` | 1800 layout; 117 `data/base/...` missed | SL |
| SL-11 | Sequence/IslandAssetIndex.cs:204-240 | Template, GUID, Name, Filename, OnlyVisibleInEditor, InitialVisibility; ValueFields only for placed GUIDs | rest of each asset | SL |
| SL-12 | Sequence/DefaultSequence.cs:82; SequenceVerification.cs:62 | TypedDocument name filter `Contains("Ambient")`... | other gamedata | SL |
| SL-13 | Sequence/RdmBounds.cs:7-11 | `.rdm` bounds only | geometry/skeleton | SL |
| SL-14 | Sequence/PhxReader.cs:9-10; NameCatalog (.fxo strings) | proven pieces / printable strings only | rest undecoded | SL |
| SL-15 | Dds/Program.cs:80-90 | `.dds` header probe, 148 B | pixel data | SL |
| SL-16 | Formats/Archive/GameFileDatabase.cs:473-482 | first 0x8000 string kept only if UTF-16 | 117 FNV-1a64 key dropped | SL |
| SL-17 | Sequence/IslandReferenceAudit.cs:66; .Text.cs:44-46 | local `.a7m .a7minfo .data .tmc .ctt`; ~22 reference extensions | others not followed | SL |
| SL-18 | Sequence/GameDocumentReader.cs:57 + LoadCommand.cs:109 | FileDB typed for 1800 only | 117 values raw | SL |

#### A.8 Disconnected

| # | file:line | item | evidence | cat |
|---|---|---|---|---|
| DC-2 | Core/Games/GamePathTable.cs:6 | TerrainMaterialsFolder, EngineGlobalsFile, SkyCubeFolder, ColorGradingFolder, EngineConfigFolder, GraphicsFolder, PostEffectsPattern | referenced only in GamePathTable/GameProfiles across all of `src/` | DC |
| DC-3 | Core/Games/GamePathTable.cs:6; GameProfile.cs:86 | ModdedIslandPoolFolder | only constructor validation | DC |
| DC-4 | Core/Games/GameEngineTextureSet.cs:7,60-79 | BlueNoise | never assigned; blue noise comes from IslandRenderDependencies instead | DC |
| DC-5 | Formats/Archive/GameFileDatabase.cs:250; ModificationTime | UnlocatedRecords; per-record timestamps | no external reader (timestamp only written to the tool's own cache) | DC |
| DC-6 | Formats/Archive/GameFileDatabase.cs:476-482 | 117 FNV key | dropped | DC |
| DC-7 | Core/Games/EngineIni.cs:150-192 | Debugging/Capture keys | only dumped | DC |
| DC-8 | Formats/Savegame/SavegameContainer.cs | .a7s reader | only the SavegameCommand CLI | DC |
| DC-9 | Sequence/GameLoader.cs:160-163 | GuidValuedFields, RelativeNames | statistics only | DC |
| DC-10 | Formats/Archive/RdaFileSystem.cs:14-16,49-54 | per-archive ResidentBuffers empty in file.db mode | by design | DC |
| (DC-1) | see A.2 | ShadowDepthBias*, MaxRiverFlowSpeed | always null | DC |

---

### Part B - File-access stack today

#### B.1 Install discovery
* `GameInstallLocator` (Core/Games): remembered `game-folder.txt`, env `ANNO1800_DIR`/`ANNO117_DIR`, Steam libraries (`libraryfolders.vdf`, `appmanifest_<appid>.acf` with the profile's app id), Ubisoft and Epic records.
* `GameInstall.TryDetect` (GameInstall.cs:34-72): per profile in `GameProfiles.All`, checks `<folder>/maindata` and `<folder>` with the profile's confirming archive regexes, else walks subfolders to depth 4; more than one game is refused; returns `GameInstall(Profile, ArchiveFolder, Executable)`.
* Adding a game means adding a `GameProfile` in code. There is no data-driven profile.

#### B.2 Index (Sequence/GameArchiveFiles.cs)
1. `file.db` or `file_h.db` present -> `BuildFromGameIndex`: `GameFileDatabase.Open` maps the document and walks the FileDB tree by names from its own dictionary (v1/v2/v3; 1800 FileTree/PathMap nesting and the 117 flat FileMap). Live records kept, deleted counted, memory-resident mapped to archive -1. `ArchiveFiles` order, `ResidentBuffers`, `LastArchiveFile` checked. `GameFileChecksum.Verify` (salt read from the exe). `RdaFileSystem.FromFileDatabase` -> sorted array.
2. No index -> fallback: `GameInstall.Archives()` (`*.rda` filtered/ordered by `GameArchiveSet`), `RdaFileSystem.Build` reads each `RdaDirectory` in parallel and merges by load order (later wins, Deleted removes); optional `.rdaindex` cache.
3. Process cache `_indexes[ArchiveFolder]`, revalidated by archive stamps (path, length, mtime).

#### B.3 Request resolution
* `RdaFileSystem.TryFind(path)`: binary search, `OrdinalIgnoreCase`. No slash/prefix normalisation: callers pass `data/...` with `/`. `StartingWith(prefix)` for folders.
* `RdaFileSystemReader`: lazy memory-mapped `RdaMemberReader` per archive (stamp re-checked on open), cached decode per global resident buffer; `RdaStoredBytes` handles zlib + XOR stream + resident slices.
* `IGameDataSource` (Sequence): `Paths`, `TryFind`, `Read`, `ReadPrefix`.
  * `ArchiveGameDataSource`: index + reader; a rooted on-disk path is read from disk (precompiled `.fxo` under Documents).
  * `FolderIslandSource`: one loose island folder under virtual `data/`; island containers detected by content and members exposed as `x.a7m|member`; everything else falls back to the archive source (validator only).
  * Viewer `TracedGameDataSource` decorates it (out of scope).
* Editor import path: `IIslandArchiveSession` = `ZipArchiveReader.ZipArchiveReadSession` / `FolderArchiveReadSession` (relative paths, `\` -> `/`, case-insensitive).
* Everything beyond exact lookup is per consumer, not central: `GamePathTable.GamePath/DataRelative/ArchiveAlternatives` (data/ vs shared/, base/), `EngineTextureName.Mip0`, `IslandSceneLoader.ResolvePath` (region + suffix scan), `AddMipChainResolved` (unique basename), `GameIsland` suffix search, `.prp`/`.brp`, `.fbx` -> `.rdm`, `LodSibling`, `UnderwaterConfig` `_0.dds`.

#### B.4 Nested containers
* `.a7m` bundles are RDA V2.2. Loaders read members as index paths `x.a7m|rd3d.data` / `|gamedata.data` (IslandSceneLoader.cs:56-57), relying on the index listing them. Generic nested opening uses `RdaArchive.FromBytes` in GameDocumentReader.ReadContainer, IslandContainers, FolderIslandSource, SessionXmlDecode (.a7t), IslandDump, NameCatalog, LoadCommand, IslandDataAudit. There is no generic nested mount in the VFS; the `|` separator is handled ad hoc.
* `.a7s` savegames: separate `SavegameContainer`.

#### B.5 Readers by format (these four libraries)
| format | reader | location |
|---|---|---|
| `.rda` | RdaDirectory, RdaArchive, RdaMemberReader, RdaStoredBytes, RdaKeyStream | Formats/Archive |
| file.db / file_h.db | GameFileDatabase | Formats/Archive |
| checksum.db / checksum_h.db | GameFileChecksum | Formats/Archive |
| `.zip` / decoded folder | ZipArchiveReader, FolderArchiveReadSession | Formats/Archive |
| FileDB binary (`.data`, `.a7minfo`, `.a7tinfo`, `.brp`, `.fxo`, page docs) | FileDbDocument, FileDbSchema(Library), FileDbXmlConverter, FileDbIslandCodec | Formats/FileDb |
| `.ctt` | HeightPageTerrain | Formats/FileDb |
| `.tmc` | MeshPage, MeshCluster, NuggetVertexCodec, MeshVertex | Core/Data |
| `.fxo` | FxoDocument, FxoEffect, FxoFamily, FxoFamily117, FxoIndex117, FxoCatalog; DxbcShader, DxilShader | Formats/Effects |
| `.fx` (identity only) | FxoIdentity | Formats/Effects |
| `.cfg`/`.prp`/`.brp` sniff | ObjectConfigFormat | Formats |
| `.a7s` | SavegameContainer | Formats/Savegame |
| `.dds` header | DdsHeader, DdsFormatTables | Dds |
| engine.ini | EngineIni | Core/Games |
| `.a7m` | IslandContainers, GameIsland | Sequence |
| `.a7minfo` | IslandCatalog | Sequence |
| `.a7me` | EditorLevel | Sequence |
| `.a7t` / `.a7te` / `.a7tinfo` | SessionXmlDecode, SessionAudit | Sequence |
| material set / terrain material XML | IslandSceneLoader (regex) | Sequence |
| ambient `<Water>` | AmbientWater | Sequence |
| underwater.xml | UnderwaterConfig | Sequence |
| prop_sets.xml | PropSetDocument | Sequence |
| assets.xml | IslandAssetIndex, GraphicsSettingsCatalog, LoadingSceneData, FeedbackActors | Sequence |
| feedback in `.cfg` | FeedbackDocument | Sequence |
| waterfall `.cfg` (+ `.rdp` names) | WaterfallEffect | Sequence |
| `.rdm` bounds | RdmBounds | Sequence |
| PHX UI | PhxReader (partial) | Sequence |
| any file (sniff) | GameDocumentReader, MaindataReader | Sequence |

No reader in these libraries for: `.rdm` geometry/skeleton, `.rdp` bodies, `.ifo`, `.psd`, PNG/JPEG pixels, DDS pixels, animations, `.wem`/`.bnk`, `.bik`, `.exr`, `.pfx`, `.sp`, `.bin` blobs, fonts (some exist in IslandEditor.Viewer, out of scope).

#### B.6 Asset inventory / registry
None unified. Nearest pieces: the `RdaFileSystem` entry list (path, archive, offset, size), `IslandContainers.Find` (cached island bundles by content), `IslandCatalog` (`.a7minfo`), `IslandAssetIndex` (GUID -> config, partial), `NameCatalog` (tag vocabulary), `IslandFileAudit`/`IslandReferenceAudit` (reports). Each consumer rescans `source.Paths` with its own filter.

#### B.7 DLC
* With file.db (the normal case for both games) archives and entries come from the game's own `ArchiveFiles`/`FileMap`, so new DLC archives and files appear with no code change, as long as each `ArchiveFiles` name resolves by bare file name in the folder holding file.db (SL-5).
* No-index fallback: only archives matching the profile regex; 117's enumerated families would skip a new family name (SL-3).
* Regions: `RegionOf` handles any `data/<region>/{graphics,config,shaders,sessions}` (dlc01, eoy21...), but the folder list is typed.
* Not picked up: loading screen and graphics menu ignore `/dlc` and `/scenario` `assets.xml` (SL-1); HC-15..HC-20 point at the 1800 base layout. `GameLoader.ReadAssetConfigs` reads every `assets.xml`. `IslandCatalog.GroupOf` groups new packs automatically.
