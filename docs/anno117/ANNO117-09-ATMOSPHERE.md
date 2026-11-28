# Anno 117 — physical atmosphere, sky and aerial perspective

Game: 117        Topic: atmosphere
Status: current
Status note: implemented for the sun+sky path and for the aerial perspective of every surface.
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -
Moon, star light, the distant-scatter boost, the minimum-sky clamp, the sun disc and the sky's SH
convolution remain unimplemented and are printed by `PhysicalAtmosphere.Report()` on every run.

Code:

| layer | file |
|---|---|
| model, document mapping, LUTs (CPU), report | `src\IslandEditor.Viewer\Environment\PhysicalAtmosphere.cs`, `.Document.cs` |
| GPU port (both halves) | `src\IslandEditor.Viewer\Shaders\PhysicalAtmosphere.hlsl` |
| DXC compile (+ the multisampled depth variant) | `src\IslandEditor.Viewer\Passes\PhysicalAtmosphereShader.cs` |
| sky pass | `src\IslandEditor.Viewer\Passes\PhysicalSkyPass.cs` |
| aerial perspective | `src\IslandEditor.Viewer\Passes\AerialPerspectivePass.cs` |
| LUT upload | `src\IslandEditor.Viewer\Passes\LutUpload.cs` |

Wiring: `Dx12Viewer.PostEffects.CreateSky` → `CreatePhysicalSky` (117 branch, chosen by the document
carrying `<PhysicalAtmosphere>`, never by the profile); `Dx12Viewer.Frame.RecordFrame` draws the sky
after the opaque phase (engine sub-pass "Sky (after opaque)") and the aerial perspective after the
MSAA resolve, before eye adaptation; `Dx12Viewer.Reflection.RecordReflectionPass` also draws the sky
into `RT_REFLECTION_MAP_COLOR` so the sea reflects the sky instead of 1800's neutral scattering.

## 1. The model

`include/functions_atmosphere.fxh:127-189` `SampleAtmosphere` — Rayleigh, Mie and ozone single
scattering, with the sun's transmittance from the transmittance LUT and the multi-scatter term from
the multi-scatter LUT. Two consumers:

| consumer | shipped code | port |
|---|---|---|
| sky | `fx/sky.fx:853-927` `csComputeSky` | `PhysicalSkyPS` |
| every surface | `fx/environment.fx:3180-3194` `ComputeAtmosphereEnd` | `AerialPerspectivePS` |

`csComputeSky` integrates from `r = cAtmosphereRadiusBottom + GROUND_HEIGHT` (ground, `:791`) along
the view direction; `ComputeAtmosphereEnd` integrates from `r0 = cAtmosphereRadiusBottom + ro.y` to
the pixel's depth. Both use `IntegrateStep` (`functions_volumetric.fxh:75-105`) with
`BETTER_SCATTER_INTEGRATION`.

The sun's light is `cAtmosphereSunIrradiance * LookupTransmittanceToSun(rd, muSd)`
(`functions_atmosphere.fxh:153-157`); the phases are
`3(1+ν²)/16π` (Rayleigh, `:67`) and `ComputeHGPhase(cAtmosphereMieG, ν)` (`:116-121`).

## 2. Document → constant mapping (proven)

`<PhysicalAtmosphere>` is read by the per-element (de)serializer **`0x1422f1ab0`** (728 B): each
element's name is a `LEA` of a shipped string and each target a `LEA [RBX+0xNN]`, so the block's
layout is read off the instructions.

| element | target | element | target |
|---|---|---|---|
| `SunIrradiance` | `+0x08` | `RayleighScaleHeight` | `+0x44` |
| `SunStrength` | `+0x14` | `RayleighStrength` | `+0x48` |
| `GroundAlbedo` | `+0x18` | `OzoneStrength` | `+0x58` |
| `MieScaleHeight` | `+0x2c` | `Scale` | `+0x64` |
| `MieG` | `+0x30` | `NearFadeDist` | `+0x68` |
| `MieStrength` | `+0x34` | `CustomScattering` | `+0x6c` |
| `RayleighScattering` | `+0x38` | `CustomHeight` | `+0x78` |
| | | `CustomAbsorption` | `+0x7c` |
| | | `CustomWidth` | `+0x88` |
| | | `CustomStrength` | `+0x8c` |

