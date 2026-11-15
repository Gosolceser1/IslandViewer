# Island shared-asset reference audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

- islands in the index: 301
- audited: 301
- failed: 0
- run: `dotnet src/IslandEditor.Sequence/bin/Debug/net10.0/SequenceCore.dll --island-refs "<game>" <out.csv>`

## 1. References a viewer code path resolves

Counted per island as distinct declared paths. `unresolved` is what the viewer's own
resolver would not find; the failure column says whether that prints a classified line.

| kind | document | field | resolver | failure | references | resolved | unresolved |
|---|---|---|---|---|---:|---:|---:|
| `ambient.cube` | ambient.xml | `<DiffuseCubePath0/1/2> <SpecularCubePath0/1/2>` | Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) | NOT FOUND <element> (Dx12Viewer.cs:7800) | 1,806 | 1,806 | 0 |
| `ambient.global` | ambient.xml | `<GlobalName>` | AmbientSettings.cs:129-154 (TryFind :137-145) | NOT FOUND global ambient (AmbientSettings.cs:153) | 301 | 301 | 0 |
| `ambient.lut` | ambient.xml | `<LUTTexturePath>` | ColorGradingLut.cs:26-39 (TryFind :35) | error string returned, printed by Program.cs:150 / ShippedPost.cs:131-139 | 177 | 177 | 0 |
| `ambient.skycube` | ambient.xml | `<SkyBoxPath> <CloudBoxDensePath> <SkyBoxPathNight>` | SkyPass.cs:493-569 (UploadCube :933-957) | NOT FOUND <register> (SkyPass.cs:955) | 602 | 602 | 0 |
| `engine.bluenoise` | engine config | `data/graphics/effects/noise/blue_noise_32_0.dds` | ShippedPost.cs:153-179; IslandRenderDependencies.cs:20,70 | error string returned by TryReadBlueNoise | 301 | 301 | 0 |
| `engine.brdf` | engine config | `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` | Dx12Viewer.cs:7919-7930 | NOT FOUND <path> (Dx12Viewer.cs:7927) | 301 | 301 | 0 |
| `engine.camera` | engine config | `profile.Paths.CameraFile` | EngineCameraPreset.cs:58-63 | NOT FOUND camera preset (Program.cs:233) | 301 | 301 | 0 |
| `engine.propsets` | engine config | `profile.Paths.PropSetsFile` | IslandSceneLoader.cs:603-604 | no NOT FOUND: PropSetsFile=null is returned silently | 301 | 301 | 0 |
| `engine.settings` | engine config | `profile.Paths.EngineSettingsFile` | EngineQualitySettings.cs:215-222 | NOT FOUND <path> (LOD distances) (EngineQualitySettings.cs:220) | 301 | 301 | 0 |
| `gamedata.ambientname` | gamedata.data | `GameSessionManager/SessionSettings/GlobalAmbientName` | IslandSceneLoader.cs:589-596; AmbientSettings.cs:114-127 | NOT FOUND ambient (AmbientSettings.cs:125, Water.cs:66) | 301 | 301 | 0 |
| `gamedata.placementconfig` | gamedata.data | `DynamicVariation/ConfigFilename` | IslandPlacementAssets.cs:93-98,812-816 | counted as Missing/Unresolved by IslandPlacementAssets | 2 | 0 | 2 |
| `gamedata.vegetationset` | gamedata.data | `GameSessionManager/SessionSettings/VegetationPropSetName -> prop_sets.xml` | IslandSceneLoader.cs:599-614 (TryFind :604) | no NOT FOUND: PropSetsFile=null and Listed=false are returned silently | 240 | 240 | 0 |
| `materialset.layer` | material set | `GritDiffuseTexture / CliffDiffuseTexture / CliffNormalTexture` | TerrainMaterialColors.cs:220-222,711-755,807-845 | NOT FOUND <layer> texture (TerrainMaterialColors.cs:723,821) | 903 | 903 | 0 |
| `materialset.objectfile` | material set | `<Material>/<ObjectFileName>` | TerrainMaterialColors.cs:764-801 (TryFind :772) | RenderOmission (read, resolved, deliberately not rendered) | 1,950 | 1,950 | 0 |
| `materialset.terrainfile` | material set | `<Material>/<FileName>` | IslandSceneLoader.cs:539,556-562 | only indirect: 'no DiffuseFileName level 0' (TerrainMaterialColors.cs:297) | 8,284 | 8,284 | 0 |
| `materialset.texture` | material document | `DiffuseFileName / HeightFileName / SpecFileName / NormalFileName` | IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 | NOT FOUND material N: no DiffuseFileName level 0 (diffuse only) | 33,037 | 33,037 | 0 |
| `placement.config` | .cfg / .prp | `<FileName> / PROP / FILE chain` | PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690 | unresolved/missing (PropModels.cs:311-327) | 20,072 | 20,072 | 0 |
| `placement.mesh` | .cfg | `MODEL/FileName (.rdm)` | PlacementGraphic.cs:140-159; PropModels.cs:367-394 | unresolved reference (PropModels.cs:386-390) | 22,414 | 22,414 | 0 |
| `placement.missing` | .cfg / .prp | `(chain file the install does not hold)` | IslandPlacementAssets.cs:630-663 | reported as a named-file not shipped (PropModels.cs:613) | 21 | 0 | 21 |
| `placement.texture` | .cfg / .prp | `cModelDiffTex / cModelNormalTex / cModelMetallicTex` | PropModels.cs:446-447,555 (ResolveTexture :823-850) | diffuse miss counted (PropModels.cs:456-460); normal/metallic miss silent | 18,159 | 18,159 | 0 |
| `prop.mesh` | .prp | `MeshFileName (.rdm)` | PropModels.cs:96-101 | unresolved reference (PropModels.cs:98) | 12,646 | 12,646 | 0 |
| `prop.resource` | .prp | `every data/ value the descriptor names (.rdm / .dds / .psd)` | IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) | unresolved list (PropModels.cs:685) | 65,795 | 65,516 | 279 |
| `rd3d.mapimage` | rd3d.data | `(implicit) activemapimage.png / gamemapimage_0.dds / mapimage_0.dds / mapimage*.png` | IslandSceneLoader.cs:88-119 | printed as NOT FOUND inside the mapimages line (IslandSceneLoader.cs:59), not classified | 1,204 | 1,204 | 0 |
| `rd3d.materialset` | rd3d.data | `Terrain/MaterialSetFileName` | IslandSceneLoader.cs:516-528 (TryFind :525) | NOT FOUND material set (TerrainMaterialColors.cs:212-216) | 203 | 203 | 0 |
| `rd3d.propfile` | rd3d.data | `PropGrid/FileNames/None` | IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794 | unresolved prop descriptor (PropModels.cs:71, :685) | 15,927 | 15,927 | 0 |
| `tmc.groundobject` | .tmc | `Meshes/map/None/GroundObjects/None/FileName (.prp)` | Terrain.cs:705-719; Program.cs:267-283; PropModels.cs:68,772-794 | unresolved prop descriptor (PropModels.cs:71, :685) | 725 | 725 | 0 |

