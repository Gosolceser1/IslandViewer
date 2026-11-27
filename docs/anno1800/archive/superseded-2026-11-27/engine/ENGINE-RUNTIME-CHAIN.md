# The engine's runtime chain

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

The game writes one log per run into
`%USERPROFILE%\Documents\Anno 1800\log\Anno1800_LOGFILE_<machine>_<date>.log` and keeps only the
newest. The run captured here is build `Anno7 Steam Goldmaster Win64 Release-Static
v18.4.1412158.165273` (2024-11-11), 912 lines, session started 16:11:53.

This is the engine telling us the order in its own words. It closes the biggest gap in the
sequence: **sessions come from `.a7t` map templates, and islands are loaded per session by
`rd3d.data`.**

## What the log shows, in order

| Time | Thread | Message | Meaning |
|---|---|---|---|
| 16:11:53 | 26532 | `CGameClient::Run: BuildString` | process start |
| 16:11:53 | 26532 | `Failed to open …/config\engine.ini` ×2 | first run; defaults are used and the file is written |
| 16:11:57 | 26532 | `COutputWindow::Create: Display 0: 3840 x 2160` | window |
| 16:11:57 | 26532 | `CDevice3D11::Create: Created DirectX11 device with feature level 11.0` | **DX11 device** |
| 16:11:58 | 26532 | `CShaderManager::InitDirectories: Using precompiled shader path: '…/Documents/Anno 1800/shaders/'` | shader cache root |
| 16:12:04 | 26532 | `CSessionManager::CreateSession: Created session ID -1:'Default'` | the UI/menu session |
| 16:12:06 | 26532 | `CToolOneDataLoader::FinalizeLoad: b801069931382ddd Final checksum` | asset database loaded and checksummed |
| 16:12:06 | 26532 | `CAccountSettings::InitializeTextAndAudioLanguage` | language |
| 16:12:08 | 26532 | `UI-Flow: Start Waiting for RenderEngine` | UI waits for the renderer |
| 16:12:16 | 26532 | `CRenderEngine::BeginFrame: All managers and renderers finished loading their most essential resources` | **essentials gate** |
| 16:12:16 | 12692 | `UI-Flow: RenderEngine Finished` → `TextLanguage` → `SceneLoading` → `Epilepsy` → `Intro` | UI boot |
| 16:12:29 | 12692 | `UI-Flow: Startup Complete (A)` | main menu |
| 16:13:23 | 26532 | `CRenderInterface::ProcessSessionCreate` ×6 | six sessions created |
| 16:13:23 | 12692 | `CSessionLoaderJob::StartLoading: add loading job to scheduler...` ×6 | one job per session |
| 16:13:24 | 29212 | `CSessionLoaderJob::Execute: Creating new session <path>.a7t` | **map template** |
| 16:13:24 | 29212 | `CMapGenerator::CreateRandomMapInternal: MapGenerator Seed: N` ×5 | procedural map |
| 16:13:24 | 29212 | `CSessionLoaderJob::Execute: New session created with result true` ×5 | |
| 16:13:24 | 26532 | `ProcessSessionCreateTerrain: Creating terrain for session '<name>'` ×5 | terrain per session |
| 16:13:24 | 26532 | `CSession::LoadIsland: Starting island loading ('…\<island>.a7m\|rd3d.data')` ×**210** | **island loads** |
| 16:13:25 | pool | `CSession::ProcessResource: Serializing island file...` → `...Finished island serialization` ×210 | island serialization |
| 16:13:26 | 26532 | `CSession::DoFinalizeLoading: Finalizing session...` → `Session finalization finished` ×5 | |
| 16:13:23–32 | 26532 | `CSessionLoaderJob::PublishSession: Finished loading <guid>` ×6 | publish |

## The six sessions

| Session | GUID | Map template (`.a7t`) |
|---|---:|---|
| Session Worldmap | 180039 | — (no `.a7t` logged) |
| SouthAmerica_Session | 180025 | — |
| SunkenTreasures_Session | 110934 | `data/dlc01/sessions/maps/sunken_treasures/moderate_continental_01/moderate_c_01.a7t` |
| Arctic Session | 180045 | — |
| African_Session | 112132 | `data/dlc06/sessions/maps/land_of_lions/colony02_01/colony02_01.a7t` |
| Europe_Session | 180023 | `data/dlc03/sessions/maps/colony_03_sp/colony_03_sp.a7t` |

## `.a7t` is the session template

`moderate_c_01.a7t` is an RDA 2.2 archive, 7,841,535 B, with exactly one entry:

| Entry | Stored | Size | Flags |
|---|---:|---:|---|
| `gamedata.data` | 7,840,666 | 41,736,149 | Compressed |

It is a FileDB **v1** document (`BBDom` reads it: 79 tag names, 46 attribute names). Its vocabulary
is the session, not the island:

```
GameSessionManager, SessionSettings, SessionRandomManager, TerrainManager, HeightMap,
SessionCameraManager, EditorSavedCameraStates, View, Projection, MessageManager,
GameObjectManager, GameObjectLabelMap, DynamicObjectGroupCollection, ObjectGroups,
SessionParticipantManager, IslandManager, MinimapManager, SessionCoastManager, WorldManager,
StreetMap, StreetID, VarMapData, Water, RiverGrid, EnvironmentGrid, EnvironmentGRid,
PathManager, SessionEconomyManager, DiscoveryManager, RegrowManager, SessionSoundManager,
AmbientMoodSoundHandler, EnvironmentHandler, ActiveTradeManager, StreetOverlayManager,
SelectionManager, SelectionGroupController, StoredSelections, IncidentManager,
CameraSequenceManager, Sequence, CamerasAtTime, Cam, AllKeyframes, KeyframeTypeVisibility,
SequenceAction, Action, Asset, animationStarts, Owner, AIUnitManager, AIConstructionManager,
PlannedSettlements, AnimalManager, CSlotManager, VisitorManager, ItemSessionManager, ItemMap,
ProductItem, SetBuffs, SessionBuffs, AreaBuffs, MilitaryManager, BlueprintManager,
LoadingPierManager, SessionFreeAreaProductivityManager, WorkforceTransferManager,
ParticipantData, WaterManager, AreaManager, AreaLinks, AreaIDs, SpawnAreaPoints,
m_AreaPointGrid, m_AreaRect, AreaManagerData
```

