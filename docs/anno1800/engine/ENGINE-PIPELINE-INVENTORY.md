# Engine pipeline inventory — what the game has, what we have

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Evidence base, all shipped or measured (no inference):

- the engine's render-target names: every `RTT_*` identifier in the 156 extracted
  `.fx`/`.fxh` sources (`%TEMP%\opencode\shaders-src\data\shaders`) — **26 stages**;
- the engine's pass list: every `technique` declaration in the same corpus — **363 passes**;
- the decompiled reference renderer: `C:\Users\vadim\Desktop\IslandEditor-Decompiled\IslandEditor.Render`
  (141 files, 13.6 MB, builds and runs);
- our viewer: `src\IslandEditor.Viewer`, whose own `RenderOmission` output is the authority on what it
  does *not* do.

## 1. The two codebases are different applications

| our project (`IslandEditor-Old`) | the decompiled export |
|---|---|
| `Core`, `Formats`, `Dds`, `Sequence`, **`Viewer`** | **`App`**, `Core`, `Editing`, `Formats`, **`Pipeline`**, **`Render`**, `Scene` |

`App.cs:136` constructs `new GameRenderer(quality)` — the WPF editor is driven by `IslandEditor.Render`.
Our `IslandEditor.Viewer` is a separate, deliberately reduced standalone viewer. **This, and nothing
else, is why the decompiled build looks like the game and ours does not.**

## 2. Engine render-target stages (26) and coverage

`DEC` = decompiled renderer, `VIEW` = our viewer. `VIEW` entries are keyword hits only; where the
viewer's own log contradicts a hit, the log wins (marked `no*`).

| stage | DEC | VIEW | note |
|---|---|---|---|
| `RTT_BACKBUFFER` | yes | yes | swapchain |
| `RTT_DEFAULT` | yes | yes | main colour |
| `RTT_DEFAULT_DEPTH_COPY` | **n/a** | **n/a** | DX11 workaround: `copy.fx:117-129` `DepthCopy`. DX12 reads depth as SRV directly — `GameFrameTargets.cs:188` `Depth -> DepthRead \| PixelShaderResource`. Porting it would be redundant. |
| `RTT_DEFAULT_WITHOUT_DEPTH` | **n/a** | **n/a** | only `light.fx:1229-1241` `SunLensFlare`; a depth-write flag, not a pipeline stage |
| `RTT_EQUIRECTANGULAR_COLOR` | no | no | equirectangular capture. In the editor this is the **authoring** path that produces the shipped panoramas; runtime only *loads* them, so it is not a runtime gap. |
| `RTT_FOAM_PARTICLES` | yes | **no** | foam/spray |
| `RTT_GI_SAMPLE` | yes | partial | viewer has no AO/GI pass |
| `RTT_NORMALS` | yes | partial | viewer writes no normal target |
| `RTT_OVERDRAW` | no | yes* | viewer's is a keyword hit, not a pass |
| `RTT_PHYSICAL_WAVES_COLOR_1` | yes | no* | viewer water is a flat quad |
| `RTT_POST_INTERMEDIATE` | yes | yes | post tail |
| `RTT_PROP_DENSITY_MAP` / `_BLURRED` | yes | no* | prop density/fade |
| `RTT_PROP_VISIBILITY_MAP_BLURRED` | yes | no* | prop visibility fade |
| `RTT_REFLECTION` | yes | no* | |
| `RTT_SCATTERING_VOLUMES` / `_DEPTH` | yes | partial | viewer applies scattering in-shader, no volume pass |
| `RTT_SHADOW` | yes | partial | one 2048² partition, depth-only terrain + props casters (`ShadowPass.cs`); no cascades |
| `RTT_SKY_CUBEMAP` | yes | **no** | `GameSceneResources.EnsureNamedCubemapExtracted` |
| `RTT_SSR` / `_BLUR` | yes | **no** | |
| `RTT_TERRAIN_BAKE` | yes | partial | per-pixel material composite (`MaterialIDs2`/`MaterialAlphas2` + the shipped diffuse/normal/spec arrays); there is no albedo atlas and no bake target |
| `RTT_TERRAIN_GRIT_BAKE` | yes | partial | grit composite sampled per pixel from the set's `GritDiffuseTexture` + `GritMap2`; no bake target |
| `RTT_UNDERWATER_BUILDER` | yes | **no** | `underwater_builder.fx`, 7 passes |
| `RTT_WATER_PARTICLES` | **no** | **no** | genuinely absent from both |
| `RTT_WATER_REFLECTION` | **no** | **no** | genuinely absent from both; planar reflection |

