# `.cfg` audit — every shipped object config, and what the viewer reads out of it

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**7,927 files / 156,481,998 B** from the retail `maindata`, parsed with the viewer's own
reader (`IslandViewer --cfg-audit`, `ObjectConfig.Read` over `PropNode.Parse`).

## 0. Findings

- **7,927 / 7,927 `.cfg` files parse**, 0 read failures, 0 empty files, 0 undecodable.
- 7,221 configs carry a drawable node (`MODEL`, `PROP` or `FILE`); 668 carry only a
  non-drawable `ConfigType` (`PARTICLE`, `DECAL`, `LIGHT`, `CLOTH`, …).
- **0 configs have an unknown node**, and **0 were rejected by the parser**: the 38 without a
  graphic are a single `MAIN` node with only the bounding box
  (`Center/Extent/Radius/Mass/Drag`, extent 0.5) — placeholder/empty objects, e.g.
  `data/graphics/emptydummy/emptydummy.cfg` and the `irrigation_channel_empty_01.cfg` family.
  They are valid documents with nothing to draw, not reader failures.
- The population holds **24 distinct `ConfigType`s** and **396 distinct tag names**,
  **4,135,054 tag occurrences**. The reader consumes a documented subset; everything else is
  counted below by family.

## 1. What the reader consumes

| ConfigType | fields read | reader |
|---|---|---|
| `MAIN` | `ConfigType` (classifies the file) | `ObjectConfig.Collect` |
| `MODEL` | `FileName`, `Materials`/`Material`, `Transformer` | `ObjectConfig.Collect` |
| `MATERIAL` | `cModelDiffTex`, `DIFFUSE_ENABLED`, `cModelNormalTex`, `cModelMetallicTex`, `NORMAL_ENABLED`, `METALLIC_TEX_ENABLED`, `cDiffuseColor.r/g/b`, `cAlphaRef`, `CUT_OUT_WATER`, `CUT_OUT_TERRAIN`, `ALPHA_BLEND_ENABLED`, `cGlossinessFactor`, `GLOW_ENABLED`, `cEmissiveColor.r/g/b`, `Name` | `ObjectConfig.ReadMaterial` |
| `PROP` | `FileName`, `Position.*`, `Rotation.*`, `Scale.*` | `ObjectConfig.Collect` |
| `FILE` | `FileName`, `Transformer` (orientation) | `ObjectConfig.Collect` |
| `ORIENTATION_TRANSFORM` | `Position.*`, `Rotation.*`, `Scale`/`Scale.*` | `ObjectConfig.ReadOrientation` |
| `COLOR_TRANSFORM` | `StartInvisible`, `ApplyAlways`, `State/Color.a` | `ObjectConfig.ReadStartInvisible` |
| `CLOTH` | counted only, then reported as an omission | `ObjectConfig.Collect` |
| any other type | recorded as the file's non-drawable type | `ObjectConfig.Collect` |

`ShaderID`, `VertexFormat` and `cDiffuseColor` are additionally read by the failure-marker
debug mode (`FailureMarkers.cs:133-158`); they do not participate in a normal frame.

## 2. Coverage by ConfigType

`occ` = tag occurrences in that context, `read` = consumed field, `structure` = a container
node read only to reach its children, `other` = present in the file and not consumed.

