# FileDBReader schemas — the authoritative document layouts

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Found locally, bundled with the installed VS Code extension
`jakobharder.anno-modding-tools-2.3.1`:

```
C:\Users\vadim\.vscode\extensions\jakobharder.anno-modding-tools-2.3.1\external\FileDBReader\FileFormats\
```

14 schemas: `a7tinfo.xml`, `ctt.xml`, `FcFile.xml`, `FcFile_2070.xml`, `infotip.xml`,
`infotip_117.xml`, `internalfiledbtest.xml`, `Island_Gamedata.xml`, `Island_Gamedata_V2.xml`,
`Island_RD3D.xml`, `listtest.xml`, `map_Gamedata.xml`, `rdp.xml`, `tmc.xml`.

These are community-maintained and they settle several things we had been inferring. Reading them
first would have saved work.

## `ctt.xml` — height page, and a real bug it exposed

```xml
<Default Type="Int32" />
<InternalCompression />
<Converts>
  <Convert Path="//Downsampled/map" Type="UInt16" Structure="List"/>
  <Convert Path="//Data/map"        Type="Byte"   Structure="List"/>
  <Convert Path="//ScaleFactor"     Type="Single" />
</Converts>
```

* `Downsampled/map` is **UInt16**, not Int16.
* `Data/map` is **Byte** — matches our decoder.
* `ScaleFactor` is **Single** — matches our finding that it is a float.
* `QuantBits` is not declared, so it stays the default Int32 — consistent.

**Bug found and fixed.** Our decoder read `Downsampled` as `short[]`. Shipped pages contain values
above 32767: page `3x5` of `moderate_3rdparty06_01` has range **31,535 … 37,847**. Read as int16,
37,847 becomes −27,689 and the reconstruction collapses.

| page | before (Int16) | after (UInt16) |
|---|---|---|
| `3x5` | reconstructed `-32768 … 1460` (garbage) | **`-1906 … 5636`** |
| `0x3` (all values < 32768) | `-2080 … -7` | `-2080 … -7` (unchanged) |

So the fix is targeted: only pages that reach above 0 world height were corrupted. The water page
is identical, which is why the earlier coarse-map proof still held.

## `tmc.xml` — mesh page

```xml
<Convert Path="//FileName"        Type="String" />
<Convert Path="//PositionsXZ"     Type="Single" Structure="List" />
<Convert Path="//RotationsY"      Type="Byte"   Structure="List" />
<Convert Path="//Coverages"       Type="Byte"   Structure="List" />
<Convert Path="//UsedMaterialBits" Type="Int32" />
<Convert Path="//Indices"         Type="Int16"  Structure="List" />
<Convert Path="//Vertices"        Type="Int16"  Structure="List" />
```

Confirms the 16-byte vertex is stored as an Int16 list, and gives the `GroundObjects` record shape
(`FileName`, `PositionsXZ`, `RotationsY`, `Coverages`).

## `Island_RD3D.xml` — the terrain document

```xml
<Convert Path="//*[not(self::Flags)]/map" Type="Int16" Structure="List"/>
<Convert Path="//FileNames/None"          Type="String" Encoding="UTF-16" />
<Convert Path="//MaterialSetFileName"     Type="String" Encoding="UTF-16" />
<Convert Path="//MaterialIDs2"            Type="Int32" Structure="List" />
<Convert Path="//MaterialAlphas2"         Type="Int32" Structure="List" />
<Convert Path="//UnitScale"               Type="Single" />
<Convert Path="//UsingSplitImageHeightMaps" Type="Boolean" />
<Convert Path="//AllNormalMapLevels/Levels/None/Flags/map" Type="Byte" Structure="List"/>
<Convert Path="//TintMapLevels/Levels/None/Flags/map"      Type="Byte" Structure="List"/>
<Convert Path="//AdaptTerrainHeight"      Type="Boolean" />
```

* Every `map` is Int16 **except** `Flags` maps, which are Byte — matches our decode.
* `MaterialSetFileName` is a UTF-16 string field that is simply **absent** on many islands, which is
  why 98 `moderate_*` islands fall back to `terra_01.xml`.
* `MaterialIDs2` / `MaterialAlphas2` are Int32 lists — the 5-bit packing is inside each word.

## `Island_Gamedata_V2.xml` — the island bundle

The largest schema (5,686 B, ~90 conversions). Relevant finds:

```xml
<Convert Path="//GlobalAmbientName"        Type="String" />
<Convert Path="//VegetationPropSetName"    Type="String" Encoding="UTF-8" />
<Convert Path="//HeightMap/HeightMap"      Type="UInt16" Structure="List" />
<Convert Path="//WorldSize"                Type="Int32"  Structure="List" />
<Convert Path="//PlayableArea"             Type="Int32"  Structure="List" />
<Convert Path="//AreaManagerData/None/Data" ... InternalCompression Version="1" />
<Convert Path="//Sequence/Name"            Type="String" Encoding="UTF-8"/>
<Convert Path="//AllKeyframes/None/None/Value" Type="Single"/>
<Convert Path="//AllKeyframes/None/None/TangentIn"  Type="Single" Structure="List"/>
<Convert Path="//AllKeyframes/None/None/TangentOut" Type="Single" Structure="List"/>
<Convert Path="//View/*"                   Type="Single" Structure="List"/>
<Convert Path="//Projection/NearClip"      Type="Single"/>
<Convert Path="//BreakableFirstLastTangents"    Type="Byte" Structure="List"/>
<Convert Path="//SameWeightFirstLastTangents"   Type="Byte" Structure="List"/>
```

Two things this resolves:

1. **There is a second 257 × 257 height map.** `GameSessionManager/TerrainManager/HeightMap` is
   `{Width, Height, HeightMap}` and the shipped attribute is **132,098 B = 66,049 uint16 = 257 × 257**.
2. **Camera sequences are in `gamedata.data`**, not a separate `.a6cam` we could not find:
   `Sequence/Name`, `AllKeyframes/…/Value`, `TangentIn`, `TangentOut`, `View/*`,
   `Projection/NearClip`, `BreakableFirstLastTangents`, `SameWeightFirstLastTangents`.

## The two height maps are not the same

Compared `moderate_3rdparty06_01`:

| | |
|---|---|
| `gamedata` `TerrainManager/HeightMap` | 66,049 uint16 |
| `rd3d` `Terrain/CoarseHeightMap/map` | 66,049 uint16 |
| identical bytes | **no** |
| differing samples | 66,023 of 66,049 |
| delta histogram | 1025 × 10,800, 1024 × 2,299, 1023 × 1,164, … range −2,538 … +2,048 |

So they are two different fields, not a copy. The `rd3d` one is the **runtime** source:
`CTerrainIsland::SerializeBinary` writes `Terrain/CoarseHeightMap` from `island+0x270`, and the mesh
matches it (`meshRaw − 32768 ≈ coarse`, deltas of −1, 0, −1, −42). The `gamedata` one is the
authoring/editable copy — which is exactly what an island editor would want to modify.

## Also confirmed

* `AreaManagerData/None/Data` is **internally compressed** (`CompressionVersion="1"`) — the manager
  payloads are not plain FileDB. The manager census reads all **44** managers per island
  (`MANAGERS-ALL.md`), but this compression is a separate layer worth revisiting.
* `GlobalAmbientName` and `VegetationPropSetName` are the two strings that select the ambient and
  vegetation documents — both already used by the viewer.
