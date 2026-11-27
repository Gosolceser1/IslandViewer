# Debugger / logging audit - 2026-11-06

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Purpose: describe the current logging and debugging surface of `IslandEditor.Viewer` exactly as
implemented, list what it cannot answer today, and propose concrete enhancements. Every claim is
tied to a file and line in `src/`.

## 0. Summary

The viewer has a **good text log and a weak debugger**.

> **Implementation status (2026-11-06, later the same day).** P0 items 1, 2 (device layer + queue),
> 6 (stage scopes) and 7 (crash handler) are implemented, plus the log-quality items from the
> follow-up review:
> - `Console.WriteLine` in the viewer now reaches `Log` through a namespace shim and writes
>   `events.jsonl`, `run.json` and `summary.json` (counts per kind, per key, per omission code and
>   stage totals) under `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\` (`--no-event-log`
>   disables it); keys are `file:member:hash(template)`.
> - Every omission/missing line carries a stable code (`RO-WATER`, `RO-SHADOW`, `RO-ATMOSPHERE`,
>   `RO-TINT`, `NF-TINT`, ...) and a confidence field in the JSONL; a batch can group by code.
> - Repeated engine gaps are aggregated: the skinned-mesh lines are one line with a count, and the
>   tint page gaps are one line plus a per-level `found/drawn/missing` table.
> - `placement transform: scale missing N` is a NOTICE with the engine default named, not an ERROR;
>   a malformed value lists the placement GUIDs.
> - The near grid now honours the 600,000 **vertex** budget (597,529 vertices) and prints the cell
>   derivation; a value pinned on the eye-adaptation clamp is flagged.
> - `Log.Time("stage")` scopes exist; the tint atlas and material arrays emit stage events and a
>   `timing   run summary` footer, sorted slowest first with each stage's share.
> - `Log.Defaulted` (engine defaults at Notice), `Log.Metric` (summary numbers, auto-flags a value
>   on a bound), `Log.Check` (invariants, failure listed in the summary), `Log.Output` (SHA-256 of
>   the screenshot) and `Log.SetResult`; `Log.BeginIsland` resets per island.
> - Repeated omission/not-found lines are capped per key (default 3) with a `collapse suppressed N`
>   footer; errors are never suppressed and the JSONL keeps every record. Informational tables are
>   not capped.
> - `summary.json` carries result, wall time, metrics, failed invariants, output hashes, counts by
>   kind/code/confidence, the stage table and per-key samples; `run.json` carries OS, viewer
>   version, commit (`ISLANDEDITOR_COMMIT`), core count and `SetRunInfo` fields (GPU, ...).
> - The uncovered terrain tiles are classified against the island's height field (water/shoreline
>   vs missing ground vs outside the field) instead of being left as an open question.
> - `--debug-device` enables the D3D12 debug layer, creates the DXGI factory with the debug flag and
>   drains `ID3D12InfoQueue` as `d3d12:<MessageID>` lines. **On this machine the debug layer cannot
>   create a device** (`DXGI_ERROR_DEVICE_RESET` on the RTX 4090 / current driver), so the flag
>   prints the reason and exits 2 rather than reporting a validation pass.
> - `--debug-views <dir>` writes the tint atlas, material-ID map, GritMap2 coverage and height field
>   as PNGs next to the beauty shot, projected from the buffers the run already built.
> - A crash writes `crash-<session>.log` with the exception, CLI and last entries.
> Still open: GPU timestamps (P0 3), frame snapshot (P1 4), pick (P1 5), cross-island material cache
> (P1 5), RenderDoc (P2 8).

What exists:
- an engine-format log (console + file + `OutputDebugStringA`) with 8 severity levels,
- an in-window log overlay with counts, filtering and pause,
- a set of diagnostic CLI switches (`--probe`, `--trace-reader`, `--dump-props`, `--dump-tint`,
  `--dump-lut`, `--stream-*`, `--failure-markers`, `--bake-edge`, `--software`),
- a reader provenance trace (`ReaderTrace`),
- a provenance ledger (`RenderProvenance`) that the viewer declares into but never flushes,
- Core-side structured diagnostics (`DiagnosticsLog`, `StreamingLog`) that the viewer does not use.

What is missing, and what this document proposes:
1. a **structured event log** (JSONL) next to the text log,
2. the **D3D12 debug layer + InfoQueue** (validation messages are currently invisible),
3. **GPU timestamp queries** per pass (the overlay's `frame ms` is CPU time),
4. a **frame/state snapshot** (camera, visible instances, bound textures, constants) as JSON,
5. **pick/inspect** (what is under this pixel / cursor),
6. **stage timings** for every loader stage, not just the material arrays,
7. a **crash handler** that preserves the last lines and state,
8. optional **RenderDoc/PIX** capture integration.

## 1. Inventory

| component | file | what it does | output |
|---|---|---|---|
| `DebugLog` | `src/IslandEditor.Viewer/Logging/DebugLog.cs:127` | engine-format log, 2048-entry ring, dedupe, colour, file sink, `OutputDebugStringA` | console, `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<machine>_<ts>.log`, debugger |
| `LogEntry` | `DebugLog.cs:64` | one line: time, thread id, level, kind, module, source, text, repeat count | overlay + sinks |
| `LogLevel` (viewer) | `DebugLog.cs:21` | 8 engine severities `EMERGENCY..DEBUG`, strings from `0x145e64870` | level field |
| `LogKind` (viewer) | `DebugLog.cs:42` | `Info/Ok/Omission/NotFound/Error`, used for colour and filtering | overlay |
| `LogModule` (viewer) | `DebugLog.cs:54` | `rd3d/rdsdk/rdui/rdgs/rdto/rdgc/rdnet` | module field |
| prefix attribution | `DebugLog.cs:510` | maps the first word of a `Console.WriteLine` to module/class | log line |
| kind classification | `DebugLog.cs:536` | `StartsWith("RenderOmission")` -> Omission, `"NOT FOUND"` -> NotFound, `"PASS"`/`" OK"` -> Ok | overlay counts |
| file sink | `DebugLog.cs:355` | engine-style file name, UTF-8, autoflush | log file |
| console sink | `DebugLog.cs:235` | own console window when interactive, ANSI colour, virtual-terminal enable | console |
| noise filter | `DebugLog.cs:551` | drops FileDB library chatter (`BBDocument`, `BB Document`) | console |
| overlay | `Dx12Viewer.cs:1944`, `:4206` | fps, CPU frame ms, draw/cull counts, resident MiB, camera, counts, file name, key help, last N lines | window |
| overlay draw | `Dx12Viewer.cs:4178` | text atlas + quads, rebuilds on version change or 4 Hz | window |
| `ReaderTrace` | `src/IslandEditor.Core/Common/ReaderTrace.cs:19` | `--trace-reader`: every decoded field with document, node path, raw bytes, value | console |
| `Probe` | `src/IslandEditor.Viewer/App/Probe.cs` | `--probe`: rd3d nodes, mesh page stats, packed field ranges | console |
| `FailureMarkers` | `src/IslandEditor.Viewer/Rendering/FailureMarkers.cs:234` | `--failure-markers`: draws the engine's `failure_config.cfg` mesh where the scene failed | window |
| `RenderProvenance` | `src/IslandEditor.Core/Data/RenderProvenance.cs:35` | ledger of Game/Profile/Budget/Constant values, collision detection, `WriteReport` | `provenance.md/.json` **if hooked** |
| `DiagnosticsLog` | `src/IslandEditor.Core/Common/DiagnosticsLog.cs:13` | scoped timings, categories, issue list, PASS/WARN/FAIL, JSON | session folder **Core only** |
| `StreamingLog` | `src/IslandEditor.Core/Common/StreamingLog.cs:22` | per-request JSONL, outcome counters, slow reads | `streaming.jsonl` **Core only** |
| screenshot sidecar | `src/IslandEditor.Viewer/App/ViewerApp.cs:181` | writes `<png>.log` with the stats line | next to the screenshot |
| window placement | `src/IslandEditor.Viewer/Window/Win32Window.cs:502` | saves the window rect | `%LOCALAPPDATA%\IslandEditor\...` |

### Log format

```
[HH:MM:SS][threadId][   NOTICE] rd3d::CIslandViewer::Load: terrain  near grid 602,176 vertex/vertices ...
```

- time: local, seconds only (`LogEntry.Format`, `DebugLog.cs:104`),
- thread id: native `GetCurrentThreadId` (`DebugLog.cs:391`),
- level: right-aligned in 9 characters (`DebugLog.cs:225`),
- module and class: viewer's own `CIslandViewer::Load/Render/Configure/Input`, never an engine class
  it did not emit (`DebugLog.cs:497`),
- repeats: consecutive identical lines collapse to ` (xN)` in the panel only; the file gets every
  line.

Threshold defaults to `Info` (`DebugLog.cs:152`), i.e. `DEBUG` is filtered.

### Interactive keys

`ViewerApp.cs:144` and `Dx12Viewer.cs:4257`: F1 hide log, F2 all/failures, F3 module filter,
PgUp/PgDn scroll, Space pause, C clear, F11 fullscreen, V vsync, Esc quit. Camera: left-drag orbit,
right/middle-drag pan, wheel zoom, WASD pan, Q/E zoom, R reset, double-click focus.

## 2. What the log cannot answer today

Concrete questions the current tooling cannot answer without adding prints and rebuilding:

1. **Which pass cost the frame time?** `_frameMs` is CPU time between two stopwatches; there are no
   GPU timestamps and no per-pass CPU timings.
2. **Did the device reject anything?** No `D3D12GetDebugInterface`, no `EnableDebugLayer`, no
   `ID3D12InfoQueue` drain. A validation error is silent unless it crashes.
3. **Why is the frame black?** There is no frame/state dump: camera, visible instance count,
   bound SRVs, constants and pass order are only visible as text lines, not as a diffable snapshot.
4. **What is at pixel (x, y)?** No readback of the picking buffer, no instance-id buffer, no
   material-id view. `Dx12Viewer.OnDoubleClick` only does a terrain ray cast.
5. **Which texture did this material sample?** The loader prints the resolved path once; the frame
   does not record bindings.
6. **Why did the tint atlas take 27 s?** Only a start line and an end line exist
   (`TintAtlas.cs`), no stage breakdown (allocation, neutral fill, page reads, decode, composite,
   upload).
7. **Which island/run is this line from?** `SessionId` exists but is only in the overlay title, not
   in the text log or the file name.
8. **Is an omission new?** Omissions are string prefixes, not typed events, so a tool cannot count
   them per key or diff two runs.
9. **Did the reader substitute a value?** Only with `--trace-reader`, which prints every field and
   is far too verbose for a normal run.
10. **What did the process do before it died?** There is no crash handler; an unhandled exception
    prints and exits, and the file sink may be missing the last buffered line.

## 3. Measured weaknesses (evidence)

- **Stage timing exists for one stage only.** `Dx12Viewer.cs` prints
  `timing material arrays: resample 3687 ms, arrays+upload 1183 ms` (added 2026-11-06). The tint
  atlas, terrain build, normals, props and device creation have no equivalent. A 384 WS run spends
  **27 s** between the tint start line and the atlas summary with no intermediate output.
- **Severity is inferred from message text.** `Classify` (`DebugLog.cs:536`) and `Attribute`
  (`DebugLog.cs:510`) parse the first word. Renaming a message changes its severity and its module
  silently; there is no compiler check.
- **Two logging stacks.** Core has `DiagnosticsLog` (scopes, categories, issues, JSON) and
  `StreamingLog` (JSONL), but `IslandEditor.Viewer` references neither: the viewer only uses
  `DebugLog` and `Console.WriteLine`. Measured: `DiagnosticsLog.` appears in 7 Core files and 0
  viewer files; `StreamingLog.` in 1 file (its own).
- **`RenderProvenance` is declared but never flushed by the viewer.** `Terrain.cs` calls
  `DeclareGame` 11 times; `BeginScene` and `WriteReport` have **0 call sites** in `src`, so no
  `provenance.md/.json` is produced by a viewer run. The rule "every value proves its source" is
  therefore only in the text log.
- **No device validation.** `D3D12GetDebugInterface` / `ID3D12Debug` / `InfoQueue` appear nowhere
  in `src`; the engine ini's `LoadRenderDocDLL` is parsed (`EngineIni.cs:219`) but never used.
- **No GPU timing.** `QueryHeap`/`Timestamp` appear nowhere in `src`.
- **No frame capture.** No RenderDoc API, no PIX markers, no `BeginEvent`/`EndEvent`.
- **The overlay shows counts, not causes.** It prints totals (notices/warnings/errors/omissions/
  not found) and the last lines; it cannot filter by kind, jump to the emitting file, or diff runs.
- **Screenshot sidecar is one line.** `ViewerApp.Report` writes the stats line plus the path; it
  does not write the run log, the island name, the camera or the build.

## 4. Enhancement proposals

Ranked by value for this project (a headless-capable DX12 island renderer driven from the CLI and
verified by population runs).

### P0 - make failures visible

1. **Structured event log (JSONL) next to the text log.**
   One record per line: `{ts, session, island, frame, level, kind, module, source, key, text,
   path, bytes, ms}`. Keep `Console.WriteLine` working, but route the render path through
   `Log.Info/Omission/NotFound(key, text, evidence)` so kind and key are typed, not parsed.
   Benefit: `jq`-able runs, per-key omission counts, run-to-run diffs, and the population scripts
   stop regex-matching human text.

2. **D3D12 debug layer + InfoQueue (`--debug-device`).**
   Enable `D3D12GetDebugInterface`, `EnableDebugLayer`, attach `ID3D12InfoQueue`, drain messages
   after each submit with severity/ID/description, and print them as `ERROR`/`WARNING` with the
   `D3D12_MESSAGE_ID`. Without this, a bad descriptor or barrier is invisible.

3. **GPU timestamp queries per pass.**
   One `QueryHeap` of `TIMESTAMP` pairs around terrain, tint composite, props, shadow, water, sky,
   post; resolve to a buffer, read back every N frames, print `gpu <pass> <ms>` and show the sum in
   the overlay. This is the only way to answer "which pass cost the frame".

### P1 - make state inspectable

4. **Frame snapshot (`--dump-frame <path.json>`).**
   Camera, projection, viewport, island name, visible instance count, per-model draw ranges, bound
   SRV paths, material-array edges, tint level, pass order and the last 100 log events. A JSON diff
   between two runs replaces "look at the screenshot".

5. **Pick / inspect (`--pick x,y`, and click in the window).**
   Read back a picking target (instance id + material id + depth) and print the instance's cfg,
   mesh, material and texture paths, plus the world position and the covering terrain material.

6. **Stage scopes everywhere.**
   A `using (Log.Stage("tint.atlas")) { ... }` around allocation, neutral fill, page reads, decode,
   composite and upload, printed as one line per stage. The 27 s tint gap becomes five numbers.

7. **Crash handler.**
   `AppDomain.UnhandledException` + `TaskScheduler.UnobservedTaskException`: write
   `crash-<session>.log` with the exception, the last 200 log lines, the CLI options and the island
   name; flush the file sink first.

### P2 - make it a debugger

8. **RenderDoc / PIX integration.**
   Load `renderdoc.dll` when `--capture` is passed (the engine ini already has the switch), expose
   `StartFrameCapture`/`EndFrameCapture`, and emit PIX `BeginEvent`/`EndEvent` around each pass so a
   capture is readable by pass name.

9. **Log query tool.**
   `islandlog --grep <key> --count --diff <runA> <runB>` over the JSONL: omission counts per key,
   new/removed failures, per-stage timings. This is what the population scripts should consume.

10. **Deterministic replay.**
    Fix time-of-day, camera, RNG seed and frame index from the CLI, so a pixel diff between two
    builds is meaningful.

### Suggested shape

```
Log.Info(key, text)                 -> console + file + jsonl + overlay
Log.Omission(key, text, evidence)   -> same, kind=omission, counted per key
Log.NotFound(key, text, evidence)   -> same, kind=notfound
using (Log.Stage("tint.composite")) -> jsonl {stage, ms}
RenderProvenance.DeclareGame(...)   -> jsonl {kind=game, key, value, source}
```

`--debug` umbrella: `--debug` = debug layer + stage timings + JSONL + frame snapshot on exit.
Keep the current flags working.

## 5. Questions for Claude

1. What is the highest-value first step for a DX12 renderer with no UI: device validation, GPU
   timings, or state snapshot?
2. How would you make `RenderOmission` machine-checkable without rewriting the ~200
   `Console.WriteLine` call sites (source generator? regex codemod? a wrapper with
   `[CallerFilePath]`)?
3. Is a JSONL event log enough, or is an in-process event bus (ETW/`EventSource`) better for a
   viewer that also runs headless?
4. How should the population scripts consume the log: JSONL diffing, or a SQLite run database?
5. What would a minimal but genuinely useful "frame debugger" look like here: pass timings +
   bound resources + a picking readback, or a full capture integration?

## 6. Reproduction

```powershell
$game   = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$viewer = "src\IslandEditor.Viewer\bin\Debug\net10.0\IslandViewer.dll"

dotnet $viewer $game moderate_l_01 --screenshot frame.png --size 1280x720
dotnet $viewer $game moderate_l_01 --dump-props
dotnet $viewer $game moderate_l_01 --probe
dotnet $viewer $game moderate_l_01 --trace-reader --dump-props
dotnet $viewer $game moderate_l_01 --dump-tint out.dds
dotnet $viewer $game moderate_l_01 --dump-lut
dotnet $viewer $game moderate_l_01 --failure-markers --screenshot fail.png
dotnet $viewer $game moderate_l_01 --stream-shots shots --stream-walk 4
```

Log file: `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<machine>_<yyyy-MM-dd-HH-mm-ss>.log`.
