# Session map audit — every element tag in the decoded session files

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

71 maps under `data\sessions-fdb-xml\maps\{campaign,pool}`, decoded with FileDBReader 3.0.3
and its interpreters (`map_Gamedata.xml`, `a7tinfo.xml`); `.a7te` is plain XML.

`maps` = how many maps contain that element. A path in every map is structural; a lower
number is optional, and its value domain is the interesting part.

**Value column.** Values are verbatim from FileDBReader. Where its interpreter types a float
field as `Int32`, the bit pattern and its float reading are both shown, e.g. `1116471296`
(f32 70). Fields the interpreter does not type stay hex; a name or comment field is decoded to
text here.

**Status column.** `PROVEN` — a shipped document, interpreter comment or the exe says it;
`MEASURED` — counted from these files; `INFERRED` — from the field name and its position;
`UNKNOWN` — the name is all that is established.

Totals: `a7te` 11 paths, `a7tinfo` 29 paths, `gamedata` 325 paths.

## 0. Findings

- **71 maps**, one session document each; the map sizes are 1408, 1536, 1600, 1664, 1856, 2048, 2560 cells.
- **1,400 island/ship slots** in total (`ElementType` 1 = random island, 2 = ship).
- **4 maps name their islands** (`MapFilePath`); the other 67 are pool templates that pick by `Config/Type/id`.
- Every map carries the same 36 `GameSessionManager` managers. 22 of them have no child element in any map: `AIUnitManager`, `ActiveTradeManager`, `AnimalManager`, `AreaLinks`, `AreaManager`, `BlueprintManager`, `CSlotManager`, `DiscoveryManager`, `IncidentManager`, `IslandManager`, `LoadingPierManager`, `MessageManager`, `MilitaryManager`, `PathManager`, `RegrowManager`, `SessionCoastManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `StreetOverlayManager`, `VisitorManager`.
- The session height field is always `2·Size + 1` per edge (`Width` and `Height` domains are exactly the doubled size set + 1).
- `Water` and `RiverGrid` are bit grids of `Size²/8` bytes; `AreaIDs/val` is always two ints per cell;
  `EnvironmentGrid` is `(Size/4)²` values.
- 211 of the 325 `gamedata` paths are optional, and every one of them is a map-specific object or editor
  annotation under `AreaManagerData/.../AreaObjectManager`.

## 1. Map index

| map | Size | PlayableArea | elements | Large | Medium | typed | named .a7m | HeightMap edge |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| `campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01` | 1600 1600 | 80 80 1520 1520 | 18 | 3 | 4 | 4 | 6 | 3201 |
| `campaign/colony01/campaign_prologue_colony01/campaign_prologue_colony01` | 1600 1600 | 840 505 950 615 | 15 | 0 | 0 | 0 | 14 | 3201 |
| `campaign/moderate/campaign_chapter01_moderate_01/campaign_chapter01_moderate_01` | 2048 2048 | 192 192 1856 1856 | 30 | 3 | 7 | 4 | 6 | 4097 |
| `pool/colony01/colony01_l_01/colony01_l_01` | 1856 1856 | 200 200 1656 1656 | 15 | 5 | 5 | 8 | 0 | 3713 |
| `pool/colony01/colony01_l_02/colony01_l_02` | 1856 1856 | 200 200 1656 1656 | 15 | 5 | 5 | 8 | 0 | 3713 |
| `pool/colony01/colony01_l_03/colony01_l_03` | 1856 1856 | 200 200 1656 1656 | 15 | 5 | 5 | 8 | 0 | 3713 |
| `pool/colony01/colony01_lm_01/colony01_lm_01` | 2048 2048 | 424 424 1624 1624 | 11 | 1 | 4 | 7 | 1 | 4097 |
| `pool/colony01/colony01_m_01/colony01_m_01` | 1664 1664 | 200 200 1464 1464 | 13 | 3 | 5 | 8 | 0 | 3329 |
| `pool/colony01/colony01_m_02/colony01_m_02` | 1664 1664 | 200 200 1464 1464 | 13 | 3 | 5 | 7 | 0 | 3329 |
| `pool/colony01/colony01_m_03/colony01_m_03` | 1664 1664 | 200 200 1464 1464 | 13 | 3 | 5 | 7 | 0 | 3329 |
| `pool/colony01/colony01_mm_01/colony01_mm_01` | 2048 2048 | 424 424 1624 1624 | 11 | 1 | 5 | 8 | 0 | 4097 |
| `pool/colony01/colony01_s_01/colony01_s_01` | 1536 1536 | 200 200 1336 1336 | 11 | 2 | 4 | 8 | 0 | 3073 |
| `pool/colony01/colony01_s_02/colony01_s_02` | 1536 1536 | 200 200 1336 1336 | 11 | 2 | 4 | 7 | 0 | 3073 |
| `pool/colony01/colony01_s_03/colony01_s_03` | 1536 1536 | 200 200 1336 1336 | 11 | 2 | 4 | 7 | 0 | 3073 |
| `pool/colony01/colony01_sm_01/colony01_sm_01` | 2048 2048 | 424 424 1624 1624 | 11 | 1 | 5 | 8 | 0 | 4097 |
| `pool/moderate/moderate_archipel_ll_01/moderate_archipel_ll_01` | 2048 2048 | 203 203 1853 1853 | 23 | 8 | 6 | 12 | 0 | 4097 |
| `pool/moderate/moderate_archipel_lm_01/moderate_archipel_lm_01` | 2048 2048 | 203 203 1853 1853 | 23 | 5 | 8 | 13 | 0 | 4097 |
| `pool/moderate/moderate_archipel_ls_01/moderate_archipel_ls_01` | 2048 2048 | 203 203 1853 1853 | 22 | 1 | 8 | 15 | 0 | 4097 |
| `pool/moderate/moderate_archipel_ml_01/moderate_archipel_ml_01` | 2048 2048 | 328 328 1720 1720 | 18 | 5 | 5 | 11 | 0 | 4097 |
| `pool/moderate/moderate_archipel_mm_01/moderate_archipel_mm_01` | 2048 2048 | 368 368 1680 1680 | 19 | 3 | 6 | 13 | 0 | 4097 |
| `pool/moderate/moderate_archipel_ms_01/moderate_archipel_ms_01` | 2048 2048 | 368 368 1680 1680 | 19 | 1 | 6 | 15 | 0 | 4097 |
| `pool/moderate/moderate_archipel_sl_01/moderate_archipel_sl_01` | 2048 2048 | 434 434 1634 1634 | 15 | 3 | 4 | 11 | 0 | 4097 |
| `pool/moderate/moderate_archipel_sm_01/moderate_archipel_sm_01` | 2048 2048 | 424 424 1644 1644 | 16 | 2 | 4 | 13 | 0 | 4097 |
| `pool/moderate/moderate_archipel_ss_01/moderate_archipel_ss_01` | 2048 2048 | 434 434 1634 1634 | 17 | 0 | 4 | 12 | 0 | 4097 |
| `pool/moderate/moderate_atoll_ll_01/moderate_atoll_ll_01` | 2560 2560 | 200 200 2360 2360 | 27 | 8 | 6 | 13 | 0 | 5121 |
| `pool/moderate/moderate_atoll_lm_01/moderate_atoll_lm_01` | 2560 2560 | 200 200 2360 2360 | 27 | 4 | 10 | 13 | 0 | 5121 |
| `pool/moderate/moderate_atoll_ls_01/moderate_atoll_ls_01` | 2560 2560 | 200 200 2360 2360 | 26 | 1 | 9 | 12 | 0 | 5121 |
| `pool/moderate/moderate_atoll_ml_01/moderate_atoll_ml_01` | 2048 2048 | 200 200 1848 1848 | 20 | 5 | 4 | 11 | 0 | 4097 |
| `pool/moderate/moderate_atoll_mm_01/moderate_atoll_mm_01` | 2048 2048 | 200 200 1848 1848 | 20 | 3 | 6 | 11 | 0 | 4097 |
| `pool/moderate/moderate_atoll_ms_01/moderate_atoll_ms_01` | 2048 2048 | 200 200 1848 1848 | 21 | 1 | 5 | 11 | 0 | 4097 |
| `pool/moderate/moderate_atoll_sl_01/moderate_atoll_sl_01` | 1536 1536 | 100 100 1436 1436 | 15 | 3 | 4 | 11 | 0 | 3073 |
| `pool/moderate/moderate_atoll_sm_01/moderate_atoll_sm_01` | 1536 1536 | 100 100 1436 1436 | 15 | 1 | 4 | 11 | 0 | 3073 |
| `pool/moderate/moderate_atoll_ss_01/moderate_atoll_ss_01` | 1536 1536 | 100 100 1436 1436 | 15 | 0 | 5 | 11 | 0 | 3073 |
| `pool/moderate/moderate_corners_ll_01/moderate_corners_ll_01` | 2560 2560 | 200 200 2360 2360 | 27 | 8 | 6 | 13 | 0 | 5121 |
| `pool/moderate/moderate_corners_ll_02/moderate_corners_ll_02` | 2048 2048 | 203 203 1853 1853 | 27 | 8 | 6 | 9 | 0 | 4097 |
| `pool/moderate/moderate_corners_lm_01/moderate_corners_lm_01` | 2048 2048 | 203 203 1853 1853 | 27 | 4 | 8 | 9 | 0 | 4097 |
| `pool/moderate/moderate_corners_ls_01/moderate_corners_ls_01` | 2048 2048 | 203 203 1853 1853 | 27 | 0 | 9 | 9 | 0 | 4097 |
| `pool/moderate/moderate_corners_ml_01/moderate_corners_ml_01` | 1536 1536 | 50 50 1486 1486 | 21 | 8 | 2 | 9 | 0 | 3073 |
| `pool/moderate/moderate_corners_mm_01/moderate_corners_mm_01` | 1536 1536 | 100 100 1436 1436 | 21 | 4 | 4 | 9 | 0 | 3073 |
| `pool/moderate/moderate_corners_ms_01/moderate_corners_ms_01` | 1536 1536 | 100 100 1436 1436 | 25 | 0 | 8 | 9 | 0 | 3073 |
| `pool/moderate/moderate_corners_sl_01/moderate_corners_sl_01` | 1408 1408 | 25 25 1383 1383 | 21 | 4 | 4 | 9 | 0 | 2817 |
| `pool/moderate/moderate_corners_sm_01/moderate_corners_sm_01` | 1408 1408 | 35 35 1373 1373 | 21 | 0 | 8 | 9 | 0 | 2817 |
| `pool/moderate/moderate_corners_ss_01/moderate_corners_ss_01` | 1408 1408 | 100 100 1308 1308 | 21 | 0 | 4 | 9 | 0 | 2817 |
| `pool/moderate/moderate_islandarc_ll_01/moderate_islandarc_ll_01` | 2560 2560 | 200 200 2360 2360 | 24 | 8 | 6 | 12 | 0 | 5121 |
| `pool/moderate/moderate_islandarc_lm_01/moderate_islandarc_lm_01` | 2560 2560 | 200 200 2360 2360 | 24 | 5 | 8 | 12 | 0 | 5121 |
| `pool/moderate/moderate_islandarc_ls_01/moderate_islandarc_ls_01` | 2560 2560 | 200 200 2360 2360 | 22 | 1 | 8 | 12 | 0 | 5121 |
| `pool/moderate/moderate_islandarc_ml_01/moderate_islandarc_ml_01` | 2048 2048 | 200 200 1848 1848 | 20 | 5 | 4 | 11 | 0 | 4097 |
| `pool/moderate/moderate_islandarc_mm_01/moderate_islandarc_mm_01` | 2048 2048 | 200 200 1848 1848 | 22 | 3 | 5 | 14 | 0 | 4097 |
| `pool/moderate/moderate_islandarc_ms_01/moderate_islandarc_ms_01` | 2048 2048 | 200 200 1848 1848 | 22 | 1 | 7 | 14 | 0 | 4097 |
| `pool/moderate/moderate_islandarc_sl_01/moderate_islandarc_sl_01` | 1536 1536 | 100 100 1436 1436 | 14 | 2 | 4 | 9 | 0 | 3073 |
| `pool/moderate/moderate_islandarc_sm_01/moderate_islandarc_sm_01` | 1536 1536 | 100 100 1436 1436 | 15 | 1 | 4 | 9 | 0 | 3073 |
| `pool/moderate/moderate_islandarc_ss_01/moderate_islandarc_ss_01` | 1536 1536 | 100 100 1436 1436 | 15 | 0 | 5 | 9 | 0 | 3073 |
| `pool/moderate/moderate_ll_01/moderate_ll_01` | 2048 2048 | 203 203 1853 1853 | 23 | 8 | 6 | 12 | 0 | 4097 |
| `pool/moderate/moderate_lm_01/moderate_lm_01` | 2048 2048 | 203 203 1853 1853 | 23 | 5 | 8 | 13 | 0 | 4097 |
| `pool/moderate/moderate_ls_01/moderate_ls_01` | 2048 2048 | 203 203 1853 1853 | 22 | 1 | 8 | 15 | 0 | 4097 |
| `pool/moderate/moderate_ml_01/moderate_ml_01` | 2048 2048 | 368 368 1680 1680 | 18 | 5 | 5 | 11 | 0 | 4097 |
| `pool/moderate/moderate_mm_01/moderate_mm_01` | 2048 2048 | 368 368 1680 1680 | 19 | 3 | 6 | 13 | 0 | 4097 |
| `pool/moderate/moderate_ms_01/moderate_ms_01` | 2048 2048 | 368 368 1680 1680 | 19 | 1 | 6 | 15 | 0 | 4097 |
| `pool/moderate/moderate_sl_01/moderate_sl_01` | 2048 2048 | 434 434 1634 1634 | 15 | 3 | 4 | 10 | 0 | 4097 |
| `pool/moderate/moderate_sm_01/moderate_sm_01` | 2048 2048 | 434 434 1634 1634 | 16 | 2 | 4 | 11 | 0 | 4097 |
| `pool/moderate/moderate_snowflake_ll_01/moderate_snowflake_ll_01` | 2560 2560 | 200 200 2360 2360 | 30 | 6 | 6 | 9 | 0 | 5121 |
| `pool/moderate/moderate_snowflake_ll_02/moderate_snowflake_ll_02` | 2048 2048 | 203 203 1853 1853 | 27 | 6 | 4 | 9 | 0 | 4097 |
| `pool/moderate/moderate_snowflake_lm_01/moderate_snowflake_lm_01` | 2048 2048 | 203 203 1853 1853 | 27 | 4 | 6 | 9 | 0 | 4097 |
| `pool/moderate/moderate_snowflake_ls_01/moderate_snowflake_ls_01` | 2048 2048 | 203 203 1853 1853 | 27 | 0 | 10 | 9 | 0 | 4097 |
| `pool/moderate/moderate_snowflake_ml_01/moderate_snowflake_ml_01` | 1536 1536 | 90 90 1446 1446 | 23 | 4 | 2 | 11 | 0 | 3073 |
| `pool/moderate/moderate_snowflake_mm_01/moderate_snowflake_mm_01` | 1536 1536 | 85 85 1451 1451 | 23 | 2 | 6 | 11 | 0 | 3073 |
| `pool/moderate/moderate_snowflake_ms_01/moderate_snowflake_ms_01` | 1536 1536 | 100 100 1436 1436 | 23 | 1 | 8 | 10 | 0 | 3073 |
| `pool/moderate/moderate_snowflake_sl_01/moderate_snowflake_sl_01` | 1408 1408 | 40 40 1368 1368 | 20 | 4 | 2 | 10 | 0 | 2817 |
| `pool/moderate/moderate_snowflake_sm_01/moderate_snowflake_sm_01` | 1408 1408 | 30 30 1378 1378 | 21 | 2 | 4 | 9 | 0 | 2817 |
| `pool/moderate/moderate_snowflake_ss_01/moderate_snowflake_ss_01` | 1408 1408 | 100 100 1308 1308 | 20 | 0 | 6 | 10 | 0 | 2817 |
| `pool/moderate/moderate_ss_01/moderate_ss_01` | 2048 2048 | 434 434 1634 1634 | 17 | 0 | 4 | 10 | 0 | 4097 |

## 2. `a7te` — the editor level

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AnnoEditorLevel` | 71/71 | 71 |  | editor level root | PROVEN |
| `ChunkSize` | 71/71 | 71 |  | editor chunk edge, 64 cells | PROVEN |
| `ChunkSize/X` | 71/71 | 71 | `64` | size x | PROVEN |
| `ChunkSize/Z` | 71/71 | 71 | `64` | size z | PROVEN |
| `Chunks` | 71/71 | 71 |  | present chunk list | PROVEN |
| `Chunks/Column` | 71/71 | 2,115 |  | one chunk column | PROVEN |
| `Chunks/Column/Chunk` | 71/71 | 64,961 | `0x0`, `0x1`, `0x10`, `0x11`, `0x2`, `0x3`, `0x4`, `0x5` | one 64x64 chunk, `XxZ` | PROVEN |
| `Dimensions` | 71/71 | 71 |  | editable map size in cells | PROVEN |
| `Dimensions/X` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | size x | PROVEN |
| `Dimensions/Z` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | size z | PROVEN |
| `FileVersion` | 71/71 | 71 | `3` | editor-level file version 3 | PROVEN |

