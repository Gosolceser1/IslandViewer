# Anno 1800 model LOD streaming (.rdm levels)

Anno 1800 only (Anno1800.exe, Binary Ninja view_3), decoded 2026-11-30 by Claude. From the file-type map
(`ANNO1800-FILE-TYPE-ENGINE-MAP.md`): `.rdm` = 23,856 files; the per-LOD request function is `0x141e7ee70`.

## The streamer `0x141e7ee70(manager, model, flags)` (PROVEN)

- The model object has 5 LOD slots at `model+0x30`, `0xA0` bytes each, and one "level exists" byte per level at
  `model+8+i`. It sets `model+0x350 = 4`, `model+0x351 = 0x100` on entry.
- Range: walking i = 4 down to 0, it tracks the finest (`ebx`) and coarsest (`r14d`) existing level and stops once
  `i <= [CEngineSettings+0x80]` (`mov rax,[0x1462bc5e8]; movsxd r8,[rax+0x80]`) and a level was found. So every existing
  level from the coarsest down to the settings floor is loaded; nothing finer than the floor.
- Levels outside the range are released (`sub_141ed3c50`, slot flag `|= 1`). Each level inside it that is not loaded yet
  is requested: path from `sub_141e7ec80(model->vfunc+8(), level)` (the `_lod0.` -> `_lodN.` rule), then
  `sub_141f78490(0, path, manager+8, kind = level + 1, slot, flags | 0x60, mode)`.

## The floor: the Object option (PROVEN)

`CEngineSettings` (`[0x1462bc5e8]`, ctor `0x141c34cd0`) `+0x74` is option index 10 of the name table `0x145f046a0`,
the string `"Object"` (0x1450ea090). Its applier `0x14f8da980` writes:

| Object option | +0x80 finest streamed LOD | +0x88 | +0x8c |
|---|---|---|---|
| 0 | 2 (`0x1526a9f1c ^ 0x3149df8b`) | 50 | 3.0 |
| 1 | 1 (`0x1526a9f14 ^ 0xd3c14929`) | 60 (`0x1526a9f18 ^ 0x4d57412c`) | 2.5 |
| 2 | 0 | 70 (`0x1526a9f10 ^ 0xffac0f0e`) | 1.8 |
| 3 | 0 | 85 (`0x1526a9f0c ^ 0xffffffaa`) | 1.4 |
| other | 0 | 100 | 1.0 |

With no engine.ini preset the ctor leaves the option at `0x7fffffff`, so the default branch applies (floor 0).
The consumers of +0x88 and +0x8c are NOT traced.

## Viewer

`Dx12Viewer.Props.cs`: the distance rule (`0x141e50380`, ladder at settings+0xD4) picks a level, then it is clamped to
`ObjectQuality.FinestStreamedLevel` (this floor) before `PropLod.NearestShipped`. Status CLOSE: the clamp is the
engine's; which loaded level the draw takes when the distance level is not loaded yet (streaming latency) is not modelled.
