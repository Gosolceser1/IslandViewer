# Anno 1800 — what the islands ship with, and what the loader drops (2026-11-26)

Game: **Anno 1800** only.

Method: every element path of every shipped island's `gamedata.data` and `rd3d.data` (301 islands, 0 failed;
`SequenceCore --island-data-audit`) joined with the data-name → exe index
(`readers/data/ANNO1800-DATA-EXE-INDEX.tsv`); each call site is mapped to its owning function through the exe's own
`.pdata` (`tools/annore/island_section_matrix.py`). "Viewer names it" is a string-literal search over `src/` — a
lead, not proof. Tables: `data/ANNO1800-ISLAND-SECTION-MATRIX-2026-11-26.tsv` (408 paths),
`data/ANNO1800-ISLAND-PATHS-{GAMEDATA,RD3D}-2026-11-26.tsv`.

## 1. Island sections the loader does not read (visible content)

| section | islands | exe owner(s) | content |
|---|---|---|---|
| `AnimalManager/HerdAreas`, `HerdGrid` | 301 | `0x140867fb0`, `0x1409063a0`, `0x140868cf0` | wild herds: per area BBox, CellsCount, RandomPoint, DangerPoints; the grid of herd cells (colony02_3rdparty10_01: 11 areas) |
| `IrrigationManager/m_StaticTileGrid` | 155 | `0x1408a5390`, `0x140909330` | 320×320 sparse tile grid, values along rivers (6 on colony02_3rdparty10_01) |
| `RegrowManager/TreeMap` | 301 | `0x1408d2f30` | tree regrowth bits |
| `WorldManager/StreetMap` | 301 | `0x1402b6720`, `0x14095b0a0` | street variant map |
| `WorldManager/EnvironmentGrid`, `RiverGrid`, `Water` | 301 | `0x14095dc70`, `0x1402922e0` | environment / river cells |
| `SpawnAreaPoints` | 301 | `0x141fc36d0` | spawn points |
| `SeasonManager`, `SessionSettings/TimeOfDay` | 94 / 28 | `0x1408d6a40`, `0x1423ebf30` | seasons, fixed time of day |
| rd3d `WaterFlow` | — | — | shipped river flow map (the viewer rebuilds one) |

The rest of the 198 unnamed paths are gameplay managers with no visual output (AI, trade, items, selection, sound).

## 2. Objects the islands place that are not drawn (third-party focus)

`colony02_3rdparty10_01`: 10,735 placements drawn, 421 not drawable, 1 missing. The 421 are:

- **Decal-only configs** (146 on this island): `gras_decal_3rdparty_01/02`, `gras_decal_green_3rdparty_01/02`,
  `sand_decal_01/02` (`<Type>Terrain`) and `cobblestone_decal_01`, `crack_decal_*`, `underwater_*`
  (`<Type>Terrain-Baked`, baked into the terrain textures by the engine). Letting them through (2026-11-26) drew
  them as opaque squares over the market — the decal pass does not blend by the diffuse alpha — so they are held
  back and printed by name until the decal pass blends. Third-party islands: 857 Terrain + 146 Terrain-Baked DECAL
  entries in placed configs.
- **Feedback objects** (`Template ThirdpartyFeedback`, e.g. `colony02_fb_11_goat_random`, `fb_01_patrol_single`,
  `fb_04_talk_groups`, `fb_19_stroll_*`, `fb_20_harvest_*`, `fb_12_patrol_soldier_*`): the `.cfg` holds only empty
  SEQUENCE stubs; the content is the sibling **`.fc`** feedback file (2,017 ship): a `DummyRoot` of named dummies
  (positions, orientations) and a `FeedbackDefinition` with the actor GUIDs (`GuidVariationList`), feedback loops and
  `SequenceDefinitions` (`DefaultState`: dummy, `SequenceID`, `Visible`; then walk/wait elements). Read and drawn
  as a still frame since 2026-11-26 (§2a); not animated.
- LIGHT configs and sound emitters (no mesh by design).

## 3. Engine-generated content the island data drives (class 9)

- **Vegetation**: `SessionSettings/VegetationPropSetName` (`Colony02`, `prop_sets.xml`: 56 props, sections
  Large/Medium/Small with Threshold/VegetateThreshold) is scattered by the shipped compute pass
  `prop_generate.fx` (PropDensityDefault/Vegetate/BlurH/BlurV, PropGenerateInit, PropGenerateObjects). Not run.
