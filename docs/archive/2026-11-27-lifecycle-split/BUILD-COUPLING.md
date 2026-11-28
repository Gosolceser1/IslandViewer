# Build coupling: every path reference from code, build and scripts

**Status:** measured 2026-11-14, read-only survey. Nothing was moved, edited or deleted to produce this
document; the only file written is this one. The tree has no `.git`, so no history or `git mv` safety net
exists — a move here is irreversible.

**Question answered:** which files and folders *outside* `src\`, `tests\` and `tools\` are named by code,
the build, or a script, and therefore constrain what may ever be moved.

**Headline (evidence, not opinion):** exactly **one** folder outside `src\`/`tests\`/`tools\` is
build-critical — **`third_party\`**. Nothing in `src\` reads `docs\`, `reference\`, `work\`, `dist\`,
`mods\`, `analysis\` or the repository's own `workspace\` at run time. The `docs\` references are
overwhelmingly *citations in comments and in log/report strings*; they break documentation traceability,
never the build. The genuinely fragile coupling is the opposite of what a folder listing suggests: a
**working-directory-relative `data` probe** and a **bin-relative `workspace\diagnostics`** write path.

---

## Method

`Select-String` (PowerShell) only; ripgrep is not installed. Seven passes, each recorded with the exact
pattern so the result is reproducible.

| # | scope | pattern |
|---|---|---|
| 1 | `src\**\*.cs` (543 files, `obj\`/`bin\` excluded) | `docs[\\/]\|reference[\\/]\|third_party\|workspace[\\/]\|analysis[\\/]\|AppContext\.BaseDirectory\|\.\.[\\/]\.\.` → 298 matching lines |
| 2 | `src\**\*.cs`, string literals only (comments stripped) | a literal containing `(docs\|reference\|third_party\|workspace\|analysis\|dist\|mods\|work\|src\|tests\|tools\|bin\|obj)[\\/]` → **37 literals** |
| 3 | `src\**\*.cs` path APIs | `Path\.Combine\(` → **175 calls**; `AppContext\.BaseDirectory\|GetCurrentDirectory\|GetFolderPath\|Environment\.CurrentDirectory` → **17 lines** |
| 4 | doc citations in `src\**\*.cs` | `docs[\\/][A-Za-z0-9_.\-/\\*]+\.(md\|csv\|json\|tsv\|xml)`, each result tested with `Test-Path` → **301 citations, 110 distinct targets, 95 unresolved** |
| 5 | every `*.ps1`, `*.cmd`, `*.bat`, `*.py` in the tree (`tools\ghidra_12.3\` excluded) | `(?<![A-Za-z0-9_])(?:\.\.\\)*(docs\|reference\|work\|dist\|mods\|workspace\|analysis\|third_party\|src\|tests\|tools)[\\/]` → **495 lines in 652 scripts** (250 `tools\`, 215 inside `workspace\` referring to itself, 30 `docs\`, 0 `work\`) |
| 6 | project files | read in full: `Directory.Build.props`, 5 `src\*.csproj`, `tests\*.csproj`, `Run-IslandViewer.cmd`, `.gitignore`, `opencode.jsonc`, `.claude\launch.json`, `.cursor\rules\*.mdc`, `AGENTS.md`, `README.md` |
| 7 | existence of every cited path | `Test-Path` on each resolved target, and a basename index over `docs\` (495 `.md`) to distinguish *moved* from *deleted* |

Not scanned exhaustively (stated so the absence is not read as a result): the 215 self-referencing lines
inside `workspace\opencode-rescue-2026-11-09\` and `external\modding-guide-1800\` (imported bulk
material, not project scripts — the guide moved there from `docs\anno1800\modding-guide-main\` on
2026-11-14, see `MOVED.md`), and binary files. `tools\annore` was included, not skipped.

`.sln` files: **there is no solution file for this project.** The only `*.sln` in the tree belong to
vendored Ghidra sources (`tools\ghidra_12.3\...`). Build entry points are `Run-IslandViewer.cmd` and
per-project `dotnet build`.

---

## 1. Master table

Folder-level rows first, then the per-file rows that matter. "move-safe" means: may the *referenced* path
move without editing anything.

| path referenced | referenced from (file:line) | what it is | move-safe? |
|---|---|---|---|
| `third_party\AnnoMods.BBDom.dll` | `src\IslandEditor.Formats\IslandEditor.Formats.csproj:34`; `src\IslandEditor.Sequence\IslandEditor.Sequence.csproj:14` | FileDB reader assembly, build-time `Reference` | **no** |
| `third_party\Vortice.*.dll`, `SharpGen.Runtime*.dll` (7 files) | `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:21,24,27,30,33,36,39` | D3D12/DXGI/DXC/maths bindings | **no** |
| `third_party\dxcompiler.dll`, `third_party\dxil.dll` | `IslandEditor.Viewer.csproj:46,47` (copy to output); `src\IslandEditor.Viewer\Shaders\ShaderBytecodeCache.cs:100` | HLSL compiler, loaded at run time from `AppContext.BaseDirectory` | **no** |
| `third_party\D3D12AgilitySDK\1.620.1\D3D12Core.dll`, `d3d12SDKLayers.dll` | `IslandEditor.Viewer.csproj:50,51` (link to `D3D12\`); `src\IslandEditor.Viewer\Rendering\AgilityRuntime.cs:11,44,45` | Agility SDK runtime, loaded from `<exe>\D3D12\` | **no** |
| `docs\` (all 495 `.md`) | 301 citations in `src\**\*.cs` — full list in **Appendix A** | evidence/spec documents cited by comments, `RenderOmission` text and report strings | yes, but 301 citation lines go stale |
| `docs\INVENTORY.md`, `docs\INDEX.md` | `tools\docs_inventory.py:2,5,9,31,427,588`; `tools\docs_index.py:1,3,14,15,89,142,147`; `tools\docs_headers.py:13,40` | generated doc index | only-with-edit |
| `docs\audit\ANNO117-NAME-HYGIENE-2026-11-14.md` | `tools\docs_117_name_scan.py:14,22` (default `--out`) | generated report | only-with-edit |
| `docs\audit\` (+ `docs\anno1800\audit\`) | `tools\omission_baseline.py:12,13`; `AGENTS.md:346`; `src\...\IslandScaleAudit.cs:775` | gate baselines | only-with-edit |
| `docs\anno117\decompiled\`, `docs\anno1800\decompiled\` | `tools\annore\bezier_coverage.py:13`; `tools\annore\build_manifest.py:4` | decompiled corpora read by tools | only-with-edit |
| `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | `tools\annore\bn_list_names.py:4` (default arg) | tool inventory | only-with-edit |
| `reference\decoded\native-islands` | `tools\study_islands.py:10` (usage string) | decoded island dumps | yes (string only) |
| `reference\decoded\moderate_3rdparty06_01\pages\normalmaps\0\0x3.ctt` | `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` (comment) | **does not exist** — `reference\decoded\` holds only `native-islands` | yes (already dead) |
| `work\veg-diagnostics` | `tools\veg-gallery.ps1:9` (`$Out` default); `tools\veg-region-before-after.ps1:10`; `tools\scatter-region-frames.ps1:2` | diagnostic PNG output | only-with-edit |
| `work\GAME-SHADERS-PLAN.md` | `tools\rdc\rd_dump_draw.py:2`; `tools\rdc\rd_dump_frame.py:2` | **does not exist** | yes (already dead) |
| `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures` | `docs\anno1800\water\data\recover-missing-water-blocks.py:25`; `...\summarize-missing-water-blocks.py:14` | absolute path into a **different checkout** (exists on disk, is not this tree) | only-with-edit |
| repository `workspace\` | **nothing** (0 references from code, build or scripts outside `workspace\` itself) | scratch dir (128 MB) | **yes** |
| `<bin>\workspace\diagnostics` | `src\IslandEditor.Core\Common\DiagnosticsPaths.cs:8,10,12,14,18`; `DiagnosticsLog.cs:166`; `WorkspaceUsageReport.cs:37` | diagnostics root, resolved against `AppContext.BaseDirectory`, **not** the repo | n/a (inside `bin\`) |
| `<bin>\rda-resources`, `<bin>\native-islands` | `WorkspaceUsageReport.cs:65,73,101,125,127` | report sections for caches nothing creates any more | **dead reference** |
| `dist\` (253.9 MB) | **nothing** — the only `dist[\\/]` hit in the tree is Ghidra's own `setuputils.ps1:124` | shipped build output | **yes** |
| `mods\` | `tools\annore\xref_literals.py:22` only, and that is the *game-relative* string `"mods/mod-loader.log"`, not this folder | two example mods | **yes** |
| `analysis\` | **nothing**; `analysis\README.md:23` promises `analysis/anno1800.bndb`, which is absent (folder is 3.6 KB) | would-be Binary Ninja DB | **yes** |
| `vendor/gpui-editor-kit/src/native.rs` | `tools\rdc\rd_dump_draw.py:2`; `tools\rdc\README-trunk.md:25` | **does not exist** in this tree | yes (already dead) |
| `src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll` | `Run-IslandViewer.cmd:10,13` | local build output | yes (rebuilt) |
| `src\IslandEditor.Viewer\bin\Release\net10.0\IslandViewer.exe` | `tools\scan-placements.ps1:7` | **wrong TFM** — the project is `net10.0-windows` | n/a (dead) |
| `src\IslandEditor.Viewer\bin\x64\Debug\net10.0\IslandViewer.exe` | `docs\anno1800\reference\testings\VisualTest.ps1:82` | **wrong path and TFM** | n/a (dead) |
| `tools\annore\ghidra.ps1` | `tools\re-corpus.ps1:28` | RE wrapper | yes (inside `tools\`) |
| `tools\projects\R\\bin\...\RdaConsole.exe` | `src\IslandEditor.Dds\Program.cs:660` (report text); `docs\anno117\scripts\...\bez_census.py:6`, `owner_tags.py:4`, `tan_check.py:4` | extraction CLI | yes (inside `tools\`) |
| `tools\RDA-Reader-Tools\texconv.exe` | `src\IslandEditor.Dds\Program.cs:661` (report text) | DDS converter | yes (inside `tools\`) |
| `tools\annore\serve_inventory.py` | `.claude\launch.json:9` | inventory server (port 8765) | yes (inside `tools\`) |
| `tools\annore\win_mcp_start.ps1`, `tools\annore\bn_shot.ps1` | `opencode.jsonc:20,29` (comments only) | MCP/screenshot helpers | yes |
| `<repo>\data` at `Environment.CurrentDirectory` | `src\IslandEditor.Sequence\StreamingSequence.cs:45,228` | disk-usage probe around a streaming run; silently 0 when absent | **only-with-edit** (working-directory coupling) |

---

## 2. Grouped verdicts

### 2.1 build-critical — must not move without editing the build

- **`third_party\` only.** 13 path-bearing lines across three `.csproj`:
  `IslandEditor.Formats.csproj:34`, `IslandEditor.Sequence.csproj:14`,
  `IslandEditor.Viewer.csproj:21,24,27,30,33,36,39,46,47,50,51`.
  All are `..\..\third_party\...` relative to the `.csproj`, so the coupling is to the **repository root**
  (`src\<proj>\` → up two), not to an absolute location. Moving `third_party\` breaks 3 projects; moving
  `src\<proj>\` itself would also break them.
- No other folder participates in the build. `Directory.Build.props` (`TreatWarningsAsErrors`) and
  `.gitignore` contain no paths outside `src\`.

### 2.2 runtime-data-critical

There is no such coupling to the repository. The two run-time path families are:

1. **`AppContext.BaseDirectory`-relative** — `dxcompiler.dll` (`ShaderBytecodeCache.cs:100`),
   `<exe>\D3D12\` (`AgilityRuntime.cs:44,45`), `<exe>\workspace\diagnostics\` (`DiagnosticsPaths.cs:8`).
   These resolve inside `bin\…`, so the repository layout is irrelevant to them. The *name* `workspace`
   here is a coincidence of vocabulary, not a reference to the repository folder.
2. **`Environment.CurrentDirectory`-relative** — `StreamingSequence.cs:45,228` measures `.\data` before
   and after a streaming run. Launched from the repository root this measures a folder that does not
   exist, so the delta is 0 and the check passes vacuously. This is the only real
   working-directory dependency in `src\`; classify it as a diagnostic weakness, not a data path.

Everything else the viewer reads comes from `<game>\maindata` (`GameFileDatabase.Open`) or the user
profile (`%LOCALAPPDATA%\IslandEditor\...`: `GameInstallLocator.cs:17`, `DebugLog.FileSink.cs:19,55`,
`ShaderBytecodeCache.cs:20`, `Win32Window.Placement.cs:13`).

### 2.3 script-only

Scripts that name a repository folder and are *not* shipped code:

| script:line | names | note |
|---|---|---|
| `tools\docs_inventory.py:2,5,9,31,427,588` | `docs\`, `docs\INVENTORY.md` | walks `docs\**\*.md`, writes the inventory |
| `tools\docs_index.py:1,3,14,15,89,142,147` | `docs\INDEX.md`, `docs\INVENTORY.md` | generates the index |
| `tools\docs_headers.py:13,40` | `docs\INVENTORY.md` | header/lint pass |
| `tools\docs_refs.py:2,11-15,22,45,79,82,93,138,192` | `docs/` | **the existing reference census for a docs move** — run this before moving `docs\` |
| `tools\docs_117_name_scan.py:3,14,22,66,89` | `docs/anno117`, `docs/audit/...` | default `--out` under `docs\audit\` |
| `tools\omission_baseline.py:12,13` | `docs/anno1800/audit/*.json` | gate baseline examples |
| `tools\viewer_standin_audit.py:46` | regex `docs/[\w/.-]+\.md` | treats a docs citation as a valid source citation |
| `tools\annore\bezier_coverage.py:13`, `build_manifest.py:4` | `docs\anno117\decompiled`, `docs\anno1800\decompiled` | hardcoded corpora |
| `tools\annore\bn_list_names.py:4` | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | default arg |
| `tools\veg-gallery.ps1:9`, `veg-region-before-after.ps1:10`, `scatter-region-frames.ps1:2` | `work\veg-diagnostics` | default output folder |
| `tools\render-gate.ps1:25` | `src\IslandEditor.Viewer\bin\Debug\net10.0-windows` | default `-Build` |
| `Run-IslandViewer.cmd:10,13` | `src\IslandEditor.Viewer\...` | the build+run entry point |
| `docs\anno1800\water\data\river-gate.ps1:14,15`; `water-surface-gate.ps1:14,15` | absolute `C:\Users\vadim\Desktop\IslandEditor-Old\src\...` and `...\docs\...` | breaks if the *repository* moves, not just a folder |

### 2.4 docs-only

Citations that only affect reading, never execution: **301 lines in `src\**\*.cs`** (Appendix A), plus
`AGENTS.md` (14 lines), `README.md` (8 lines), `.cursor\rules\project-rules.mdc:10,49`,
`.cursor\rules\no-debug-probes.mdc:25,30`, and 2 568 `docs/` self-references inside `docs\**\*.md`.

Within `src\`, 30 of those citations sit inside string literals (`Console.WriteLine`, `RenderOmission`
text, `RenderProvenance` descriptions, generated markdown) — see Appendix A for the exact lines. They
cannot fail a build; they make a printed provenance line cite a path that does not resolve, which is a
review-level defect under `docs/ENGINEERING-STANDARDS.md`, not a compile error.

### 2.5 dead references (defects worth listing separately)

Full table in **Appendix B**. Summary: **95 of 301** citations from `src\` do not resolve today. Of those,
**90** resolve to a same-named file elsewhere under `docs\`, i.e. they were left behind by the docs
reorganisation (2026-11-14) rather than deleted; the remaining 5 are 4 citation lines with no basename
match plus one glob (`docs/*.md`, not a path):

| dead path | referenced from | verdict |
|---|---|---|
| `docs/GAME-RENDER-INVENTORY.md` | `src\IslandEditor.Core\Games\GameObjectShaders.cs:16` | gone; the comment already declares it absent, so only the citation shape is stale |
| `docs/DDS-FORMATS.csv` | `src\IslandEditor.Dds\Program.cs:403,495,726` | gone; the Dds tool's report and usage text compare against a baseline file that no longer exists |
| `docs/DDS-READER.md` | `src\IslandEditor.Dds\Program.cs:331,726` | matched by name to `docs\anno1800\ANNO1800-05-TEXTURES-DDS-PNG.md`, but the literal is double-escaped as `docs\\DDS-READER.md`, so it normalises to a path with an empty segment. The same double-escape affects the `DDS-FORMATS.csv` lines above |
| `<bin>\rda-resources`, `<bin>\native-islands` | `WorkspaceUsageReport.cs:65,73,101,125,127` | not a doc citation but the same class: sections of the workspace report for caches that no code creates |

Outside `src\`:

| dead path | referenced from | verdict |
|---|---|---|
| `docs/ENGINEERING-STANDARDS.md` | `.cursor\rules\project-rules.mdc:10`; was `AGENTS.md:9` until it was fixed during this scan | now `docs/process/ENGINEERING-STANDARDS.md` |
| `docs/audit/ALL-ISLAND-TESTS.md` | `.cursor\rules\project-rules.mdc:49` | not present anywhere in `docs\` |
| `docs/ISSUES-AND-FIXES.md` | `.cursor\rules\no-debug-probes.mdc:30` | not present anywhere in `docs\` |
| `docs/clean-code.md` | `README.md:11` | not present anywhere in `docs\` |
| `docs/reference/testings/RD3D-TERRAIN-DECOMPILED.txt` | `src\IslandEditor.Core\Data\CoarseHeightSampler.cs:11` | not present; the real file is `docs\anno1800\reference\testings\...` |
| `reference/decoded/moderate_3rdparty06_01/...` | `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` | `reference\decoded\` contains only `native-islands` |
| `work/GAME-SHADERS-PLAN.md` | `tools\rdc\rd_dump_draw.py:2`, `rd_dump_frame.py:2` | `work\` contains only `veg-diagnostics` and `water-misc` |
| `vendor/gpui-editor-kit/src/native.rs` | `tools\rdc\rd_dump_draw.py:2`, `tools\rdc\README-trunk.md:25` | no `vendor\` in the tree |
| `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures` | `docs\anno1800\water\data\recover-missing-water-blocks.py:25`, `summarize-missing-water-blocks.py:14` | resolves, but to a **different checkout** — silently reads another tree's captures |
| `src\IslandEditor.Viewer\bin\Release\net10.0\IslandViewer.exe` | `tools\scan-placements.ps1:7` | wrong TFM (`net10.0-windows`) |
| `src\IslandEditor.Viewer\bin\x64\Debug\net10.0\IslandViewer.exe` | `docs\anno1800\reference\testings\VisualTest.ps1:82` | wrong TFM and an unnecessary `x64\` segment |
| `analysis/anno1800.bndb` | `analysis\README.md:23` | the folder's only file is the README |

---

## 3. What a `docs\` / `reference\` / `work\` / `dist\` reorganisation would touch

### `docs\` — 357 edit sites, none of them build-blocking

(Sources are counted per scan; the four `docs\` citations in `IslandEditor.Dds\Program.cs` are already
inside the 301 and are not added again.)

| file | exact lines | effort |
|---|---|---|
| `src\` — every `.cs` with a citation | **Appendix A**, column 2 (301 lines across 110 distinct paths) | mechanical string replace per path prefix; `docs/engine/`→`docs/anno1800/engine/`, `docs/island/`→`docs/anno1800/island/`, `docs/readers/`→`docs/anno1800/readers/`, `docs/archive/`→`docs/anno1800/archive/`, `docs/audit/<PROJECT-AUDIT-CORE\|LIVE-READ-2026-11-06\|INVENTED-AUDIT\|PROJECT-AUDIT-SEQUENCE\|SCALE-CROSSREF\|SESSION-MAP-ARCHIVES>`→`docs/anno1800/audit/...` |
| `src\IslandEditor.Viewer\Logging\Log.Codes.cs:139` | 1 regex, `docs/[\w-]+\.md(?: §[\d.]+)?` | **must change if the docs root is renamed** — it is how the log extracts citation codes; otherwise every doc code silently falls back to `RO-OTHER`/`NF-OTHER` and the omission gate stops resolving them |
| `src\IslandEditor.Dds\Program.cs:331,403,495,660,661,725,726` | 7 literal lines (4 of them inside the 301 above) | generated-report text and usage examples; 660-661 cite `tools\`, 725 cites `src\` |
| `AGENTS.md` | lines 9, 72, 73, 104, 105, 106, 203, 205, 207, 346, 430, 483, 508, 575 (14 `docs/` cites) | 9 and 575 were already corrected to `docs/process/` by another session while this scan ran; the rest still cite `docs/audit/...` |
| `README.md` | 11, 12, 13, 14, 27, 28 (+ 4 more) | the docs table at the top |
| `.cursor\rules\project-rules.mdc` | 10, 49 | binding rule text |
| `.cursor\rules\no-debug-probes.mdc` | 25, 30 | binding rule text |
| `tools\docs_inventory.py` | 2, 5, 9, 31, 427, 588 | walks `docs\`; the arena map at 183-205 keys on `docs/anno117/`, `docs/anno1800/`, `docs/tools/`, `docs/shaders/` |
| `tools\docs_index.py` | 1, 3, 14, 15, 89, 142, 147 | generated index |
| `tools\docs_headers.py` | 13, 40 | table-row prefix test `"\| \`docs/"` |
| `tools\docs_117_name_scan.py` | 3, 14, 22, 66, 89 | default output path |
| `tools\omission_baseline.py` | 12, 13 | usage examples |
| `tools\viewer_standin_audit.py` | 46 | citation regex |
| `tools\docs_refs.py` | whole file | **run this first**: it is the census built for exactly this move |
| `tools\annore\bezier_coverage.py:13`, `build_manifest.py:4`, `bn_list_names.py:4`, `re\pe\pe_doc.py:1`, `re\render_tree_doc.py:59`, `re\rtti_publish.py:7` | 6 lines | hardcoded corpus/report paths |
| `docs\**\*.md` internal links | 2 568 lines | out of scope for this document but the dominant cost |

### `reference\` — 2 sites

- `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:42` — comment, already broken.
- `tools\study_islands.py:10` — usage string.

### `work\` — 5 sites

- `tools\veg-gallery.ps1:9` (`[string]$Out = "work\veg-diagnostics"`), `tools\veg-region-before-after.ps1:10`
  (same), `tools\scatter-region-frames.ps1:2` (comment).
- `tools\rdc\rd_dump_draw.py:2`, `tools\rdc\rd_dump_frame.py:2` — citations of a file that is already gone.

### `dist\` — 0 sites

Nothing in `src\`, `tests\`, `tools\` or the root files names `dist\`. Moving or deleting it changes no
build, test or script.

---

## 4. Safe to reorganise now

In descending order of safety — each verdict is "no code, build or script reads this path":

1. **`dist\`** (253.9 MB) — zero references. Safe to delete/regenerate. Note it is *not* in `.gitignore`,
   alongside `work\`, `workspace\`, `reference\`, `analysis\` — a `.gitignore` gap, not a coupling.
2. **`analysis\`** (3.6 KB) — zero references; contains only a README describing a `.bndb` that is absent.
3. **`mods\`** — zero references from code or scripts (the single `mods/` hit in
   `tools\annore\xref_literals.py:22` is a *game-relative* string). Two example mods.
4. **`workspace\`** (128 MB) — zero references from outside itself. The run-time `workspace\diagnostics`
   lives under `bin\`, so moving this folder cannot affect the viewer. It is a scratch archive.
5. **`reference\`** — two string-only references, one already broken. Safe; fixing
   `HeightPageTerrain.cs:42` while moving it costs one line.
6. **`work\`** — after updating the three default-argument scripts listed in §3 (a one-line change each).
   `work\veg-diagnostics` is genuine output; `work\water-misc` is orphaned scripts.
7. **`docs\`** — safe *in principle* (nothing executes it), but it is the only folder with a real cost:
   357 edit sites, and one of them (`Log.Codes.cs:139`) is behaviour, not documentation. Do the citation
   sweep in the same commit as the move, and use `python -I tools/docs_refs.py --referrers 10` to size it.

**Never move without a build edit: `third_party\`** (3 `.csproj`, 13 lines) — and note
`AgilityRuntime.cs:11` and `ShaderBytecodeCache.cs:100` would keep working only because the build copies
into `bin\`, which is why that coupling is invisible at run time.

---

## Appendix A — every `docs\` citation from `src\**\*.cs`

Generated by pass 4. `resolved?` is a `Test-Path` result at scan time; `**no**` rows are the 95 that the
docs reorganisation or a deletion left behind (90 and 4 respectively, plus one glob).

| path referenced | referrers (file:line) | resolved? |
|---|---|---|
| `docs/*.md` | IslandEditor.Core\Games\GameModPackaging.cs:6 | **no** |
| `docs/DDS-FORMATS.csv` | IslandEditor.Dds\Program.cs:403, IslandEditor.Dds\Program.cs:495, IslandEditor.Dds\Program.cs:726 | **no** |
| `docs/DDS-READER.md` | IslandEditor.Dds\Program.cs:331, IslandEditor.Dds\Program.cs:726 | **no** |
| `docs/anno117/BEZIERPATH.md` | IslandEditor.Core\Paths\BezierPath.cs:144 | yes |
| `docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md` | IslandEditor.Core\Games\FileDbSchemaSet.cs:10, IslandEditor.Core\Games\GameProfiles.Anno117.cs:15, IslandEditor.Core\Games\GameProfiles.Anno117.cs:22 | yes |
| `docs/anno117/READER-PLAN.md` | IslandEditor.Core\Games\GameProfiles.Anno117.cs:23 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedTerrainBake.cs:55 | yes |
| `docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | IslandEditor.Viewer\Terrain\TerrainHeader.cs:26 | yes |
| `docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | IslandEditor.Viewer\Terrain\TerrainMesh.cs:218 | yes |
| `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md` | IslandEditor.Core\Games\GameProfiles.cs:26, IslandEditor.Viewer\Environment\SkyAtmosphere.Loading.cs:158, IslandEditor.Viewer\Environment\SkyAtmosphere.Report.cs:21, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:286, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:50, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:53, IslandEditor.Viewer\Terrain\TerrainBuilder.HeightSources.cs:108, IslandEditor.Viewer\Terrain\TerrainBuilder.HeightSources.cs:139 | yes |
| `docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | IslandEditor.Viewer\Assets\RdmMesh.Attributes.cs:135, IslandEditor.Viewer\Assets\RdmMesh.cs:65 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\AmbientSettings.cs:268, IslandEditor.Viewer\Environment\AmbientSettings.cs:293, IslandEditor.Viewer\Environment\AmbientSettings.cs:430, IslandEditor.Viewer\Environment\OceanFftConstants.cs:157, IslandEditor.Viewer\Environment\SessionDayTime.cs:18, IslandEditor.Viewer\Environment\SunPath.cs:9, IslandEditor.Viewer\Passes\SkyFrameConstants.cs:48 | yes |
| `docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md` | IslandEditor.Viewer\Terrain\DecalMesh.cs:7 | yes |
| `docs/anno1800/engine/PERFORMANCE.md` | IslandEditor.Core\Games\EngineIni.cs:230, IslandEditor.Viewer\Rendering\TextureMemoryBudget.cs:5 | yes |
| `docs/anno1800/ANNO1800-24-PORT-1800-117.md` | IslandEditor.Sequence\IslandPortValidator.cs:23 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedTerrainBake.cs:20, IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedTerrainBakeLive.cs:10, IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedTerrainDraw.cs:14, IslandEditor.Viewer\Terrain\TerrainVariant.cs:8 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Viewer\Terrain\TerrainBuilder.Ambient.cs:184 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:57, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:391 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Window\Win32Window.Menus.cs:54 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\SkyAtmosphere.cs:14, IslandEditor.Viewer\Environment\SkyAtmosphere.cs:31, IslandEditor.Viewer\Environment\SkyAtmosphere.Document.cs:58, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:107, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:555, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:572, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:66 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\ColorGradingLut.cs:16, IslandEditor.Viewer\Environment\ShippedPost.cs:61, IslandEditor.Viewer\Passes\SkyPass.cs:113, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:478, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:189 | yes |
| `docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md` | IslandEditor.Viewer\App\ViewerApp.cs:54, IslandEditor.Viewer\App\ViewerApp.cs:76, IslandEditor.Viewer\App\ViewerApp.cs:77, IslandEditor.Viewer\Window\Camera.cs:299 | yes |
| `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md` | IslandEditor.Viewer\App\Program.Viewer.cs:29, IslandEditor.Viewer\Rendering\FailureMarkers.cs:10, IslandEditor.Viewer\Rendering\FailureMarkers.cs:35, IslandEditor.Viewer\Rendering\FailureMarkers.cs:227, IslandEditor.Viewer\Window\Win32Window.Placement.cs:11 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\EyeAdaptationSettings.cs:24, IslandEditor.Viewer\Passes\EyeAdaptationPass.cs:8, IslandEditor.Viewer\Passes\EyeAdaptationPass.cs:51, IslandEditor.Viewer\Passes\EyeAdaptationPass.cs:105, IslandEditor.Viewer\Passes\EyeAdaptationPass.cs:322, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:502, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:56, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:552 | yes |
| `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` | IslandEditor.Viewer\Environment\RenderQualityOptions.cs:6, IslandEditor.Viewer\Environment\TextureQuality.cs:4 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\AmbientSettings.cs:73, IslandEditor.Viewer\Environment\AmbientSettings.cs:278, IslandEditor.Viewer\Environment\AmbientSettings.cs:331, IslandEditor.Viewer\Environment\AmbientSettings.cs:472 | yes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | IslandEditor.Viewer\Environment\ShippedPost.cs:63, IslandEditor.Viewer\Environment\ShippedPost.cs:87, IslandEditor.Viewer\Environment\ShippedPost.cs:150, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:469, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:49, IslandEditor.Viewer\Rendering\Dx12Viewer.PostEffects.cs:309 | yes |
| `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` | IslandEditor.Viewer\Window\Win32Window.Menus.cs:56 | yes |
| `docs/anno1800/ANNO1800-06-SHADERS-FXO.md` | IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedTerrainBake.cs:48 | yes |
| `docs/anno1800/ANNO1800-06-SHADERS-FXO.md` | IslandEditor.Sequence\FxoDocumentAudit.cs:25 | yes |
| `docs/anno1800/ANNO1800-15-SHADOWS.md` | IslandEditor.Viewer\Passes\ShadowPass.cs:30, IslandEditor.Viewer\Passes\ShadowPass.cs:50, IslandEditor.Viewer\Passes\ShadowPass.Gpu.cs:53 | yes |
| `docs/anno1800/ANNO1800-15-SHADOWS.md` | IslandEditor.Viewer\Passes\ShadowPass.cs:19, IslandEditor.Viewer\Passes\ShadowPass.cs:25, IslandEditor.Viewer\Passes\ShadowPass.Gpu.cs:54, IslandEditor.Viewer\Passes\ShadowPass.Gpu.cs:55, IslandEditor.Viewer\Passes\ShadowProjection.cs:22, IslandEditor.Viewer\Passes\ShadowProjection.cs:35, IslandEditor.Viewer\Passes\ShadowProjection.cs:96, IslandEditor.Viewer\Passes\ShadowProjection.cs:131, IslandEditor.Viewer\Passes\ShadowShader.cs:59, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:173, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:240, IslandEditor.Viewer\Rendering\Dx12Viewer.Pipelines.cs:37, IslandEditor.Viewer\Terrain\TerrainBuilder.Colors.cs:77 | yes |
| `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | IslandEditor.Viewer\Environment\EngineQualitySettings.cs:87, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:43, IslandEditor.Viewer\Terrain\TerrainBuilder.Partition.cs:81, IslandEditor.Viewer\Terrain\TerrainBuilder.Partition.cs:85, IslandEditor.Viewer\Terrain\TerrainMesh.cs:215 | yes |
| `docs/anno1800/ANNO1800-06-SHADERS-FXO.md` | IslandEditor.Viewer\Passes\RenderPass.cs:11, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:179, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:515 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Passes\TerrainBakeTargets.cs:29 | yes |
| `docs/anno1800/ANNO1800-11-VEGETATION.md` | IslandEditor.Viewer\App\Program.Vegetation.cs:28, IslandEditor.Viewer\Environment\EngineQualitySettings.cs:96, IslandEditor.Viewer\Environment\EngineQualitySettings.cs:106, IslandEditor.Viewer\Environment\EngineQualitySettings.cs:120, IslandEditor.Viewer\Environment\EngineQualitySettings.cs:129, IslandEditor.Viewer\Environment\EngineQualitySettings.cs:145, IslandEditor.Viewer\Passes\PropCuller.cs:9, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:622, IslandEditor.Viewer\Rendering\Dx12Viewer.Props.cs:542, IslandEditor.Viewer\Rendering\Dx12Viewer.Props.cs:592 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Viewer\Passes\ReflectionPass.cs:16 | yes |
| `docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md` | IslandEditor.Viewer\Window\Win32Window.Chrome.cs:20, IslandEditor.Viewer\Window\Win32Window.cs:29, IslandEditor.Viewer\Window\Win32Window.cs:136, IslandEditor.Viewer\Window\Win32Window.cs:143, IslandEditor.Viewer\Window\Win32Window.Placement.cs:11 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Terrain\TerrainNodeSelection.cs:7 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Passes\TerrainBakeTargets.cs:35 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Viewer\Environment\WaterSettings.cs:49 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Viewer\Environment\OceanFftConstants.cs:12, IslandEditor.Viewer\Environment\WaterSettings.cs:59, IslandEditor.Viewer\Rendering\ShippedShaderStore.cs:35 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Viewer\Rendering\ShippedOceanFftChain.cs:17 | yes |
| `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md` | IslandEditor.Viewer\Terrain\TerrainHeightPages.cs:52 | yes |
| `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md` | IslandEditor.Viewer\Terrain\TerrainHeightPages.cs:29, IslandEditor.Viewer\Terrain\TerrainHeightPages.Load.cs:128 | yes |
| `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | IslandEditor.Viewer\Terrain\TerrainBuilder.MeshPages.cs:370 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Terrain\TerrainMaterialColors.cs:245, IslandEditor.Viewer\Terrain\TerrainMaterialColors.Sampling.cs:138 | yes |
| `docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` | IslandEditor.Viewer\Assets\RdmMesh.Attributes.cs:184, IslandEditor.Viewer\Assets\RdmMesh.cs:7, IslandEditor.Viewer\Assets\RdmMesh.cs:73, IslandEditor.Viewer\Assets\RdmMesh.cs:122, IslandEditor.Viewer\Assets\RdmMesh.cs:179, IslandEditor.Viewer\Assets\RdmMesh.cs:193, IslandEditor.Viewer\Assets\RdmMesh.Descriptors.cs:21, IslandEditor.Viewer\Assets\RdmMesh.Descriptors.cs:23, IslandEditor.Viewer\Assets\RdmMesh.Descriptors.cs:25, IslandEditor.Viewer\Assets\RdmMesh.Layout.cs:8, IslandEditor.Viewer\Assets\RdmMesh.Layout.cs:36, IslandEditor.Viewer\Assets\RdmMesh.Layout.cs:75, IslandEditor.Viewer\Assets\RdmMesh.Reporting.cs:74, IslandEditor.Viewer\Passes\ShadowPass.cs:263, IslandEditor.Viewer\Passes\ShadowPass.Gpu.cs:56, IslandEditor.Viewer\Passes\ShadowShader.cs:65, IslandEditor.Viewer\Rendering\Dx12Viewer.cs:69, IslandEditor.Viewer\Rendering\Dx12Viewer.Pipelines.cs:422, IslandEditor.Viewer\Rendering\Dx12Viewer.Props.cs:26 | yes |
| `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | IslandEditor.Viewer\Terrain\TerrainHeightPages.Cache.cs:6 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\Rendering\SoftwareRasterizer.cs:199, IslandEditor.Viewer\Terrain\TintAtlas.cs:201 | yes |
| `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` | IslandEditor.Viewer\Passes\ShadowShader.cs:11, IslandEditor.Viewer\Passes\ShadowShader.cs:110, IslandEditor.Viewer\Passes\ShadowShader.cs:124, IslandEditor.Viewer\Passes\SkyShader.cs:17, IslandEditor.Viewer\Passes\SkyShader.cs:276, IslandEditor.Viewer\Passes\SkyShader.cs:292, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:736, IslandEditor.Viewer\Rendering\Dx12Viewer.Pipelines.cs:503, IslandEditor.Viewer\Rendering\Dx12Viewer.Pipelines.cs:517 | yes |
| `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` | IslandEditor.Viewer\Passes\SkyCubeDds.cs:15, IslandEditor.Viewer\Passes\SkyPass.cs:553 | yes |
| `docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md` | IslandEditor.Viewer\Terrain\TerrainHeader.cs:78 | yes |
| `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md` | IslandEditor.Viewer\Terrain\TerrainHeightPages.Sampling.cs:71, IslandEditor.Viewer\Terrain\TerrainNormals.cs:53 | yes |
| `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` | IslandEditor.Viewer\Assets\DdsTexture.cs:340 | yes |
| `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md` | IslandEditor.Viewer\Terrain\TerrainBuilder.MeshPages.cs:370 | yes |
| `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md` | IslandEditor.Viewer\Terrain\TerrainBuilder.Colors.cs:37 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old CAUSTICS-PORT) | IslandEditor.Viewer\Passes\WaterPass.cs:553 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old DATA-DESIGN) | IslandEditor.Sequence\SessionAudit.cs:212, IslandEditor.Viewer\Environment\WaterSettings.cs:96 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS) | IslandEditor.Viewer\App\Program.Viewer.cs:373, IslandEditor.Viewer\App\Program.Viewer.cs:395, IslandEditor.Viewer\Passes\WaterfallPass.cs:14, IslandEditor.Viewer\Rendering\Dx12Viewer.Waterfalls.cs:17, IslandEditor.Viewer\Water\WaterfallTextures.cs:9 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old OCEAN) | IslandEditor.Viewer\Passes\ReflectionPass.cs:17, IslandEditor.Viewer\Rendering\Dx12Viewer.Frame.cs:453, IslandEditor.Viewer\Rendering\Dx12Viewer.Reflection.cs:13, IslandEditor.Viewer\Rendering\ReflectionCamera.cs:6 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old REFLECTION-DESIGN) | IslandEditor.Viewer\Passes\ReflectionPass.cs:17 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old RIVER-FLOW-MAP) | IslandEditor.Viewer\Water\RiverFlowMap.cs:36, IslandEditor.Viewer\Water\RiverFlowMap.cs:392, IslandEditor.Viewer\Water\RiverFlowMap.cs:594 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old WATER-REFLECTION-MATH) | IslandEditor.Viewer\Rendering\ReflectionCamera.cs:7 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` (old WATERFALL-EFFECT-DATA) | IslandEditor.Sequence\IslandFileAudit.cs:148, IslandEditor.Sequence\WaterfallEffect.cs:18 | yes |
| `docs/archive/DECODED-ISLANDS-STUDY.md` | IslandEditor.Core\Data\TerrainMaterialMap.cs:16, IslandEditor.Core\Models\IslandPreviewAssets.cs:6, IslandEditor.Core\Models\Rd3dDefinition.cs:18 | **no** |
| `docs/archive/HARDCODE-SWEEP.md` | IslandEditor.Core\Models\IslandPreviewAssets.cs:12 | **no** |
| `docs/anno1800/water/ANNO1800-WATER.md` §K.X | IslandEditor.Viewer\Water\RiverFlowMap.cs:24, IslandEditor.Viewer\Water\RiverFlowMap.cs:53 | yes |
| `docs/anno1800/ANNO1800-12-PROPS-RENDER.md` | IslandEditor.Viewer\Assets\RdmMesh.Attributes.cs:65, IslandEditor.Viewer\Rendering\Dx12Viewer.ShippedPlants.cs:307 | yes |
| `docs/anno1800/ANNO1800-11-VEGETATION.md` | IslandEditor.Viewer\Rendering\VegDiag.cs:81 | yes |
| `docs/anno1800/water/ANNO1800-WATER.md` | IslandEditor.Core\Games\GameEngineTextureSet.cs:11 | yes |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | IslandEditor.Viewer\App\ViewerApp.cs:21, IslandEditor.Viewer\Terrain\TerrainHeightPages.Dump.cs:62 | yes |
| `docs/audit/INVENTED-AUDIT.md` | IslandEditor.Core\Games\GameEngineConstants.cs:15, IslandEditor.Core\Games\GameWaterFieldNames.cs:23 | **no** |
| `docs/audit/LIVE-READ-2026-11-06.md` | IslandEditor.Core\Games\GameEngineConstants.cs:34, IslandEditor.Core\Games\GameEngineConstants.cs:40, IslandEditor.Core\Games\GameProfiles.cs:26, IslandEditor.Core\Games\GameProfiles.cs:26, IslandEditor.Core\Games\GameProfiles.cs:101, IslandEditor.Core\Games\GameProfiles.cs:105 | **no** |
| `docs/audit/PROJECT-AUDIT-CORE.md` | IslandEditor.Core\Data\ActiveMapGridMaskCodec.cs:13, IslandEditor.Core\Data\RockSurfaceOptions.cs:9, IslandEditor.Core\Data\TerrainHeightEditState.cs:19, IslandEditor.Core\Data\TerrainHeightEncoding.cs:17, IslandEditor.Core\Data\TerrainHeightEncoding.cs:124, IslandEditor.Core\Data\TerrainHeightEncoding.cs:208, IslandEditor.Core\Data\TerrainVertexAttributeCodec.cs:132, IslandEditor.Core\Data\TintDetailOptions.cs:8, IslandEditor.Core\Games\GameEngineTextureSet.cs:24, IslandEditor.Core\Games\GameIslandFormats.cs:6, IslandEditor.Core\Games\GameIslandValidation.cs:6, IslandEditor.Core\Games\GameModPackaging.cs:8, IslandEditor.Core\Games\GameProfiles.cs:79, IslandEditor.Core\Games\GameWaterFieldNames.cs:22, IslandEditor.Core\Models\SurfaceDetailState.cs:13 | **no** |
| `docs/audit/PROJECT-AUDIT-SEQUENCE.md` | IslandEditor.Core\Models\SurfaceDetailState.cs:48 | **no** |
| `docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md` | IslandEditor.Sequence\IslandCatalog.cs:21 | yes |
| `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` | IslandEditor.Viewer\PropModels.cs:332 | yes |
| `docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md` | IslandEditor.Viewer\PropDescriptor.cs:543 | yes |
| `docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` | IslandEditor.Viewer\Assets\RdmMesh.cs:96 | yes |
| `docs/audit/RUNTIME-DELIVERY.md` | IslandEditor.Viewer\App\Program.Viewer.cs:107 | yes |
| `docs/audit/SCALE-CROSSREF-2026-11-07.csv` | IslandEditor.Sequence\IslandPropInstance.cs:13 | **no** |
| `docs/audit/SESSION-MAP-ARCHIVES-2026-11-07.md` | IslandEditor.Sequence\IslandFileAudit.cs:144 | **no** |
| `docs/engine/ARCHIVE-ORDER.md` | IslandEditor.Sequence\Program.cs:224, IslandEditor.Sequence\Program.cs:315 | **no** |
| `docs/engine/CAMERA-SEQUENCES.md` | IslandEditor.Sequence\IslandFileAudit.cs:149 | **no** |
| `docs/engine/ENGINE-AA-SSAO-BLOOM.md` | IslandEditor.Core\Games\GameProfiles.cs:26 | **no** |
| `docs/engine/ENGINE-ARCHIVE.md` | IslandEditor.Formats\Archive\RdaDirectory.cs:15, IslandEditor.Formats\Archive\RdaDirectory.cs:23, IslandEditor.Formats\Savegame\SavegameContainer.cs:36 | **no** |
| `docs/engine/ENGINE-ATMOSPHERE.md` | IslandEditor.Core\Games\GameWaterFieldNames.cs:19 | **no** |
| `docs/engine/ENGINE-BOOT-ORDER.md` | IslandEditor.Formats\Archive\GameFileDatabase.cs:92, IslandEditor.Formats\Archive\RdaDirectory.cs:15, IslandEditor.Formats\Archive\RdaDirectory.cs:37 | **no** |
| `docs/engine/ENGINE-DEBUGGING.md` | IslandEditor.Core\Games\EngineIni.cs:147, IslandEditor.Core\Games\GameProfiles.cs:21 | **no** |
| `docs/engine/ENGINE-POST-CONSTANTS.md` | IslandEditor.Sequence\IslandRenderDependencies.cs:18 | **no** |
| `docs/engine/ENGINE-PROP-SHADING.md` | IslandEditor.Viewer\ObjectConfig.cs:418, IslandEditor.Viewer\PropDescriptor.cs:77 | **no** |
| `docs/engine/ENGINE-SEQUENCE-ARCHIVES.md` | IslandEditor.Formats\Archive\RdaKeyStream.cs:13 | **no** |
| `docs/engine/ENGINE-SEQUENCE-ISLANDS.md` | IslandEditor.Sequence\IslandWater.cs:13 | **no** |
| `docs/engine/ENGINE-STREAMING.md` | IslandEditor.Core\Games\GameArchiveSet.cs:76 | **no** |
| `docs/engine/ENGINE-TERRAIN-SPLAT.md` | IslandEditor.Core\Games\GameProfiles.cs:26 | **no** |
| `docs/engine/ENGINE-TERRAIN-SURFACE.md` | IslandEditor.Core\Games\GameEngineConstants.cs:23, IslandEditor.Core\Games\GameProfiles.cs:26, IslandEditor.Core\Games\GameProfiles.cs:91 | **no** |
| `docs/engine/ENGINE-WATER.md` | IslandEditor.Core\Games\GameEngineConstants.cs:12, IslandEditor.Core\Games\GameProfiles.cs:87, IslandEditor.Core\Games\GameWaterFieldNames.cs:18 | **no** |
| `docs/engine/TERRAIN-BAKE.md` | IslandEditor.Sequence\IslandSceneLoader.cs:610 | **no** |
| `docs/ENGINEERING-STANDARDS.md` | IslandEditor.Viewer\Rendering\GpuRetirementQueue.cs:5 | **no** |
| `docs/GAME-RENDER-INVENTORY.md` | IslandEditor.Core\Games\GameObjectShaders.cs:16 | **no** |
| `docs/island/HEIGHT-PAGE.md` | IslandEditor.Core\Data\TerrainHeightEncoding.cs:15, IslandEditor.Core\Games\GameEngineConstants.cs:10, IslandEditor.Core\Games\GameIslandValidation.cs:13, IslandEditor.Formats\FileDb\HeightPageTerrain.cs:58 | **no** |
| `docs/island/MATERIAL-ID-SPACE.md` | IslandEditor.Core\Data\TerrainMaterialPackEncoding.cs:11 | **no** |
| `docs/island/PROP-MODELS.md` | IslandEditor.Sequence\IslandPlacementAssets.cs:882, IslandEditor.Sequence\IslandScaleAudit.cs:775, IslandEditor.Sequence\RdmBounds.cs:9, IslandEditor.Sequence\XmlAudit.cs:114, IslandEditor.Viewer\ObjectConfig.cs:175, IslandEditor.Viewer\ObjectConfig.cs:418, IslandEditor.Viewer\PlacementGraphic.cs:23, IslandEditor.Viewer\PropDescriptor.cs:10, IslandEditor.Viewer\PropModels.cs:14, IslandEditor.Viewer\PropModels.cs:98, IslandEditor.Viewer\PropModels.cs:99, IslandEditor.Viewer\PropModels.cs:486, IslandEditor.Viewer\PropModels.cs:778 | **no** |
| `docs/READER-FILEDB.md` | IslandEditor.Dds\Program.cs:19 | **no** |
| `docs/readers/READER-CTTPAGE.md` | IslandEditor.Formats\FileDb\HeightPageTerrain.cs:181 | **no** |
| `docs/readers/READER-FILEDB.md` | IslandEditor.Formats\Archive\GameFileChecksum.cs:46, IslandEditor.Formats\Archive\GameFileDatabase.cs:92, IslandEditor.Formats\FileDb\FileDbDocument.cs:209, IslandEditor.Viewer\PropDescriptor.cs:19 | **no** |
| `docs/readers/READER-RD3D-HEADER.md` | IslandEditor.Core\Data\TerrainMaterialMap.cs:15, IslandEditor.Core\Models\Rd3dDefinition.cs:17 | **no** |
| `docs/readers/READER-TMC.md` | IslandEditor.Core\Data\MeshCluster.cs:19, IslandEditor.Core\Data\MeshPage.cs:27, IslandEditor.Core\Data\MeshVertex.cs:19 | **no** |
| `docs/tools/SHADER-DECODE.md` | IslandEditor.Core\Games\GameEngineConstants.cs:25 | **no** |

## Appendix B — the 95 unresolved citations and where the file actually is

| cited path | first referrer | actual file today | kind |
|---|---|---|---|
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\ActiveMapGridMaskCodec.cs:13 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/readers/READER-TMC.md` | src\IslandEditor.Core\Data\MeshCluster.cs:19 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/readers/READER-TMC.md` | src\IslandEditor.Core\Data\MeshPage.cs:27 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/readers/READER-TMC.md` | src\IslandEditor.Core\Data\MeshVertex.cs:19 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\RockSurfaceOptions.cs:9 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TerrainHeightEditState.cs:19 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/island/HEIGHT-PAGE.md` | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:15 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:17 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:124 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TerrainHeightEncoding.cs:208 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/readers/READER-RD3D-HEADER.md` | src\IslandEditor.Core\Data\TerrainMaterialMap.cs:15 | `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` | moved |
| `docs/archive/DECODED-ISLANDS-STUDY.md` | src\IslandEditor.Core\Data\TerrainMaterialMap.cs:16 | `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` | moved |
| `docs/island/MATERIAL-ID-SPACE.md` | src\IslandEditor.Core\Data\TerrainMaterialPackEncoding.cs:11 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TerrainVertexAttributeCodec.cs:132 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Data\TintDetailOptions.cs:8 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/engine/ENGINE-DEBUGGING.md` | src\IslandEditor.Core\Games\EngineIni.cs:147 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/engine/ENGINE-STREAMING.md` | src\IslandEditor.Core\Games\GameArchiveSet.cs:76 | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | moved |
| `docs/island/HEIGHT-PAGE.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:10 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/engine/ENGINE-WATER.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:12 | `docs\anno1800\water\ANNO1800-WATER.md` | moved |
| `docs/audit/INVENTED-AUDIT.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:15 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/engine/ENGINE-TERRAIN-SURFACE.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:23 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/tools/SHADER-DECODE.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:25 | `docs\anno1800\ANNO1800-06-SHADERS-FXO.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:34 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameEngineConstants.cs:40 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameEngineTextureSet.cs:24 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameIslandFormats.cs:6 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameIslandValidation.cs:6 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/island/HEIGHT-PAGE.md` | src\IslandEditor.Core\Games\GameIslandValidation.cs:13 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameModPackaging.cs:8 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/GAME-RENDER-INVENTORY.md` | src\IslandEditor.Core\Games\GameObjectShaders.cs:16 | **NOT FOUND** | gone |
| `docs/engine/ENGINE-DEBUGGING.md` | src\IslandEditor.Core\Games\GameProfiles.cs:21 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/engine/ENGINE-AA-SSAO-BLOOM.md` | src\IslandEditor.Core\Games\GameProfiles.cs:26 | `docs\anno1800\ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | moved |
| `docs/engine/ENGINE-TERRAIN-SURFACE.md` | src\IslandEditor.Core\Games\GameProfiles.cs:26 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/engine/ENGINE-TERRAIN-SPLAT.md` | src\IslandEditor.Core\Games\GameProfiles.cs:26 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameProfiles.cs:26 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameProfiles.cs:26 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameProfiles.cs:79 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/engine/ENGINE-WATER.md` | src\IslandEditor.Core\Games\GameProfiles.cs:87 | `docs\anno1800\water\ANNO1800-WATER.md` | moved |
| `docs/engine/ENGINE-TERRAIN-SURFACE.md` | src\IslandEditor.Core\Games\GameProfiles.cs:91 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameProfiles.cs:101 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/audit/LIVE-READ-2026-11-06.md` | src\IslandEditor.Core\Games\GameProfiles.cs:105 | `docs\anno1800\ANNO1800-20-EXE-MAP-TOOLING.md` | moved |
| `docs/engine/ENGINE-WATER.md` | src\IslandEditor.Core\Games\GameWaterFieldNames.cs:18 | `docs\anno1800\water\ANNO1800-WATER.md` | moved |
| `docs/engine/ENGINE-ATMOSPHERE.md` | src\IslandEditor.Core\Games\GameWaterFieldNames.cs:19 | `docs\anno1800\ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Games\GameWaterFieldNames.cs:22 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/INVENTED-AUDIT.md` | src\IslandEditor.Core\Games\GameWaterFieldNames.cs:23 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/archive/DECODED-ISLANDS-STUDY.md` | src\IslandEditor.Core\Models\IslandPreviewAssets.cs:6 | `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` | moved |
| `docs/archive/HARDCODE-SWEEP.md` | src\IslandEditor.Core\Models\IslandPreviewAssets.cs:12 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/readers/READER-RD3D-HEADER.md` | src\IslandEditor.Core\Models\Rd3dDefinition.cs:17 | `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` | moved |
| `docs/archive/DECODED-ISLANDS-STUDY.md` | src\IslandEditor.Core\Models\Rd3dDefinition.cs:18 | `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` | moved |
| `docs/audit/PROJECT-AUDIT-CORE.md` | src\IslandEditor.Core\Models\SurfaceDetailState.cs:13 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/audit/PROJECT-AUDIT-SEQUENCE.md` | src\IslandEditor.Core\Models\SurfaceDetailState.cs:48 | `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | moved |
| `docs/READER-FILEDB.md` | src\IslandEditor.Dds\Program.cs:19 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/DDS-READER.md` | src\IslandEditor.Dds\Program.cs:331 | `docs\anno1800\ANNO1800-05-TEXTURES-DDS-PNG.md` | moved |
| `docs/DDS-FORMATS.csv` | src\IslandEditor.Dds\Program.cs:403 | **NOT FOUND** | gone |
| `docs/DDS-FORMATS.csv` | src\IslandEditor.Dds\Program.cs:495 | **NOT FOUND** | gone |
| `docs/DDS-READER.md` | src\IslandEditor.Dds\Program.cs:726 | `docs\anno1800\ANNO1800-05-TEXTURES-DDS-PNG.md` | moved |
| `docs/DDS-FORMATS.csv` | src\IslandEditor.Dds\Program.cs:726 | **NOT FOUND** | gone |
| `docs/readers/READER-FILEDB.md` | src\IslandEditor.Formats\Archive\GameFileChecksum.cs:46 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/readers/READER-FILEDB.md` | src\IslandEditor.Formats\Archive\GameFileDatabase.cs:92 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/ENGINE-BOOT-ORDER.md` | src\IslandEditor.Formats\Archive\GameFileDatabase.cs:92 | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | moved |
| `docs/engine/ENGINE-ARCHIVE.md` | src\IslandEditor.Formats\Archive\RdaDirectory.cs:15 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/ENGINE-BOOT-ORDER.md` | src\IslandEditor.Formats\Archive\RdaDirectory.cs:15 | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | moved |
| `docs/engine/ENGINE-ARCHIVE.md` | src\IslandEditor.Formats\Archive\RdaDirectory.cs:23 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/ENGINE-BOOT-ORDER.md` | src\IslandEditor.Formats\Archive\RdaDirectory.cs:37 | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | moved |
| `docs/engine/ENGINE-SEQUENCE-ARCHIVES.md` | src\IslandEditor.Formats\Archive\RdaKeyStream.cs:13 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/readers/READER-FILEDB.md` | src\IslandEditor.Formats\FileDb\FileDbDocument.cs:209 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/island/HEIGHT-PAGE.md` | src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:58 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/readers/READER-CTTPAGE.md` | src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs:181 | `docs\anno1800\ANNO1800-09-TERRAIN-PAGES-MESH.md` | moved |
| `docs/engine/ENGINE-ARCHIVE.md` | src\IslandEditor.Formats\Savegame\SavegameContainer.cs:36 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/audit/SESSION-MAP-ARCHIVES-2026-11-07.md` | src\IslandEditor.Sequence\IslandFileAudit.cs:144 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/CAMERA-SEQUENCES.md` | src\IslandEditor.Sequence\IslandFileAudit.cs:149 | `docs\anno1800\ANNO1800-18-CAMERA-WINDOW-INPUT.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Sequence\IslandPlacementAssets.cs:882 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/audit/SCALE-CROSSREF-2026-11-07.csv` | src\IslandEditor.Sequence\IslandPropInstance.cs:13 | `docs\anno1800\audit\SCALE-CROSSREF-2026-11-07.csv` | moved |
| `docs/engine/ENGINE-POST-CONSTANTS.md` | src\IslandEditor.Sequence\IslandRenderDependencies.cs:18 | `docs\anno1800\ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Sequence\IslandScaleAudit.cs:775 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/engine/TERRAIN-BAKE.md` | src\IslandEditor.Sequence\IslandSceneLoader.cs:610 | `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | moved |
| `docs/engine/ENGINE-SEQUENCE-ISLANDS.md` | src\IslandEditor.Sequence\IslandWater.cs:13 | `docs\anno1800\ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | moved |
| `docs/engine/ARCHIVE-ORDER.md` | src\IslandEditor.Sequence\Program.cs:224 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/ARCHIVE-ORDER.md` | src\IslandEditor.Sequence\Program.cs:315 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Sequence\RdmBounds.cs:9 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Sequence\XmlAudit.cs:114 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/ENGINEERING-STANDARDS.md` | src\IslandEditor.Viewer\Rendering\GpuRetirementQueue.cs:5 | `docs\process\ENGINEERING-STANDARDS.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\ObjectConfig.cs:175 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/engine/ENGINE-PROP-SHADING.md` | src\IslandEditor.Viewer\ObjectConfig.cs:418 | `docs\anno1800\ANNO1800-12-PROPS-RENDER.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\ObjectConfig.cs:418 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PlacementGraphic.cs:23 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropDescriptor.cs:10 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/readers/READER-FILEDB.md` | src\IslandEditor.Viewer\PropDescriptor.cs:19 | `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` | moved |
| `docs/engine/ENGINE-PROP-SHADING.md` | src\IslandEditor.Viewer\PropDescriptor.cs:77 | `docs\anno1800\ANNO1800-12-PROPS-RENDER.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropModels.cs:14 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropModels.cs:98 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropModels.cs:99 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropModels.cs:486 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
| `docs/island/PROP-MODELS.md` | src\IslandEditor.Viewer\PropModels.cs:778 | `docs\anno1800\ANNO1800-04-RDM-MESH-SKELETON.md` | moved |
