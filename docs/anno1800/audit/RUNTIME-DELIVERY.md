# Runtime data-to-rendering audit — master index

Game: both        Topic: audit
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -
> **Snapshot warning (2026-11-29):** the headline table in §0 is the 2026-11-12 measurement. Several
> rows have since been delivered (shipped FFT chain, `prop_generate`, `LowPolyData` cluster geometry,
> the compiled terrain/decal/model paths). Read
> `docs/evidence/ANNO1800-BNDB-COVERAGE-2026-11-29.md` §3–§4 for the current gap list before quoting
> this table.
**Method: End-to-End Native Data-to-Rendering Pipeline Tracing.**

A resource being in an archive, extracted, or even parsed is not evidence that it renders.
Every resource is traced through all nine stages, and the trace stops only at the stage where it
**dies**:

```
Game Files -> Native Reader -> Decoder -> Runtime Construction -> GPU Upload
           -> Resource Binding -> Shader -> Render Pass -> Final Output
```

The ten cause codes used below (1-8 are work items, 9 must be generated, 10 is `NOT FOUND`):

| # | cause |
|---|---|
| 1 | reader never reads the resource |
| 2 | reader reads only part of it |
| 3 | decoder does not understand the native format |
| 4 | resource references are not resolved |
| 5 | runtime objects are never constructed |
| 6 | GPU resources are never created or uploaded |
| 7 | uploaded but never bound |
| 8 | the rendering pass does not implement the feature |
| 9 | the engine generates it rather than storing it |
| 10 | it genuinely is not in the installation |

Classes **A-D** used in the area reports map onto these: A≈1, B≈2/3, C≈5/6/7, D≈9/10.

---

## 0. One renderer per game — renderers are not shared

Anno 1800 and Anno 117 are **different renderers**, not the same renderer with different data. Nothing in
this viewer may be applied to both:

| | Anno 1800 | Anno 117 |
|---|---|---|
| renderer | **forward**: `psTerrain` samples the baked arrays directly, `terrain.fx` / `terrain_arctic.fx` / `terrain_africa.fx`, effect table `0x1451f56f0` | **deferred**: `psTerrainDeferred` writes a G-buffer (`gbuffer.fxh`), separate `ocean_simulation.fx`, `ZEnable = TRUE` water |
| terrain vertex | 16-byte `.tmc` nugget (pos u16, normal, tangent, uv packed) | `NodesPerMeshCluster 32`, `MaxMeshLevel 12`, `MaterialMapWidth = GridWidth/4` (4x finer), `PageSize 512`, `UnitScale 0.03125` |
| terrain blocks | `TintsMap`, `SlushMap`, `TintMapWidth/Height`, `AllNormalMapLevels/BaseTextureData` | `CoarseDisplacementMap`, `MaxMeshLevel`, `NumMaterialCoverageLevels`, `Fog` (8,192 B) |
| shader variants | `ShaderType` per material set (`arctic_01` = 1, `colony02_01` = 2) | its own effect family; 1800's `ShaderType` meaning does not exist |
| profile in this build | `GameProfiles.Anno1800`, `GameRendererKind.Forward1800` | **none**: `GameId` has one member, `GameProfiles.All` one entry; `GameRendererKind.Deferred117` exists but is unused |

**The rule, as code:** `Program.RunSession` refuses to draw when the profile's renderer is not
`Forward1800` (`game.renderer` NOT FOUND, exit 4). Every surface path in this build — `Terrain.hlsl`,
`Prop.hlsl`, `Post.hlsl`, `WaterPass`, the shipped-effect draws, the terrain variant selector
(`Terrain/TerrainVariant.cs`, which reads the material set's `<ShaderType>`) — is **Anno 1800 only**.
A 117 island must be drawn by a 117 renderer (deferred G-buffer + its own water), from its own profile,
and no 1800 finding, address, struct offset or shader line transfers to it.

**What this means for today's changes:** the selected-surface-model work (temperate / `ENABLE_ARCTIC_SHADING`
gloss / the printed Africa gap), the parallax omission, the per-material texel-density report and the bounded
shutdown are all **1800-only**. They read 1800 documents (`material_sets/*.xml`, `functions_terrain.fxh`,
`terrain.fxh`) and have no 117 counterpart until a 117 profile exists.

### Gate status after these changes (2026-11-11)

| gate | command | result |
|---|---|---|
| 1. reader audit, whole population | `SequenceCore --island-audit "<game>" %TEMP%\opencode\terr\island-audit-gate1.csv` | **301/301 islands read, 300 PASS, 1 FINDING** — the only non-PASS is `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` (its own report: fields absent, substituted with 0). 0 unexplained failures. |
| 3. render smoke | paused at 49/301 when the terrain/water work started locking the exe; resumes after the FFT dispatch lands | in progress |
| 4. size classes | covered by the render smoke rows (`worldX` per island in the same CSV) | in progress |

