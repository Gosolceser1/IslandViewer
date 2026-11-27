# Water stencil: the depth copy, the two state blocks and the decal test

Date: 2026-11-14. Games: Anno 1800 (`campaign_moderate_player01_01`) and Anno 117
(`celtic_island_medium_01`), 1280x720, `--scene-time 100 --warmup 1`, props on, MSAA 2x
(`engine.ini` preset UltraHigh, `Anti-Aliasing` index 1). This is the work
`docs/audit/STENCIL-FORMAT-2026-11-14.md` §6 left open; the depth format itself was fixed there and
is unchanged here.

## 1. What was implemented

### 1.1 `cDepthBufferCopy` for the surface (`Dx12Viewer.cs`, `Dx12Viewer.Water.cs`, `Dx12Viewer.Frame.cs`)

`psWaterFFT` samples the scene depth at `t7` (`water_ocean.fx:443`, `:469/:478/:485`), and the
engine samples **a copy** of it — `cDepthBufferCopy` (`constants.fxh:302`), written by the "Copy
Default" pass right after the opaque phase (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.5.1) pass 1, `vs 2062 / ps 2063`). D3D12
forbids one resource being a DSV and an SRV at once, so with the frame DSV bound for the water's
stencil write the live target cannot be sampled.

- `Dx12Viewer.CreateDepthCopy()` allocates a second `R32G8X24_Typeless` /
  `D32_Float_S8X24_UInt`-family resource at the back-buffer size and writes an
  `R32_Float_X8X24_Typeless` SRV at **heap slot 187** (`WaterPass.DepthCopySrvSlot`, the first free
  slot after the water table's 162..186). Same format family as the frame depth because
  `CopyResource` requires it; the SRV cast is the legal one measured in STENCIL-FORMAT §2.
- `CopyDepthForWater()` runs after the opaque phase, before the FFT/surf work:
  `DEPTH_WRITE → COPY_SOURCE`, `CopyResource`, `COPY_DEST → PIXEL_SHADER_RESOURCE`, and the frame
  depth to `NON_PIXEL_SHADER_RESOURCE` for the surf dispatch.
- `WaterPass.Draw` binds `DepthCopySrvSlot` at root parameter 1 (`t7`). The surf step
  (`PhysicalWavesPass`) keeps reading the **live** depth at slot 7: it runs before the water draws,
  with no DSV bound.
- The copy keeps the frame's sample count (`CopyResource` requires identical descriptions, and
  D3D12 has no depth resolve for `R32G8X24`). At 1x it is single-sampled; at the 2x these runs use,
  the surface loads it as `Texture2DMS` sample 0 — the identical instruction it used on the live
  target, so the copy changes no shading input.

### 1.2 The two water state blocks (`Passes/WaterPass.cs`)

`WATER_CUTOUT_STENCIL_REF` = 1 and `WATER_STENCIL_REF` = 4 (`defines.fxh:71,73`). The references are
per draw (`OMSetStencilRef`), never PSO fields.

| PSO | depth | stencil | shipped source |
|---|---|---|---|
| ocean (`PipelineDescription`) | `DepthEnable TRUE`, `DepthFunc LESS`, `ZWrite ALL` — the block assigns none of them, so the engine defaults apply (RD3D-PASSBIND.md §6.3) | enable, fail/zfail `KEEP`, pass `REPLACE`, `StencilFunc NOT_EQUAL`, read mask **1**, write mask **4**, ref **5** (`CUTOUT\|WATER`) | `water_ocean.fx:1228-1239` (`sbWaterFFT`, `sbWaterFFTNoCull`) |
| river (`RiverPipelineDescription`) | `DepthEnable TRUE`, `DepthFunc LESS`, `ZWrite ALL` | enable, fail/zfail `KEEP`, pass `REPLACE`, `StencilFunc ALWAYS`, read mask `0xff` (the block sets none), write mask **4**, ref **4** | `water_inland_water.fx:1330-1336` (`sbInlandWater`) |
| river pass 0 (`RiverClearDepthPipelineDescription`) | `DepthFunc ALWAYS`, `ZWrite ALL`, colour write mask **0** | enable, fail/zfail/pass `KEEP`, `StencilFunc EQUAL`, read mask **4**, ref **4** | `water_inland_water.fx:1347-1363` (`sbInlandWaterClearDepthOnOcean`) |