The block's constructor **`0x1422f19d0`** stores the defaults for the slots no element writes:
`RadiusBottom` 6,360,000 m (`+0x00`), `RadiusTop` 6,420,000 m (`+0x04`), ozone absorption
(0.65, 1.88, 0.085) (`+0x4c..+0x54`; the standard ozone cross-sections × 1e3, and the three floats
immediately before `<OzoneStrength>`, mirroring `cbAtmosphere`'s declaration), ozone peak 15,000 m /
width 25,000 m (`+0x5c/+0x60`; 15,000 = 0.25 × (RadiusTop − RadiusBottom), exactly the shader's
comment at `functions_atmosphere.fxh:84`), and Mie scattering/absorption 4.0/0.4 (`+0x24/+0x28`,
ratio 0.1).

The mapping of the block onto `cbAtmosphere` (`constants_atmosphere.fxh:30-68`) is **positional and
INFERRED**: the engine's CPU fill of that shared cbuffer was not traced. Each side is shipped
(the document field, or the exe's constructor default), so no value is invented.

INFERRED: `cAtmosphereSunIrradiance = <SunIrradiance> × <SunStrength>`. The block carries both and
the shader has one member; the shader multiplies it by the scattering and never by a strength of its
own, so the product is the only reading that consumes both.

NOT APPLIED: `<Scale>` and `<NearFadeDist>`. Both are read (`+0x64/+0x68`) but no consumer was
traced; the block already carries the two radii, so they are distance knobs of the environment pass
(`fx/environment.fx:3083-3122` `cScatterFadeScatterDist`/`cScatterFadeScatterBlendDist`, and the
distant-scatter band at `:3112-3119`) whose fill is not recovered. Changing them changes no pixel,
and the report says so.

## 3. Precomputation (computed, not loaded)

The engine creates the transmittance and multi-scatter LUTs at run time (`fx/sky.fx:556-606`,
`:647-776`); no shipped file carries a texel. The viewer computes both on the CPU from the same
document with the same algorithms and uploads them as `R32G32B32A32_FLOAT` textures:

* transmittance 256×64 (256 optical-depth steps per texel);
* multi-scatter 32×32 (64 Hammersley directions × 8-32 ray steps, geometric series `l2/(1-fms)`).

Both sizes are **viewer choices** — no shipped file states the engine's. `MultiscatUVFromRMuS`
(`functions_atmosphere.fxh:264-272`) normalises by the transmittance LUT's dimensions even though it
addresses the multi-scatter LUT; this port normalises each LUT by its own size and prints the
deviation.

## 4. Light scale

`<LightColor>`/π stays the sun's `cLgtDiffuse` (see `Environment/AmbientSettings.cs`
`SunDiffuseShare`). The shipped path instead derives that light from the atmosphere —
`sky.fx:810-824` `cLightBuffer[0].LgtDiffuse = 1/π · transmittance · cAtmosphereSunIrradiance ·
sunStrength` — which for `amb_celtic_01` is (4.259, 3.893, 3.469) against the document's
(1.336, 1.145, 1.018). The model's transmittance is used inside the sky and the aerial perspective,
where it belongs physically; switching the surface light would change every island's exposure, and
the exe's transfer of the field into `cLightBuffer[0]` was not read, so the measured mapping wins
and the difference is printed.

## 5. What is left out (and printed)

* `cAtmosphereMoonStrength`/`cAtmosphereMoonScatterFactor` and the `ASF_MOON` path
  (`functions_atmosphere.fxh:108-122`, `159-178`): the viewer has no moon light; `cDayNight.w` is
  0, which is the factor that would gate the term.
* `ATMOSPHERE_STAR_LIGHT` / the night sky box.
* `cAtmosphereDistantScatter*` (`fx/environment.fx:3112-3119`).
* `cMinimumSkyLight` (`cbSkyGen`, `fx/sky.fx:47`) — a sky-generation parameter in no shipped
  document, so the minimum-brightness clamp (`:916-923`) is skipped.
* The sun disc (`AddSunDiskLight`, `fx/environment.fx:3198-3223`) and the sky's SH convolution
  (`ConvolveSkyIrradiance`, `fx/sky.fx:944-1156`), so `AmbientRadianceSH` still has no producer.
* `<AmbientLightFactorOcean>` (117 water ambient) — no consumer in this build's water shader.

## 6. Measured (2026-11-14)

`celtic_island_medium_01`, `amb_celtic_01.xml`, 640×360 and 1280×720, `--scene-time 100`:

| | 640×360 | 1280×720 |
|---|---|---|
| frame mean (whole) | (77.7, 79.4, 78.0), luma 78.9 | (77.7, 79.5, 78.0), luma 79.0 |
| top band mean (sky/sea above the island) | (79.6, 86.4, 91.6) | (79.6, 86.4, 91.6) |
| island pixels, luma | 74.8 → 77.5 (same snapshot, edits reverted/not) | 74.83 → 77.47, mean abs delta 2.64 |
| non-clear | 100 % (was 87 %) | 100 % (was 54 %) |
| MD5 (repo `bin\Debug` build, 15:46) | `106206E0CF6871220484B855B8D6482B` | `8FDC4569462262F438164192B44DD79F` |
| MD5 (my edits only, same snapshot) | | new `5E03AE52FAF0BF7A2CE0AB630DBB29E9`, reverted `53F3EB2FAB3DA2FC251AB8DA1D0ADE41` |

`<LightColor>` is (4.197, 3.597, 3.198) and the model's horizon in-scatter is (1.10, 1.37, 1.74)
linear — a blue-white horizon well below the sun's radiance, which is the expected ratio for single
scattering.

The island's own pixels move by +3.6 % (mean abs delta 2.64 of 255) and that is the aerial
perspective: `PhysicalAtmosphere.Aerial` prints transmittance 0.986/0.983/0.978 and in-scatter
0.015/0.022/0.038 over 300 m, i.e. the air between the eye and the far side of the island, which is
what the model implies at this scale. Nothing else in the island's shading changed.

The visible background of the default framing (`--pitch 0.875`, i.e. 34-66° down) is the **sea**, not
the sky: the ocean is unbounded and covers the whole frame, and before this work it shaded to black
because the water's stand-in for the sky cube is 1800's scattering function with a neutral
`cbScattering`. With the sky in `RT_REFLECTION_MAP_COLOR` and the aerial-perspective pass over the
result, that region is now the sky's own radiance. At `--pitch 0.45` the sky itself is visible and
fills the frame above the horizon ((97.7, 122.2, 159.4) in the top band, MD5
`9A327E3B3CD63A73E624C21DBCE5841D`).

Two more islands, 640×360: `celtic_island_3rdparty_trader_01` (81.0 mean luma, `F6306A6773B614B0B2B03F00D1345863`),
`celtic_island_deco_08` (78.4, `7D75432DEC6DB21DA09B8459B2C08273`),
`celtic_island_large_01` (79.9, `B1178D2C9CBCF17982401BBDDB6D887F`).
`celtic_island_campaign_deco_01` names `pbr_wetlands_rain_light_cold_02.xml`, which this build does
not resolve (its own loader reports the same for the water plane), so that island has no sky, no sea
and no document — unchanged by this work and reported as a document-resolution gap.

1800 neutrality, `campaign_moderate_player01_01` 1280×720 `--scene-time 100 --no-props`, both builds
`--no-incremental` from one snapshot (`%TEMP%\opencode\neutral-{new,rev}`): MD5
`6FC06C5BD0809ADE3919E683C7BED9B2` both ways.

Diagnostic A/B arms (not rendering options, each prints what it replaced):
`ISLAND_117_SUN_STRENGTH`, `ISLAND_117_MIE_STRENGTH`. `15 → 30` moves the frame mean 78.9 → 96.0
(MD5 `2A83D242F302EBF597F0C76D547E04A0`); `MieStrength 1e-5 → 1e-3` drives the sun's transmittance to
~0 and the frame mean to 59.5 (MD5 `F6795FD4CC0F03EE21D4C3575F4D8939`), which also shows the aerial
perspective reaching the terrain (island luma 80.5 → 59.4).

