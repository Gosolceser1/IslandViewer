# Anno 1800 animation selection (which clip, when) — exe decode

Anno 1800 only (`Anno1800.exe`, Steam build in `Bin\Win64`). Ghidra project `ghproj_anim`, decompiler + disassembly.
Status labels: PROVEN (read in code at the cited address), INFERRED (layout/name match, consumer not read),
UNKNOWN (not traced yet), NOT PRESENT (looked for, absent).

## 1. String anchors (file offset -> VA via section table)

| String | VA | Code refs |
|---|---|---|
| `SEQUENCE` | 0x1451ea890 | type-name tables only (0x144fc0c80, 0x144fd55f0, 0x145f04810) |
| `ANIMATION` | 0x1451ea8a0 | type-name table 0x145f04828 |
| `SequenceID` | 0x14516e778 | 0x141cc835b (SEQUENCE reader), 0x14402d08c (feedback DefaultState), others |
| `Track` / `TrackID` / `TrackElement` / `Type` | 0x1451ebca8 / 0x1451eb7d8 / 0x1451eb7c8 / 0x145058714 | 0x141cc8f30, 0x141cc93d0 |
| `LoopCount` | 0x1451ea2f0 | 0x141c8babe (ANIMATION reader) |
| `StartTime` / `EndTime` | 0x1450df3b0 / 0x14510ba68 | track element readers 0x141dbb470.. |
| `CurrentSequenceID` / `CurrentSequenceSpeed` / `CurrentSequenceStartTime` / `IdleSequenceID` | 0x145144078 / 0x145144198 / 0x145144178 / 0x145144168 | 0x14106a1c0 (per-object state serializer) |
| `DefaultFeedbackSequence` | 0x1452d9fe8 | 0x1422115ec |
| `Animations`, `AnimationLodLevel`, `BlendTime`, `Speed` as an ANIMATION field | — | `Animations` only as a table entry (0x1451ef808); `AnimationLodLevel`, `BlendTime`, `LoopCount` in SEQUENCE: NOT PRESENT as strings / fields read |

## 2. Config readers (.cfg nodes)

### 2.1 SEQUENCE — PROVEN
Vtable 0x1451ecaa8 (RTTI ptr at 0x1451ecaa0). Reset 0x141cc8210, reader 0x141cc8330 (after base reader 0x141c96fc0),
finalize 0x141cc9800 (vtable slot +0x10 at 0x141cc8320 sets flag `[+0x14] |= 4` then jumps to it).

| Offset | Field | Type | Default (reset 0x141cc8210) |
|---|---|---|---|
| +0x18 | `SequenceID` | i32 | 0 |
| +0x1c | (duration, computed) | u32 ms | 0, set by finalize |
| +0x20 | `Looped` (string 0x1451127e8) | bool | 1 |
| +0x24 | `Speed` (0x14507ba34) | f32 | 1.0 |
| +0x28 | `DisableEffects` (0x1451ebc68) | bool | 0 |
| +0x29 | `RestartEffects` (0x1451ebcc0) | bool | 0 |
| +0x30 | `Track` map: key `TrackID` (u32) -> vector of TrackElement* | map | empty |
| +0x40 | multimap StartTime -> element (built by finalize) | | |
| +0x50 | set of type-3 elements (built by finalize) | | |

Tracks: `Track` nodes (0x141cc8f30) each with `TrackID`, then `TrackElement` list (0x141cc93d0); each element's
`Type` int picks the class in factory 0x141e5d2a0 and the element's vtable +0x18 reads it.

