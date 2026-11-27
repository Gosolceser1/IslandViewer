# Water in the ambient documents — census of all 116 shipped files

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-24 23:50 CST

Scope: every document under `data/config/engine/ambientsettings/` in the Anno 1800 install
(116 files, 465,766 B), extracted with the project's own archive reader. This is the population a
water reader must handle — not a sample. Tool: `tools/annore/ambient_water_census.py`.

## 1. Shape of the data

- Anno 1800 ambient documents are **PseudoXML**: every close tag is `</>`, with no name. A reader
  that expects `</Name>` matches nothing (it did match nothing on the first pass of this census,
  which is how the shape was noticed).
- **89 local documents**, and **every one of them carries a `<Water>` block**.
- **27 global documents**, and **none of them carries `<Water>`** — the water model belongs to the
  local/area ambient, not to the global preset a local document points at with `<GlobalName>`.

So `<Water>` is 100% present exactly where the loader looks for it: the island's
`GlobalAmbientName` → `ambientsettings/local/<name>.xml`.

## 2. The fields — 11 common, all already read

Counts and value ranges over the 89 documents that have the block:

| field | docs | range | read by `AmbientWater` |
|---|---|---|---|
| `ViewDepth` | 89 | 5.3 .. 48 (median 12.7) | yes |
| `LightDepth` | 89 | 0.1 .. 23.8 (median 10) | yes |
| `WaterColorDeep` | 88 | x 0..0.2856, y 0..0.4 | yes |
| `WaterColorShallow` | 88 | x 0..0.9333, y 0..0.9804 | yes |
| `WaveSize` | 88 | 370 .. 1500 (median 850) | yes |
| `WaveAmplitude` | 88 | 0.25 .. 1.3 (median 0.5) | yes |
| `WaveChoppiness` | 88 | 0.49 .. 1.6 (median 1.4) | yes |
| `WindDamping` | 88 | 0.28 .. 0.63 (median 0.3) | yes |
| `Absorption` | 88 | 1 .. 12 (median 3.5) | yes |
| `WaveSeed` | 88 | 13 .. 15 (median 13) | yes |
| `CausticsIntensity` | 73 | 0.1 .. 2.9 (median 0.5) | yes |

Two consequences a loader must keep:

- **`CausticsIntensity` is missing from 16 of the 89 documents.** That is the documented
  `RO-WATER water.caustics` path: absent → null → `RenderOmission`, never a default.
- The remaining ranges are the shipped spread, not clamps. `ViewDepth` 5.3..48 is why a borrowed
  value from another region is a wrong frame (Anno 117 Celtic 4.6 vs Latium 9 is the same point in
  that game).

## 3. One document carries an older water model

`local/screenshot_earth_bob.xml` has a 30-field `<Water>` block: the 11 above **plus 19 fields that
no other document has** and that `AmbientWater` does not read:

```
Version  WaterColor  ViewDepthExponent  CausticColor
WaveAmplitudes0..2  WaveChoppiness0..2  WaveFrequencies0..2  WaveVelocities0..2
FoamCreationStrength  FoamCreationThreshold  FoamStreaking
```

That is a different (older, explicit-wave-list + foam) water vocabulary in a screenshot preset.
INFERRED, not proven: no island names it, so no session reads it. If one ever does, the loader will
read its 11 common fields and ignore the other 19 **silently** — so the reader should report when a
document's `<Water>` carries fields it does not consume (a `NOT FOUND`/`RenderOmission` line, not a
crash), which is the same rule the rest of the loader follows.

## 4. What this does and does not settle

- **Does**: the set of water values a 1800 session can carry, their presence per document, and their
  shipped ranges. A reader that parses the 11 fields covers 89/89 local documents.
- **Does not**: Anno 117's water vocabulary (region documents under
  `data/base/config/engine/ambientsettings/amb_*` with `<ShallowWaterDepth>`, `<ScatterColor>`,
  coastal/offshore wave sets — those names are already in `AmbientWater` because that game uses
  them, but this census is 1800 only). Nor the engine constants the preset does not carry — those
  are read from the exe by `tools/annore/engine_constants.py` (`ENGINE-CONSTANTS.md`).

## 5. Reproduction

```powershell
# extract the population (any archive dump works; this repo's file-based .NET app)
dotnet run tools\annore\dump.cs -- "<game>" "data/config/engine/ambientsettings/" "$env:TEMP\phx\ambient"

python tools\annore\ambient_water_census.py "$env:TEMP\phx\ambient"        # table + parsed/not-parsed
python tools\annore\ambient_water_census.py "$env:TEMP\phx\ambient" --fields
```
