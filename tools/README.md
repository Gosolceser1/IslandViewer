# tools/

Every script here resolves the game at run time and works on Anno 1800 **and** Anno 117 where the
format allows it. The selector, the profile table and the per-script status are documented in
[`docs/tooling/DUAL-GAME-SCRIPTS.md`](../docs/tooling/DUAL-GAME-SCRIPTS.md).

The .NET tool projects build with the rest of the repository from one solution:
`dotnet build IslandEditor.slnx` at the repository root (24 projects; the `src/` projects the tools
reference build as dependencies). The scripts that a document or a gate names are **stable
entry points** and stay where they are; only the unreferenced ones are grouped under `scripts/`.

## Shared

| file | role |
|---|---|
| `gameroot.py` | the one install resolver: `ANNO_GAME_DIR` → `ANNO1800_DIR` → Steam roots; `--profile 1800\|117`; discovers `file.db` / `file_h.db`, `checksum.db` / `checksum_h.db`, `Anno1800.exe` / `Anno117.exe` |

Python tools add `tools/` to `sys.path`, because the repository runs them with `python -I`:

```python
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import gameroot
```

## Maintained tools

| path | what it does |
|---|---|
| `projects/RdaConsole/` | archive console: `gameindex`, `info`, `read`, `inspect`, `survey`, `extract`, `verify` |
| `FileDbDiff/` | FileDB probes: `file_db_diff.py` (index vs RDA diff), `filedb_layout_probe.py`, `filedb_path_lookup.py`, `format_audit.py` |
| `annore/` | reverse-engineering workbench: `ghidra.ps1` (PyGhidra), `ghidra_session.py`, `ghidra_cli.py`, `ghidra_power.py`, `pe_inspect.py`, `parse_fileio.py`, `apply_types.py`, `live_read.py`, `live_state.py`, `inventory_view.py` |
| `shaderprep/` | FX9 → DXC preprocessing, include closure, `.fxo` define parser |
| `docs/` | doc-system tools (`doc_gate.py` census/build, `doc_move.py`, `p1_drop_stubs.py`, `p2_lifecycle.py`) and `SYMBOLS-117-1800.md` |
| `projects/HardcodeAudit/`, `projects/DdsAudit/`, `projects/ShaderAudit/`, `projects/SoundAudit/`, `projects/PredefinedTrace/` | project audits |
| `projects/DdsChainAudit/` | every shipped `.dds`: format, kind (2D/cube/array/volume), mips, and whether the declared mip chain equals the stored bytes; writes a CSV of all 160,374 files (`docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md`) |
| `projects/DdsDecodeCompare/` | the viewer's CPU block decoder vs the D3D12 hardware decode of the same blocks; `--synth` (BC1/2/3 4-colour proof), `--bc3audit`, `--bc1ref`, `--srgb` |
| `RDA-Reader-Tools/` | the shipped third-party RDA reader (do not modify) |

## Scripts

One-off analyses and gates. They take a file or a folder, so they are already game-agnostic. A script that a
document or a gate names is a **stable entry point** and stays at the root of `tools/`; the rest are grouped:

| path | input |
|---|---|
| `scripts/render/crop-mean.ps1`, `scripts/render/crop-zoom.ps1` | PNG paths |
| `scripts/render/veg-gallery.ps1`, `scripts/render/veg-region-before-after.ps1` | a vegetation scene / island |
| `scripts/ghidra/re-corpus.ps1` | a Ghidra project; dumps the corpus for grep |

## Root entry points (named by a doc or a gate)

| script | input |
|---|---|
| `omission_baseline.py` | viewer run logs (`%LOCALAPPDATA%\IslandEditor\log\runs`) |
| `warnings_report.py` | one viewer run dir; writes every Warning/Error event to CSV + Markdown with code counts |
| `scan-placements.ps1` | `-Game <folder>` or the viewer's own resolution |
| `measure-luma.ps1` | PNG paths |
| `study_islands.py` | a `maindata` or an extracted island folder |
| `scan_quality.py` | a `maindata` folder |
| `imageinfos.py`, `rda_entry.py` | one file |
| `mine_render_xml.py`, `render_clues.py`, `xml_values.py`, `xref_elements.py`, `xref_render_names.py` | a folder / JSON / exe |

## Rules

- Never write to a game install; read with `rb` / `FileAccess.Read`.
- Never type an install path. The game is chosen by argument or profile.
- A tool that cannot handle a format says so with `NOT FOUND` and the reason; it never returns a
  plausible empty result.
- The depended-on readers (`RDA-Reader-Tools`, `FileDBReader`/`AnnoMods.BBDom`, `texconv`) are not
  modified.