Finalize 0x141cc9800 (PROVEN): `duration(+0x1c) = max over all elements of EndTime(+0xc)`; elements inserted into the
+0x40 multimap keyed by StartTime; for type-0 elements on the same `ModelID`, element+0x18 =
max(previous element's EndTime, own StartTime) (INFERRED: a hand-over / blend start; no blend-time field exists).

Editor property path 0x141cc9f90 (ids 0xba..0xc7) multiplies element StartTime/EndTime by `Speed` when Speed != 1 and
the getter 0x141cc8c00 divides them back (PROVEN for the editor path; whether loaded files are pre-scaled is UNKNOWN —
the file reader 0x141dbb470 stores raw values).

### 2.2 TrackElement types — PROVEN (factory 0x141e5d2a0, readers via vtable +0x18)

| Type | Vtable | Reader | Fields (offset) |
|---|---|---|---|
| 0 animation | 0x1451fa5e8 | 0x141dbb470 | StartTime +8, EndTime +0xc, ModelID +0x10, AnimationID +0x14 |
| 1 particle | 0x1451fa620 | 0x141dbb790 | StartTime +8, EndTime +0xc, ParticleID +0x10 |
| 2 condition | 0x1451fa658 | 0x141dbb5d0 | StartTime +8, EndTime +0xc, Condition +0x10 |
| 3 attachment | 0x1451fa5b0 | 0x141dbd170 | StartTime +8, EndTime +0xc, GUID +0x10, Looped +0x14, ModelID +0x18, SkeletonID +0x1c, BoneID +0x20 |

So a clip is chosen by a type-0 element: `ModelID` (which model in the cfg) + `AnimationID` (index into that model's
ANIMATION list — INFERRED, the indexer is not traced), active from StartTime to EndTime (ms, INFERRED unit) inside
the sequence.

### 2.3 ANIMATION — PROVEN
Vtable 0x1451eff98, reset 0x141c8ba20, reader 0x141c8ba80:
`FileName` (string) +0x18, `LoopCount` i32 +0x38, `Scale` f32 +0x3c. No Speed / StartTime / BlendTime field.
Default values of LoopCount/Scale: reset 0x141c8ba20 not decoded (UNKNOWN).

### 2.4 Related node read at 0x141ccb370 (vtable 0x1451ecf58) — PROVEN fields, role UNKNOWN
`Conditions` +0x18, `AnimationTime` f32 +0x20, `AnimationMode` +0x24.

## 3. Runtime: per-object sequence state

Per placed object (component at `obj`): `obj+0x18` -> 0x18-byte block (grown to 0x48 by 0x141069c10), PROVEN by
setters 0x141069410 / 0x141069480 / 0x141069500 / 0x141069570 / 0x1410695e0 and savegame reader 0x14106a1c0:

| Block off | Field | Default |
|---|---|---|
| +0 | CurrentSequenceID | -1 |
| +4 | CurrentSequenceSpeed | 1.0 |
| +8 | CurrentSequenceStartTime (i64) | sentinel global 0x1462c2ee0 ("unset") |
| +0x10 | IdleSequenceID | -1 |
| +0x14 | dirty byte | 0 |

Sequence info lookup 0x140ca8820 (PROVEN): FNV-1a hash map on the object's cfg resource (`objdesc+0x30`) keyed by
sequence id, returns `node+0x14` = {+0 duration i32, +4 looped byte, +8 speed f32}. INFERRED: this is a copy of
SEQUENCE +0x1c/+0x20/+0x24 (offsets and types match; 0x140c06290 returns +8 as a float with 1.0 fallback). The map
insert site is UNKNOWN. 0x140ca88c0 = "has sequence id" on the same map.

### 3.1 Selection + start rule — PROVEN, 0x141069cf0 (activation)
1. If IdleSequenceID is not in the cfg's sequence map, look up the object's asset component (0x14200f490, component
   0x152) and take `table[0x1462da328 + 0xea0 + asset.short(+0x16)*4]`; if that id exists in the map **or the map is
   non-empty**, set IdleSequenceID to it (0x141069570). The contents of the global id table at 0x1462da328 are UNKNOWN
   (not traced to its loader).
2. If CurrentSequenceID is not in the map, CurrentSequenceID = IdleSequenceID.
3. If CurrentSequenceID != -1 and StartTime is unset:
   - `now = [[GS:0x58][0] + 0x1580] + 0x508` (game clock; INFERRED ms).
   - not looped (or no info): `StartTime = now + 100`.
   - looped: `StartTime = now + 100 - rand(0, duration)` with 0x141fa95d0 (uniform int, inclusive bounds, global
     RNG from 0x1402667e0()+0x40).
4. Play: 0x1410692b0(obj, CurrentSequenceID, StartTime, Speed) (writes the block, sets dirty).

Changing sequence: 0x141069150 / 0x1410691e0 (same id -> only speed changes; different id -> only if in map, then
0x1410692b0). Idle change: 0x1410696c0 (if current == old idle, switch current to the new idle).
State 8/9/0xd/0xe in 0x141069ef0 resets StartTime to unset and Current = Idle when Current == -1.
Savegame/net sync 0x141068150: if StartTime > 65000, `StartTime %= duration` (or 1 if that leaves it unset/0 duration).

### 3.2 Clip time inside the sequence — UNKNOWN
The evaluator that turns (now - StartTime) * Speed into a sequence time, wraps it by duration when Looped, picks the
active type-0 elements and samples the .rdm at (seqTime - element.StartTime) is not traced. Expected inputs are all
decoded above; the consumer of the block +8 / +4 for rendering is not found yet (candidates: callers of 0x140ca8820
listed in the xref, e.g. 0x140c09240, 0x1413b8820, 0x141871ae0). How LoopCount and Scale on ANIMATION apply: UNKNOWN.
Clip-to-skeleton binding: UNKNOWN.

## 4. Feedback (.fc) idle actor
- Loop DefaultState fields (0x14402d050) incl. `SequenceID` +0x24, `ForceSequenceRestart` +0x28: PROVEN (existing
  viewer notes).
- Applier 0x144032940: calls `[runner+0x60]->vtable[0x30]` (PROVEN call site; target class not resolved — UNKNOWN),
  then elements via 0x144032270, then `loop+0x60` element container vtable +0x10.
- What an idle actor plays: UNKNOWN beyond "the DefaultState SequenceID of the running loop". INFERRED it goes through
  the same per-object sequence block (Section 3), since the actor is a cfg object with a SEQUENCE map; not traced.
- `DefaultFeedbackSequence` is read at 0x1422115ec (properties default; consumer UNKNOWN).

## 5. Desync
- Object sequences: random phase for **looped** sequences only, `rand[0, duration]` subtracted from the start time
  (0x141069cf0 + 0x141fa95d0). Non-deterministic (global RNG), not address-hashed. PROVEN.
- Non-looped sequences start at `now + 100` (no desync). PROVEN.
- Looped effects: `((ptr & 0xfff) % 37) / 37` at 0x141cb48f0 (earlier decode, unchanged).

## 6. Viewer impact
1. Read SEQUENCE with the engine's fields (SequenceID/Looped/Speed/DisableEffects/RestartEffects, Track/TrackID/
   TrackElement/Type) and defaults from 0x141cc8210 (SequenceID 0, Looped 1, Speed 1.0); compute duration = max EndTime.
2. Read type-0 TrackElements (StartTime, EndTime, ModelID, AnimationID) — this is the clip selection; ANIMATION only
   supplies FileName/LoopCount/Scale.
3. Current sequence = IdleSequenceID path of 0x141069cf0; step 1's asset id table (0x1462da328+0xea0) is UNKNOWN, so the
   viewer must report the chosen sequence as NOT FOUND / placeholder until that table is decoded — no invented default.
4. Start time: looped -> random phase in [0, duration]; non-looped -> start at activation (+100).
5. Sequence time evaluation (Speed, wrap, element sampling, LoopCount, Scale) is UNKNOWN; any viewer implementation of
   it must be registered as a placeholder.
6. Feedback actors: keep DefaultState SequenceID as the sequence to play; the applier target is UNKNOWN.