- **Vegetate mask** (green river banks, Africa): `rd3d::CSessionTerrain::CreateVegetateMask` `0x141dcd7b0`, posted
  as `TERRAIN_VEGETATE_MASK_INITIALIZE` (opcode 0x9e, case `0x141c4cf46`, handler `0x141c658d0`: session object
  type 0xc, `+0x80` terrain) and `..._UPDATE` (0x9f); sampled by `SampleVegetateMask` (functions_terrain.fxh:196,
  `uv = positionWS.xz · cTerrainSize.zw`, `.r`). Its producer from `IrrigationManager` is not yet traced.
- **Herds**: spawned into `AnimalManager/HerdAreas`; species from the region's herd assets (not yet traced).

## 3a. Irrigation → vegetate mask: the chain so far (Anno 1800, 2026-11-26)

| link | evidence | status |
|---|---|---|
| island stores `IrrigationManager/m_StaticTileGrid` (320×320 sparse, 32×32 blocks: uniform `mode/default` or `values`) | colony02_3rdparty10_01: values 0 ×12,382, **6 ×767**, **3 ×163** in 13 value blocks | data |
| tile value = `IrrigationTileType` enum index | name table `0x1450d2da0`: 0 Default_None, 1 Source_River, 2 Source_Canal, 3 Source_Lake_Small, 4 Source_Lake_Medium, 5 Source_Lake_Large, **6 Source_LevelArt**, 7-9 Source_Condition1-3 | exe table + data (only 0/3/6 occur) |
| per-type spread | asset 114759 `IrrigationConfig01` (Template IrrigationFeature): River 4-8, Canal 4-4, Lake_Small 5-7, Lake_Medium 6-9, Lake_Large 9-11, LevelArt/Condition1-3 tile only; reader `0x1583c50d0` stores `{SourceSpreadMin, SourceSpreadMax, TileItselfIsIrrigated}` per type | data + exe reader |
| spread rule, randomizer, island seeds | `IrrigationSpreadRule MaxAbsDist` (properties.xml default, reader site `0x14228e314`), `StaticIrrigationRandomizerFrequency 9` (`config+0x108`, reader `0x14228fc90`), `IrrigationIslandSeeds` 120084 | data + exe reader; the algorithm is not yet decoded |
| river tiles as `Source_River` | `WorldManager/RiverGrid` bit grid (serializer `0x1402922e0`) | INFERRED, not yet traced |
| game → render | `0x1407a6020` posts **0x9f TERRAIN_VEGETATE_MASK_UPDATE**: session id, rect (x0,y0,x1,y1), 1 bit per tile (`ceil(w/32)·h` u32), flag; bit = irrigated (`this+0x80`) and not blocked (`this+0x120`, world grid `FUN_1402b1a10()+0xd0`) and inside the area (`this+0x100`) | exe |
| render | `0x141c65960` → `0x141dcdb60`: byte = bit ? 0xFF : 0; `0x141db0a50` writes into a 16×16-tiled texture, one texel per tile; created by `rd3d::CSessionTerrain::CreateVegetateMask` `0x141dcd7b0` (0x9e) | exe |
| shader | `SampleVegetateMask` (functions_terrain.fxh:196): `uv = positionWS.xz · cTerrainSize.zw`, `.r`, linear mirror; terrain.fxh:1324-1391 green overlay `cTerrainVegetateDiffTex`; config `Vegetation/BlurRadius 3`, `FadingSpeed 0.01` (reader `0x14228f5ca`) - where the blur runs is not yet traced | shipped source |

### 3a-bis. Vegetate mask — where it is consumed (2026-11-26, measured)

- Built at load for colony02_3rdparty10_01 (320×320, 6,085 irrigated tiles; `terrain.vegetate` log line).
- The block is in `psTerrain` (terrain.fxh:839, `TerrainDefault` of `terrain_africa.fx`), **not** in the bake
  (`terrain_baking.fx` has no vegetate term). The compiled `TerrainDefault` PS of
  `1322b0adf14ac311be950389d1a13dc9_4ac1cd37580fcde6f3f3785c682a445b_d625239a2cc53453d939a9a601b0e506.fxo` declares
  `cTerrainVegetateMask` at **t11 space 0** (the per-draw table), not among the space-1 globals although constants.fxh:281
  declares it `shared`. The viewer now binds it there by name; the `null textures` line no longer lists t11.
