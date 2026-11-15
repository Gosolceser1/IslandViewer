# IslandEditor.Viewer

The DirectX 12 island viewer. One folder per responsibility; namespaces were not changed by the
grouping (everything is still `IslandEditor.Viewer` / `IslandEditor.Viewer.Passes`).

| folder | what lives there |
|---|---|
| `App/` | entry point and command line: `Program*`, `Options`, `ViewerSession`, `ViewerApp`, `PlacementCsv` (placement scan), `Probe` |
| `Window/` | the Win32 window, menus, island catalog menu, placement persistence, camera and the shipped camera presets |
| `Rendering/` | `Dx12Viewer` — the frame orchestrator, split by concern (`.Frame`, `.Terrain`, `.Props`, `.PostEffects`, `.Textures`, `.Pipelines`, `.Input`, `.Overlay`, `.Diagnostics`); text overlay, failure markers, debug views, software rasterizer |
| `Passes/` | self-contained GPU passes: reflection, water, terrain bake (pool + targets), props, post chain, eye adaptation, shadow, sky |
| `Shaders/` | the HLSL sources (embedded resources) and `ShaderSources` |
| `Terrain/` | CPU terrain build (`TerrainBuilder.*`), height pages and their synthesis, material colours, normals, grit, tint, node selection |
| `Assets/` | file decoders: `.rdm` meshes (`RdmMesh.*`, also compiled into `tools/RdaConsole`), DDS, GPU texture decode, PNG writer |
| `Environment/` | shipped ambient/sky/water/bloom/eye/LUT settings, atmosphere packing, engine quality tiers, adapter choice |
| `Logging/` | `Log` (structured log, codes, run artefacts, report.md) and `DebugLog` (sinks, console window, classification) |
| *(root)* | `PropModels`, `PropDescriptor`, `PlacementGraphic`, `ObjectConfig` — prop/placement data, owned by the data side (`docs/process/REFACTOR-SPLIT.md`) |

Moving a file here: keep its name (code comments cite `File.cs:line`), update `tools/RdaConsole/RdaConsole.csproj`
if it is an `RdmMesh*` file, and record the move.
