# Island bundle readers — partial-read audit

Game: both        Topic: audit
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

2026-11-10. Anno 1800 retail `maindata` (301 shipped `.a7m` bundles). Anno 117 is covered only
where its own documents measure it, because this build cannot open a 117 install (see §7).

Scope: the four readers that turn an island's shipped bytes into the viewer's data —
`.a7m` container, `gamedata.data`, `rd3d.data`, `.a7minfo` — checked for **partial reads**: a block
that is present in the file, that the reader skips or half-reads, and that no `RenderOmission` /
`NOT FOUND` line makes visible.

`src/` was not modified. The measuring tool is new and lives outside it: `tools/BundleCensus/`
(`Program.cs` objects + Bezier census, `BezierDetail.cs`, `Rd3dCensus.cs`, `MinInfoCensus.cs`,
`MemberCensus.cs`). It decodes with the project's own `FileDbDocument` + `FileDbXmlConverter` and
reads the reader's view through `GameDataTree.StaticPlacements` / `IslandWater` / `IslandCatalog`
themselves, so "file" and "reader" below are the same bytes seen twice, not two parsers.

## 0. What was run, and the result

| run | scope | result |
|---|---|---|
| `SequenceCore --island-audit "<1800>" <csv>` | 301 islands | **300 PASS, 1 FINDING, 0 failed** |
| `SequenceCore --island-data-audit "<1800>" <csv>` | 301 bundles, both FileDB members | **301 bundles, 0 failed**, 297 `gamedata` paths, 111 `rd3d` paths |
| `SequenceCore --water-audit "<1800>"` | 301 islands | **301 read, 0 failed**; all four grids on 301/301 |
| `BundleCensus --members` | 301 bundles | **301/301 exactly `gamedata.data + rd3d.data`**, 0 failed |
| `BundleCensus` (objects/Bezier) | 301 bundles | **0 failed, 0 island with an object-count mismatch**; 93,195 objects file = 93,195 reader |
| `BundleCensus --bezier` | 301 bundles | 3,125 curves / 29,150 points; 10 owners; 0 failed |
| `BundleCensus --rd3d` | 301 bundles | 111 paths, **1,462,127,919 B**, 0 failed |
| `BundleCensus --info` | 301 `.a7minfo` | **301 read, 0 unreadable**, 12 fields |

The single finding is the checked-in fixture, not a shipped island:
`data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` — `Terrain/MinMeshLevel`
and `Terrain/Levels/None/HasMeshArray` absent, substituted with 0 by the reader. That island is also
the only one of the 301 with the other level encoding (`Terrain/Levels/None/Nodes`, 136,539 node
records) and the only one without `MinYArray`/`MaxYArray`; it is a different generation of the level
document, and the audit already prints it as `FINDING`.

**There is no partial island.** 301 islands carry their bundle and all four water grids; every
object and every spline in every `gamedata.data` reaches the reader; every `rd3d.data` decodes.

Evidence files (regenerate with the commands above):
`%TEMP%\opencode\bundle-audit\{island-audit-1800.csv, islands.csv, paths-gamedata.tsv,
paths-rd3d.tsv, water-audit-1800.log}` and
`…\census-all\{objects-*.tsv, bezier-*.tsv, islands-objects.csv}`,
`…\bezier\{bezier-owners.tsv, bezier-islands.csv}`, `…\rd3d\rd3d-blocks.tsv`,
`…\info\a7minfo-fields.tsv`, `…\members\bundle-members.csv`.

One full `--dump-island` was also exercised end to end (`moderate_l_01_river_01`: 2 members, 603
pages, 522 tint textures, 645.8 MB) to confirm the page/height/mesh dump path still produces
documents for that island. The population gates above read the same documents without writing the
194 GB of pages a 301-island dump would produce; that is a choice about disk, not about coverage.

## 1. `.a7m` container

| fact | measure | source |
|---|---|---|
| member set | `gamedata.data` + `rd3d.data` on **301/301**, nothing else | `BundleCensus --members` |
| the reader's assumption | reads exactly those two names, and nothing else | `IslandSceneLoader.cs:41-42`, `IslandDump.cs:56-80` |
| 93 extra `gamedata.data` entries in the archive-wide count | these are the 93 `.a7t` session-world archives (one `gamedata.data`, no `rd3d.data`), **not** extra bundle members | `island-files-1800.csv` (.a7t 93), `IslandFileAudit.cs:144` |

