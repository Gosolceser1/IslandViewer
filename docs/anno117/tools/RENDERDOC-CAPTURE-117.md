# Capturing Anno 117 water frames with RenderDoc — working procedure

Game: 117        Topic: tools
Region: Celtic (Celtic Britannia, session `6627`) — Latium and Egypt NOT FOUND
Status: current
Last verified: 2026-11-15
Supersedes: -    Superseded by: -

This page is the reproducible guide for capturing **real Anno 117 frames** with RenderDoc on this
machine. It records what was measured on 2026-11-15, including the routes that failed and why, so the
working route does not have to be rediscovered. The replay and analysis tools are the existing ones
in `tools/rdc/`; the new capture-side scripts live in `tools/rdc/anno117/`.

## Region scope — read before using anything on this page

Every capture in this set is the **Celtic** region: session `Province Celtic Britannia (6627)`, islands
`celtic_island_*` (§4.1, `region-evidence.txt`). Every value recorded here, and in every document
derived from this set, is **Celtic only**:

- The *preset* is game data for every region: an island loads its own
  `data/base/config/engine/ambientsettings/amb_<region>_*.xml`, and Roman/Egyptian islands must load
  `amb_roman_*` / `amb_egypt_*`. This set only shows which document the **captured Celtic frame** used:
  its `cbWater` matches `amb_celtic_01`'s `<Water>` block exactly — colour `pow(x, 2.2)`, scalars
  unchanged, max delta 5.3e-8 (`CAPTURE-12088-WATER-PASSES-2026-11-15.md` §3).
- The pass order, render states and texture formats are one Celtic frame's. **Code rules (mesh
  builders, pass order, render state) are confirmed for the captured Celtic frames only** — a pass
  running here is not evidence that a Roman or Egyptian frame runs it, or runs it in that order.
- **Latium (Roman) and Egypt have no capture set: NOT FOUND.** Their presets exist and are read per
  island, but a frame's pass order, render states, formats and builder behaviour are unconfirmed, and
  no Celtic capture number may stand in for them (`ViewDepth` 4.6 vs 9, `ShallowWaterDepth` 0.999 vs
  0.31, `AbsorptionShallow` 0.3 vs 0.6).

## 0. TL;DR — the working commands

```powershell
# one-time install (renames the stub, compiles the shim, disables Streamline for the run)
pwsh -File tools\rdc\anno117\install-capture-shim.ps1

# start the game with RenderDoc hooked at process creation
pwsh -File tools\rdc\anno117\launch_capture_session.ps1

# once you are standing in the water scene you want:
pwsh -File tools\rdc\anno117\capture_now.ps1 -Label island_celtic_large_ocean

# check what was captured (water markers, event inventory)
$env:RD_CAPTURE = 'C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures\island_celtic_large_ocean_frameNNN.rdc'
$env:RD_OUT = "$env:TEMP\verified.txt"
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python tools\rdc\anno117\verify_capture.py

# when done, put the game back exactly as shipped
pwsh -File tools\rdc\anno117\restore-game.ps1
```

Captures are written to `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures\` as
`anno117_water_frameNNN.rdc`, then renamed to `<label>_frameNNN.rdc`, with one JSON line per capture
in `captures-index.jsonl`.

## 1. Environment (measured 2026-11-15)

| item | value |
|---|---|
| game install | `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana` |
| Steam app id | `3274580` (`steamapps\appmanifest_3274580.acf`) |
| game exe | `<game>\Bin\Win64\Anno117.exe` (377.8 MB, a launcher stub, not the renderer) |
| Ubisoft launcher | `C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\UbisoftGameLauncher.exe`, `upc.exe` must be running |
| RenderDoc | 1.47 (`C:\Program Files\RenderDoc`), bundles Python 3.8; `renderdoc` module verified in `qrenderdoc --python` |
| GPU / driver | NVIDIA RTX 4090, driver **621.24** after the 2026-11-15 update |
| engine config | `%USERPROFILE%\OneDrive\Documents\Anno 117 - Pax Romana\config\engine.ini` (Documents is OneDrive-redirected; JSON despite `.ini`) |
| existing captures | none on this machine at the start of this work |

The launch chain was measured from `Win32_Process` command lines during a normal Steam launch:

```
steam.exe (3274580)
  └─ Anno117.exe -uplay_steam_mode                              (stub)
       └─ UbisoftGameLauncher.exe -gamelauncher_wait_handle 1008 -upc_uplay_id 922
            -upc_game_version 1 -upc_exe_path <base64 Anno117.exe path>
            -upc_working_directory <base64> -upc_arguments LXVwbGF5X3N0ZWFtX21vZGU=