| ConfigType | occurrences | read | structure | other | other % |
|---|---:|---:|---:|---:|---:|
| `MATERIAL` | 1,236,631 | 377,821 | 145,410 | 713,400 | 57.7% |
| `PROP` | 731,542 | 574,783 | 104,506 | 52,253 | 7.1% |
| `SEQUENCE` | 536,846 | 0 | 55,534 | 481,312 | 89.7% |
| `ORIENTATION_TRANSFORM` | 452,419 | 370,161 | 82,258 | 0 | 0.0% |
| `MODEL` | 221,045 | 39,203 | 78,752 | 103,090 | 46.6% |
| `ANIMATION` | 186,000 | 0 | 74,400 | 111,600 | 60.0% |
| `MAIN` | 174,390 | 0 | 37,324 | 137,066 | 78.6% |
| `PARTICLE` | 129,929 | 0 | 17,538 | 112,391 | 86.5% |
| `DECAL` | 108,704 | 0 | 12,873 | 95,831 | 88.2% |
| `FILE` | 76,498 | 12,943 | 38,325 | 25,230 | 33.0% |
| `PROPCONTAINER` | 69,839 | 0 | 32,683 | 37,156 | 53.2% |
| `COLOR_TRANSFORM` | 61,818 | 15,811 | 12,425 | 33,582 | 54.3% |
| `LIGHT` | 58,164 | 0 | 5,746 | 52,418 | 90.1% |
| `VISIBILITY_TRANSFORM` | 21,545 | 0 | 8,618 | 12,927 | 60.0% |
| `ANIMATION_TRANSFORM` | 18,577 | 0 | 2,858 | 15,719 | 84.6% |
| `CLOTH` | 15,803 | 0 | 4,916 | 10,887 | 68.9% |
| `(root)` | 7,927 | 0 | 0 | 7,927 | 100.0% |
| `BONELINK_TRANSFORM` | 7,458 | 0 | 2,486 | 4,972 | 66.7% |
| `DAYNIGHT_TRANSFORM` | 7,194 | 0 | 2,398 | 4,796 | 66.7% |
| `DAMAGE_TRANSFORM` | 4,263 | 0 | 1,218 | 3,045 | 71.4% |
| `DISTANCESCALE_TRANSFORM` | 3,360 | 0 | 960 | 2,400 | 71.4% |
| `COLLISION` | 2,487 | 0 | 1,056 | 1,431 | 57.5% |
| `UNEVENTERRAIN_TRANSFORM` | 1,668 | 0 | 834 | 834 | 50.0% |
| `OBJECTLINK_TRANSFORM` | 904 | 0 | 452 | 452 | 50.0% |
| `BILLBOARD` | 43 | 0 | 18 | 25 | 58.1% |
| **total** | **4,135,054** | **1,390,722** | **723,588** | **2,020,744** | **48.9%** |

## 3. What is not consumed, by family

### 3.1 `MATERIAL` — model shader inputs the reader does not map

