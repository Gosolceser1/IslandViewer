# Ghidra workflow used for Anno 1800

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Docs read from the installed 12.2 distribution (`tools\ghidra_12.2_PUBLIC`); this repository's own
setup and Ghidra rules are in `docs\anno1800\process\BUILD.md` and the "Ghidra projects" section of `AGENTS.md`:

- `support/analyzeHeadlessREADME.html`
- `Ghidra/Features/MicrosoftCodeAnalyzer/ghidra_scripts/RunRttiAnalyzerScript.java`
- `Ghidra/Features/MicrosoftCodeAnalyzer/ghidra_scripts/FixUpRttiAnalysisScript.java`
- `Ghidra/Features/Decompiler/ghidra_scripts/RecoverClassesFromRTTIScript.java`
- `Ghidra/Features/Base/ghidra_scripts/DemangleAllScript.java`
- `Ghidra/Features/Base/ghidra_scripts/FindUndefinedFunctionsScript.java`
- `Ghidra/Features/Base/ghidra_scripts/FindInstructionsNotInsideFunctionScript.java`
- `Ghidra/Features/Base/ghidra_scripts/ExportFunctionInfoScript.java`
- `Ghidra/Features/BSim/README.md`
- `Ghidra/Features/PyGhidra/README.md`

## What Ghidra actually offers

| Capability | Tool / mode | Use here |
|---|---|---|
| Headless import/process | `support/analyzeHeadless` | open the 430 MB PE without the GUI |
| Full auto-analysis | default `-import` / `-process` (omit `-noanalysis`) | the proper disassembly/function pass |
| Analysis timeout | `-analysisTimeoutPerFile <s>` | cap a pathological pass |
| CPU control | `-max-cpu <n>` | use the machine |
| Pre/post scripts | `-preScript`, `-postScript` | run analyzers, dump results |
| Read-only processing | `-readOnly` | inspect without saving |
| Script args | `getScriptArgs()` | pass file paths/addresses |
| Interactive answers | `<Script>.properties` + `-propertiesPath` | drive `askXxx()` headlessly |
| RTTI recovery | `RunRttiAnalyzerScript` + `RecoverClassesFromRTTIScript` | classes/vftables from `. ?AV` |
| RTTI repair | `FixUpRttiAnalysisScript` | fix vftable/class structures |
| Demangling | `DemangleAllScript` | MSVC names |
| Function ID / BSim | FID databases, BSim | identify statically linked libraries |
| Decompiler | `DecompInterface` | C output, parameter ID |
| Data Type Manager | structures/unions/arrays | recover `CRenderEngine` fields |
| Graph/call trees | `PrintFunctionCallTreesScript`, GraphAST | call graph |
| Version tracking / diff | Version Tracking, `CompareAnalysisScript` | compare builds |
| Debugger / P-code | Debugger, `PCode` | runtime/emulation |
| PyGhidra | `support/pyghidraRun` | CPython scripting |
| Ghidra Server | shared project | team analysis |

## The documented headless loop

```text
analyzeHeadless <projectDir> <projectName> \
  -import <binary> \
  -max-cpu 8 \
  -scriptPath <scripts> \
  -postScript Stats2.java
```

`-analysisTimeoutPerFile` is a **timeout in seconds**, not a switch. `0` means *zero seconds*, i.e. an
immediate timeout; omit it for no timeout, or use a large value such as `86400`.

For an existing project:

```text
analyzeHeadless <projectDir> <projectName> \
  -process <program> \
  -scriptPath <scripts> \
  -postScript <script>.java
```

`-preScript` runs **before** analysis and can call `enableHeadlessAnalysis(true)`; `-postScript`
runs after. `-noanalysis` suppresses the auto pass. `-readOnly` discards changes.

## Why the first pass looked manual

The pre-existing project (`ghproj_isl`) has 213,155 functions but only 258,297 instructions — most
functions are one-byte placeholders. The RTTI analyzer was not part of that run, and
`RecoverClassesFromRTTIScript` says:

> The program has not been analyzed. Please run auto-analysis and make sure the RTTI analyzer is
> one of the analyzers enabled.

So the manual find-string → create-function → decompile loop was a **repair** for a broken
analysis, not the normal workflow. The correct workflow is full auto-analysis plus the
RTTI/class-recovery scripts, then `ghidra.ps1` for queries.

## Current run

The full project `ghproj` is the real analysis:

