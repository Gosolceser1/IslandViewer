# Anno 117 FileDB schema set

Game: 117        Topic: readers / schema
Status: implemented 2026-11-14
Last verified: 2026-11-14 (all-island gates; see §7)
Supersedes: the "no schema ships for 117" statement in
`docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md` §6.6 and in `docs/anno117/READER-PLAN.md` §Phase C.
Superseded by: -

The six schema XMLs `src/IslandEditor.Formats/IslandEditor.Formats.FileDb.Schemas.Anno117Island.<Kind>.xml`
are compiled into `IslandEditor.Formats` exactly like the `Anno1800Island` ones. Every field in them is
measured on the shipped 117 install; nothing is inherited from 1800 because "1800 has a field with that
name".

## 1. Why it was the blocker for 117 loading

`FileDbSchemaLibrary.For(set, kind)` (`src/IslandEditor.Formats/FileDb/FileDbSchemaLibrary.cs:27-37`)
resolves an embedded resource named `IslandEditor.Formats.FileDb.Schemas.<set>.<kind>.xml` and throws
`FileDbFormatException` when it is missing. That call is on the ordinary island-load path, not only in
tooling:

| caller | kinds it asks for | when it runs |
|---|---|---|
| `IslandSceneLoader.Load` (`IslandSceneLoader.cs:68`) → `GameDataTree.Read` (`GameDataTree.cs:61`) → `ReadStaticPlacements` (`GameDataTree.cs:67`) | `GameData` | **every island load**, i.e. `--island-audit`, `--scene-capture`, the viewer and the bake |
| `IslandDump.TryXml` (`IslandDump.cs:160-176`, called at `:69` and `:115`) | `GameData`, `Rd3d`, `HeightPage`, `MeshPage` | `--dump-island` |
| `TypedDocument.Read` (`TypedDocument.cs:22`, called from `Program.cs:788/798` and `SequenceVerification.cs:49/62`) | `Rd3d`, `GameData` | the typed-field commands |
| `SessionXmlDecode` (`SessionXmlDecode.cs:112-115`, `:171-172`) | `MapTemplate`, `IslandInfo`, `GameData`, `Rd3d` | `--decode-xml` |

So the six kinds below are all reachable on a 117 install and all six are shipped. No other kind is
requested: `FileDbIslandCodec` (`FileDbIslandCodec.cs:26-29`) forwards whatever kind its caller names,
and its only callers construct it with `GameProfiles.Anno1800.FileDb` (`tools/RdaConsole/Program.cs:389`,
`:456`), so it adds no 117 kind.

Measured before the change (all 145 `.a7m`, `--island-audit`):

```
islands 145  audited 0  with findings 0  failed 145
FAILED …/celtic_island_3rdparty_pirate_01.a7m  FileDbFormatException: Aucun schéma FileDB GameData pour Anno117Island.
```

`FileDbDocument.Read` itself never needed a schema (it is schema-free and re-serialises the document
byte-for-byte), which is why the index/container work of `READER-PLAN.md` could pass while loading
still failed.

### Correction to the two stale statements

* `ANNO117-ISLAND-INVENTORY.md` §6.6 said `FileDbSchemaLibrary.For` "is only called from
  `FileDbIslandCodec.Decode`/`TypedDocument`/`IslandDump` (the `filedb`/dump tooling), not from
  `FileDbDocument.Read`, `IslandCatalog` or `IslandSceneLoader`". `IslandSceneLoader.Load` does reach it,
  through `GameDataTree.ReadStaticPlacements`. Corrected in place.
* `READER-PLAN.md` Phase C recorded `IslandSceneLoader.Load` as `SCENE OK` on 35/35. It cannot be: the
  loader throws before it returns while the schema is missing. That row was produced before
  `GameDataTree` decoded embedded placements through the schema. Corrected in place.