## 3. `a7tinfo` — the map template

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `Content` | 71/71 | 71 |  | document root | PROVEN |
| `Content/MapTemplate` | 71/71 | 71 |  | a session map template | PROVEN |
| `ElementCount` | 71/71 | 71 | `11`, `13`, `15`, `16`, `17`, `18`, `19`, `22` | number of TemplateElement records | PROVEN |
| `PlayableArea` | 71/71 | 71 | `1464`, `1520`, `1624`, `1656`, `1856`, `192`, `200`, `424` | playable rectangle x0 y0 x1 y1, in cells | PROVEN |
| `RandomlyPlacedThirdParties` | 71/71 | 71 |  | the fixed third-party list; empty in every map here | PROVEN |
| `Size` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | map size in cells; the interpreter says it cannot simply be changed | PROVEN |
| `TemplateElement` | 71/71 | 1,400 |  | one island or ship slot | PROVEN |
| `TemplateElement/Element` | 71/71 | 1,400 |  | a template slot body | PROVEN |
| `TemplateElement/Element/Config` | 70/71 | 1,215 |  | the slot's type/difficulty selector | PROVEN |
| `TemplateElement/Element/Config/Difficulty` | 70/71 | 1,215 |  | difficulty selector | PROVEN |
| `TemplateElement/Element/Config/Type` | 70/71 | 1,215 |  | a type selector | PROVEN |
| `TemplateElement/Element/Config/Type/id` | 70/71 | 721 | `Pirate`, `Starter`, `ThirdParty` | 0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate | PROVEN |
| `TemplateElement/Element/Difficulty` | 70/71 | 1,215 |  | per-slot difficulty override | PROVEN |
| `TemplateElement/Element/FertilityGuids` | 4/71 | 27 | `1010574`, `120038`, `120039`, `120040` | fertility ids available on the slot | PROVEN |
| `TemplateElement/Element/IslandLabel` | 3/71 | 11 | `BlakeIsland`, `BleakworthIsland`, `Campaign_SA_ColonialistIsland`, `Campaign_SA_IzabelBurntIsland`, `Campaign_SA_IzabelIsland`, `Campaign_SA_PlayerStartIsland`, `EdvardIsland`, `KahinaIsland` | authored island label (campaign templates only) | PROVEN |
| `TemplateElement/Element/MapFilePath` | 4/71 | 27 | `data/sessions/islands/campaign/colony01/`, `data/sessions/islands/campaign/moderate/`, `data/sessions/islands/pool/colony01/colo`, `data/sessions/islands/pool/moderate/mode` | the .a7m this slot loads (campaign templates only) | PROVEN |
| `TemplateElement/Element/MineSlotMapping` | 4/71 | 27 |  | mine slot -> resource mapping (int64 id + int32 guid) | PROVEN |
| `TemplateElement/Element/MineSlotMapping/None` | 3/71 | 976 | `-9204196828944269293`, `-9204196828944269294`, `-9204196828944269295`, `-9204196828944269296`, `-9204196828944269297`, `-9204196828944269298`, `-9204196828944269299`, `-9204196828944269300` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `TemplateElement/Element/Position` | 71/71 | 1,400 | `104`, `1112`, `112`, `1152`, `1160`, `136`, `408`, `608` | lower-left corner of the island square, in cells | PROVEN |
| `TemplateElement/Element/RandomIslandConfig` | 4/71 | 27 |  | random-island selector for a pool slot | PROVEN |
| `TemplateElement/Element/RandomIslandConfig/value` | 4/71 | 27 |  | one selector value | PROVEN |
| `TemplateElement/Element/RandomIslandConfig/value/Difficulty` | 4/71 | 27 |  | difficulty selector | PROVEN |
| `TemplateElement/Element/RandomIslandConfig/value/Difficulty/id` | 4/71 | 27 | `Normal` | 0 Normal, 1 Hard | PROVEN |
| `TemplateElement/Element/RandomIslandConfig/value/Type` | 4/71 | 27 |  | island type selector | PROVEN |
| `TemplateElement/Element/RandomIslandConfig/value/Type/id` | 4/71 | 23 | `Decoration`, `Starter`, `ThirdParty` | 0 Normal, 1 Starter, 2 Decoration, 3 ThirdParty, 4 Pirate | PROVEN |
| `TemplateElement/Element/RandomizeFertilities` | 3/71 | 21 | `0` | 0/1: let the game randomize the slot's fertilities | PROVEN |
| `TemplateElement/Element/Rotation90` | 4/71 | 27 | `0`, `1`, `2`, `3` | island rotation in quarter turns, 0..3 | PROVEN |
| `TemplateElement/Element/Size` | 70/71 | 598 | `Large`, `Medium` | island size class: Large or Medium | PROVEN |
| `TemplateElement/ElementType` | 71/71 | 1,373 | `1`, `2` | 0 = load the named island, 1 = randomize the island, 2 = ship position | PROVEN |

