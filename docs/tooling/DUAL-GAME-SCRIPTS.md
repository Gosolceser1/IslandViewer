# Running the tools against Anno 1800 or Anno 117

Game: tool        Topic: tools
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Every script that needs a game install resolves it at run time. No script carries an install path,
and no script assumes `file.db` when the install ships `file_h.db`.

The script layout and the maintained/one-off split are in [`tools/README.md`](../../tools/README.md).

## The selector

One resolver, `tools/gameroot.py`, is imported by the Python tools (add `tools/` to `sys.path`; the
repository runs Python with `-I`, which drops the script directory). Resolution order:

1. `--game <folder>` (per-tool argument, where the tool has one)
2. `ANNO_GAME_DIR` — the install folder, not `maindata`; any game
3. `ANNO1800_DIR` — kept for existing invocations and for the viewer
4. `%ProgramFiles(x86)%\Steam\steamapps\common\<install name>`
5. `%ProgramFiles%\Steam\steamapps\common\<install name>`

The install *location* is machine state, resolved from the environment. The install *content* is only
ever read from the files found there.

## The profiles

`--profile 1800|117` (or `ANNO_PROFILE`) chooses the game. Without it, the first install found wins,
with Anno 1800 first so an existing 1800 invocation produces exactly the output it produced before.

| key | display name | index | checksum | executable | confirming archive |
|---|---|---|---|---|---|
| `1800` | Anno 1800 | `maindata\file.db` | `checksum.db` | `Bin\Win64\Anno1800.exe` | `data0.rda` |
| `117` | Anno 117 - Pax Romana | `maindata\file_h.db` | `checksum_h.db` | `Bin\Win64\Anno117.exe` | `config.rda` |

This table mirrors `src/IslandEditor.Core/Games/GameProfiles.cs` / `GameInstallEvidence`:

```
GameInstallEvidence(ExecutablePath, ArchiveFolder, ConfirmingArchivePatterns, SteamAppId)
```

Only the 1800 profile exists in the C# `GameProfiles.All` today. The 117 row here is install
*discovery*; it does not claim the 117 island format is decoded.

### Proven, not inferred

- `file_h.db` is 148,229,944 B, `checksum_h.db` is 32 B, and there is **no** `file.db` in the 117
  `maindata` (measured 2026-11-07). The 117 exe carries wide `maindata/file_h.db` at `0x54A3738` and
  `maindata/checksum_h.db` at `0x54A3780`.
- `checksum_h.db` = `md5(md5(file_h.db) + "\r\n" + "5443083368c9be33b50e3fdb3a8fa287")`, the same
  formula and the same salt as Anno 1800; the salt sits at `Anno117.exe:0x54A3690`.
- The 117 install has 42 `.rda` and no `data0.rda`; `config.rda` is the archive the index names
  first, which is why it is the confirming archive.
