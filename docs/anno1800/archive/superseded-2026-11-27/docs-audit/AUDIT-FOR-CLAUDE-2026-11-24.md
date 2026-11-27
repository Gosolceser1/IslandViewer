# Full audit and handoff — ocean-wave pipeline work in `IslandEditor-Old`

Written 2026-11-24 for a fresh Claude session. Everything here is measured or cited; where something is
open it is labelled open. Repository: `C:\Users\vadim\Desktop\IslandEditor-Old`, HEAD `4193a94` plus a
large uncommitted working tree (see §9).

**New handoff (2026-11-24 21:40 CST, DeepSeek session):** the PHX / `data/ui/studio/generated/*`
UI-resource format — [HANDOFF-PHX-READER-2026-11-24.md](../anno1800/readers/HANDOFF-PHX-READER-2026-11-24.md).
It records what is already proven (CRC32 name hashes, the Phoenix type registry, the loader chain, the
UTF-16 path templates) and the one open question (the byte-level record parser). Read it before
touching `data/ui/studio`; do not re-derive §2-§5.

---

## 1. What the user is trying to accomplish (plain language)

**Goal.** Make `IslandEditor.Viewer` render the ocean and inland water of **Anno 1800** and **Anno 117**
the way the game does — waves, lakes, rivers, waterfalls — by **recovering the engine's own behaviour**
from the shipped data and the two executables, then proving it over the whole island population.

The user's complaints, verbatim, were:
1. "ocean waves are not correct in the old world" (a bright band/streak in the sea next to an island),
2. "fix water waves and lakes and waterfalls",
3. "we have different regions, we have a lot of islands — if everything is in the game data, all answers
   for ocean waves and everything" (i.e. stop guessing; the data and the code must answer),
4. "do we have all for anno 1800…?" and later "you can't move to anno 117 till you fully finish anno 1800".

**Formal objective (the persisted session goal):**

> Reverse-engineer (Ghidra/PyGhidra) the Anno 1800 and Anno 117 ocean-wave pipeline end to end and
> implement the recovered behaviour: the wave spectrum inputs, the FFT chain consumers, the
> physical-waves (surf) simulation inputs/window, `cWaterInfoCoord`/`cWaterInfoMap`, patch cascade and
> band fades, then verify with frame diffs and the all-island gates. Record every finding with address +
> instruction evidence in docs/.

**Ordering constraint from the user:** Anno 1800 first; Anno 117 only after 1800 is fully finished. As of
this document 1800 *is* fully gated (§6), so the 117 phase is allowed and has started (§7).

---

## 2. Rules that must not be broken (from `AGENTS.md`, `docs/process/ENGINEERING-STANDARDS.md`)

These are binding and are why some things are documented as missing instead of "fixed":

- **No hardcoded game values.** A value that describes the island/game must be read at run time from
  shipped data or clearly derived from the exe. Allowed literals: binary-format constants (with the
  shipped line that defines them), neutral identities for missing data (0/1/identity, printed), and
  **viewer rendering rules** derived from the frame/device (labelled as such).
- **Missing data → `RenderOmission` / `NOT FOUND`.** Never invent a plausible value. `Log.Omission(code,
  key, text)` / `Log.NotFound(code, key, text)`. A new code must be either intentional (then the baseline
  is rebuilt) or fixed.
- **Evidence before claims.** A finding needs an address + the instruction that proves it, or a shipped
  `file:line`. "Decompiled and it said X" is not enough; confirm at instruction level.
- **The all-island gates** (never one island): reader audit, `--dump-props`/placement resolution, one
  render per island, one render per world size. A partial run must be reported as partial.
- **One GPU job at a time**: `%TEMP%\gpu-replay.lock` JSON `{owner,pid,started,what}`, taken atomically
  before any D3D12 device; stale lock (dead pid) may be deleted.
- **Class 9** = engine-generated (FFT fields, surf state, bake slices) — never read from a file.
  **Class 10** = genuinely not in the installation — `NOT FOUND` forever.
- Per-game rule: never carry a 1800 address/offset/constant to 117 (or back).

---

## 3. Where everything lives