### Unresolved samples

- `gamedata.placementconfig` (2): `test_data\graphics\dummy_bjoern\cutout_sphere.cfg` · `test_data\graphics\dummy\david\market\props\Basket.cfg`
- `placement.missing` (21): `1000101: test_data/graphics/dummy_bjoern/cutout_sphere.cfg is named by the shipped documents and is not present in this data source` · `1000101: test_data/graphics/dummy/david/market/props/Basket.cfg is named by the shipped documents and is not present in this data source` · `1000101: data/dev/graphics/placeholder/placeholder.cfg is named by the shipped documents and is not present in this data source` · `120243: data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg names data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod0.rdm (named by data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg), which this data source does not hold` · `120243: data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg names data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod0.rdm (named by data/dlc06/graphics/buildings/storytelling/fortress/fortress_square_01_02.cfg), which this data source does not hold`
- `prop.resource` (279): `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd` · `data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd`

## 2. Every field that names a file

`followed` is decided from the code, not from a path match: a field is followed only when a
reader names it. An unfollowed field is a gap even when the file exists.

| family | field | ext | occurrences | followed | evidence / reason |
|---|---|---|---:|---|---|
| cfg | `Config/PropContainers/Config/Props/Config/FileName` | .prp | 28,568 | yes | yes: PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690 |
| prp | `Prop/MeshFileName` | .rdm | 25,383 | yes | yes: PropModels.cs:96-101 |
| cfg | `Config/Models/Config/Animations/Config/FileName` | .rdm | 21,448 | no | **no**: animation clip: named in UndeclaredMeshPaths, never drawn (ObjectConfig.cs:74-81) |
| prp | `Prop/Materials/Material/cPropDiffuseTex` | .psd | 19,533 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| cfg | `Config/Models/Config/Materials/Config/cModelDiffTex` | .psd | 17,537 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| cfg | `Config/Models/Config/Materials/Config/cSeparateAOTex` | .png | 17,373 | no | **no**: separate AO mask (PROP-MODELS.md:417; the shipped model shader gates it with DISABLE_SEPARATE_AO_TEXTURE, ENGINE-PROP-SHADING.md:401); the viewer's model shader has no separate-AO input |
| cfg | `Config/Models/Config/FileName` | .rdm | 17,096 | yes | yes: PlacementGraphic.cs:140-159; PropModels.cs:367-394 |
| rd3d.data | `PropGrid/FileNames/None` | .prp | 15,849 | yes | yes: IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794 |
| cfg | `Config/Models/Config/Materials/Config/cModelNormalTex` | .psd | 14,849 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| prp | `Prop/Materials/Material/cPropNormalTex` | .psd | 13,438 | no | **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode |
| cfg | `Config/Files/Config/FileName` | .cfg | 13,433 | yes | yes: PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690 |
| cfg | `Config/Models/Config/Materials/Config/cModelMetallicTex` | .psd | 13,417 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| materialset.xml | `FileName` | .xml | 8,284 | yes | yes: IslandSceneLoader.cs:539,556-562 |
| materialset.xml | `DiffuseFileName` | .psd | 8,218 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| materialset.xml | `HeightFileName` | .psd | 8,053 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| materialset.xml | `NormalFileName` | .psd | 8,053 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| materialset.xml | `SpecFileName` | .psd | 7,840 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| cfg | `Config/Models/Config/Materials/Config/cHeightMap` | .png | 7,701 | no | **no**: parallax height map (SHADER-DEFINE-TABLE.md:355, include/model_materials.fxh:17); the viewer's model shader has no parallax path |
| cfg | `Config/Models/Config/Materials/Config/cWindRippleTex` | .psd | 7,661 | no | **no**: wind-ripple mask; the shipped model shader gates it with ENABLE_MODEL_WIND_RIPPLES (ENGINE-PROP-SHADING.md:400); the viewer has no wind pass |
| prp | `Prop/Materials/Material/cPropTerrainDiffuseTex` | .psd | 6,469 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cPropTerrainNormalTex` | .psd | 6,469 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cModelDiffTex` | .psd | 5,583 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cModelNormalTex` | .psd | 5,301 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cModelMetallicTex` | .psd | 4,954 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| cfg | `Config/Models/Config/Materials/Config/cModelMetallicTex` | .png | 4,300 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| cfg | `Config/Decals/Config/Materials/Config/cModelDiffTex` | .psd | 3,982 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Decals/Config/Materials/Config/cModelNormalTex` | .psd | 3,913 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Decals/Config/DetailTemplateFileName` | .prp | 3,467 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| prp | `Prop/Materials/Material/cPropNormalTex` | .png | 2,975 | no | **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode |
| cfg | `Config/Models/Config/Materials/Config/cModelNormalTex` | .png | 2,931 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| materialset.xml | `ObjectFileName` | .prp | 1,950 | yes | yes: TerrainMaterialColors.cs:764-801 (TryFind :772) |
| prp | `Prop/Materials/Material/cSeparateAOTex` | .png | 1,942 | no | **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key |
| cfg | `Config/Decals/Config/Materials/Config/cModelMetallicTex` | .psd | 1,664 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Decals/Config/Materials/Config/cHeightMap` | .png | 1,609 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Decals/Config/Materials/Config/cModelMetallicTex` | .png | 1,246 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Clothes/Config/FileName` | .rdm | 959 | no | **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121) |
| cfg | `Config/Clothes/Config/Materials/Config/cClothDiffuseTex` | .psd | 959 | no | **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121) |
| cfg | `Config/Clothes/Config/Materials/Config/cClothNormalTex` | .psd | 945 | no | **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121) |
| cfg | `Config/Decals/Config/Materials/Config/cHeightMap` | .psd | 942 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Decals/Config/Materials/Config/cSeparateAOTex` | .png | 873 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| cfg | `Config/Models/Config/Materials/Config/cNightGlowMap` | .psd | 815 | no | **no**: night-glow mask; the shipped model shader gates it with DISABLE_NIGHT_GLOW (ENGINE-PROP-SHADING.md:403); the viewer has no night-glow pass |
| .tmc | `GroundObjects/FileName` | .prp | 725 | yes | yes: Terrain.cs:705-719; Program.cs:267-283; PropModels.cs:68,772-794 |
| prp | `Prop/Materials/Material/cModelMetallicTex` | .png | 631 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cModelSpecOcclusionTex` | .png | 619 | no | **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing |
| prp | `Prop/Materials/Material/cWindRippleTex` | .psd | 593 | no | **no**: wind-ripple mask; the viewer has no wind pass |
| cfg | `Config/Models/Config/Materials/Config/cModelDiffTex` | .png | 543 | yes | yes: PropModels.cs:446-447,555 (ResolveTexture :823-850) |
| materialset.xml | `SpecFileName` | .png | 411 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| cfg | `Config/Models/Config/Materials/Config/cModelSpecOcclusionTex` | .png | 405 | no | **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing |
| prp | `Prop/Materials/Material/cPropTintTex` | .psd | 364 | no | **no**: prop tint mask, Plant effect only (ENGINE-PROP-SHADING.md:617); the viewer's plant path applies the island tint atlas and has no prop-tint input |
| ambient.xml | `DiffuseCubePath0` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| ambient.xml | `DiffuseCubePath1` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| ambient.xml | `DiffuseCubePath2` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| ambient.xml | `SkyBoxPath` | .dds | 301 | yes | yes: SkyPass.cs:493-569 (UploadCube :933-957) |
| ambient.xml | `SkyBoxPathNight` | .dds | 301 | yes | yes: SkyPass.cs:493-569 (UploadCube :933-957) |
| ambient.xml | `SpecularCubePath0` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| ambient.xml | `SpecularCubePath1` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| ambient.xml | `SpecularCubePath2` | .dds | 301 | yes | yes: Dx12Viewer.cs:7785-7817 (LoadIrradianceCube) |
| materialset.xml | `GritDiffuseTexture` | .psd | 301 | yes | yes: TerrainMaterialColors.cs:220-222,711-755,807-845 |
| cfg | `Config/Clothes/Config/Materials/Config/cClothRippleTex` | .psd | 288 | no | **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121) |
| prp | `Prop/Materials/Material/cModelNormalTex` | .png | 284 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| materialset.xml | `CliffNormalTexture` | .png | 268 | yes | yes: TerrainMaterialColors.cs:220-222,711-755,807-845 |
| prp | `Prop/Materials/Material/cPropArcticSpecTex` | .psd | 249 | no | **no**: no viewer code path names this field |
| prp | `Prop/Materials/Material/cPropDiffuseTex` | .png | 240 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| rd3d.data | `Terrain/MaterialSetFileName` | .xml | 203 | yes | yes: IslandSceneLoader.cs:516-528 (TryFind :525) |
| materialset.xml | `HeightFileName` | .png | 198 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| materialset.xml | `NormalFileName` | .png | 198 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| prp | `Prop/Materials/Material/cPropTerrainArcticSpecTex` | .png | 181 | no | **no**: no viewer code path names this field |
| prp | `Prop/Materials/Material/cSeparateAOTex` | .psd | 179 | no | **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key |
| ambient.xml | `LUTTexturePath` | .png | 177 | yes | yes: ColorGradingLut.cs:26-39 (TryFind :35) |
| prp | `Prop/Materials/Material/cPropTerrainDiffuseTex` | .png | 172 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Materials/Material/cPropTerrainNormalTex` | .png | 172 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| materialset.xml | `CliffDiffuseTexture` | .png | 159 | yes | yes: TerrainMaterialColors.cs:220-222,711-755,807-845 |
| materialset.xml | `CliffDiffuseTexture` | .psd | 142 | yes | yes: TerrainMaterialColors.cs:220-222,711-755,807-845 |
| prp | `Prop/Materials/Material/cPropTerrainArcticSpecTex` | .psd | 132 | no | **no**: no viewer code path names this field |
| materialset.xml | `SlushDiffuseTexture` | .png | 101 | no | **no**: no consumer: IslandRenderDependencies copies it for packaging, TerrainMaterialColors loads only Grit/Cliff/CliffNormal |
| materialset.xml | `SlushHeightTexture` | .png | 101 | no | **no**: no consumer: same as SlushDiffuseTexture |
| materialset.xml | `SlushNormalTexture` | .png | 101 | no | **no**: no consumer: same as SlushDiffuseTexture |
| cfg | `Config/Clothes/Config/Materials/Config/cClothDyeMask` | .psd | 96 | no | **no**: cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121) |
| cfg | `Config/Models/Config/Materials/Config/cDyeMask` | .psd | 84 | no | **no**: dye mask; the shipped model shader gates it with DISABLE_DYE_MASK (ENGINE-PROP-SHADING.md:401) and the viewer applies the placement colour only |
| rd3d.data | `PropGrid/FileNames/None` | .brp | 78 | yes | yes: IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794 |
| cfg | `Config/Decals/Config/Materials/Config/cModelNormalTex` | .png | 74 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| materialset.xml | `DiffuseFileName` | .png | 66 | yes | yes: IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383 |
| cfg | `Config/Models/Config/Materials/Config/cWaterDetailTex` | .psd | 46 | no | **no**: no viewer code path names this field |
| materialset.xml | `CliffNormalTexture` | .psd | 33 | yes | yes: TerrainMaterialColors.cs:220-222,711-755,807-845 |
| materialset.xml | `SubSurfaceTexture` | .psd | 33 | no | **no**: no consumer: no subsurface pass in the viewer |
| cfg | `Config/Models/Config/Materials/Config/cWaterDetailNormTex` | .psd | 29 | no | **no**: no viewer code path names this field |
| cfg | `Config/Models/Config/Materials/Config/cWaterFlowTex` | .psd | 29 | no | **no**: no viewer code path names this field |
| prp | `Prop/Material/cPropDiffuseTex` | .psd | 26 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Material/cPropNormalTex` | .psd | 26 | no | **no**: resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode |
| cfg | `Config/Lights/Config/LightTexture` | .psd | 18 | no | **no**: light config: a LIGHT node declares no MODEL, so it is classified non-drawable (PlacementGraphic.cs:122-139); the viewer draws no light rig |
| cfg | `Config/Models/Config/Materials/Config/cWaterDetailNormTex` | .png | 17 | no | **no**: no viewer code path names this field |
| cfg | `Config/Decals/Config/Materials/Config/cModelSpecOcclusionTex` | .png | 15 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| prp | `Prop/Material/cModelDiffTex` | .psd | 15 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Material/cModelMetallicTex` | .psd | 15 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Material/cModelNormalTex` | .psd | 15 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |
| prp | `Prop/Material/cSeparateAOTex` | .png | 15 | no | **no**: separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key |
| cfg | `Config/Models/Config/Materials/Config/cHeightMap` | .psd | 13 | no | **no**: parallax height map (SHADER-DEFINE-TABLE.md:355, include/model_materials.fxh:17); the viewer's model shader has no parallax path |
| cfg | `Config/Decals/Config/Materials/Config/cModelDiffTex` | .png | 5 | no | **no**: decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139) |
| prp | `Prop/Materials/Material/cPropArcticSpecTex` | .png | 5 | no | **no**: no viewer code path names this field |
| prp | `Prop/Materials/Material/cSubSurfaceTex` | .png | 5 | no | **no**: no viewer code path names this field |
| cfg | `Config/Models/Config/Materials/Config/cSeparateAOTex` | .psd | 4 | no | **no**: separate AO mask (PROP-MODELS.md:417; the shipped model shader gates it with DISABLE_SEPARATE_AO_TEXTURE, ENGINE-PROP-SHADING.md:401); the viewer's model shader has no separate-AO input |
| prp | `Prop/Materials/Material/cSubSurfaceTex` | .psd | 4 | no | **no**: no viewer code path names this field |
| prp | `Prop/Material/cModelSpecOcclusionTex` | .png | 3 | no | **no**: dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing |
| gamedata.data | `placement/DynamicVariation/ConfigFilename` | .cfg | 2 | yes | yes: IslandPlacementAssets.cs:93-98,812-816 |
| prp | `Prop/Materials/Material/cModelDiffTex` | .png | 2 | yes | yes: IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514) |

## 3. Shared pool families

`referenced` means a followed reference kind resolved at least one file with that extension
during this run. `outside` is the part of the family that no island folder contains.

| ext | files | outside island folders | referenced by a followed kind | classification | sample outside an island |
|---|---:|---:|---|---|---|
| .dds | 160,374 | 93,885 | yes | referenced: read by a followed kind | `data/cdlc04/graphics/vehicles/airship/maps/airship_damaged_diff_0.dds` |
| .wem | 70,997 | 70,997 | no | not needed: Wwise audio bank. The viewer has no audio path and already prints `RenderOmission audio` (IslandPlacementAssets.cs:552-557) | `data/sound/generatedsoundbanks/windows/1000087087.wem` |
| .fxo | 56,832 | 56,832 | no | not needed: compiled shader container. The viewer runs its own HLSL ports of the shipped .fx/.fxh sources; .fxo is read only by the offline ShaderAudit (GameEngineConstants.cs:24) | `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0149259f6ac9ea4e31a6d42d97e98883_015af8df2b6b6d823c3f762cd93a96c4.fxo` |
| .ctt | 52,547 | 3,100 | yes | needed and read: the island's height pages (HeightPageReader); island-local | `data/dlc12/scenario04/sessions/islands/colony01/hub_island_01/_gamedata/hub_island_01/normalmaps/0/2x7.ctt` |
| .tmc | 26,339 | 1,538 | yes | needed and read: the island's mesh pages (MeshPageReader, Terrain.cs); island-local, so no shared reference is counted | `data/dlc12/scenario04/sessions/islands/colony01/hub_island_01/_gamedata/hub_island_01/meshes/0/0x0.tmc` |
| .rdm | 23,790 | 23,790 | yes | referenced: read by a followed kind | `data/cdlc04/graphics/vehicles/airship/anim/airships_destruction_01.rdm` |
| .ifo | 10,206 | 10,206 | no | not needed: `<Info>` document (BoundingBox / Position / Rotation) shipped beside an object; no viewer reader and no island document names one | `data/cdlc04/graphics/vehicles/airship/airship.ifo` |
| .cfg | 7,927 | 7,927 | yes | referenced: read by a followed kind | `data/cdlc04/graphics/vehicles/airship/airship.cfg` |
| .bfg | 7,885 | 7,885 | no | not needed: binary geometry blob shipped beside buildings and units; no viewer reader and no island document names one (the viewer draws the .rdm chain) | `data/cdlc04/graphics/vehicles/airship/airship.bfg` |
| .brp | 3,424 | 3,424 | yes | partially needed: a .brp is a FileDB prop descriptor. The viewer prefers the same-stem .prp and reports the .brp-only case as a RenderOmission (PropModels.cs:75-85) | `data/cdlc05/graphics/props/decals/dirt_01.brp` |
| .prp | 3,405 | 3,405 | yes | referenced: read by a followed kind | `data/cdlc05/graphics/props/decals/dirt_01.prp` |
| .py | 2,185 | 2,185 | no | not needed: game script, never named by an island document | `data/script/benchmark/test1.py` |
| .pyc | 2,151 | 2,151 | no | not needed: compiled game script, never named by an island document | `data/script/benchmark/__pycache__/bench.cpython-35.pyc` |
| .fc | 2,017 | 2,017 | no | not needed: `<DummyRoot><Groups>` XML shipped beside an ornamental building (group list); no viewer reader and no island document names one | `data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_ground.fc` |
| .png | 979 | 118 | yes | referenced: read by a followed kind | `data/config/http/img/favicon.png` |
| .json | 864 | 864 | no | not needed: UI/web data, never named by an island document | `data/config/http/libs/d3-sunburst/examples/visit-sequences.json` |
| .data | 695 | 322 | yes | needed and read: the `|rd3d.data` / `|gamedata.data` members inside the .a7m (IslandSceneLoader); island-local | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|gamedata.data` |
| .xml | 415 | 415 | yes | referenced: read by a followed kind | `data/config/engine/ambientsettings/global/anno_7.xml` |
| .rdp | 307 | 307 | no | not needed: particle/effect definition; the viewer has no particle pass (already a RenderOmission) | `data/cdlc14/graphics/buildings/public/service_07/effects/lightning_loop_v01.rdp` |
| .a7m | 301 | 155 | yes | needed and read: the island container (GameIsland.Open); island-local, so it is not a shared reference | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` |
| .a7minfo | 301 | 155 | yes | needed and read: the island index record (IslandCatalog); island-local | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7minfo` |
| .a7me | 258 | 154 | no | not needed for the render: `<AnnoEditorLevel>` (FileVersion, Dimensions, grid). The renderer never reads it; EditorLevelFile reads it only for a dimension/grid consistency check (EditorLevel.cs:85-345) | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7me` |
| .txt | 242 | 242 | no | not needed: game text data, never named by an island document | `data/blacklists/brazilian.txt` |
| .dectest | 143 | 143 | no | not needed: script test fixture, never named by an island document | `data/script/lib/test/decimaltestdata/abs.dectest` |

## 4. Declared engine inputs

`GameEngineTextureSet` is the profile's own list of engine textures (`GameEngineTextureSet.cs:5-52`).
Nothing in the viewer resolves this list. Blue noise is handled separately by
`IslandRenderDependencies.BlueNoisePath` (`ShippedPost.cs:153-179`); it is not a member of this
list in the Anno 1800 profile. Three of the five entries name an authoring `.psd`/`.png` and are
not present in the index under that name at all.

| path | present in the index | read by a render path |
|---|---|---|
| `data/graphics/effects/water/foam01.psd` | no | **no** |
| `data/graphics/effects/noise/noise_tex_3_16.png` | no | **no** |
| `data/graphics/effects/noise/noise01.png` | no | **no** |
| `data/graphics/effects/noise/noise_3d.dds` | yes | **no** |
| `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` | yes | **no** |

`data/config/engine/posteffects/post/default.pfx` is likewise cited by the ported post chain
(Dx12Viewer.cs:1871-1900) and never read at run time.

