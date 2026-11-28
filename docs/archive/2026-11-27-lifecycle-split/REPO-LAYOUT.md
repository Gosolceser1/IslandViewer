# Repository root layout

Measured 2026-11-14 on `C:\Users\vadim\Desktop\IslandEditor-Old`, **after** the two removals recorded
in `docs/MOVED.md` § "Root cleanup — 2026-11-14". The repository is not a git repository, so every
row here is the only record of why an entry exists and what would break if it moved.

How the numbers were produced (`Get-ChildItem -Recurse -File` + `Measure-Object Length`, one pass per
entry; `.claude`/`.cursor`/`.opencode` with `-Force`):

```
Get-ChildItem -Recurse -File <entry> | Measure-Object Length -Sum
```

Sizes are MiB and a snapshot: `src\`/`tests\` grow with every `dotnet build` or test run (their
`bin\`, `obj\` and `artifacts\` are rebuildable), and `docs\` is being reorganised by another step
while this file was written. The kinds and the read/write relationships do not drift.

"Read by build?" means an `msbuild`/`dotnet` input: a `*.csproj` in the tree, a `Directory.Build.props`
import, or a `HintPath`. "Read by runtime?" means the viewer/SequenceCore opens the path while running.
Both are answered below with the file and line that proves it, not with intent.

---

## 1. One row per top-level entry

| entry | kind | size (measured) | read by build / runtime? — how I know | verdict |
|---|---|---|---|---|
| `src\` | code | 3,309 files, **1,840.3 MB** — of which **474 source files / 3.5 MB**; the rest is `bin\`+`obj\`+`artifacts\` | **build**: 5 `*.csproj` (`src\IslandEditor.{Core,Dds,Formats,Sequence,Viewer}\*.csproj`); `Run-IslandViewer.cmd:13` runs `dotnet build "%~dp0src\IslandEditor.Viewer\IslandEditor.Viewer.csproj"`, and line 10 names the `bin\Debug\net10.0-windows\IslandViewer.dll` it then runs | **keep** (do not move) |
| `tests\` | code | 4,500 files, **1,661.3 MB** — of which **64 source files / 0.2 MB**; the rest is `bin\`+`obj\`+`artifacts\` (1,483 MB) | **build/test**: `tests\IslandEditor.Tests\IslandEditor.Tests.csproj` | **keep** (do not move) |
| `tools\` | tool | 6,408 files, **5,449.0 MB** — 3,694.9 MB of `.bndb` (`Anno117.exe.bndb` 2,011.2 + `Anno1800.exe.bndb` 1,683.7), `binaryninja_free_win64.exe` 440.5, `Anno117.exe` 377.8, `tools\ghidra_12.3\` 866.5 | **build**: 18 `*.csproj` (`tools\{BundleCensus,DdsAudit,DdsChainAudit,DdsDecodeCompare,HardcodeAudit,PredefinedTrace,RdaConsole,ShaderAudit,SoundAudit}\` + `tools\annore\shipped\*\`) are compiled by hand, not by the root build; the scripts are run by hand | **keep** (do not move) |
| `third_party\` | tool (vendored binaries) | 16 files, **35.3 MB** (`dxcompiler.dll` 22.3, `D3D12AgilitySDK\`, 11 Vortice/SharpGen/AnnoMods `.dll`) | **build**: 13 `<HintPath>`/`<None Include>` lines in 3 csproj — `src\IslandEditor.Formats\IslandEditor.Formats.csproj:34`, `src\IslandEditor.Sequence\IslandEditor.Sequence.csproj:14`, `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:21,24,27,30,33,36,39,46,47,50,51`. Also **test**: `tests\IslandEditor.Tests\AgilityRuntimeTests.cs:11,16` walks parent directories until it finds a `third_party` folder | **keep** — build- and test-critical |
| `reference\` | data (shipped assets + evidence) | 98,499 files, **863.8 MB** — `AnnoAssets\` 97,109 files / 623.7 MB, `decoded\` 342 / 212.3, `Anno1800IslandEditorPreview.exe_extracted\` 619 / 21.3, `shaders\` 429 files / 6.5 MB (`reference\shaders\{1800,117}\data\shaders\{fx,include}\`) | **not** read by the build or by the viewer; **written** by `tools\annore\extract_shaders.py:18` (`OUT = os.path.join(REPO, "reference", "shaders")`) and cited as provenance in 8 code lines (§4). `AGENTS.md` names it as the shipped shader corpus the audits quote | **keep but document** |
| `docs\` | docs | **665 files, 74.15 MB** after the 2026-11-14 payload move (was 1,719 files / 480.68 MB; the 406.51 MB vendored guide left for `external\`, see `PAYLOAD-AUDIT.md` and `MOVED.md`) | neither — but generators write here: `tools\docs_inventory.py` → `docs\INVENTORY.md`, `tools\omission_baseline.py` → `docs\audit\OMISSION-BASELINE-*.json`, and the `tools\annore\re\*.py` doc writers → `docs\anno1800\engine\` | **keep** — another step owns the interior |
| `external\` | docs (vendored third-party) | 1,045 files, **262.22 MB** — `modding-guide-1800\` (the community modding guide, moved out of `docs\anno1800\modding-guide-main\` on 2026-11-14) plus its `README.md` | neither: no csproj, script, `.cmd` or `.jsonc` names `external\`; `docs_refs.py` finds **0** references from `src\`, `tests\` or `tools\` | **keep but document** — not part of the evidence base; `external\README.md` says so on one line. A further 144.29 MB of its Blender/PSD/`.fc`/`.glb` authoring scratch is at `work\docs-scratch\anno1800\modding-guide-main\` |
| `dist\` | data (build output) | 421 files, **253.9 MB** — `dist\IslandViewer-win-x64\` (self-contained publish: `IslandViewer.exe`, `SequenceCore.exe`, ~390 runtime DLLs, `D3D12\`) + `IslandViewer-win-x64.zip` (76.3 MB) | neither: **no** file in `src\`, `tests\`, `tools\`, any `*.csproj`/`*.props`/`*.cmd`/`*.jsonc` or `.gitignore` names `dist\`; the only mention anywhere is `tools\docs_refs.py:41` skipping it as a scan directory. The published `.exe` runs *from* this folder and reads only `<game>\maindata` | **keep but document** (regenerable output, not source) |
| `work\` | scratch | 83 files, **15.0 MB** (`veg-diagnostics\` 80 / 15.02, `water-misc\` 3 / 0.01) | neither build nor runtime; **written by scripts**: `tools\veg-gallery.ps1:9` and `tools\veg-region-before-after.ps1:10` default `$Out = "work\veg-diagnostics"`; `tools\scatter-region-frames.ps1:2` compares against `work\veg-diagnostics\cloud-<region>-after.png` | **keep** (this is the designated scratch dir) |
| `workspace\` | scratch | 809 files, **128.0 MB** — `opencode-rescue-2026-11-09\` 628 / 3.1, `run-2026-11-06\` 162 / 47.3, `loose-root-2026-11-07\` 5 / 40.5, `diagnostics\` 10 / 36.8, `loose-root-2026-11-09\` 4 / 0.3 | runtime writes a directory *of this name*: `src\IslandEditor.Core\Common\DiagnosticsPaths.cs:8` → `Path.Combine(AppContext.BaseDirectory, "workspace", "diagnostics")` — under the **executable's** directory, not this root, so the root `workspace\diagnostics\` is a run artefact from a run whose base directory was the root | **move to `work\`** (proposed, **not executed** here; see §5.5) |
| `mods\` | data | 10 files, **0.06 MB** — `cheat-keybind-display\` and `notification-fulltext\` (`modinfo.json`, `README.md`, `data\base\config\export\assets.xml`, `gui\texts_{english,german}.xml`) | neither: no csproj, script, `.cmd` or `.jsonc` names `mods\` (the three matches are an `anno-mods/FileDBReader` URL, the `-mods\` **CLI argument** in `src\IslandEditor.Core\Games\GameModPackaging.cs:6`, and a game-internal `mods/mod-loader.log` in `tools\annore\xref_literals.py:22`). Cited as content: `docs\anno117\08-MODS.md:224,229,629` | **keep but document** (authored mods, not build input) |
| `analysis\` | docs (stub) | 1 file, **3,660 B** (`analysis\README.md`) | neither. Cited from docs: `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md:78` names `analysis/README.md` as the record of the Binary Ninja mislabels | **keep but document** — its subject now lives in `tools\` (§5.1) |
| `.claude\` | config | 1 file, **267 B** (`launch.json`) | neither; read by the agent harness — `launch.json` starts `python -I tools/annore/serve_inventory.py 8765` | **keep** (agent config) |
| `.cursor\` | config | 6 files, **~13 KB** (`rules\{diagnostics,island-scale,no-debug-probes,project-rules,provenance,streaming-only}.mdc`) | neither; read by the Cursor agent as project rules | **keep** (agent config) |
| `.opencode\` | config | 1 file, **65.6 KB** (`.opencode\skills\binary-ninja-mcp\SKILL.md`) | neither; loaded by OpenCode as a project skill | **keep** (agent config) |
| `AGENTS.md` | docs | 40,171 B | neither; read by every agent session and by humans — the binding working rules | **keep** (do not move) |
| `README.md` | docs | 2,350 B | neither; the landing page — its "Build"/"Run" blocks are the only written build commands next to `Run-IslandViewer.cmd` | **keep but document** (its `Layout` block lists only `src\`/`tools\`/`docs\`; §2 below is the complete version) |
| `Directory.Build.props` | config | 178 B | **build**: MSBuild imports it implicitly into every project under this directory (no csproj in `src\`, `tests\` or `tools\` contains an `<Import>`; verified by scanning all 24 `*.csproj`). It is what sets `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` | **keep** — moving it silently turns the warnings-as-errors gate off |
| `Run-IslandViewer.cmd` | tool | 843 B | **build + run**: `dotnet build "%~dp0src\IslandEditor.Viewer\IslandEditor.Viewer.csproj"` then `dotnet "%~dp0src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"` | **keep** |
| `opencode.jsonc` | config | 2,770 B | neither; read by OpenCode for the `binaryninja` and `windows-mcp` MCP servers, and it names `tools\annore\win_mcp_start.ps1` | **keep** (agent config) |
| `.gitignore` | config | 102 B | read by git only (there is no git repository yet): ignores `bin/`, `obj/`, `.vs/`, `__pycache__/`, `*.pyc`, `*.user`, `*.suo`. It does **not** ignore `artifacts/` — 2.9 GB of build/test output under `src\` and `tests\` (§5.6) | **keep but document** |

Removed in this pass (evidence in `docs/MOVED.md`): `NVIDIA Corporation\` (driver `umdlogs\`, 0 files /
0 bytes) and `export_interpreted.xml` (0 bytes, 0 references).

**There is no `*.sln` at the root.** The only solution files in the tree are vendored Ghidra exercise
projects (`tools\ghidra_12.3\docs\GhidraClass\ExerciseFiles\WinhelloCPP\source\WinHello.sln`,
`tools\ghidra_12.3\Ghidra\Features\PDB\src\pdb\pdb.sln`). The build is per-`csproj`; a move audit that
greps `*.sln` finds nothing about this project.

Total root: **~10.5 GB** across 20 entries (14 directories, 6 files).

---

## 2. Proposed final root

What a clean root looks like — the same 20 entries, with the scratch split made explicit. Nothing in
this list moves in this pass.

```
C:\Users\vadim\Desktop\IslandEditor-Old\
├── src\                     code — 5 projects, the build input (474 source files, 3.5 MB)
├── tests\                   code — xunit project, the other build input
├── tools\                   tool — probes, gates, RE wrappers, vendored Ghidra; 18 csproj + scripts
├── third_party\             tool — vendored binaries; 13 HintPaths depend on this exact path
├── reference\               data — shipped shader sources + decoded assets the audits cite by path
├── docs\                    docs — knowledge base (its own taxonomy step owns the interior)
├── mods\                    data — two authored mod projects; not build input, cited by 08-MODS.md
├── analysis\                docs — Binary Ninja database note; cited by ENGINE-BOOT-ORDER.md:78
├── dist\                    data — published viewer; regenerable output, nothing reads it
├── work\                    scratch — the output dir of tools\*.ps1 (veg-diagnostics, water-misc)
├── workspace\               scratch — older run/quarantine output; fold into work\ (not done here)
├── .claude\                 config — exe-explorer launch entry
├── .cursor\                 config — Cursor rules
├── .opencode\               config — project skill
├── AGENTS.md                docs — binding working rules
├── README.md                docs — landing page and the canonical build/run commands
├── Directory.Build.props    config — warnings-as-errors for all 24 csproj (implicit import)
├── Run-IslandViewer.cmd     tool — one-click build + run
├── opencode.jsonc           config — MCP servers (binaryninja, windows-mcp)
└── .gitignore               config — bin/obj/.vs/__pycache__/*.user/*.suo
```

Why each entry survives:

- `src\`, `tests\`, `tools\`, `third_party\`, `Directory.Build.props` — the build. Move any of them and
  `dotnet build` either fails outright or silently loses warnings-as-errors.
- `reference\`, `docs\`, `analysis\`, `mods\`, `AGENTS.md`, `README.md` — evidence and rules. They are
  cited by path from code comments and audits; none is a build input, all are load-bearing for claims.
- `work\`, `workspace\`, `dist\` — output. Nothing reads them; they are the only three entries that
  could be deleted and rebuilt, and even they are kept because they hold measurements captured from a
  live game.
- `.claude\`, `.cursor\`, `.opencode\`, `opencode.jsonc` — agent configuration; the agents read them.
- `Run-IslandViewer.cmd`, `.gitignore` — the two convenience files; both name real, existing paths.

---

## 3. Do-not-move list (with the reason each one is load-bearing)

| # | entry | why it must not move |
|---|---|---|
| 1 | `Directory.Build.props` | MSBuild imports it implicitly for **every** project under this directory; no csproj has an explicit `<Import>`. Moving it removes `TreatWarningsAsErrors` and `MSBuildTreatWarningsAsErrors` from all 24 projects without any error message — the build still succeeds and the project's warning gate silently disappears. |
| 2 | `third_party\` | 13 `<HintPath>`/`<None Include>` lines in 3 csproj (`Viewer.csproj:21,24,27,30,33,36,39,46,47,50,51`, `Formats.csproj:34`, `Sequence.csproj:14`) plus `tests\IslandEditor.Tests\AgilityRuntimeTests.cs:11,16`, which *discovers the repo root by looking for a `third_party` folder*. A move breaks restore, the DX12 runtime DLL copy and one test. |
| 3 | `src\`, `tests\`, `tools\` | The build inputs: 6 csproj in `src\`+`tests\`, 18 in `tools\`; `Run-IslandViewer.cmd:13` hardcodes `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj`. |
| 4 | `reference\` | The shipped shader corpus the audits quote by path — `src\IslandEditor.Viewer\Shaders\WaterCaustics.hlsl:6,9,10`, `WaterReflection.hlsl:3`, `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` — and the write target of `tools\annore\extract_shaders.py:4,18`. `AGENTS.md` names it as the source for shipped `.fx`/`.fxh` citations. |
| 5 | `opencode.jsonc`, `.claude\`, `.cursor\`, `.opencode\` | Agent configuration. `opencode.jsonc` declares the `binaryninja` and `windows-mcp` MCP servers and names `tools\annore\win_mcp_start.ps1`; `.claude\launch.json` starts `tools/annore/serve_inventory.py`; `.cursor\rules\*.mdc` are the six project rules the Cursor agent loads. Moving them disables tooling with no error. |
| 6 | `AGENTS.md` | Every session's binding rules. It is read by pathless name from the harness root and cites `docs/process/ENGINEERING-STANDARDS.md`, `docs/RULES.md` and `docs/anno1800/preview/ANNO1800-PREVIEW-DECOMPILED.md`. |
| 7 | `docs\` | Owned by a different step; also the write target of `tools\docs_inventory.py`, `tools\omission_baseline.py` and the `tools\annore\re\*.py` doc generators, whose output paths are constants in those scripts. |
| 8 | `analysis\` | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md:78` cites `analysis/README.md` by that path as the record of the Binary Ninja mislabels. |
| 9 | `Run-IslandViewer.cmd`, `README.md`, `.gitignore` | The only written build/run entry points (`README.md` "Build"/"Run" blocks are the same commands); `.gitignore` encodes which of `bin\`/`obj\`/`artifacts\` is expected to be disposable. |

---

## 4. Every reference to a root-level path from code and scripts

Method: `Select-String` over `src\`, `tests\`, `tools\`, `*.props`, `*.cmd`, `*.jsonc`, `.gitignore`
(728 files; `tools\ghidra_12.3\` excluded as a vendored JVM, as are `bin\`, `obj\`, `artifacts\`,
`__pycache__`), for both the `name\`/`name/` form and the quoted-literal form, because
`Path.Combine(base, "third_party")` has no separator. **33 references resolve to a current root
entry**: 13 build, 2 test, 1 runtime, 17 in comments/script defaults.

### 4.1 Build — 13 (`third_party\`), the only ones that break a build

| file:line | text |
|---|---|
| `src\IslandEditor.Formats\IslandEditor.Formats.csproj:34` | `<HintPath>$(MSBuildThisFileDirectory)..\..\third_party\AnnoMods.BBDom.dll</HintPath>` |
| `src\IslandEditor.Sequence\IslandEditor.Sequence.csproj:14` | `<HintPath>..\..\third_party\AnnoMods.BBDom.dll</HintPath>` |
| `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:21,24,27,30,33,36,39` | `Vortice.Direct3D12.dll`, `Vortice.DXGI.dll`, `Vortice.Dxc.dll`, `Vortice.DirectX.dll`, `Vortice.Mathematics.dll`, `SharpGen.Runtime.dll`, `SharpGen.Runtime.COM.dll` |
| `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:46,47` | `<None Include="..\..\third_party\dxcompiler.dll" …>`, `…\dxil.dll` (`CopyToOutputDirectory`) |
| `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:50,51` | `..\..\third_party\D3D12AgilitySDK\1.620.1\D3D12Core.dll`, `…\d3d12SDKLayers.dll` |

### 4.2 Test — 2 (`third_party\`), the root is discovered by this path

| file:line | text |
|---|---|
| `tests\IslandEditor.Tests\AgilityRuntimeTests.cs:11` | `while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "third_party")))` |
| `tests\IslandEditor.Tests\AgilityRuntimeTests.cs:16` | `return Path.Combine(dir!.FullName, "third_party", "D3D12AgilitySDK", "1.620.1", "D3D12Core.dll");` |

### 4.3 Runtime — 1 (`workspace\`, resolved against the *executable* directory)

| file:line | text |
|---|---|
| `src\IslandEditor.Core\Common\DiagnosticsPaths.cs:8` | `public static string Root => Ensure(Path.Combine(AppContext.BaseDirectory, "workspace", "diagnostics"));` |

This is the origin of the root `workspace\diagnostics\` folder (10 files, 36.8 MB): a run whose
`AppContext.BaseDirectory` was the repository root. Moving the root `workspace\` does **not** break it;
the name in code is a run-artefact convention, not a repo path.

### 4.4 Scripts and comments — 17

| file:line | root entry | text | effect of a move |
|---|---|---|---|
| `tools\veg-gallery.ps1:9` | `work\` | `[string]$Out = "work\veg-diagnostics"` | writes to the new location only if the default is edited; relative to the **caller's** cwd |
| `tools\veg-region-before-after.ps1:10` | `work\` | `[string]$Out = "work\veg-diagnostics"` | same |
| `tools\scatter-region-frames.ps1:2` | `work\` | `# against the stored work\veg-diagnostics\cloud-<region>-after.png pixel for pixel.` | comment; the comparison reads whatever the two scripts above wrote |
| `tools\annore\extract_shaders.py:18` | `reference\` | `OUT = os.path.join(REPO, "reference", "shaders")` | **writes** 429 files there; a move needs this constant changed |
| `tools\annore\extract_shaders.py:4` | `reference\` | `Everything lands under `reference/shaders/<game>/data/shaders/…`` | docstring |
| `tools\study_islands.py:10` | `reference\` | `python study_islands.py "<reference/decoded/native-islands dir>"` | usage string; the path already changed shape (§5.2) |
| `src\IslandEditor.Viewer\Shaders\WaterCaustics.hlsl:6` | `reference\` | `reference/shaders/1800/data/shaders/include/functions_water.fxh:104-167` | provenance citation for a ported shader |
| `…\WaterCaustics.hlsl:9` | `reference\` | `reference/shaders/1800/data/shaders/fx/water_ocean.fx:509` | same |
| `…\WaterCaustics.hlsl:10` | `reference\` | `reference/shaders/1800/data/shaders/fx/water_ocean.fx:513` | same |
| `src\IslandEditor.Viewer\Shaders\WaterReflection.hlsl:3` | `reference\` | `Port of data/shaders/fx/water_reflection.fx:36-93 (reference/shaders/1800/…)` | same |
| `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` | `reference\` | `reference/decoded/moderate_3rdparty06_01/pages/normalmaps/0/0x3.ctt` | stale — that subdirectory no longer exists (§5.2) |
| `src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.{GameData,HeightPage,IslandInfo,MeshPage,Rd3d}.xml:3` (5 lines) | `workspace\` | `…with its interpreted XML (workspace/filedb-port/infer-1800.txt)` | stale — `workspace\filedb-port\` does not exist (§5.3) |
| `tools\docs_refs.py:41` | `dist\` | `"__pycache__", "bin", "obj", ".git", ".vs", "node_modules", "dist",` | a skip-list; moving `dist\` only makes the entry redundant |
| `tools\docs_inventory.py:73` | — | `"reference": "reference",` | a docs-subdirectory label, **not** the root `reference\` |
| `tools\shaderprep\closure.py:333` | — | `for t in m.group("mods").split():` | a regex group named `mods`, unrelated |

### 4.5 Scanned and found to be **not** references to this root (24 hits, listed so they are not re-reported)

- `src\IslandEditor.Core\Data\CoarseHeightSampler.cs:11` — `docs\reference\testings\…` is a docs-relative path from the pre-2026-11-07 layout.
- `src\IslandEditor.Core\Games\GameModPackaging.cs:6` — `-mods\` is a **CLI argument** of the game, not this folder.
- `tools\annore\xref_literals.py:22` — `"mods/mod-loader.log"` is a path **inside the game install**.
- `src\IslandEditor.Formats\Archive\GameFileDatabase.cs:22`, `tools\FileDbDiff\filedb_layout_probe.py:9,10`, `tools\FileDbDiff\filedb_path_lookup.py:7`, `src\IslandEditor.Formats\…MapTemplate.xml:4` — `anno-mods/FileDBReader` URLs.
- `tools\rdc\rd_dump_draw.py:2`, `tools\rdc\rd_dump_frame.py:2`, `tools\rdc\README-trunk.md:3`, `tools\rdc\README.md:3`, `src\IslandEditor.Sequence\AmbientWater.cs:37` — `work\…` of a **different checkout** (`anno-editor-trunk`); those files do not exist here. Stale cross-repository citations (§5.4).
- `tools\annore\POWER.md:50`, `docs\docs_inventory` label map, shader `dist/96` arithmetic — token collisions, not paths.

---

## 5. Defects found and **not** fixed in this pass (reported, because the fix is another step's file)

1. **`analysis\README.md` is stale.** Its "Current snapshot" says the database is
   `analysis\anno1800.bndb`, 1,300 MB, saved 2026-11-08, ~86 % analysed. The database is now
   `tools\Anno1800.exe.bndb` (1,683.7 MB) and `tools\Anno117.exe.bndb` (2,011.2 MB), and `analysis\`
   contains no database. Not edited: the file is cited (`ENGINE-BOOT-ORDER.md:78`) and the correction
   belongs with the docs step.
2. **`reference\decoded\` changed shape.** It now holds only `native-islands\`, but
   `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` still cites
   `reference/decoded/moderate_3rdparty06_01/pages/normalmaps/0/0x3.ctt`, which does not exist; the
   nearest surviving copy of `moderate_3rdparty06_01` is
   `workspace\loose-root-2026-11-07\moderate_3rdparty06_01` (741 KB).
3. **Five FileDB schema XMLs cite a path that never exists** —
   `workspace\filedb-port\infer-1800.txt` (in `src\IslandEditor.Formats\…Anno1800Island.{GameData,HeightPage,IslandInfo,MeshPage,Rd3d}.xml:3`).
   The provenance for the schema is unrecoverable from the repository; the claims themselves are
   backed by the shipped `file.db` tests, so this is a broken citation, not a broken claim.
4. **Four tool/code comments cite another checkout** (`anno-editor-trunk\work\…`, `…\work\captures`).
   They name files that do not exist in this repository, and a reader will look for them in `work\`.
5. **`workspace\` is scratch with no consumer.** Nothing reads or writes it by path (only the
   `AppContext.BaseDirectory\workspace\diagnostics` convention in §4.3). Recommendation for the next
   step: fold `workspace\*` into `work\` (keeping the `loose-root-<date>` names) and leave `work\` as the
   single scratch root — **not executed here**, because this pass may only remove the two entries the
   task named.
6. **`.gitignore` does not cover `artifacts\`.** `src\IslandEditor.Viewer\artifacts\` (1,346.7 MB,
   1,054 files), `src\IslandEditor.Sequence\artifacts\` (68.3 MB), `tests\IslandEditor.Tests\artifacts\`
   (1,483 MB, 3,894 files) and the other three are build/test output that `bin/`+`obj/` do not match —
   2.9 GB that would be committed the day this becomes a git repository.
7. **`dist\` has no producer in the tree.** No script, `.cmd` or doc records the `dotnet publish`
   command that made it. Either write the command into `README.md`/`docs/process/BUILD.md` or delete the
   folder; today it cannot be reproduced from the repository.

---

## 6. What changed in this pass

| action | proof |
|---|---|
| removed `NVIDIA Corporation\` | `dir /a` before: `0 File(s), 0 bytes`, one empty subdirectory `umdlogs`; `Test-Path` after: `False` |
| removed `export_interpreted.xml` | `Length=0` before; 0 occurrences of `export_interpreted` in 2,129 code/doc/script files; `Test-Path` after: `False`. The single hit that exists now is the ledger row in `docs\MOVED.md:679` |
| kept `analysis\README.md` | cited at `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md:78`; reported stale instead (§5.1) |

Nothing else was deleted, moved or edited. `dist\`, `work\`, `workspace\`, `mods\`, `reference\` and
`tools\` are untouched; `src\`, `tests\`, `tools\` were not modified; `docs\` received only this file
and the three rows appended to `docs\MOVED.md`.
