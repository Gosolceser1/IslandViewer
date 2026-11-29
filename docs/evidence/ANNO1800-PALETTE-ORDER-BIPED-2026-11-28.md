# Anno 1800 — the palette order, and why the resident bipeds were being refused (2026-11-28)

Game: **Anno 1800** only. Supersedes the "biped needs a source rig" conclusion of
`ANNO1800-ANIMATION-PLAYBACK-SAMPLE-2026-11-28.md`.

## The finding

The palette multiplication order is what separates a pose from a stretch:

| palette | resident biped, first frame | mesh's own bounds |
|---|---|---|
| `inverse(rest) · pose` | 1.5 × 0.7 × 1.6 m, mean vertex displacement 0.804 m | 0.64 × 0.635 × 0.115 m |
| **`pose · inverse(rest)`** | **0.14 × 0.63 × 0.23 m, mean displacement 0.282 m** | same |

The second row is a standing figure: height 0.63 m against the mesh's 0.637 m. Both orders give the
**identical rotation angle** (the trace of a product is order-invariant), which is why the old
"palette angle ≤ 2°" gate saw ~100° and rejected the pairing: it was measuring the *pose* (an idle is
legitimately ~100° from the T-pose bind), not whether the pose belongs to the mesh.

The viewer's `Matrix4x4` path already multiplies in the shipped order, so **no pose math changed** —
the decision was wrong. `ShippedModelAnimation` now tests what a wrong convention actually breaks: the
largest joint displacement against the mesh's own stored bounding-box diagonal (viewer rule, printed).

The flat rigs are unaffected: `fishing_boat_lod0 + fishing_boat_walk_01` stays at 0.0° and identical
bounds under both orders (at the bind the two products are both the identity).

## Measured after the gate change (`moderate_3rdparty06_01`)

```
14 skinned ShaderID 8 part(s): 13 play a shipped clip, 1 stays in the rest pose
```

Residents (`m_resident_normal_idle_01`, 31 joints), workers (`f_resident_normal_work_01`, 31 joints),
a bag carrier, a child with a balloon, the harbour crane and the boats — the biped family that was
previously refused now plays with its own clips.

Frame diff, same scene time, animation on vs off:

| build | pixels differing | max delta |
|---|---:|---:|
| before (bipeds refused) | 1,632 (0.177 %) | 187 |
| **after (bipeds playing)** | **1,940 (0.211 %)** | 187 |

bbox x 460–742, y 209–642 — the settlement where the actors stand. The count grows with the actors and
nothing else changes.

## Caveat recorded

The frame diff at the island camera is small because the actors are a few pixels tall; the bounds
comparison above is the structural evidence, the diff the visual one. A close-up crop
(`--target`/`--distance` on an actor) is still the cleaner visual and is the follow-up.
