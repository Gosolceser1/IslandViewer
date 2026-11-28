# Island shared-asset reference coverage

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Does the viewer resolve **every shared file an island's documents name**? This is the answer, per
document family, with the code path that resolves each field and the fields that no code path reads.

- Population: **301 shipped islands**, all audited, 0 failed.
- References followed: **206,274** (distinct paths per island), **205,972 resolved**, **302 unresolved** (0.15 %).
- Fields that carry a game path: **105 field/extension pairs**; **97,746 occurrences** of a path-valued field have no reader, against **251,554** that a followed kind does read. The two `.prp` fields `cModelNormalTex` and `cModelMetallicTex` (5,600 occurrences each) were reclassified as followed on 2026-11-07; the pre-reclassification totals were 108,946 / 240,354.
- Data: `docs/evidence/1800/audit/ISLAND-REFS-2026-11-07.csv` (per island, per kind),
  `docs/evidence/1800/audit/ISLAND-REFS-2026-11-07.unresolved.csv` (every unresolved path),
  `docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md` (the generated report with the full field census).
- Run:
  `dotnet src/IslandEditor.Sequence/bin/Debug/net10.0/SequenceCore.dll --island-refs "<game>" docs/evidence/1800/audit/ISLAND-REFS-2026-11-07.csv`
- Tool: `src/IslandEditor.Sequence/IslandReferenceAudit.cs` (`--island-refs`). It loads each island
  through `IslandSceneLoader` (the reader the viewer itself calls), follows every reference kind
  below with `IGameDataSource.TryFind`, and separately censuses every document field whose value
  looks like a game path.

Counts are **distinct declared paths per island**, not per instance: a `.prp` referenced by 300
placements on one island counts once. Instance counts are a separate population and are not the
unit of interest here.

---

## 1. The reference graph, per document

`resolver` is the shipped code that turns the field into a file. `failure` says what the viewer
prints when the file is not there — `NOT FOUND` lines are classified by `DebugLog`; the others are
not, which matters for the omission baseline.

### `rd3d.data` (the island bundle member)

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `Terrain/MaterialSetFileName` | material set `.xml` | `IslandSceneLoader.cs:516-528` (TryFind `:525`) | `NOT FOUND material set` (`TerrainMaterialColors.cs:212-216`) | yes |
| `PropGrid/FileNames/None` | `.prp` / `.brp` prop descriptor | `IslandSceneLoader.cs:213,326-336`; `PropModels.cs:81,879-901` | unresolved prop descriptor (`PropModels.cs:84,774-781`) | yes |
| *(implicit)* `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage*.png` | map/UI images | `IslandSceneLoader.cs:88-119` | printed inside the `mapimages` line (`IslandSceneLoader.cs:59`), **not classified** | yes (not sampled by the 3D frame) |
| `Terrain/MaterialIDs2`, `MaterialAlphas2`, `GritMap2`, `TintsMap`, `CoarseHeightMap`, `Levels/*/HasMeshArray` | rasters inside the document | `IslandSceneLoader.cs:172-182,644-673`; `TerrainGritMap.cs:185`; `PropTerrainHeight.cs:94` | per-field `NOT FOUND` | yes (no external file) |

### `gamedata.data`

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `GameSessionManager/SessionSettings/GlobalAmbientName` | ambient `.xml` | `IslandSceneLoader.cs:589-596`; `AmbientSettings.cs:114-127`; `Water.cs:63-68` | `NOT FOUND ambient` (`AmbientSettings.cs:125`) | yes |
| `GameSessionManager/SessionSettings/VegetationPropSetName` | `prop_sets.xml` entry | `IslandSceneLoader.cs:599-614` (TryFind `:604`) | **silent**: `PropSetsFile=null`, `Listed=false` | yes (the palette itself is not read — §5 gap 6) |
| `AreaObjectManager/*/objects/*/DynamicVariation/ConfigFilename` | `.cfg` / `.prp` | `IslandPlacementAssets.cs:93-98,812-816` | `Missing`/`Unresolved` (`IslandPlacementAssets.cs:130-141`) | yes |
| `AreaObjectManager/*/objects/*` → `guid` + `Variation` | `assets.xml` record → `.cfg`/`.prp` | `IslandAssetIndex.cs:128-208`; `IslandPlacementAssets.cs:69-121` | per-placement reason (`IslandPlacementAssets.cs:107-120`) | yes |

