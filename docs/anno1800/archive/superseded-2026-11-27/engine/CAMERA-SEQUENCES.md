# Sequences

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

The game uses the word *sequence* for four different things. Three of them are code; one is a
document format. This note separates them, because only one of them is a timeline the editor can
play back.

## 1. Camera sequence — engine object, `.a6cam`

Proven from the shipped code (`data\script\benchmark\bench.lua`,
`data\script\benchmark\benchmark.lua`; the Python sources are not shipped, only
`benchmark\__pycache__\bench.cpython-35.pyc`) and from `Anno1800.exe`:

| Binding | Where | Signature |
|---|---|---|
| `session.startSequence(id)` | Lua, `bench.lua`, `benchmark.lua` | play camera sequence by numeric id |
| `Anno6.GameEvents.onCameraSequenceEnd` | Python, compiled `bench.cpython-35.pyc` (source not shipped) | event list, `.append(fn)` |
| `event.OnCameraSequenceEnd` | Lua | event table, `table.insert` |
| `startSequenceByAsset` | exe string | play a sequence asset (GUID) |
| `startIslandSequence` | exe string | island-scoped sequence |
| `recordCameraSequence` | exe string | editor records one |
| `forceSequenceCamera` | exe string | camera override during playback |

The event payload is `CameraSequenceEventIdentifier` with a `cameraSequenceID` field (exe strings,
next to `MyCameraSequenceID`).

The benchmark playlists name the ids the engine ships:

| Id | Name (from `benchmark.lua` comments) |
|---:|---|
| 7 | `benchmark_postcard` — flight over a built-up island, postcard view |
| 8 | `benchmark_medium` — medium perspective (old) |
| 9 | `benchmark_far` — far perspective (old) |
| 10 | `benchmark_close` — near perspective (old) |
| 11 | `benchmark_zoomout` — near → far |
| 12 | `benchmark_close_v2` |
| 13 | `benchmark_medium_v2` |
| 14 | `benchmark_far_v2` |

### The old `.bin` is a decoy

`camera_sequences.bin` exists in `file.db` under `_editordata` / `_mapdata` (8 paths). **All 8 are
tombstones** (`Flags & 8`): `RdaFileSystem` reports `NOT FOUND`. That is why searching for the
name produced nothing.

### The shipped format is `.a6cam`

| Path | State |
|---|---|
| `data/config/game/meta_background_camera.a6cam` | **live**, 6,764 B |
| `data/sessions/meta/strategic_view/strategic_view_01.a6cam` | tombstone |
| `.../strategic_view_far_to_middle_01.a6cam` | tombstone |
| `.../strategic_view_middle_to_far_01.a6cam` | tombstone |
| `.../strategic_view_middle_to_near_01.a6cam` | tombstone |
| `.../strategic_view_near_01.a6cam` | tombstone |
| `.../strategic_view_near_to_middle_01.a6cam` | tombstone |

So exactly **one** camera sequence ships as data: the meta-menu background camera, sequence id 2.

### `.a6cam` is FileDB **version 1**

Detected by `tools\FileDbDiff\filedb_layout_probe.py` (`version 1`), and decoded here. The profile
already accepts v1 (`GameProfiles.Anno1800`: accepted versions `{ 1, 2, 3 }`), so
`FileDbDocument.Read` can read it as-is.

v1 record layout (different from v2/v3):

```
content:  u16 id
          id == 0        -> close current tag
          id >= 0x8000   -> attribute: 7-bit varint length, then payload bytes
          otherwise      -> open tag id
tail:     last 4 bytes  = i32 offset of the tag dictionary
dictionary: 7-bit count, then (name '\0' u16 id) per entry;
            the attribute dictionary follows the tag dictionary
```

Decoded tag and attribute vocabulary of the one live file:

| Tags (9) | Attributes (19) |
|---|---|
| `CameraSequence`, `CamerasAtTime`, `Cam`, `AllKeyframes`, `Asset`, `SequenceAction`, `Action`, `animationStarts` | `Name`, `SequenceID`, `Length`, `AnchorPos`, `CamCount`, `AssetCount`, `ActionCount`, `ID`, `Time`, `Value`, `TangentIn`, `TangentOut`, `Interpolation`, `ManualTangentMode`, `GUID`, `id`, `variation`, `ActionType`, `TimeTick`, `Begin`, `TextureFilename` |

### Decoded content of `meta_background_camera.a6cam`

```
<CameraSequence>
  Name         = "Sequence 2"        (UTF-16, 10 chars)
  SequenceID   = 2
  Length       = 725                 (ms)
  <CamerasAtTime>  two unnamed u32 = 178, 5
  AnchorPos    = 12 bytes, all zero  (3 floats)
  CamCount     = 1
  AssetCount   = 2
  ActionCount  = 6
  <Cam>  ID = 5, Length = 725
      <AllKeyframes>  6 channels, each a list of keyframes:
          Time (u32 ms), Value (f32), TangentIn (2×f32),
          TangentOut (2×f32), Interpolation (u8), ManualTangentMode (u8)
  <Asset>  Length = 742, id = 4, GUID = 1000290, variation = 0, 7 channels
  <Asset>  Length = 747, id = 5, GUID = 1000291, variation = 0, 7 channels
           + <animationStarts>  four unnamed u32 = 0, 0, 725, 3000
  <SequenceAction> × 6, ActionType = 2
      <Action>  ID, TimeTick, Begin, Length, 4 channels,
                TextureFilename = data\graphics\ui\vignette\*.png
```