No partial read at this level. The container is fully accounted for.

## 2. `gamedata.data` — the placed-object document

### 2.1 Measure

`AreaManagerData/None/Data/Content/AreaObjectManager/<container>/objects/None` on 301 islands:

| container | islands | objects |
|---|---:|---:|
| `GameObject` | 254 | 57,757 |
| `EditorObject` | 238 | 14,260 |
| `Prop` | 35 | 21,178 |
| **total** | **281** islands with objects (20 have none) | **93,195** |

The reader walks **every** container, not just `GameObject` — `GameDataTree.cs:93-97`. That matters:
reading only `GameObject` (the earlier behaviour noted at `GameDataTree.cs:90-92`) drops the
`EditorObject` layer, and every water path on the population except 15 `River` objects is an
`EditorObject` child — measured: `CoastLine` 369/369 and `Lake` 6/6 under `EditorObject`, `River`
521/536 under `EditorObject` (`water-audit`). On `moderate_l_01_river_01` all 8 water paths (5
`River`, 3 `CoastLine`) are `EditorObject` and the 24 `GameObject` paths carry no water child.

**Every element is preserved.** 279 distinct element names, 376 distinct relative paths under an
object; the reader's `AreaObjectDataNode` tree (`GameDataTree.cs:130-134`) reports the same island
count and the same occurrence count for **all 279** names — the census writes both columns and there
is no name where `reader_occurrences != occurrences`. So the partial read is not in the tree; it is
in what the tree is used for.

### 2.2 What the reader actually maps

`AreaObjectPlacement` (`AreaObjectPlacement.cs:9-23`) projects 14 fields out of that tree, and the
consumers use a subset:

| element | islands | occurrences | in the tree | projected to a typed field | consumed |
|---|---:|---:|---|---|---|
| `guid` | 281 | 93,195 | yes | `Guid` (`GameDataTree.cs:112`) | `IslandAssetIndex.cs:202-212`, `IslandPlacementAssets.cs:75-102` |
| `ID` | 281 | 93,195 | yes | — | no |
| `ObjectFolderID` | 268 | 61,511 | yes | `ObjectFolderId` (`:113`) | no |
| `Position` | 281 | 93,195 | yes | `Position` (`:114`) | `IslandPlacementAssets.cs:448` |
| `Prop/Position` (override) | 49 | 21,804 | yes | wins over `:114` | yes |
| `Direction` | 273 | 79,290 | yes | `Direction` (`:115`) | scalar yaw, `IslandPlacementAssets.cs:454-457` |
| `Variation` | 259 | 47,840 | yes | `Variation` + `Variations` (`:116-117`) | `IslandAssetIndex.cs:250-257` |
| `SkinGuid` | — | — | yes | `SkinGuids` (`:118`) | only "not resolved", `IslandAssetIndex.cs:206-208` |
| `Mesh/Scale` | 259 | 24,009 | yes | `Scale` (`:120`) | `IslandPlacementAssets.cs:482` |
| `Prop/Scale` (override) | 49 | 21,804 | yes | wins over `:120` | yes |
| `Mesh/Orientation` | 281 | 71,391 | yes | `Orientation` (`:121`) | quaternion, `:498` |
| `Prop/{Position,Rotation,Scale,Color}` | 49 | ≈21,800 each | yes | overrides `:114,120,121,122` | yes |
| `Mesh/DyeColorDetail` | 228 | 30,612 | yes | `DyeColorDetail` (`:123`) | colour fallback `:513-514` |
| `Prop/Color` | 49 | 21,804 | yes | `Color` (`:122`) | wins over `DyeColorDetail` `:513` |
| `DynamicVariation/ConfigFilename` | 2 | 2 | yes | `ConfigFilename` (`:125`) | asset resolution `:102` |
| `ParticipantID/id` | 281 | 92,211 (984 objects have none) | yes | — | **no** |
| `Selection/Detected`, `Blocking`, `QuestObject`, `QuestIDs`, `Mesh/Conditions` | 45-245 | 9,347-37,019 | yes | — | no (gameplay) |
| `SoundEmitter` | 161 | 34,518 | yes | — | no (no audio pass) |
| `Building`, `Residence7`, `ProductionState`, `Factory7`, … | 179 | 18,305 / … | yes | — | no (simulation state) |
| `Mesh/Flags`, `Mesh/Flags/flags`, `Prop/RenderFlags`, `River/RenderFlags` | 281 / 281 / 26 / 80 | 71,391 / 71,360 / 5,464 / 306 | yes | — | **no** |
| `BezierPath/Path/...` | 167 | 3,125 | yes | `IslandWater` only | see §5 |
| `River` / `Lake` / `CoastLine` + `River/WaterColor` | 114 / 6 / 159 | 536 / 6 / 369 (+515 colour) | yes | `WaterSpline.Kind/WaterColor` | printed, not drawn |
| `ItemContainer/KamikazeDecal` | 7 | 21 | yes | — | no |
| `Infolayer/Icons`, `AmbientMoodProvider`, `SaturationTracker`, `FeedbackController`, `Upgrade*`, `AttachObject`, `Walking`, `AreaExtents`, … | — | — | yes | — | no |

