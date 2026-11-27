# GroundObjects — the `.tmc` page's vegetation/decoration instances

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

This is the per-cluster grass/vegetation layer of an island. It lives inside every
`meshes/<lod>/<x>x<y>.tmc` page, under `Meshes/map/<cluster>/GroundObjects`, and it is the
layer that makes the ground look planted. The viewer reads it, appends the instances to the
prop scene, and draws them through the same prop pipeline as the `.prp` props.

**Source of truth: the retail `.rda` archives.** The viewer opens
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata\file.db` and reads the island's
`.tmc` entries through `ArchiveGameDataSource`; it never reads a pre-decoded XML. The decoded copy
under `reference/decoded/native-islands/…/meshes/2/0x0.xml` is used here **only** to verify the field counts
and types; the production path is the binary FileDB inside the `.rda`.

Verified against that decoded page and the decompiled reader
`IslandEditor.Formats/IslandEditor.Formats.Readers/MeshPageReader.cs`.

## Document shape

```xml
<Meshes>
  <width>32</width>
  <height>32</height>
  <map>
    <None>                                  <!-- one cluster -->
      <Indices>…</Indices>
      <Vertices>…</Vertices>
      <UsedMaterialBits>…</UsedMaterialBits>
      <GroundObjects>                       <!-- may be empty: <GroundObjects /> -->
        <None>                              <!-- one ObjectFileName batch -->
          <ID>33</ID>
          <FileName>data\graphics\props\terrain_props\vegetation\grass\grass_moderate_01.prp</FileName>
          <PositionsXZ>43 14 …</PositionsXZ>
          <RotationsY>106 …</RotationsY>
          <Coverages>39 …</Coverages>
        </None>
        <None>…</None>                      <!-- a second batch in the same cluster -->
      </GroundObjects>
    </None>
    <!-- width*height clusters -->
  </map>
</Meshes>
```

A cluster may carry **zero, one or several** `<None>` batches. Each batch names one `.prp` and
holds parallel arrays for every instance of that prop. The arrays are stored as **repeated
attributes** when they are long, so a reader must concatenate every attribute with the same name,
not take the first one.

## Fields

| element | stored type | count | engine meaning |
|---|---|---|---|
| `ID` | int32 | 1 per batch | the material-set `<ID>` the batch belongs to. On `terra_01.xml` the grass batches are ids `32,33,34,35,36,37,38,39,41`; id `33` is `grass_moderate_01.prp`. It links the batch to that material's `ObjectFileName`, and is the field `GroundObjectInstance.Id` carries. |
| `FileName` | UTF-16LE string | 1 per batch | the `.prp` prop descriptor the instances draw. Same path the material set's `ObjectFileName` names. |
| `PositionsXZ` | float2[] | **2 floats per instance** | world X and Z of the instance. The island's own world space (`Terrain/GridWidth · UnitScale` = 128 WS on `moderate_3rdparty06_01`). |
| `RotationsY` | byte[] | **1 byte per instance** | yaw in 0..255. The engine converts it with `GroundObjectYawRadians`: `PI * -2 * (clamp(v,0,255) / 256)` radians, i.e. a full turn over 256. |
| `Coverages` | byte[] | **1 byte per instance** | grass coverage 0..255. The engine carries it to the grass shader as `GroundBytes = (RotationByte, Coverage)`; it is the density/height input, not a transform. |

**Instance count = `min(PositionsXZ.Length / 8, RotationsY.Length, Coverages.Length)`.** The
shipped arrays agree on that count; a shorter array is a malformed batch, not a reason to
substitute a value.

Worked example, first batch of `meshes/2/0x0.xml`:

```
ID 33
FileName data\graphics\props\terrain_props\vegetation\grass\grass_moderate_01.prp
PositionsXZ 43 14          -> one instance at world (43, 14)
RotationsY  106            -> yaw = PI * -2 * 106/256 = -2.601 rad
Coverages   39             -> coverage 39/255 = 0.153
```

## How the engine places them

`ObjectSceneBuilder.Build` (decompiled) reads the `.tmc` pages, keeps the **finest LOD** that has
`GroundObjects`, and for every instance:

```csharp
Matrix4x4 world =
    Matrix4x4.CreateFromQuaternion(
        Quaternion.CreateFromAxisAngle(Vector3.UnitY,
            PreviewSceneReader.GroundObjectYawRadians(rotationByte)))
    * Matrix4x4.CreateTranslation(x, 0f, z);

new ObjectInstance(..., world, Vector4.One, AdaptTerrainHeight: true)
{
    GroundBytes = (rotationByte, coverage)
};
```

So the engine transform is `R_yaw · T(x, 0, z)`, the instance is forced to
`AdaptTerrainHeight`, and it is placed on `ObjectLayers.Grass` (or `Effects` when the `.prp` is
effects-only). The height is not in the record: the engine samples the terrain per vertex
(`AdjustToTerrainHeight`, `functions_terrain.fxh:295-303`).

## How the viewer reads it

`src/IslandEditor.Viewer/Terrain/Terrain.cs` walks every `Meshes/map/None/GroundObjects/None` node of the
finest page, concatenates the repeated attributes (`ConcatAttributes`), and decodes:

- `PositionsXZ` as little-endian `float32` pairs,
- `RotationsY` and `Coverages` as bytes,
- `instances = min(positions/8, rotations, coverages)`.

`src/IslandEditor.Viewer/App/Program.cs` (`AddGroundObjects`) appends each `.prp` to the prop scene's
file list and emits an `IslandPropInstance` with
`yaw = -2π · RotationByte / 256`, `Scale = (1,1,1)`, `AdaptTerrainHeight = true`.

The count is generic: no level, page, cluster or instance count is hardcoded, so every island's
own pages drive it. On `moderate_3rdparty06_01` the retail page has **502** instances over 4
`.prp` files (`grass_moderate_01/02/04`, `grass_reed_moderate_01`), and the viewer reports the
same 502 from the `.rda` bytes.

**Which LOD is read.** The engine keeps the finest LOD that has `GroundObjects`
(`ObjectSceneBuilder.GroundObjects` takes `list.Min()` of the LODs with ground objects). The
viewer builds only its finest mesh level (`TerrainBuilder.Build` breaks after `finestLevel`), so
it reads the `GroundObjects` of that same page. Coarser pages are not merged: the engine does not
merge them either, because they are the same instances at a lower resolution.

## What the viewer does not apply yet

- `Coverage`: the engine passes it to the grass shader (`GroundBytes.y`); the viewer has no
  shipped grass-shader reader for that uniform, so it draws the `.prp` mesh at scale 1 and prints
  the omission.
- `ID`: read for provenance but not consumed; the viewer resolves the `.prp` by `FileName`.
- Per-vertex terrain snap: the prop vertex shader displaces each vertex with the shipped
  `AdjustToTerrainHeight`, sampling the island's coarse height field at that vertex's own XZ. On top
  of that, `PropModels.AdaptInstancesToTerrainHeight` translates each flagged instance so its lowest
  local vertex sits at the terrain height at the instance origin — a viewer deviation printed as
  `RenderOmission` (the engine never moves the instance).

## All islands

The reader is page-driven, not island-driven: it reads whatever `GroundObjects` the loaded
island's finest `.tmc` page carries. The decoded corpus under
`reference/decoded/native-islands/*__interpreted_*.zip` holds the same structure for every island, so the
same code path applies without per-island constants.