`assets.xml` nests `Asset` inside `Asset`: **8,088 nested `Asset` elements sit inside 1,601 of the
shipped 1800 document's 104,190 records** (`Asset/Values/ConstructionAI/UnlockReferenceAssets/Item/Asset`,
`Asset/Values/ThirdParty/DecoBuildings/Item/Asset`, …). **A nested `<Asset>` is a reference, never a
definition** — this replaces the earlier "any frame with a GUID" rule. Skipping it (contents included)
keeps the outer record's GUID, template and filename vector; indexing a nested record would invent a
false duplicate for the GUID it points at. A GUID with two *sibling* definitions is still reported
(`assets.xml has N Asset records for this GUID`), never picked silently. The reference preview tool has
the same trap (`PREVIEW-FORMATS.md:808`).

Measured effect on the population (`--island-refs`, 301 islands, pre-fix vs fixed): **15 islands, 45
rows, every one an increase, unresolved unchanged at 0**. On `colony03_a01_02` exactly one placement
appears — GUID **112659** (`kontor_main_arctic_01`, a nested-parent record) → `kontor_colony03_01.cfg`
with 39 meshes — and its config chain accounts for the +27 configs / +26 meshes / +23 textures.

### material set `.xml`

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `<Material>/<FileName>` | terrain material document | `IslandSceneLoader.cs:539,556-562` | only indirect: `NOT FOUND material N: no DiffuseFileName level 0` (`TerrainMaterialColors.cs:297`) | yes |
| `<Material>/<DiffuseFileName>`, `<HeightFileName>`, `<SpecFileName>`, `<NormalFileName>` | `<stem>_N.dds` chain | `IslandSceneLoader.cs:568-583`; `TerrainMaterialColors.cs:294-383` | diffuse only (`TerrainMaterialColors.cs:297`) | yes |
| `<Material>/<ObjectFileName>` | `.prp` / `.xml` | `TerrainMaterialColors.cs:764-801` (TryFind `:772`) | `RenderOmission` (resolved, deliberately not rendered) | read, **not rendered** |
| `GritDiffuseTexture`, `CliffDiffuseTexture`, `CliffNormalTexture` | `<stem>_0.dds` | `TerrainMaterialColors.cs:220-222,711-755,807-845` | `NOT FOUND <layer> texture` (`:723,:821`) | yes |
| `SlushDiffuseTexture`, `SlushNormalTexture`, `SlushHeightTexture`, `SubSurfaceTexture` | `<stem>_0.dds` | — | none | **no** |

### ambient `.xml`

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `<GlobalName>` | global ambient `.xml` | `AmbientSettings.cs:129-154` (TryFind `:137-145`, lower-case retry) | `NOT FOUND global ambient` (`:153`) | yes |
| `<LUTTexturePath>` | colour-grading PNG | `ColorGradingLut.cs:26-39` (TryFind `:35`) | error string, printed by `Program.cs:150` / `ShippedPost.cs:131-139` | yes |
| `<DiffuseCubePath0/1/2>`, `<SpecularCubePath0/1/2>` | prefiltered cubes | `Dx12Viewer.cs:7785-7817` (TryFind `:7797`) | `NOT FOUND <element>` (`:7800`) | yes |
| `<SkyBoxPath>`, `<CloudBoxDensePath>`, `<SkyBoxPathNight>` | sky cubes | `SkyPass.cs:493-569` (UploadCube `:933-957`) | `NOT FOUND <register>` (`:955`) | yes |