## 4. `gamedata.data` — the session document

Root `Content` carries `FileVersion` 8, then `GameSessionManager`.

### 4.1 Manager profile

| manager | paths | maps | definition |
|---|---:|---:|---|
| `AIConstructionManager` | 2 | 71/71 | AI planned-settlement bookkeeping; empty in every map (MEASURED) |
| `AIUnitManager` | 1 | 71/71 | AI unit bookkeeping; empty in every map (MEASURED) |
| `ActiveTradeManager` | 1 | 71/71 | active trade routes; empty in every map (MEASURED) |
| `AnimalManager` | 1 | 71/71 | wildlife/animals; empty in every map (MEASURED) |
| `AreaIDs` | 4 | 71/71 | area-id grid (MEASURED) |
| `AreaLinks` | 1 | 71/71 | area adjacency links; empty here (MEASURED) |
| `AreaManager` | 1 | 71/71 | area bookkeeping; empty here (MEASURED) |
| `AreaManagerData` | 150 | 71/71 | the embedded area-object document (MEASURED) |
| `BlueprintManager` | 1 | 71/71 | blueprints; empty in every map (MEASURED) |
| `CSlotManager` | 1 | 71/71 | construction slots; empty in every map (MEASURED) |
| `CameraSequenceManager` | 70 | 71/71 | camera sequences (campaign maps) (MEASURED) |
| `DiscoveryManager` | 1 | 71/71 | discovery state; empty in every map (MEASURED) |
| `GameObjectManager` | 3 | 71/71 | game-object bookkeeping (MEASURED) |
| `IncidentManager` | 1 | 71/71 | incidents; empty in every map (MEASURED) |
| `IslandManager` | 1 | 71/71 | runtime island bookkeeping; empty in every map (MEASURED) |
| `ItemSessionManager` | 6 | 71/71 | items and buffs; empty in every map (MEASURED) |
| `LoadingPierManager` | 1 | 71/71 | loading piers; empty in every map (MEASURED) |
| `MessageManager` | 1 | 71/71 | queued UI messages; empty in every map (MEASURED) |
| `MilitaryManager` | 1 | 71/71 | military state; empty in every map (MEASURED) |
| `PathManager` | 1 | 71/71 | paths; empty in every map (MEASURED) |
| `RegrowManager` | 1 | 71/71 | regrow queues; empty in every map (MEASURED) |
| `SelectionManager` | 4 | 71/71 | selection state (MEASURED) |
| `SessionCameraManager` | 10 | 71/71 | saved session cameras (MEASURED) |
| `SessionCoastManager` | 1 | 71/71 | coastline bookkeeping; empty in every map (MEASURED) |
| `SessionEconomyManager` | 1 | 71/71 | economy; empty in every map (MEASURED) |
| `SessionFreeAreaProductivityManager` | 1 | 71/71 | free-area productivity; empty in every map (MEASURED) |
| `SessionParticipantManager` | 1 | 71/71 | participants; empty in every map (MEASURED) |
| `SessionRandomManager` | 1 | 71/71 | session random/seed state; empty in every map (MEASURED) |
| `SessionSettings` | 5 | 71/71 | session-level settings (MEASURED) |
| `SessionSoundManager` | 3 | 71/71 | sound handlers (MEASURED) |
| `SpawnAreaPoints` | 6 | 71/71 | spawn areas (MEASURED) |
| `StreetOverlayManager` | 1 | 71/71 | street overlay; empty in every map (MEASURED) |
| `TerrainManager` | 6 | 71/71 | the session terrain (PROVEN) |
| `VisitorManager` | 1 | 71/71 | visitors; empty in every map (MEASURED) |
| `WorkforceTransferManager` | 2 | 71/71 | workforce transfer (MEASURED) |
| `WorldManager` | 29 | 71/71 | the session's per-cell world grids (MEASURED) |

### 4.2 Every path, grouped by manager

#### `AIConstructionManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AIConstructionManager` | 71/71 | 71 |  | AI planned-settlement bookkeeping; empty in every map | MEASURED |
| `AIConstructionManager/PlannedSettlements` | 71/71 | 71 |  | the AI's planned settlements; empty in every map | MEASURED |

#### `AIUnitManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AIUnitManager` | 71/71 | 71 |  | AI unit bookkeeping; empty in every map | MEASURED |

#### `ActiveTradeManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `ActiveTradeManager` | 71/71 | 71 |  | active trade routes; empty in every map | MEASURED |

#### `AnimalManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AnimalManager` | 71/71 | 71 |  | wildlife/animals; empty in every map | MEASURED |

#### `AreaIDs`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AreaIDs` | 71/71 | 71 |  | area-id grid | MEASURED |
| `AreaIDs/val` | 71/71 | 71 | text up to 32,767,999 chars | two ints per cell; every cell reads (2, 0) | MEASURED |
| `AreaIDs/x` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid width | MEASURED |
| `AreaIDs/y` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid height | MEASURED |

#### `AreaLinks`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AreaLinks` | 71/71 | 71 |  | area adjacency links; empty here | MEASURED |

#### `AreaManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AreaManager` | 71/71 | 71 |  | area bookkeeping; empty here | MEASURED |

