# ANNO 117 — the sea (Anno117.exe + the 117 archive)

Game: **Anno 117 - Pax Romana**. Anno 117 only; no Anno 1800 address is used as evidence.

Labels: **PROVEN** (shipped file or decoded byte/instruction), **INFERRED**, **UNKNOWN** (with what was
tried).


> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.

## 0. The correction this note starts with

The viewer's 117 ocean gate says *"Anno 117 renders its sea with `ocean_simulation.fx`"* and marks it
INFERRED. **Both files ship, and they are different systems:**

- `data/shaders/fx/ocean_simulation.fx` (30,106 B) is the **wave-spectrum FFT simulation** (compute only,
  no surface pass), §2.
- `data/shaders/fx/water_ocean.fx` (49,737 B) is the **sea surface** — vertex + pixel passes that render
  into the deferred G-buffer with a velocity target, §1.

So the sea is `water_ocean.fx`; `ocean_simulation.fx` feeds it. The viewer's sentence should be
corrected when this note is reviewed.

Other water effects 117 ships (shipped-file PROVEN): `water_physical_waves.fx` 15,091 B,
`water_reflection.fx` 2,142 B, `water_cluster_flow.fx` 11,048 B, `local_water_area.fx` 2,543 B,
`water_inland_water.fx` 86,455 B, `water_effects.fx` 17,572 B, `model_water.fx` 33,949 B,
`model_ocean_decal.fx` 10,912 B.

## 1. The surface: `water_ocean.fx` (117) — PROVEN, from the shipped source

Per-call block (the only root descriptor block in the file):

```
root_descriptor_often_changed cbuffer cbOceanRenderingPerCall
{
    float4x4 cMtxOceanLocal;
    float4x4 cMtxOceanWorld;
    float3   cLocalEye;
};
```

Vertex input is **`float2 PositionOS : SV_Position`** — two floats per ocean vertex (a patch grid, no
height/normal payload). `vsOcean` outputs: `SV_Position`, `PhysWaveHeight`, `WaterDepth`,
`PositionWS` (with choppy displacement), `PositionWS2` (without), `PositionPS`, and a velocity lane — one
packed `VELOCITY_TYPE` when `ENABLE_VERTEX_SHADER_VELOCITIES` is defined, otherwise both
`CurrPositionPS`/`LastPositionPS`.

Pixel outputs (deliberately matching the deferred G-buffer struct `PSOutRTTDefault`):

```
SV_Target0 Color   SV_Target1 Alpha   SV_Target2 Velocity
```

Techniques and their render targets (PROVEN, technique `RenderTarget =` lines):

| technique | render target |
|---|---|
| `PatchInner` | `RTT_DEFAULT_WITH_VELOCITY` |
| `PatchBoundary` | `RTT_DEFAULT_WITH_VELOCITY` |
| `MaskPatchInner` / `MaskPatchBoundary` | `RTT_REFLECTION_MASK` |
| `PatchInnerWireframe` / `PatchBoundaryWireframe` | `RTT_DEFAULT_WITH_VELOCITY` |
| `MaskPatchInnerWireframe` / `MaskPatchBoundaryWireframe` | `RTT_REFLECTION_MASK` |
| `OceanWetnessMask` | `RTT_WETNESS_MASK` |

The effect defines `ENABLE_SHADER_AA`, `FADE_OUT_UNDERWATER_UNDISCOVERED_TINTING` and
`ENABLE_REFLECTION_MAP` in the source head (per-variant defines are in the `.fxo`, not read here).

**Consequence for the viewer:** the 117 sea is a deferred pass writing colour+alpha+velocity, with a
separate reflection mask and a wetness mask. The viewer has no deferred G-buffer, no velocity target and
no wetness pass → the 117 sea is **MISSING** (the present gate that suppresses the 1800 forward ocean on
117 data is correct but leaves no sea).

## 2. The simulation: `ocean_simulation.fx` (117) — PROVEN, from the shipped source

Constant blocks:

```
root_descriptor cbuffer cbFFTPerCall
{
    uint  cThreadCount;
    uint  cOStride;
    uint  cIStride;
    uint  cPStride;
    float cPhaseBase;
};
cbuffer cbSpectrumConstants { uint cIsDy; };
```

The radix kernel is the 8-point butterfly with 1/8 and 3/8 twiddles (`COS_PI_4_16` =
0.7071067811865475, `TWIDDLE_1_8` = (c, -c), `TWIDDLE_3_8` = (-c, -c)) over `groupshared float2
fftStorage[FFT_MAX_MAP_SIZE]`; input/temp are array textures indexed `uint3(x, y, z)`
(`cIFFTInput`, `cIFFTTemp`).

Entry points and group sizes (PROVEN, `[numthreads]` lines):

| entry | numthreads | technique |
|---|---|---|
| `csInitWaveSpectrum` | 16,16,1 | `InitWaveSpectrum` |
| `csUpdateWaveSpectrum` | 16,16,1 | `UpdateWaveSpectrumCS` |
| `csFFTRadix8Vertical` | 1, `FFT_MAX_MAP_SIZE`/8, 1 | `OceanWaveIFFTVertical` |
| `csFFTRadix8Horizontal` | `FFT_MAX_MAP_SIZE`, 1, 1 | `OceanWaveIFFTHorizontal` |
| `csFFTRadix2Vertical` | 1, `FFT_MAX_MAP_SIZE`, 1 | `OceanIDFTRadix2Vertical` |
| `csFFTRadix2Horizontal` | `FFT_MAX_MAP_SIZE`, 1, 1 | `OceanIDFTRadix2Horizontal` |
| `csOceanWaveGradients` | `FFT_GRADIENTS_THREAD_GROUPS`², 1 | `OceanWaveGradients` |
| `csOceanWaveHeightsWriteReadback` | 8,8,1 | `OceanWaveHeightsWriteReadback` |

