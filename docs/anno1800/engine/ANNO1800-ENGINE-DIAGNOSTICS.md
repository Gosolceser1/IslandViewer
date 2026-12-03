# Anno 1800 engine diagnostics: what the original executable can tell us

Scope: `Anno1800.exe` (Steam, build string in the log: "Anno7 Steam Goldmaster Win64 Release-Static v18.4.1412158"),
its DLLs, the user's `engine.ini`, and the log files the game writes. Read-only RE: Binary Ninja (view_3,
`tools\Anno1800.exe.bndb`, view re-selected before every batch) and Ghidra byte-scan xrefs/disasm (`tools\annore\ghidra.ps1`).

Address note: string VAs = file offset + 0x140000A00 (checked: `rdsdk::CLogger::TraceLastError` file 0x504D918 = VA
0x14504E318). Anno 117 findings are in `docs/anno117/engine/ANNO117-ENGINE-DIAGNOSTICS.md` and are not mixed in here.

Labels: PROVEN (read in code or seen in a real game log), INFERRED (reason given), UNKNOWN, NOT PRESENT (evidence given).
Retail state classes: ACTIVE (compiled in and runs in retail), DISABLED (compiled in, gate off in retail),
GATED (reachable only through a named ini key / switch / file), STRIPPED (string/stub only).

## Summary

| System | Location | Activation | Reachable in normal play? | Label |
|---|---|---|---|---|
| CLogger file log | ctor 0x14006C010, write 0x14006C490 (372 callers), TraceLastError 0x14006D710 (107 callers) | always; level/category filter in logger object (+0x28 mask, +0x94 level, default 7) | YES - ACTIVE (log files exist) | PROVEN |
| Severity levels (syslog 8) | table 0x145E64870 -> strings 0x14504E208..0x14504E278 | per call | NOTICE, ERROR seen in logs | PROVEN |
| OutputDebugString | IAT 0x159A44860/68 | only CRT and ThreadSafeQueue semaphore failure (0x14FA39EA0) | not used by CLogger | PROVEN |
| Graphics-debugger detection | 0x141D21A80, 0x141D457B0 | module present: renderdoc / PIX / Nsight / shim | only when such a tool is injected | PROVEN |
| RenderDoc load | ini `LoadRenderDocDLL` (string 0x1450FF6E0, read in 0x140A6F7A0) | engine.ini, user value false | GATED | PROVEN key / INFERRED effect |
| NVIDIA Aftermath crash report | 0x141C72F00 (`rd3d::CAftermath::CreateCrashReport`), caller 0x141CD1130 (Present failed) | only after DXGI Present failure and only if an Aftermath object exists | effectively NO - no Initialize/CreateContext import | PROVEN path / INFERRED inert |
| D3D12 breadcrumbs report | `rd3d::CBreadcrumbBuffer12::Report` 0x141D38060 via thunk 0x141D42260 (vtable 0x1451F3F80) | device+0x9500 non-null | UNKNOWN (no log line seen) | PROVEN gate / UNKNOWN state |
| D3D12 debug layer | no `D3D12GetDebugInterface` import or string | - | QueryInterface for ID3D12DebugCommandList1 fails in every log | NOT PRESENT (enable path) / PROVEN (probe) |
| RT format check | `rd3d::CEffectFilePass12::DebugCheckRenderTargetFormat` 0x141D4D2A0, called unconditionally at 0x141D4B5B7 | always | YES - ACTIVE | PROVEN |
| Minidump + UplayCrashReporter | `m_takeMinidump` reflected at 0x144042A80; Minidump::PrepareForWrite strings | crash path | UplayCrashReporter.exe not shipped in Bin\Win64 | INFERRED |
| Failure / test-data highlighting | engine.ini `Debugging` section, reader 0x140A6F7A0 | `EnableFailureHighlighting`, `EnableTestDataHighlighting` (false) | GATED | PROVEN key / UNKNOWN effect |
| DebugInfoServer | engine.ini `DebugInfoServerPort`=1800, `DebugInfoServerName` | config | UNKNOWN | UNKNOWN |
| Network (Storm) debug logs | `EnableDebugLogs` bool at settings+0x145, reader 0x140115B90; `rdnet::CStormLogger::OnLog` | network ini section | GATED | PROVEN key |
| Overdraw / debug-view shaders | `RTT_OVERDRAW`, `cbOverdraw`, `psOverdraw`, `cOverdrawVisualize`, `cDebugView`, `cbDebugPostEffect`, `cDebugTex`, "Transparent Debug" | UNKNOWN | UNKNOWN | INFERRED (strings) |
| ImGui | only render-graph name `imGuiSelectedTextureInUI` (sub_141C398E0); 1 imgui string in whole exe | - | NO | STRIPPED (INFERRED) |
| Cheat / debug overlay + TextSource debug commands | `DebugToggleCheatOverlay` key binding, ~100 `TextSources...Debug*` commands, `CDebugRenderManager` | input binding / Python-Lua text sources | UNKNOWN | INFERRED |
| Assert dialog | `SetEnableShowAssertDialog` refs 0x141221D8F, 0x1416B4D51 | UNKNOWN | UNKNOWN | UNKNOWN |
| Benchmark CSV | Documents\Anno 1800\benchmarks\*.csv | benchmark mode | YES (file exists) | PROVEN (output) |
| Memory stats | strings `MemoryPrivateUsage`, `VideoDedicatedVideoMemory`, `UseMemoryLimits`, `MemoryLimitsConfig` | UNKNOWN | UNKNOWN | INFERRED |
| PIX event markers (BeginEvent) | no WinPixEventRuntime.dll shipped, no PIX import | - | NO | NOT PRESENT (import/DLL) |
| CPU profiler | `ToggleGearPerfProfiler`, `ToggleProfiling` (sound), `startProfileStream` | debug text sources | UNKNOWN | INFERRED |

