# Anno 1800 — the compiled cloth pass, at the mesh's rest pose (2026-11-29)

Game: **Anno 1800** only. Change: every `.cfg` MODEL/CLOTH part with `ShaderID 0` now draws with the
shipped `cloth.fx` `Default` technique instead of the hand-written model shader. The mesh is the
authored rest shape; the CPU simulation is not advanced and is reported.

## 1. The shipped pass (read from the installation)

- `data/shaders/fx/cloth.fx` (extracted with `SequenceCore --archive-cat`): `technique Default`
  (`:1035-1048`), pass p0 with **two** state blocks `sbCloth` (slot 0) and `sbClothAlpha` (slot 1);
  IA `VertexLayout = T2f` (`:1012-1015`, `T2f_T2f` with `LOGO_ATLAS_ENABLED`).
- `vsDefault` (`:455-500`) reads `cClothConstant[instanceID]` and `cClothWorldMtx[instanceID]`, then
  fetches `ClothSimVertex` from `cClothSimVertices[GetVertexDataOffset(clothConstant) + SV_VertexID]`;
  position/normal/tangent/bitangent come from that structured buffer, only the UV comes from the IA
  buffer. `GetObjectColor`/`GetObjectDyeColor` unpack the low/high 16 bits of `clothConstant.x`,
  `GetAtlasIndex`/`GetDamage`/`GetNoTerrainAdapt` bits of `.y`, `GetObjectPositionY` is `asfloat(.z)`,
  and `GetVertexDataOffset` is `.w` (`:238-334`).
- `constants_cloth.fxh`: `cbCloth` (root CBV, b0 space0) =
  `float4x4 cClothWorldMtx[16]` (1024 B) + `uint4 cClothConstant[16]` (256 B); `ClothSimVertex` =
  `float3 Position; uint Normal, Tangent, Bitangent;` (24 B); `cClothSimVertices` is
  `StructuredBuffer<ClothSimVertex>` at `t0 space3`.
- Compiled RDEF bindings for `vsDefault`/`psDefault` (`SequenceCore --fxo-family cloth.fx --bindings`):
  `cbCloth` (b0s0), `cbPerContext` (b0s0, PS), `cClothSimVertices` (t0s3), `cLightClusterBuffer`
  (t0s3, PS), `cbMaterialCloth` (b0s2) + 4 texture SRVs in space2, plus the standard global tables
  (`cbPerFrame`, `cbCamera`, `cbScattering`, `cbShadow`, … in space1).
- `UnpackFloat3FromUint` (`:327-343`) defines the byte packing: `2 * (byte / 255) - 1` per component;
  the pass packs its tangent frame with `(v + 1) / 2 * 255`.

## 2. What changed in the viewer

| file | change |
|---|---|
| `ObjectConfig.cs` | `ObjectMaterial.ClothFields`: every scalar field of a `ShaderID 0` MATERIAL, by shipped name (the variant selector and the `cbMaterialCloth` writer read them) |
| `PropModels.cs`, `PropModels.PlacementLoad.cs` | `PropModel.ClothMaterial` for a non-decal `ShaderID 0` part |
| `Rendering/Dx12Viewer.ShippedCloth.cs` | the pass: compiled `cloth.fx` `Default`/`sbClothAlpha` PSO, `T2f` IA UV buffer, `cClothSimVertices` built from the mesh's rest vertices, per-instance `cbCloth` (world matrix + instance constant, slot 0), material table (`cbMaterialCloth` by RDEF name + 4 textures), global table, root bindings by RDEF name, one draw per instance |
| `Rendering/Dx12Viewer.Props.cs` | `CreateShippedCloth` after the model_pbr creation; the generic prop loop skips a part whose `ShippedCloth` was accepted |
| `Rendering/Dx12Viewer.Frame.cs` | draws the cloth pass after model_pbr in the opaque phase |
| `Rendering/Dx12Viewer.cs` | `PropGpuMesh.ShippedCloth`, disposal |
| `ViewerSwitches.cs` | `ISLAND_SHIPPED_CLOTH` (feature, default on); `=0` is the A/B arm |
| `PlacementGraphic.cs`, `ObjectConfigInspector.cs`, `IslandReferenceAudit.*` | the old "model shader / not implemented" text corrected: the compiled pass draws at rest, the simulation is the remaining omission |

The pass refuses (and reports `NF-CLOTH`) a part whose variant is missing, whose mesh has no geometry,
or whose material sets `LOGO_ATLAS_ENABLED` (the second UV set is not read by the mesh reader). It
derives the tangent frame from the triangle positions/UVs when the shipped cloth vertex format
(`P3f_N3b,T2f`) carries none, and reports that derivation (`RO-CLOTH cloth.tangent`).

## 3. Verification

- **Build:** 0 warnings, 0 errors. **Tests:** 696 passed, 0 failed, 0 skipped.
- **Gate:** `colony03_a03_01 --size 480x270 --debug-device` → exit 0, **0 `d3d12:` error lines**,
  `11 of 11 ShaderID 0 part(s)` accepted, `84 draw(s)` over 84 instances (11 parts: shipwreck, four
  tent variants, three wind catchers, shipwreck cloth, blue flag), `init.cloth` 1,488 ms.
- **A/B** (`ISLAND_SHIPPED_CLOTH=0` vs default, 480x270): **222 differing pixels** of 129,600, max
  channel delta 39, mean 0.97 over the differing pixels — the cloth is small at this camera, but the
  pass changes the frame. PNG sizes 204,713 (off) vs 204,706 (on).
- Cloth shadows are unchanged: the generic shadow pass still draws the rest mesh through the prop
  vertex path; `cloth.fx`'s `Obj2Shadow` technique is not run (next step).
- **The simulation is absent:** the pass runs on the mesh's authored rest pose, so flags/tents/sails
  do not move. Reported per run as `RO-CLOTH cloth.simulation`; the per-instance constant's object-Y,
  dye and damage fields are neutral identities (`cloth.constant`), and the tangent derivation is
  reported (`cloth.tangent`).

## 4. Reproduce

```
IslandViewer "<game>" colony03_a03_01 --screenshot on.png  --size 480x270 --debug-device
set ISLAND_SHIPPED_CLOTH=0
IslandViewer "<game>" colony03_a03_01 --screenshot off.png --size 480x270
```
