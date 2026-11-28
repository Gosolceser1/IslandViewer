# Ambient census — every region, both games (2026-11-27)

Every shipped ambient document, flattened to one row per leaf value, plus the field inventory each game
uses. The documents are a pseudo-XML dialect (`<Name>value</>` — the close tag carries no name), so the
census walks tags directly; a real XML parser rejects every file.

| | Anno 1800 | Anno 117 |
|---|---|---|
| documents | **116** (89 `local/`, 27 `global/`) | **101** (`data/base/config/engine/ambientsettings/`) |
| leaf rows | **18,551** | **12,701** |
| distinct field paths | **282** | **222** |
| census | `data/AMBIENT-CENSUS-1800-2026-11-27.tsv` | `../../anno117/readers/data/AMBIENT-CENSUS-117-2026-11-27.tsv` |
| field inventory | `data/AMBIENT-PATHS-1800-2026-11-27.tsv` | `../../anno117/readers/data/AMBIENT-PATHS-117-2026-11-27.tsv` |

The global documents carry the colour/light graphs (`ZenithColorGraph`, `HorizonColorGraph`,
`SunColorGraph`, each with `size` and curve nodes `c/*`, `i/t`), the local documents carry the per-region
`<Water>` block and the direct light fields.

## Water block: the two games are not the same shape

Anno 1800 (`AmbientArea/Info/Water/…`, 88 documents carry it):

| field | example (`colony_02`) | note |
|---|---|---|
| `WaveSize` | 850 | metres |
| `WaveAmplitude` | 0.5 | |
| `WaveChoppiness` | 1.4 | |
| `WindDamping` | 0.3 | |
| `WaveSeed` | 13 | |
| `ViewDepth` | 17.1 | |
| `LightDepth` | 13.1 | |
| `Absorption` | 6.5 | |
| `CausticsIntensity` | 0.5 | |
| `WaterColorDeep` | 0.032988, 0.164941, 0.200678 | r/g/b as `x/y/z` |
| `WaterColorShallow` | 0.629012, 0.912251, 0.901215 | |

Anno 117 (`amb_celtic_01`) replaces the wave scalars with **spectral** wave parameters and adds the
scatter/absorption pair:

| field | value | field | value |
|---|---|---|---|
| `CoastalWaveFetch` | 16000 | `OffshoreWaveFetch` | 80000 |
| `CoastalWaveWindSpeed` | 2 | `OffshoreWaveWindSpeed` | 13 |
| `CoastalWaveChoppiness` | 1 | `OffshoreWaveChoppiness` | 1.503 |
| `CoastalWaveDirectionality` | 0.819 | `OffshoreWaveDirectionality` | 0.81 |
| `CoastalWaveOceanDepth` | 100 | `OffshoreWaveOceanDepth` | 100 |
| `OffshoreDistance` | 1 | `OffshoreTransitionDist` | 80 |
| `ScatterColor` | 0.45, 0.59, 0.63 | `ScatterStrength` | 0.15 |
| `AbsorptionShallow` | 0.3 | `AbsorptionSmoothness` | 2.8 |
| `ShallowWaterDepth` | 0.999 | `ViewDepth` | 4.6 |
| `WaveScatterScale0/1` | 0.1 / 0.1 | `WaveSeed` | 51 |

`ViewDepth` 17.1 (1800 colony) against 4.6 (117 Celtic) is the concrete reason a 1800 value can never
stand in for a 117 one, and `ShallowWaterDepth` 0.999 / `AbsorptionSmoothness` 2.8 exist only in 117.

## What the viewer reads

`IslandEditor.Sequence/AmbientWater.cs` consumes **38** names; every one of them is present in this
census, and each game's documents fill the subset that game defines:

```
1800 + 117: WaveSeed, CausticsIntensity, WaterColorDeep, WaterColorShallow, ViewDepth
1800 only : WaveSize, WaveAmplitude, WaveChoppiness, WindDamping, LightDepth, Absorption
117 only  : CoastalWave{Fetch,WindSpeed,Choppiness,Directionality,OceanDepth},
            OffshoreWave{...}, OffshoreDistance, OffshoreTransitionDist,
            ScatterColor, ScatterStrength, AbsorptionShallow, AbsorptionSmoothness,
            ShallowWaterDepth, WaveScatterScale0/1
```

## Per-region water values (1800, local documents)

| document | ViewDepth | WaveSize | WaveAmplitude | WaterColorDeep (r,g,b) |
|---|---|---|---|---|
| `colony_02` / `_movie` / `_scenario02` | 17.1 | 850 | 0.5 | 0.032988, 0.164941, 0.200678 |
| `colony_02_new_sb_horizon_bright` | 22.7 | 850 | 0.5 | 0.050980, 0.258824, 0.274510 |
| `colony02_day_night` / `…1` | 12.0 | 800 | 0.25 | 0.054902, 0.160784, 0.270588 |
| `3rd_party_jailer` | 32.0 | 640 | 0.25 | 0.086275, 0.156863, 0.172549 |
| `a_seb_test` | 11.1 | 790 | 0.5 | 0.090196, 0.305882, 0.341177 |
| `a_test_01` | 22.7 | 380 | 0.63 | 0.015686, 0.027451, 0.066667 |
| `bob_sreenshots_back` / `_front` | 12.7 | 900 | 0.35 | 0.020000, 0.050000, 0.080000 |

The full table is the census TSV; these rows are the ones with a resolvable `AmbientArea/Info/Water`
block (88 of 116 documents — the 27 global documents hold graphs, not water).

## Not read by anything yet

The census exposes fields no viewer code consumes: the graph curves (`ZenithColorGraph`,
`HorizonColorGraph`, `SunColorGraph` with `c/*` nodes — the 1800 day/night colour model),
`WeatherFogColor`/`WeatherFogDensity` (36 documents), `SkyBoxPath`/`SkyBoxPathNight` (82/81),
`SkyBoxMode` (7), `SunSupportLightColor`/`SunSupportLightDirection` (7), `CloudParams`,
`CloudShadowParams`, `InvertCloudShadows`, `BloomBias`, `BloomBrightness`, `Exposure`, `SunAO`,
`HorizonColorVariance`, `ZenithColorVariance`. Each is a candidate for the lighting work, and each is
`NOT FOUND` in the viewer today rather than substituted.