| path | what |
|---|---|
| `src/IslandEditor.Viewer/` | the renderer (DX12): passes, shaders (`Shaders/*.hlsl`, embedded resources), terrain, props, water |
| `src/IslandEditor.Sequence/` | island/ambient/water readers (`AmbientWater.cs`, `IslandWater.cs`, `IslandCatalog`, `GameDataTree`, `IslandAssetIndex`) |
| `src/IslandEditor.Formats/` | archive/index/DDS/effects readers |
| `src/IslandEditor.Sequence/…` + `src/IslandEditor.Tests/` | xunit tests, **534 tests**, all green |
| `docs/audit/DECOMP-WAVES-2026-11-23.md` | **the master ledger** — every finding with addresses, corrections, gate results (§0.1 lists superseded claims) |
| `docs/audit/WAVES-RESULT-2026-11-24.md` | one-page result summary |
| `docs/audit/WAVES-TEST-GUIDE-2026-11-24.md` | how to test interactively, all A/B switches |
| `docs/audit/OMISSION-BASELINE-2026-11-24.json` | rebuilt code baseline (302 islands, 61 codes) |
| `docs/audit/water-2026-11-23/`, `docs/audit/terrain-2026-11-24/` | evidence images (surf state ring/annulus, terrain underside) |
| `docs/anno1800/water/*`, `docs/anno117/*` | per-game water docs from earlier sessions |
| `tools/annore/` | PyGhidra tooling (`ghidra_cli.py`, `ghidra_power.py`; projects in `%TEMP%\opencode\annore`) |
| `tools/rdc/` | RenderDoc capture analysis scripts (not usable for 1800 on this machine, §5 open item 1) |
| `%TEMP%\opencode\water-fix-2026-11-16\` | this session's artefacts: `gate1800\`, `gate117\`, `streak\` (A/B frames), `terrain\` |

---

## 4. The recovered wave pipeline (Anno 1800) — what "correct" means here

All citations verified; details and instruction lines in the ledger.

**Ambient `<Water>` inputs** (parsed by `FUN_141c70b20`; field → engine offset):
`WindStrength +0xB2C`, `WaveAmplitude +0xB30`, `WaveChoppiness +0xB34`, `WaveSize +0xB38`,
`WindDamping +0xB3C`, `WaveSeed +0xB40` (int), `LightDepth +0xB48`, colours `+0xB54/+0xB60`.
The viewer reads all of them (`AmbientSettings.cs`, `OceanFftConstants.cs`).

**FFT constants the viewer feeds** (verified against the shipped values):
`cOceanPatchLength 4096`, `cWaveAmplitude = <WaveAmplitude> × 1e-8`, `cWaveWindSpeed = <WaveSize>`,
`cWaveWindDamping = <WindDamping>`, `cWaveSeed = <WaveSeed> × 10`, `cChoppyScale = <WaveChoppiness>`,
`cUVScale = 1/(patch × displacementScale) = 1/16`, `cGridLen 0.125`, `cDisplacementScale 1/256`,
`cTexelLengthX2 16`, perlin `(35,39,46) / (0.45,0.23,1.09) / (2,2.2,2.6) / 2.6`.

**FFT chain**: the game's own DXBC is executed (`Rendering/ShippedOceanFftChain.cs`): init →
`UpdateWaveSpectrumCS` → 6 radix stages → wrap-up → 2 gradient maps; both games build the shipped
**10-mip** gradient chain (`GenerateMipsTex2D`, 9×2 dispatches/frame).

**Surf (physical waves)**: `water_physical_waves.fx` ported line by line into
`Shaders/PhysicalWaves.hlsl`; window 2048² over **256 m** (1800) and 1440² over **180 m** (117), origin
follows the eye snapped to the 0.125 m texel, **centre 128 m ahead** (measured fit from captured origins
125.7/128.2 m ahead). **Cadence: one step per rendered frame** — proven by the 117 capture pass row
`MT_WATER (Physical Waves Simulation)` = 1 dispatch / 1 event per frame; the shader's `dt` is the constant
`1/(16 + coastHeightFac·64)`.
The visible bands are the shipped coast/beach spawn (`:225-246`) accumulating in an integrator with **no
DC decay** (`1.99h − 0.99h_old` preserves a constant field); measured state pictures:
`docs/audit/water-2026-11-23/surf-state-*.png`.

**`cWaterInfoCoord` / `cWaterInfoMap`**: captured exactly **1/2016** (`0x148036020`) = a 2016 m session
grid at 2 m/cell; the island's own `WaterInfos`/`WaterFlow` grids are 64×64 cells over 128 m = the same
2 m/cell, so footprint sampling is equivalent inside the island; outside, the engine's fills
(`0x0000ffff`, `0x00ff7f7f`) are used.

**Patch cascade + band fades**: sizes 8/16/32/64/128 m from `cbOceanFFTPerCall` (161/163/315 draws), 64 m
base from the engine's own scale relation; quadtree "subdivide while eye < 8·P" reproduces the measured
[8P,16P) band. `PATCH_BLEND` = `saturate((END−d)/(END−BEGIN))` then `AbsPow(·,4)`, perlin lerp, far-field
gradient lerp — all verified against `water_ocean.fx:132-151, :268`.

**Not reproducible from this installation** (documented, not guessed):
- the surf pass's per-frame **record code** lives in the `.xtext` data region (not code in the image) →
  whether the engine resets/damps the surf state is unreadable here;
- `cPropBlurredVisibilityTex`, `cTerrainSDF` (class 9), `cWavesElevation` 3D volume for 117.

---

## 5. Open items, in priority order

1. **Surf steady-state amplitude (1800) — blocked on a reference.** Needs one in-game screenshot of a
   coast (or a capture of `RT_PHYSICAL_WAVES`). RenderDoc cannot capture 1800 on this machine: the
   `LoadRenderDocDLL` flag is stored and never consumed (`0x140a6f8bd` in `FUN_140a6f7a0`; the
   `renderdoc.dll` refs at `0x1451f6b20` are only `GetModuleHandleW` probes), `renderdoccmd capture
   Anno1800.exe` exits in 1.2 s (launcher hand-off), the Steam `--opt-hook-children` route never shows a
   window, and the remaining route is a global `AppInit_DLLs` hook (needs secure boot off). So the
   screenshot has to come from the user.
2. **Anno 117 wave pipeline** (§7): band blend ported but not wired; `cTerrainSDF` absent; render smoke at
   47/146 when this doc was written.
3. **117 per-instance skins** (props, not waves): 76/146 islands report `SkinGuid selection is not
   resolved`; deliberately unimplemented at `IslandAssetIndex.cs:198-208`. Implement the skin-GUID branch,
   then re-run the placement gate.
4. **Terrain "stitches" from below** — *not a defect*: they are the shipped page-border skirt walls
   (19,198 skirt triangles kept by the mesh builder; the engine draws the same geometry). The game never
   shows that view because its camera stays above water. Evidence in `docs/audit/terrain-2026-11-24/`.

---

## 6. Anno 1800 — status: COMPLETE and gated

All four gates PASS. Reports under `%TEMP%\opencode\water-fix-2026-11-16\gate1800\`:

| gate | result | report |
|---|---|---|
| 1 reader audit | **301/301**, 1 allowed benchmark finding, 0 failed | `reader-audit-all.csv` |
| 2 placements | **301/301** (two runs), 0 unresolved, 0 bad transforms, 0 unshipped | `placements-scan*.log` |
| 3 render smoke | **301/301** distinct islands, **0 failures**, every frame ≥ 99.9 % non-clear | `island-render-all.csv` |
| 4 size classes | **7/7** world sizes 64/128/192/256/320/384/768 | `size-classes.csv` |

Omission baseline rebuilt: `docs/audit/OMISSION-BASELINE-2026-11-24.json` — **302 islands, 61 codes**.
Compare vs `OMISSION-BASELINE-2026-11-16.json`: 3 new codes, all intentional (`CLAMP-exposure`,
`DEF-WATER-COLOUR`, `NF-ATMOSPHERE`), **0 uncoded records on any 1800 island**, 239 count deltas, and 144
"missing" islands = the 117 population (not run at that time).

Population checks over the same run (parsers in `gate1800\`):
- `water-population.ps1`: rivers **324 built / 325 declared** (the 1 correctly `reported`: degenerate
  spline), lakes 1/1.
- `wave-population.ps1`: **152 islands with water → 152/152 build the FFT chain and the surf step**, 0
  wave-side failure lines.
- `spectrum-population.ps1`: **0 islands with a zero/missing spectrum input** (of 152).
- Colour default: **4 islands** with inland water ship no `<WaterColor>` (`moderate_3rdparty08_01`,
  `moderate_l_14`, `moderate_s_05`, `moderate_s_11`) — the earlier "189 islands" claim was wrong (those
  had no inland water at all) and is corrected in ledger §44.2.

---

## 7. Anno 117 — status: phase started

| item | state |
|---|---|
| reader audit | **PASS** `islands 146 audited 146 with findings 0 failed 0` → `gate117\reader-audit-117.csv` |
| placements | **70 clean / 76 need a look / 0 failed / 1 unshipped** — every "needs a look" is `SkinGuid selection is not resolved` (1..2,572 per island) → §5 item 3 |
| render smoke | **47/146** rows in `gate117\islands117-render-all.csv`, 0 failures; script `gate117\gate117.ps1` (resumable, keeps a per-island log `om-<island>.log`) |
| omission baseline | build after the render smoke: `omission_baseline.py build --since <start> --out docs/audit/OMISSION-BASELINE-117-<date>.json` |
| wave chain | viewer's own 512² spectrum (14 dispatches/frame) + band-2 small map; shipped contract is **2 simulations × 4 bands × 256²**, patch dims **2521/1201/211/31** (captured), fades 3750/1450/200, depth fades 0.12/0.40, `GetSimulationFade(coastDist)`. The rule is ported in `Water/OceanBlend117.cs` with 6 tests (`OceanBlend117Tests`) but **not wired** into the render path; `cOffshoreDistance`/`cOffshoreTransitionDist` are read from the ambient and unconsumed; `cTerrainSDF` has no producer (class 9) — the shipped `OCEAN_TILING_AND_BLENDING` variant (`fade = 0`, Sim0 only) is the SDF-free first step |

117 surf window: 1440² over 180 m (captured `cSettings1 = 1/1440`), same 0.125 m texel and 128 m-ahead
rule.

---

## 8. Code changed in this work (all built, 0 warnings, 534/534 tests)

| file | change |
|---|---|
| `Water/RiverMesh.cs` | 1800 property-serializer default colour `0xFF0A5596` for splines with no `<WaterColor>` (citations `FUN_140da6080`/`FUN_14105e000`); per-game rule (117 still skips colourless); lake surfaces ear-clipped in XZ; defaulted-count reporting |
| `Water/RiverFlowMap.cs` | same colour rule; per-game tangent (1800 bisector, 117 central chord); offset rule is the shared bisector |
| `Shaders/Water.hlsl` | `WaterInfo`/`FlowData` return the engine fill `(1,1,0,0)`/`(127,127,255,0)` for all-zero cells; surf-normal `length>1` normalisation; **small-wave gradient sampled with the shipped `cLinearWrapSampler`** (was anisotropic) |
| `Shaders/PhysicalWaves.hlsl` | footprint-relative UVs + engine fills, controller of the diagnostic source-term masks (`cTerrain.w`: 1 no contact, 2 no coast/beach, 3 none) |
| `Passes/PhysicalWavesPass.cs` | per-game `PhysicalWaveMap` (1800 2048²/256 m, 117 1440²/180 m); readback world-bbox; 16-bit PGM state dump (`ISLAND_WATER_SURF_DUMP`); source-term split; `ISLAND_WATER_SURF_THROTTLE` diagnostic |
| `Rendering/Dx12Viewer.Frame.cs` | warm-up advances the scene clock 1/60 s per discarded frame, last 12 frames at the captured instant (eye-adaptation convergence); per-game surf binding |
| `Rendering/Dx12Viewer.Water.cs` | `ISLAND_WATER_GRID_STATS` per-channel stats; `DEF-WATER-COLOUR` reporting; surf log |
| `Shaders/Waterfall.hlsl`, `Passes/WaterfallPass.cs`, `Water/WaterfallScene.cs`, `Rendering/Dx12Viewer.Waterfalls.cs` | `DarkenAtNight` (normal `1−0.65·n` / additive `lerp(1,0.3,n)`), `ColorBoost = pow(byte·0.07,2.1)+1` (`FUN_141ede090`), `ReceiveShadows`/`SoftParticles` as omissions |
| `Environment/SkyAtmosphere.Report.cs` | last uncoded 1800 omissions → `NF-ATMOSPHERE` |
| `App/Program.cs` | placements scan accepts an explicit game folder (4th arg) so the 117 population can be scanned |
| `Water/OceanBlend117.cs` (new) + `tests/OceanBlend117Tests.cs` (new) | the 117 band-blend rule (`ComputeFFTBlendInfo`, `GetSimulationFade`, constants) with 6 tests — **parked**, not wired |
| `Sequence/AmbientWater.cs`, `Sequence/IslandWater.cs` | 117 water vocabulary (`ScatterColor`, `ColorDeep/Shallow`, `ScatterStrength`, `WaveIntensity`, `ViewDepth`, …), capture-cited, all optional |
| tests | `RiverMeshTests`, `RiverFlowMapTests` extended for the per-game/default rules |

Diagnostics available at run time (documented in `WAVES-TEST-GUIDE`): `ISLAND_NO_WATER_SURF`,
`ISLAND_NO_WATER_FFT`, `ISLAND_WATER_NO_GRADIENTS`, `ISLAND_WATER_SURF_READBACK`,
`ISLAND_WATER_SURF_DUMP=<path.pgm>`, `ISLAND_WATER_SURF_NO_CONTACT/_NO_COAST/_NO_SPAWN`,
`ISLAND_WATER_SURF_THROTTLE`, `ISLAND_WATER_GRID_STATS`, `ISLAND_TERRAIN_LOD_FLOOR`.

---

## 9. Current machine state at handoff (2026-11-24 17:05 America/Chicago, 146 h after the previous turn)

- **1800**: gates complete, baseline rebuilt. Nothing running.
- **117**: render smoke at **47/146**; there is a **stale GPU lock** left by the killed job —
  `%TEMP%\gpu-replay.lock` with a dead pid; delete it, then re-run:
  `powershell -File %TEMP%\opencode\water-fix-2026-11-16\gate117\gate117.ps1`
  (resumable through `islands117-render-all.csv`; it keeps `om-<island>.log`).
- No `dotnet`/viewer process is running. HEAD is `4193a94` with a large uncommitted working tree: ~46
  modified tracked files (mostly earlier sessions plus this work) and untracked docs/tools. **The user has
  not asked to commit**; do not commit or revert anything without asking.
- Last build: successful, 0 warnings; `dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c
  Release`; tests `dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release` (534).

---

## 10. How to work here (practical)

**Build / test**

```
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Release
dotnet test  tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release
```

**Interactive viewer (what the user tests)**

```
dotnet src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll --game 1800 moderate_s_05 --target 64,-1,64 --distance 187
```

(117: `--game 117 celtic_island_3rdparty_trader_02`). It opens a window; the user flies it. Ask for the
island + what looks wrong; a `--pitch -60` view goes under the water.

**Headless frame**

```
dotnet …\IslandViewer.dll --game 1800 moderate_s_05 --screenshot out.png --size 1280x720 \
  --warmup 300 --scene-time 100 --target 64,-1,64 --distance 187 --no-event-log
