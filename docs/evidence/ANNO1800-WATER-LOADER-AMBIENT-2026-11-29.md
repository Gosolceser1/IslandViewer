# Anno 1800 — the loader reaches the ambient `<Water>` document (2026-11-29)

Game: **Anno 1800** only. Change: `src/IslandEditor.Sequence/GameLoader.cs` and
`src/IslandEditor.Sequence/IslandSceneLoader.cs` (+ `IslandAmbient.cs`). Build: Release,
0 warnings / 0 errors. Related: `docs/anno1800/ANNO1800-13-WATER.md` §E4.6, gap ledger row
"loader does not reach the ambient document".

## What was wrong

`GameLoader` follows a reference only when the value is a `data/...` path (`LooksLikeDataPath`).
`GameSessionManager/SessionSettings/GlobalAmbientName` holds a **name** (`Moderate_01`), so the loader
never resolved it and the ambient document that carries the session's `<Water>` block was absent from
the loaded graph:

```
SequenceCore --load "<game>" %TEMP%\pyr-load <island>.a7m
  loaded 168 file(s), 0 error(s)
  references ... (no AmbientName rule)
loaded.tsv / references.tsv: 0 rows under data/config/engine/ambientsettings/
```

The reader (`AmbientWater.Read` → `GamePathTable.AmbientLocalFile`) already resolved it 301/301; the
loader and reader therefore disagreed about what the island's data includes.

## The fix

- `ReferenceRule.AmbientName`: `GlobalAmbientName` → `GamePathTable.GamePath(AmbientLocalFile(name))`.
- `ReferenceRule.AmbientGlobal`: `<GlobalName>` inside an `ambientsettings` document →
  `GamePathTable.AmbientGlobalFile(name)` (1800 has a global folder; the 117 path table has none, so
  the field is not a load there).
- `IslandSceneLoader.ReadAmbient` parses the resolved document with `AmbientWater.Parse` and stores it
  in `IslandAmbient.Water`, so the loaded scene carries the `<Water>` values, not only the path.

## Verification

One island (`campaign_moderate_pyrphorians01`):

```
loaded 179 file(s); 0 document(s) with an error
references AmbientName 1, AmbientGlobal 1
loaded.tsv: data/config/engine/ambientsettings/local/moderate_01.xml
            data/config/engine/ambientsettings/global/moderate_global_03.xml
```

All islands (`SequenceCore --load "<game>" %TEMP%\water-load-all --islands --per-seed --workers 8`):

```
loaded 149,503 file(s) in 00:01:26; 0 document(s) with an error
references AmbientName   301
references AmbientGlobal  301
unresolved: 25 distinct names; the new one is
data/graphics/effects/vignette/vignette_heat wave.psd  x301  (ambient TempVignettePath)
```

The vignette name is genuinely unshipped: a UTF-16 scan of `maindata\file.db` finds no
`vignette_heat` and no `effects/vignette` path, and `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`
records the vignette pass as unimplemented. It is reported, not substituted, and it is not a water
field.

Reader side, unchanged and re-measured with the same build
(`SequenceCore --water-audit "<game>" %TEMP%\water-audit-all.csv`):

```
islands 301  read 301  failed 0
ambient  named 301/301  document found 301/301  deep 301  shallow 301  ViewDepth 301
WaterInfos 301/301, WaterFlow 301/301, World Water 301/301, RiverGrid 301/301
```

Viewer smoke check after the change (`IslandViewer --game 1800 campaign_moderate_pyrphorians01
--dump-props`): exit 0, 47 models / 1,280 instances, 0 unresolved placements; the new parse is
transparent to the render path.

## Two diagnostic corrections in the same pass

- `Dx12Viewer.WaterInspect.DescribeOcean` printed `cbWater.cWaterInfoCoord = 0, 0` because the
  inspector passed `Vector2.Zero` to `WriteShippedWaterBlocks` while every real caller passes
  `1/span` of the island footprint (`Dx12Viewer.ShippedTerrainDraw.cs:321-325`). It now prints the
  caller's value: `0.0052, 0.0052` = 1/192 for `campaign_moderate_pyrphorians01`.
- The FFT fallback's bind-time reason said "ocean FFT maps not produced", which stayed in the run log
  after the shipped chain had replaced the fallback at t170..t172. The reason now says it is the
  neutral until the chain is created and is replaced on success, so the line no longer reads as a
  failure when the slots show the real `water.fft` maps.
- The FFT block now prints the authored `<Water>` values beside the engine's derived cbuffer values
  (`<WaveAmplitude> 0.25` beside `cWaveAmplitude 2.5E-09`, `<WaveSeed> 13` beside `cWaveSeed 130`,
  `<WaveSize> 800`, `<WaveChoppiness> 1.6`, `<WindDamping> 0.5`), so a scaled number cannot read as a
  reader error. Verified in a headless pick: `--pick 320,180` on the same camera writes
  `<WaveAmplitude>: 0.25`, `<WaveSeed>: 13`, `cWaterInfoCoord: 0.0052, 0.0052`.
- The ambient colour rows are now shown both ways: `Color (deep): 0.0017, 0.0179, 0.0564` (the engine's
  linear `pow(sRGB, 2.2)` value the pass uploads) beside `<WaterColorDeep>: 0.0549, 0.1608, 0.2706`
  (the document triple), and `Shallow: 0, 0.5627, 0.6462` beside `<WaterColorShallow>: 0, 0.77, 0.82`.
  Verified in the same headless pick.
- The water pass consumes the loader's record: `WaterSettings.Load(..., islandScene.Ambient.Water)` uses
  the parsed `IslandAmbient.Water` and only falls back to reading `gamedata.data` itself when the caller
  has no scene record. Gamedata and the ambient document are therefore parsed once per load, and the
  values that drive the pass are the ones the loader produced. Verified on the same island and on one
  island of every world size (64/128/192/256/320/384/768): 7/7 headless frames exit 0, each log prints
  its ambient `water deep ... ViewDepth ... from <ambient>` line.