| tag | occurrences | what it is |
|---|---:|---|
| `ShaderID` | 27,591 | model shader permutation; only the failure-marker mode reads it |
| `VertexFormat` | 27,591 | vertex layout; only the failure-marker mode reads it |
| `NumBonesPerVertex` | 27,591 | skinning layout |
| `TerrainAdaption` | 27,046 | terrain-height adaptation mode |
| `ADJUST_TO_TERRAIN_HEIGHT` | 26,921 | mesh vertex Y follows the terrain |
| `VERTEX_COLORED_TERRAIN_ADAPTION` | 25,762 | terrain adaption uses vertex colour |
| `ABSOLUTE_TERRAIN_ADAPTION` | 24,833 | absolute (not relative) terrain adaption |
| `cUseTerrainTinting` | 24,736 | terrain tint multiplies the material |
| `cUseLocalEnvironmentBox` | 24,494 | material takes the object's local reflection box |
| `cEnvironmentBoundingBox.x` | 24,494 | shipped key; no reader |
| `cEnvironmentBoundingBox.y` | 24,494 | shipped key; no reader |
| `cEnvironmentBoundingBox.z` | 24,494 | shipped key; no reader |
| `cEnvironmentBoundingBox.w` | 24,494 | shipped key; no reader |
| `DYE_MASK_ENABLED` | 22,006 | per-instance dye mask |
| `DisableReviveDistance` | 21,316 | revive-distance override |
| `cTexScrollSpeed` | 20,748 | UV scroll speed |
| `NIGHT_GLOW_ENABLED` | 20,736 | night-only emissive pass |
| `SEPARATE_AO_TEXTURE` | 20,734 | separate AO map switch |
| `cSeparateAOTex` | 20,646 | separate AO texture |
| `HEIGHT_MAP_ENABLED` | 20,031 | parallax height map switch |
| `WATER_CUTOUT_ENABLED` | 20,016 | material cuts water (distinct from CUT_OUT_WATER) |
| `cParallaxScale` | 19,964 | parallax depth |
| `SELF_SHADOWING_ENABLED` | 19,964 | self shadowing (reported in the placement-shading omission) |
| `PARALLAX_MAPPING_ENABLED` | 19,889 | parallax mapping (reported in the placement-shading omission) |
| `WIND_RIPPLES_ENABLED` | 15,603 | wind ripples (reported in the placement-shading omission) |
| `cWindRippleTiling` | 15,603 | wind-ripple tiling |
| `cWindRippleSpeed` | 15,603 | wind-ripple speed |
| `cWindRippleNormalIntensity` | 15,603 | wind-ripple normal strength |
| `cWindRippleMeshIntensity` | 15,603 | wind-ripple mesh strength |
| `cHeightMap` | 13,702 | parallax height texture |
| `cWindRippleTex` | 10,254 | wind-ripple texture |
| `cOpacity` | 5,381 | material opacity |
| `cNightGlowMap` | 1,942 | night glow texture |
| `LINEAR_SHADOW_INTERPOLATION_ENABLED` | 1,313 | shadow filter mode |
| `cModelShadowBias` | 1,313 | shadow bias |
| `EXCLUDE_FROM_SSR_ENABLED` | 1,313 | exclude from screen-space reflections |
| `LATE_PRE_DEPTH` | 1,313 | late pre-depth pass |
| `cDynamicEnvironment` | 1,313 | dynamic environment response |
| `cMetallic` | 1,301 | metallic scalar |
| `cAmbientOcclusion` | 1,301 | shipped key; no reader |
| `cSpecularColor.r` | 1,258 | vector component |
| `cSpecularColor.g` | 1,258 | vector component |
| `cSpecularColor.b` | 1,258 | vector component |
| `LOGO_ATLAS_ENABLED` | 1,258 | shipped key; no reader |
| `RimEffect` | 1,258 | shipped key; no reader |
| `cRimColor.r` | 1,258 | vector component |
| `cRimColor.g` | 1,258 | vector component |
| `cRimColor.b` | 1,258 | vector component |
| `cRimIntensity` | 1,258 | shipped key; no reader |
| `Ripples` | 1,258 | shipped key; no reader |
| `RIPPLES_ENABLED` | 1,258 | shipped key; no reader |
| `cRippleTiling` | 1,258 | shipped key; no reader |
| `cRippleNormalIntensity` | 1,258 | shipped key; no reader |
| `cClothDiffuseTex` | 1,250 | texture slot |
| `cRippleSpeed` | 1,233 | shipped key; no reader |
| `Atlas` | 1,206 | shipped key; no reader |
| `INVERSE_LOGO_COLORING` | 1,206 | shipped key; no reader |
| `cClothNormalTex` | 1,186 | texture slot |
| `SCAO_ENABLED` | 861 | shipped key; no reader |
| `SPEC_OCCLUSION_TEX_ENABLED` | 796 | shipped key; no reader |
| `SPEC_OCCLUSION_USE_2ND_UV` | 796 | shipped key; no reader |
| `cUseTerrainGrit` | 700 | shipped key; no reader |
| `cClothRippleTex` | 652 | texture slot |
| `TEXTURE_ATLAS_ENABLED` | 609 | shipped key; no reader |
| `cAdjustToTerrainHeight` | 574 | shipped key; no reader |
| `cClothDyeMask` | 464 | shipped key; no reader |
| `cMetallicLowPoly` | 449 | shipped key; no reader |
| `cGlow` | 446 | shipped key; no reader |
| `cModelSpecOcclusionTex` | 433 | texture slot |
| `cDyeMask` | 313 | shipped key; no reader |
| `cFlowNormalIntensity` | 217 | shipped key; no reader |
| `cWaterTexScale` | 217 | shipped key; no reader |
| `cWaterDistortion` | 217 | shipped key; no reader |
| `cWaterDepthFade` | 217 | shipped key; no reader |
| `cWaterDepth` | 217 | shipped key; no reader |
| `cWaterFoam` | 217 | shipped key; no reader |
| `VERTEX_COLOR_FOAM` | 217 | shipped key; no reader |
| `FLOW_MAP_ENABLED` | 217 | shipped key; no reader |
| `cFlowSpeed` | 217 | shipped key; no reader |
| `DETAIL_MAP_ENABLED` | 217 | shipped key; no reader |
| `cWaterDetailTex` | 215 | texture slot |
| `cWaterDetailNormTex` | 215 | texture slot |
| `cBaseReflectivity` | 212 | shipped key; no reader |
| `FlowMap` | 212 | shipped key; no reader |
| `OceanWaveTexture` | 212 | shipped key; no reader |
| `USE_SMALL_WAVE_TEXTURE` | 212 | shipped key; no reader |
| `cSmallWaveTexScale` | 212 | shipped key; no reader |
| `DetailMap` | 212 | shipped key; no reader |
| `cWaterFlowTex` | 192 | texture slot |
| `cGlassReflectivity` | 85 | shipped key; no reader |
| `cDiffuseOpacity` | 67 | shipped key; no reader |
| `cHeightFactor` | 67 | shipped key; no reader |
| `Arctic` | 43 | shipped key; no reader |
| `ARCTIC_SHADING_ENABLED` | 43 | shipped key; no reader |
| `ICE_SNOW_ENABLED` | 43 | shipped key; no reader |
| `cIcyness` | 43 | shipped key; no reader |
| `cSnowness` | 43 | shipped key; no reader |
| `ATLAS_ENABLED` | 10 | shipped key; no reader |
| `cPerpendicularFade` | 10 | shipped key; no reader |
| `Damage` | 6 | shipped key; no reader |
| `DAMAGE_IMPACTION_EFFECT` | 6 | shipped key; no reader |
| `CLOUDS_ENABLED` | 6 | shipped key; no reader |
| `General` | 5 | shipped key; no reader |
| `cDiffuseTex` | 5 | texture slot |
| `PLANET_WATER_NORMAL_ENABLED` | 5 | shipped key; no reader |
| `cNormalTex` | 5 | texture slot |
| `cShallowFade` | 5 | shipped key; no reader |
| `Reflection` | 5 | shipped key; no reader |
| `ATMOSPHERE_REFLECTION_ENABLED` | 5 | shipped key; no reader |
| `cHorizonColor.r` | 5 | vector component |
| `cHorizonColor.g` | 5 | vector component |
| `cHorizonColor.b` | 5 | vector component |
| `cZenithColor.r` | 5 | vector component |
| `cZenithColor.g` | 5 | vector component |
| `cZenithColor.b` | 5 | vector component |
| `cPlanetCloudTex` | 5 | texture slot |
| `cCloudTexScale` | 5 | shipped key; no reader |
| `cCloudSpeed` | 5 | shipped key; no reader |
| `cCloudReflectParallax` | 5 | shipped key; no reader |
| `SunSpecular` | 5 | shipped key; no reader |
| `MANUAL_SUN_SPEC_ENABLED` | 5 | shipped key; no reader |
| `cSunSpecAzimuthAngle` | 5 | shipped key; no reader |
| `cSunSpecPolarAngle` | 5 | shipped key; no reader |
| `Foam` | 5 | shipped key; no reader |
| `FOAM_ENABLED` | 5 | shipped key; no reader |
| `cFoamMaskTex` | 5 | texture slot |
| `cFoamTileTex` | 5 | texture slot |
| `cFoamTiling` | 5 | shipped key; no reader |
| `cFoamDistortIntensity` | 5 | shipped key; no reader |
| `cFoamDistortSpeed` | 5 | shipped key; no reader |
| `Waves` | 5 | shipped key; no reader |
| `WAVE_NOISE_TEX_ENABLED` | 5 | shipped key; no reader |
| `cWaveNoiseTex` | 5 | texture slot |
| `WAVE_TEXTURE_USES_2ND_UVS` | 5 | shipped key; no reader |
| `cWaveAngle` | 5 | shipped key; no reader |
| `cWaveStretch` | 5 | shipped key; no reader |
| `cWaveSpeed` | 5 | shipped key; no reader |
| `WaveScales` | 5 | shipped key; no reader |
| `cWaveTotalScale` | 5 | shipped key; no reader |
| `cWaveScaleA` | 5 | shipped key; no reader |
| `cWaveScaleB` | 5 | shipped key; no reader |
| `cWaveScaleC` | 5 | shipped key; no reader |
| `WaveHeights` | 5 | shipped key; no reader |
| `cWaveTotalHeight` | 5 | shipped key; no reader |
| `cWaveHeightA` | 5 | shipped key; no reader |
| `cWaveHeightB` | 5 | shipped key; no reader |
| `cWaveHeightC` | 5 | shipped key; no reader |
| `cDiffuseColorLowPoly.r` | 3 | vector component |
| `cDiffuseColorLowPoly.g` | 3 | vector component |
| `cDiffuseColorLowPoly.b` | 3 | vector component |
| `cGlossinessLowPoly` | 3 | shipped key; no reader |
| `cGlowLowPoly` | 3 | shipped key; no reader |
| `cNumFrames` | 2 | shipped key; no reader |
| `cFrameDuration` | 2 | shipped key; no reader |
| `FRAME_BLEND_MODE` | 2 | shipped key; no reader |
| `cBlendDuration` | 2 | shipped key; no reader |
| `cTexScrollSpeed.x` | 2 | shipped key; no reader |
| `cTexScrollSpeed.y` | 2 | shipped key; no reader |
| `cTintColor.r` | 1 | vector component |
| `cTintColor.g` | 1 | vector component |
| `cTintColor.b` | 1 | vector component |
| `cGlassDistortion` | 1 | shipped key; no reader |
| `Planet` | 1 | shipped key; no reader |
| `PLANET_ENABLED` | 1 | shipped key; no reader |
| `cTexCoordScale` | 1 | shipped key; no reader |
| `cTexCoordRatio` | 1 | shipped key; no reader |
| `cPlanetTintColor.r` | 1 | vector component |
| `cPlanetTintColor.g` | 1 | vector component |
| `cPlanetTintColor.b` | 1 | vector component |
| `cNightGlowIntensity` | 1 | shipped key; no reader |
| `cPlanetDayDiffTex` | 1 | texture slot |
| `cPlanetNightDiffTex` | 1 | texture slot |
| `cPlanetNormalGloss` | 1 | shipped key; no reader |
| `cPlanetHeight` | 1 | shipped key; no reader |
| `PARALLAX_ENABLED` | 1 | shipped key; no reader |
| `cPlanetDistance` | 1 | shipped key; no reader |
| `cParallaxStrength` | 1 | shipped key; no reader |
| `Clouds` | 1 | shipped key; no reader |
| `cCloudsHeight` | 1 | shipped key; no reader |
| `cCloudHeightTex` | 1 | texture slot |
| `cCloudAnimationSpeed` | 1 | shipped key; no reader |
| `cCloudTintColor.r` | 1 | vector component |
| `cCloudTintColor.g` | 1 | vector component |
| `cCloudTintColor.b` | 1 | vector component |
| `cCloudMovementSpeed` | 1 | shipped key; no reader |
| `cCloudLightingDepth` | 1 | shipped key; no reader |
| `cCloudLightingFalloff` | 1 | shipped key; no reader |
| `cMaxCloudLightingPuffyness` | 1 | shipped key; no reader |
| `cCloudLightingPuffynessFalloff` | 1 | shipped key; no reader |
| `cCloudLightingIntensity` | 1 | shipped key; no reader |