#### `AreaManagerData`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `AreaManagerData` | 71/71 | 71 |  | the embedded area-object document | MEASURED |
| `AreaManagerData/None` | 71/71 | 142 | `1`, `11`, `12`, `16`, `17`, `2`, `3`, `4` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/ByteCount` | 71/71 | 71 | `351`, `4484`, `738`, `860` | byte length of the embedded document | MEASURED |
| `AreaManagerData/None/Data` | 71/71 | 71 |  | the embedded document | MEASURED |
| `AreaManagerData/None/Data/Content` | 71/71 | 71 |  | root of the embedded document | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager` | 71/71 | 71 |  | the area's object lists | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject` | 71/71 | 71 |  | editor-only objects (annotations, ambient areas, comment boxes) | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects` | 71/71 | 71 |  | the editor-object list | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None` | 3/71 | 10 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea` | 1/71 | 3 |  | one editor ambient-area annotation; carries AmbientAreaName, InnerRadius, OuterRadius, IsEnabled | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/AmbientAreaName` | 1/71 | 3 | `Moderate_0` | ambient document name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/InnerRadius` | 1/71 | 3 | `1116471296` (f32 70), `1117782016` (f32 80), `1123680256` (f32 125) | inner radius | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/IsEnabled` | 1/71 | 3 | `00` | on/off flag | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/OuterRadius` | 1/71 | 3 | `1121058816` (f32 105), `1124204544` (f32 130), `1126170624` (f32 160) | outer radius | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox` | 1/71 | 1 |  | one editor comment annotation; carries Author, CommentText, Color | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Author` | 1/71 | 1 | `jgihr` | comment author | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Color` | 1/71 | 1 | `0` | an RGBA colour | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/CommentText` | 1/71 | 1 | `See https:` | comment text | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Direction` | 2/71 | 3 | `0.7853982`, `0.78539824`, `0.7853985` | forward vector | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ID` | 3/71 | 10 | `-8368813998971289598`, `-8405968704487030781`, `-8409346404207558652`, `-8446501101133365244`, `-8482529889562394618`, `-8553461583693479935`, `-8779767469263814653`, `-9010576945871585279` | an object id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh` | 3/71 | 10 |  | the annotation's display mesh block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/DyeColorDetail` | 1/71 | 1 | `-1` | dye colour detail index; -1 = none | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags` | 3/71 | 10 |  | a flags block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags/flags` | 3/71 | 10 | `1` | flag value | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Orientation` | 3/71 | 10 | `0` (f32 0), `-0.38268346`, `0` (f32 0), `0.38268358` | a rotation quaternion | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Scale` | 1/71 | 1 | `1090739953` (f32 8.211) | a scale | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData` | 3/71 | 10 |  | per-object sequence state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` | 3/71 | 10 | `100` | when the running sequence started | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ObjectFolderID` | 3/71 | 10 | `0`, `3` | object folder id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID` | 3/71 | 10 |  | participant id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID/id` | 3/71 | 7 | `8` | an enum/index id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Position` | 3/71 | 10 | `0` (f32 0), `1013.5`, `1273.5`, `1310.993`, `1488.5`, `1531.5`, `1549.7057`, `19.247568` | world position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/guid` | 3/71 | 10 | `1000124`, `1000126`, `1000330`, `101386`, `101402`, `101882`, `102327`, `102504` | an object guid | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject` | 71/71 | 71 |  | placed game objects | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects` | 71/71 | 71 |  | the object list | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None` | 1/71 | 3 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attackable` | 1/71 | 2 |  | can be attacked | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attacker` | 1/71 | 2 |  | current attacker | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector` | 1/71 | 2 |  | collector state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector/Collected` | 1/71 | 2 |  | collected state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue` | 1/71 | 3 |  | command queue | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BasePosition` | 1/71 | 3 | `-1082130432`, `1156314723` (f32 1888), `1156442336` (f32 1903), `1156759065` (f32 1942), `1156858460` (f32 1954) | queue base position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BaseRotation` | 1/71 | 3 | `0` | queue base rotation | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Commands` | 1/71 | 3 |  | command list | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/SpecialAssignment` | 1/71 | 3 |  | special assignment | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Stance` | 1/71 | 1 | `03` | stance | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateMain` | 1/71 | 2 | `05` | main state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams` | 1/71 | 3 |  | state parameters | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject` | 1/71 | 3 |  | object to attach to | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject/ObjectID` | 1/71 | 3 | `0` | object id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachRadius` | 1/71 | 3 | `0` | attach radius | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object` | 1/71 | 3 |  | the state object stored in the command queue (state parameters) | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object/ObjectID` | 1/71 | 3 | `0` | object id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData` | 1/71 | 3 |  | optimal attack movement data | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalAngleWS` | 1/71 | 3 | `-1082130432` | optimal angle, world space | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalDistanceWS` | 1/71 | 3 | `-1082130432` | optimal distance, world space | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Radius` | 1/71 | 3 | `0` | a radius | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/StateOnQuitPassiveAttack` | 1/71 | 3 |  | state when a passive attack ends | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateSub` | 1/71 | 2 | `01` | sub state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Direction` | 1/71 | 1 | `0.51064575` | forward vector | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable` | 1/71 | 2 |  | can be dragged | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable/Dragger` | 1/71 | 2 | `0` | who drags | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController` | 1/71 | 3 |  | the object's feedback-controller state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/CurrentSequence` | 1/71 | 3 | `-1`, `1` | the running sequence | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/OverrideSequence` | 1/71 | 3 |  | override sequence | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/SequenceStartTime` | 1/71 | 3 | `100` | when the sequence starts | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ID` | 1/71 | 3 | `-8373317602893627363`, `-8373317607188594662`, `-8405968691602128884` | an object id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer` | 1/71 | 3 |  | infolayer block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer/Icons` | 1/71 | 3 |  | icons block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer` | 1/71 | 2 |  | item container | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer/KamikazeDecal` | 1/71 | 2 | `0` | decal reference | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh` | 1/71 | 3 |  | the object's mesh/render block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags` | 1/71 | 3 |  | a flags block | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags/flags` | 1/71 | 3 | `1` | flag value | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Orientation` | 1/71 | 3 | `0` (f32 0), `-1`, `0` (f32 0), `0.25255778` | a rotation quaternion | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData` | 1/71 | 3 |  | per-object sequence state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceID` | 1/71 | 3 | `1000`, `2000` | running sequence id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` | 1/71 | 3 | `100`, `265200` | when the running sequence started | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/Dirty` | 1/71 | 3 | `01` | 1 = the object's sequence state needs an update | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/IdleSequenceID` | 1/71 | 3 | `1000`, `2000` | idle sequence id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent` | 1/71 | 2 |  | persist flag | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent/MetaID` | 1/71 | 2 | `0` | metadata id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Nameable` | 1/71 | 2 |  | has a name | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ObjectFolderID` | 1/71 | 3 | `0` | object folder id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID` | 1/71 | 3 |  | participant id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID/id` | 1/71 | 3 | `8` | an enum/index id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Position` | 1/71 | 3 | `0` (f32 0), `1437.6119`, `1451.6426`, `1887.6996`, `1903.2773`, `1941.9406`, `1954.0737` | world position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle` | 1/71 | 2 |  | trade-route vehicle | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/PlannedLoad` | 1/71 | 2 |  | planned cargo | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus` | 1/71 | 2 |  | route status | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus/RouteStatus` | 1/71 | 1 | `0` | route status | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetBuildingID` | 1/71 | 2 | `0` | target building id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetLoadingHarbour` | 1/71 | 2 | `0` | target harbour | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject` | 1/71 | 3 |  | quest state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible` | 1/71 | 3 |  | visibility state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible/None` | 1/71 | 6 | `False` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/OverwriteVisualParticipant` | 1/71 | 3 |  | visual participant override | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/QuestIDs` | 1/71 | 3 |  | quest ids | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable` | 1/71 | 2 |  | can be rented | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable/Tenant` | 1/71 | 2 |  | tenant | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Selection` | 1/71 | 3 |  | the object's selection state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable` | 1/71 | 2 |  | can be sold | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable/allowedBuyers` | 1/71 | 2 | `12336`, `12593` | allowed buyers | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ShipMaintenance` | 1/71 | 2 |  | ship maintenance state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter` | 1/71 | 3 |  | the object's sound emitter | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter/TimeBudget` | 1/71 | 3 | `100`, `200`, `400` | time budget | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList` | 1/71 | 2 |  | upgrade list | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/ElectricityUpgrades` | 1/71 | 2 |  | electricity upgrades | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/HasElectricity` | 1/71 | 2 | `False` | has electricity | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeGUIDs` | 1/71 | 2 |  | upgrade guids | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeSets` | 1/71 | 2 |  | upgrade sets | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking` | 1/71 | 3 |  | is walking | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/ArrivalTimer` | 1/71 | 1 | `1234567` | arrival timer | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/CombatRange` | 1/71 | 3 |  | combat range | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingForce` | 1/71 | 1 | `EB29D2B9AEA2463A` | drifting force | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingOffset` | 1/71 | 1 | `002852BF0080C13F` | drifting offset | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDeltaDirDelta` | 1/71 | 3 | `-1.0344465E-07`, `0` | last direction delta | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirLogic` | 1/71 | 1 | `0.51064575` | last logic direction | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirView` | 1/71 | 1 | `0.51064575` | last view direction | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastPos` | 1/71 | 3 | `0`, `1152620880`, `1152754928`, `1156314723`, `1156442336`, `1156759065`, `1156858460` | last position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastTickPos` | 1/71 | 3 | `0`, `1152620880`, `1152754928`, `1156314723`, `1156442336`, `1156759065`, `1156858460` | last tick position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastWaystepPos` | 1/71 | 3 | `0`, `1152627605`, `1152742544`, `1156314723`, `1156442336`, `1156759065`, `1156858460` | last waypoint position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Moving` | 1/71 | 2 | `01` | is moving | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/OldUnitID` | 1/71 | 3 | `1`, `2`, `3` | previous unit id | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/PreventDriftBack` | 1/71 | 3 | `False` | drift flag | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation` | 1/71 | 3 |  | reservation state | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Direction` | 1/71 | 1 | `0.51064575` | forward vector | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Position` | 1/71 | 3 | `1261.798`, `1262.6545`, `1436.791`, `1453.1543`, `1469`, `1480.1113` | world position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/RectSize` | 1/71 | 3 | `21474836489`, `25769803792` | reservation rectangle, packed as two int32 in one int64 (9x5, 16x6 in the sample) | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/TargetPosition` | 1/71 | 3 |  | target position | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way` | 1/71 | 3 |  | path/waypoints | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way/None` | 1/71 | 3 | `0` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/guid` | 1/71 | 3 | `100433`, `100825`, `101432` | an object guid | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObjectIDCounter` | 71/71 | 71 | `0` | next game-object id; 0 = nothing placed | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/NaturePreset` | 71/71 | 71 |  | nature preset objects | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/NaturePreset/objects` | 71/71 | 71 |  | the preset list | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/NonGameObjectIDCounter` | 71/71 | 71 | `0` | next non-game-object id; 0 = nothing placed | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection` | 71/71 | 71 |  | object groups | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups` | 71/71 | 71 |  | the group list; empty here | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None` | 1/71 | 2 | `416D6269656E745F6172656173` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects` | 1/71 | 1 |  | the object ids that belong to this group | INFERRED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects/None` | 1/71 | 2 | `0400000000004C8B`, `040000000000C88A` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection` | 71/71 | 71 |  | object-group filter tree | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root` | 71/71 | 71 |  | filter root | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter` | 71/71 | 71 |  | filter list | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None` | 71/71 | 72 |  | one filter | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None/Filter` | 71/71 | 72 |  | nested filter | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupFilterCollection/Root/Filter/None/FolderID` | 71/71 | 72 | `1`, `3` | folder the filter belongs to | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/QueuedChangeGUID` | 71/71 | 71 |  | pending change guids | MEASURED |
| `AreaManagerData/None/Data/Content/AreaObjectManager/QueuedDeletes` | 71/71 | 71 |  | pending deletes | MEASURED |

#### `BlueprintManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `BlueprintManager` | 71/71 | 71 |  | blueprints; empty in every map | MEASURED |