### `.prp` prop descriptor

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `<MeshFileName>` | `.rdm` | `PropModels.cs:109-114` | unresolved reference (`:111`) | yes |
| `<cModelDiffTex>` / `<cPropDiffuseTex>` | `<stem>_0.dds` | `PropModels.cs:152,930-957` | counted (`:155`), **not** a `NOT FOUND` line | yes |
| `<cPropTerrainDiffuseTex>` / `<cPropTerrainNormalTex>` | `<stem>_0.dds` | `PropModels.cs:173-174` | `terrainMaterialMissing` list (`:177`) | yes (Terrain props) |
| `<cModelNormalTex>` / `<cPropNormalTex>` | `<stem>_0.dds` | `PropModels.cs:205-213` (Terrain/Plant) and `:220-239` (the model branch for `NORMAL_ENABLED=1`, which binds `cModelNormalTex` only, never the Plant fallback) | counted: `SimplePBR cModelNormalTex: N resolved, M NOT FOUND` | yes |
| `<cModelMetallicTex>` | `<stem>_0.dds` | `PropModels.cs:240-262` (PropGrid) and `:549-569` (placement), gated by `METALLIC_TEX_ENABLED` | counted: `SimplePBR cModelMetallicTex: N resolved, M NOT FOUND` | yes |
### `.cfg` object config

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `MODEL/<FileName>` | `.rdm` | `PlacementGraphic.cs:140-159`; `PropModels.cs:429-467` | unresolved / named-file-not-shipped (`PropModels.cs:444-462,705-712`) | yes |
| `PROP/<FileName>`, `FILE/<FileName>` | `.prp` / `.cfg` | `PlacementGraphic.cs:164-195` | unresolved (`PropModels.cs:378-397`) | yes |
| `MATERIAL/<cModelDiffTex>`, `<cModelNormalTex>`, `<cModelMetallicTex>` | `<stem>_0.dds` | `PropModels.cs:152,229,252` (PropGrid) and `:519-520,559` (placement) | all three counted (diffuse, normal, metallic) | yes |
| `CLOTH/<FileName>` | cloth `.rdm` | — | `RenderOmission placement cloth` (`PlacementGraphic.cs:116-121`) | **no** (classified) |
| `Animations/<FileName>` | animation `.rdm` | — | named in `UndeclaredMeshPaths` (`ObjectConfig.cs:74-81`) | **no** (classified) |
| `Decals/*`, `Lights/*` | decal/light content | — | `RenderOmission placement non-drawable config` (`PlacementGraphic.cs:122-139`) | **no** (classified) |

### `.tmc` mesh page

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `Meshes/map/None/GroundObjects/None/FileName` | `.prp` (grass/decoration) | `Terrain.cs:239-300`; `Program.cs:270-304`; then the prop path | unresolved prop descriptor (`PropModels.cs:84`) | yes |

### engine documents (session-wide, not island-local)

| field | names | resolver | failure | followed |
|---|---|---|---|---|
| `profile.Paths.EngineSettingsFile` | quality/LOD document | `EngineQualitySettings.cs:215-222` | `NOT FOUND <path> (LOD distances)` (`:220`) | yes |
| `profile.Paths.CameraFile` | camera presets | `EngineCameraPreset.cs:58-63` | `NOT FOUND camera preset` (`Program.cs:233`) | yes |
| `profile.Paths.PropSetsFile` | `prop_sets.xml` | `IslandSceneLoader.cs:603-604` | **silent** | yes (file only) |
| `IslandRenderDependencies.BlueNoisePath` | `blue_noise_32_0.dds` | `ShippedPost.cs:153-179` | error string | yes |
| `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` | BRDF LUT | `Dx12Viewer.cs:7919-7930` | `NOT FOUND <path>` (`:7927`) | yes |
| `profile.Paths.EngineTextures.All` (water foam, noise ×2, noise 3D, underwater height map) | engine textures | — | none | **no** (§4) |
| `profile.Paths.PostEffectsFile` (`default.pfx`) | post chain | — (cited only) | none | **no** (§4) |

---

## 2. Counts per kind, and the failures

301 islands, 0 failed. `unresolved` is what the viewer's own resolver would not find.

