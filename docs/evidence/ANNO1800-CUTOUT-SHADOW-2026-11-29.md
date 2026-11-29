# Anno 1800 — the shadow map's real format and the shipped `CutOutShadow` pass (2026-11-29)

Game: **Anno 1800** only. Change: run the shipped `CutOutShadow` technique into the shadow map. It
needs a stencil plane, so the shadow map moved from `D32_FLOAT` (a printed omission) to the confirmed
`D32_FLOAT_S8X24_UINT`. Anno 117 was not touched.

## 1. What was read

- `data/shaders/fx/model_cutout.fx` (extracted with `SequenceCore --archive-cat`):
  `technique CutOutShadow` (`:357-380`) has **two** passes: p0
  `vsCutOutMarkStencilShadow`/`psCutOutShadow` with `sbCutOutMarkStencil`, p1
  `vsCutOutClearDepthShadow`/`psCutOutShadow` with `sbCutOutClearDepth`. Unlike `CutOut`, p1 is not
  gated on `CUT_OUT_TERRAIN`.
- `vsObj2Shadow`/`vsObj2ShadowEx` (`functions_shadow.fxh:399-444`): the vertex shader reads
  `cVecShadowVPDN`, `cShadowInformation[cCurrentCascade].{ShadowMatrix,DepthTransform,DepthRange}` and
  adds `SHADOW_Z_BIAS = -0.002` (`model_cutout.fx:79`). The viewer already binds the shadow-information
  record at t1 (`functions_shadow.fxh:32`) and writes it with the raw-ortho mapping
  (`Dx12Viewer.ShippedPlants.cs` `WriteShippedShadowInformation`), so the shipped VS writes the same
  depth the viewer's own casters write.
- `constants_shadow.fxh`: `cbShadow` (b3, already a global table) and `cbShadowPartition` (b7). The
  cut-out VS reads only `cCurrentCascade` from b7; with the viewer's single partition that is 0.
- The compiled family (`SequenceCore --fxo-family model_cutout.fx`): `CutOut` and `CutOutShadow` have
  **identical root parameter lists** (`r2:0+8@1`, `r0:0+28@1`, `r1:0+1@1`, a per-context CBV and two
  root SRVs), so the material tables built for `CutOut` index the shadow technique too.

## 2. What changed

| file | change |
|---|---|
| `Passes/ShadowPass.cs` | `MapFormat = D32_FLOAT_S8X24_UINT`, `MapResourceFormat = R32G8X24_TYPELESS`; `BeginPass` clears depth **and stencil** |
| `Passes/ShadowPass.Gpu.cs` | depth SRV is `R32_FLOAT_X8X24_TYPELESS`; the old "format not proven" omission became the confirmed-format line |
| `Rendering/Dx12Viewer.Cutout.cs` | builds the `CutOutShadow` PSOs from the same variant (same root layout, `ShadowPass.MapFormat`, single-sampled), a second per-frame global table whose t0 is **null** (the map is the DSV and cannot be an SRV), t1 = the frame's shadow-information record, b7 = a zero block (`cCurrentCascade = 0`); `DrawCutoutShadows()` runs the passes after the terrain casters and before the props, matching the engine's pre-pass order (Terrain, CutOut, Model, Props), and `ShadowPass.ResumeAfterExternalDraw` restores the shadow root signature before the props |
| `Rendering/Dx12Viewer.ShippedModelWater.cs` | `BindModelWaterRoot` takes an optional `globalBase` (the material tables are absolute heap slots; the shadow draw's global table is a second region) |
| `Rendering/Dx12Viewer.Water.cs`, `Passes/WaterfallPass.cs` | the two other shadow-map SRVs changed to `R32_FLOAT_X8X24_TYPELESS` |
| `Rendering/Dx12Viewer.Frame.cs` | calls `DrawCutoutShadows()` after the casters, before `ShadowPass.EndPass` |
| `ISLAND_SHIPPED_DIAG=nocutoutshadow` | the A/B arm: the technique is skipped and the shadow map keeps the uncut terrain |

**The format detail that cost the session:** `R32G32_TYPELESS` and `R32_FLOAT_X8X24_TYPELESS` are *not*
the resource parents of `D32_FLOAT_S8X24_UINT` - `R32G8X24_TYPELESS` is - and an SRV of `R32_FLOAT` over
it is **illegal**: `CreateShaderResourceView` returns void, so the failure surfaces later as
`DEVICE_REMOVED`/`E_INVALIDARG`. With the debug layer it is `d3d12:28` ("for the resource format
R32G8X24_TYPELESS ... the view format can't be R32_FLOAT"). The frame depth has the same rule
(`AerialPerspectivePass.cs:133`).

## 3. Verification

- **Build:** 0 warnings, 0 errors.
- **Tests:** 696 passed, 0 failed, 0 skipped.
- **GPU gate:** `colony03_a03_01 --size 480x270 --debug-device` → exit 0, **0 `d3d12:` error lines**,
  `shipped cutout shadow: 4 draw(s) of technique CutOutShadow over 2 volume(s)`. The two passes are
  built with the shipped states: p0 `depth Less/Zero`, stencil `Always/Replace` ref 1 read/write 0x01;
  p1 `depth Always/All`, stencil `Equal/Keep` ref 1.
- **Frame regression:** the same island at 320x180 is **byte-identical** to the pre-change frame
  (99,335 B, 0 differing pixels), so the format change does not perturb the existing casters or water.
- **A/B at 480x270** (`ISLAND_SHIPPED_DIAG=nocutoutshadow`): **0 differing pixels**. Both volumes on
  this island are `CUT_OUT_WATER 1` (quest boats, not terrain holes), and p0's mark only fires where
  the volume is in front of the shadow depth; the pass is live (4 draws, no validation errors) but its
  visible effect on this island is nil. Shipped `CUT_OUT_TERRAIN` volumes are on player-buildable
  canals/ornamentals, so no shipped island placement exercises the terrain-hole case either.

## 4. What is still not exact

- **Bias scale** (printed `RO-CUTOUT cutout.shadow.bias`): the shipped `-0.002` is in the engine's
  normalised partition-depth units; the viewer's record maps raw ortho depth (0..1 over 1..800 m), so
  the same value is 1.6 m rather than a fraction of the partition's own depth range. It affects the
  mark pass only (p1 writes depth 1).
- **Single partition**: the shadow pass still runs 1 of the engine's 1-4 partitions (existing omission).
- **Visible proof on a terrain cut-out is missing**: no shipped island placement in the sampled set
  carries a `CUT_OUT_TERRAIN` volume; the next check is an island with a pre-built canal/ornamental
  terrain cut-out, or a save with one.

## 5. Reproduce

```
SequenceCore --archive-cat "<game>" data/shaders/fx/model_cutout.fx
SequenceCore --fxo-family "<game>" data/shaders/fx/model_cutout.fx
IslandViewer "<game>" colony03_a03_01 --screenshot on.png  --size 480x270 --debug-device
set ISLAND_SHIPPED_DIAG=nocutoutshadow
IslandViewer "<game>" colony03_a03_01 --screenshot off.png --size 480x270
```
