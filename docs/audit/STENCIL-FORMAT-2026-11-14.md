# Frame depth format: why the stencil conversion removed the device

Date: 2026-11-14. Game: Anno 1800 and Anno 117, both measured on this machine (RTX 4090,
driver as of this date), Agility SDK 1.620.1.

## 1. The failure as reported

A previous attempt changed the frame depth from `D32_Float` to
`R32G8X24_Typeless` / `D32_Float_S8X24_UInt` across `CreateDepthBuffer`, both DSVs and ~10
`DepthStencilFormat` sites. Every run then died at init:

```
DX12 init stage 'pipeline' failed: pipeline step 'shadow-pass' failed:
ShadowPass.CreateResources failed: HRESULT: [0x887A0005], Module: [Vortice.DXGI],
ApiCode: [DXGI_ERROR_DEVICE_REMOVED/DeviceRemoved]
```

The shadow pass was the **messenger**, not the cause. `ShadowPass.CreateResources`' first call
(`ShadowPass.Gpu.cs:69`, `CreateCommittedResource` for the 2048^2 map) reports
`DEVICE_REMOVED` because the device was already lost before it ran.

## 2. The cause: an illegal format cast on the depth SRV

`CreateDepthSrv` named the depth SRV `R32_Float`. D3D12 only allows a view format from the
resource's own typeless family; for `R32G8X24_Typeless` that is
`R32_Float_X8X24_Typeless`, and plain `R32_Float` belongs to the `R32_Typeless` family. The
create call **returns success** (Vortice does not check the HRESULT on
`CreateShaderResourceView`), but the device is left failed:

| step | HRESULT / device reason |
|---|---|
| `CreateCommittedResource(R32G8X24_Typeless)` | S_OK |
| `CreateDepthStencilView(D32_Float_S8X24_UInt, MS)` | S_OK |
| `CreateShaderResourceView(R32_Float, MS)` | returns S_OK, `GetDeviceRemovedReason` = `0x887A0001` |
| next `CreateCommittedResource` (the shadow map) | `0x887A0005` `DXGI_ERROR_DEVICE_REMOVED` |

Control with the family-legal cast (`R32_Float_X8X24_Typeless`): every step S_OK,
`GetDeviceRemovedReason` `0x00000000`, shadow map creates. Measured by a standalone replay of the
same calls (`work\stencil-probe\fmtprobe`, cases I and J).

The same bug was present a second time, on a **117-only** path:
`AerialPerspectivePass.cs:130` built an `R32_Float` SRV over the frame depth. 1800 therefore
rendered correctly with the format converted while 117 still lost the device - the 117 haze pass
runs after the frame is submitted, so the removal surfaced at shutdown.

## 3. What it was not

- **PSO / DSV mismatch**: not the trigger. The failure is at resource creation, before any draw,
  and the shadow pass' own PSOs (which declare the shadow map's format) create fine.
- **Memory**: not the cause. Allocations returned S_OK:
  - 1280x720, 2x MSAA: 8,388,608 B (8 MiB) -> 16,777,216 B (16 MiB), **+8 MiB**;
  - 3816x2000, 2x MSAA: 62,914,560 B (60 MiB) -> 125,829,120 B (120 MiB), **+60 MiB**;
  - 3816x2000, 4x MSAA: 251,658,240 B (240 MiB).
- **The shadow pass**: it does not use the frame depth. It owns `R32_Typeless` /
  `D32_Float` (`ShadowPass.cs:55,96`) and is unchanged. It survived `--debug-device` before the
  change (30 ERROR / 0 CORRUPTION, all `d3d12:538` / `646`).

## 4. The fix applied

`Dx12Viewer` now owns the family in one place:

- `FrameDepthResourceFormat = R32G8X24_Typeless`
- `FrameDepthFormat = D32_Float_S8X24_UInt` (the engine's depth-stencil default,
  `docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md:1137`)
- `FrameDepthSrvFormat = R32_Float_X8X24_Typeless`