Specific names the task asks about, measured:

- **`ParticipantID`** — present on 92,211 of 93,195 objects (`ParticipantID/id`); carried, never read.
- **`Direction`** — 79,290 objects; read as a scalar yaw only (`IslandPlacementAssets.cs:454`).
- **`Orientation`** — 71,391; read as the mesh quaternion.
- **`Scale`** — 24,009 `Mesh/Scale` + 21,804 `Prop/Scale`; both read, the prop one wins.
- **decal nodes** — no decal node exists under a placed object. The only name containing `Decal` in
  the whole 279-name set is `ItemContainer/KamikazeDecal` (21 occurrences, 7 islands), a gameplay
  item field. Decals as *placements* are `effects/decals` configs (35 placements, 3 islands,
  `docs/audit/PLACEMENT-SCAN-2026-11-08.md`), resolved through `ConfigFilename`/GUID like any prop.
- **cloth nodes** — **none**. Scan: 279 distinct names under 93,195 objects, case-insensitive
  substring `cloth` → 0 hits in any element name.

### 2.3 Verdict for `gamedata.data`

No data loss at the document level, and no invented structure. The gap is the opposite kind: a large
part of the tree is carried and never consulted, without a line saying so. The ones that could
change what a frame looks like are the per-object render flags — `Mesh/Flags` (281 islands, 71,391),
`Mesh/Flags/flags` (71,360), `Prop/RenderFlags` (26, 5,464), `River/RenderFlags` (80, 306),
`River/RenderOrder` (76, 350), `Prop/DisablePropGridHandling` (29, 11,754) — and `Building` (179,
18,305), which carries the module/residence state an object is drawn from. `ParticipantID` (92,211)
is the other one the engine uses, for ownership colour. (`QuestObject/ObjectWasVisible` and
`QuestObject/OverwriteVisualParticipant` are quest state, not scene visibility — checked, not
assumed.)

## 3. `rd3d.data` — per-block coverage

111 paths, 1,462,127,919 B of payload across 301 islands (`rd3d-blocks.tsv`). Reference for the
"read" column: `IslandSceneLoader.ReadHeader` (`:157-176`), `ReadMaterialMap` (`:195-205`),
`ReadTintPages` (`:207-227`), `FlagPages` (`:671-695`), `MeshPages` (`:698-727`), `ReadPropGrid`
(`:237-281`), `TerrainHeader.Read`/`ReadHeightArrays` (`TerrainHeader.cs:134-213`),
`TerrainGritMap.Load` (`TerrainGritMap.cs:185-272`), `IslandWater` (`IslandWater.cs:47-56`),
`HeightFieldCheck.cs:61`, `PropTerrainHeight.cs:141`.

### 3.1 Read

