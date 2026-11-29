# Anno 1800 — one upload map per frame for the ocean per-call blocks (2026-11-29)

The shipped ocean surface needs one 160-byte `cbOceanFFTPerCall` block per patch. The first
implementation mapped and unmapped the 4 MiB upload buffer once per patch — 331 `Map`/`Unmap` pairs
per frame on `campaign_moderate_pyrphorians01`. `OceanPatchMesh.Update` already produces the complete
visible list before any draw, so the blocks can be written in one pass.

## Change

- `WaterPass.RecordPatchesShipped` now takes a `prepare(IReadOnlyList<OceanPatch>)` callback after
  `Update` and before `Record`.
- `Dx12Viewer.ShippedOceanSurface` maps `_oceanPerCall` once, writes every visible patch's 256-byte
  slot, unmaps, then draws. The draw callback only computes the slot address and sets root CBV 1.
- No shader, constant, vertex, state or draw-order change.

## Measurement

`campaign_moderate_pyrphorians01`, 960×540, `--warmup 4 --debug-device`, 5 recorded frames:

| | before | after |
|---|---:|---:|
| recorded CPU | 77.31 ms/frame | **61.65 ms/frame** |
| frames per second | 13.0 | **16.4** |
| GPU total | 7.28 ms | 4.18 ms (variance) |
| water-ocean GPU | 3.71 ms | 2.17 ms (variance) |
| image | — | **byte-identical SHA-256** `64AF1011165B21BC4C05CF5499534CC599A736E0CA6F44BE26D2C3937DD7813D` |

The 15.7 ms/frame CPU reduction is consistent with removing 330 `Map`/`Unmap` pairs; the frame diff is
zero, so the optimization changes no pixel.

## Verification

- Build: 0 warnings / 0 errors.
- Tests: **722/722**.
- The island's log still reports 331 patches with the shipped `WaterFFT_TriStrip`/`TriList` passes and
  0 D3D12 validation errors.

The all-island render gate is being re-run on this build; the earlier 301/301 report is for the
pre-optimization build and its frames are byte-identical on the measured island.
