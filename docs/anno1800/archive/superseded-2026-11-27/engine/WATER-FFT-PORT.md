# Water FFT — port contract, taken from the shipped shaders

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

Goal: replace the flat sea quad with the engine's own ocean simulation. Everything below is read
from `data/shaders/fx/water_ocean.fx`, `include/constants_water.fxh` and the shipped ambient
documents; nothing here is chosen by us.

## 1. The passes (3 render + 7 compute)

| technique | shader | kind | resource it fills |
|---|---|---|---|
| `InitWaveHeightMap` | `csInitWaveHeightMap` | compute | initial height field |
| `UpdateWaveSpectrumCS` | `csUpdateWaveSpectrum` | compute | `cWaveHeightsFFT` spectrum |
| `FftCS1` | `csRadix008A_1` | compute | horizontal Radix-8 FFT |
| `FftCS2` | `csRadix008A_2` | compute | vertical Radix-8 FFT |
| `OceanFFTWrapUp` | `csOceanFFTWrapUp` | compute | displacement + staging |
| `OceanGradients` / `OceanGradients2` | `csOceanGradients(2)` | compute | small/large wave gradient maps |
| `OceanWaveHeights` + `Downsample` + `Blur_1` + `Blur_2` | `psOceanWaveHeights*` | render | the height map the surface reads |
| `WaterFFT_TriStrip` / `WaterFFT_TriList` | `vsWaterFFT`/`psWaterFFT` | render | **the surface itself**, displaced |

Note the count: **7 compute** passes, not 11 — the other four are render passes over a full-screen
quad (`PostEffectVertex`).

**Machine-read 2026-11-11** (`ISLAND_SHIPPED_PSO="water_ocean;*;0;C4u_C4c_C4c"`, list mode): the
shipped variant carries, in this order: `WaterFFT_TriStrip[vsWaterFFT/psWaterFFT]`,
`WaterFFT_TriList[vsWaterFFT/psWaterFFT]`, `OceanGradients[/]`, `OceanGradients2[/]`,
`OceanWaveHeightsDownsample[vsOceanWaveHeights/psOceanWaveHeightsDownsample]`,
`OceanWaveHeightsBlur_1[vsOceanWaveHeights/psOceanWaveHeightsBlur]`,
`OceanWaveHeightsBlur_2[vsOceanWaveHeights/psOceanWaveHeightsBlur]`, `InitWaveHeightMap[/]`,
`UpdateWaveSpectrumCS[/]`, `FftCS1[/]`, `FftCS2[/]`, `OceanFFTWrapUp[/]`. The compute techniques report
no stages in that listing (the probe only walks graphics passes), so their CS bytecode must be taken
through `FxoDocument.ByteCode(pass, stage)`; the names differ from the table above where noted
(`UpdateWaveSpectrumCS`, `InitWaveHeightMap`). The effect is `water_ocean` under
`data/shaders/fx/`, opened through the same store the terrain/plant draws use.

**The constant block is built and printed every run** (`Environment/OceanFftConstants.cs`), from the
session's `<Water>` fields plus the engine's baked values, e.g. on `colony01_dggj_11`:

```
amplitude 0.000000005 (= <WaveAmplitude> 0.5 x 1e-8)  seed 130 (= <WaveSeed> 13 x 10)  choppy 1.4 (= <WaveChoppiness>)  wind 850
perlinAmplitude (35, 39, 46)  perlinOctave (0.45, 0.23, 1.09)  perlinGradient (2, 2.2, 2.6)  perlinSize 2.6  texelLengthX2 16
uvScale 0.0625  uvOffset 0.000977  gridLen 0.125  displacementScale 0.003906   (Ocean_CompileShaders 0x141daa620)
cWaveTime = 0.1 x elapsed scene seconds, read per frame (Ocean_AdvanceWaveTime 0x141daa5b0)
```

## 2. The constant block — `cbOceanFFT` (`constants_water.fxh:27+`)

