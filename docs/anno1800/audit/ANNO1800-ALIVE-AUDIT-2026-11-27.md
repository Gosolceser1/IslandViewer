# Anno 1800 — "alive" audit: animation, effects and feedback (2026-11-27)

Game: **Anno 1800** only. Island under study: `campaign_colony01_prosperity_01` (screenshot of the live viewer,
oil derricks static, no chimney smoke). Census: all 301 shipped islands, 93,195 static placements.

Method: AGENTS.md end-to-end trace; class numbers are the AGENTS.md classes 1-10. Exe facts are quoted from
`docs/anno1800/**` only (no new Ghidra work in this audit). Data facts come from this session's runs:

```
SequenceCore --particle-population "<game>" particles.csv      # 301 islands, exit 1 (14 FILE entries without FileName, see NOTE lines)
SequenceCore --feedback-population "<game>" feedback.csv       # 301 islands, exit 0
IslandViewer --island campaign_colony01_prosperity_01 --screenshot before.png --size 3840x2400   # build 0 warnings, GPU lock held
SequenceCore --extract "<game>" data/graphics/buildings/production/heavy_colony01_01/heavy_colony01_module_01.cfg
```

## 0. Summary

| element | placed data or engine | where the chain dies | class | viewer code today |
|---|---|---|---|---|
| particles, always-on (waterfalls, fountains, braziers, lamps) | placed (`.cfg` PARTICLE → `.rdp`) | delivered | — | drawn: 14,616 of 20,463 placed entries on 171 islands; this island 157 streams / 137 draws |
| particles held by an object-state transformer (chimney smoke, production steam/sparks, fire) | placed entry; **the state bits are run-time gameplay state** | the run-time test of `Conditions` against the object's mask is NOT FOUND | 9 (state) + 8 (no state producer) | `RO-PARTICLES particles.state-gated` |
| particles under `DAMAGE_TRANSFORM` (burning buildings) | placed entry, plays only when damaged | correct to hide on an undamaged object | 9 | `RO-PARTICLES particles.state-gated` |
| `ANIMATION_TRANSFORM` (derrick drill, rotating parts) | placed (`RotationSpeed`, `Oscillation`, `Spring*`, `Conditions`) | reader `0x14f9141c0` known; the **apply** rule (units of `RotationSpeed`, oscillation formula) is NOT FOUND in the docs | 8 (no pass) + apply rule NOT FOUND | none — not drawn animated; no code yet |
| `SEQUENCE` tracks (`TrackElement Type 2` set condition bits over time) | placed | the `Track` list reader is not traced (`dispatch doc` §3: "nested list, reader not traced") | 2 | none |
| skeletal animation (`anim/*.rdm` clips) | placed (`.cfg` ANIMATION → clip `.rdm`) | clip payload `metaAnim` (0x40-byte object) is **not decoded**; sampler `0x142398f80` not documented | 3 | bind pose only |
| frame cycle (`model_frame_cycle.fx`) | placed (`ShaderID 9`, `cNumFrames`, `cFrameDuration`) | 2 materials in 7,927 `.cfg`; the compiled family is not run | 8 | static first frame |
| UV scroll (`cTexScrollSpeed`) | placed MATERIAL field | model pass does not consume it | 8 | static |
| vertex wind, plants | placed + `cbPerFrame cTimer` | delivered for the shipped plant family (`Dx12Viewer.ShippedPlants.cs:668-685`) | — | animated |
| vertex wind, model props | `prop` VS + `cNoiseTex2` | `cNoiseTex2` path UNKNOWN (`ANNO1800-12` §Z §14.6) | 8 / 10? | static |
| cloth and flags (`CLOTH`) | placed | CPU cloth solver (`ANNO1800-04` §8) not implemented | 8 | rest shape, `RO-CLOTH` |
| doors / state-visible parts (`VISIBILITY_TRANSFORM` on MODEL/PROP) | placed, state-driven | same run-time state test as particles | 9 + 8 | `placement state-gated parts` |
| point / spot lights (`LIGHT`) | placed | no clustered light pass | 8 | not drawn; `non-drawable config ... is LIGHT` |
| decals (`DECAL`, decal-only configs) | placed | decal pass does not blend by diffuse alpha | 8 | `ledger not drawable ... decal-only` |
| feedback actors (people, animals, carts) | **placed data** (`.fc` beside the object) | positions delivered (DefaultState dummy); the walk/timeline is compiled to timed events (`0x144032270`) and not decoded | 3 (timeline) + 9 (which sequence runs) | still actors, `RO-FEEDBACK` |
| ships, trade routes, walkers on streets, birds/animals (`SpawnArea`) | **engine-generated** by gameplay | not in the island document | 9 | not drawn (NC) |