| kind | references | resolved | unresolved |
|---|---:|---:|---:|
| `rd3d.materialset` | 203 | 203 | 0 |
| `rd3d.propfile` | 15,927 | 15,927 | 0 |
| `rd3d.mapimage` | 1,204 | 1,204 | 0 |
| `gamedata.ambientname` | 301 | 301 | 0 |
| `gamedata.vegetationset` | 240 | 240 | 0 |
| `gamedata.placementconfig` | 2 | 0 | **2** |
| `placement.config` | 20,072 | 20,072 | 0 |
| `placement.mesh` | 22,414 | 22,414 | 0 |
| `placement.texture` | 18,159 | 18,159 | 0 |
| `placement.missing` | 21 | 0 | **21** |
| `prop.mesh` | 12,646 | 12,646 | 0 |
| `prop.resource` | 65,795 | 65,516 | **279** |
| `materialset.terrainfile` | 8,284 | 8,284 | 0 |
| `materialset.texture` | 33,037 | 33,037 | 0 |
| `materialset.objectfile` | 1,950 | 1,950 | 0 |
| `materialset.layer` | 903 | 903 | 0 |
| `ambient.global` | 301 | 301 | 0 |
| `ambient.lut` | 177 | 177 | 0 |
| `ambient.cube` | 1,806 | 1,806 | 0 |
| `ambient.skycube` | 602 | 602 | 0 |
| `tmc.groundobject` | 725 | 725 | 0 |
| `engine.settings` / `camera` / `propsets` / `bluenoise` / `brdf` | 301 each | 301 each | 0 |

`ambient.lut` is 177 of 301 because 124 islands' ambient documents carry no `<LUTTexturePath>`;
the viewer prints `NOT FOUND LUTTexturePath` for those (`Program.cs:150`) and binds no LUT.

### The 302 unresolved references

From `docs/evidence/1800/audit/ISLAND-REFS-2026-11-07.unresolved.csv` (every distinct path):

- **279 `prop.resource`** — a `data/…` value inside a prop descriptor that the prop-resource walk
  (`IslandSceneLoader.cs:266-397`) cannot turn into a shipped file:
  `flowers_earth/maps/flower_earth_diff.psd` (255),
  `dummy_andy/anno7_stuff/palmtree.psd` (8), `prop_atlas_2k_diff.psd`/`.jpg` (9),
  `residence_colony02_01_diff.psd` (4), `colony_02_farm_fence_01_diff.psd` (3).
  **This list is printed by the render path** — `PropScene.Load` prints one `NF-PROP-RESOURCE` per
  missing path (`PropModels.cs:789-796`), deduped by path across islands
  (`PropModels.cs:34,791`), so `--dump-props` covers it and the 279 references reach the log and the
  omission baseline as a classified `NOT FOUND` code. See gap 3.
- **21 `placement.missing`** — 12 are `data/graphics/ui/placeholder/fishshoal *.cfg` (fish-school
  placements whose configs do not ship), 6 are the missing
  `fortress_square_01_02_lod0.rdm` named by `fortress_square_01_02.cfg`, and 3 are dev/test
  placeholders (`data/dev/graphics/placeholder/placeholder.cfg`, `test_data/…/Basket.cfg`,
  `test_data/…/cutout_sphere.cfg`). `IslandPlacementAssets.AbsenceMessages` classifies the dev/test
  ones as `NotDrawable` (`:700-705`); the viewer reports all of them as `named-file(s) not shipped`
  (`PropModels.cs:454,704-712`), not as unresolved references — consistent with the `--dump-props` gate
  showing 0 unresolved.
- **2 `gamedata.placementconfig`** — two placements name a `DynamicVariation/ConfigFilename` under
  `test_data/…`, which does not ship.

**So: every reference the viewer attempts either resolves or is already classified, including the
279 prop-resource misses, which now print as `NF-PROP-RESOURCE`.**

### What `--dump-props` actually covers

`--dump-props` (`Program.cs:152-160`) runs `IslandSceneLoader.Load` + `PropScene.Load` and prints
`PropScene`'s own `unresolved` list (`PropModels.cs:774-781`), the placement counters (`:704`) and
the `NF-PROP-RESOURCE` lines from `IslandScene.PropUnresolved` (`PropModels.cs:789-796`), so it
covers that list. It does **not** cover: material-set texture chains, ambient sky cubes / LUT /
global graph, `.tmc` `GroundObjects` (it never calls `AddGroundObjects`), or any engine document.
The `0 unresolved reference(s)` counter in the placement line is therefore a statement about the
placement chain only; prop-resource misses are counted separately on the same line
(`{scene.PropUnresolved.Count:N0} prop resource(s) NOT FOUND`) and printed after it.