- `file_h.db` is FileDB v3 with the same footer, chunk framing and dictionaries, but **different
  schema ids** (`FileMap=3, FileTree=4, PathMap=5` against 1800's `FileTree=3, PathMap=4,
  FileMap=5`), 8 attributes instead of 11, and a flat `ArchiveMap > FileMap` with an 8-byte opaque
  key instead of a path. See `docs/anno117/FORMAT-SURVEY.md`.

## Ghidra workbench

`ghidra.ps1 --game 1800|117` selects the executable **and** the project, corpus and inventory
directories, so a 117 pass never touches the 1800 analysis:

| | Anno 1800 | Anno 117 |
|---|---|---|
| project | `ghproj_anim` (empty in this environment; `--project ghproj_claude` works) | `ghproj_117` (208,553 `.pdata` functions, `-noanalysis`) |
| program | `/Anno1800.exe` | `/Anno117.exe` |
| corpus | `<root>\corpus` | `<root>\corpus-117` |
| inventory | `<root>\inventory` | `<root>\inventory-117` |
| `apply_types.py` | applies the 1800 types | **refuses** — the addresses are 1800's |
| `modloader_sigs.py` | applies the 1800 signatures | **refuses** — a 117 set must be recovered |
| `live_read.py`, `live_state.py` | reads live 1800 RVAs | **refuses** — the RVAs are 1800's |

An explicit `--project`, `--program` or `--corpus-dir` still wins, and the `ANNO_PROJECT`,
`ANNO_PROGRAM`, `ANNO_CORPUS` variables are honoured. The wrapper marks its own exports
(`ANNO_FROM_WRAPPER`) so a second invocation in the same shell does not mistake them for user
choices.

What the 117 project can already do, and the first data→exe references it produced:
`docs/anno117/10-GHIDRA.md`.

## Status per script

| script | game selection | on Anno 1800 | on Anno 117 |
|---|---|---|---|
| `tools/projects/RdaConsole` | `gameindex`/`info`/`read` take the install folder | unchanged output | `gameindex` reads the index: `file_h.db v3 live=429,641 deleted=22,836 archives=42`; `info`/`read`/`inspect` work on all 42 archives |
| `tools/FileDbDiff/file_db_diff.py` | `--game`, `--maindata`, `--profile` | unchanged output | fails loudly: structure ids are not the 1800 tree; names the 117 layout |
| `tools/FileDbDiff/filedb_path_lookup.py` | `--file`, `--profile` | unchanged | works — binds attributes by name |
| `tools/FileDbDiff/filedb_layout_probe.py` | `--file`, `--profile` | unchanged | works — reports 452,477 `FileName` records |
| `tools/FileDbDiff/format_audit.py` | `--file`, `--profile` | unchanged | works — 429,641 live files |
| `tools/annore/ghidra.ps1` | `--game 1800\|117`, `--program`, `ANNO_PROGRAM` | unchanged | `--game 117` opens `/Anno117.exe`; no 117 project exists yet, so the open fails with the project error |
| `tools/annore/pe_inspect.py` | positional exe, else `gameroot` | unchanged | works on `Anno117.exe` |
| `tools/annore/parse_fileio.py` | `--game-root`, `--install`; the filter defaults to the resolved folder name | unchanged when the env var is set | works; with no filter source it says `NOT FOUND` and turns the filter off |
| `tools/annore/apply_types.py` | `ANNO_TYPES_PROJECT*` | unchanged | refuses: `apply_types.py carries Anno 1800 addresses` |
| `tools/annore/live_read.py`, `live_state.py` | `ANNO_EXE` | unchanged | refuses: the RVA chains are Anno 1800's |
| `tools/scan-placements.ps1` | `-Game <folder>` | unchanged | the viewer reports the unsupported index |
| `docs/anno1800/reference/testings/VisualTest.ps1` | `-GameFolder`, `ANNO_GAME_DIR`, `ANNO1800_DIR` | unchanged | resolves the install; the viewer reports the unsupported index |
| `Run-IslandViewer.cmd` | forwards `<gameFolder>` | unchanged | same |

Scripts that already took a file or folder argument are game-agnostic and were not changed:
`imageinfos.py`, `measure-luma.ps1`, `mine_render_xml.py`, `omission_baseline.py`, `rda_entry.py`,
`render_clues.py`, `scan_quality.py`, `study_islands.py`, `xml_values.py`, `xref_elements.py`,
`xref_render_names.py`, and the `tools/shaderprep/*` set.

## Why some tools refuse Anno 117

`apply_types.py`, `live_read.py` and `live_state.py` carry **Anno 1800 addresses** (Ghidra data
types, RVA chains). Reading another executable at those offsets produces plausible wrong numbers, so
each prints `NOT FOUND` with the reason and stops. A 117 version needs 117 addresses recovered from
`Anno117.exe` first — it is not a parameter change.

## The 1800 output check

Every changed script was run on Anno 1800 before and after; the summary lines compared:

```
RdaConsole gameindex   file.db v3  live=442,067  deleted=606,849  resident=5,278  buffers=4  archives=38
file_db_diff           records parsed 7,757,227 · archives 38 · files 1,048,916 · mismatches 0
format_audit           extensions 117 · files 442,067 · bytes 80,587,678,611
```

The C# side (`IslandEditor.Formats`, `IslandEditor.Sequence`, the viewer) builds with 0 warnings and
198/198 tests pass.
