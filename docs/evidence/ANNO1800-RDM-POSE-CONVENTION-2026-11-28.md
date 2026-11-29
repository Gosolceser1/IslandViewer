# Anno 1800 — the `.rdm` pose convention, resolved (2026-11-28)

Game: **Anno 1800** only. Reader: `src/IslandEditor.Viewer/Assets/RdmPose.cs`,
`RdmAnimationJoint.Sample`, check: `IslandViewer --pose-audit <game> <mesh.rdm> <clip.rdm>`.

## The rule, from an independent implementation

[`lukts30/rdm4`](https://github.com/lukts30/rdm4) (MIT) is a working `.rdm` ⇄ glTF converter with
animation support. Its loader and exporter state the convention:

- `rdm4lib/src/lib.rs`, `add_skin`: *"apply rotation and negate vector / aka -1 * (UnitQuaternion*Vector)"* —
  `runtime_translation = -R(q) · stored_translation`, **rotation used as stored**.
- `rdm4lib/src/gltf_export.rs`, `put_joint_nodes`: `bindmat = T(runtime_translation) · R(q)` is the joint's
  global bind, `inverseBind = bindmat⁻¹`, and the local is `inv(bind_parent) · bind_child`
  (*"the rdm model file stores global space transforms"*).
- `put_rdm_anim`: the frame is written as the joint node's **local** transform with the quaternion's **w
  negated** — `(x, y, z, −w)` — and linear interpolation.

So, in the viewer's terms:

```
rest(global)  = T(−R(q)·t) · R(q)          // q as stored, t rotated by q then negated
frame(local)  = T(frame.t) · R(x_frame, y_frame, z_frame, −w_frame)
pose          = chain(frame, parents)      // a root's parent is the object
palette       = inverse(rest) · pose
```

## Measured on shipped pairs (`--pose-audit`)

| mesh + clip | joints matched | first frame (palette vs identity) | midpoint | verdict |
|---|---|---:|---|---|
| `fishing_boat_lod0` + `fishing_boat_walk_01` | 15/15 | mean **0.00°**, max 0.03°, translation 0.000 | mean 0.82°, max 1.69° (mast sway) | exact at the bind; moves |
| `heavy_10_module_drill_lod0` + `heavy_10_module_work01` | 2/2 | mean **0.00°**, max 0.00° | mean 0.00° — the clip has a key at exactly 5.000 s with identity rotation, so this is the data; translation changes 0.005 | exact at the bind |
| `residence_colony_02_tier01_normal_m_01_lod2` + `stand_normal_01` | 31/31 | mean **99.92°**, max 132.73° | mean 97.37° | clip's root frame ≠ mesh's root frame |

The old reading here (`rest = inverse(T(t)·R(q))`, i.e. `q⁻¹`, `−(q⁻¹·t)`) agrees with the new one on
Y-only rigs — which is why the biped's *y* chain matched in `ANNO1800-04` §4 — and differs on X/Z, which is
where the "mirrored joints" conclusion came from. The biped's 90° is not a mirror: the clip's root frame is
identity where the mesh's root is ±90°, and the clip is the *shared* resident clip the config names. Played
as authored, that character is turned by its clip's root frame; correcting it needs the engine's binding
(the ANIMATION record's `GUID`/`SkeletonID`/`BoneID`), not a pose-math change.

## State

- The math is implemented and checked end-to-end on real files: `RdmPose.Palettes` + `--pose-audit`.
- Not yet wired into the draw path: no frame diff of a placed object has been produced.
- `RdmSkeleton.RestPose` still returns the old (inverse) convention, which `ObjectConfig.BoneFrame` uses
  for BONELINK prop placement. The two disagree on X/Z; migrating it needs a frame diff of a BONELINK prop,
  so it is left as-is and recorded here rather than changed unverified.