Genuinely absent from **both** codebases: `RTT_WATER_PARTICLES`, `RTT_WATER_REFLECTION` (and the
equirect capture, which is authoring-only).

## 3. The largest pass families in the engine (363 techniques)

```
25  ghost.fx              afterimage/ghost family — the single largest
12  water_ocean.fx        ocean: waves, foam, reflection
11  terrain_compress.fx   page compaction, normal page, BC5 compress
10  terrain_baking.fx
10  environment.fx        environment capture + filtering (authoring side of the IBL)
 9  terrain.fxh
 8  decal_terrain.fx      8 decal_pbr.fx      8 borderline.fx
 7  underwater_builder.fx 7 model_impostor.fx  7 posteffect_vignette.fx
 7  street.fx             7 misc.fx           7 model_frame_cycle.fx
```

Reflections are **per-family passes**, not one global effect: `model_water.fx`,
`model_planet_water.fx` and `model_impostor.fx` each declare
`Default / Reflection / ScreenSpaceReflect / SSRDepth / …`.

## 4. What the decompiled renderer implements that our viewer does not

Verified by file:line in `IslandEditor.Render`:

- cascaded shadow maps — `Dx12CascadedShadowMap.cs`, `Dx12RenderContext.cs:32-104`
  (`ShadowCascades.MaxCascades`, cited to `functions_shadow.fxh:9`); the viewer has one partition,
  not four;
- ocean with `<ViewDepth>/<LightDepth>/<Absorption>` — `WaterPass.cs:393,483,1231-1234`; the viewer
  reads `WaterColorDeep`/`WaterColorShallow`/`ViewDepth`, not `<Absorption>`;
- FFT waves — `Render.Shaders.Compute.WaterFFT.hlsl` (19 KB);
- TAA (32 references), SSR, prop density/visibility maps (the viewer applies scattering in-shader);
- depth-as-SRV for refraction/soft effects — `GameFrameTargets.cs:188-195`.

## 5. Conclusion and economic path

Nothing above is missing from the engine or from our codebase's *knowledge*; it is missing from **one
of our two renderers**. Rebuilding it in `IslandEditor.Viewer` is the expensive path already taken for
a week. The cheap path is to treat `IslandEditor.Render` + `IslandEditor.App` as the editor and retire
the duplicate viewer — the decompiled copy builds and runs today
(`third_party` reconstructed, shader-precompile target disabled, MVVM generator left off).

Merging `Render/Pipeline/Scene/Editing` into `IslandEditor-Old` is **not** free, and now it is measured:
those 640 files import **44** distinct `IslandEditor.*` namespaces; our tree declares **18**, so **32 are
absent** — including `IslandEditor.Core.Projects`, `IslandEditor.Core.Rendering.Game`,
`IslandEditor.Formats.Discovery/Graphics/Readers/Writers` and
`IslandEditor.Games.Anno1800.Rendering`. Our `Core`/`Formats` are an older, reduced generation, so the
merge is a port, not a copy.

Recommended path, in order:

1. **Adopt the decompiled tree as the product** (`IslandEditor-Decompiled`, which builds and runs), and
   stop growing `IslandEditor.Viewer`. It already has shadows, IBL from the shipped cubes, ocean with
   FFT waves, sky cubemaps, TAA, SSR and scattering volumes.
2. Port anything unique to `IslandEditor-Old` *into* that tree, not the reverse — its `Core`/`Formats`
   are the newer generation, so moving forward is cheaper than back-filling 32 namespaces.
3. Only then take the two stages absent from **both**: `RTT_WATER_REFLECTION` (planar reflection) and
   `RTT_WATER_PARTICLES` (foam/spray), plus the per-family `Reflection` passes declared in
   `model_water.fx` / `model_planet_water.fx` / `model_impostor.fx`.

## 6. Water reflection — the one system genuinely absent, and how the engine does it

`water_ocean.fx` composes reflection from **three** sources, in this order:

| source | shipped lines | input |
|---|---|---|
| sky cube (scattering) | `:365-366` `SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, …)` | the 64² sky cubemap (`RTT_SKY_CUBEMAP`) |
| sky box + clouds | `:369-400` `ComputeSkyBoxColor` / `ApplyCloudIllumination` | `<SkyBoxPath>`, `<CloudParams>` |
| planar reflection map + depth | `:403-407` `ENABLE_REFLECTION_MAP`, `cReflectionDepthMap`, `PositionReflectTS = MUL(posWS.x, -y, z, 1, cMtxViewProjTex)` (`:202`) | `RTT_REFLECTION` + `RTT_WATER_REFLECTION` |