| block | islands | payload | read at | consumed by |
|---|---:|---:|---|---|
| `Terrain/GridWidth`, `GridHeight` | 301 | 2.4 kB | `IslandSceneLoader.cs:160-161`, `TerrainHeader.cs:140-141` | world extent |
| `Terrain/NodeSize`, `PageSize`, `UnitScale` | 301 | 3.6 kB | `:168-172` | page/LOD math |
| `Terrain/MaterialMapWidth`, `MaterialMapHeight`, `MaterialIDBlockSize` | 301 | 3.6 kB | `:162-164`, default `:183-193` | `TerrainMaterialMap` |
| `Terrain/MaterialIDs2`, `MaterialAlphas2` | 301 | **74.6 MB + 298.3 MB** | `:202-203` | `TerrainMaterialMap.cs:229` |
| `Terrain/TintMapWidth`, `TintMapHeight`, `TintPageSize` | 301 | 3.6 kB | `:165-167` | tint page geometry |
| `Terrain/MinMeshLevel`, `NodesPerMeshCluster` | 300 / 301 | 2.4 kB | `:170-171` | LOD choice / page grid |
| `Terrain/HeightPageBorderTexels` | 301 | 1.2 kB | `:174` | `TerrainHeader.cs:58-66` |
| `Terrain/MaterialSetFileName` | **203** | 21.5 kB | `:175`, `ReadMaterialSet :560-589` | 98 islands fall back to the profile's set |
| `Terrain/Version` | 301 | 1.2 kB | `TerrainHeader.cs:139` | engine gate `== 2` |
| `Terrain/Levels/None/{LevelSizeX,LevelSizeZ,NodeSizeWS}` | 301 (2,665 nodes) | 32 kB | `TerrainHeader.cs:155-166` | LOD ladder, `TerrainBuilder.BuildState.cs:78-81` |
| `Terrain/Levels/None/HasMeshArray/{bits,x,y}` | 300 (2,655) | 3.1 MB | `TerrainHeader.cs:169-174`, `MeshPages :705-707` | mesh page set |
| `Terrain/Levels/None/{MinYArray,MaxYArray}` | 300 (2,655) | 98.9 MB | `TerrainHeader.cs:183-213` | node bounds |
| `Terrain/AllNormalMapLevels/Levels/None/Flags` | 301 (1,461) | 97.6 kB | `IslandSceneLoader.cs:48` | height page set |
| `Terrain/TintMapLevels/Levels/None/Flags` | 301 (1,461) | 97.6 kB | `:209` | tint page set |
| `Terrain/CoarseHeightMap` | 301 | 149.7 MB | `HeightFieldCheck.cs:61`, `PropTerrainHeight.cs:141` | prop heights + height cross-check |
| `Terrain/GritMap2` + `GritMapWidth/Height` | 301 | 74.6 MB | `TerrainGritMap.cs:204-208` | grit/cliff mask |
| `PropGrid/FileNames/None` + `Instances/None/*` | 287 | 133.7 MB | `:239-272` | props |
| `WaterInfos` | 301 | 18.6 MB | `IslandWater.cs:45,50` | uploaded as `cWaterInfoMap` (`Dx12Viewer.Terrain.cs:513-575`) |
| `WaterFlow` | 301 | 18.6 MB | `IslandWater.cs:51` | **read, never used** (only printed, `Program.Viewer.cs:341`) |

### 3.2 Present on all 301 islands, read by nothing

| block | bytes total | note |
|---|---:|---|
| `Terrain/AllNormalMapLevels/BaseTextureData/{width,height,map}` | **149,127,168** | the base normal map; normals are instead approximated from the `.ctt` pages (`ISLAND-READER-CHAIN.md:173-184`) |
| `Terrain/TintMapLevels/BaseTextureData/*` | **149,127,168** | base tint raster |
| `Terrain/TintsMap/*` | **149,127,168** | a second tint raster of the same size; same leading values as `TintMapLevels/BaseTextureData/map` on `moderate_l_01_river_01`, different content after it — relationship **UNKNOWN** |
| `Terrain/SlushMap/*` | 37,281,792 | named in the profile's `GameRd3dBlockMaps` only for a provenance `words_per_block` declaration (`GameProfiles.cs:61-63`); never parsed |
| `Terrain/ActiveMap/{x,y,bits}` | 54,048 | nothing decodes the bits: `ActiveMapGridMaskCodec` (which takes an already-decoded mask) has **no caller** anywhere in `src/`; only a comment names the block (`ActiveMapGridMaskCodec.cs:11`) |

≈ **484 MB of 1,462 MB (33 %)** of the island header payload is present on every island and read by
nothing, and **no run prints a line for any of it**. That is the single largest partial read in the
bundle. The project model even carries a flag named after one of them,
`IslandProject.PreserveManualGlobalTintBaseTextureData` (`IslandProject.cs:59`) — declared, and read
or written by nothing.

### 3.3 Present on a few islands, read by nothing

| block | islands | bytes | note |
|---|---:|---:|---|
| `Terrain/Levels/None/Nodes/*` (`MinY`,`MaxY`,`HasMesh`,`l`,`x`,`z`) | **1** (benchmark) | 1.7 MB | the node tree the engine reads at `0x141de0c00` (`ISLAND-READER-CHAIN.md:88-91`); the other 300 islands use the array encoding instead |
| `Terrain/Flags` | 3 | 12 | unread |
| `Terrain/Levels/None/Version` | 300 | 1.2 kB | unread |
| `Terrain/NodeSizeWS` (top level) | 301 | 1.2 kB | unread — only the per-level `NodeSizeWS` is used (`IslandSceneLoader.cs:64`, `TerrainHeader.cs:163`) |

