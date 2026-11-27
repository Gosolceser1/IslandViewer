# What is inside `colony01_l_01` — the three session files, element by element

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Files (all decoded with FileDBReader 3.0.3 and its interpreters, `data/sessions/FileDBReader`):

| file | on disk | decoded | what it is |
|---|---:|---:|---|
| `colony01_l_01.a7te` | 24,031 B | 29,282 B | the editor level, **plain XML** |
| `colony01_l_01.a7tinfo` | 924 B | 13,626 B | the map template, FileDB → XML (`a7tinfo.xml`) |
| `colony01_l_01.a7t` | 172,515 B | 123,041,432 B | RDA v2.2 with one member, `gamedata.data`, FileDB → XML (`map_Gamedata.xml`) |

The `.a7t` is a container; the document inside it is the session. The `.a7te` and `.a7tinfo` are the
editor's two side-files for the same map. Every number below is read from these three files; the
interpretation says whether it is **PROVEN** (a shipped doc/interpreter/exe says so), **MEASURED**
(counted here) or **UNKNOWN**.

---

## 1. `a7te` — the editor level (11 element paths)

| element | count | value | meaning |
|---|---:|---|---|
| `AnnoEditorLevel` | 1 | — | root |
| `…/FileVersion` | 1 | `3` | editor-level file version |
| `…/Dimensions/X`, `/Z` | 1 | `1856`, `1856` | editable map size in cells |
| `…/ChunkSize/X`, `/Z` | 1 | `64`, `64` | one editor chunk = 64×64 cells |
| `…/Chunks/Column` | 29 | — | 29 chunk columns = `1856 / 64` exactly |
| `…/Chunks/Column/Chunk` | 841 | `0x0 … 28x28` | **all** 29×29 chunks present |

There is nothing else in the file. The editor level is the chunk bookkeeping for the editable grid;
it carries no terrain, no objects, no camera (**MEASURED**: only these 11 paths exist).

---

## 2. `a7tinfo` — the map template (16 element paths)

```xml
<Content><MapTemplate>
  <Size>1856 1856</Size>
  <PlayableArea>200 200 1656 1656</PlayableArea>
  <RandomlyPlacedThirdParties />
  <ElementCount>15</ElementCount>
  <TemplateElement> … ×15 … </TemplateElement>
</MapTemplate></Content>
```

| element | count | value | meaning |
|---|---:|---|---|
| `MapTemplate/Size` | 1 | `1856 1856` | map size in cells; the interpreter says it "can't just be changed", largest seen 2560 |
| `MapTemplate/PlayableArea` | 1 | `200 200 1656 1656` | playable rectangle `x0 y0 x1 y1`; 1456×1456 inside 1856 |
| `MapTemplate/RandomlyPlacedThirdParties` | 1 | empty | the fixed third-party list; empty here (the game randomizes them) |
| `MapTemplate/ElementCount` | 1 | `15` | number of `TemplateElement` |
| `TemplateElement` | 15 | — | one island/ship slot each |
| `…/ElementType` | 15 | `1` ×14, `2` ×1 | interpreter: `0` = load the specified island, `1` = randomize the island, `2` = ship position |
| `…/Element/Position` | 15 | `x y` pairs | lower-left corner of the island square |
| `…/Element/Size` | 10 | `Large` ×5, `Medium` ×5 | island size class |
| `…/Element/Difficulty` | 14 | empty | per-slot difficulty override; none set |
| `…/Element/Config` | 14 | — | the slot's type/difficulty selector |
| `…/Element/Config/Type/id` | 8 | `Starter` ×4, `ThirdParty` ×3, `Pirate` ×1 | interpreter enum: 0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate |
| `…/Element/Config/Difficulty` | 14 | empty | none set |

The 15 slots, in file order:

| # | ElementType | Position | Size | Type |
|---:|---:|---|---|---|
| 1 | 1 | 416 576 | Large | Starter |
| 2 | 1 | 1200 1232 | Large | — |
| 3 | 1 | 808 232 | Large | — |
| 4 | 1 | 1224 536 | Large | — |
| 5 | 1 | 272 1024 | Large | Starter |
| 6 | 1 | 1000 648 | — | ThirdParty |
| 7 | 1 | 216 760 | — | ThirdParty |
| 8 | 1 | 240 1432 | — | ThirdParty |
| 9 | 1 | 920 1424 | — | Pirate |
| 10 | 1 | 1272 240 | Medium | Starter |
| 11 | 1 | 288 264 | Medium | Starter |
| 12 | 1 | 696 1096 | Medium | — |
| 13 | 1 | 1000 944 | Medium | — |
| 14 | 1 | 1344 944 | Medium | — |
| 15 | 2 | 1616 1608 | — | — |

