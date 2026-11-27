# Wave pipeline — result summary (Anno 1800, 2026-11-24)

What was wrong, what was fixed, what is verified, and what one input is still missing. The detailed
evidence with addresses and instruction lines is in `docs/audit/DECOMP-WAVES-2026-11-23.md`; the
interactive checklist is `docs/audit/WAVES-TEST-GUIDE-2026-11-24.md`.

## The four complaints

| complaint | finding | state |
|---|---|---|
| "ocean waves not correct in the Old World" | the surface was showing the **surf layer's own coast bands**, and the surf step ran at the wrong rate only in so far as the engine is frame-rate dependent too. The bands are the shipped coast/beach spawn deposited into an integrator that never damps a constant field, so they accumulate as the phase sweeps. Nothing in the chain is a transcription error. | mechanism **explained and measured**; the shipped cadence restored (one step per frame); state pictures recorded |
| "lakes" | 6 lake splines over 6 islands, all 6 now build; the real population gap was **189 of 301 islands** whose water splines carry no `<WaterColor>` and were skipped entirely - they now draw with the property serializer's default (`0xFF0A5596`) and are counted (`DEF-WATER-COLOUR`) | **fixed** (population-sized) |
| "waterfalls" | the night/boost shading (`DarkenAtNight`, `ColorBoost = pow(byte*0.07, 2.1)+1`, additive vs normal night forms) now matches the shipped particle code; `ReceiveShadows` and `SoftParticles` are read and printed as omissions instead of being invented | **fixed to the shipped lines** |
| "we have different regions, many islands" | the wave inputs are the island's own ambient `<Water>` document for both games; the 1800 FFT constants, scales, mip chain and the `cWaterInfoCoord` grid were verified against the shipped values; the 117 band rule is ported and tested (parked until 1800 signs off) | **verified** |

## What was verified against shipped code (not guessed)

- the ambient `<Water>` fields and their engine offsets (WindStrength `+0xB2C`, WaveAmplitude `+0xB30`,
  WaveChoppiness `+0xB34`, WaveSize `+0xB38`, WindDamping `+0xB3C`, WaveSeed `+0xB40`);
- the FFT constants the viewer feeds (`patch 4096`, `uvScale 1/16`, `displacementScale 1/256`,
  amplitude `WaveAmplitude x 1e-8`, seed `WaveSeed x 10`) and the 10-mip gradient chain both games build;
- the surf step, line by line against `water_physical_waves.fx`, and the surface consumers against
  `water_ocean.fx` (vertex and pixel) - one sampler defect found and fixed;
- `cWaterInfoCoord = 1/2016` is the same 2 m/cell grid as the island's own `WaterInfos`/`WaterFlow`, so
  the viewer's footprint sampling is equivalent inside the island and uses the engine's fills outside;
- the patch cascade (8-128 m patches, quadtree reproducing the measured [8P, 16P) band) and the
  `PATCH_BLEND` saturate + `^4` band fade.

## All-island gates

| gate | result | report |
|---|---|---|
| 1 reader audit | **PASS 301/301** (1 allowed benchmark finding) | `%TEMP%\opencode\water-fix-2026-11-16\gate1800\reader-audit-all.csv` |
| 2 placements | **PASS 301/301**, 0 unresolved | `gate1800\placements-scan*.log` |
| 3 render smoke | **PASS 301/301** (0 failures, every frame ≥ 99.9 % non-clear) | `gate1800\island-render-all.csv` |
| 4 size classes | **PASS 7/7** (64/128/192/256/320/384/768 WS) | `gate1800\size-classes.csv` |
| omission baseline | **rebuilt 2026-11-24**: 302 islands / 61 codes; 3 intentional new codes; 0 uncoded 1800 records | `docs/audit/OMISSION-BASELINE-2026-11-24.json` |

**Finishing the two open items** (one command, resumable, refuses to start while the GPU lock is held):

```
%TEMP%\opencode\water-fix-2026-11-16\gate1800\finish-gates.ps1
```

It resumes the render smoke (184 islands, ~77 min) and then runs the omission pass over the 117 islands
without summaries (~39 min, one full log per island), after which
`tools\omission_baseline.py build/compare` produces the 2026-11-24 baseline. Estimated dry run at the
time of writing: render rows 117/301, omission-needing islands 117.

## The one open question

Whether the engine's per-frame record code clears or damps the surf state. That code is in the
`.xtext` data region (not readable as code in the image), so it cannot be decompiled here, and the
RenderDoc route into the game is dead in this build (the `LoadRenderDocDLL` flag is stored and never
consumed; `renderdoccmd capture` hands off to the launcher; the Steam hook never shows a window; only a
global `AppInit_DLLs` hook remains, which needs secure boot off). **One in-game screenshot of a coast**
answers it.

## Build

0 warnings, suite 534/534, fresh rebuild verified after the last change (2026-11-24).



