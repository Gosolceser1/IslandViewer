# Anno 1800 — skeletal playback in the viewer, proven by frame diff (2026-11-28)

Game: **Anno 1800** only. What landed: a placed MODEL part's first playable `<Animations>` clip now
drives its skinning palette (`ShippedModelAnimation`, `RdmPose`, `Dx12Viewer.ShippedModelPbr`), sampled at
the scene clock and wrapped by the clip's own duration.

## Which parts play, on `moderate_3rdparty06_01`

```
14 skinned ShaderID 8 part(s); 5 of them play a shipped clip and 9 stay in the rest pose
```

| model | clip | joints | duration |
|---|---|---:|---:|
| `3rd_party_06_kontor_01_lod0.rdm` | `3rd_party_06_kontor_01_idle01.rdm` | 8 | 0.3 s |
| `m_resident_normal_fishing_rod.rdm` | `m_resident_normal_fishing_rod_01.rdm` | 4 | 8.4 s |
| `harbor_crane_wooden_lod0.rdm` | `harbor_crane_01_work01.rdm` | 11 | 23.333 s |
| `fishing_boat_lod0.rdm` (two instances) | `fishing_boat_walk_01.rdm` | 15 | 12 s |

The nine that stay put are the resident/worker bipeds: every one of their clips is **126–180°** from the
bind at its first frame (the shared clip's root frame), so the bind check refuses them and prints the
reason per part. That is deliberate: playing them would turn the character.

## The frame diff

`--scene-time 2` on both arms, the only difference being `ISLAND_MODEL_ANIM=0` (rest pose):

| arm | frame |
|---|---|
| `ISLAND_MODEL_ANIM` on (default) | `perf-anim-on2.png` |
| off (rest pose) | `perf-anim-off2.png` |
| **diff** | **112 of 921,600 pixels (0.012 %), max channel delta 153, bbox x 582–721, y 241–641** |

The differing pixels are one small object, not the scene: the water, terrain, vegetation and every static
prop are identical because the scene time is the same in both arms. With animation on, the same object
moves between scene times 0 s and 2 s in `perf-anim-t0.png` / `perf-anim-t2.png`.

## What is applied, and what is not

- Applied: the clip's **first playable** animation (gameplay picks among the list through SEQUENCE state,
  which a placed object does not run); sampling at the scene clock; the pose rule of
  `ANNO1800-04` §7.4b; the clip's own duration as the loop.
- Not applied: the config's `LoopCount` and `Scale` (no consumer traced — printed per part); blending
  between clips; root motion from the clip (the pose is played as authored).
- The biped family waits on the engine's animation binding (the ANIMATION record's
  `GUID`/`SkeletonID`/`BoneID`, reader `0x141dbd170`) to know which root frame a shared clip is authored
  against.

## Commands

```
IslandViewer --game 1800 moderate_3rdparty06_01 --screenshot a.png --size 1280x720 --warmup 30 --scene-time 2
IslandViewer ... (ISLAND_MODEL_ANIM=0)                                         --screenshot b.png
```

Evidence frames: `%TEMP%\perf-anim-on2.png`, `%TEMP%\perf-anim-off2.png`,
`%TEMP%\perf-anim-t0.png`, `%TEMP%\perf-anim-t2.png`.