```
float3 cPerlinAmplitude;  float cTexelLengthX2;
float3 cPerlinOctave;     float cUVScale;
float3 cPerlinGradient;   float cPerlinSize;
float  cUVOffset;  float cWaveTime;  float cChoppyScale;  float cGridLen;  float cDisplacementScale;
```

| field | source | state |
|---|---|---|
| amplitude | `<Water><WaveAmplitude>` | **PROVEN**: sim `+0x4c`, shader `cWaveAmplitude = preset × 1e-8` (0.5 → 5e-9) |
| wind speed | `<Water><WaveSize>` | **PROVEN**: `+0x50`, `cWaveWindSpeed` = 850 / 800 |
| damping | `<Water><WindDamping>` | **PROVEN**: `+0x54` |
| seed | `<Water><WaveSeed>` | **PROVEN**: `+0x5c`, `cWaveSeed = seed × 10` (13 → 130) |
| choppiness | `<Water><WaveChoppiness>` | **PROVEN**: `cChoppyScale` = 1.4 / 1.6, and equals the built-in, hence earlier "consistent" |
| patch length | built in | **PROVEN**: `cOceanPatchLength` = 4096 (sim `+0x00`) |
| min wave size | built in | **PROVEN**: `cWaveMinSize` = 1000 (`+0x58`) |
| `cWaveTime` | game clock | **PROVEN**: `Ocean_AdvanceWaveTime 0x141daa5b0`: `+= frameMs/1000 · 0.1` (0.1 per game second, speeds up with game speed) |
| grid | built in | **PROVEN**: 512², `IN_WIDTH` 516, offsets 262144 / 524288, patch blend 35..320 (`Ocean_CompileShaders 0x141daa620`) |
| `cPerlinAmplitude` | built in | (35, 39, 46) |
| `cTexelLengthX2` | built in | 16 |
| `cPerlinOctave` | built in | (0.45, 0.23, 1.09) |
| `cUVScale` | built in | 1/16 |
| `cPerlinGradient` | built in | (2, 2.2, 2.6) |
| `cPerlinSize` | built in | 2.6 |
| `cUVOffset` | built in | 1/1024 |
| `cChoppyScale` | preset | = `<WaveChoppiness>` |
| `cGridLen` | built in | 0.125 |
| `cDisplacementScale` | built in | 1/256 |

Fill site: `Ocean_UpdateConstantBuffers 0x141daaf70` (block copy at `*0x1462bc658 + 0xa0`).
Transport of the preset values: render command `WATER_SET_DESC_FFT` (162) →
`OceanSim_SetDescFFT 0x141c65b50` inside `RenderEntityExecuteCommand 0x141c46150`.

## 3. Shipped formats and sizes (measured, `DELIVERY-WATER` §10-11)

| resource | format | size |
|---|---|---|
| foam `foam01_0.dds` | BC7, 10 mips | 512² |
| noise2 | BC7 | 128² |
| underwater heightmap | BC7 | 512² |
| caustics | DXT5 | 256² |
| perlin | A16B16G16R16F | — |
| noise3d | R8 volume | 64³ |
| waves_small xz / y | BC6H volume | 512×512×48 |

The last three **cannot be loaded by our DDS reader today** (`perlin` is D3DFMT 113; `noise3d` is an
R8 volume; `waves_small` is a BC6H volume) — the decoder gap must be closed before the FFT can run,
or the simulation reads garbage.

## 4. What this port cannot start without

**Nothing.** As of the 2026-11-10 trace every input of the chain is named: the five preset keys,
the five built-in simulation values, the thirteen `cbOceanFFT` members, the grid defines and the wave
clock. Sources: `OceanSim_SetDescFFT 0x141c65b50`, `Ocean_UpdateConstantBuffers 0x141daaf70`,
`Ocean_CompileShaders 0x141daa620`, `Ocean_AdvanceWaveTime 0x141daa5b0`, plus two live captures and a
RenderDoc frame (see `anno-editor-trunk/tools/analysis/frame-features.md` §FFT).