**What is absent is as important as what is present:** this template has **no `MapFilePath`, no
`IslandLabel`, no `Rotation90`, no `FertilityGuids`, no `MineSlotMapping`, no
`RandomIslandConfig`.** Those appear only in *campaign* templates (verified on
`campaign_chapter03_colony01`, which names
`data/sessions/islands/pool/colony01/colony01_3rdparty04_01/colony01_3rdparty04_01.a7m`,
`IslandLabel LaFortuneIsland`, `id ThirdParty`, `Difficulty Normal`). A pool template places islands
by **type selector**, not by path — which is why rule 12 of the port validator has to fall back to
the `RandomIsland` records for islands like this one.

---

## 3. `gamedata.data` — the session document (126 element paths)

Root: `Content/FileVersion` = **8**, then `Content/GameSessionManager` with 30+ managers.

### 3.1 Session settings and terrain

| element | value | meaning |
|---|---|---|
| `SessionSettings/GlobalAmbientName` | `south_america_caribic_01` | the ambient document stem (New World); the island reader resolves the same names |
| `SessionSettings/PlayableArea` | `200 200 1656 1656` | identical to the template's playable rectangle |
| `TerrainManager/WorldSize` | `1856 1856` | same size as the template and the editor level |
| `TerrainManager/HeightMap/Width`, `/Height` | `3713`, `3713` | 2 samples per cell + 1: `2·1856+1` — the same `cells·2+1` formula the island `CoarseHeightMap` uses |
| `TerrainManager/HeightMap/HeightMap` | **13,786,369** values, all `0` | `3713²`; ±? units; **the whole session floor is flat** |

### 3.2 The world grids (measured token counts)

| element | shape | values | meaning |
|---|---|---|---|
| `WorldManager/StreetMap/StreetID` | `x 1856`, `y 1856`, `val` **3,444,736** | all `0` | one street id per cell (`1856²`); none used |
| `WorldManager/StreetMap/VarMapData` | `SparseEnabled True`, `x/y 1856`, two `block`s (`mode True`, `x/y 16`, `default/None`; `mode False`) | — | sparse per-cell variant map: blocks of 16×16 cells, a default fill and an explicit block |
| `WorldManager/Water` | `x 1856`, `y 1856`, `bits` **430,592** | all `0` | bit grid, 1 bit per cell = `1856²/8` bytes |
| `WorldManager/RiverGrid` | `x 1856`, `y 1856`, `bits` **430,592** | all `0` | bit grid, no river cells on the session map |
| `WorldManager/EnvironmentGrid/EnvironmentGRid` | `x 464`, `y 464`, `val` **215,296** | all `0` | `(1856/4)²`: one environment value per 4×4 cells |
| `AreaIDs` | `x 1856`, `y 1856`, `val` **6,889,472** | exactly 3,444,736 × `2` and 3,444,736 × `0` | **two ints per cell** — every cell reads `(2, 0)`; the second component's meaning is UNKNOWN |
| `SpawnAreaPoints` | 32 `None` children: 16 empty, 16 with `m_XSize/m_YSize 1856`, empty `m_AreaPointGrid`, empty `m_AreaRect` | — | 16 spawn areas, each with the full map extent and no point list |
| `AreaManagerData` | 2 `None`: one with text `2`; one with `ByteCount 351` + `Data` | — | the embedded area-object document (see 3.3) |

### 3.3 The object document inside `AreaManagerData`

`AreaManagerData/None[1]/Data/Content/AreaObjectManager`:

| element | value | meaning |
|---|---|---|
| `GameObjectIDCounter`, `NonGameObjectIDCounter` | `0`, `0` | no ids handed out — nothing placed |
| `QueuedChangeGUID`, `QueuedDeletes` | empty | no pending edits |
| `ObjectGroupFilterCollection/Root/Filter/None/FolderID` | `1` | one folder filter |
| `ObjectGroupCollection/ObjectGroups` | empty | no groups |
| `GameObject/objects` | empty | **no game objects** |
| `NaturePreset/objects` | empty | no nature preset objects |
| `EditorObject/objects` | empty | no editor-only objects |