```

The renderer is created only after that handshake, so a capture has to hook the **game process at
creation**. Injecting later is too late (see §2).

## 2. Routes that do not work on this install (measured)

### 2.1 `LoadRenderDocDLL` — dead in the 117 build

Set `"LoadRenderDocDLL": true` in the live `engine.ini` and copied `renderdoc.dll` 1.47 into
`<game>\Bin\Win64\`, then restarted through Steam. Result: the `Anno117.exe` process loaded **no**
`renderdoc.dll` module and RenderDoc wrote **no** log for it. The setting is stored by the settings
reader but nothing consumes it to load the DLL — the same dead code the Anno 1800 notes record in
`docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md` §"The LoadRenderDocDLL route is dead in this build".
The flag was restored to `false` and the copied DLL removed.

### 2.2 Inject into the running game — impossible by design

`renderdoccmd inject --PID=<game>` succeeded (`renderdoc.dll` appeared in the game's module list) but
F12 produced no capture. RenderDoc states the rule: it "can only inject to processes that have **not
initialised or used the target API**", and injecting late "will likely simply not function"
(<https://renderdoc.org/docs/how/how_capture_frame.html>). A loaded Anno session has already created
its `ID3D12Device`.

### 2.3 Wrap Steam with child-process hooking — breaks Steam

`qrenderdoc --python` + `rd.ExecuteAndInject(steam.exe, …, opts.hookIntoChildren = True)` started
Steam, but RenderDoc injected every `steamwebhelper` child; the helpers restarted in a loop and no
Ubisoft/game child ever appeared. This is the same failure the 1800 notes describe. **Do not wrap
Steam.**

### 2.4 Launch `Anno117.exe` directly — exits immediately

Starting the stub directly (no Steam/Ubisoft handshake) returns exit code 0 within a few seconds; the
game needs the launcher chain.

### 2.5 The first shim attempt (old driver) — swapchain failure

Before the driver update, the shim route did start the game, but the game log ended at:

```
[ERROR] rdgc::CGameClientWindow::InitRendering: Outdated graphics driver (vendor ID 4318, device ID 9860)
[ERROR] rd3d::FusionAPICallback: D3D12 Error: return code 0x80004002,
        call: dxgiFactory->CreateSwapChain(...)
```

After the driver update to 621.24 **and** `DisableStreamlineSDK: true` for the capture run, the same
route captured successfully. Both changes are kept in the install script; the isolation of which one
was strictly required was not measured, so the guide keeps both.

## 3. The working route: launch shim + `renderdoccmd capture`

The stub `Anno117.exe` is replaced by a 5 KB .NET Framework shim (source in
`tools/rdc/anno117/Anno117Shim.cs`). The shim:

1. forwards every argument Steam passed to the stub,
2. runs `renderdoccmd capture --opt-hook-children -w -c <capture-template> -d <bin> Anno117.real.exe <args>`,
3. waits for `renderdoccmd` and returns its exit code.

Steam therefore starts the shim, the shim starts the real stub under RenderDoc, the real stub performs
the Ubisoft handshake, and Ubisoft starts the renderer. `--opt-hook-children` makes RenderDoc inject
each child at creation, so the final `Anno117.real.exe` renderer is hooked **before** it creates
D3D12. Confirmed by the game process carrying `renderdoc.dll` and RenderDoc writing a capture.

`install-capture-shim.ps1` performs, in order:

| step | detail |
|---|---|
| backup config | `engine.ini` → `engine.ini.bak-before-streamline-off` |
| capture setting | `"DisableStreamlineSDK": false` → `true` (DLSS/FrameGen off for the capture run) |
| rename | `Bin\Win64\Anno117.exe` → `Anno117.real.exe` |
| compile | `csc /out:Anno117Shim.exe tools\rdc\anno117\Anno117Shim.cs`, copied as `Bin\Win64\Anno117.exe` |

`restore-game.ps1` reverses all of it and leaves captures untouched.

## 4. Capturing

`launch_capture_session.ps1` closes any running game, starts Ubisoft Connect if needed, launches the
game through `steam://rungameid/3274580`, and waits until `Anno117.real.exe` exists with
`renderdoc.dll` loaded.

Then, in the scene to capture:

```powershell
pwsh -File tools\rdc\anno117\capture_now.ps1 -Label <name>
```