## 1. Logging (CLogger) - PROVEN, ACTIVE

- Source file: `D:\Projects\Anno7\Source\Components\RDSdk\Debugger\Logger.cpp` (0x14504E338).
- Constructor `sub_14006C010` (callers 0x1405237FC, 0x141F769F0): names the object "CLogger", sets `[+0x40]=0x46`,
  `[+0x94]=7` (level threshold = DEBUG index), category mask `[+0x28]=0x0FFFFFFFFFFFFFFF`, builds the path from
  `u"Logs"` (0x14504E290) and `u"LOGFILE"` (0x14504E2A8) via `sub_1400797B0`.
- Writer `sub_14006C490` (372 call sites, byte scan): tests the category mask (+0x28/+0x30) and level (+0x94/+0x98),
  stamps `strftime("%H:%M:%S")`, looks up the level name in table 0x145E64870 and formats `"[{}][{}][{}] {}"`
  (0x14504E2E0) / `"[{}][{}][{}] {}: {}"` (0x14504E2C8) = `[time][thread id][LEVEL] func: msg`.
- `rdsdk::CLogger::TraceLastError` `sub_14006D710` (107 callers): `"{} failed with error {}\n"` + Win32 message.
- Levels (syslog order, 0..7): EMERGENCY, ALERT, CRITICAL, ERROR, WARNING, NOTICE, INFO, DEBUG.
- Output: file only. `OutputDebugStringA/W` are referenced only at 0x14FA39F99/0x14FA39FA3 (semaphore creation failure in a
  "ThreadSafeQueue" ctor) and in CRT code 0x159A295B0; none from the logger.
- Live proof: `OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_<machine>_<date>.log` (and `Anno1800.real_LOGFILE_...`,
  the same writer when the exe was launched under that module name). Format matches exactly, e.g.
  `[17:28:05][33548][   NOTICE] rd3d::CDevice3D12::CreateDevice: Created DirectX12 device ...`.
  Two recent logs: 961 NOTICE, 84 ERROR, no WARNING/INFO/DEBUG lines.
- Module prefixes seen: rd3d (render), rdgs (game session), rdgc (client), rdsdk, rdto (ToolOne data), rdnet, rdui, rdps.
  Most frequent: `rd3d::CSession::ProcessResource` (528), `rd3d::CSession::LoadIsland` (264), `TraceLastError` (73).
- Category mask semantics and whether INFO/DEBUG calls exist: UNKNOWN (threshold 7 should let them through; none observed).

## 2. Assertions, errors, crash handling

- Present failure handler `sub_141CD1130`: writes `u"Present failed.\n"`, then either calls Aftermath
  `sub_141C72F00` (if `[this+0x78]` != 0) or walks 4 device lists via vfunc +0x270, then shows a message box
  `"DirectX Error" / "An unexpected DirectX error occurred."` - PROVEN.
- Aftermath `sub_141C72F00` (`Aftermath.cpp`, 0x1451E9360): returns immediately if `arg1[1]` is null; otherwise builds
  "Aftermath status report:", per-context state strings, device status and page-fault info (VA, heap, format). Imports
  only `GFSDK_Aftermath_GetData/GetDeviceStatus/GetPageFaultInformation` (IAT 0x1462943C0..D0); no `DX12_Initialize` or
  `CreateContextHandle` import or string in the exe -> contexts can not be created, so the report is INFERRED inert.
  `GFSDK_Aftermath_Lib.x64.dll` is shipped and statically imported.
