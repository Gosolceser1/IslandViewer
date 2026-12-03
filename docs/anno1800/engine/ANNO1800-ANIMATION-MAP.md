# Anno 1800: animation map (started 2026-12-02)

Every kind of motion in the shipped data, the exe code that reads it, and what the viewer does with it. Sources: the
full archive census (`tools/re-scan/rda_files.py`, 20,153 live `.cfg/.fc/.ifo`), Binary Ninja on Anno1800.exe.
Labels: PROVEN / INFERRED / NOT FOUND.

## 1. What ships (live files, all archives, memory-resident blocks included)

| Config type | Files | What it does | Viewer today |
| --- | --- | --- | --- |
| ANIMATION (13) | 1,818 | skinned clip: FileName (.rdm under `/anim/`, 1,778 shipped), LoopCount, Scale | plays the clip for parts `ShippedModelAnimation` pairs; the rest (log: flags, 1 of 20 ShaderID 8 parts) stay in bind pose |
| SEQUENCE (10) | 4,230 | SequenceID, Looped, Speed, Tracks of TrackElements (Type 1 = particle) | used to gate particles (ParticleGate) |
| ORIENTATION_TRANSFORM (23) | 5,349 | static offset: Position, Rotation, Scale | composed into placement |
| ANIMATION_TRANSFORM (17) | 631 | procedural motion: Rotation axis, RotationSpeed, Oscillation, Spring{Enabled,Min,Max,Offset}, Alignment | NOT applied (parts do not move) |
| COLOR_TRANSFORM (20) | 1,239 | State list {Color, Time, Condition, Multiply} | gating only |
| VISIBILITY_TRANSFORM (25) | 1,191 | AnimationTime, AnimationMode (0: 2,704 / 1: 1,437 / 2: 168 occurrences) | gating only |
| DAYNIGHT_TRANSFORM (28) | 484 | FadeTime, ApplyRandomOffset, TimeSlice | not applied (both copies draw) |
| BONELINK_TRANSFORM (21) | 514 | attach to ModelID/SkeletonID/BoneID | not applied (state-gated parts skipped) |
| CLOTH | 415 | flags, sails | not simulated |
| DISTANCESCALE (26) | 207 | scale by camera distance | not applied |
| DAMAGE (18) | 177 | damage-driven scale | not applied (no damage state) |
| UNEVENTERRAIN (29) | 163 | terrain flags | gating only |
| OBJECTLINK (22) | 73 | attach to another model | gating only |
| .fc feedback | SequenceDefinitions 1,646, BoneLink 1,646, m_IdleSequenceID 1,525, WalkSequence 986 | people/animals/units | not drawn |

## 2. Engine structure (PROVEN)

- Each ConfigType has a **config data class** in the vtable cluster `0x1451ec000..0x1451f1000`: slot 1 = type getter
  (`mov eax, type; ret`, shared/folded), slot 7 = serializer, slot 9 = property pointer by id, slot 10 = property op.
- ORIENTATION_TRANSFORM (vtable `0x1451ee0e0`): slot 9 `0x141cb3720` / slot 10 `0x141cb37e0` expose property ids
  0x127 Position, 0x128 Rotation (quat), 0x129 Scale and ops 0x12a add position, 0x12b multiply rotation (quaternion
  product), 0x12c multiply scale. Anything that animates an orientation does it through these ops.
- ANIMATION_TRANSFORM: config class vtable `0x1451f0408` (serializer slot 7 = `0x141c8da50`, a jump thunk to the
  `.text1` serializer `0x14f9141c0`, so EngineConfigSchema's address is right), runtime class vtable `0x1451efeb0` (slot 10
  `0x141c8c0d0` = state reset: zeroes +0x8..+0x30). The per-frame evaluator is NOT FOUND yet.
- Same pairs: DAYNIGHT config `0x1451eeda0` / runtime `0x1451eeee0`; BONELINK config `0x1451efca0` / runtime
  `0x1451efbb8`; DAMAGE config `0x1451eefc8` / runtime `0x1451ef030`.
- Static search for builders of the 0x127..0x12c messages found none: the senders are not plain immediates.

- ANIMATION_TRANSFORM record layout (serializer `0x14f9141c0`, PROVEN): Conditions +0x18, Rotation axis +0x20/+0x24/+0x28,
  RotationSpeed +0x2c, Oscillation +0x30, SpringEnabled +0x34 (bool), SpringMin +0x38, SpringMax +0x3c, SpringOffset +0x40,
  Alignment +0x44.
- Evaluator search so far (all negative): `tools/re-scan/lgroup.py 0x20 0x24 0x28 0x2c 0x30 0x38 0x3c 0x40` gives 18
  `.pdata` functions; none tests the +0x34 bool, the only one calling sinf (`0x141df73b0`) is a 64-sample hemisphere AO
  bake. A window scan of `.text1` for a +0x34 test near +0x2c/+0x30/+0x38/+0x3c loads finds nothing. No static builder of
  property ops 0x12a..0x12c exists (16-bit, 32-bit and register immediates searched). The runtime class slot 8
  `0x141c968c0` only walks a child list calling slot 9. So the evaluator copies the record into another object (other
  offsets) or reaches it through a dispatch not visible statically: next lead = who reads config slot 9 (`+0x48`)
  property pointers for ids 0x127..0x129 and who calls config slot 10 (`+0x50`).

## 3. Next

1. Field offsets of the ANIMATION_TRANSFORM config record (serializer `0x141c8da50`), then the reader of those
   offsets = the evaluator (rotation per second, oscillation, spring).
2. Same for COLOR / VISIBILITY / DAYNIGHT (their config readers are known; find the readers of their fields).
3. Skinned clips: list why each unpaired part stays in bind pose (FileName pairing rule).
