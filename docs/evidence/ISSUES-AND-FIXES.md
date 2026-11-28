# Issues and fixes

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status after the render-path pass on `moderate_3rdparty06_01`
(`workspace/diagnostics/frame-4k.log`, DX12 3840×2160, exit 0).

## Fixed, with a shipped source

| item | what changed | source |
|---|---|---|
| 1 | Placement transform is `S(Mesh/Scale) · R(Mesh/Orientation) · T(Position)`. `<Prop>` overrides position, rotation, scale, and colour. Hex float payloads parse **little-endian** — the converter writes the float's bytes in file order, so `0000803F` is `1.0f`; until 2026-11-07 they were assembled big-endian and every one of the 626 hex-form placements decoded to garbage (`moderate_3rdparty06_01`: `−8.98e29 … 1.20e9` instead of `0.148 … 17.904`). A missing or malformed scale/orientation is counted and printed before the engine default. | `IslandPlacementAssets.cs` (`TryParseHexFloats`, `BinaryPrimitives.ReverseEndianness`); log `NOT FOUND  placement transform: scale missing 487, scale malformed 0, orientation missing 0, orientation malformed 0`; `docs/evidence/1800/audit/SCALE-CROSSREF-2026-11-07.csv` |
| 2 | Row-vector composition is `part.Rotation * placement.Rotation` (`R_part * R_placement`). | `PropModels.cs`, `PlacementGraphic.cs` |
| 3 | PropGrid instances are `CreateScale * CreateFromQuaternion * CreateTranslation` from `PropGrid/Instances/None/{Position,Rotation,Scale}`. | `IslandSceneLoader.cs`; log `props    PropGrid 103 prop file(s) … 2,350 instance(s)` |
| 4 | `.tmc` GroundObjects concatenate repeated attributes. 502 instances on this island, matching the decoded corpus. They are appended to the prop scene. Coverage is not a transform. | `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md`; log `groundobjects  502 instance(s)` and `groundobjects  502 .tmc instance(s) appended` |
| 5 | Terrain roughness is `1 - GlossHeight.r` from the material `SpecFileName`. The gloss is `materialSpecTex` at `t18` on the per-pixel material path. | log `roughness = 1 - GlossHeight.r (baked from the material SpecFileName maps)` (`functions_pbr_lighting.fxh:322-330`); `Dx12Viewer.cs:170,695-699` |
| 6 | `EnvIrradiance` samples `<DiffuseCubePath0>` / `<DiffuseCubePath1>` at mip 100. The constant `(0.30, 0.37, 0.40)` is gone. A cube that does not resolve is a 1×1 zero face. | `functions_pbr_lighting.fxh:367-370`. This island: `panorama_noon_diffuse.dds` and `panorama_dawn_diffuse.dds`, both 16×16 `R16G16B16A16_Float`, 1 mip |
| 7 | `positionY_OS` has no recovered producer. The vertex shader adds 0 and the omission is printed. | `prop_simple_pbr.fx:142` |
| 8 | `AdaptTerrainHeight` runs per vertex in the prop vertex shader, sampling `Terrain/CoarseHeightMap`. The old per-instance CPU snap was removed so the offset is not applied twice. | `prop_simple_pbr.fx:148-152`, `functions_terrain.fxh:295-303`. Log: `AdaptTerrainHeight 770 instance(s)` |
| 9 | `<Prop><Color>` overrides `<Mesh><DyeColorDetail>`. Absent colour is identity `(1,1,1,1)`. | log `placement color: 184 placement(s) carry <Prop><Color> or <Mesh><DyeColorDetail>; 0 present value(s) did not parse` |
| substitutions 1–4 | `<Exposure>`, `<ToneMappingWhite>`, `<FogColor>`, `<FogDensity>` are `DeclareGame` when present and `DeclareConstant` of the neutral plus `RenderOmission  post/lighting` when absent. This island's `Moderate_01.xml` supplied all four, so that omission was not printed. Weather-fog colour and density are not a shading term: no ported shader line reads them (`docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md` P0-5). | `Terrain.cs` |
| substitutions 5–7 | A malformed number prints `NOT FOUND` and then uses 0. This run printed no such parse failure. | `AmbientSettings.cs`, `Water.cs`, `TerrainMaterialColors.cs` |