The decompiled renderer states this gap itself: `WaterPass.cs:1209`
`new RenderOmission("water", RenderOmissionKind.NotPortedYet, "reflection map / screen-space reflections / …")`.

Cheapest real gain: **none of the three is cheap, and two are already in.** Measured in
`IslandEditor.Render\Render.Shaders.Game.Water.hlsl`:

- the **sky cube + cloud** terms are implemented for the 1800 ocean — `SampleSkyReflection` (`:343`),
  used in `PSOcean` at `:925`, with `ApplyCloudIllumination` `:936-937` and Fresnel `:918-919`, i.e.
  the whole `water_ocean.fx:338-401` block;
- **refraction** is implemented (`:957`, `SamplePhysicalRefraction` `:613-616`);
- the part still missing is exactly the `#ifdef ENABLE_REFLECTION_MAP` block
  (`water_ocean.fx:403-412`): the planar reflection map sampled through `PositionReflectTS` with a
  depth compare.

So the remaining work is one of two things, both real features rather than a term:

| option | cost | needs |
|---|---|---|
| **screen-space reflection** in the shader, from the buffers this pass already binds (`cColorBufferCopy` `t1 space3`, `cDepthBufferCopy` `t2 space3`, `ScreenToWorld` `:395`, `cMtxViewProj`) | ~40 lines of HLSL, no new pass | visual verification with a loaded island |
| **planar reflection pass** (`RTT_REFLECTION` + `RTT_WATER_REFLECTION`, mirrored camera, clip at the water plane) | new frame-graph pass + shader sample | same, plus a frame-graph insertion point |

`WaterPass.cs:1209` already declares this gap as `NotPortedYet`, so the renderer agrees with the engine
here; nothing is hidden.




## 7. Can we run the engine's real shaders instead of porting them? (tested)

Test: feed the shipped fx/terrain.fx to DXC 10.0.26100 (ps_6_0, -E psTerrain) after mechanical pre-processing (%TEMP%\opencode\shader-compile-test).

Result: every blocker is mechanical and enumerable - each fix moved the compile past a whole class:

| blocker | count | fix that worked |
|---|---|---|
| technique / pass / renderstateblock / sampler_state blocks (FX9) | 89 files | strip |
| global_table, shared_context, root_descriptor12 annotations | 4 kinds | -D...= (empty) |
| DEFINESAMPLER -> samplerstateblock + inline state | 1 macro + 1 direct use | shim to SamplerState |
| comparison sampler cLinearClampCmpSampler | 1 | SamplerComparisonState |
| AA_SAMPLES | 1 | -DAA_SAMPLES=1 |
| forward refs (GetShadow used :191 / defined :196; SampleCascadedShadowmap used :208 / defined :328) | 4 | emit prototypes |
| material blocks (FX9) | 24 files | regex corrupts the source (10 extraneous braces, 63 false undeclared identifiers) |

Conclusions, as measured:

1. Nothing in the way is a secret: FX9 constructs, engine annotations, and the per-effect define table the engine injects (not shipped).
2. A brace-aware preprocessor is required - material/technique nest braces, and regex stripping silently eats surrounding code. Small tool, but a tool.
3. Until that exists, hand-porting shipped functions into DXC-compilable HLSL (what IslandEditor.Render does, with file:line provenance per term) is the forced approach, not a shortcut.

Preprocessor job list, in order: strip FX9 blocks by brace matching -> map DEFINESAMPLER/state blocks to SamplerState/SamplerComparisonState -> blank the engine annotations -> emit forward declarations per file -> inject the per-effect defines.


### 7.1 Tool and measured result (2026-11-05)

tools/shaderprep/preprocess.py  - the source transform (brace-matched FX9 stripping, sampler mapping, semantic
                                 normalisation, forward declarations, engine-annotation preamble)
tools/shaderprep/compile_all.py - driver: parses every technique/pass entry point from the ORIGINAL source, compiles
                                 each with DXC, reports pass/fail per entry point
tools/shaderprep/effects.json   - 84 effect files, 700 pass declarations, 411 unique (file, stage, entry) triples

Measured: **70 / 411 entry points compile** (was 1 / 411 before semantic normalisation, 0 before the tool).