Nothing in this table was "fixed" by typing a value: every open row needs either a run-time state (class 9) or an
engine rule the docs do not carry (apply/sampler). Section 6 lists the exact unknowns.

## 1. Particles (`PARTICLE` → `.rdp`)

### 1.1 Engine path (docs)

`.rdp` reader `FUN_141edac80`, compiled `particle` family (`particle.fx`), gate readers: VISIBILITY `0x141ccb370`
(`Conditions` +0x18, `AnimationTime` +0x20, `AnimationMode` +0x24), COLOR `0x141c95780` (apply `0x141c952b0`), DAMAGE
`0x14f918080`, DAYNIGHT `0x14f91acf0` (`ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md` §3; `ParticleGate.cs` header).

### 1.2 Census (all 301 islands, `--particle-population`)

- 3,152 distinct placed configs walked, 530 with PARTICLE entries; 20,463 placed PARTICLE entries.
- **Drawn 14,616** on 171 islands.
- Held back by the data's gate (entries): VISIBILITY_TRANSFORM 2,195, OBJECTLINK_TRANSFORM 1,281, SEQUENCE 870,
  DAMAGE_TRANSFORM 510, BONELINK_TRANSFORM 478, COLOR_TRANSFORM 412, one-shot 59, ANIMATION_TRANSFORM 39,
  ORIENTATION_TRANSFORM 3.
- Of the held-back rows, those whose `.rdp` path names smoke/fire/steam/sparks/dust: VISIBILITY 2,148, OBJECTLINK
  1,281, DAMAGE 510, BONELINK 478, COLOR 412, SEQUENCE 246, ANIMATION 39, one-shot 29. Smoke/fire/steam/dust that
  **is** drawn: 5,759 placements. So "no smoke" is almost entirely the state gate, not the pass.

### 1.3 This island

Viewer run (`before.png`): 108 placements with PARTICLE entries, **157 streams drawn**, 137 emitter draws, 18,442
particles, 137 alpha-blend + 0 additive, 117 entries held back (VISIBILITY 60, DAMAGE 55, BONELINK 2).
Per document (placements, gate, stream):

| placements | gate | stream |
|---:|---|---|
| 346 + 160 + 2 | VISIBILITY `Conditions 64` / `32` | `smoke_light_chimney_01.rdp` (residence chimneys) |
| 13 | VISIBILITY `Conditions 65536` | `heavy_prod_sparks_square.rdp`, `fog_vehicle_track_dust_01_loop.rdp` (oil derrick module) |
| 13 | VISIBILITY `Conditions 32` | `water_fountain01.rdp` (oil derrick module) |
| 5 / 3 / 2 / 1 | DAMAGE `StartDamage 150/170` | `fire_large_oilfire_02_loop`, `smoke_sparks_dark_dense_large_loop`, `smoke_dark_chimney_01/02`, `fog_industrial_smog_01`, `fire_city_inc_02_loop`, `sparks_fire_large_01_loop` |
| 4 | VISIBILITY `Conditions 32`, one-shot (`Looped 0`) | `steam_dense_small_fast_01.rdp` — the starting event is NOT FOUND |
| 2 | BONELINK `ModelID 1` | `smoke_dark_big_production_01_loop.rdp` (follows an animated bone) |

(The placement column is the `placements` field of `particles.csv` rows whose `islandNames` contain this island; it
counts placements of the config across all islands that also place it on this island, so read it as weight, not as a
count on this island alone. The viewer's 117 entries is the island-local count.)

### 1.4 Where it dies, and why item (a) is not a code change

- The pass is general (`WaterfallScene.Load`, no name filter since 2026-11-26) and draws every entry the data does
  not gate. Additive blending exists (`sbParticleAdditive`); on this island no **drawn** stream has an `Additive 1`
  material, so the count is 0, not a missing blend state.
- `Conditions 32/64/65536` are bits of the render object's condition mask. Their producer is gameplay (a working
  factory, an inhabited house, the derrick's own `SEQUENCE 3000` track that sets 65536 between 465-7394 ms and
  14196-21016 ms). The placed object stores `Conditions 0` and `CurrentSequenceID -1` (`GameDataTree.cs:135`).
  Which bit means "working" and when gameplay sets it is NOT FOUND → **class 9** (state is generated at run time) with
  the test itself still NOT FOUND (`ParticleGate.cs`). Drawing them would mean inventing a state.
- DAMAGE entries are correct to hide: an undamaged object has damage 0 < `StartDamage`.
- Codes printed today: `RO-PARTICLES` (`particles.state-gated`, `particles.daynight` ×20, `particles.terrain-adapt` ×49).