---

## 3. Fields that name a file and no code path resolves

From the census (105 field/extension pairs; the full table is in the generated report). These are
shipped fields that carry a `data/…` path and are read by no viewer code path; the two `.prp`
texture fields reclassified as followed on 2026-11-07 are kept for their occurrence counts and are
marked in the table.

| family | field | ext | occurrences | why nothing reads it |
|---|---|---|---:|---|
| cfg | `Config/Models/Config/Animations/Config/FileName` | .rdm | 21,448 | animation clips: named in `UndeclaredMeshPaths`, never drawn |
| cfg | `Config/Models/Config/Materials/Config/cSeparateAOTex` | .png | 17,373 | shipped separate-AO input (`DISABLE_SEPARATE_AO_TEXTURE`); the ported model shader has no such input |
| prp | `Prop/Materials/Material/cPropNormalTex` | .psd/.png | 16,413 | resolved only for `Terrain`/`Plant` (their packing is not the model packing) |
| cfg | `Config/Models/Config/Materials/Config/cHeightMap` | .png | 7,701 | parallax height map (`model_materials.fxh:17`); no parallax path in the port |
| cfg | `Config/Models/Config/Materials/Config/cWindRippleTex` | .psd | 7,661 | wind ripples (`ENABLE_MODEL_WIND_RIPPLES`); no wind pass |
| prp | `Prop/Materials/Material/cModelNormalTex` | .psd/.png | 5,600 | **followed since 2026-11-07** for `NORMAL_ENABLED=1` in the model branch (counted; 31/31 on `moderate_3rdparty06_01`) |
| prp | `Prop/Materials/Material/cModelMetallicTex` | .psd/.png | 5,600 | **followed since 2026-11-07** in both paths, gated by `METALLIC_TEX_ENABLED` (counted; 31/31 on `moderate_3rdparty06_01`) |
| cfg | `Config/Decals/Config/*` (11 fields) | .psd/.png/.prp | 17,790 | decal configs are non-drawable terrain-surface effects |
| cfg | `Config/Clothes/Config/*` (5 fields) | .rdm/.psd | 3,247 | cloth: counted and reported, never drawn |
| prp | `Prop/Materials/Material/cSeparateAOTex` | .png/.psd | 2,121 | separate-AO input, not ported |
| cfg | `Config/Models/Config/Materials/Config/cNightGlowMap` | .psd | 815 | night glow (`DISABLE_NIGHT_GLOW`); no night-glow pass |
| prp + cfg | `cModelSpecOcclusionTex` | .png | 1,024 | **dead key** — no shipped shader reads it (`ENGINE-PROP-SHADING.md` §12); not a gap |
| prp + cfg | `cPropArcticSpecTex` / `cPropTerrainArcticSpecTex` | .psd/.png | 567 | arctic shading (`ARCTIC_SHADING_ENABLED`); not ported |
| prp | `Prop/Materials/Material/cPropTintTex` | .psd | 364 | Plant-effect prop tint; the viewer applies the island tint atlas |
| cfg | `Config/Models/Config/Materials/Config/cDyeMask` | .psd | 84 | dye mask; the viewer applies the placement colour only |
| materialset.xml | `SlushDiffuseTexture`/`SlushNormalTexture`/`SlushHeightTexture`/`SubSurfaceTexture` | .png/.psd | 336 | declared by 101 sets, no consumer |
| cfg | `Config/Lights/Config/LightTexture` | .psd | 1 | light cookie; lights are not drawn |

Two entries are **not** gaps and should not be "fixed": `cModelSpecOcclusionTex` is dead in the
engine, and the animation/cloth/decal/light families are classified omissions that the log already
names.

---

## 4. Unread shared families — needed or not

Counts are the whole index; "outside" is the part no island folder contains (the shared pool).