### 3.2 `MAIN` bounding box and lists

| tag | occurrences |
|---|---:|
| `RenderPropertyFlags` | 7,927 |
| `Center.x` | 7,927 |
| `Center.y` | 7,927 |
| `Center.z` | 7,927 |
| `Extent.x` | 7,927 |
| `Extent.y` | 7,927 |
| `Extent.z` | 7,927 |
| `Radius` | 7,927 |
| `Mass` | 7,927 |
| `Drag` | 7,927 |
| `MeshCenter.x` | 7,927 |
| `MeshCenter.y` | 7,927 |
| `MeshCenter.z` | 7,927 |
| `MeshExtent.x` | 7,927 |
| `MeshExtent.y` | 7,927 |
| `MeshExtent.z` | 7,927 |
| `MeshRadius` | 7,927 |
| `SimplygonFlags` | 1,656 |
| `AdditionalData` | 651 |

### 3.3 Animation, sequence, particle, decal and light content

| ConfigType | tag occurrences not consumed | reported by the viewer as |
|---|---:|---|
| `SEQUENCE` | 481,312 | no animation sequence pass |
| `ANIMATION` | 111,600 | no animation sequence pass |
| `PARTICLE` | 112,391 | non-drawable placement / particle pass absent |
| `DECAL` | 95,831 | non-drawable placement |
| `LIGHT` | 52,418 | non-drawable placement |
| `CLOTH` | 10,887 | RO-CLOTH |
| `VISIBILITY_TRANSFORM` | 12,927 | no animation sequence pass |
| `DAYNIGHT_TRANSFORM` | 4,796 | no animation sequence pass |
| `ANIMATION_TRANSFORM` | 15,719 | no animation sequence pass |
| `BONELINK_TRANSFORM` | 4,972 | no animation sequence pass |
| `DAMAGE_TRANSFORM` | 3,045 | no animation sequence pass |
| `DISTANCESCALE_TRANSFORM` | 2,400 | no animation sequence pass |
| `OBJECTLINK_TRANSFORM` | 452 | no animation sequence pass |
| `UNEVENTERRAIN_TRANSFORM` | 834 | no animation sequence pass |
| `COLLISION` | 1,431 | collision is not drawn |
| `BILLBOARD` | 25 | billboard pass absent |
| `PROPCONTAINER` | 37,156 | variation selection not simulated |