The six actions carry vignette overlays: `lensflare09_small.png`, `colorizer15_small.png`,
`black.png`, `colorizer16_small.png`, `blast01.png`, `vignette02.png`. Two keyframes still point at
the developer machine (`F:\Projekte\ANNO6\Game\...`), which is why the paths in the file are
inconsistent with the shipped layout.

**Not found:** the meaning of the channel order. `AllKeyframes` children are **anonymous tags**
(tag id 1, name `None`), so the document does not say which channel is position, rotation or FOV.
The first `Cam` has six channels whose values at t=6..719 are consistent with three position
components (67.05, −29.06, 59.44 → 35.09 …) and three rotation components (0.785 = π/4, 26.9,
−441.2), but that is an inference, not a shipped name. Until the exe proves the channel order, the
editor must treat it as `NOT FOUND` and not animate from it.

## 2. Object animation sequence — `.cfg` `<Sequences>` + `.ifo` `<Sequence>`

This is the timeline the renderer actually needs for animated props and buildings.

`.ifo` (per model) declares the clips:

```xml
<Sequence>
  <Id>1000</Id>
  <Duration>8229</Duration>
  <Looped>1</Looped>
  <Speed>1</Speed>
</Sequence>
```

`.cfg` (same model) declares the tracks:

```xml
<Sequences><Config><ConfigType>SEQUENCE</ConfigType>
  <SequenceID>1000</SequenceID>
  <Looped>1</Looped>
  <Speed>1.000000</Speed>
  <DisableEffects>0</DisableEffects>
  <Track><TrackID>1</TrackID>
    <TrackElement><Type>2</Type>
      <StartTime>0</StartTime><EndTime>1000</EndTime><Condition>0</Condition>
    </TrackElement>
  </Track>
  <Track><TrackID>2</TrackID>
    <TrackElement><Type>3</Type>
      <StartTime>0</StartTime><EndTime>0</EndTime>
      <GUID>9818723</GUID><Looped>1</Looped>
      <ModelID>77</ModelID><SkeletonID>5</SkeletonID><BoneID>106</BoneID>
    </TrackElement>
  </Track>
</Config></Sequences>
```

Observed `TrackElement` payloads: `Type 0` = animation (`ModelID`, `AnimationID`), `Type 1` =
particle (`ParticleID`), `Type 2` = timed span, `Type 3` = bone attach (`GUID`, `ModelID`,
`SkeletonID`, `BoneID`, `Looped`). Every `SequenceID` in the `.cfg` has a matching `<Id>` in the
`.ifo`; the `.ifo` `Duration` is the clip length.

## 3. Scenario sequence scripts — 27 live Lua files

Under the scenario maps, not under `data\script`:

| Map | Files |
|---|---|
| `data/dlc10/scenario02/sessions/maps/scenario_02_colony_01` | 3 intro |
| `data/dlc11/scenario03/sessions/maps/scenario_03_colony_01` | 4 intro, 2 outro, 1 start |
| `data/dlc12/scenario04/sessions/maps/scenario_04_colony_01` | 5 intro, 2 outro-rotation, 4 outro |
| `data/eoy21/sessions/maps/green_game_jam/ggj_colony01_01` | 4 intro, 2 outro |

27 files, 7,748 B, all live. They are cutscene *scripts*, not timelines: they set
`session.daytime`, call `game.createLerpFX(fn, from, to, seconds)`, `game.stopAllFx()`,
`ts.Weather.ForcePreset`, `ts.Season.SetEnabled`, `ts.HideUndiscoverVisuals`,
`render.setRenderEnableFlag(RenderEnableFlagType.EFT_UNDISCOVERED, …)`, and fire scenario triggers
with `game.ConditionManager.registerTrigger(id)`. The Python copies (`intro_sequence_*.py`) are
tombstones.

## 4. `flow` — a script-side sequencer, template only

`data\script\flow` is a small action scheduler:

| Type | Behaviour |
|---|---|
| `level` | owns `triggers`; `tick()` calls each trigger's `tick()` |
| `trigger` | collects methods matching `action\d*` (sorted), runs **one action per tick**, then removes it |
| `@condition` | marks the predicate that must pass before the action list starts |
| `@delay(ms)` | raises `DelayException`; the trigger sleeps 0.5 s and resumes |

No shipped `level` or `trigger` subclass exists in the tree, so this is a framework the game can
load but does not itself use. It matters only as the shape of the game's scripting API.

## 5. What the editor should read

| Need | Source | Status |
|---|---|---|
| animated props/buildings | `.cfg` `<Sequences>` + `.ifo` `<Sequence>` | format proven, 244 models / 3,459 instances on one island |
| animation clips | `.rdm` | 23,790 files, 32-byte key layout proven |
| camera cinematics | `.a6cam` (FileDB v1) | one live file, structure decoded, channel order **NOT FOUND** |
| scenario cutscenes | 27 Lua scripts | live, but they drive simulation state, not render tracks |
| script scheduling | `flow` | template only, nothing shipped uses it |

`camera_sequences.bin` is not a source: every copy is a tombstone.