- **Not visible yet:** the shipped terrain draw is opt-in (`ISLAND_SHIPPED_TERRAIN=1`) and still renders its baked nodes
  black (`docs/evidence/1800/screens-2026-11-26/irrigation/river-shipped.png`, `bank-shipped.png`: 28/40 nodes drawn, all dark). The default
  hand terrain shader has no vegetate term, so the default frame is unchanged (`decals/river-before.png` vs
  `river-after.png`: identical). The log now says so (`terrain.africa` omission) instead of claiming the overlay applies.
  Delivery of the green banks depends on the shipped terrain path working.

## 2a. Feedback `.fc` — reader and population (Anno 1800, 2026-11-26)

| link | evidence | status |
|---|---|---|
| path | `0x140ca8960`: object path lowercased, `.cfg` (`0x145112640`) → `.fc` (`0x1451127e0`) / `.ifo` (`0x145112800`), else `.prp` (`0x1451127f0`) | exe; 719/719 placed feedback configs on the 10 third-party islands have the sibling file |
| root | `0x140cab680` (callers `0x140ca74f0`, `0x140ca7ed0`, `0x140ca9150`): `DummyRoot` → `+0x2c8`, `SplineData` → `+0x330`, `FeedbackDefinition` → `+0x340` | exe |
| config | `0x14402d200`: `AssetVariationList` (`GuidVariationList` = `(GUID i32, variation i32)` pairs), `MainObject`, `FeedbackLoops` map `+0x38`, `SequenceDefinitions` vector `+0x48` (entry i, loops tagged (i,0/1/2) = `Loop0..2`), flags `+0xb8`, `ActorCount/MaxActorCount/CreateChance` `+0xa8/+0xac/+0xb0` | exe + data (goat: 118194 × variations 0,1,2 = the 3 `Object/Variations` of `Goat_African`) |
| loop | `0x14402cbb0` → `DefaultState` `0x14402d050` (`DummyName`, `DummyId` +0x20, `SequenceID` +0x24, `Visible` +0x29, `FadeVisibility` +0x2a, `ResetToDefaultEveryLoop` +0x2b, `StartDummyGroup` +0x30), `ElementContainer` | exe |
| `FeedbackSequenceType` | name table `0x145123a00`: 0 Default, 1 Work, 2 LowProductivity, 3 Cheer, 4 Boosted, 5 Riot, 6-8 RiotSpecial01-03 | exe table + datasets.xml agree |
| `FeedbackLoops` k→v | `0x14402d800` (leaf, no `.pdata`): walks the map at config+0x38 (rb-tree, key node+0x1c, value node+0x20) for the runner's sequence (runner+0x60), indexes `SequenceDefinitions` (config+0x48) with the value, returns `entry+8+loop*8` for loop ≤ 2 (runner+0x64). Population: `0>0 1>1` ×377, `0>0` ×18, `1>0` ×6, `0>1 1>0` ×2 | **confirmed**: key = feedback sequence, value = definition index |
| loop order | runner `0x144033e10`: loop requests are popped from a queue at runner+0x40 (`FUN_144033990`); loops with `(n & ~2) == 0` (0 and 2) end, loop 1 (and 3) repeat while no new request arrives | exe (condition read); start/repeat/end naming INFERRED |
| loop start | `0x144032940`: `[runner+0x18]->vtable[0x30](actor, loop)` applies the loop's DefaultState (class not resolved); if actor visibility (`actor+0x44` bit 2) ≠ `DefaultState.Visible` (+0x39) and `FadeVisibility` (+0x3a) is set, a `ShowObject(Visible)` element is compiled at time 0; then the `ElementContainer` (loop+0x60, vtable+0x10) is compiled | exe |
| element type 6 | `0x144032270` (vtable `0x14549a4c8` slot 2): event vtable `0x14549a0a0` with `ShowObject`, time = cursor + `TimeOffset`, fade = `FadingMode ≠ 0`, duration `0x4b0` = 1200 ms when `FadingMode 2`, else 1; event execute `0x1440354a0` drives actor vtable +0x58 SetVisible / +0x60 SetFade | exe |
| element constructors | `0x14402b070`: switch on `elementType` 0..0xd, one class per type (type 0 vtable `0x14549a9f0`, 1 `0x14549a360`, 6 `0x14549a4c8`, 9 `0x14549a3a8` with two 1.0 floats, 11 `0x14549a318` with 0.2 default radius, 12 `0x14549a438`) | exe |
| actor variation -1 | 576 of 739 actor references carry variation -1; 76 of the 98 GUIDs ship one model (exact), 22 ship 2-3. `FeedbackController/DefaultActorVariation` is the zoo enclosure animal (111 `OrnamentalBuilding` → `LandAnimal`), not this rule. `ForcedFeedbackVariation` (reader `0x14219ea97`), `IgnoreForceActorVariation` (`0x14402d740`) | open: the pick rule |
| still-frame rule (viewer) | `FeedbackActors.Expand`: sequence = `DefaultFeedbackSequence` (INFERRED start), loop 1 (or the only loop), actor at its DefaultState dummy composed with the placement transform; drawn when loop 0 or loop 1 shows it; first `GuidVariationList` pair; bind pose | printed as `props.feedback` info + `RO-FEEDBACK` omission |
| global | `FeedbackParametersGlobal`: `UnitScaleFactor 0.5` (reader `0x142212cb0`), clip distances per size category (`ClipDistanceMin` `0x142212493`, `FadeRange` `0x1420669b6`), `NightBehavior` (`0x14221175b`) | data + reader sites; not applied |