### 3.4 The managers that are empty

Every one of these exists and is empty (self-closing), i.e. the session has the manager but no
content for it:

`SessionRandomManager`, `MessageManager`, `GameObjectManager/GameObjectLabelMap`,
`SessionParticipantManager`, `IslandManager`, `SessionCoastManager`, `SessionEconomyManager`,
`DiscoveryManager`, `RegrowManager`, `SessionSoundManager/{AmbientMoodSoundHandler,EnvironmentHandler}`,
`PathManager`, `ActiveTradeManager`, `StreetOverlayManager`,
`SelectionManager/SelectionGroupController/StoredSelections`, `IncidentManager`,
`CameraSequenceManager`, `AIUnitManager`, `AIConstructionManager/PlannedSettlements`,
`AnimalManager`, `CSlotManager`, `VisitorManager`,
`ItemSessionManager/{ItemMap,ProductItem,SetBuffs,SessionBuffs,AreaBuffs}`, `MilitaryManager`,
`BlueprintManager`, `LoadingPierManager`, `SessionFreeAreaProductivityManager`,
`WorkforceTransferManager/ParticipantData`, `AreaManager`, `AreaLinks`.

### 3.5 Session camera

`SessionCameraManager/EditorSavedCameraStates` = **10** `None` entries, each

```xml
<View><From>100 100 0</From><Up>0 1 0</Up><Direction>-0.70710677 -0.70710677 0</Direction></View>
<Projection><Flags>1</Flags><NearClip>0.5</NearClip></Projection>
```

All ten are identical: the editor's default saved cameras, not a per-map view.

---

## 4. What this map actually is

Everything cross-checks to one picture: **`colony01_l_01` is an empty New World pool map.**

* 1856 × 1856 cells in all three files (`a7te` Dimensions, `a7tinfo` Size, `gamedata` WorldSize);
* playable rectangle 200,200 … 1656,1656;
* a flat session height field (`3713²` zeros), no water bits, no river cells, no street ids,
  no environment values, no game objects, no editor objects;
* the only real content is the **15 island slots** (10 Large/Medium + 5 untyped, one of them the
  ship position) and 16 empty spawn areas.

The islands themselves are separate `.a7m` bundles chosen by the type selectors at session start;
nothing about a specific island is stored in this map.

## 5. Size relations that hold exactly

| relation | value |
|---|---|
| `a7te` Dimensions = `a7tinfo` Size = `gamedata` WorldSize | 1856 |
| `a7te` chunks | `1856/64 = 29` columns → 29×29 = 841, all present |
| `HeightMap` edge | `2·1856+1 = 3713`, samples `3713² = 13,786,369` |
| `StreetID/val`, `AreaIDs` cells | `1856² = 3,444,736` |
| `AreaIDs/val` tokens | `2 × 3,444,736 = 6,889,472` (two ints per cell) |
| `Water/bits`, `RiverGrid/bits` | `1856²/8 = 430,592` bytes |
| `EnvironmentGRid` edge | `1856/4 = 464`, values `464² = 215,296` |

## 6. Provenance

* **PROVEN**: the three-file structure and the `MapTemplate` field meanings (FileDBReader wiki
  "Anno Fileformats: Map Templates" + its `a7tinfo.xml` interpreter comments); `ElementType`
  0/1/2 and `Config/Type/id` 0..4 enums (same interpreter); `Water`/`RiverGrid` as `x`/`y`/`bits`
  grids (island reader, `IslandWater.cs`); `GlobalAmbientName` resolving to an ambient document
  (`IslandSceneLoader.ReadAmbient`); `2·cells+1` height-map edge (island `SerializeBinary` formula).
* **MEASURED**: every count, every all-zero payload, the 15 slots, the 29×29 chunk list, the
  `(2, 0)` area-id pattern.
* **Not established:** what the second int of `AreaIDs/val` means — it is `0` in every cell of every
  map (measured, first int `2`); `m_AreaPointGrid`/`m_AreaRect` are empty in every map (measured);
  `HeightMap` values are `0` on this map, and the unit above zero is not established.

The population-wide definitions of every one of these paths are in
`docs/anno1800/island/SESSION-AUDIT-maps.md` (71 maps, no undefined path).