#### `CSlotManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `CSlotManager` | 71/71 | 71 |  | construction slots; empty in every map | MEASURED |

#### `CameraSequenceManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `CameraSequenceManager` | 71/71 | 71 |  | camera sequences (campaign maps) | MEASURED |
| `CameraSequenceManager/Sequence` | 3/71 | 22 |  | one camera sequence | INFERRED |
| `CameraSequenceManager/Sequence/ActionCount` | 1/71 | 9 | `1`, `4` | number of actions in the sequence (1..4 measured) | MEASURED |
| `CameraSequenceManager/Sequence/Asset` | 2/71 | 28 |  | the sequence's asset block | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes` | 2/71 | 28 |  | keyframes of the sequence asset | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None` | 2/71 | 196 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None` | 2/71 | 1,336 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Interpolation` | 2/71 | 1,278 | `02` | interpolation mode | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/ManualTangentMode` | 2/71 | 1,012 | `00` | tangent mode | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentIn` | 2/71 | 1,336 | `000080BF00000000`, `56551DC100000000`, `7877CFC000000000`, `B8BB83C000000000`, `B8BB83C000D68FC0`, `B8BB83C080733B41`, `C416ACC000000000`, `C416ACC0002598C0` | in tangent | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentOut` | 2/71 | 1,336 | `0000803F00000000`, `2022A64000000000`, `7877CF4000000000`, `7877CF400000203A`, `B8BB834000000000`, `B8BB834000C817C1`, `B8BB834000EF6840`, `C416AC4000000000` | out tangent | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Time` | 2/71 | 1,154 | `100`, `1167`, `1711`, `2135`, `2365`, `2663`, `2876`, `3187` | a time | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Value` | 2/71 | 764 | `1065353216` (f32 1), `1133608571` (f32 291), `1133608631` (f32 291), `1133608632` (f32 291), `1140123959` (f32 489.8), `1140684488` (f32 506.9), `1141251518` (f32 536.5), `1141837564` (f32 572.2) | a value | INFERRED |
| `CameraSequenceManager/Sequence/Asset/AssetCreationGUIDOverride` | 1/71 | 4 | `101550` | guid override when the asset is created | INFERRED |
| `CameraSequenceManager/Sequence/Asset/BreakableFirstLastTangents` | 2/71 | 28 | `01010101010101` | per-keyframe first/last tangent break flags, one hex byte each (010101… measured) | MEASURED |
| `CameraSequenceManager/Sequence/Asset/GUID` | 1/71 | 20 | `100433`, `100439`, `101121`, `101143`, `101153`, `101248` | an object guid | INFERRED |
| `CameraSequenceManager/Sequence/Asset/ID` | 2/71 | 28 | `03000000`, `07000000`, `0A000000`, `16000000`, `1C000000`, `22000000`, `25000000`, `2A000000` | an object id | INFERRED |
| `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility` | 2/71 | 28 |  | per-keyframe visibility flags | INFERRED |
| `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility/None` | 2/71 | 196 | `00`, `01` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Asset/Length` | 2/71 | 28 | `1392`, `1432`, `2384`, `2794`, `3063`, `3277`, `5846`, `6315` | a length | INFERRED |
| `CameraSequenceManager/Sequence/Asset/Owner` | 1/71 | 26 |  | owner | INFERRED |
| `CameraSequenceManager/Sequence/Asset/SameWeightFirstLastTangents` | 2/71 | 28 | `00000000000000` | per-keyframe first/last tangent weight flags, all 0 measured | MEASURED |
| `CameraSequenceManager/Sequence/Asset/animationStarts` | 2/71 | 28 |  | animation start times | INFERRED |
| `CameraSequenceManager/Sequence/Asset/animationStarts/None` | 2/71 | 138 | `0`, `100`, `1000`, `1167`, `2000`, `5887`, `657`, `7013` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Asset/id` | 2/71 | 28 | `03000000`, `07000000`, `0A000000`, `16000000`, `1C000000`, `22000000`, `25000000`, `2A000000` | an enum/index id | INFERRED |
| `CameraSequenceManager/Sequence/Asset/objectlink` | 2/71 | 28 | `0000000000000000`, `060000000200488A`, `0900000001005883`, `0B00000002004C8A`, `0C00000002004C8A`, `0D00000002004C8A`, `0E00000002004C8A`, `1A0000000000CC8B` | object link | INFERRED |
| `CameraSequenceManager/Sequence/Asset/variation` | 1/71 | 20 | `0` | variation | INFERRED |
| `CameraSequenceManager/Sequence/AssetCount` | 2/71 | 12 | `1`, `16`, `2` | number of assets | INFERRED |
| `CameraSequenceManager/Sequence/Cam` | 2/71 | 21 |  | one camera in the sequence | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes` | 2/71 | 21 |  | the camera's keyframes | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None` | 2/71 | 147 |  | one keyframe | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None` | 2/71 | 1,764 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Interpolation` | 2/71 | 1,764 | `02` | interpolation mode | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/ManualTangentMode` | 2/71 | 1,280 | `00` | tangent mode | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentIn` | 2/71 | 1,764 | `000080BF00000000`, `207DB2BF00FC8EBF`, `30D8C2BF000C57BF`, `4033D3BF0020AE3F`, `A0AAEABF005B9B40`, `B8600BC0009697BF`, `D0270DC000A857BF`, `D0270DC000D859BF` | in tangent | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentOut` | 2/71 | 1,764 | `0000803F00000000`, `207DB23F0034393F`, `30D8C23F0076943F`, `4033D33F0030A93F`, `A0AAEA3F007AC1BF`, `B8600B4000D6993F`, `D0270D4000B8653F`, `D0270D4000D8593F` | out tangent | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Time` | 2/71 | 1,638 | `1001`, `1006`, `1270`, `1667`, `2064`, `2309`, `2560`, `279` | a time | INFERRED |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Value` | 2/71 | 1,584 | `1088519268` (f32 7.046), `1147308113` (f32 906.1), `1147412070` (f32 912.5), `1147441063` (f32 914.2), `1147517728` (f32 918.9), `1147541471` (f32 920.4), `1147545006` (f32 920.6), `1147592960` (f32 923.5) | a value | INFERRED |
| `CameraSequenceManager/Sequence/Cam/BreakableFirstLastTangents` | 2/71 | 21 | `01010101010101` | first/last tangent flags | INFERRED |
| `CameraSequenceManager/Sequence/Cam/ID` | 2/71 | 20 | `02000000`, `04000000`, `05000000`, `06000000`, `08000000`, `0A000000`, `0B000000`, `0C000000` | camera id | INFERRED |
| `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility` | 2/71 | 21 |  | per-keyframe visibility flags | INFERRED |
| `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility/None` | 2/71 | 147 | `00`, `01` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/Cam/Length` | 2/71 | 21 | `2075`, `2549`, `2794`, `2977`, `3063`, `3277`, `580`, `583` | sequence length | INFERRED |
| `CameraSequenceManager/Sequence/Cam/SameWeightFirstLastTangents` | 2/71 | 21 | `00000000000000` | first/last tangent weight flags | INFERRED |
| `CameraSequenceManager/Sequence/CamCount` | 2/71 | 21 | `1` | number of cameras | INFERRED |
| `CameraSequenceManager/Sequence/CamerasAtTime` | 3/71 | 22 |  | camera timeline | INFERRED |
| `CameraSequenceManager/Sequence/Length` | 2/71 | 21 | `2075`, `2549`, `2794`, `2977`, `3063`, `3277`, `580`, `583` | a length | INFERRED |
| `CameraSequenceManager/Sequence/Name` | 3/71 | 22 | `496E74726F2053657175656E6365`, `496E74726F2053657175656E6365207632`, `496E74726F2053657175656E6365207633`, `496E74726F2053657175656E6365207633206661`, `496E74726F5F666C79`, `496E74726F5F666C795F7632`, `4F7574726F2053657175656E6365`, `4F7574726F2053657175656E6365206661737465` | sequence name | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction` | 1/71 | 24 |  | a sequence action | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action` | 1/71 | 24 |  | the action | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes` | 1/71 | 9 |  | action keyframes | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None` | 1/71 | 27 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None` | 1/71 | 522 |  | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Interpolation` | 1/71 | 522 | `02` | interpolation mode | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/ManualTangentMode` | 1/71 | 307 | `00` | tangent mode | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentIn` | 1/71 | 513 | `0044C4BE00000000`, `005B70BF00000000`, `00949EBF00000000`, `207DB2BF00000000`, `30D842BF00000000`, `60C156BF00000000`, `802D58BF00000000`, `808808BF00000000` | in tangent | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentOut` | 1/71 | 511 | `0044C43E00000000`, `005B703F00000000`, `207DB23F00000000`, `30D8423F00000000`, `60C1563F00000000`, `802D583F00000000`, `8088083F00000000`, `842D084000000000` | out tangent | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Time` | 1/71 | 495 | `1201`, `1297`, `142`, `1448`, `1567`, `1818`, `2041`, `2110` | a time | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Value` | 1/71 | 522 | `1082130432` (f32 4), `1106247680` (f32 30), `1109187901` (f32 39.22), `1116718738` (f32 71.89), `1117696085` (f32 79.34), `1117782016` (f32 80), `1118154677` (f32 82.84), `1120746627` (f32 102.6) | a value | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/BreakableFirstLastTangents` | 1/71 | 9 | `010101` | per-keyframe first/last tangent break flags, one hex byte each (010101 measured) | MEASURED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/ID` | 1/71 | 24 | `0E000000`, `0F000000`, `10000000`, `11000000`, `12000000`, `13000000`, `14000000`, `15000000` | action id | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility` | 1/71 | 9 |  | per-keyframe visibility flags | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility/None` | 1/71 | 63 | `00`, `01` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `CameraSequenceManager/Sequence/SequenceAction/Action/Length` | 1/71 | 9 | `1388`, `1392`, `5870`, `6315`, `7450`, `8954`, `8995`, `9435` | action length | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/SameWeightFirstLastTangents` | 1/71 | 9 | `000000` | per-keyframe first/last tangent weight flags, all 0 measured | MEASURED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/ScriptContent` | 1/71 | 15 | `54657874536F75726365732E54657874536F7572` | script payload | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/Action/TimeTick` | 1/71 | 24 | `0`, `5956`, `657`, `7044`, `7162`, `7227`, `777`, `790` | tick the action starts at | INFERRED |
| `CameraSequenceManager/Sequence/SequenceAction/ActionType` | 1/71 | 9 | `1` | action type id | INFERRED |
| `CameraSequenceManager/Sequence/SequenceID` | 3/71 | 21 | `1`, `10`, `11`, `12`, `13`, `2`, `3`, `4` | sequence id | INFERRED |
| `CameraSequenceManager/SequenceCount` | 3/71 | 3 | `1`, `12`, `9` | number of sequences in the file (1, 9, 12 measured) | MEASURED |