```

`--warmup N` = N/60 s of scene time (the surf steps once per frame); the last 12 warm-up frames render the
captured instant so the eye adaptation converges. `--warmup 300` for a developed sea.

**Gates** (scripts already written, all under `%TEMP%\opencode\water-fix-2026-11-16\`):

```
gate1800\gate1800.ps1          # 1800 render smoke (resumable)
gate1800\gate117\gate117.ps1   # 117 render smoke (resumable, keeps logs)
gate1800\size-classes.ps1      # 1800 size classes
gate1800\finish-gates.ps1      # render smoke + omission pass in one command
gate1800\post-gates.ps1        # baseline build/compare + population checks
gate1800\wave-probe.ps1 -Island moderate_s_05   # frame + surf state + all diagnostics
```

The four population parsers: `water-population.ps1`, `wave-population.ps1`,
`spectrum-population.ps1`, and the baseline tool `tools\omission_baseline.py build|compare`.

**GPU lock**: always take `%TEMP%\gpu-replay.lock` (JSON) before a D3D12 job; the gate scripts do it
themselves; they refuse to start if a live lock exists. A dead-pid lock is stale — delete it.

**Reverse engineering (PyGhidra)** — projects `%TEMP%\opencode\annore\ghproj_anim` (1800) /
`ghproj_117`, no full analysis (too slow); decompile on demand:

```
$env:GHIDRA_INSTALL_DIR='…\tools\Ghidra_12.3-DEV_2026-11-24'
$env:ANNO_PROJECT_ROOT="$env:TEMP\opencode\annore"
$env:ANNO_PROJECT='ghproj_anim'; $env:ANNO_PROGRAM='/Anno1800.exe'; $env:ANNO_JVM_MAX='6g'
python tools\annore\ghidra_cli.py decomp 0x141c70b20 --create
```

Helper scripts in `%TEMP%\opencode\annore-tools\` (`xdis.py`, `vtpdata.py`, `qscan.py`, `rip_refs.py`,
`strblock.py`, `pe_unwind.py`). **Do not** run a JVM while the user is testing (it caused a 15-min stall
once through memory pressure).

**Traps already hit**
- `.xtext` is a data/relocation area, not readable code (32.8 % zero bytes, 4.9 bits/byte entropy): the
  surf pass record lives there → `UNVERIFIABLE (obfuscated)`. Don't burn rounds looking for it.
- RenderDoc into 1800 is dead on this machine (§5.1); don't retry the hook routes.
- `Tee-Object -FilePath … -Variable` is an ambiguous parameter set — it throws and a gate loop silently
  processes 0 islands (this happened once). Capture first, then `Set-Content`.
- `Environment` is a namespace name in this project (`IslandEditor.Viewer.Environment`); a new type placed
  there can shadow `System.Environment` elsewhere — put new water types in `IslandEditor.Viewer.Water`.
- Gate jobs are long (render smoke ≈ 15–25 s/island); use `job_output(wait:true)` rather than polling
  rounds, and never call a gate passed before its CSV holds the full population.

---

## 11. Acceptance criteria ("fully finished")

**Anno 1800 — met** (§6): all four gates PASS over 301 islands, baseline rebuilt with only intentional
codes, population checks green, every pipeline item verified with shipped-line/address evidence recorded.
The single residual item is §5.1 (needs an in-game screenshot; no code change is justified without it).

**Anno 117 — not met yet.** Order of work:
1. finish the render smoke (47/146 → 146/146), then build the 117 omission baseline and compare;
2. wire `OceanBlend117` into the render path (first step: the shipped `OCEAN_TILING_AND_BLENDING` Sim0-only
   variant, which needs no `cTerrainSDF`), carrying `cBand0..3PatchDims` (2521/1201/211/31, capture
   values), `cOffshoreDistance`/`cOffshoreTransitionDist`, `cWaveScatterScale0/1` in the water constants;
3. implement the 4-band × 2-sim chain (8 slices) per the spec in ledger §17.2, with the SDF-dependent
   offshore transition and the `coastDist ≤ −5` lake suppression reported as omissions until a producer is
   found;
4. verify with frame diffs and the 117 gates (reader PASS already, placements after the skin fix, render
   smoke, size classes);
5. the skin-GUID branch (§5.3) is a props item — separate from the wave chain, but it is why 76/146
   islands' placements are unresolved.

**The master ledger is the source of truth.** Before trusting any statement here, read
`docs/audit/DECOMP-WAVES-2026-11-23.md` §0.1 ("Corrections and supersessions") — it lists which early
sections were later falsified (e.g. the 1/16 s step-period idea, the "gradient maps have no mips" suspect,
the "189 colourless islands" claim).