`Terrain/UsingSplitImageHeightMaps` (301 islands, 301 B) is in a third state: it is read into
`IslandSceneHeader` (`IslandSceneLoader.cs:173`) and consumed by nothing — the header carries a flag
the render path never asks for.

`Terrain/GritMap2/map` length = `blocks × 16 B` on every island, decoded as BC5 by the repository's
own `DdsTexture` (`TerrainGritMap.cs:33-44,281-289`); `GritMapWidth/Height` are the declared texel
grid, so nothing there is typed in.

### 3.4 Where a structure is assumed rather than proven

| assumption | where | status |
|---|---|---|
| `HasMeshArray/bits` is LSB-first (`byte = node>>3`, `bit = node&7`) | `IslandSceneLoader.cs:717-723` | **consistent, not proven.** The declared page grid (`meshDeclared` vs `meshPages`, `meshGridOk`) agrees on 300/300 islands (`--island-audit`); no engine instruction was read for the bit order, so the agreement is evidence, not proof. |
| `Terrain/Levels/None` document order = LOD index | `TerrainHeader.cs:154-166` | **consistent, not proven**: the `LevelSizeX·NodeSizeWS` ladder is 1:2:4 … on 301/301 (`levelGridOk`), which fixes the order for these files. |
| one `Flags/map`+`width`+`height` per level entry, levels in document order | `IslandSceneLoader.cs:673-693` | consistent on 301/301 (`heightGridOk`/`tintGridOk`); order not proven independently. |
| `PropGrid/Instances/None/Index` is Int32 | `IslandSceneLoader.cs:24-25,254-256` | **proven** by the shipped interpreter schema `<Default Type="Int32"/>` (`reference/decoded/native-islands/tools/IslandFormats-46.182/Island_RD3D.xml:3`) and `0x141f366f7`. |
| `CoarseHeightMap/map` is Int16 | `HeightFieldCheck.cs:294`, schema line `//*[not(self::Flags)]/map` | **proven** by the same schema (`Island_RD3D.xml:8`) and by the height cross-check. |
| `WaterInfos` cell = 4 raw bytes, RGBA8 | `IslandWater.cs:20-26` | **measured/proven**: payload = `w·h·4` on 301/301 (`water-audit`), engine copies the cell unchanged and uses format id 6 (`0x141d191a3`, `0x141d19444`). |
| `TintsMap` vs `TintMapLevels/BaseTextureData`: same raster? | — | **UNKNOWN** (see §3.2). |

## 4. `.a7minfo` — fields present vs read

301 documents, 0 unreadable, **12 fields** (`a7minfo-fields.tsv`).

| field | islands | occurrences | value in file | read by `IslandCatalog` |
|---|---:|---:|---|---|
| `MapSize` | **0** | 0 | — | **yes, at `IslandCatalog.cs:80-82`** → silently 0,0 |
| `ActiveMapGrid/x`, `ActiveMapGrid/y` | 301 | 301 | 16, 32, 96 … | yes, `:83-85` |
| `ActiveMapGrid/bits` | 301 | 301 | 32–1,152 B | **no** |
| `MapSource/SourceMap` | 301 | 301 | UTF-16 `.a7me` path | yes, `:99-102` |
| `MapSource/SourceLayerGridUUID` | 43 | 43 | 36-char GUID string | **no** |
| `MapSource/SourceLayerGridName` | 43 | 43 | 8 B; reads as an int64 (`3544437851673749874`), though the schema declares it `String/UTF-8` | **no** |
| `Version/VersionList/None/FileTypeName` | 301 | 2,709 | `EditorFile`, `SessionSettings`, `CameraSequences`, … | yes, `:87-98` (stops at the first `EditorFile`) |
| `Version/VersionList/None/FileVersion` | 301 | 2,709 | 1..15 | yes (same node) |
| `ObjectMetaInfo/SlotObjects/None/None/{ObjectGuid,ObjectId,Position}` | 153 | 5,809 | 4 / 8 / 12 B | **no** |
| `ObjectMetaInfo/SlotObjects/None/value/id` | 153 | 417 | Int16 | **no** |
| `ActiveMapRect` (declared in `a7minfo.xml`) | 0 | 0 | — | not read (declared by the schema, absent in the files) |