Per-area detail lives in the sub-audits:

| area | document |
|---|---|
| water | `DELIVERY-WATER-2026-11-10.md` |
| terrain | `DELIVERY-TERRAIN-2026-11-10.md` |
| props / vegetation / animation | `DELIVERY-PROPS-2026-11-10.md` |
| lighting / shadows / reflections / post | `DELIVERY-LIGHTING-2026-11-10.md` |
| per-reader field coverage | `READER-RDM/CTT/PRP/DDS/BUNDLE/UNREAD-2026-11-10.md` |

Both games are audited separately. Anno 1800 is forward-shaded; **Anno 117 is deferred**
(`psTerrainDeferred`, `gbuffer.fxh`) with `ZEnable = TRUE` water patches and a separate
`ocean_simulation.fx`, so a 1800 finding is not a 117 finding (`docs/shaders/SHADER-CORPUS.md` §2).

## 0. The headline, measured

| | 1800 engine expects | viewer delivers |
|---|---:|---:|
| water textures sampled by `water_ocean.fx` | 20 | **3** (`cWaterInfoMap`, scene depth, reflection colour) |
| water compute techniques in `water_ocean.fx` | 11 | **0** |
| `rd3d.data` header payload read | 100 % | ~67 % (**~484 MB unread**, no omission printed) |
| clustered lights reaching terrain/plants | all | **0** (cluster buffer empty) |
| LSAO volume | sampled | **built, never sampled** |
| prop sets (scatter) | consumed | **loaded into boot data, never consumed** |
| `.bfg` low-poly geometry | consumed | **not read at all** (5,133 files, 92 % of the family's bytes) |
| `.brp` probe channels | occlusion + irradiance RGB | **occlusion only** |
| `.rdp` particles | drawn by `particle.fx` | **decoded spec exists, no pass** |

## 1. Class A — exists in the files, never read

| resource | file / block | size | consumer it feeds | change |
|---|---|---:|---|---|
| `.bfg` `Config/LowPolyData` (vertices, indices, BoxMin/Max, flags, material, UTF-16 texture names) | `data/graphics/.../*.bfg` | 5,133 files, 92 % of 317 MB | **fused / distant props** (`_fusedprop` clusters) | add a `.bfg` reader; stride 20, box test proven (`READER-UNREAD` §9) |
| `.brp` irradiance RGB per probe voxel | `*.brp` | 3,424 files | **GI probes** (we read occlusion only) | upload 4 volume textures per grid instead of 1 |
| `rd3d` `AllNormalMapLevels/BaseTextureData` | island `rd3d.data` | **149 MB** | engine's prebaked normal arrays | read, or print an omission |
| `rd3d` `TintMapLevels/BaseTextureData` | same | **149 MB** | prebaked tint arrays | same |
| `rd3d` `TintsMap` | same | **149 MB** | tint source data | same |
| `rd3d` `SlushMap` | same | **37 MB** | slush (engine never calls `BlendTerrainSlush`) | classify as not-render, with a printed reason |
| `.rdp` particle documents | `effects/particles/*.rdp` | 307 files, 54.7 MB | waterfalls, smoke, dust | decoded layout is proven, reader + pass missing |

## 2. Class B — read, not completely decoded

| resource | reader | missing | effect |
|---|---|---|---|
| `.rdm` skin weights / bone indices / VAT | `Props/RdmMesh.cs` | payloads skipped | characters in bind pose, no vertex animation |
| `.rdm` packed normals | `RdmMesh.cs` | divisor 255 inferred, not proven | normal direction on every prop |
| `.ctt` mesh pages | `MeshPageReader` | `Meshes.width/height`, `UsedMaterialBits` | diagnostics and material selection |
| `.prp` material keys | `PropDescriptor.cs` | `DIFFUSE_ENABLED`, `cGlossinessFactor`, `cAlignToTerrainNormal`, `PARALLAX_MAPPING_ENABLED`, `SELF_SHADOWING_ENABLED`, `WIND_RIPPLES_ENABLED`, `NIGHT_GLOW_ENABLED`, `PROP_TINT_*` | those features cannot be enabled by data |
| DDS | `DdsTexture` / `GpuTextureDecode` / `RawDds` | BC6H refused; arrays/volumes single-slice; sRGB decided twice | lightmaps, damage arrays, 3D noise |
| `WaterFlow` | `IslandWater.cs` | parsed, 4 channels understood | flow/foam direction |

## 3. Class C — decoded, never uploaded / bound / consumed

| resource | decoded at | last stage reached | consumer that never runs |
|---|---|---|---|
| `WaterFlow` grid | `IslandWater.cs` | audits only | foam flow direction |
| `foam01_0.dds` | declared in `GameEngineTextureSet` | **never loaded** | `cWaterFoamMap` |
| `caustics.dds` | same | never loaded | `CalculateWaterCausticIntensity` |
| `perlin_noise.dds`, `noise_3d.dds` | same | never loaded | water/foam animation noise |
| `<Water>` wave params | `AmbientSettings.cs` | parsed | `WaveSize/Amplitude/Choppiness/Seed` unused |
| `prop_sets.xml` | `GameBootData.PropSets` | loaded into memory | **vegetation scatter** (flowers, ground cover) |
| LSAO volume | `OcclusionVolume.cs` | uploaded to a texture | **never sampled** (prop root signature at 64/64) |
| `.brp` occlusion channel | `OcclusionProbeVolume.cs` | uploaded | sampled only by nothing today |
| sky pass | `SkyPass.cs` | renders to the swapchain | **never captured** for water reflection |
| planar reflection | `ReflectionPass.cs` | terrain only | props/models/cloth/particles never reflected |

## 4. Class D — not in any file

| resource | why it cannot be read |
|---|---|
| FFT wave heights / gradients / displacement (7 textures, 11 techniques) — **delivered 2026-11-12** | `water_ocean.fx` computes them per frame from the wave spectrum; `Rendering/ShippedOceanFftChain` now runs the shipped bytecode end to end (29 dispatches, `docs/anno1800/water/ANNO1800-WATER.md` §8) and binds the three outputs at the water pass. Only `cWaveHeightsFFT` (no consumer in the shipped surface) stays unbuilt. |
| reflection colour/depth targets, sky capture, prop-visibility mask | rendered each frame |
| shadow cascades, `csReduceLightBounds` | rendered each frame |
| terrain bake slices, normal-page kernel output | baked by the engine at load |
| SSAO, eye adaptation, bloom mips | post passes |
| 100 tint pages on `moderate_l_01`, 384 height cells | **not shipped** — `NOT FOUND` is correct |
| `<CloudBoxDensePath>` | empty in all 82 ambient documents |
| `flowers_earth/maps/flower_earth_diff.psd` | referenced, absent |

## 5. Order of work

The rule: **fix delivery before appearance**, and never improve a shader whose input never arrives.

1. **Water delivery** — bind the four shipped textures, upload `WaterFlow`, use the wave params.
   Every input is already in memory or on disk; no compute pipeline needed.
2. **Prop-set scatter** — the bytes are loaded; the consumer is missing. This is the densest vegetation.
3. **`.bfg` low-poly + fused clusters** — real geometry we never read.
4. **LSAO sampling + cluster lights** — both blocked on descriptor budget, both have their data.
5. **`.rdp` particles** — the spec is written; needs a pass.
6. **`.rdm` skin/VAT** — the last animation gap.
7. **Class D** — implement where the shipped shader defines it (FFT chain is in the corpus), accept
   `NOT FOUND` where the data is genuinely absent.

## 6. Rules this audit follows

- a resource is only "delivered" when a pass binds it and a shader reads it, proven by a frame diff;
- no invented values, no fabricated metadata, no hardcoded resource lists, no arbitrary caps;
- class D is never labelled "missing data" when it is a runtime-generated target;
- every claim cites `file:line`, and engine behaviour cites `address` or the shipped shader line.

## 7. 2026-11-11 — material-set path cross-referenced against all 20 shipped sets

Full field-by-field comparison: `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`.
Sample: **20 material sets / 527 materials**, extracted from `maindata` and parsed without the
viewer, plus 9/9 run-log values and 18 shipped-shader formulas checked line by line.

Result: the **reader layer has no deviations** — every field the viewer reads yields the value the
document carries, and the loader's `FileName`-based terrain/object split equals the shipped
per-material `<Type>` on all 527 materials (0 mismatches).

Deviations found, in the coverage maths only:

| where | shipped | viewer | class |
|---|---|---|---|
| grit flatness gate | `functions_terrain.fxh:467` uses `normalWS.y` = the **perturbed** normal (`terrain.fxh:1228` → `:1264`) | `Terrain.hlsl:783` uses the unperturbed `geometryNormal.y` | consumed, but with the wrong input |
| cliff dual-planar weights | `terrain.fxh:1133-1135` divides by the **sum** (convex) | `Terrain.hlsl:751-756` divides by the **L2 length** | consumed, but with the wrong norm |

Both are source-level findings; neither is yet proven by a frame diff, so no pixel count is claimed.

Unconsumed shipped data confirmed, not new work items yet: `Slush*` (8/20 sets declare a texture,
`rd3d.data` ships `SlushMap`), `SubSurface*` (3/20), `VegetateDiffuseTexture` (3/20 — bound only in
the opt-in shipped-effect path).

## 8. 2026-11-11 — DX12 was not running at all: the pipeline failed to compile, every frame came from the software rasterizer

Found while investigating "the whole app renders at lower quality and the quality settings do
nothing". Both symptoms have one cause: **the DX12 pipeline never initialised**, so every frame
was drawn by `SoftwareRasterizer` and every DX12-only setting was inert.

Evidence, from the run log of a normal headless invocation:

```
DX12 UNAVAILABLE  hresult=0x80131509  DX12 init stage 'pipeline' failed: pipeline step 'shaders'
  failed: DXC Vertex/VSMain: Terrain.hlsl:1186:85: error: use of undeclared identifier 'tangentWS'
                                Terrain.hlsl:1186:96: error: use of undeclared identifier 'bitangentWS'
software fallback: DX12 could not be created, so this frame came from the software rasterizer (exit 4; not a DX12 pass)
```

Two defects in `Shaders/Terrain.hlsl`, both introduced when the cliff normal moved onto the
vertex's shipped tangent frame — the parameter list of `ComposeTerrainMaterials` grew
`tangentWS`/`bitangentWS`, its `PSMain` caller was updated, and `PSBake` was not:

1. `PSBake` called `ComposeTerrainMaterials(..., tangentWS, bitangentWS)` with neither variable
   declared (hard error). Fixed by building the same frame there that `PSMain` builds, from
   `terrain.fxh:561-572`.
2. `int i` was declared in two `for` initialisers in the same function. HLSL hoists a `for`-init
   declaration to the enclosing scope, so the second is a redefinition, and this build treats DXC
   warnings as errors. Fixed by renaming the second one.

Measured consequence, same island, same camera, `--scene-time 100 --no-props`, 1280×720:

| renderer | result |
|---|---|
| software fallback (what every run produced) | 100 % of sampled pixels differ from the DX12 frame, mean abs difference **227.8 / 765** |
| DX12 after the fix | `exit 0`, `result ok`, frame carries real material albedo, cliff normals and grass |

Why it went unnoticed for a whole session: the fallback writes a valid PNG, exits 4, and prints
only a `NOTICE` line. A screenshot alone is not evidence — the run's `result` field and the exit
code are. `docs/audit/RENDER-GAPS-2026-11-10.md:129-132` already recorded this same trap once.

Any render gate or frame diff produced between the tangent-frame change and this fix describes the
**software** rasterizer, not DX12, and must be re-run.

Verified after the fix (one frame each, `exit 0`, no `DX12 UNAVAILABLE`), covering all three terrain
shader permutations plus props:

| island | material set → effect | props |
|---|---|---|
| `colony01_dggj_11` | `south_america_01.xml` → `terrain` | 7 instance(s) |
| `colony03_a01_01` | `arctic_01.xml` → `terrain_arctic` | 2,007 instance(s) |
| `colony02_d_01` | `colony02_01.xml` → `terrain_africa` | 129 instance(s) |
| `moderate_c_01` (WS 768) | `terra_01_st.xml` → `terrain` | — |

### 8.1 The Terrain Quality row does work, but most of it cannot be seen

The shipped row is `Low | Medium | High` (`data/config/export/main/asset/assets.xml`, menu
`GraphicSettings`, row 15), which is exactly what `TextureQuality.ParseTier` accepts, and the
panel's relaunch passes `--terrain <choice>`. Measured on `colony01_dggj_11`, 1280×720:

| tier | LOD bias | K | nodes selected | bake slices |
|---|---:|---:|---|---:|
| Low | 0 | 0.4267 | 46, levels {4:45, 5:1} | 44 |
| High | -0.3 | 0.3466 | 49, levels {3:1, 4:48} | 118 |

So the row is wired end to end. Its **visible** effect is small (0.1 % of pixels differ between
Low and High) because the default renderer composites the terrain surface **per pixel** from the
material textures and never reads the bake pool: two of the row's three fields
(`BakeBudgetBytes`, `BakesPerFrame`) size a pool that this path does not use, and only `LodBias`
changes the frame. Terrain *texture* sharpness is the **Texture Quality** row, which selects
`<stem>_<level>.dds`; that one is fully effective.