The ocean's `NOT_EQUAL` + read mask 1 is the cut-out test: a pixel whose bit 0 is set is not water.
Its `REPLACE` + write mask 4 sets the water bit for every pixel the surface covers.

### 1.3 The river's clear-depth pass (`WaterPass.DrawRivers`, `Shaders/Water.hlsl`)

The engine's `RiverDefault` technique is two passes (`water_inland_water.fx:1424-1442`): p0 clears
the ocean's depth where the water bit is set (`vsRiverClearDepth` puts `z = w`, i.e. the far plane,
and `psRiverClearDepth` writes nothing), p1 draws the ribbon. p0 exists because the ocean writes its
own depth: without it a river mouth the sea covers would be z-rejected. Both passes are issued over
the whole ribbon set, in that order, with ref 4.

### 1.4 The decal test (`Dx12Viewer.Pipelines.cs`, `Passes/PropPass.cs`, `Dx12Viewer.Frame.cs`)

`prop_decal.fx:317-334` (`sbProp`): `StencilEnable`, `StencilFunc EQUAL`, ref/mask
`WATER_STENCIL_REF` = 4, fail/zfail/pass `KEEP`, `ZWriteEnable FALSE`. The decal phase sets
`OMSetStencilRef(4)` before the draws; the DSV is already bound there (`Frame.cs`).

The **`.cfg` terrain decals do not get the gate**. They keep a second PSO
(`PropPass.PipelineTerrainDecal`) with the same blend and depth state and no stencil test: the
engine bakes that geometry into the terrain (`TerrainBakeDecal`, `RO-SHIPPED-BAKE-STAGES`) and never
runs it through `prop_decal.fx`, so applying the water bit would reject every terrain decal on land.
The choice is per mesh (`PropGpuMesh.TerrainDecal`) at the draw (`Dx12Viewer.Props.cs`), and the
per-frame line reports both counts.

### 1.5 The stencil clear

`ClearDepthStencilView(dsv, ClearFlags.Depth | ClearFlags.Stencil, 1f, 0)`. Without the stencil
half, a pixel the previous frame's water covered would keep bit 4 after the water moved off it and
the decal would still pass there.

### 1.6 117's haze reads the copy

`RecordAerialPerspective` now samples `_depthCopy` (the pre-water opaque depth) instead of the live
frame depth: the water writes its own depth, and the engine's post passes read `cDepthBufferCopy`.
With the copy, an open-sea pixel still has depth 1.0 and the pass still ends the ray on the mirror
plane (`ReflectionCamera.MirrorHeight`), so the haze is unchanged (see §3).

## 2. The omission line

`Log.Omission("prop.decal", "prop decal: … the WATER_STENCIL_REF test … is not applied (the water
writes no stencil here) …")` is gone. In its place, two `Log.Info` lines and one `Console` line:

```
water    stencil: the ocean writes WATER_STENCIL_REF (bit 4, write mask 4) with the shipped cut-out
         test (StencilFunc NOT_EQUAL, StencilMask 1, StencilRef 5, fail/zfail KEEP, pass REPLACE,
         water_ocean.fx:1228-1239) and the inland water writes the same bit with StencilFunc ALWAYS
         (ref 4, water_inland_water.fx:1330-1336), after its clear-depth pass (EQUAL ref 4 mask 4,
         z = w, :1347-1363); the frame DSV is bound for both draws and the decal phase tests the bit
         (EQUAL ref 4 mask 4, prop_decal.fx:317-334)
prop decal: <N> shipped prop_decal.fx decal instance(s) draw with the shipped test (… EQUAL,
         StencilRef 4, StencilMask 4, … ZWriteEnable FALSE …), so only the pixels the water marked
         with WATER_STENCIL_REF pass; <M> .cfg terrain decal(s) keep the ungated PSO …
```

Both are printed on every island (`--no-water` prints neither because the pass does not exist).

## 3. Verification

### 3.1 Frames (same binary, same command, before vs after)