Two defects:

1. **`MapSize` does not exist in any shipped `.a7minfo`.** The doc comment at `IslandCatalog.cs:16-20`
   states it carries "two int32s, the island's world size (`128 128` on `moderate_3rdparty06_01`)";
   the reader then substitutes 0,0 without printing anything. Every consumer of
   `Entry.MapSizeX/MapSizeY` therefore shows `0x0 WS`: the island menu groups by it
   (`Win32Window.Islands.cs:43`), labels entries with it (`:68`, `:112`), `--names` prints it
   (`Program.FileCommands.cs:66`) and the viewer prints it (`Program.Viewer.cs:107`). The viewer's
   real world size comes from `GridWidth·UnitScale` and is correct; only the `.a7minfo`-derived copy
   is a silent zero. `IslandPortValidator.cs:119-130` already detects the absence and fails its
   rule 2 with "`.a7minfo MapSize absent`" — the catalog reader should do the same instead of
   returning 0.
2. **`ObjectMetaInfo/SlotObjects`** — 5,809 slot→object bindings on 153 islands (object GUID, 64-bit
   object id, position) — is not read, not reported. `ActiveMapGrid/bits` (301 islands — the same
   state as `Terrain/ActiveMap`: `ActiveMapGridMaskCodec` has no caller) and the two
   `SourceLayerGrid*` fields (43 islands) are in the same state.

## 5. Bezier point tags — census, and `d` / `u0`

### 5.1 What the reader takes

`IslandWater.ReadSplines` (`IslandWater.cs:90-127`) reads, per knot, `p` → `Position`, `i`/`o` →
`In`/`Out`, `w` → `Width` (`:114`). `BezierPath`/`Path`/`BezierCurve` structure is matched by name
(`:104`). `TangentScale`, `Minimum`, `Maximum` and `PathColor` are **not** read; `d` and `u0` are
**not** read.

### 5.2 Measure (301 islands, 3,125 paths, 3,125 curves, 29,150 points)

Per path (`bezier-path-children.tsv`):

| element | islands | occurrences |
|---|---:|---:|
| `Path/BezierCurve` | 167 | 3,125 |
| `Path/Minimum`, `Path/Maximum` | 167 | 3,125 each |
| `Path/TangentScale` | 143 | **1,813** (so **1,312 paths** carry none) |
| `Path/PathColor` | **1** | **1** |