| family | files | outside | needed for the render? | why |
|---|---:|---:|---|---|
| `.dds` | 160,374 | 93,885 | **yes** | every material texture, sky cube, LUT input; read by the kinds above |
| `.wem` | 70,997 | 70,997 | **no** | Wwise audio bank. The viewer has no audio path; `RenderOmission audio` already prints (`IslandPlacementAssets.cs:552-557`) |
| `.fxo` | 56,832 | 56,832 | **no** | compiled shader container. The viewer runs its own HLSL ports of the shipped `.fx`/`.fxh`; `.fxo` is read only by the offline `ShaderAudit` (`GameEngineConstants.cs:24`) |
| `.rdm` | 23,790 | 23,790 | **yes** | the meshes the placement/prop chains draw |
| `.ifo` | 10,206 | 10,206 | **no** | `<Info>` document (BoundingBox / Position / Rotation) shipped beside an object; no island document names one and no viewer reader exists |
| `.cfg` | 7,927 | 7,927 | **yes** | object configs, the placement chain's entry point |
| `.bfg` | 7,885 | 7,885 | **no** | binary Config document; the model tree comes from the text `.cfg` sibling; the baked voxel GI it also carries has no consumer (`IslandFileAudit.cs:161`); no island document names one |
| `.brp` | 3,424 | 3,424 | **partly** | a FileDB prop descriptor. The viewer prefers the same-stem `.prp`; a `.brp`-only prop is reported as a `RenderOmission` (`PropModels.cs:88-98`) |
| `.prp` | 3,405 | 3,405 | **yes** | prop descriptors |
| `.fc` | 2,017 | 2,017 | **no** | `<DummyRoot><Groups>` XML shipped beside an ornamental building; no reader, no island reference |
| `.a7me` | 258 | 154 | **no** (for the render) | `<AnnoEditorLevel>`: FileVersion/Dimensions/grid. `EditorLevelFile` reads it for a dimension/grid consistency check only (`EditorLevel.cs:85-345`); the renderer never does |
| `.rdp` | 307 | 307 | **no** | particle/effect definition; the viewer has no particle pass |
| `.a7m` / `.a7minfo` / `.data` / `.tmc` / `.ctt` | 301 / 301 / 695 / 26,339 / 52,547 | — | **yes** | the island container, its index record, its two document members and its pages — island-local, read by `GameIsland`/`IslandSceneLoader`/`MeshPageReader`/`HeightPageReader` |

`.ifo`, `.bfg` and `.fc` were inspected as bytes, not guessed: `.ifo` starts `<Info><BoundingBox>`,
`.fc` starts `<DummyRoot><hasValue>1</hasValue>…<Groups>`, and `.bfg` is a binary Config document
whose model tree comes from the text `.cfg` sibling (the baked voxel GI it also carries has no
consumer). None appears in any island document across the 301-island census.

Also unread, and **not** an island family: the profile's `GameEngineTextureSet` list
(`GameEngineTextureSet.cs:5-52` — water foam, noise, noise2, noise3D, underwater height map) and
`default.pfx`. No viewer code resolves them; blue noise has a separate proven path
(`IslandRenderDependencies.BlueNoisePath`) and is not part of that list in the Anno 1800 profile.
The generated report lists each entry with its presence in the index.

---

## 5. Gaps worth fixing, ordered by render impact

Items 1–3 and 6 were fixed 2026-11-07; the numbers in this section are pre-fix.

1. **FIXED 2026-11-07 — `.prp` normal maps for `SimplePBR`.** The model branch resolves
   `cModelNormalTex` when `NORMAL_ENABLED=1` and binds it through the model packing (`xy` normal,
   `b` glow, `a` gloss); the Plant `cPropNormalTex` fallback is deliberately not bound (different
   packing, blue is not a glow mask). Placement `.prp` parts now use the same gate. Counted per
   island: `SimplePBR cModelNormalTex: N resolved, M NOT FOUND` (31/31 on `moderate_3rdparty06_01`).
2. **FIXED 2026-11-07 — `.prp` metallic maps in the `PropGrid` path.** `METALLIC_TEX_ENABLED` is
   parsed and the map is resolved in both paths; counted as
   `SimplePBR cModelMetallicTex: N resolved, M NOT FOUND` (31/31 on the same island).