`capture_now.ps1` focuses the game window, sends RenderDoc's default **F12** key (captures the next
presented frame, per <https://renderdoc.org/docs/getting_started/quick_start.html>), waits for the new
`.rdc`, renames it to `<label>_frameNNN.rdc` and appends a record to `captures-index.jsonl`.

Captures measured on 2026-11-15:

| file | size | frame | content |
|---|---:|---:|---|
| `anno117_water_frame190.rdc` | 333.5 MB | 190 | first successful capture (D3D12, 7 root actions) |
| `test_menu_frame5780.rdc` | 2,079.6 MB | 5780 | in-game frame: 1,070 events |

Sizes vary with what is on screen (1 GB+ is normal for Anno; the 1800 playbook measured 0.7–2.5 GB).
Budget disk accordingly: the capture volume is `C:\Users\vadim\Desktop\IslandEditor-Old-data\` and had
873 GB free at capture time.

### 4.1 The final set captured on 2026-11-15

The session that produced the useful frames was **`Province Celtic Britannia (6627)`**, confirmed from
the game log:

```
[16:55:13] ProcessSessionCreate: Creating session 'Province Celtic Britannia (6627)'
[16:55:15] ProcessSessionCreateTerrain: Creating terrain for session 'Province Celtic Britannia (6627)'
[16:56:15] CGameSessionManager::OnResumeSession: Resumed session 6627
```

The game log clock ran six hours ahead of the capture timestamps; the first frame after session entry
is `10:56:53`, and every later in-game capture belongs to that Celtic session. Evidence file:
`…\anno117-water-captures\region-evidence.txt`.

| # | file | region | content | GB | frame | events | water markers |
|---:|---|---|---|---:|---:|---:|---:|
| 1 | `ingame_water_f190` | menu | menu / test frame | 0.3 | 190 | 135 | 2 |
| 2 | `test_menu_frame5780` | menu | menu / test frame | 2.0 | 5780 | 1,070 | 26 |
| 3 | `ingame_all_waters_a_frame12088` | celtic | waterfall + marsh overview | 6.0 | 12088 | 10,274 | 31 |
| 4 | `ingame_all_waters_b_frame12805` | celtic | waterfall pool | 6.1 | 12805 | 8,908 | 31 |
| 5 | `ingame_water_f13313` | celtic | marsh close-up | 6.1 | 13313 | 9,844 | 30 |
| 6 | `ingame_water_f14138` | celtic | open ocean | 5.1 | 14138 | 8,730 | 30 |
| 7 | `ingame_water_f14436` | celtic | sky only | 4.5 | 14436 | 8,275 | 27 |
| 8 | `ingame_water_f14905` | celtic | open ocean | 5.4 | 14905 | 10,065 | 31 |
| 9 | `ingame_water_f16228` | celtic | rocky coast foam | 6.1 | 16228 | 10,732 | 31 |
| 10 | `ingame_water_f18050` | celtic | open ocean | 5.2 | 18050 | 10,050 | 35 |
| 11 | `ingame_water_f21767` | celtic | tall waterfall | 7.2 | 21767 | 8,911 | 30 |
| 12 | `ingame_water_f25558` | celtic | waterfall into lake | 7.5 | 25558 | 15,399 | 31 |
| 13 | `ingame_water_f25932` | celtic | crannog pond | 7.2 | 25932 | 9,524 | 30 |

`region` is the scope of every value measured from that file: `celtic` = Celtic Britannia
(`amb_celtic_*`), `menu` = no region at all (menu frames carry none). The `content` column is the
frame map from the 2026-11-15 session, checked against the `final.png` of frame 12088 (waterfall and
marsh, "Unsettled Island"). Latium and Egypt have no rows here because they have no capture: **NOT
FOUND**.

**13/13 captures replayed successfully** (`verify-summary.json`, per-capture reports in `verify\`).
Total 67.3 GB. The `.rdc` format stores no island name; the frames are known to be the Celtic
Britannia session but the specific island was not recorded, so the files are labelled by frame number
rather than island.

### 4.2 What "all waters" means in this set

Across the 13 captures (11 Celtic in-game frames plus 2 menu frames) there are **33 unique water
markers** (union written to `…\anno117-water-captures\water-markers-union.txt`). The list is Celtic
evidence: it does not say that a Roman or Egyptian frame contains the same passes:

- ocean: `PRERENDER: MT_WATER`, `MT_WATER (Water FFT simulation)` with `Waves Init`, `Waves Update`,
  `Waves IFFT Vertical`, `Waves IFFT Horizontal`, `Waves Generate Gradient`,
  `MT_WATER (Physical Waves Simulation)`, `SET_MRT: RT_PHYSICAL_WAVES`,
  `MT_WATER (Ocean water rendering)`, `Ocean Render Nodes`, `MT_WATER (Ocean reflection mask)`,
  `SET_MRT: RT_OCEAN_FOAM`, `MT_PARTICLE (Wave Particles)`;
- inland water: `PRERENDER: MT_INLANDWATER`, `MT_INLANDWATER (Render Inland Wetness Mask)`,
  `MT_INLANDWATER (Render Inland Waters)`, `MT_INLANDWATER (Render Inland Waters (prevent ocean))`,
  `MT_INLANDWATER (Compute River Waves Gradient)`, `InlandWater Cutout (River)`,
  `InlandWater Cutout (Lake)`, `MT_INLANDWATER (Inland Water Reflection mask)`;
- wetness/reflections: `MT_WATER (Render Ocean Wetness Mask)`, `MT_INLANDWATER (Apply Wetness Deferred)`,
  `SET_MRT: TransparentReflectionMask`, `MT_MODEL (Transparent object Reflection mask)`,
  `MT_LIGHT (Raytrace Reflections)`, `RT Reflections`;
- water-adjacent model/particle passes: `MT_MODEL (Model Water Cutout (G-Buffer))`,
  `MT_MODEL (Transparent Models before Water)`, `MT_MISC (Opaque Arrows (e.g. under-water))`,
  `MT_WATER (Update Water Effects)`, `MT_WATER (Render Water Effects)`.

**Waterfalls are in this set, and there is no separate waterfall pass.** Frame 12088 (`final.png`, the
"Unsettled Island" cliff) renders a waterfall with the **river strip drawn by `MT_INLANDWATER (Render
Inland Waters)`**: a frame diff on scene RT 2003 shows the fall absent at eid 17530 and present at eid
17600, with exactly 17 actions in between — all `MT_INLANDWATER (Render Inland Waters)`, pipelines
4030 / 4071 / 4074. The frame then runs a dedicated **spray** system — `MT_WATER (Update Water
Effects)` writes `cSprayParticles` + `cSprayDrawArgs` (eids 17619/17625), `MT_WATER (Render Water
Effects)` issues 2,040 `ExecuteIndirect` calls from them (eids 17656–25812) — plus 57
`MT_PARTICLE (Particles After Transparent)` draws (25946–26058). **Those 2,040 calls carry
`numInstances = 0` in 12088, 12805, 21767 and 25932**, so in those frames the spray pass rasterises
nothing, which
is why the fall's screen region is unchanged across it (crop mean luma 22.4 → 22.4). It is not empty
everywhere: in the coast frame 16228 four calls draw 8 instances each, so RenderDoc resolves the
GPU-written args and the zeros mean "no spray spawned". The +2.2 luma
later in the
frame is **not** from the particles: they write RT 1994 only, and the only event that touches RT 2003
in that window is `UpsampleScatteringVolumeBuffer` (eid 25918). The particle composite (26083) was not
saved in 12088, but it was isolated on frame 21767, where the same composite (eid 16864) adds the
fall's white mist: crop mean luma 37.2 → 154.8, 92 % of crop pixels changed, while the 26 particle
draws before it leave RT 2003 untouched. Evidence
and the pass sheet: `CAPTURE-12088-WATER-PASSES-2026-11-15.md`. **Celtic
only** — a Roman or Egyptian fall is not evidenced until that region is captured.


## 5. Verifying a capture and listing its water passes

`tools\rdc\anno117\verify_capture.py` replays the capture headlessly and writes an inventory. For the
in-game capture above (`test_menu_frame5780.rdc`):

```
open: Success
driver: D3D12
replay: Success
api: GraphicsAPI.D3D12
events: 1070
water events: 26
  eid=1229 PRERENDER: MT_WATER
  eid=1231 PRERENDER: MT_INLANDWATER
  eid=1390 MT_MODEL (Model Water Cutout (G-Buffer))
  eid=1394 MT_INLANDWATER (Render Inland Wetness Mask)
  eid=1407 MT_WATER (Render Ocean Wetness Mask)
  eid=1428 MT_INLANDWATER (Apply Wetness Deferred)
  eid=1446 SET_MRT: TransparentReflectionMask
  eid=1453 MT_INLANDWATER (Inland Water Reflection mask)
  eid=1455 MT_MODEL (Transparent object Reflection mask)
  eid=1655 MT_WATER (Water FFT simulation)
  eid=1656 Waves Init
  eid=1665 Waves Update
  eid=1672 Waves IFFT Vertical
  eid=1686 Waves IFFT Horizontal
  eid=1979 Waves Generate Gradient
  eid=2087 MT_INLANDWATER (Compute River Waves Gradient)
  eid=2089 MT_WATER (Physical Waves Simulation)
  eid=2302 MT_INLANDWATER (Render Inland Waters (prevent ocean))
  eid=2304 MT_WATER (Ocean reflection mask)
  eid=2306 MT_LIGHT (Raytrace Reflections)
  (remaining markers continue in the report)