Attributes: `FileVersion`, `GlobalAmbientName`, `PlayableArea`, `WorldSize`, `Width`, `Height`,
`HeightMap`, camera fields, sequence fields, `ByteCount`, `Data`, …

Two consequences:

1. **`GlobalAmbientName` exists at session level too.** The island's `gamedata` carries it, and so
   does the session template. The ambient chain is therefore session → island, both named, and the
   file resolves under `config/engine/ambientsettings/local/`.
2. **`CameraSequenceManager` lives in the session template**, with `Sequence`, `CamerasAtTime`,
   `Cam`, `AllKeyframes`, `SequenceAction`, `Asset` — the same vocabulary as the `.a6cam` file.
   So camera sequences are session data, and the `.a6cam` is their asset form.
3. **No `MaterialSet` field exists in the session document.** The set can only be named by the
   island's own `rd3d` document: the reader takes `Terrain/MaterialSetFileName`
   (`src\IslandEditor.Sequence\IslandSceneLoader.cs:164,497-502`) and falls back to the profile's
   `DefaultMaterialSetName` only when that field is absent. The set is therefore island-named when
   the document names one, engine-side default otherwise.

## Where the chain now stands

| Link | Evidence | State |
|---|---|---|
| engine.ini | log line + file | **proven** |
| file.db → checksum.db | log checksum + our `[1]`/`[2]` | **proven** |
| archives in `ArchiveFiles` order | our index, 38 archives | **proven** |
| assets / properties / templates | log `FinalizeLoad` + our S3 | **proven** |
| session list | log `ProcessSessionCreate` ×6 | **proven at runtime** |
| session → `.a7t` map template | log `Creating new session <path>.a7t` | **proven** |
| map generation | log `CMapGenerator` seed | **proven** |
| session → terrain | log `ProcessSessionCreateTerrain` | **proven** |
| island → `.a7m\|rd3d.data` | log `CSession::LoadIsland` ×210 | **proven** |
| island pages (`.ctt` / `.tmc`) | our `GameIsland` + S5/S6 | **proven** |
| ambient | island + session `GlobalAmbientName` | **proven** |
| vegetation | `VegetationPropSetName` → `prop_sets.xml` | **proven** |
| material set | island `rd3d` `Terrain/MaterialSetFileName`, else the profile's `DefaultMaterialSetName` | **proven** (reader: `IslandSceneLoader.cs:164,497-502`) |
| which island instances a session places | `IslandManager` in `.a7t`; instance list not yet decoded | **open** |
| page residency policy (which LOD loads when) | not logged | **open** |
| object / water / prop parameters | not logged | **open** |

## What the log does not show

The log only names **sessions, terrains and islands**. It does not log individual texture, model,
material or shader loads, so the per-asset order has to come from the readers (our `--stream` run)
and from the exe, not from the log.

The log also confirms the editor's own choice is right: the engine creates a session first, then
loads terrain, then islands — it does not load a global island list at boot.

## The DX12 run (19:17:50)

The next run used a different device and is the proof that the engine's DX12 path is real:

```
engine.ini  RenderEngine.DeviceType = "DX12"
rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0
                                 for adapter 'NVIDIA GeForce RTX 4090'
rd3d::CCommandList12::Create: Failed querying ID3D12DebugCommandList1!   (×18, harmless)
rd3d::CTexture12::CreateViews: CreateShaderResourceView failed!          (missing source texture)
```

Same build, same `data`, same shaders, same session/island order — only the device changed. The
DX12 run also creates its own shader cache:

| Artifact | Path | Size |
|---|---|---:|
| PSO cache | `…\Documents\Anno 1800\shaders\precompiled\pso_cache.xml` | 51,330,911 B |
| compiled effects | `…\Documents\Anno 1800\shaders\precompiled\*.fxo` | 47 files / 56,138,623 B |

The cache key is three 32-hex hashes, e.g.
`1322b0adf14ac311be950389d1a13dc9_2b6c60aaf458c27e47d4b7dbc638fa56_55639e54cdeabecfd049344988886cfb.fxo`.

`pso_cache.xml` is `<CachedPSOs><PSO><Hash><LastUsage><Size><Data>` where `Data` is a CDATA blob
holding the serialized pipeline (DXBC/DXIL shaders, `PSV0`/`ISGN`/`OSGN` signatures and the render
state). It is a cache, not a definition: the definitions are still the shipped `.fx`/`.fxh`.

Consequences for the editor:

1. **DX12 is not a gamble.** The engine itself runs the same content on DX12 feature level 12.0.
2. `CTexture12::CreateViews` is the engine's failure mode for a missing texture: the SRV creation
   fails and the draw is skipped. Our `Dx12Texture` must produce the same explicit omission, not a
   placeholder colour.
3. The engine resolves missing assets through `data/dev/graphics/placeholder/placeholder.{ifo,cfg,bfg}`
   (also absent in this install) and logs `Failed to open file …` for each. That is the same
   `NOT FOUND` → omission rule the editor uses.

