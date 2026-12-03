# Anno 1800 viewer: tracing a rendering fault without guessing

Written 2026-12-02 after the black-screen hunt (four separate causes, each found by measurement).

## Order of use

1. **Debug layer** - `IslandViewer.exe --game 1800 --debug-device`.
   Every D3D12 validation message is logged as `d3d12:<id>`. Group them by id to find the real ones:
   ```powershell
   Select-String -Path <log> -Pattern "d3d12:" | % { ($_.Line -replace '^.*?(d3d12:\d+)','$1').Substring(0,200) } | Group-Object | Sort-Object Count -Descending
   ```
   Resources show by name (`post g_Result#0`, `scene colour (g_ColorInput)`); give new targets a `.Name` when you create them.
   Ignore: `CheckFeatureSupport`, `writing to 3 components`, and d3d12:679 (shadow pipelines have no colour target on purpose).

2. **Post-chain trace** - environment `ISLAND_POST_TRACE=1`. Every 120th frame the log gets `posttrace` lines:
   - `0 g_ColorInput`: min/mean/max of a 64-pixel row of the scene before post. Non-zero means the scene rendered.
   - `cbPerFrame slot ...`: the live values the post shaders read (exposure, crop, back-buffer size, upscale, tone map).
   - `pso <technique>`: root flags, blend write mask, cull, depth, input layout.
   - `rdef <technique> vs|ps`: every binding and cbuffer field the shader declares.
   - per draw: each table slot `reg / offsetInTable / written at slot / name -> bound|NULL`, the render-target index and state.
   - `shade <technique> -> <target>`: the target's pixel values after the draw. In trace frames each target is first
     cleared to magenta: magenta afterwards = the draw wrote nothing; 0 = the shader ran and computed black.
   - `9 back buffer after the final copy`: what reaches the window.
   The first stage whose values go to 0 is where the image is lost.

3. **Constant coverage** - always on, printed once after 300 frames:
   `constcov after 300 frames: N shipped frame-block field(s) never written ...` plus `NF-CONST-UNWRITTEN`.
   It lists every cbPerFrame / cbCamera / cbScattering / cbShadow / cbPerContext field the shipped shaders declare that the
   viewer never wrote (it reads 0 on the GPU). Look each up in the engine writer (cbPerFrame: `sub_141e678a0`,
   docs ANNO1800-CBPERFRAME-FILL.md) and write it.

4. **Engine constants read too early** - `engine constant X: Anno1800.exe is not open (yet) [read by Type.Method]` names the
   reader. It is almost always a `static readonly` initializer; make it read on first use.

## The four causes found this way (2026-12-02)

| Symptom in the trace | Cause | Fix |
|---|---|---|
| exposure buffer read 0 | buffer created, never initialised | engine init `[0]=1.0` (0x141d9f240) |
| `cUpscaleFactor 0` in cbPerFrame | field never written | `sub_141ee3200` value, `[0x14550d868]` |
| `offsetInTable 0xffffffff ... written at slot first-1` | D3D12 APPEND offset added as a number | `ShippedPipelines.RangeOffsets` |
| d3d12:538 on `post g_Result#0` | overlay inherited the last post RTV | post chain re-binds the back buffer |
