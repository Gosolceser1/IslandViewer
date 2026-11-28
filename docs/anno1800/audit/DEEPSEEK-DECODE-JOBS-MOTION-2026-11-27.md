# Anno 1800 — decode jobs for motion (for DeepSeek-4.1-Flash)

Source: `docs/anno1800/audit/ANNO1800-ALIVE-AUDIT-2026-11-27.md`. The viewer cannot animate these until the exe rule is decoded.
Report each finding the usual way: address + the instruction that proves it, plus a cross-check against shipped data. Write results into
the catalogue (`docs/anno1800/readers/ENGINE-READERS-CATALOG.md`). Claude implements the code.

Order = most visible first.

1. **`ANIMATION_TRANSFORM` apply step.** The reader is known (`0x14f9141c0`). Wanted: the function that applies the values each
   frame, i.e. how `RotationSpeed`, `Rotation.xyz`, `Oscillation`, `Spring*` and the other fields become a transform. Units (deg/rad, per s or per tick),
   axis, the order with the part's own matrix, and which clock it reads. Test data: `heavy_colony01_module_01.cfg`, drill part,
   `RotationSpeed 10`, `Rotation.y 0.5236`. This alone lets the oil derricks pump.
2. **SEQUENCE `Track` / `TrackElement` reader and its Type enum.** It is class 2 today: the track list is not read. Wanted: the field layout, the
   enum of track types, and how a sequence switches transforms, particles and visibility on and off (the derrick's working `SEQUENCE 3000`).
3. **Skeletal clip format and sampler.** There are 2,338 clip `.rdm` files. The payload object `metaAnim` (0x40 bytes) and the sampler `0x142398f80`
   are not decoded. Wanted: the key layout (rotation/translation encoding, compression, the time base) and how bones map to skeleton joints.
4. **Object condition mask.** `VISIBILITY_TRANSFORM` / `Conditions` use bits 32, 64 and 65536. Wanted: the run-time test (where the object's
   state word is compared) and which game states set each bit (working, idle, damaged...). Placed objects store mask 0 / sequence -1.
   With this the viewer can offer a labelled "show buildings as working" switch that uses the engine's own rule, with no invented state.
5. **Feedback timed-event compiler `0x144032270`.** The walk timelines of feedback actors (people, animals, carts) on the island: the
   input format (`.fc`), the event types, and how a route or position track is produced. 6,110 placements already resolve; only the motion is missing.

Also open from today (lower priority): the prop-visibility map producer (`cPropBlurredVisibilityTex`, `FUN_141e93760`), the engine's
ocean dry-patch cull rule (the viewer currently drops wet patches), and the cluster-cell clamp value for the vegetation fade (`0x141eba140`).