**Drawn (2026-11-26, colony02_3rdparty10_01):** `FeedbackActors.Expand` from the placement load; mesh-less feedback
configs are kept by `ResolveInstances` (sibling `.fc`) instead of being dropped as not drawable. 99 feedback objects,
41 files, 0 read errors, **171 actors** drawn (kontor workers/carriers, impala and wildebeest herds, fishers, residents),
0 actor GUIDs unresolved, 6 with no loop for the `Default` sequence, 507 further `GuidVariationList` choices and 61
multi-model `-1` variations drawn with the first (pick NOT FOUND). Frames: `docs/evidence/1800/screens-2026-11-26/feedback/`
(`impala-after.png`, `kontor-after.png`, `market-*`, `userview-*`; the market diff marks 2,595 changed px, all actors).
Still frame only: bind pose, no walk/timeline, no `UnitScaleFactor`/clip distance/`NightBehavior`, no scale element;
`DummyId 0` actors stand at the object's origin (INFERRED — the DefaultState applier is not decoded).

Population (`SequenceCore --feedback-population <game> <tsv> 3rdparty`, 10 islands): 132 files, 0 read errors,
403 configs, 782 definitions, 0 missing dummies; element types 0 ×2074, 1 ×1533, 6 ×776, 12 ×244, 9 ×311, 10 ×170,
3 ×152, 7 ×88, 11 ×41, 2 ×21. Actor templates: Inhabitant, SimpleVehicle, LandAnimal, VisualObject.

## 2c. Load ledger — every placement, every gamedata section (Anno 1800, 2026-11-26)

`IslandViewer <game> <island> --dump-props` now prints a `ledger` block: every static placement in exactly one outcome of
`ResolveInstances` (drawn / feedback object / not drawable by reason / missing / unresolved) and whether they sum to the
total (exit 3 and `NF-PLACEMENT` if not). Every run (render and dump) also prints `island.data.read` and, for sections
with content and no reader, an `RO-ISLAND-DATA` omission.

10 third-party islands: **21,133 placements, all accounted** — 19,029 drawn, 390 feedback objects, 1,713 not drawable,
1 missing (`data/dev/graphics/placeholder/placeholder.cfg`), 0 unresolved. Not drawable, by reason:

| count | reason | status |
|---|---|---|
| 650 | `AudioSpots` (`OnlyVisibleInEditor 1`) | by design |
| 456 | LIGHT-only configs (`street_lamp_01`, `lantern_02`: its `PROPCONTAINER` is empty in the shipped file) | lights not rendered as lights — open |
| 221 | DECAL-only configs (`cobblestone_decal_01`, `gras_decal_3rdparty_*`, `sand_decal_*`, `beach_decal_*`) | **open**: shipped `decal_terrain.fx` / `decal_pbr.fx` exist; the viewer's decal draw does not blend |
| 73 | PARTICLE-only configs (waterfalls, fireworks) | consumed by the particle path (`WaterfallScene`) |
| 53 / 20 / 12 / 4 / 1 | `PositionMarker` / `River` / `Coastline` / `BezierPath` / `Lake` editor objects | by design |
| 38 / 6 | `Flock` / `Herd` spawn markers (`OnlyVisibleInEditor 1`) | animals are spawned at run time (class 9, random) |
| 6 | `InitialVisibility 0` (collectable puzzles, quest objects) | by design |
| 4 | assets with no graphic | by design |

Gamedata sections with content and no reader (colony02_3rdparty10_01): `AnimalManager` (HerdGrid 320², 11 `HerdAreas`
with BBox/RandomPoint/CellsCount/DangerPoints — the species, count and positions are drawn at run time from the region's
herd assets, so nothing deterministic to place), `SessionCameraManager` (10 `EditorSavedCameraStates`, View+Projection),
`RegrowManager` (TreeMap, all 0), `SeasonManager` (0/0), `SpawnAreaPoints`, `GameObjectManager` (labels), `AreaIDs`,
`SessionSoundManager` (audio).

## 2d. Decals — how the engine draws them (Anno 1800, 2026-11-26, in progress)

- Material shader table `0x145f246d0` (stride 0x18: id, name, `.fx`): ShaderID 1 = "Physically-Based" →
  `decal_pbr.fx`, ShaderID 2 = "Terrain-Baked" → `decal_terrain.fx`. Grass/sand decals are ShaderID 1 (`<Type>Terrain`),
  cobblestone is ShaderID 2 (`<Type>Terrain-Baked`).
- `decal_terrain.fx` is visualization only ("used only for visualization in BobNet", its vsDecal comment); in game a
  Terrain-Baked decal is drawn into the node bake by `terrain_baking.fx` technique `TerrainBakeDecal` (vsBakeDecal/
  psBakeDecal :465-660, `RTT_TERRAIN_BAKE`, `sbTerrainSplatBaking` = alpha blend, RGB only; flags `TDB_BAKE_NORMAL 1`,
  `TDB_BAKE_HEIGHT 2`, `TDB_BAKE_ICE_SNOW 4`, `TDB_ARCTIC_SHADING_ENABLED 8`; constants `cTrnDecalWorldMtx`,
  `cTrnDecalNodePosIS`, `cTrnDecalNodeSizeIS`, colour/opacity/gloss/height).
- `decal_pbr.fx` technique `TerrainDecal` is the real-time pass: `RTT_DEFAULT`, `DecalVertex` (P3 N3 T3 UV2 Age
  UVCoverage Aspect), instanced from `cbDecal.cDecalInstanceData` (4 float4 per decal: packed colour, opacity, clamp-UV,
  height fade; then 3 rows of the world matrix; max 1024), vertices draped by `SampleTerrainHeightMap`, `sbDecal` =
  CCW cull, Z test, no Z write, premultiplied alpha.
- Open: the engine's decal mesh (grid resolution, extent mapping of `Extents`/`TexCoords`) — readers of `Extents.x`
  at `0x141c94bab`/`0x141c9f6bd`, `TexCoords.x` `0x141c9f6ff`, `DetailMeshEmpty` `0x141c9f7a5`.

## 2e. Rivers, lakes, coastlines — read and load on every island (Anno 1800, 2026-11-26)

`SequenceCore --river-load <game> <csv>` (`src/IslandEditor.Sequence/RiverLoadAudit.cs`), all 301 islands, 0 failed.
Table: `data/ANNO1800-RIVER-LOAD-2026-11-26.csv` (one row per spline).

| stage | result |
|---|---|
| raw (object items with a `BezierPath`, counted in the gamedata XML) vs read (`IslandWater.ReadSplines`) | **3,125 = 3,125**: River 536/536, Lake 6/6, CoastLine 369/369, path-only 2,214/2,214; 0 island/kind mismatches |
| decoded (`WaterColor` ARGB, `Turbidity` float bits, `RenderFlags`, `RenderOrder`, knots) | **0** splines with a field that does not decode |
| buildable (river ≥ 2 knots with a width, lake ≥ 3 points; `FUN_141e3fff0` / `FUN_141e3f440`) | 530 of 536 rivers; the 6 others ship 0-1 knots (stubs on colony01_c_01, moderate_l_03(+_river_01), moderate_l_12(+_river_01), moderate_s_03) and build no mesh in the engine either |
| defaults | 21 rivers + 4 lakes ship no `WaterColor` → serializer default `0xff0a5596`; 230 rivers no `RenderFlags` → 3; 186 no `RenderOrder` → 0 (all from `FUN_140da6080` / `FUN_14105e000`) |