## 2. Animation sources

### 2.1 `ANIMATION_TRANSFORM` (rotating / pumping parts)

- Data: 18,577 tag occurrences over 7,927 `.cfg` (`ANNO1800-03` §4.1); 1,429 configs (`dispatch doc` §3 row).
  Example, the derrick on this island: `heavy_colony01_module_01.cfg` MODEL `heavy_10_module_drill_lod0.rdm` carries
  `ANIMATION_TRANSFORM Conditions 65536, Rotation.y 0.523599, RotationSpeed 10, Oscillation 0, SpringEnabled 0`.
- Engine: reader `0x14f9141c0` (all 11 fields). The **apply** function — how `RotationSpeed` becomes an angle per
  second, what `Rotation.xyz` is (axis, amplitude or start), how `Oscillation` and `Spring*` act — is NOT FOUND in
  `docs/anno1800/**`.
- And the derrick's transform is itself gated by `Conditions 65536`, which only its `SEQUENCE 3000` (the working
  loop) sets; the placed object runs no sequence.
- Chain dies: class 8 (no animated-transform pass) **and** the apply rule is NOT FOUND. Not implementable without an
  exe trace. Proposed code: `RO-ANIM-TRANSFORM` with the count of placed MODEL/PROP parts carrying the transform,
  split by `Conditions == 0` (would always run) vs `!= 0` (state-gated).

### 2.2 `SEQUENCE` / `ANIMATION` tracks

- Data: SEQUENCE 536,846 tag occurrences, ANIMATION 186,000 (`ANNO1800-03` §4.1). SEQUENCE reader `0x141cc8330`
  (`SequenceID, Looped, Speed, DisableEffects, RestartEffects`); its `Track` list (40,828) reader is not traced.
- `TrackElement Type 1` plays a PARTICLE by `ParticleID` (`ParticleGate.cs`); `Type 2` sets a condition bit over a
  time window (derrick example above, INFERRED from the data shape).
- Time source: `DAT_1462bc7d0+0x4d60` `+0x34` frame index / `+0x3c` time (`ANNO1800-04` §7.10); its writer NOT FOUND.
- Which sequence a placed object runs: `Mesh/SequenceData/CurrentSequenceID` (default -1). A live building's sequence
  is chosen by gameplay → class 9. Chain dies: class 2 (Track reader) + 9.

### 2.3 Skeletal animation

- Data: 2,338 animation-clip `.rdm` (`meta == 0 && metaAnim != 0`), 2,328 skinned meshes (612 with weights)
  (`ANNO1800-04` §1, §4). Example: `heavy_colony01_01/anim/heavy_10_module_work01.rdm` (3,327 B).
- Engine: descriptor `0x141dbd170` (`StartTime, EndTime, GUID, Looped, ModelID, SkeletonID, BoneID`), instance/track
  advance `0x141cab980`/`0x142399c10`, bone evaluation `0x142399ea0`, palette `cModelMatrixBuffer` (0x30-B rows,
  re-uploaded each frame, `NUM_BONES_PER_VERTEX` ≤ 16) — `ANNO1800-04` §7.1-§7.6.
- Viewer: skeleton joints read (`RdmSkeleton.cs`, BONELINK at rest pose); clips are rejected (`RdmMesh.cs:180-184`).
- Chain dies: **class 3** — the clip payload (`metaAnim`, 0x40-byte object, vector at `obj+0xa8`) and the channel
  sampler `0x142398f80` are not decoded in the docs. Item (c) needs that decode first.

### 2.4 Frame cycle, UV scroll, vertex wind