3. **FIXED 2026-11-07 — the prop-resource walk's failures are printed.** `PropScene.Load` prints one
   `NF-PROP-RESOURCE` per missing path (`flower_earth_diff.psd` on `moderate_3rdparty06_01`), deduped
   across islands; the code groups under "Props and placement".
4. **Model-material maps the port has no input for**: `cSeparateAOTex` (19,494), `cHeightMap`
   (10,265), `cWindRippleTex` (8,254), `cNightGlowMap` (815), arctic specular (567), `cPropTintTex`
   (364), `cDyeMask` (84). Each is a shipped key whose shader define exists; the viewer's model
   shader has no corresponding input. This is a shading-feature gap rather than a resolution bug —
   the files resolve, nothing samples them. Take them one at a time and prove the shipped sample
   first.
5. **Decal content is classified away**: 17,790 occurrences across 11 fields under
   `Config/Decals/*`, of which 3,467 are `DetailTemplateFileName`. A shipped decal config is
   `MAIN` → `<Decals><Config><ConfigType>DECAL` with its own `Materials` (diffuse/normal/height),
   `Type=Terrain-Baked` and a `DetailTemplateFileName` `.prp` (verified on
   `data/dlc03/graphics/landscape/terrain/decals/arctic_ground/arctic_ground_01.cfg`). It is a
   terrain-surface effect plus a scatter of detail props, not a placement mesh, so the placement
   walk's non-drawable classification is correct — but the frame has no ground decals until a decal
   projection pass exists. That is a render feature, not a resolver fix.
6. **`prop_sets.xml` is resolved but its palette is never read** (240 islands declare
   `VegetationPropSetName`). The viewer now prints `RO-PROP-SET` per island with the set name and
   whether `prop_sets.xml` lists it; the palette itself is still not scattered (`CPropSet::Load`
   `0x141e03c50` is not implemented). The material-set `ObjectFileName` entries are printed as
   `RenderOmission flowers`.
7. **Material-set slush/subsurface slots** are declared by 101 sets and read by nothing
   (`IslandRenderDependencies.cs:95-117` copies them for packaging; `TerrainMaterialColors` loads
   Grit/Cliff/CliffNormal only). 336 declarations across the population; no snow/slush pass exists.
8. **Engine texture set** (`GameEngineTextureSet.All`) is never resolved; the water pass already
   reports that the foam/noise/displacement path is not bound (`Water.cs:132-137`), so the impact is
   currently contained by an existing omission.

Not gaps, recorded so they are not "fixed" twice: the 21 placement `missing` and 2 `test_data`
configs are dev/test or unshipped-LOD data that the viewer already classifies;
`cModelSpecOcclusionTex` is a dead key; and the animation/cloth/light families are deliberate,
reported omissions. Decals are reported the same way but are a render feature (gap 5), not a
resolver fix.

---

## 6. What was not verified, and known limits of this audit

- **The placement chain was walked by `IslandPlacementAssets` (Sequence), not by the viewer's
  `PlacementGraphic`.** They implement the same shipped chain, but `PropModels.ResolveTexture`
  (`:930-957`) adds a *viewer* fallback: when a `<stem>_0.dds` is missing, a unique shipped `.dds`
  with the same basename is substituted and printed (`TextureRelocations`). A texture this audit calls
  unresolved may therefore still bind in the viewer, and vice versa is not possible. The 279
  `prop.resource` misses are loader-path misses; they are not automatically render-path misses.
- **No frame was rendered.** This is a resolution audit, not a render change: nothing in
  `src/IslandEditor.Viewer` was modified. The all-island render gate was not run for this work and is
  not claimed.
- **Counts are per island, deduplicated by path.** Two islands referencing the same texture count
  twice (once each); one island referencing it 500 times counts once.
- **The field census decides "followed" from the code**, via an explicit field table in
  `IslandReferenceAudit.cs`, not from path matching. A field missing from that table is reported as
  "no viewer code path names this field"; if a reader exists under a name the table does not carry,
  the report is wrong in the conservative direction (it would call a followed field a gap).
- `docs/evidence/1800/audit/ISLAND-FILES-2026-11-07.csv` was being regenerated by another process during this
  work; the family counts in §4 come from this audit's own index walk, not from that file.