- Minidump/crash reporter (Ubisoft lib): "Minidump::PrepareForWrite: Writing minidump to %s", `minidumppath`,
  `minidumpflags`, `m_takeMinidump` (reflection at 0x144042A80), `UplayCrashReporter.exe -ucr_report_filename %s -ucr_hash %s`.
  `dbghelp.dll`/`dbgcore.dll` shipped. `UplayCrashReporter.exe` not in Bin\Win64; install `logs\client_crash_reporter.txt`
  is empty. INFERRED: compiled in, reporting path cannot launch.
- `CrashAnalyzerInterface::AnalyzePrologue: Quitting analysis ... debugger is present` - IsDebuggerPresent IAT 0x159A44798
  referenced only from 0x159A295B0; INFERRED.
- Assert dialog: `SetEnableShowAssertDialog` (0x14515A9E0) refs in 0x14120DFB0 and 0x1416B4840 (text-source binding
  tables). Assert macro output: UNKNOWN. OpenSSL `assertion failed:` strings are library code, not engine.

## 3. File/archive loading diagnostics - PROVEN, ACTIVE

Logged via `TraceLastError`: `Failed to open file data/shaders/fx/terrain_tundra.fx failed with error 3` (seen in log);
`rd3d::CShaderManager::InitDirectories` prints effect root and precompiled shader path; `rdto::CToolOneDataLoader::FinalizeLoad`.

## 4. Resource lifetime / session diagnostics - PROVEN, ACTIVE

Log lines from `rd3d::CSession::ProcessResource`, `rd3d::CSession::LoadIsland`, `rd3d::CSession::DoFinalizeLoading`,
`rdgs::CSessionLoaderJob::{StartLoading,Execute,PublishSession}`, `rd3d::CRenderInterface::ProcessSessionCreate(Terrain)`,
`rd3d::CTexture12::CreateViews`, `rd3d::CSessionManager::CreateSession`.

## 5. Memory diagnostics - INFERRED

Strings `TotalMemory:`, `MemoryPrivateUsage`, `MemoryWorkingSet`, `VideoDedicatedVideoMemory`, `SetMemoryDebugBreakContext`,
`SetMemoryDebugBreakType`, `UseMemoryLimits`, `MemoryLimitsConfig`. Readers not traced: UNKNOWN reachability.

## 6. CPU profiling / timing - INFERRED

`ToggleGearPerfProfiler`, `ToggleCollectDebugTimestamps`, `startProfileStream/stopProfileStream`, `SetUIProfilingSceneNameFilter`,
`Phoenix::Profile`. Benchmark CSV output proven by the file `benchmarks\anno1800_benchmark_dx12_*.csv`.

## 7. GPU markers / GPU error checks

- PIX: no `WinPixEventRuntime.dll` shipped, no PIX import; `WinPixCaptureExperiment.dll` only as a detection string -
  NOT PRESENT as event runtime.
- Tool detection `sub_141D21A80` / `sub_141D457B0` (PROVEN): GetModuleHandle-style checks for `WinPixCaptureExperiment.dll`(1),
  `renderdoc.dll`(2), `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`(4), `shimd3d64.dll`/`shimd3d12_64.dll`(5).
- Debug layer: every command list logs `rd3d::CCommandList12::Create: Failed querying ID3D12DebugCommandList1!` (21x per run) -
  the probe runs, the layer is never enabled (no `D3D12GetDebugInterface`, no `EnableDRED`/`GPUValidation` key in 1800).
- `rd3d::CBreadcrumbBuffer12::Report` (`BreadcrumbBuffer12.cpp`): thunk 0x141D42260 = `if (device[0x9500]) Report()`.
- `DebugCheckRenderTargetFormat` 0x141D4D2A0: called unconditionally from 0x141D4B4B0 after binding the pass.

## 8. Visualization modes - INFERRED (strings only)

Render: `RTT_OVERDRAW`, `cbOverdraw`/`psOverdraw`/`cOverdrawVisualize`, `cDebugView`, `cbDebugPostEffect`, `cDebugTex`,
"Transparent Debug", `imGuiSelectedTextureInUI`. Gameplay: `ToggleRiverDebugDraw`, `SetToggleGridDebugDraw`,
`ToggleLOSDebugView`, `ToggleAttackDebugView`, `SetEnableDebugDrawPicking`, `SetToggleDebugVisualization`,
feedback `SetDebugRenderMode`. Underwater builder debug view 0x141EC1E80 (obj+0x1E0 bit 0; from earlier work).