#### `DiscoveryManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `DiscoveryManager` | 71/71 | 71 |  | discovery state; empty in every map | MEASURED |

#### `GameObjectManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `GameObjectManager` | 71/71 | 71 |  | game-object bookkeeping | MEASURED |
| `GameObjectManager/GameObjectLabelMap` | 71/71 | 71 |  | id -> label map | MEASURED |
| `GameObjectManager/GameObjectLabelMap/None` | 2/71 | 8 | `-8373317607188594662`, `-8405968704487030781`, `-8779767469263814653`, `-9207609429569044478`, `CQO327_FriendInNeed_PyroBandit01LeaveMap`, `Test`, `captain_ship`, `test` | one id/label pair | MEASURED |

#### `IncidentManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `IncidentManager` | 71/71 | 71 |  | incidents; empty in every map | MEASURED |

#### `IslandManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `IslandManager` | 71/71 | 71 |  | runtime island bookkeeping; empty in every map | MEASURED |

#### `ItemSessionManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `ItemSessionManager` | 71/71 | 71 |  | items and buffs; empty in every map | MEASURED |
| `ItemSessionManager/AreaBuffs` | 71/71 | 71 |  | area buffs | INFERRED |
| `ItemSessionManager/ItemMap` | 71/71 | 71 |  | item map | INFERRED |
| `ItemSessionManager/ProductItem` | 71/71 | 71 |  | product item | INFERRED |
| `ItemSessionManager/SessionBuffs` | 71/71 | 71 |  | session buffs | INFERRED |
| `ItemSessionManager/SetBuffs` | 71/71 | 71 |  | set buffs | INFERRED |

#### `LoadingPierManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `LoadingPierManager` | 71/71 | 71 |  | loading piers; empty in every map | MEASURED |

#### `MessageManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `MessageManager` | 71/71 | 71 |  | queued UI messages; empty in every map | MEASURED |

#### `MilitaryManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `MilitaryManager` | 71/71 | 71 |  | military state; empty in every map | MEASURED |

#### `PathManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `PathManager` | 71/71 | 71 |  | paths; empty in every map | MEASURED |

#### `RegrowManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `RegrowManager` | 71/71 | 71 |  | regrow queues; empty in every map | MEASURED |

#### `SelectionManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SelectionManager` | 71/71 | 71 |  | selection state | MEASURED |
| `SelectionManager/SelectionGroupController` | 63/71 | 63 |  | selection groups | MEASURED |
| `SelectionManager/SelectionGroupController/StoredSelections` | 63/71 | 63 |  | group selections | MEASURED |
| `SelectionManager/StoredSelections` | 8/71 | 8 |  | stored selections | MEASURED |

#### `SessionCameraManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionCameraManager` | 71/71 | 71 |  | saved session cameras | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates` | 71/71 | 71 |  | the editor's saved cameras | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None` | 71/71 | 710 |  | one saved camera | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/Projection` | 71/71 | 710 |  | projection block | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/Projection/Flags` | 71/71 | 710 | `1` | projection flags | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/Projection/NearClip` | 71/71 | 710 | `0.5` | near clip distance | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/View` | 71/71 | 710 |  | eye / up / direction | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/View/Direction` | 71/71 | 710 | `-0.70710677`, `0` (f32 0) | view direction | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/View/From` | 71/71 | 710 | `0` (f32 0), `100` | eye position | MEASURED |
| `SessionCameraManager/EditorSavedCameraStates/None/View/Up` | 71/71 | 710 | `0` (f32 0), `1` | up vector | MEASURED |

#### `SessionCoastManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionCoastManager` | 71/71 | 71 |  | coastline bookkeeping; empty in every map | MEASURED |

#### `SessionEconomyManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionEconomyManager` | 71/71 | 71 |  | economy; empty in every map | MEASURED |

#### `SessionFreeAreaProductivityManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionFreeAreaProductivityManager` | 71/71 | 71 |  | free-area productivity; empty in every map | MEASURED |

#### `SessionParticipantManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionParticipantManager` | 71/71 | 71 |  | participants; empty in every map | MEASURED |

#### `SessionRandomManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionRandomManager` | 71/71 | 71 |  | session random/seed state; empty in every map | MEASURED |

#### `SessionSettings`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionSettings` | 71/71 | 71 |  | session-level settings | MEASURED |
| `SessionSettings/GlobalAmbientName` | 71/71 | 71 | `Moderate_01`, `south_america_caribic_01` | the ambient document stem (e.g. south_america_caribic_01) | PROVEN |
| `SessionSettings/NorthAmbientName` | 1/71 | 1 | `4D006F006400650072006100740065005F003000` | ambient document for the north part, when present | INFERRED |
| `SessionSettings/PlayableArea` | 71/71 | 71 | `1464`, `1520`, `1624`, `1656`, `1856`, `192`, `200`, `424` | same playable rectangle as the template | MEASURED |
| `SessionSettings/SouthAmbientName` | 1/71 | 1 | `4D006F006400650072006100740065005F003000` | ambient document for the south part, when present | INFERRED |

#### `SessionSoundManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SessionSoundManager` | 71/71 | 71 |  | sound handlers | MEASURED |
| `SessionSoundManager/AmbientMoodSoundHandler` | 71/71 | 71 |  | ambient-mood sound handler; empty in every map | MEASURED |
| `SessionSoundManager/EnvironmentHandler` | 71/71 | 71 |  | environment sound handler; empty in every map | MEASURED |

#### `SpawnAreaPoints`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `SpawnAreaPoints` | 71/71 | 71 |  | spawn areas | MEASURED |
| `SpawnAreaPoints/None` | 71/71 | 2,272 | `10`, `11`, `12`, `13`, `14`, `15`, `3`, `4` | repeated unnamed element; FileDB list entries carry no name | PROVEN |
| `SpawnAreaPoints/None/m_AreaPointGrid` | 71/71 | 1,136 |  | spawn points grid; empty here | MEASURED |
| `SpawnAreaPoints/None/m_AreaRect` | 71/71 | 1,136 |  | spawn rectangle; empty here | MEASURED |
| `SpawnAreaPoints/None/m_XSize` | 71/71 | 1,136 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | spawn-area grid width | MEASURED |
| `SpawnAreaPoints/None/m_YSize` | 71/71 | 1,136 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | spawn-area grid height | MEASURED |

#### `StreetOverlayManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `StreetOverlayManager` | 71/71 | 71 |  | street overlay; empty in every map | MEASURED |

#### `TerrainManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `TerrainManager` | 71/71 | 71 |  | the session terrain | PROVEN |
| `TerrainManager/HeightMap` | 71/71 | 71 |  | the session height field | MEASURED |
| `TerrainManager/HeightMap/Height` | 71/71 | 71 | `2817`, `3073`, `3201`, `3329`, `3713`, `4097`, `5121` | height-field edge, 2 samples per cell + 1 | MEASURED |
| `TerrainManager/HeightMap/HeightMap` | 71/71 | 71 | text up to 94,171,774 chars | height samples, one per texel | MEASURED |
| `TerrainManager/HeightMap/Width` | 71/71 | 71 | `2817`, `3073`, `3201`, `3329`, `3713`, `4097`, `5121` | height-field edge, 2 samples per cell + 1 | MEASURED |
| `TerrainManager/WorldSize` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | session map size in cells | MEASURED |

#### `VisitorManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `VisitorManager` | 71/71 | 71 |  | visitors; empty in every map | MEASURED |

#### `WorkforceTransferManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `WorkforceTransferManager` | 71/71 | 71 |  | workforce transfer | MEASURED |
| `WorkforceTransferManager/ParticipantData` | 71/71 | 71 |  | per-participant transfer data; empty in every map | MEASURED |

#### `WorldManager`