## 4. Reachability from the islands

`--island-refs` (population run, `%TEMP%\opencode\trace\refs-all.csv`):

| reference kind | islands | references | resolved | unresolved |
|---|---:|---:|---:|---:|
| `placement.config` — `.cfg`/`.prp` `FileName`/`PROP`/`FILE` chain | 279 | 20,425 | 20,425 | 0 |
| `placement.mesh` — `.cfg` `MODEL/FileName` (`.rdm`) | 251 | 22,814 | 22,814 | 0 |
| `placement.texture` — `cModelDiffTex` / `cModelNormalTex` / `cModelMetallicTex` | 278 | 18,432 | 18,432 | 0 |
| `placement.missing` — a chain file the install does not hold | 0 | 0 | 0 | 0 |
| `gamedata.placementconfig` — the island's own `DynamicVariation/ConfigFilename` | 2 | 2 | 2 | 0 (dev/test placeholders) |
| `prop.resource` — every `data/` value a `.prp` names | 287 | 65,788 | 65,516 | 272 (3 paths) |

Every cfg/prp/mesh/texture a placement chain names now resolves. The only remaining
unresolved `prop.resource` values are three textures the install does not ship:
`flowers_earth/maps/flower_earth_diff.psd` (255 islands, no file anywhere),
`dummy_andy/anno7_stuff/palmtree.psd` (8) and `addon01/…/prop_atlas_2k_diff.psd|.jpg`
(9; the shipped copies are dlc03/dlc06/dlc12 with the same basename, so the viewer's
unique-basename relocation refuses them rather than bind a possibly different atlas).