## 9. Console / debug commands / overlays - INFERRED

`DebugToggleCheatOverlay`, `DebugToggleCheatOverlayAlternative`, `DebugCheatOverlayFavouritesToggle`, `DebugToggleHideUI`
in the embedded default key-binding JSON (0x1454D3050 region); `ToggleInGameDebugCheatPage`, `ToggleDebugUI`,
`CDebugRenderManagerTextSource`, `ExecuteDebugCommand`, `ConsoleDebug`. Gate: UNKNOWN. ImGui: only one string -> STRIPPED (INFERRED).

## 10. Config keys (engine.ini, `OneDrive\Documents\Anno 1800\config\engine.ini`)

| Key | Section | Reader | User value |
|---|---|---|---|
| LoadRenderDocDLL | root | 0x140A6F7A0 (ref 0x140A6F8BD) | false |
| EnableFailureHighlighting, FailureConfigFileName, FailureTextureFileName | Debugging | 0x140A6F7A0 (ref 0x140A701F9 for "Debugging") | false, data/graphics/effects/failure/... |
| EnableTestDataHighlighting, TestData* | Debugging | same | false |
| EnableFindHardcodedStringMode, GetTextsFromToolOne | Debugging | same | false |
| DebugInfoServerPort / DebugInfoServerName | Debugging | same | 1800 / "Anno 7" |
| PauseCallInThreadDuringLoading, DisableInputWhenClientIsNotFocused | Debugging | same | true / false |
| EnableDebugLogs (+ OutputFilePath, BufferSize, FlushBufferPeriodMS) | network/Storm | 0x140115B90 (field +0x145) | not in user ini |

No command-line switch for diagnostics found (`-debug` at file 0x4EFDDA8 belongs to the speech-to-text library).

## DLLs (Bin\Win64)

| DLL | Diagnostic? | Loaded by exe |
|---|---|---|
| GFSDK_Aftermath_Lib.x64.dll | yes (NVIDIA Aftermath) | static import (3 Get* functions only) |
| dbghelp.dll, dbgcore.dll | yes (minidump) | `MiniDumpWriteDump` string; INFERRED dynamic |
| amd_ags_x64.dll | GPU vendor services | yes; log "Failed initializing AMD GPU Services (return code 6)" |
| d3dcompiler_47, dxcompiler, dxil | shader compile | - |
| others (bink, cef, python35, steam, upc) | no | - |

No WinPixEventRuntime, no RenderDoc, no crash reporter exe shipped.

## Activation map

| Diagnostic | Gate | Who sets it | Retail state |
|---|---|---|---|
| CLogger file | category mask +0x28, level +0x94 | ctor 0x14006C010 (mask all, level 7) | ACTIVE |
| TraceLastError | none | - | ACTIVE |
| RT format check | none | - | ACTIVE |
| Breadcrumb report | device+0x9500 != 0 | UNKNOWN | UNKNOWN |
| Aftermath report | Present failure + `[this+0x78]` + context handles | no init import | DISABLED (INFERRED) |
| RenderDoc | `LoadRenderDocDLL` | engine.ini | GATED, off |
| Failure/test-data highlight | `EnableFailureHighlighting` / `EnableTestDataHighlighting` | engine.ini | GATED, off |
| Storm debug logs | `EnableDebugLogs` (+0x145) | network config | GATED, off |
| Debug layer | none (never enabled) | - | NOT PRESENT |
| PIX events | - | - | NOT PRESENT |
| ImGui | - | - | STRIPPED (INFERRED) |
| Cheat overlay / debug text sources | UNKNOWN | UNKNOWN | UNKNOWN |

## Useful for our viewer's debugger (suggestions only)

- Mirror the CLogger line format `[HH:MM:SS][tid][   LEVEL] module::Class::Func: msg` and the 8 syslog levels, so our
  log can be diffed against `Anno1800_LOGFILE_*.log`.
- Mirror the engine's own failure messages: `TraceLastError` "{} failed with error {}", `CSession::ProcessResource`
  / `LoadIsland` lines, `CShaderManager::InitDirectories` paths - compare resource order with a real game log.
- Port the `DebugCheckRenderTargetFormat` idea as a check (format of bound RT vs pass expectation), with the engine's name.
- Overdraw / `cDebugView` visualization exist as shader constants in the shipped .fxo; can be driven once their
  shader bindings are traced (not yet).
- Graphics-tool detection list (renderdoc/PIX/Nsight) explains behaviour differences under capture tools.
