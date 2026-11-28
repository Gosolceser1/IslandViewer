# third_party — vendored build inputs

These files are **tracked on purpose**. Every project in this repository resolves at least one of
them through a `HintPath`, so a fresh clone must be able to build offline. They are libraries, not
game assets: no shipped game data lives here.

Versions below are the values in the files' own version resource (`(Get-Item <file>).VersionInfo`),
not a hand-typed label. If you replace a binary, update this table in the same commit and re-run the
build and test gates.

| file(s) | version | used by | source / license |
|---|---|---|---|
| `AnnoMods.BBDom.dll` | 3.0.1 | `IslandEditor.Formats`, `IslandEditor.Sequence`, tests | AnnoMods.BBDom (open source); the FileDB/BBDom reader. **Do not modify** (see `AGENTS.md`). |
| `Vortice.Direct3D12.dll`, `Vortice.DXGI.dll`, `Vortice.Dxc.dll`, `Vortice.DirectX.dll` | 3.8.3 | `IslandEditor.Viewer`, tests | [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows), MIT |
| `Vortice.Mathematics.dll` | 2.1.0 | `IslandEditor.Viewer` (transitive from Vortice) | Vortice.Windows, MIT |
| `SharpGen.Runtime.dll`, `SharpGen.Runtime.COM.dll` | 2.4.2 | `IslandEditor.Viewer` (Vortice dependency) | [SharpGenTools](https://github.com/SharpGenTools/SharpGenTools), MIT |
| `dxcompiler.dll`, `dxil.dll` | 1.9.2609.5 | `IslandEditor.Viewer` — copied next to the executable, used by the DirectXShaderCompiler path | Microsoft DirectXShaderCompiler, LLVM/MIT |
| `D3D12AgilitySDK/1.620.1/D3D12Core.dll` | 1.620.1.0 | `IslandEditor.Viewer` — copied to `D3D12\`, loaded through the device factory in `Rendering/AgilityRuntime.cs` | Microsoft Direct3D 12 Agility SDK; redistributable per `distributable files.txt` |
| `D3D12AgilitySDK/1.620.1/d3d12SDKLayers.dll` | 1.620.1.0 | `IslandEditor.Viewer` — debug layer for `--debug-device` | same as above |
| `D3D12AgilitySDK/1.620.1/LICENSE*.txt`, `distributable files.txt` | — | license terms for the two DLLs above | Microsoft |

## Rules

- **Never modify a vendored binary.** A fix belongs in the project that consumes it, or in an
  upstream package version bump.
- **A version change is a dependency change**: update the table, build with zero warnings, run the
  full test suite, and record the new version in the commit message.
- Do not add a file here that no project references. `git grep -n "third_party/"` lists every
  `HintPath` and copy rule.
