# Anno 1800 — the whole animation-clip population, read (2026-11-28)

Game: **Anno 1800** only. Reader: `src/IslandEditor.Viewer/Assets/RdmAnimation.cs`. Format:
`docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` §7.4a. Command:

```
IslandViewer --animation-audit "<game>" %TEMP%\anim-clip-audit.csv
```

The scan walks the archive index (23,790 `.rdm`), classifies each by its root record (`meta` non-zero =
mesh, `metaAnim` non-zero = clip) and reads every clip. Exit code is 1 on any rejected clip or read
error, so it gates the reader.

## Result

```
animation: 23,790 shipped .rdm file(s)
animation: 23,790 file(s), 1,349,965,932 B; 21,450 mesh(es), 2,338 clip(s), 2 with neither block, 0 unreadable
animation: 2,476 object record(s) (42 clip(s) with >1), 59,853 track(s), 10,110,186 key(s)
animation: frame rates 1 fps x2, 4 x3, 5 x5, 8 x1, 10 x6, 15 x2029, 18 x4, 20 x6, 25 x3, 30 x408,
           40 x1, 45 x1, 60 x3, 78 x2, 100 x2; duration/last-key mismatches 0; duplicate track names 34
PASS    animation: 2,338/2,338 clip(s) read
```

What the population settles, beyond the five-file probe that established the format:

- **`+0x08` is the duration**: the last key time equals it within two authored frames on **2,476/2,476**
  object records. This is the strongest confirmation that the field is not a reserved word.
- **`metaAnim` may hold several records**: 42 clips carry more than one (2,476 records over 2,338
  clips). A reader that requires exactly one rejects them; the 32-track biped clip additionally shows
  `+0x0C` is not a record/track count.
- **The frame rate is not always 15**: 15 fps on 2,029 object records, 30 on 408, and a tail of
  1/4/5/8/10/18/20/25/40/45/60/78/100. 15 is the mode, not a constant.
- **A null model name is legal**: `data/graphics/buildings/production/workshop_01/anim/workshop_01_work_01.rdm`
  points its record name at 0 and names only its tracks. This was the single rejection of the first
  run (2,337/2,338) and is now read as an empty name, which is what the engine's readers do with a
  pointer below 9 (`0x144283150`, `0x1442837a0`).
- **34 object records repeat a track name** (same bone animated twice). The reader keeps both, in
  document order; the engine's sampler walks its pair table and stops at the first match, so playback
  must decide which one wins — recorded here, not resolved.
- The 2 files with neither block are the known `weaving_machine_simple_idle_01.rdm` and
  `stadium_fence_lod4.rdm` (`ANNO1800-04` §1), not a clip-format case.

## What this does and does not prove

It proves the **parse**: every shipped clip is structurally readable by the viewer's reader, with the
block framing, record, track, key layout and field meanings above. It does **not** prove playback: the
clip-space → mesh-space bind for hierarchical rigs is still open (`ANNO1800-04` §7.4b), and no pose is
composed here. The audit reads bytes only.
