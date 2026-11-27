# Build

Game: 1800        Topic: process
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Five projects, one reader stack and one renderer:

```
src\IslandEditor.Core\        GameInstall, GameProfiles, GamePathTable, models, localization
src\IslandEditor.Formats\     RDA 2.2, FileDB (reader/writer), file.db index, checksum
src\IslandEditor.Dds\         DDS header/format reader shared by the tools
src\IslandEditor.Sequence\    sequence reader + probes (SequenceCore)
src\IslandEditor.Viewer\      DX12 island renderer (IslandViewer)
third_party\                  AnnoMods.BBDom (FileDB), Vortice/DXC (DX12), SharpGLTF
tools\                        RdaConsole, DdsAudit, FileDbDiff, RDA-Reader-Tools (texconv), annore (Ghidra)
docs\                         format readers, engine/RE notes, audits
```

## Build

```powershell
dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Debug
```

## Run the viewer

The viewer reads **only** `<game>\maindata` (`GameFileDatabase.Open` -> `RdaFileSystem` ->
`ArchiveGameDataSource`). There is no package or extracted-folder source; `--package` is refused.

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$viewer = "src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"

dotnet $viewer --list-islands $game
dotnet $viewer $game moderate_l_01 --screenshot frame.png --size 1280x720
dotnet $viewer $game moderate_l_01 --dump-props
```

Useful options: `--size WxH`, `--screenshot <png>`, `--dump-props`, `--no-props`, `--no-tint`,
`--no-water`, `--level <n>`, `--yaw/--pitch/--distance/--target`, `--stream-budget`,
`--stream-walk`, `--stream-shots`, `--trace-reader`, `--probe`, `--software`.

## Run the sequence probe

```powershell
$core = "src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll"
dotnet $core "<game folder>" [islandName]
```

It prints, in order:

1. `file.db` - version, live/deleted/resident counts, archive count, MD5;
2. `checksum.db` - verified from that MD5;
3. archives - the `ArchiveFiles` order;
4. the boot documents - `assets.xml`, `properties.xml`, `templates.xml` with archive, offset and size;
5. the island - `gamedata.data` and `rd3d.data` records;
6. the rd3d header - typed by the shipped `FileDbSchema`;
7. the island names - ambient and vegetation, read from `gamedata.data`;
8. the island bundle and its live page set;
9. the 10-step sequence verification (each step's result is what the next one needs).

Nothing in that list is a hardcoded island, ambient or material-set table.

## Run the unit tests

```powershell
dotnet test tests\IslandEditor.Tests -c Release
```

`tests\IslandEditor.Tests` (xUnit) covers pure logic that needs no game install: the log's
omission/not-found codes and confidence/evidence parsing, the near-grid cell plan, and the reader
audit's band/extent findings. `-c Release` keeps the Debug viewer binary untouched while a population
gate is running from it. The population gates below remain the acceptance test for rendering.

## Population-wide gates

```powershell
# every .a7minfo, no filter
dotnet $core --island-audit $game island-audit-all.csv

# scene + placement load for every playable island
dotnet $viewer --list-islands $game
# then one --dump-props run per island; 0 unresolved reference(s) or a classified RenderOmission

# one headless frame per island
dotnet $viewer $game <island> --screenshot <png> --size 64x64
```

The current results and report paths are in `docs\anno1800\audit\ALL-ISLAND-TESTS.md`.

## Tools

| Tool | Command |
|---|---|
| RDA / index | `tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe info "<game>"` |
| DDS inventory | `dotnet tools\DdsAudit\bin\Debug\net10.0\DdsAudit.dll "<game>" --out report.md` |
| file.db probe | `python tools\FileDbDiff\filedb_layout_probe.py` / `filedb_path_lookup.py` |
| format inventory | `python tools\FileDbDiff\format_audit.py --out docs\anno1800\readers\FORMAT-INVENTORY.md` |
| DDS conversion | `tools\RDA-Reader-Tools\texconv.exe` |
| Ghidra queries | `tools\annore\ghidra.ps1 info` (see `AGENTS.md`) |