```

So one frame contains the ocean FFT chain, physical waves, inland/river water, wetness masks and
reflection masks — this is the "all waters" list for analysis. Use the existing replay tools:

```
$env:RD_CAPTURE = '<capture>.rdc'
$env:RD_OUT     = "$env:TEMP\opencode\rdc-water"
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python tools\rdc\rd_water.py

$env:RD_EVENT = '1655'          # one event in full
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python tools\rdc\rd_event.py
```

## 6. "All 117 islands that have water" — the honest workflow

One RenderDoc capture is one frame of **what the camera renders**. There is no scripted island
teleport in the game, and the installed cheat mod ("Cheat Keybinds (Serp)") only covers economy,
construction, research, diplomacy and object removal — no travel. Therefore:

1. load a save with access to the islands,
2. travel (or use the game's own camera) until the island's water feature is on screen,
3. run `capture_now.ps1 -Label <island>_<feature>` from the session,
4. repeat per island and per distinct feature (ocean shore, river mouth, waterfall, harbour),
5. keep `captures-index.jsonl` as the record of what each file contains.

A capture set over the whole water island population is therefore **many GB and hours of manual
travel**; do not claim "all islands captured" from one frame. Label every file with the island and
feature so the set is auditable.

**How much is actually needed for the water renderer:** far less than every island. The water pass
order is set-wide — every in-game frame's marker sequence is a subsequence of frame 12088's
(`CAPTURE-12088-WATER-PASSES-2026-11-15.md` §2.1) — and what varies between frames is which water
bodies are in view. The wave-particle / ocean-foam segment is the exception: it appears in **1 of the
11** in-game frames (18050, eids 10096–10120). The 13-frame set of §4.1 covers all of it from Celtic
Britannia. Additional islands repeat those passes with a
different layout; they add evidence about *content* (which water bodies exist where), not about the
renderer. Per-island water content is a data question and is answered from `maindata` with the
project's own tools, not from more captures. Waterfalls are present (frames 12088, 12805, 21767,
25558) and are the inland-water river strip plus a spray system, not a dedicated pass (§4.2). The
remaining capture-side gap is **other regions**: this set is Celtic only, so a Roman (Latium) or
Egyptian *frame* has no confirmed pass order, render states, formats or builder behaviour — **NOT
FOUND** until that region is captured. Their presets are game data and are read per island.

## 7. Restore

```powershell
pwsh -File tools\rdc\anno117\restore-game.ps1
```

This stops the game, deletes the shim, renames `Anno117.real.exe` back, restores `engine.ini` from the
newest backup and removes any stray `renderdoc.dll`. Captures and the index stay in the data folder.
The self-load attempt also left `engine.ini.bak-2026-11-15-renderdoc`; either backup restores the flag
to `false`.

Verified restore after the 2026-11-15 session (run with PowerShell 7, as the scripts require):

```
restored Anno117.real.exe -> Anno117.exe
removed any stray renderdoc.dll from Bin\Win64
restored engine.ini from ...\engine.ini.bak-before-streamline-off
Anno117.exe  396163064 bytes
"LoadRenderDocDLL": false,
"DisableStreamlineSDK": false,
```

## 8. Troubleshooting

| symptom | cause / fix |
|---|---|
| game window says **"Outdated graphics driver!"** | seen while capturing under RenderDoc with the old driver; after driver 621.24 + Streamline off the game continued and captured. If it blocks, update the driver and keep `DisableStreamlineSDK: true` for the capture run |
| `CreateSwapChain` returns `0x80004002` at start | same family of failure as above (driver/Streamline); retry after restoring the game and relaunching |
| F12 produces nothing | the renderer is not hooked: check `Anno117.real.exe` modules for `renderdoc.dll`, and `shim.log` for the `renderdoccmd` line. Injection after device creation cannot capture by design — relaunch through the shim |
| Steam loses its window when started via RenderDoc | expected: never wrap `steam.exe`; hook the game instead (this guide) |
| no `.rdc` after a successful F12 | check the template path in `shim.log` (`-c ...\anno117_water`); RenderDoc writes `anno117_water_frameNNN.rdc` there |
| capture is huge / slow | Anno frames are 0.7–2.5 GB compressed; capture at 1280×720 or with lower settings if the analysis allows, and extract findings to text immediately |
| replay differs from the live frame | D3D12 captures are only portable-ish per RenderDoc (<https://renderdoc.org/docs/behind_scenes/d3d12_support.html>); replay on this machine and new driver |
| two replays at once | **DEVICE_HUNG or a silent exit** — run one `qrenderdoc` replay at a time over these 5–7 GB captures. Extractors must be resumable: append `events.jsonl` / `water.jsonl` per action and skip already-written events on the rerun (the 2026-11-15 dump is) |

## 9. Artifacts and evidence (2026-11-15)

| artifact | path |
|---|---|
| captures + index | `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures\` |
| capture index (JSON lines) | `…\anno117-water-captures\captures-index.jsonl` |
| per-capture replay reports | `…\anno117-water-captures\verify\*.txt` |
| replay summary | `…\anno117-water-captures\verify-summary.json` |
| union water markers | `…\anno117-water-captures\water-markers-union.txt` |
| region evidence | `…\anno117-water-captures\region-evidence.txt` (`Province Celtic Britannia (6627)`) |
| region label (machine-readable) | `…\anno117-water-captures\region.json` (`celtic`; Latium/Egypt NOT FOUND) |
| pass sheet, ambient match, waterfall attribution | `docs/anno117/tools/CAPTURE-12088-WATER-PASSES-2026-11-15.md` + `docs/anno117/audit/capture-12088-water-passes-2026-11-15.csv` |
| replay extractor (permanent) | `<anno-editor-trunk>\tools\capture\rd_water_117.py` (+ `rd_stencil8.py`, `rd_buffer.py`) — resumable, marker-based, writes `ib_<event>.bin` for lakes; it produced the f12088 / f25932 dumps |
| shim log (launch + renderdoccmd args) | `…\anno117-water-captures\shim.log` |
| RenderDoc capture log | `%TEMP%\RenderDoc\RenderDoc_2026.11.15_*.log` (`Written to disk: …frame190.rdc`) |
| game log with the initial failure | `%USERPROFILE%\OneDrive\Documents\Anno 117 - Pax Romana\log\Anno117.real_LOGFILE_*_2026-11-15-10-41-36.log` |
| game log after the working launch | `…\log\Anno117.real_LOGFILE_*_2026-11-15-10-54-03.log` |
| measured launcher command lines | `…\anno117-water-captures\launch-commandlines.json` |
| verification output example | `…\anno117-water-captures\verify\ingame_water_f18050.txt` |

## 10. Sources

Read at v1.47 on 2026-11-15:

- How do I capture a frame — injection restriction, capture options:
  <https://renderdoc.org/docs/how/how_capture_frame.html>
- Capture Dialog — child process hooking, global hook, capture options:
  <https://renderdoc.org/docs/window/capture_attach.html>
- Settings Window — global hook and injection settings:
  <https://renderdoc.org/docs/window/settings_window.html>
- D3D12 Support — NodeMask 0, non-portability:
  <https://renderdoc.org/docs/behind_scenes/d3d12_support.html>
- Python API, Capturing — `ExecuteAndInject`, `CaptureOptions.hookIntoChildren`, `TargetControl`:
  <https://renderdoc.org/docs/python_api/renderdoc/capturing.html>
- Python API, launching programs — Target Control message loop:
  <https://renderdoc.org/docs/python_api/in_depth/launching_programs.html>
- Steam wrapping, community method (led to the failed attempt, then the launcher-child approach):
  <http://peterhanshawart.blogspot.com/2019/07/renderdoc-and-steam-capturing-steam.html>
- Local prior art: `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md`,
  `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md`, `tools/rdc/README.md`.

The `TargetControl` path (`ExecuteAndInject` → `CreateTargetControl` → `TriggerCapture`) is implemented
in the same API and was verified present locally, but the shipped capture scripts use F12 because the
shim's `renderdoccmd capture` session keeps the capture template and the hotkey needs no second
process. If F12 ever becomes unreliable, `anno117_capture_host.py` (kept in the capture folder) is the
headless variant that follows `NewChild` idents and calls `TriggerCapture`.