| island | before | after | changed |
|---|---|---|---|
| 1800 `campaign_moderate_player01_01` | `20C794AC1408FAE5EE5FD91AF0809EBC` | `830D615F81039E155B2F3CFD21FD6FA7` | 897 px = 0.097 %, mean &#124;ΔRGB&#124; 14.41, max 70, bbox x 223..1016 y 155..719 |
| 117 `celtic_island_medium_01` | `881BA4BC40BAA3A3DEA10E844071BC05` | `E13C9B99A290E7B639B00987EB4DBB78` | 991 px = 0.108 %, mean &#124;ΔRGB&#124; 15.47, max 40, bbox x 69..1221 y 110..719 |

On the current tree (23:16, after the concurrent distance-cluster work landed) the same two runs are
`BD49362A74C15F29296A19A94DE50F9D` (1800) and `AC886F51B6544725B403927F2F016B5A` (117), both exit 0;
those numbers are not comparable with the pair above because the cluster pass changes the props.

**Water-mask overlap** (water mask = the same build with `--no-water`, i.e. every pixel the water
pass touches):

| island | changed | inside the water mask | outside |
|---|---:|---:|---:|
| 1800 | 897 | 882 (98.33 %) | 15 (1.67 %) |
| 117 | 991 | 991 (100.00 %) | 0 |

