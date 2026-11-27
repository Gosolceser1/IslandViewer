# Wave work — what to look at in this build (2026-11-24)

This is the interactive checklist for the build launched at `moderate_s_05` (dist 187, target
64,−1,64). Anno 117 work is parked until Anno 1800 is signed off; everything below is 1800.

## What changed in this build

| area | change | evidence |
|---|---|---|
| surf step cadence | **one step per rendered frame**, which is what the engine does (capture: `MT_WATER (Physical Waves Simulation)` = 1 dispatch / 1 event per frame). A 16 Hz throttle round is reverted and stays only as `ISLAND_WATER_SURF_THROTTLE=1`. | ledger §27, §34 |
| surf window | 2048² over 256 m, centre 128 m ahead of the eye, origin on the shipped 0.125 m texel grid (measured fit from captured origins) | ledger §1.1 |
| surf inputs | water-info/flow grids sample with the island's own footprint and the engine's fills for cells the island did not populate; FFT displacement scale, uv scale, patch length all verified against the shipped constants | §13, §23, §28 |
| FFT consumers | small-wave gradient now sampled with the shipped `cLinearWrapSampler` (was anisotropic); detail normals, perlin blend, wave-height scale, turbulence all verified line by line | §28 |
| rivers and lakes | a 1800 water spline with no `<WaterColor>` now draws with the property serializer's default (`0xFF0A5596`) instead of being skipped — **189 of 301 islands** ship colourless splines, so their rivers/lakes were missing before | §33 |
| waterfalls | `DarkenAtNight`, `ColorBoost` (`pow(byte·0.07, 2.1)+1`) and the additive/normal night forms; `ReceiveShadows` and `SoftParticles` are read and printed as omissions (no shadow map, no soft-particle depth path) | §39 |
| screenshots | a warm-up advances the scene clock 1/60 s per frame and converges the last 12 frames; **`--warmup 40` is only ~0.7 s of sea**, use `--warmup 300` for a developed surf | §24, §27, §37 |

## Islands worth opening

| what | island |
|---|---|
| the original Old World complaint (coast + surf) | `moderate_s_05` |
| lakes (6 declared over 6 islands, all 6 build) | `moderate_s_05`, `moderate_s_11`, `moderate_l_14` |
| rivers | any `*_river_01` island, e.g. `moderate_l_12_river_01` |
| waterfalls (night ramp is invisible on campaign islands: the preset fixes day time 13.5) | `campaign_colony01_la_isla_01` |
| big 768 WS island (camera reach, patch cascade) | `moderate_c_01` |

## A/B switches (set before launch)

| variable | effect |
|---|---|
| `ISLAND_NO_WATER_SURF=1` | no physical-waves step: isolates the surf layer |
| `ISLAND_NO_WATER_FFT=1` | no FFT chain: isolates the FFT waves |
| `ISLAND_WATER_NO_GRADIENTS=1` | flat gradient maps: isolates the normals |
| `ISLAND_WATER_SURF_READBACK=1` | prints the surf state's min/max/bbox after the frame |
| `ISLAND_WATER_SURF_DUMP=<path.pgm>` | writes the surf height field as a picture (16-bit PGM) |
| `ISLAND_WATER_SURF_NO_CONTACT=1` / `_NO_COAST=1` / `_NO_SPAWN=1` | drops the object-contact spawn / the coast-beach spawn / both |
| `ISLAND_WATER_SURF_THROTTLE=1` | steps at most 16×/s (the falsified round-16 arm, kept for comparison) |
| `ISLAND_WATER_GRID_STATS=1` | prints the WaterInfos/WaterFlow per-channel distributions |

## Known state, stated plainly

- The surf state's bands are **the shipped equations' own behaviour**: the coast/beach spawn deposits
  height that the integrator never damps, so bands accumulate as the phase sweeps. The state picture is
  in `docs/audit/water-2026-11-23/surf-state-over-time-moderate_s_05.png`.
- The one thing that cannot be settled from the installation is whether the engine's record code
  (which sits in an obfuscated region) clears or damps that state. A single in-game screenshot of a
  coast would settle it.
- All-island gates: reader audit **PASS 301/301**, placements **PASS 301/301**, size classes
  **7/7 world sizes rendered**, render smoke in progress (report path below).

## How to report a problem

Name the **island**, the **camera** (or a screenshot), and what is wrong (shape / direction /
brightness / motion). If the sea disagrees with the game at the same spot, a screenshot from the game
is the one artifact that closes the remaining question.