```
FUNCTIONS_TOTAL=272473
FUNCTIONS_NONEXTERNAL=272338
SYMBOLS=342095
DEFINED_DATA=2281106
DEFINED_STRINGS=67511
INSTRUCTIONS=37889831
```

`Decomp.java` on `ghproj` now resolves string literals and produces readable C, e.g.:

```c
iVar5 = D3D12CreateDevice(plVar6,0xc000,&DAT_1451f5840,&plStackX_8);
*(char **)(lVar8 + 0xa0) = "rd3d::CDevice3D12::CreateDevice";
```

`CRenderEngine::Create` now shows the settings selection:

```c
pwVar14 = L"data/config/engine/enginesettings/default.xml";
if ((bVar1 & 2) != 0) {
    pwVar14 = L"data/config/engine/enginesettings/extended.xml";
}
uVar19 = FUN_140051850(&uStack_48,pwVar14);
FUN_141c35170(uVar19,&uStack_48);
```

### RTTI result

The binary contains 28,122 `.?AV` strings, but they are **short IDs** (`.?AVBAB`, `.?AVBAC`,
`.?AVBAD`, ...), not standard MSVC type names. `RunRttiAnalyzerScript` does not find the common
`type_info` vftable, and `RecoverClassesFromRTTIScript` reports:

```
This program does not contain RTTI.
```

`MarkAnalyzed` sets the Ghidra analysis flag (`before=false`, `after=true`), but that does not create
RTTI. So class recovery has to use constructor/vtable analysis, which is what the manual pass did.
The full project still makes the decompilation clean and fast; it just cannot supply RTTI names.


## What we already got from the manual repair

- `CDevice3D12::CreateDevice` calls `D3D12CreateDevice(adapter, 0xC000, ...)` (FL 12.0).
- `CRenderEngine::Create`, `TestDevice`, `BeginFrame`, `DefineRenderPassIO` bodies.
- `CEngineSettings` vtable `0x1451f1968` (0x1b8-byte object, ctor `0x141c34cd0`); the real
  `CRenderEngine` is 0x410 bytes, ctor `0x141c376e0`, vtable `0x1451f5638` (device type 0) /
  `0x1451f3fb8` (device type 1), created in `CRenderInterface::CreateEngine` `0x141c43a10`.
  The engine owns 40 manager slots (`+0xf0..+0x230`) and 26 renderer slots (`+0x230..+0x300`).
- Renderer pass IDs → vtables (water/SSAO/sprite/shadow/probegrid/misc/ambient/cloth).
- Full `rd3d` method/message map (128 entries) and render-target/material/vertex-layout lists.
- `CSessionTerrain` height/tint/grit/slush textures and vegetate mask.
- `CTerrainIsland::SerializeBinary` fields, including `Deltas/Downsampled/QuantBits/ScaleFactor`.

These are real results; the fresh analysis will make them faster and complete rather than replacing
them.

## Tooling warning: `anno1800_strings.txt` is incomplete

`C:\Users\vadim\AppData\Local\Temp\opencode\anno1800_strings.txt` is a **partial** ASCII extraction.
It is missing most of the engine-config keys. Direct byte scans of the EXE find them all:

| key | ascii | utf16 |
|---|---:|---:|
| `VSYNC` | 1 | 0 |
| `QualitySetting` | 2 | 0 |
| `Anti-Aliasing` | 1 | 0 |
| `SMAA` | 2 | 0 |
| `ViewDistance` | 5 | 1 |
| `ScreenXSize` | 1 | 0 |
| `FullscreenType` | 1 | 0 |
| `RefreshRate` | 1 | 0 |
| `Gamma` | 4 | 1 |
| `LightBoundToCamera` | 2 | 0 |
| `FSRUpscaling` | 1 | 0 |
| `FeedbackQualityLevel` | 1 | 0 |
| `DisableTMMU` | 1 | 0 |
| `EnableAnimationPruning` | 1 | 0 |
| `EnablePropLoading` | 1 | 0 |
| `DeviceType` | 2 | 0 |
| `PreferLocalFiles` | 1 | 0 |
| `InitFileVersion` | 1 | 0 |
| `DebugInfoServerName` | 1 | 0 |

Rule: **never** conclude "not in the binary" from the strings file. Use `ghidra.ps1 xref <term>`
(scans the program's defined strings) or a direct byte scan of the EXE in both encodings. The same applies to `IslandBaseTexture`,
which is UTF-16 and returns `(no hits)` to an ASCII scan.