`FFT_MAX_MAP_SIZE`, `FFT_GRADIENTS_THREAD_GROUPS` and the variant defines are compile-time values of
the shipped `.fxo`; they are **UNKNOWN** here (next step: hash the source, pick the 117 cache variant,
dump its defines with `FxoProbe`). The 1800 numbers are not copied in.

The engine has both a radix-8 and a radix-2 path (`OceanWaveIFFTVertical/Horizontal` vs
`OceanIDFTRadix2Vertical/Horizontal`) — two schedules exist in 117, unlike the single 8-radix schedule
the 1800 chain uses; which one runs for which map size is UNKNOWN.

## 3. What Anno117.exe says (PROVEN strings, references UNKNOWN)

The executable names all three effects (UTF-16 strings in `.xtext`):

The effect paths are **UTF-16** and BN's string index does not cover UTF-16, so they carry no BN
address (the earlier `0x14559d5a0`/`0x14559e408`/`0x14559d2b0` were byte-scan addresses of the packed
on-disk image and are withdrawn).

The engine's render-target names are ASCII and **BN-verified** (block `0x1451e4818..0x1451e4f90`):
`RTT_DEFAULT` `0x1451e4818`, `RTT_NORMALS` `0x1451e4838`, `RTT_REFLECTION` `0x1451e4d48`,
`RTT_SKY_CUBEMAP` `0x1451e4db0`, `RTT_PHYSICAL_WAVES_COLOR_0/1` `0x1451e4df0`/`0x1451e4dd0`,
`RTT_WATER_PARTICLES` `0x1451e4e10`, `RTT_WATER_REFLECTION` `0x1451e4e28`.

**Note:** `RTT_DEFAULT_WITH_VELOCITY` (the shader's `RenderTarget` value) is **not** an engine string —
the 117 RTT set has `RTT_DEFAULT` + `RTT_NORMALS`, so the velocity target is a variant of the default
target selected in code, not a separately named engine RTT. The shader-side name is PROVEN; how the
engine maps it is UNKNOWN.

**No direct code reference was found to any of these addresses**: `pe_xrefs.py` scanned every
executable section (`.text`, `.text1`) for RIP-relative `lea`/`mov` and absolute `mov r64, imm64`, and a
separate scan of the whole file for 8-byte little-endian pointers to those VAs found none. The strings
sit in `.xtext` (data), so the engine most plausibly reaches them by a computed offset into a string blob
or a relocation-obfuscated table — the same base+index pattern the RTT names showed in Anno 1800. Which
function loads the effects and which registers the RTTs stays **UNKNOWN**.

What that means for claims: the *shipped shaders* are PROVEN to exist and their contracts are PROVEN;
the *engine wiring* (loader, dispatch sizes, constant writers) is not yet traced.

## 4. UNKNOWN (tried)

- effect loader functions and the ocean patch grid constants;
- `.fxo` variant defines (`FFT_MAX_MAP_SIZE`, thread groups, velocity define) — needs the cache variant;
- `cbOceanRenderingPerCall` writers (`cMtxOceanLocal`, `cMtxOceanWorld`, `cLocalEye`) and the ocean grid
  size; the 117 `RenderQualityOptions`/`CEngineSettings` analogue is the next anchor;
- whether the ocean simulation runs per frame or on demand (`csOceanWaveHeightsWriteReadback` suggests a
  debug/readback path).

## 5. Viewer status

- 117 sea surface: **MISSING** (no deferred G-buffer/velocity/wetness passes; the 1800 forward ocean is
  suppressed on 117 data with `NF-OCEAN-117`).
- 117 ocean simulation: **MISSING** (the 1800 FFT chain is not applied to 117 — correct, it is a
  different schedule and different effect).
- The viewer's `NF-OCEAN-117` message now needs the §0 correction: the sea is **`water_ocean.fx`**, the
  simulation is `ocean_simulation.fx`.

## 6. Next steps

1. Extract the 117 `ocean_simulation.fx` `.fxo` variant (source MD5 → `data/shaders/cache/`), read its
   defines with `FxoProbe` → `FFT_MAX_MAP_SIZE`, thread groups, whether radix-2 or radix-8 is compiled
   for the shipped map size.
2. Same for `water_ocean.fx` (117): which techniques compile, whether `ENABLE_VERTEX_SHADER_VELOCITIES`
   is on, and the vertex input layout.
3. Trace the effect loader: extend the scanner to follow a `lea blob_base` + immediate offset sequence,
   or search BN data variables in `.xtext` that reference the three strings.
4. Decode the `RTT_DEFAULT_WITH_VELOCITY` / `RTT_REFLECTION_MASK` / `RTT_WETNESS_MASK` registration and
   formats (the deferred G-buffer layout) — that is the prerequisite for ever drawing the 117 sea.