`Closed`, `SegmentMinimum`, `SegmentThreshold` — **0 occurrences** anywhere in 1800 (measured over
all 3,125 paths). (117's shipped data also has 0, `docs/anno117/BEZIERPATH.md` §12.3.)

Per point (`bezier-point-tags.tsv`, `bezier-point-signatures.tsv`):

| tag | islands | occurrences | owner (asset GUID → template/name in `assets.xml`) | measured shape |
|---|---:|---:|---|---|
| `p` | 167 | 29,150 | all | 3 floats |
| `i` | 166 | 28,626 | all but 524 points | 3 floats |
| `o` | 166 | 28,626 | " | 3 floats |
| `w` | 113 | **8,357** | `1001608` `River` (8,217), `80066` "River as GameObject" (140) | 1 float, **[0.103, 184.85]**, mean 5.64 |
| `u0` | 113 | **8,340** | the same two Rivers | 3 floats, each component **[0, 8]**; means 1.50 / 3.35 / 1.46 |
| `d` | 159 | **2,968** | `1003910` `Coastline` — only | 2 floats, **\|d\| = 1.0000 on all 2,968**; components in [-1, 1] |

Point signatures:

| signature | points | islands |
|---|---:|---:|
| `p i o` | 17,738 | 154 |
| `p i o w u0` | 8,212 | 113 |
| `p i o d` | 2,659 | 155 |
| `p d` | 309 | 30 |
| `p w u0` | 128 | 7 |
| `p` | 87 | 6 |
| `p i o w` | 17 | 13 |

Cross-checks: 911 paths carry a water child (`River` 536, `CoastLine` 369, `Lake` 6) and 2,214 carry
none; the reader reports exactly 3,125 splines with 0 malformed knots, so `p` is a 3-float vector on
every one of the 29,150 points. 524 points have `p` but no `i`/`o` (tangents skipped as zeros on
write), 17 points have `w` without `u0`, none have `u0` without `w`.

Owner mapping was resolved from game data, not inferred from the tag names:
`data/config/export/main/asset/assets.xml` → `<Template>River</Template>` / `<Name>River</Name>` for
GUID 1001608; `<Template>Coastline</Template>` for 1003910; `<Template>Lake</Template>` for 1001607;
`<Template>BezierPath</Template>` for 1001475; `<Template>WorkAreaSlot</Template>` for 1000253,
100419, 618, 117742. This is the **same owner split as Anno 117** (`docs/anno117/BEZIERPATH.md`
§12.3: `w`/`u0` only on `River`, `d` only on `Coastline`, none on `WorkAreaSlot`/`Lake`) — measured
independently here; nothing is carried across from 117.

### 5.3 `d` and `u0` — what is known, and what is UNKNOWN

- **Typed by the shipped schema**: `Island_Gamedata_v3.xml:35` declares
  `//BezierPath/Path/BezierCurve/None/*` as `Single, Structure=List`, i.e. every point child is a
  float list. The component counts above are measured, not assumed: `d` is written with exactly 2
  values on 2,968 points, `u0` with exactly 3 on 8,340.
- **`d`** — a unit 2-component vector, present on every `Coastline` point and no other owner, almost
  always axis-aligned: `(1,0)` 898, `(0,-1)` 740, `(0,1)` 642, `(-1,0)` 488 — **93 % exactly
  axis-aligned, 99 % within 1e-5** — the rest are the same four directions carrying float noise
  (`-1 -4.37e-08`, `6.5e-07 -0.99999994`). **Meaning in 1800: UNKNOWN.** In 117 the same tag is also
  a unit 2-vector on `Coastline` and no code that reads it was found (`docs/anno117/BEZIERPATH.md`
  §12.3, "`d` — NOT FOUND"); that is a 117 result and is not transferred.
- **`u0`** — a 3-vector on `River` points, each component in [0, 8], always accompanied by `w`
  except on 17 points. **Meaning in 1800: UNKNOWN.** In 117 one consumer exists (the sampler
  `0x143c68550` lerps `[point+0x30]` between bracketing points and takes a horizontal heading); that
  is a 117 finding, cited only so nobody repeats the search blind in 1800.
- **`w`** — read by the viewer into `WaterKnot.Width` and used by nothing (the water pass draws the
  sea surface only — `RO-WATER`, `Program.Viewer.cs:350-353`).

## 6. Ranked fix list

Ranked by (1) a wrong value shown as a right one, (2) silent loss of shipped data, (3) completeness.

1. **`IslandCatalog` silent `MapSize` zero** — `IslandCatalog.cs:80-82`, comment `:16-20`. Present on
   0/301 islands; 0,0 is substituted with no line, and the island menu/CLI print `0x0 WS`
   (`Win32Window.Islands.cs:43,68,112`; `Program.FileCommands.cs:66`; `Program.Viewer.cs:107`).
   Make the field nullable, print one `NOT FOUND MapSize` per catalog read (or per island in
   `Trace`), and label the UI with `GridWidth·UnitScale`, which is already correct. *Cheapest fix in
   this report; removes a false statement from 301/301 islands.*
2. **`rd3d.data`: four unread base rasters, no omission line** — `AllNormalMapLevels/BaseTextureData`,
   `TintMapLevels/BaseTextureData`, `TintsMap`, `SlushMap` (≈ 484 MB, 33 % of the header payload, on
   301/301), plus `ActiveMap`, `Levels/None/Nodes` and top-level `NodeSizeWS`. Either consume them or
   print one `RenderOmission` per skipped block **with its byte size**, the way
   `Dx12Viewer.Terrain.cs:522` already does for a missing `WaterInfos`. Today a reader cannot tell
   from the log that a third of the shipped header payload was skipped — including both base normal
   and tint rasters, while normals are approximated from the `.ctt` pages.
3. **Bezier point tags `d` (2,968), `u0` (8,340) and path fields `TangentScale`/`Minimum`/`Maximum`/
   `PathColor` are dropped** — `IslandWater.cs:114`, `WaterKnot` `:208`. The spline is "read" but is
   not the shipped curve: 524 points have no stored tangents and 1,312 paths carry no `TangentScale`,
   so a consumer cannot tell "zero tangent" from "recompute from the scale". Carry the tags verbatim
   (do not interpret them: `d`/`u0` meaning is UNKNOWN, §5.3) and keep the interpretation gap
   explicit. The 117 reference record already reserves the slots
   (`IslandEditor.Core/Paths/BezierPath.cs:22-34`, `Extra0..Extra3`).
4. **`.a7minfo` `ObjectMetaInfo/SlotObjects` (5,809 records, 153 islands), `ActiveMapGrid/bits` (301)
   and `SourceLayerGrid*` (43) unread and unreported** — same treatment as 2: name them, then decide.
5. **`WaterFlow` read and never used** — `IslandWater.cs:51` fills `IslandWater.Flow`; nothing uploads
   it (`Dx12Viewer.Terrain.cs:513-575` binds `WaterInfos` only), and no omission says so. Either bind
   it or print it as skipped.
6. **`Terrain/UsingSplitImageHeightMaps` read into the header and never consumed** —
   `IslandSceneLoader.cs:173`; it changes how height maps are split in the engine (name only).
   Print it as an omission until a consumer exists.
7. **`MeshPages` returns an empty set when `NodesPerMeshCluster == 0`** —
   `IslandSceneLoader.cs:701-704`; no `NOT FOUND`, so a document that lost the field would render no
   mesh pages and report nothing. (`OrNeutral` at `:767-776` is the pattern to reuse.)
8. **Object-document render flags carried and never read** — `Mesh/Flags`, `Mesh/Flags/flags`,
   `Prop/RenderFlags`, `River/RenderFlags`, `River/RenderOrder`, `Prop/DisablePropGridHandling`,
   `Building`, `ParticipantID`. Not a defect by itself; it is the list to check before any "the prop
   looks different from the game" report.
9. **Benchmark fixture** — `MinMeshLevel`/`HasMeshArray` absent, 0 substituted, and the only island
   with the `Levels/None/Nodes` encoding. Already reported by `--island-audit` as `FINDING`; keep it
   out of the "shipped island" population without hiding it.

## 7. Anno 117

This build cannot open a 117 install: `GameId` has one value (`src/IslandEditor.Core/Games/GameId.cs`)
and `GameInstall.Detect` refuses the folder —

```
IOException: This folder does not hold the archives of any supported game (Anno 1800).
  at IslandEditor.Core.Games.GameInstall.Detect (GameInstall.cs:29)
  at IslandEditor.Sequence.IslandGeometryAudit.Run (IslandGeometryAudit.cs:130)
```

So no population gate was run on 117, and nothing in §1-§6 is a 117 claim. What 117's own documents
measure, and what this audit used only as a cross-check: 173 `.a7m` bundles, each with exactly
`gamedata.data` + `rd3d.data` (`docs/anno117/01-CONTAINER.md` §1b, 173/173 by byte budget), and the
same `BezierPath` point tags with the same owner split (`docs/anno117/BEZIERPATH.md` §12.3). The
1800 numbers above agree with both, measured independently.

## 8. UNKNOWN

- **`d` meaning** — unit 2-vector on `Coastline` only, exactly axis-aligned in 93 % of the 2,968
  samples; no consumer identified in 1800. (Recorded values, no interpretation.)
- **`u0` meaning** — 3-vector on `River` only, components in [0, 8]; no consumer identified in 1800.
- **`TintsMap` vs `TintMapLevels/BaseTextureData`** — same payload size on every island, same leading
  values on the one island compared, different content afterwards; whether they are one raster in two
  encodings or two rasters is not established.
- **`HasMeshArray` bit order** — LSB-first is what the reader assumes and what the declared page grid
  agrees with on 300 islands; no instruction read for the bit order.
- **`Terrain/Levels/None` document order = LOD index** — consistent on 301/301, not proven
  independently of the ladder check.
- **Whether 1800's load path recomputes Bezier tangents** (as 117's does at `0x142c907a0` →
  `0x14227e570`) — not established for 1800; it decides whether the 524 tangent-less points are zero
  tangents or a recompute.
- **`Terrain/Flags`** (3 islands) and **`Terrain/Levels/None/Version`** (300) — present, unread, and
  no shipped name or schema entry says what they hold.
- **`SlushMap` semantics** — the profile declares 4 words per block for provenance only
  (`GameProfiles.cs:23,58-63`); what the four words mean is not established.
- **`ObjectMetaInfo/SlotObjects`** — 5,809 records of (object GUID, 64-bit id, position) on 153
  islands; the binding they express (which slot object belongs to which building) is not decoded.