The former `placement.missing` LOD cases are now resolved by `LodSibling.Resolve`:
`fortress_square_01_02_lod0.rdm` → shipped `_lod1.rdm`, `wall_top_trim_01.rdm` → shipped
`_lod0.rdm`, each printed as `RenderOmission placement LOD` with both paths.

### 4.1 The asset document ships in 23 archives

`data/config/export/main/asset/assets.xml` exists in `data0` … `data33` (90,951,631 B →
289,292,488 B, cumulative). `file.db` holds **one record per path** (442,067 records, zero
duplicate paths) and that record's `ArchiveFileIndex` points at **archive 33**. Later archives
replace earlier ones in the index; the engine builds its archive array in `ArchiveFiles` order
(`FUN_14007db50`, `0x14007ded7` reads `"ArchiveFiles"`, `0x14007e402` allocates one 0xa8-byte
object per 0x28-byte entry) and `FUN_14009eb20` reads each record's `ArchiveFileIndex`
(`0x14009f377`). Full evidence: `docs/anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md`.

This matters for any audit: reading `data0.rda` directly sees the stale 90 MB asset document;
`120243 fortress_platforms_02` (a1800 GU18.4 record, 8 variation configs) is present only from
`data16` onward and is the record the viewer reads through `file.db`.

## 5. Answer to "is everything inside a cfg read?"

No — and the exact split is in sections 2 and 3. The reader is not a generic cfg consumer:
it reads the geometry node (`MODEL`/`PROP`/`FILE`), the transform (`ORIENTATION_TRANSFORM`),
the draw-time material keys listed in section 1, and the `COLOR_TRANSFORM` start-invisible
state. Everything else is either a container, runtime animation/sequence data, or a shader
input the current material path does not bind. A family that changes the frame and is not
bound (particles, decals, light, cloth, animation) already prints an omission; the material
keys in §3.1 are the remaining silent gap.

## 6. Reproduce

```
IslandViewer --cfg-audit "<game>" %TEMP%\opencode\cfg-audit
```

Outputs: `cfg-files.csv` (one row per file), `cfg-tags.tsv`, `cfg-tags-by-type.tsv`,
`cfg-configtypes.tsv`.
