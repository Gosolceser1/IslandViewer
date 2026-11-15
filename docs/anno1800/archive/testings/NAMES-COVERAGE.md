# Name catalog vs schema

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-02 (mtime)
Supersedes: -        Superseded by: -

Catalog names come from each document's own dictionary (`NAMES.csv`); schema names come
from the embedded XML schemas. `missing` = the game declares it, our schema does not.

| family | catalog tags | schema tags | missing tags | catalog attrs | schema attrs | missing attrs |
|---|---:|---:|---:|---:|---:|---:|
| `height page .ctt` | 4 | 5 | 0 | 5 | 5 | 0 |
| `island gamedata.data` | 110 | 102 | 60 | 68 | 119 | 20 |
| `island rd3d.data` | 20 | 20 | 1 | 42 | 38 | 5 |
| `island/session info` | 16 | 8 | 9 | 26 | 12 | 14 |
| `mesh page .tmc` | 3 | 4 | 0 | 10 | 10 | 0 |
| `session gamedata.data` | 102 | 102 | 61 | 68 | 119 | 31 |

## Missing names

### `island gamedata.data`

tags: `AIConstructionManager`, `AIUnitManager`, `Action`, `ActiveTradeManager`, `AdditionalAreaEffects`, `AdditionalSessionEffects`, `AllKeyframes`, `AreaBuffs`, `AreaLinks`, `AreaManager`, `Asset`, `BlueprintManager`, `CSelectionCursorManager`, `CSlotManager`, `CoopPingManager`, `CurrentSeason`, `DiscoveryManager`, `DynamicObjectGroupCollection`, `DynamicRangeSources`, `EnvironmentHandler`, `GameObjectLabelMap`, `GameObjectManager`, `IncidentManager`, `IslandManager`, `ItemMap`, `ItemSessionManager`, `LoadingPierManager`, `MemorizeManager`, `MessageManager`, `MilitaryManager`, `MinimapManager`, `MonumentEventArea`, `MonumentEventCooldown`, `NextSeason`, `OverwriteSeasons`, `Owner`, `ParticipantData`, `PathManager`, `PlannedSettlements`, `PreviewAudio`, `ProductItem`, `SequenceAction`, `SessionBuffs`, `SessionCoastManager`, `SessionCooldownManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `SetBuffs`, `SnapPartner`, `SpecialItemRewardsEarned`, `StreetOverlayManager`, `TrackedPaths`, `UsedSeasons`, `VisitorManager`, `WaterManager`, `WorkforceTransferManager`, `animationStarts`, `default`

attributes: `ActionCount`, `ActionType`, `AddedTime`, `AssetCount`, `Begin`, `ExecuteOnScriptCancel`, `FOV`, `FilePath`, `Interpolation`, `ManualTangentMode`, `PreviewAudioCount`, `ScriptPath`, `SequenceActionName`, `SequenceID`, `TangentIn`, `TangentOut`, `Time`, `TimeTick`, `Value`, `objectlink`

### `island rd3d.data`

tags: `Nodes`

attributes: `HasMesh`, `MaxY`, `MinY`, `l`, `z`

### `island/session info`

tags: `Config`, `Difficulty`, `Element`, `MapTemplate`, `MineSlotMapping`, `RandomIslandConfig`, `RandomlyPlacedThirdParties`, `TemplateElement`, `Type`

attributes: `ElementCount`, `ElementType`, `FertilityGuids`, `InitialPlayableArea`, `IsEnlargedTemplate`, `IslandLabel`, `Locked`, `MapFilePath`, `PlayableArea`, `RandomizeFertilities`, `Rotation90`, `Size`, `SourceLayerGridName`, `SourceLayerGridUUID`

### `session gamedata.data`

tags: `AIConstructionManager`, `AIUnitManager`, `Action`, `ActiveTradeManager`, `AdditionalAreaEffects`, `AdditionalSessionEffects`, `AllKeyframes`, `AreaBuffs`, `AreaLinks`, `AreaManager`, `Asset`, `BlueprintManager`, `CSelectionCursorManager`, `CSlotManager`, `Constraint`, `CoopPingManager`, `CurrentSeason`, `DiscoveryManager`, `DynamicObjectGroupCollection`, `DynamicRangeSources`, `EnvironmentHandler`, `FogOfWarGrid`, `GameObjectLabelMap`, `GameObjectManager`, `IncidentManager`, `IslandManager`, `ItemMap`, `ItemSessionManager`, `LoadingPierManager`, `MemorizeManager`, `MessageManager`, `MilitaryManager`, `MinimapManager`, `MonumentEventArea`, `MonumentEventCooldown`, `NextSeason`, `OverwriteSeasons`, `Owner`, `ParticipantData`, `PathManager`, `PlannedSettlements`, `PreviewAudio`, `ProductItem`, `SequenceAction`, `SequenceConstraint`, `SessionBuffs`, `SessionCoastManager`, `SessionCooldownManager`, `SessionEconomyManager`, `SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`, `SetBuffs`, `StreetOverlayManager`, `TrackedPaths`, `UsedSeasons`, `VisitorManager`, `WaterManager`, `WorkforceTransferManager`, `animationStarts`, `default`

attributes: `ActionCount`, `ActionType`, `AddedTime`, `AssetCount`, `AssetCreationGUIDOverride`, `Begin`, `ConstraintCount`, `ConstraintType`, `EditorSessionGUID`, `ExecuteOnScriptCancel`, `FarClipPlane`, `FilePath`, `GUID`, `HasFogOfWarGrid`, `Interpolation`, `ManualTangentMode`, `NorthAmbientName`, `PreviewAudioCount`, `ScriptContent`, `ScriptPath`, `SequenceActionName`, `SequenceID`, `SouthAmbientName`, `TangentIn`, `TangentOut`, `Target`, `Time`, `TimeTick`, `Value`, `objectlink`, `variation`
