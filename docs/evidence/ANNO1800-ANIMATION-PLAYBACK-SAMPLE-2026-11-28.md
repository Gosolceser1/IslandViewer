# Anno 1800 — skeletal playback across island size classes, and the biped root-frame test (2026-11-28)

Game: **Anno 1800** only. Two measurements taken after the playback landed
(`ANNO1800-ANIMATION-PLAYBACK-2026-11-28.md`).

## Playback across six islands, one per size class

Same command per island: `IslandViewer --game 1800 <island> --screenshot out.png --size 960x540
--warmup 20 --scene-time 2`; the counts are the loader's own lines (`plays <clip>` and the skinned
summary).

| island | WS | animated parts | skinned parts |
|---|---:|---:|---:|
| `moderate_dst_08` | 64 | 0 | 0 |
| `moderate_3rdparty06_01` | 128 | **5** | 14 |
| `colony03_3rdparty09_01` | 192 | **1** | 5 |
| `moderate_battlesite_01` | 256 | 0 | 0 |
| `colony03_a01_01` | 320 | 0 | 0 |
| `moderate_c_01` | 768 | **1** | 4 |

Playback runs on every island that places a skinned `ShaderID 8` part, and the placed animated
population is small — 0 to 5 per island. The 37,038 authored clip entries are mostly unit configs
(residents, workers, animals), which are placed through feedback and belong to the biped family the bind
check refuses. So skeletal playback is not the lever for "every object alive": the biped is.

## The biped root-frame test (negative result, recorded so it is not retried)

Under the corrected convention the resident biped's palette deviates by **99.9° mean / 132.7° max** from
the bind at the clip's first frame, uniformly 90° on every joint. Four root-frame corrections were
measured on `residence_colony_02_tier01_normal_m_01_lod2` + `stand_normal_01`:

| variant | palette mean | skinned bounds vs the mesh's |
|---|---:|---|
| as authored (rdm4 rule) | 99.9° | 1.5×0.7×1.6 m against 0.64×0.635×0.115 — stretched |
| root frame ← `R(root_bind) · frame` | **34.7°** | 1.03×0.74×1.10 — still wrong in depth |
| root frame ← `frame · R(root_bind)` | 34.7° | 1.04×0.74×1.11 |
| root rotation replaced by the bind's | 34.7° | 1.05×0.74×1.11 |

The root rotation explains the uniform 90° (it drops the mean by 65°) but not the rest: the residual ~35°
plus the stretched depth is what a clip authored on another rig looks like when applied bone-for-bone.
`shared_animations/…` clips name their source model in the `metaAnim` object name (the biped's is
`pionier03_LOD2`), and that model does not ship — so the source skeleton the retarget needs is not in the
installation. The engine resolves this at bind time (the runtime ANIMATION descriptor's
`GUID`/`SkeletonID`/`BoneID`, reader `0x141dbd170`); until that producer is read, the biped class stays
refused and reported, which is what the current build does.