The 1800 schema set is also **not** a substitute, even though it types 117 bytes correctly (a temporary
`FileDbSchemaSet.Anno1800Island` on the 117 profile decodes `celtic_island_medium_01` to 43 sections,
536 nodes, 1,353 attributes and 41 placements): 117 has managers, containers and tags 1800 does not,
and keeping 1800's name on 117's documents would make the 117 schema drift silently.

## 2. The six kinds, and what each 117 document is

| kind | 117 document | shipped files measured |
|---|---|---|
| `GameData` | `gamedata.data`, FileDB v3 member of the `.a7m` RDA bundle | 145/145 bundles + 280 nested `AreaManagerData/None/Data` payloads |
| `Rd3d` | `rd3d.data`, the bundle's second member | 145/145 |
| `HeightPage` | `.ctt`: 8-byte `_CTT` + u32 size, then a zlib FileDB document | 50,548 pages, 0 decode failures |
| `MeshPage` | `.tmc`: a plain FileDB document | 33,802 pages, 0 decode failures |
| `IslandInfo` | `.a7minfo` | 145/145 |
| `MapTemplate` | `.a7tinfo` | 51/51 |

The 117 `.a7m` is an RDA "Resource File V2.2" bundle with exactly those two members
(`GameProfiles.Anno117.IslandFormats` = `GameIslandFormats(2, 1)`); 1800's `.a7m` is a FileDB container.
That difference is why the schema is per game and why `FileDbDocumentKind` is the only shared axis.

## 3. How the schema was authored (measurement, not copy)

1. **Enumerate.** For every island in the index, the two bundle members are read with
   `RdaArchive`/`FileDbDocument`; every nested `GameSessionManager/AreaManagerData/None/Data`
   attribute is decoded as its own FileDb document; every `.ctt`/`.tmc` page is inflated with the
   shipped `_CTT` rule (header 8 bytes, declared size must match) and decoded; every `.a7minfo` and
   `.a7tinfo` in the index is decoded. Each tag path and attribute path is accumulated with:
   occurrence count, minimum/maximum payload length, alignment to 1/2/4/8, all-bytes-in-{0,1},
   strict UTF-16 and UTF-8 round-trip over every value, and, for 4-byte payloads, how many elements
   read as finite floats, as floats in [-1,1], as integral floats, and as small integers.
2. **Filter the 1800 field list with those numbers.** A `<Field>` is kept only when the path occurs in
   the 117 population *and* every observed payload length is consistent with the declared width
   (exact for a scalar, a multiple for a `List`), or, for `Utf8`/`Utf16`, when every value decodes
   strictly and re-encodes to the same bytes. Everything else is dropped, which leaves the value hex on
   output; nothing is re-typed on the strength of a name.
3. **Add only what a loader consumes**, and type it by the same rules. Each addition is listed with its
   evidence in §4.3.
4. **Prove it structurally.** The schema is applied to every document and the document is re-encoded
   from the produced XML (`FileDbXmlConverter.FromXml` → `FileDbDocument.Write`); the bytes must come
   back identical. A type whose width does not match the payload cannot survive this: `FileDbField.Format`
   throws on a length that is not exactly one element (scalar) or not a multiple (list), and a text type
   throws when the bytes do not round-trip (`FileDbField.cs:66-88`, `:139-160`). §7.1 records the result.

   The round trip proves the type cannot reject or corrupt 117 bytes. It does **not** prove the
   interpretation (Int32 and Single are both 4 bytes and both round-trip), which is why the
   value-consistency numbers in step 1 are kept in the ledger below.

> Process note found while doing this: `dotnet build` on this tree can be *stale*. The build that
> produced the "145/145 PASS" measurement quoted in the hand-off had a `IslandEditor.Core.dll` older
> than the `GameProfiles.Anno117` source (the file had been restored with an old mtime), so the profile
> still pointed at `Anno1800Island` while the source said `Anno117Island`. Reproduce gate numbers with
> `dotnet build … --no-incremental`; without it the audit "passed" with no 117 schema present at all.

## 4. GameData