| stage | pass/total |
|---|---|
| ps_6_0 | 39/177 |
| vs_6_0 | 28/136 |
| cs_6_0 | 3/68 |
| gs_6_0 | 0/25 |
| hs_6_0 | 0/2  |
| ds_6_0 | 0/3  |

Transforms that each removed a whole error class, in the order applied:

| transform | class it removed |
|---|---|
| brace-matched strip of technique/pass/renderstateblock/sampler_state/material/string | FX9 blocks (89 files) |
| preamble #define for global_table / shared_context / root_descriptor12 | engine annotations |
| DEFINESAMPLER -> SamplerState / SamplerComparisonState | samplerstateblock |
| #define uniform | FX9 keyword in parameter lists (80 entries) |
| TEXCOORD(n) -> TEXCOORDn, SV_Target(n) -> SV_Targetn, SV_Depth(0) -> SV_Depth | indexed semantics (80 entries) |
| forward declarations, inserted after the file's structs, raw (not flattened) | use-before-definition |

Remaining, measured, in order of count:

| class | count | reading |
|---|---|---|
| use of undeclared identifier | 221 | effect-specific include/define sets: the engine injects which headers each effect sees; the corpus is the union |
| unknown type name | 106 | same cause, types from headers the effect does not include |
| semantic must be defined for all parameters | 5 | entry points whose unused parameters carry no semantic |
| non-scalar ternary condition | 5 | HLSL language-version strictness, not a transform issue |

Next step is therefore not a new transform but a per-effect **include closure**: derive each effect's header set from
what it actually references, rather than compiling every .fx against all 156 files.


### 7.2 Correction (measured): the §7.1 hypothesis was wrong, and the define table is recoverable

A closure analysis (tools/shaderprep/closure.py, 431 include lines, 0 unresolved) falsified the claim in §7.1 that 'the corpus is the union, so each .fx sees headers it never saw':

- DXC resolves only what an .fx includes; closures measure **1-32 of 67 headers, median 7**;
- **286 of 341** failing entries name a symbol ABSENT from their own closure, and **261** name one that no shipped header defines at all;
- effects see too little, not too much. Closure size does not predict success (largest closure fails 6/6; passing effects median closure 5).

Structural shortfalls, measured:

| fact | consequence |
|---|---|
| intrinsics_dx.fxh is included by **0 of 431** include lines, yet 14 .fx + 3 headers call MatrixFromRowVectors / equal / ScaleMatrix | the engine injects it; no include edge can supply it |
| constants_terrain.fxh is reached by **0 of 84** effects, while 38 include functions_terrain.fxh which uses its constants at :567/:581 | same |
| 84 macros are used by shipped code and defined in **none** of the 156 files | the engine's per-effect define table |

Where the define table lives (docs/anno1800/engine/SHADER-DEFINE-TABLE.md, with addresses): it is **code in Anno1800.exe**, one function per effect group, e.g. environment.fx -> FUN_141d8a4d0 with SNOW_CELL_SIZE = 10.0 emitted at 0x141d8a542 from literal 0x1451fdeb8, DEBRIS_CELL_SIZE = 4.0 at 0x141d8a643, NUM_FOG_CONSTANTS = 512 at 0x141d8a6cf. NUM_BONES_PER_VERTEX is computed, not constant: min(byte[obj+0x68], 16) formatted in FUN_141ca86b0.

Better: **the resolved table ships per variant** inside the compiled effects - 56,832 .fxo (8.57 GiB) in maindata/data1.rda, each with a GlobalDefines block. tools/shaderprep/fxo_defines.py parses it; on a real file: AA_SAMPLES = 1, SHADER_AA_SAMPLES = 1, SHADER_LEAN = 1, and flag-style entries (DIRECTX11, HDR_ENABLED, **USE_COMPLEX_LIGHTING**) present with an empty value, i.e. defined.

That last line matters for §2 and for the EnvIrradiance question: at least one shipped variant DEFINES USE_COMPLEX_LIGHTING, so the engine's non-complex constant float3(0.30,0.37,0.40) is not necessarily what the game runs. The terrain variant has not been located yet: all 56,832 .fxo share one filename hash, so variants must be identified by content, not by name.

Also from that report: ESM_EXPONENT and cExponentialShadowMap exist nowhere (not in 430 MB of exe, not in 98 sampled .fxo) and are used only at environment.fx:1337-1338 - that code path is never compiled by the engine and must be excluded, not valued.