114 islands carry rivers. Cross-check against the game (capture `campaign_prologue_river_topdown_frame26268`,
event 12853): the game's `cInlandWaterColor` (0.988, 0.643, 0.220), `cInlandWaterTurbidity` 1.3 and
`cInlandWaterFlags` 0 equal what this reader decodes for that river (`<WaterColor>-220104`, `<Turbidity>1067869798`,
`<RenderFlags>0`).

## 2f. Grey rivers — the stage found and fixed (Anno 1800, 2026-11-26)

Game capture `campaign_prologue_river_topdown_frame26268` vs viewer capture of the same island, `psRiver` constants
and texture reads at one river pixel each (`tools/rdc/anno1800/rd_river_probe.py`, `rd_pick_stages.py`):

- The river is already wrong in the HDR scene target, before any post stage: game (0.667, 0.447, 0.256) brown, viewer
  (0.339, 0.363, 0.269) grey — so not tone mapping.
- Every river input matched (colour, turbidity, view/light depth, absorption, quality, texel length, crop factor)
  except **`cDayNight`: game (1, 0, 1, 0), viewer (0, 0, 1, 0)**. `psRiver` multiplies the water colour by
  `max(cDayNight.x, 0.025)`, so x = 0 cut the brown to 2.5 % and left the grey sky reflection.
- (1, 0, 1, 0) is what every captured daylight frame binds (26268; 100367, anno-editor-trunk `FRAME.md:747`;
  `TERRAIN.md:978`); night frames bind (0, 1, 0, 1) (`FRAME.md:624`). Fixed in `SkyAtmosphere.Loading.cs` and
  `PhysicalAtmosphere.Document.cs`. The viewer's ocean shader (`Water.hlsl:682`, `clamp(x², 0.2, 1)`) was darkened by
  the same value. Night is still not modelled (the day/night decomposition's inputs, CBPERFRAME-FILL §8a).
- Result: `docs/evidence/1800/screens-2026-11-26/daynight/daynight-after*.png` — the river is muddy brown like the game.
- Also measured on this frame: `cDepthBufferCopy`/`cColorBufferCopy` are plain `Texture2D` in the game (the viewer binds
  a multisampled depth under MSAA — open), `cInlandWaterFlags` 0 where the river stores `<RenderFlags>0`.

## 2b. Full asset census (Anno 1800, user's source XML, 2026-11-26)

`python -I tools/anno1800_asset_census.py <source_xml> <templates> src <out>`: 96,102 assets, 988 templates, 910
property sections, 19,463 field paths, 30,596 `data/` file references. Visual sections the viewer source does not
name (a lead, not proof): `FeedbackController` (3,309 assets), `DayNightReaction` (510), `VisualEffectWhenActive`
(262), `Skin`/`Object/Skins` (1,100), `Season`/`SeasonPool`, `AnimalBase` (`AnimalCFGs`, `AutoSpawn_Regions`,
`UnitCountMin/Max`, `ScaleDeviationFactorMin/Max`), `Herd`, `AnimalFlock`, `AnimalSessionDescription`
(`Herds/HerdDensity`), and `Mesh/MeshPlacement` (936 assets: `OnTerrain`, `OnTerrainSlope`, `OnWater`, `OnWaterSlope`).

## 4. Order of work

1. Irrigation grid → vegetate mask (trace the 0x9e producer's payload; build the texture the engine builds).
2. Vegetation generation on the shipped `prop_generate` passes.
3. ~~Feedback `.fc` reader → actors at their default dummies~~ (done as a still frame, §2a); next: the DefaultState applier (`[runner+0x18]->vtable[0x30]`), the variation pick, `UnitScaleFactor`, animation.
4. Herds from `AnimalManager` + the region herd assets.
5. Decal pass blending, then decal-only placements; Terrain-Baked decals into the shipped terrain bake.