`gamedata.data` uses 1800's element vocabulary for the managers both games carry, plus 117-only
managers. The 1800 `GameData` schema declares 101 top-level fields and 138 fields inside the
`AreaManagerData/None/Data` document.

### 4.1 Kept: 59/101 top-level, 73/138 nested

Kept unchanged in name and type: `FileVersion`; `TerrainManager/{WorldSize, HeightMap/{Width,Height,HeightMap}}`;
`AreaIDs` grid; `AreaManagerData/None` (Int16 key) and `ByteCount` (Int32); `RegrowManager/TreeMap`;
`WorldManager/{Water, RiverGrid, EnvironmentGrid}`; `AnimalManager/*`; `CameraSequenceManager/*`;
`SeasonManager/{SeasonStartTime,SeasonEndTime}`; `SessionSettings/{GlobalAmbientName, VegetationPropSetName, PlayableArea}`;
the whole `AreaManagerData` placement payload for `AreaObjectManager/{EditorObject,GameObject,Prop}/objects/None/**`
(`guid`, `ID`, `ObjectFolderID`, `Position`, `Direction`, `Variation`, `Mesh/{Scale,Orientation,DyeColorDetail,Flags/flags,SequenceData/*}`,
`Prop/{Position,Rotation,Scale,Color}`, `BezierPath/Path/**`, `FeedbackController/*`, `ObjectGroupCollection/*`, …).

### 4.2 Dropped: 42 top-level + 65 nested

Three reasons, no others:

* **absent from all 145 documents** — the 1800-only managers and the fields 117 moved:
  `SpawnAreaPoints/**` (8 fields; 117's spawn is `ObjectSpawnManager`),
  `SessionCameraManager/EditorSavedCameraStates/**` (9; 117 has `CameraManager`),
  `SessionSoundManager/AmbientMoodSoundHandler/AmbientMoodGrid/**` (4),
  `WorldManager/StreetMap/**` (22; 117 has no street map), `WorldManager/AirBlockerGrid/**` (3),
  `SelectionManager/SelectionGroupController/**` (1), `AreaIDs/val` (1),
  `SessionSettings/{HasAirGrid,TimeOfDay}` (2), and in the payload `River/{Turbidity,WaterColor}`,
  `Mesh/DyeColor`, `Walking/**` (12), `CommandQueue/**` (9), `Monument/**` (2), `Residence7/**` (2),
  `ParticipantID/id`, `QuestObject/**`, `Selection/**`, `SoundEmitter/**`, `AmbientMoodProvider/**`,
  `BirdFlock/**`, `ModuleOwner/**`, `ItemContainer/**`, `LoadingPier/LoadingPierDummies/**`,
  `UpgradeList/**`, `BuildingModule/**`, `BuffFactory/**`, `Mesh/SequenceData/{CurrentSequenceID,IdleSequenceID}`
  (117 nests a `SequenceID` tag under them), `River/{RenderFlags,RenderOrder}` on `GameObject`
  (117 carries them on `EditorObject`), `Prop/DisablePropGridHandling`, and two
  `ObjectGroupFilterCollection` depths.
* **depth mismatch** — `BezierPath/Path/BezierCurve/None/{u0,w}` on `GameObject` (absent) and
  `BezierPath/Path/{PathColor,TangentScale}` (absent): 117's `GameObject` splines carry `p/i/o` only.
* **width mismatch** — none. Every 1800 field that 117 still carries has a payload the 1800 type
  accepts, which is the measurement fact the hand-off already had; the drops are all absence.

`PathColor` (Int32) is a good example of why absence matters more than width: 117's editor splines
carry colour in `ColorDeep`/`ColorShallow`/`ScatterColor` instead.

### 4.3 Added (39 paths, all nested, all consumed by a reader)

`GameDataTree` treats **every** child of `<AreaObjectManager>` as an object container
(`GameDataTree.cs:78-97`), so a container whose fields are untyped produces placements whose
`Position`/`Direction` are hex text and cannot be parsed (`ParsePosition` in
`IslandGeometryAudit.cs:650`).

| added path(s) | type | evidence |
|---|---|---|
| `AreaObjectManager/EditorOnlyObject/objects/None/{guid,ObjectFolderID,Variation,FeedbackController/CurrentSequence,ID,FeedbackController/SequenceStartTime,Mesh/SequenceData/CurrentSequenceStartTime}` | `Int32` / `Int64` | 382 objects; widths exact (`guid` 4, `ID` 8, `SequenceStartTime` 8); samples are small integers (`guid` `2C930000` = 37,668, `ObjectFolderID` `D6000000` = 214) |
| `…/EditorOnlyObject/…/{Position,Mesh/Orientation,Prop/Position,Prop/Rotation,Prop/Scale,Prop/Color}` | `Single` list | `Position` 12 B = 3 floats, `Orientation`/`Prop/Rotation`/`Prop/Color` 16 B, `Prop/Scale` 12 B; every element finite, positions inside the island grid (`D2C0E842` = 116.4 WS on a 256 WS island), `Orientation` a unit quaternion |
| `…/EditorOnlyObject/…/{Mesh/Scale}` | `Single` | 4 B, all finite, 0.3125–1.63 (50 values) |
| `…/EditorOnlyObject/…/{Mesh/DyeColorDetail}` | `UInt8` list | 4 B, sample `858585FF` (the 117 dye channel) |
| `…/EditorOnlyObject/…/{Mesh/Flags/flags,Prop/RenderFlags}` | `Int32` | 4 B, samples `01000000` = flag bit 24 |
| `AreaObjectManager/{EditorObject,EditorOnlyObject}/objects/None/DynamicVariation/ConfigFilename` | `Utf16` | 249,307 + 374 values, all even length (104..286 B), every value decodes strictly as UTF-16 and re-encodes to the same bytes; the sample reads `d\0a\0t\0a\0\\0b\0a\0s\0e…` |
| `…/EditorObject/objects/None/{Lake,River}/{ColorDeep,ColorShallow,ScatterColor}` | `Single` list | 12 B = 3 floats; samples are RGB floats (`C8C7473F` = 0.7803, `A5A4243F` = 0.6434); 100% finite |
| `…/EditorObject/objects/None/{Lake,River}/{AbsorptionShallow,AbsorptionSmoothness,ScatterStrength,ShallowDepth,ViewDepth,WaveIntensity}` | `Single` | 4 B; 100% finite; samples `00004040` = 3.0, `CDCC4C3E` = 0.2, `00002041` = 10.0 |
| `…/EditorObject/objects/None/River/MaxFoamDepth` | `Single` | 4 B, 151 values, all finite, `CDCCCC3D` = 0.1 |

These are 117's inland-water terms. `IslandWater.Read` (`IslandWater.cs:90-127`) asks for
`River|Lake/{WaterColor,Turbidity,RenderFlags,RenderOrder}` by name; 117 ships
`{ColorDeep,ColorShallow,ScatterColor}` and the depth/intensity scalars instead, so the reader prints
`NOT FOUND` for the two it wants until a water change maps them. Shipping the types here is the data
half of that work.

## 5. The other five kinds

| kind | 1800 fields | kept | dropped (all absent from 117) |
|---|---:|---:|---|
| `Rd3d` | 76 | 64 | `Terrain/SlushMap/**` (3), `Terrain/TintsMap/**` (3), `Terrain/AllNormalMapLevels/BaseTextureData/**` (3), `Terrain/TintMapWidth`, `Terrain/TintMapHeight`, `Terrain/NodeSizeWS` (2) |
| `IslandInfo` | 12 | 6 | `MapSize`, `ActiveMapRect`, `ObjectMetaInfo/SlotObjects/**` (4) |
| `MapTemplate` | 14 | 14 | — |
| `MeshPage` | 10 | 5 | `Meshes/map/None/GroundObjects/**` (5) |
| `HeightPage` | 8 | 8 | — |

Notes on the differences, each checked on the whole population:

* 117 `rd3d.data` has **no** `SlushMap` and no `TintsMap` (0/145, matching `GameProfiles.Anno117`
  `GameRd3dBlockMaps`), no base-texture level of the normal-map ladder, and no top-level
  `TintMapWidth`/`TintMapHeight`/`NodeSizeWS`: the same values sit at
  `Terrain/TintMapLevels/BaseTextureData/width|height` and `Terrain/Levels/None/NodeSizeWS`. The audit
  already reported `Terrain/TintMapWidth`/`Terrain/TintMapHeight` as absent fields on 145/145, so the
  drop changes no reader.
* 117 `.a7minfo` carries `ActiveMapGrid`, `MapSource/SourceMap` and `Version/VersionList` only; the
  island's `MapSize` is not in the document (it is derived from `GridWidth × UnitScale`).
* 117 mesh pages carry **no** `GroundObjects` array (0 of 33,802 pages); 1800 embeds placed ground
  objects per cluster. Nothing in `src/` reads that array through the schema.
* 117-only `rd3d` attributes stay untyped: `Terrain/MaxMeshLevel` (4 B), `Terrain/NumMaterialCoverageLevels`
  (1 B), `Terrain/NumUsedMatBitsMips` (4 B), `Terrain/UsedMaterialBits` (`Int32` list, 4 B aligned),
  `Terrain/CoarseDisplacementMap/{width,height,map}` (the `map` has odd lengths — 16,641 B and
  3,690,241 B — so it is one byte per cell, not the `Int16` the coarse height map uses; signedness is
  not provable from the samples, so it is hex). None is read through the schema; the terrain reader
  reads raw attributes.

## 6. What stays untyped, and why that is reported rather than guessed

Untyped paths still decode (as hex, `FileDbXmlConverter.cs:64`), so nothing throws; they are listed
here because "it decoded" is not "it is typed".

| path | payload | why it is not typed |
|---|---|---|
| `AreaObjectManager/*/objects/None/SkinGuid` | 4 B | every byte is 0 or 1 over 250,082 values, i.e. a 4-byte blob, not a number; 1800 leaves it hex too and `IslandAssetIndex` rejects a `SkinGuid` selection by design (`IslandAssetIndex.cs:206`) |
| `AreaObjectManager/*/objects/None/OwnerProfile` | 4 B | 99.998% small ints, but no reader and no shipped name for it |
| `…/Mesh/SequenceData/{CurrentSequenceID,IdleSequenceID}/SequenceID` | 4 B | 117 nests a tag where 1800 has a leaf; id semantics unproven |
| `…/EditorObject/objects/None/River/LavaFlowOffset` | 4 B × 5 | 5 values, 1 is non-finite read as `Single`, so `Single` is falsified; too few values to prove an integer type |
| `…/{River,Lake}/…` remaining scalars | 4 B | no reader consumes them |
| `SessionSettings/{NorthAmbientName,SouthAmbientName}` | 24 B | present on 1 island only; `ReadAmbient` asks for `GlobalAmbientName` |
| `TerrainManager/DisplacementHeightMap/**` | 4 B + 1 per cell | 117-only second height map; the readers ask for `TerrainManager/HeightMap` |
| `RegrowManager/ForestChunkMap/**`, `ObjectSpawnManager/**`, `AreaManager/**`, `WeatherManager/**`, `VolcanoEruptionManager/**`, `SeasonManager/{CurrentSeason,NextSeason,UsedSeasons,ActiveSeason*}` | mixed | 117-only session managers; `GameDataTree` exposes them as sections without typing them |
| `MapTemplate/{EnlargementOffset,IslandShift,InitialPlayableArea,IsEnlargedTemplate}`, `TemplateElement/Element/{Locked,IslandSize/value/id,RandomIslandConfig/value/TypePerConstructionArea/**}` | mixed | 117-only template fields; no reader |
| `IslandInfo/{AreaIndexes,AreaTiles,MapSource/SourceLayerGridName,MapSource/SourceLayerGridUUID,ObjectMetaInfo/RandomSlotObjects/**,ObjectMetaInfo/StartCoastDirection/value}`, `ActiveMapGrid`'s 117 layout | mixed | 117-only island-info fields; no reader |

## 7. Validation

### 7.1 The schema describes the bytes (whole population)

Every document of every kind is decoded to XML through the new schema and re-encoded from that XML;
the requirement is byte-identical output and an empty patch report. A wrong width cannot pass this
(`FileDbField.Format` throws), so it is a type check rather than "it did not throw". Result — 0 failures:

| kind | documents | round-tripped byte-identical |
|---|---:|---:|
| `GameData` | 145 | 145 |
| `Rd3d` | 145 | 145 |
| `IslandInfo` | 145 | 145 |
| `MapTemplate` | 51 | 51 |
| `HeightPage` | 50,548 | 50,548 |
| `MeshPage` | 33,802 | 33,802 |

### 7.2 The island audit

`SequenceCore --island-audit "<117>" out.csv`:

| | islands | audited | with findings | failed |
|---|---:|---:|---:|---:|
| before | 145 | 0 | 0 | **145** — every one `Aucun schéma FileDB GameData pour Anno117Island` |
| after | 145 | **145** | **0** | **0** |

The CSV (`%TEMP%\opencode\audit117-after.csv`) carries 285,059 placement records over 139 islands
(6 deco/quadrant islands ship empty `objects` arrays — measured by dumping `celtic_island_deco_07`,
whose five containers `GameObject`, `NaturePreset`, `EditorObject`, `EditorOnlyObject`, `Prop` all
have a zero-length `objects`), `outsideExtent` 0 and `vertexBandFailures` 0 on all 145, mesh and tint
pages non-zero on all 145, and all 13 world-size classes (64…960 WS) present. The `missingFields`
column is `Terrain/TintMapWidth; Terrain/TintMapHeight` on 145/145 — the two 117 genuinely does not
carry, reported rather than defaulted.

### 7.3 Scene capture

`--scene-capture`, one island per world size (the placement block is the schema's consumer; terrain,
mesh and tint page counts come from the same load):

| island | WS | sections | nodes | attributes | placements | splines | terrain / mesh / tint pages | prop files / instances |
|---|---:|---:|---:|---:|---:|---:|---|---|
| `celtic_island_medium_01` | 256 | 43 | 536 | 1,353 | 41 | 10 | 281 / 90 / 206 | 64 / 3,853 |
| `egypt_dlc_03_valley_deco_12` | 320 | 44 | 563 | 1,424 | 1,926 | 0 | 274 / 144 / 379 | 22 / 857 |
| `celtic_island_large_03` | 384 | 43 | 963 | 2,507 | 88 | 19 | 649 / 199 / 553 | 87 / 14,256 |
| `egypt_island_quadrant_01_x0_y0` | 960 | 44 | 4,240 | 14,854 | 32,490 | 46 | 3,737 / 1,215 / 4,810 | 108 / 102,276 |

Every placement of all four captures parses (0 unparsed), the position ranges sit inside
`[0, extent]` with 0 outside, the yaws span 0…2π, and the quaternions are unit — i.e. the added
`Position`/`Direction`/`Orientation` types are the ones the data uses, not merely 4-byte-compatible.

### 7.4 The 1800 regression

`docs/audit/ANNO117-SCHEMA-2026-11-14.md` records the before/after audit and frame evidence
(301/301 audited, 0 failed, 1 documented benchmark finding; audit CSV and 320×180 frame MD5
identical with and without the 117 schema set).

## 8. Not done here

* No 117 material/water/render change: `IslandWater` still asks for the 1800 names, and the viewer still
  refuses 117 with `NOT FOUND game.renderer` (`GameProfiles.Anno117` → `GameRendererKind.Deferred117`,
  forward renderer is 1800-only).
* No mod packaging for 117 (`GameModPackaging` stays null), so nothing writes a 117 document back.
* Not every 117-only field is typed; §6 is the list, and it stays printed as hex rather than guessed.