## Omissions (the frame still prints these)

- Water displacement. `cUVScale` / `cUVOffset` are per-patch stores whose formula was not recovered. `cDisplacementScale` (`constants_water.fxh:40`) has no recovered store. `cWaveTime` (`constants_water.fxh:37`) is the renderer clock, not an ambient field. `waves_small_xz.dds` / `waves_small_y.dds` stay unbound. Wave XML is logged. `T = sqrt(2π·WaveSize/g)` is declared and not used as motion.
- Water FFT cascade, reflection target, and the sky-scattering cube are not bound.
- `cPrefilteredCubeMapLerpFac` (`cbPerFrame+348`, `functions_pbr_lighting.fxh:35`) has no producer. The commented day/night formula in that function was moved to C++ and is not the live return. Both cubes are bound and the lerp is 0.
- `<EnvironmentRotation>` is read (`CAmbientSettings+0x6d0`, `renderer.c:64674`, 0.47 on Moderate_01). The 4×4 written to `cbPerFrame+0x1f0` was not recovered (`FUN_141e678a0` copies `singleton+0xf8`; the fill of that matrix was not found). The sample uses identity.
- Terrain specular environment is `GetSpecularEnvironmentRadiance` (`functions_pbr_lighting.fxh:180-210`) from `<SpecularCubePath0/1>` plus `prefiltered_environment_brdf.dds` (`renderer.c:412559`), at t11/t12/t13. Props do not take that term: `cGlossinessFactor` (`model_common.fxh:532`) has no recovered producer.
- Flowers. Five `flowers_*.prp` entries. `prop_sets.xml` is the palette (`CPropSet::Load` `0x141e03c50`). The consumers of `ThresholdMin` / `Probability` were not found (`docs/anno1800/ANNO1800-11-VEGETATION.md` §6), so no instances are invented.
- `positionY_OS` (`data3.y`) is 0 in both the colour and the shadow vertex shader. The shadow pass now calls the same `AdaptPropToTerrainHeight` (`prop_simple_pbr.fx:285-289`).
- Ground-object coverage bytes are not applied. The grass shader's `Coverage` is `SV_Coverage` (alpha-to-coverage), not that byte. No reader of the `.tmc` coverage byte was found. The 502 instances stay in the prop scene.

The captured log also printed `RenderOmission  ground objects: 502 … are … not drawn`. That sentence was leftover: the same log appends those 502 instances two steps later. The sentence has been removed from `Terrain.cs`. The binary that wrote `frame-4k.log` still contains it.

## SRV and root signature

The terrain shader-visible heap is `t0`–`t22`. `t6` is the shadow map, `t7` the water scene-depth (the water root signature binds only `t7`), `t9`/`t10` the diffuse irradiance cubes, `t11`/`t12` the specular cubes and `t13` the BRDF LUT. The per-pixel material path adds `t14`/`t15` (material ids/alphas), `t16`–`t18` (material diffuse/normal/spec arrays), `t19` (per-material parameters), `t20` (cliff normal), `t21` (grit coverage) and `t22` (grit diffuse); `t8` is unused by that path (`Dx12Viewer.cs:150-174`). A descriptor table costs one root dword, so the terrain signature stayed inside 64 dwords.

The prop signature added one table of three SRVs at register 5 (t5 coarse height, t6 cube 0, t7 cube 1), visibility All, because the vertex shader samples the height. Prop static sampler s1 is All for the same reason. That table is the 64th dword. Failure markers use a 4-slot heap and bind the same table.

## Probes

No probe is on the default path. The saved frame is the DX12 colour target: `DX12  3840x2160  non-clear 8,294,387/8,294,400 (100.0 %)  794 ms`.