| element | maps | occurrences | value domain | definition | status |
|---|---:|---:|---|---|---|
| `WorldManager` | 71/71 | 71 |  | the session's per-cell world grids | MEASURED |
| `WorldManager/EnvironmentGrid` | 71/71 | 71 |  | environment value grid | MEASURED |
| `WorldManager/EnvironmentGrid/EnvironmentGRid` | 71/71 | 71 |  | environment grid (spelling is the game's) | MEASURED |
| `WorldManager/EnvironmentGrid/EnvironmentGRid/val` | 71/71 | 71 | `0` | one environment value per 4x4 cells | MEASURED |
| `WorldManager/EnvironmentGrid/EnvironmentGRid/x` | 71/71 | 71 | `352`, `384`, `400`, `416`, `464`, `512`, `640` | grid width | MEASURED |
| `WorldManager/EnvironmentGrid/EnvironmentGRid/y` | 71/71 | 71 | `352`, `384`, `400`, `416`, `464`, `512`, `640` | grid height | MEASURED |
| `WorldManager/RiverGrid` | 71/71 | 71 |  | session river mask | PROVEN |
| `WorldManager/RiverGrid/bits` | 71/71 | 71 | text up to 1,638,399 chars | bit grid, 1 bit per cell | PROVEN |
| `WorldManager/RiverGrid/x` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid width | MEASURED |
| `WorldManager/RiverGrid/y` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid height | MEASURED |
| `WorldManager/StreetMap` | 71/71 | 71 |  | street assignment grid | MEASURED |
| `WorldManager/StreetMap/StreetID` | 71/71 | 71 |  | street id per cell | MEASURED |
| `WorldManager/StreetMap/StreetID/val` | 71/71 | 71 | text up to 13,107,199 chars | one street id per cell; 0 = none | MEASURED |
| `WorldManager/StreetMap/StreetID/x` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid width | MEASURED |
| `WorldManager/StreetMap/StreetID/y` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid height | MEASURED |
| `WorldManager/StreetMap/VarMapData` | 14/71 | 14 |  | sparse per-cell variant map (blocks + default) | MEASURED |
| `WorldManager/StreetMap/VarMapData/SparseEnabled` | 14/71 | 14 | `True` | sparse storage flag | MEASURED |
| `WorldManager/StreetMap/VarMapData/block` | 14/71 | 28 |  | one explicit block of the sparse map | MEASURED |
| `WorldManager/StreetMap/VarMapData/block/default` | 14/71 | 14 |  | the block's default fill | MEASURED |
| `WorldManager/StreetMap/VarMapData/block/default/None` | 14/71 | 14 |  | default fill value | MEASURED |
| `WorldManager/StreetMap/VarMapData/block/mode` | 14/71 | 28 | `False`, `True` | block mode flag | MEASURED |
| `WorldManager/StreetMap/VarMapData/block/x` | 14/71 | 14 | `16` | grid width | MEASURED |
| `WorldManager/StreetMap/VarMapData/block/y` | 14/71 | 14 | `16` | grid height | MEASURED |
| `WorldManager/StreetMap/VarMapData/x` | 14/71 | 14 | `1536`, `1600`, `1664`, `1856`, `2048` | grid width | MEASURED |
| `WorldManager/StreetMap/VarMapData/y` | 14/71 | 14 | `1536`, `1600`, `1664`, `1856`, `2048` | grid height | MEASURED |
| `WorldManager/Water` | 71/71 | 71 |  | session water mask | PROVEN |
| `WorldManager/Water/bits` | 71/71 | 71 | text up to 1,638,399 chars | bit grid, 1 bit per cell, 1856^2/8 bytes | PROVEN |
| `WorldManager/Water/x` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid width | MEASURED |
| `WorldManager/Water/y` | 71/71 | 71 | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` | grid height | MEASURED |

## 5. Optional paths

211 of 325 `gamedata` paths are not in every map; all sit under
`AreaManagerData/.../AreaObjectManager` — the map-specific placed objects and editor annotations.

| element | maps | value domain |
|---|---:|---|
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None` | 3/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/AmbientAreaName` | 1/71 | `Moderate_0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/InnerRadius` | 1/71 | `1116471296` (f32 70), `1117782016` (f32 80), `1123680256` (f32 125) |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/IsEnabled` | 1/71 | `00` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/AmbientArea/OuterRadius` | 1/71 | `1121058816` (f32 105), `1124204544` (f32 130), `1126170624` (f32 160) |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Author` | 1/71 | `jgihr` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/Color` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/CommentBox/CommentText` | 1/71 | `See https:` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Direction` | 2/71 | `0.7853982`, `0.78539824`, `0.7853985` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ID` | 3/71 | `-8368813998971289598`, `-8405968704487030781`, `-8409346404207558652`, `-8446501101133365244`, `-8482529889562394618`, `-8553461583693479935`, `-8779767469263814653`, `-9010576945871585279` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh` | 3/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/DyeColorDetail` | 1/71 | `-1` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags` | 3/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Flags/flags` | 3/71 | `1` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Orientation` | 3/71 | `0` (f32 0), `-0.38268346`, `0` (f32 0), `0.38268358` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/Scale` | 1/71 | `1090739953` (f32 8.211) |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData` | 3/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` | 3/71 | `100` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ObjectFolderID` | 3/71 | `0`, `3` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID` | 3/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/ParticipantID/id` | 3/71 | `8` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/Position` | 3/71 | `0` (f32 0), `1013.5`, `1273.5`, `1310.993`, `1488.5`, `1531.5`, `1549.7057`, `19.247568` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/EditorObject/objects/None/guid` | 3/71 | `1000124`, `1000126`, `1000330`, `101386`, `101402`, `101882`, `102327`, `102504` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attackable` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Attacker` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Collector/Collected` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BasePosition` | 1/71 | `-1082130432`, `1156314723` (f32 1888), `1156442336` (f32 1903), `1156759065` (f32 1942), `1156858460` (f32 1954) |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/BaseRotation` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Commands` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/SpecialAssignment` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/Stance` | 1/71 | `03` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateMain` | 1/71 | `05` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachObject/ObjectID` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/AttachRadius` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Object/ObjectID` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalAngleWS` | 1/71 | `-1082130432` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/OptimalAttackMovementData/OptimalDistanceWS` | 1/71 | `-1082130432` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/Radius` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateParams/StateOnQuitPassiveAttack` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/CommandQueue/StateSub` | 1/71 | `01` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Direction` | 1/71 | `0.51064575` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Draggable/Dragger` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/CurrentSequence` | 1/71 | `-1`, `1` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/OverrideSequence` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/FeedbackController/SequenceStartTime` | 1/71 | `100` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ID` | 1/71 | `-8373317602893627363`, `-8373317607188594662`, `-8405968691602128884` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Infolayer/Icons` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ItemContainer/KamikazeDecal` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Flags/flags` | 1/71 | `1` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/Orientation` | 1/71 | `0` (f32 0), `-1`, `0` (f32 0), `0.25255778` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceID` | 1/71 | `1000`, `2000` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime` | 1/71 | `100`, `265200` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/Dirty` | 1/71 | `01` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Mesh/SequenceData/IdleSequenceID` | 1/71 | `1000`, `2000` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/MetaPersistent/MetaID` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Nameable` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ObjectFolderID` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ParticipantID/id` | 1/71 | `8` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Position` | 1/71 | `0` (f32 0), `1437.6119`, `1451.6426`, `1887.6996`, `1903.2773`, `1941.9406`, `1954.0737` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/PlannedLoad` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/RouteStatus/RouteStatus` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetBuildingID` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/PropertyTradeRouteVehicle/TargetLoadingHarbour` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/ObjectWasVisible/None` | 1/71 | `False` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/OverwriteVisualParticipant` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/QuestObject/QuestIDs` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Rentable/Tenant` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Selection` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Sellable/allowedBuyers` | 1/71 | `12336`, `12593` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/ShipMaintenance` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/SoundEmitter/TimeBudget` | 1/71 | `100`, `200`, `400` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/ElectricityUpgrades` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/HasElectricity` | 1/71 | `False` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeGUIDs` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/UpgradeList/UpgradeSets` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/ArrivalTimer` | 1/71 | `1234567` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/CombatRange` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingForce` | 1/71 | `EB29D2B9AEA2463A` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/DriftingOffset` | 1/71 | `002852BF0080C13F` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDeltaDirDelta` | 1/71 | `-1.0344465E-07`, `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirLogic` | 1/71 | `0.51064575` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastDirView` | 1/71 | `0.51064575` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastPos` | 1/71 | `0`, `1152620880`, `1152754928`, `1156314723`, `1156442336`, `1156759065`, `1156858460` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastTickPos` | 1/71 | `0`, `1152620880`, `1152754928`, `1156314723`, `1156442336`, `1156759065`, `1156858460` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/LastWaystepPos` | 1/71 | `0`, `1152627605`, `1152742544`, `1156314723`, `1156442336`, `1156759065`, `1156858460` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Moving` | 1/71 | `01` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/OldUnitID` | 1/71 | `1`, `2`, `3` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/PreventDriftBack` | 1/71 | `False` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Direction` | 1/71 | `0.51064575` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/Position` | 1/71 | `1261.798`, `1262.6545`, `1436.791`, `1453.1543`, `1469`, `1480.1113` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Reservation/RectSize` | 1/71 | `21474836489`, `25769803792` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/TargetPosition` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/Walking/Way/None` | 1/71 | `0` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/GameObject/objects/None/guid` | 1/71 | `100433`, `100825`, `101432` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None` | 1/71 | `416D6269656E745F6172656173` |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects` | 1/71 |  |
| `AreaManagerData/None/Data/Content/AreaObjectManager/ObjectGroupCollection/ObjectGroups/None/GameObjects/None` | 1/71 | `0400000000004C8B`, `040000000000C88A` |
| `CameraSequenceManager/Sequence` | 3/71 |  |
| `CameraSequenceManager/Sequence/ActionCount` | 1/71 | `1`, `4` |
| `CameraSequenceManager/Sequence/Asset` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Interpolation` | 2/71 | `02` |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/ManualTangentMode` | 2/71 | `00` |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentIn` | 2/71 | `000080BF00000000`, `56551DC100000000`, `7877CFC000000000`, `B8BB83C000000000`, `B8BB83C000D68FC0`, `B8BB83C080733B41`, `C416ACC000000000`, `C416ACC0002598C0` |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/TangentOut` | 2/71 | `0000803F00000000`, `2022A64000000000`, `7877CF4000000000`, `7877CF400000203A`, `B8BB834000000000`, `B8BB834000C817C1`, `B8BB834000EF6840`, `C416AC4000000000` |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Time` | 2/71 | `100`, `1167`, `1711`, `2135`, `2365`, `2663`, `2876`, `3187` |
| `CameraSequenceManager/Sequence/Asset/AllKeyframes/None/None/Value` | 2/71 | `1065353216` (f32 1), `1133608571` (f32 291), `1133608631` (f32 291), `1133608632` (f32 291), `1140123959` (f32 489.8), `1140684488` (f32 506.9), `1141251518` (f32 536.5), `1141837564` (f32 572.2) |
| `CameraSequenceManager/Sequence/Asset/AssetCreationGUIDOverride` | 1/71 | `101550` |
| `CameraSequenceManager/Sequence/Asset/BreakableFirstLastTangents` | 2/71 | `01010101010101` |
| `CameraSequenceManager/Sequence/Asset/GUID` | 1/71 | `100433`, `100439`, `101121`, `101143`, `101153`, `101248` |
| `CameraSequenceManager/Sequence/Asset/ID` | 2/71 | `03000000`, `07000000`, `0A000000`, `16000000`, `1C000000`, `22000000`, `25000000`, `2A000000` |
| `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/KeyframeTypeVisibility/None` | 2/71 | `00`, `01` |
| `CameraSequenceManager/Sequence/Asset/Length` | 2/71 | `1392`, `1432`, `2384`, `2794`, `3063`, `3277`, `5846`, `6315` |
| `CameraSequenceManager/Sequence/Asset/Owner` | 1/71 |  |
| `CameraSequenceManager/Sequence/Asset/SameWeightFirstLastTangents` | 2/71 | `00000000000000` |
| `CameraSequenceManager/Sequence/Asset/animationStarts` | 2/71 |  |
| `CameraSequenceManager/Sequence/Asset/animationStarts/None` | 2/71 | `0`, `100`, `1000`, `1167`, `2000`, `5887`, `657`, `7013` |
| `CameraSequenceManager/Sequence/Asset/id` | 2/71 | `03000000`, `07000000`, `0A000000`, `16000000`, `1C000000`, `22000000`, `25000000`, `2A000000` |
| `CameraSequenceManager/Sequence/Asset/objectlink` | 2/71 | `0000000000000000`, `060000000200488A`, `0900000001005883`, `0B00000002004C8A`, `0C00000002004C8A`, `0D00000002004C8A`, `0E00000002004C8A`, `1A0000000000CC8B` |
| `CameraSequenceManager/Sequence/Asset/variation` | 1/71 | `0` |
| `CameraSequenceManager/Sequence/AssetCount` | 2/71 | `1`, `16`, `2` |
| `CameraSequenceManager/Sequence/Cam` | 2/71 |  |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes` | 2/71 |  |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None` | 2/71 |  |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None` | 2/71 |  |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Interpolation` | 2/71 | `02` |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/ManualTangentMode` | 2/71 | `00` |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentIn` | 2/71 | `000080BF00000000`, `207DB2BF00FC8EBF`, `30D8C2BF000C57BF`, `4033D3BF0020AE3F`, `A0AAEABF005B9B40`, `B8600BC0009697BF`, `D0270DC000A857BF`, `D0270DC000D859BF` |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/TangentOut` | 2/71 | `0000803F00000000`, `207DB23F0034393F`, `30D8C23F0076943F`, `4033D33F0030A93F`, `A0AAEA3F007AC1BF`, `B8600B4000D6993F`, `D0270D4000B8653F`, `D0270D4000D8593F` |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Time` | 2/71 | `1001`, `1006`, `1270`, `1667`, `2064`, `2309`, `2560`, `279` |
| `CameraSequenceManager/Sequence/Cam/AllKeyframes/None/None/Value` | 2/71 | `1088519268` (f32 7.046), `1147308113` (f32 906.1), `1147412070` (f32 912.5), `1147441063` (f32 914.2), `1147517728` (f32 918.9), `1147541471` (f32 920.4), `1147545006` (f32 920.6), `1147592960` (f32 923.5) |
| `CameraSequenceManager/Sequence/Cam/BreakableFirstLastTangents` | 2/71 | `01010101010101` |
| `CameraSequenceManager/Sequence/Cam/ID` | 2/71 | `02000000`, `04000000`, `05000000`, `06000000`, `08000000`, `0A000000`, `0B000000`, `0C000000` |
| `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility` | 2/71 |  |
| `CameraSequenceManager/Sequence/Cam/KeyframeTypeVisibility/None` | 2/71 | `00`, `01` |
| `CameraSequenceManager/Sequence/Cam/Length` | 2/71 | `2075`, `2549`, `2794`, `2977`, `3063`, `3277`, `580`, `583` |
| `CameraSequenceManager/Sequence/Cam/SameWeightFirstLastTangents` | 2/71 | `00000000000000` |
| `CameraSequenceManager/Sequence/CamCount` | 2/71 | `1` |
| `CameraSequenceManager/Sequence/CamerasAtTime` | 3/71 |  |
| `CameraSequenceManager/Sequence/Length` | 2/71 | `2075`, `2549`, `2794`, `2977`, `3063`, `3277`, `580`, `583` |
| `CameraSequenceManager/Sequence/Name` | 3/71 | `496E74726F2053657175656E6365`, `496E74726F2053657175656E6365207632`, `496E74726F2053657175656E6365207633`, `496E74726F2053657175656E6365207633206661`, `496E74726F5F666C79`, `496E74726F5F666C795F7632`, `4F7574726F2053657175656E6365`, `4F7574726F2053657175656E6365206661737465` |
| `CameraSequenceManager/Sequence/SequenceAction` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Interpolation` | 1/71 | `02` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/ManualTangentMode` | 1/71 | `00` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentIn` | 1/71 | `0044C4BE00000000`, `005B70BF00000000`, `00949EBF00000000`, `207DB2BF00000000`, `30D842BF00000000`, `60C156BF00000000`, `802D58BF00000000`, `808808BF00000000` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/TangentOut` | 1/71 | `0044C43E00000000`, `005B703F00000000`, `207DB23F00000000`, `30D8423F00000000`, `60C1563F00000000`, `802D583F00000000`, `8088083F00000000`, `842D084000000000` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Time` | 1/71 | `1201`, `1297`, `142`, `1448`, `1567`, `1818`, `2041`, `2110` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/AllKeyframes/None/None/Value` | 1/71 | `1082130432` (f32 4), `1106247680` (f32 30), `1109187901` (f32 39.22), `1116718738` (f32 71.89), `1117696085` (f32 79.34), `1117782016` (f32 80), `1118154677` (f32 82.84), `1120746627` (f32 102.6) |
| `CameraSequenceManager/Sequence/SequenceAction/Action/BreakableFirstLastTangents` | 1/71 | `010101` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/ID` | 1/71 | `0E000000`, `0F000000`, `10000000`, `11000000`, `12000000`, `13000000`, `14000000`, `15000000` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility` | 1/71 |  |
| `CameraSequenceManager/Sequence/SequenceAction/Action/KeyframeTypeVisibility/None` | 1/71 | `00`, `01` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/Length` | 1/71 | `1388`, `1392`, `5870`, `6315`, `7450`, `8954`, `8995`, `9435` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/SameWeightFirstLastTangents` | 1/71 | `000000` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/ScriptContent` | 1/71 | `54657874536F75726365732E54657874536F7572` |
| `CameraSequenceManager/Sequence/SequenceAction/Action/TimeTick` | 1/71 | `0`, `5956`, `657`, `7044`, `7162`, `7227`, `777`, `790` |
| `CameraSequenceManager/Sequence/SequenceAction/ActionType` | 1/71 | `1` |
| `CameraSequenceManager/Sequence/SequenceID` | 3/71 | `1`, `10`, `11`, `12`, `13`, `2`, `3`, `4` |
| `CameraSequenceManager/SequenceCount` | 3/71 | `1`, `12`, `9` |
| `GameObjectManager/GameObjectLabelMap/None` | 2/71 | `-8373317607188594662`, `-8405968704487030781`, `-8779767469263814653`, `-9207609429569044478`, `CQO327_FriendInNeed_PyroBandit01LeaveMap`, `Test`, `captain_ship`, `test` |
| `SelectionManager/SelectionGroupController` | 63/71 |  |
| `SelectionManager/SelectionGroupController/StoredSelections` | 63/71 |  |
| `SelectionManager/StoredSelections` | 8/71 |  |
| `SessionSettings/NorthAmbientName` | 1/71 | `4D006F006400650072006100740065005F003000` |
| `SessionSettings/SouthAmbientName` | 1/71 | `4D006F006400650072006100740065005F003000` |
| `WorldManager/StreetMap/VarMapData` | 14/71 |  |
| `WorldManager/StreetMap/VarMapData/SparseEnabled` | 14/71 | `True` |
| `WorldManager/StreetMap/VarMapData/block` | 14/71 |  |
| `WorldManager/StreetMap/VarMapData/block/default` | 14/71 |  |
| `WorldManager/StreetMap/VarMapData/block/default/None` | 14/71 |  |
| `WorldManager/StreetMap/VarMapData/block/mode` | 14/71 | `False`, `True` |
| `WorldManager/StreetMap/VarMapData/block/x` | 14/71 | `16` |
| `WorldManager/StreetMap/VarMapData/block/y` | 14/71 | `16` |
| `WorldManager/StreetMap/VarMapData/x` | 14/71 | `1536`, `1600`, `1664`, `1856`, `2048` |
| `WorldManager/StreetMap/VarMapData/y` | 14/71 | `1536`, `1600`, `1664`, `1856`, `2048` |

## 6. Present but empty in every map

No child element in any map: `AIUnitManager`, `ActiveTradeManager`, `AnimalManager`, `AreaLinks`, `AreaManager`, `BlueprintManager`, `CSlotManager`, `DiscoveryManager`, `IncidentManager`, `IslandManager`, `LoadingPierManager`, `MessageManager`, `MilitaryManager`, `PathManager`, `RegrowManager`, `SessionCoastManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `StreetOverlayManager`, `VisitorManager`.
