# Anno 1800 — how many shipped configs animate, and with what (2026-11-28)

Game: **Anno 1800** only. New half of `IslandViewer --animation-audit`: after the clip scan, the audit
reads every `.cfg` through the viewer's config reader (`ObjectConfig.Read`, which as of this change
carries a MODEL's `<Animations>` list), resolves each named clip against the shipped `.rdm` set, and
checks whether the mesh the same MODEL names carries a skin block (`root + 0x0C != 0`).

```
IslandViewer --animation-audit "<game>" %TEMP%\anim-clip-audit2.csv
```

## Result

```
animation: cfgs: 7,889 read, 1,818 carry <Animations>; 5,998 MODEL(s) name 37,042 clip entr(ies):
           37,038 resolve to a shipped clip, 4 missing; of the resolved, 37,032 on a skinned mesh
           (needs the pose bind), 6 on a rigid mesh; 0 unreadable
           first missing data/dlc08/graphics/quest/queen_airship/airships.cfg ->
           test_data/graphics/dummy/carsten/_end_of_year/air_ship_tests/anim/air_ship_destruction_02.rdm
PASS    animation: 2,338/2,338 clip(s) read
```

What this settles for planning:

- **Skeletal playback is the whole feature.** 37,032 of 37,038 resolved entries (99.98 %) sit on a mesh
  with a skin block, so a clip cannot be played without the skeleton pose. A rigid-mesh clip (6 entries)
  is a rounding error, and the pose bind is not optional work that can be skipped for a first version.
- **1,818 configs animate** — a quarter of the 7,889 shipped configs; clips are shared (5,998 models,
  37,042 entries, 2,338 distinct clip files).
- **4 references are missing**, all under the `test_data/graphics/dummy/carsten/…` development path, i.e.
  dev/test assets that are not in the retail install — a reference-class omission, not a shipping gap.
  They are the only unresolved names in 37,042.
- The clip side is unchanged from the first run: 2,338/2,338 clips read, 2,476 object records, 59,853
  tracks, 10,110,186 keys, 0 rejects.

## What this does not prove

No pose is composed here. The audit reads bytes and config entries only; the bind for the skinned 99.98 %
is still open (`ANNO1800-04` §7.4b). What it does give is the denominator: any playback work must cover
the skinned class, and the config side can now hand the loader the clip list it was dropping.