Every PSO that draws against the **frame** depth declares `FrameDepthFormat`: terrain, props,
decals (inherits props), shipped terrain draw, shipped plants, grass, sky (1800 `SkyPass`, 117
`PhysicalSkyPass`), waterfalls, and the multisample check in `ChooseMsaaSamples`.

The **reflection** target keeps its own depth format, now named
`ReflectionPass.DepthFormat` (D32_Float) and used by the reflection DSV, the clear value, the
mirrored-terrain PSO and `PhysicalSkyPass.DrawReflection`'s pipeline. The reflection PSO is now
created unconditionally: at 1x MSAA the reflection pass fell back to the frame terrain PSO, whose
format no longer matches that DSV.

## 5. Verification

| gate | result |
|---|---|
| build (Release, warnings as errors) | 0 warnings, 0 errors |
| 1800 `moderate_l_01` 1280x720, scene-time 100, warmup 1 | exit 4 (30 pre-existing ERROR, identical ids), PNG MD5 `ABD6C249AA5A23030472560518701D0C` - **identical to the D32_Float baseline** |
| 117 `celtic_island_medium_01`, same args | exit 4 (30 pre-existing ERROR, identical ids), PNG MD5 `881BA4BC40BAA3A3DEA10E844071BC05` - **identical to baseline** |
| `--debug-device` 1800 | 29x `d3d12:538` + 1x `646`, 8 warnings - same as baseline |
| `--debug-device` 117 | 21x `d3d12:538` + 9x `646`, 8 warnings - same as baseline |
| `--gpu-validation` 117 | layer active, no additional message |
| render smoke, 1800, 8 islands WS 64/128/192/256/320/384/768 | 8/8 exit 0, PNG written |
| render smoke, 117, 4 islands | 4/4 exit 0, PNG written |
| changed pixels | none (MD5 equal on both games) |

`--debug-device` is **not** clean on this tree: 30 ERROR messages exist on both games before this
change (root-descriptor-table / resource-state, `d3d12:538` and `646`). They are pre-existing and
unchanged by this work; a "0 ERROR" gate cannot pass until they are fixed.

## 6. What the stencil still needs

The plane now exists, but nothing writes or tests it. `WATER_STENCIL_REF` (`0x04`,
`defines.fxh:73`) is not written, so `prop_decal.fx:317-334` (`EQUAL`, ref 4, mask 4) and the
combine's `CIRCLE_INTERSECTION_AREA_REF` gate are still unimplemented.

Blocking fact: **the water pass reads the frame depth as an SRV**, so the DSV cannot be bound for
its draws. `Dx12Viewer.Frame.cs:603-607` transitions `_depth` to
`NonPixelShaderResource` and calls `OMSetRenderTargets(rtv)` with no DSV, because the ocean pixel
shader samples the depth at `t7` to blend shallow/deep colour (`CreateDepthSrv`,
`water_ocean.fx:443`). D3D12 forbids a resource being a DSV and an SRV at once.

So the remaining work is, in order:

1. Give the water pass a **depth copy** to sample (the engine's own "Copy Default" pass does
   exactly this), then bind the frame DSV for the ocean and river draws.
2. Give the water PSOs the shipped stencil state:
   - ocean (`water_ocean.fx:1228-1239`): enable, fail/zfail KEEP, pass REPLACE,
     func NOT_EQUAL, ref `WATER_CUTOUT_STENCIL_REF|WATER_STENCIL_REF` = 5, read mask 1,
     write mask 4;
   - river (`water_inland_water.fx:1330-1336`): enable, fail/zfail KEEP, pass REPLACE,
     func ALWAYS, ref 4, write mask 4.
   The reference is per-draw (`OMSetStencilRef`), not a PSO field.
3. Give the decal PSO the shipped test (`prop_decal.fx:317-334`): enable, EQUAL, ref 4, mask 4,
   fail/zfail/pass KEEP, `ZWriteEnable` FALSE. The decal phase already draws with the DSV bound
   (`Dx12Viewer.Frame.cs:684`).
4. Re-verify: the decal gate changes pixels wherever a water decal is currently drawn on land, so
   the frame diff is expected to move in the decal regions and nowhere else.

Nothing in the engine's water state needs a stencil *format* change beyond what is now in place.