The 15 "outside" pixels on 1800 are the MSAA edge of the same silhouette: 25 px that were water are
not any more and 15 that were not are, a net −10 px of water coverage, and their `--no-water` colour
equals the baseline colour (the water's contribution was below one level there before). So the
change is the **water's own outline**, not terrain, props or sky: those change 0 px.

**Why the outline moves at all.** The surface's pixel stage has its own depth test
(`Water.hlsl:601-611`) with a 1 mm world-space epsilon, because until now the DSV could not be
bound. With the DSV bound, the PSO's shipped `DepthFunc LESS` decides, with no epsilon, and it
rejects the sub-pixel band where the seabed is up to 1 mm nearer than the displaced surface. That
is the engine's decision, not a new constant. Measured control: setting `DepthWriteMask` to `ZERO`
reproduces the same 897 px exactly, so **none** of the change comes from the depth write; it is the
depth test. No other pass reads the changed depth in these frames (the waterfall pass and the decal
pass both draw nothing over it here).

### 3.2 `--debug-device`

| run | before | after |
|---|---|---|
| 1800 | 29× `d3d12:538`, 1× `646`, 8× `989`, exit 4 | **29× `538`, 1× `646`, 8× `989`, exit 4** |
| 117 | 21× `538`, 9× `646`, 8× `989`, exit 4 | **21× `538`, 9× `646`, 8× `989`, exit 4** |

The change adds **no** message on either game: the copy, its SRV, the two stencil PSOs, the
clear-depth PSO and the decal PSO all validate. Exit 4 is the pre-existing error count (the viewer
exits non-zero when the layer reports any ERROR), unchanged.

The 538 count scales with the number of compute dispatches, so the concurrent cluster work in this
tree raises it: the same run at 23:13 reports 1027× `538`, 23× `654`, 3× `1001`, 1× `646`, 8× `989`
(the cluster pass adds ~1000 dispatches and two new message ids). Those ids are that work's, not
this change's; the before/after pair above is the comparison that isolates this change.

### 3.3 What `d3d12:538` and `646` are

Neither is the illegal-view/format class fixed in STENCIL-FORMAT. Both are compute-descriptor-table
binding checks, both vanish with `--no-water`, and both are pre-existing (identical ids and counts
before this change):

- **538** (29 on 1800, 21 on 117): `SetComputeRootDescriptorTable: … Resource state (0x80:
  PIXEL_SHADER_RESOURCE) of resource … is invalid for use as a NON_PIXEL_SHADER_RESOURCE. Expected
  0x40 … This validation is being enforced at bind … because the descriptor … is declared as
  DATA_STATIC_WHILE_SET_AT_EXECUTE.` It is a **resource-state** mismatch: a texture left in
  `PIXEL_SHADER_RESOURCE` by the previous frame's surface draw is bound into a compute table that
  declares a non-pixel read. The GPU reads the same bytes; the layer rejects the declaration.
  Decomposition (measured): with `ISLAND_NO_WATER_SURF=1` 14 remain and 646 disappears, so the surf
  step accounts for 646 and ~15 of the 538s, and the ocean FFT chain's own compute binds for the
  rest.
- **646** (1 on 1800, 9 on 117): `SetComputeRootDescriptorTable: Specified GPU Descriptor Handle
  (ptr … at 185 offsetInDescriptorsFromDescriptorHeapStart) of type SRV, for Root Signature's
  Descriptor Table (Parameter Index [3])'s Descriptor Range (Range Index [0] of type
  D3D12_DESCRIPTOR_RANGE_TYPE_UAV) have mismatching types.` It is a **descriptor-type** mismatch: a
  UAV range is set from a table position that holds an SRV.

The fix is a state transition and a descriptor, not a format: the FFT chain must leave its three
outputs in `ALL_SHADER_RESOURCE` (or transition them before the next frame's compute tables read
them) and the surf step must initialise/bind the right UAV range. Both edits are in
`Rendering/ShippedOceanFftChain.cs` and `Passes/PhysicalWavesPass.cs`, which this task's file list
excludes while a 301-island accounting sweep runs from this tree; they are left unchanged and
reported, not silenced.

### 3.4 Exit codes, build

| gate | result |
|---|---|
| 1800 `campaign_moderate_player01_01` 1280x720, no debug layer | **exit 0** |
| 117 `celtic_island_medium_01` 1280x720, no debug layer | **exit 0** |
| `dotnet build src\IslandEditor.Viewer … -c Release -p:BaseOutputPath=%TEMP%\opencode\stencil\bin\` | **0 warnings, 0 errors** |

The frames and counts in §3.1-§3.3 were measured on the build of this tree at 22:26 and re-measured
identical at 22:32 (1800 `830D615F81039E155B2F3CFD21FD6FA7`, 117 `E13C9B99A290E7B639B00987EB4DBB78`).
A second agent is editing this tree concurrently (`Rendering/Clusters/*`, `Rendering/GpuTimers.cs`,
the `OceanSpectrumModel` rename); from 22:39 their in-flight work fails at `cluster-pso`
(`E_INVALIDARG`) and at `Dx12Viewer.Clusters.cs:633` (`CS0841`), so the viewer falls back to the
software rasterizer and a fresh DX12 frame of either island could not be produced after that point.
None of those files is touched by this work, and the last build in which they compiled was 0
warnings / 0 errors with these changes in it. Re-run the two frames and the two `--debug-device`
runs once their cluster work lands.

### 3.5 The sea and the rivers

- The sea still carries its crests: `moderate_l_01`, `--target 170,0,380 --distance 28`, t100 vs
  t103 = **363,202 px changed** (39.4 %, mean &#124;ΔRGB&#124; 40.7) — the wave field, the surf step
  (`csPhysicalWaves 2048x2048, Dispatch(256,256,1)`) and the caustics still run. The reference
  figure quoted for this check (43,696 px, 0 above row 250 at >2/255) **did not reproduce** with
  the stated command on this tree at 1280x720, 640x360, `--pitch 12`, or on
  `moderate_l_01_river_01` / `colony01_l_06_river_01`; the numbers above are this tree's, measured
  with the same target and distance.
- The rivers still carry water: `colony01_l_06_river_01` builds and draws **5 rivers, 888 vertices,
  878 triangles** through the two-pass technique (clear-depth then ribbon), and the per-island
  accounting line is `water rivers 5 declared, 5 built, 0 reported`.

## 4. What is still open

- **No water decal exists on either reference island**: the decal phase reports 0
  `prop_decal.fx` decal instances on both (355 and 67 `.cfg` terrain decals, which are not gated).
  So the decal test's *pixel* effect cannot be shown on these two frames; its state is verified by
  the PSO (quoted above), by the layer accepting a stencil PSO against the `D32_Float_S8X24_UInt`
  DSV, and by the frame showing no unintended change. A positive pixel case needs an island with a
  `Type=Decal` prop placed on the sea.
- The ocean's `ZWriteEnable TRUE` means a decal that the viewer places at sea level 0 (`cAlignOnWater`
  without a wave height, already a printed omission) can be depth-rejected by a crest. That is the
  engine's ordering; the alternative (no depth write) was measured to give the identical 897 px and
  would leave the river's clear-depth pass clearing nothing.
- The population omission baseline still lists the removed `prop.decal` omission; rebuild it with
  `python -I tools/omission_baseline.py build …` once the concurrent tree work settles.