Two implementation prerequisites remain, and neither is a research question:

1. **The DDS decoder gap — CLOSED (2026-11-11, measured).** `RawDds` parses and the upload path
   takes every one of the five water inputs, including the volumes: `RawDds` now carries the header's
   `dwDepth` and the legacy formats, and `UploadRawDdsTexture` dispatches volumes to
   `UploadRawDdsVolume`. The viewer prints the check once per run (`Dx12Viewer.Terrain.cs`,
   `ReportWaterInputs`), and on `colony01_dggj_11` it reports:

   ```
   cWaterFoamMap                 BC7_UNorm            512x512     10 level(s)   349,700 B  reader accepts
   cPerlinNoiseTex               R16G16B16A16_Float   64x64        7 level(s)    43,816 B  reader accepts
   cNoiseTex3D                   R8_UNorm             64x64x64     7 level(s)   299,721 B  reader accepts
   cSmallWaveDisplacementMapXZ   BC6H_Sf16            512x512x48   1 level(s) 12,583,060 B  reader accepts
   cSmallWaveDisplacementMapY    BC6H_Sf16            512x512x48   1 level(s) 12,583,060 B  reader accepts
   shipped inputs: 5/5 parse and match the layout the header implies
   ```

   The layout check is structural: for every level of every slice the implied byte count equals the
   payload exactly (BC7 349,572 B; BC6H 512²/16·16·48 = 12,582,912 + 148 header; R8 64³+32³+…+1³ =
   299,593 + 128 header; perlin 8 B/texel over 7 levels = 43,688 + 128). So the earlier
   "loader refuses and would mis-slice" line is stale — **there is no decoder work left before the FFT
   passes**.
2. **A deterministic frame — characterized.** Two identical runs differ only on the **plants** (the
   wind clock): 9,185 of 230,400 sampled pixels, all on foliage, terrain black in the diff. With
   `--scene-time 1000 --no-props` a terrain frame is bit-identical across runs (0 differing pixels), so
   the water A/B uses the same freeze. Anything the water pass animates itself must be driven by the
   scene clock, not wall time.

## 5. Order

0. **Shipped small waves — DONE (2026-11-11).** The two BC6H `512x512x48` volumes are bound at `t42`/`t43`
   (`WaterPass.WaveXZSrvSlot` / `WaveYSrvSlot`, past the per-material map table so nothing the terrain
   binds is overwritten) and sampled in `WaterPS` with the **`csOceanGradients` rule**
   (`water_ocean.fx:856-891`) evaluated at the pixel: four neighbour taps, `gradient = -(Δy)`,
   Jacobian `J = (1+Dx.x)(1+Dy.y) - Dx.y·Dy.x`, `fold = max(1-J,0)²`. The volume's third axis is
   `cWaveTime`, and the block carries it as `0.1 × scene seconds`
   (`Ocean_AdvanceWaveTime 0x141daa5b0`), the shipped UV rule `posWS.xz × cUVScale + cUVOffset`
   with the built-in `1/16` and `1/1024`, and `cGridLen 0.125`. The wave normal drives the fresnel
   term and `fold` darkens pinching crests.
   **Measured:** wave phase 0.0 vs 0.3 (`--scene-time 100` vs `103`) changes **52,830 of 230,400**
   sampled pixels (max delta 268) - the sea visibly moves, and every byte of it is shipped data.
   Caveat: `cWaveTime` wraps in the volume (48 slices), so two `--scene-time` values 10 s apart land
   on the same phase; A/B must differ by less than a cycle.
1. **Trace the five producers** (`cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cUVScale`,
   `cUVOffset`) in the exe — decompile the per-island water block fill. `ENGINE-WATER.md` §8.7 lists
   the open questions and the call sites tried so far. (The `cbOceanFFT` built-ins are already used;
   what is missing is which short store overrides them per patch.)