- `model_frame_cycle.fx`: `ShaderID 9`, 2 MATERIALs in all 7,927 `.cfg` (`dispatch doc` §5). Class 8; low impact.
- `cTexScrollSpeed`: read as a MATERIAL key (`ObjectConfig.cs`), no consumer in the model pass. Class 8. (The derrick
  module's materials carry 0.)
- Plant wind: delivered (compiled plant family, `cbPerFrame cTimer` x/y/z per `FUN_141c44be0`).
- Model-prop wind: `cNoiseTex2` path UNKNOWN (`ANNO1800-12`), class 8 with an open data question.

### 2.5 Cloth, flags, doors

- CLOTH: 15,803 tag occurrences; this island logs 26 CLOTH nodes drawn at rest (`RO-CLOTH`). Engine: cloth renderer id
  5, CPU solver `0x14f97a4b0`, `cbCloth` (`ANNO1800-04` §8). Class 8.
- Doors and other state parts: `VISIBILITY_TRANSFORM` on MODEL/PROP; this island holds back 127 parts of 12 configs
  (PROP VISIBILITY 98, MODEL VISIBILITY 23, PROP BONELINK 5, PROP COLOR 1). Same class 9 state as §1.4.

## 3. Lights and decals

- LIGHT: 58,164 tag occurrences over the `.cfg` set; 1,917 LIGHT blocks per the viewer audit
  (`ANNO1800-VIEWER-COMPLETE-AUDIT-2026-11-27.md` §1.5). This island: 7 light-only configs (`street_lamp_01/02`,
  `wall_lamp_01`, `ship_lamp_02`, `oil_fire_light_01/02`, `electric_lamp_01`) plus `Lights` sections in building
  configs (`MAIN/Lights` listed unread for `heavy_colony01_01`, `harbor_15_colony01`, `harbor_07_colony_01`).
  Fields `Width/Height/NoFog/DoubleSided` are not mapped. Engine: clustered forward `light` family. Class 8 (no
  pass). Mostly a night effect; the viewer renders the day branch only.
- DECAL: decal-only configs not drawn (7 on this island) because the decal pass does not blend by diffuse alpha;
  25 `prop_decal.fx` instances and 196 terrain decals are drawn. Class 8.

## 4. Feedback (`.fc`)

- Data (`--feedback-population`, 301 islands): 6,110 placements have a sibling `.fc` (rule `0x140ca8960`), 365 files,
  0 read errors, 1,258 FeedbackConfigs, 1,860 SequenceDefinitions. Actor templates: Inhabitant 564, LandAnimal 91,
  SimpleVehicle 17, Bird 5, VisualObject 1; **2,425 actor references resolve to no config**. Element types used:
  0 ×4,662, 1 ×3,174, 6 ×1,846, 9 ×1,161, 12 ×1,064, 3 ×334, 10 ×292, 2 ×207, 7 ×117, 11 ×81, 15 ×8, 4 ×2, 13 ×1.
- This island: 75 placed objects with a `.fc`, 20 files, **353 actors placed** at their shown loop's DefaultState
  dummy (`FeedbackLoops → SequenceDefinitions → Loop1`, `0x14402d800`). 58 actors have no loop for the running
  sequence; 1,037 further `GuidVariationList` choices not shown (engine's pick NOT FOUND); 49 at the object origin
  (DummyId 0, applier `[runner+0x18]->vtable[0x30]` from `0x144032940` not decoded).
- So feedback is **placed data** (positions, actors, loops), but the motion is not: elements are compiled to timed
  events (`0x144032270`) and not decoded (class 3), and which `SequenceID` runs (1000 ×241, -1 ×112) is gameplay
  state (class 9). `FeedbackParametersGlobal` `UnitScaleFactor/ClipDistances/NightBehavior` not applied.
- Ships on routes, street walkers, wildlife from `SpawnArea`: generated by gameplay, not in the island document →
  class 9, not drawn. Proposed code `RO-FEEDBACK-GAMEPLAY` (count of placements whose template spawns units).

## 5. Phase 2 status

| item | result |
|---|---|
| (a) non-water particles | **No code change.** The pass already draws every ungated entry (5,759 smoke/fire/steam/dust placements population-wide); the missing smoke is gated by object state (§1.4, class 9) or by damage (correct). Additive blend exists; 0 drawn additive streams on this island. Already logged as `RO-PARTICLES`. |
| (b) animated transforms / sequences / frame cycle | **Blocked**: `ANIMATION_TRANSFORM` apply rule and SEQUENCE `Track` reader NOT FOUND in docs; the derrick's drill is additionally state-gated (`Conditions 65536`). Needs an exe trace (Ghidra was out of scope). |
| (c) skeletal animation | **Blocked** at class 3: clip format (`metaAnim`) and sampler `0x142398f80` undecoded. |
| (d) feedback units | Static actors already placed; motion is class 3 + 9 (§4). |
| (e) point/spot lights | Not started: no clustered light pass exists; it is an L-sized pass (viewer audit gap 11). |

## 6. Exact unknowns that block motion (next actions)

1. `ANIMATION_TRANSFORM` apply: find the consumer of the fields read at `0x14f9141c0` (vtable of type 17); record
   `RotationSpeed` units and the `Rotation.xyz` meaning. Cross-check: any rotating part with `Conditions 0`.
2. SEQUENCE `Track`/`TrackElement` reader and the `Type` enum (1 = particle, 2 = condition window is INFERRED).
3. Animation clip payload: `metaAnim` 0x40-byte object layout, keyframe encoding, sampler `0x142398f80`.
4. The run-time condition test (mask vs `Conditions`) and which gameplay state sets bits 32, 64, 65536.
5. Feedback timeline: the timed-event compiler `0x144032270` and the DefaultState applier.