2. **Close the DDS decoder gap** for the three water textures above.
3. Implement the 7 compute passes with the constant block fed from data.
   **Milestone (2026-11-11):** the five FFT compute techniques create on the device from the shipped
   artifact - `Dx12Viewer.ShippedOceanFft.cs`, `CreateShippedOceanFft`, prints
   `5/5 compute pipeline(s) create` and each technique's root layout:
   `InitWaveHeightMap 4 params (root t0s1 x8 | table t0s1 x28 | root t0s1 x1 | root t0s0 x1 | root t1s0 x1)`,
   `UpdateWaveSpectrumCS (root t0s0 x1 | table t1s0 x1)`, `FftCS1` / `FftCS2` (3 params, no ranges),
   `OceanFFTWrapUp (root t0s0 x1 | root t0s0 x1)`. So the bytecode, the root signatures and the source-hash
   lookup are proven; what remains is the target allocation and the dispatch order below.
4. Replace the sea quad with `WaterFFT_TriStrip` displaced geometry — PENDING; the chain that feeds it is LIVE
   **and consumed**.
   **Delivered (2026-11-11, corrected 2026-11-12):** the five compute passes plus the two gradient passes and
   the engine's mip generator dispatch **29 times per recorded frame** from the shipped `.fxo`
   (`Rendering/ShippedOceanFftChain.cs`): H(0) 264,705 u32 (516 pitch, transposed), Omega 264,188 f32, two
   3-plane u32 scratch buffers (H(t)@0 / Dx@262144 / Dy@524288, 0x300000 B each, ping-ponged), and three
   `R16G16B16A16_FLOAT` 512^2 targets with a 10-level mip chain on the two gradient maps. The old
   checksum printout was retired (it read a buffer it never fenced); the proof is now a per-intermediate
   readback, `ISLAND_WATER_FFT_READBACK=1`, printed after the frame fence
   (`docs/anno1800/engine/WATER-FFT-RESOURCES.md` §8.4):

   ```
   H(t) after UpdateWaveSpectrumCS  min -6.34  max 22.88   non-zero 523,106/524,288 word-halves
   radix stage 6                    min -101   max 101.25  non-zero 524,282/524,288
   cLargeWaveDisplacementMap (t48)  (-123.2,-98.4,-52.9) … (143.9,101.3,65.0)
                                    non-zero 262,144/262,144 texels
   cLargeWaveGradientMap L0 (t49)   ±10.6 / ±5.8            non-zero 262,136/262,144
   ```

   With `--pitch 0.15 --distance 700`, `--scene-time 100`, 640x360, the chain-on and
   `ISLAND_NO_WATER_FFT=1` frames differ in 33,482 of 230,400 pixels, all inside the sea band.
   `frame.oceanfft` is 16-20 ms; `--debug-device` reports only the informational `d3d12:989`. Earlier defects
   that only a readback could show, and their fixes: a null UAV written as a buffer view removed the device,
   CBVs must be 256-byte aligned, the wrap-up was dispatched with twice the group count, and the spectrum
   pass's UAV was bound to the wrong scratch buffer.
   **Two corrections to the 2026-11-11 entry:** the radix record is `{cOStride, cIStride, cPStride,
   cPhaseBase, cThreadCount}` (0x14-byte records, 98,304 threads, all six stages twiddling), and the chain's
   spectrum pass was bound to the wrong scratch buffer — so the whole field was zero from
   `UpdateWaveSpectrumCS` on. Both are in `WATER-FFT-RESOURCES.md` §8.
   **One omission still printed every run:** `cWindDirection` has no shipped value (live weather state, so
   the chain runs a labelled viewer unit vector). The `cPStride` ordering is now settled.
5. Last: caustics and wave foam, which read the FFT gradient maps this produces.

Everything after step 2 is mechanical; steps 1-2 are why the water still looks like paint.
