# IslandViewer

Anno 1800 island/engine workspace built around **Island Viewer** (`IslandViewer.exe`): a DX12 viewer
that reconstructs the game's islands from the shipped `maindata`, the format readers, and the
reverse-engineering knowledge base behind them.

The solution and its projects still carry the historical `IslandEditor.*` names
(`IslandEditor.slnx`, `src/IslandEditor.Viewer` with `<AssemblyName>IslandViewer</AssemblyName>`); the
product and the repository are **IslandViewer**.

## Start here

| document | purpose |
|---|---|
| `AGENTS.md` | binding working rules (game data only, evidence before claims, all-island gates) |
| `docs/README.md` | the single entry point to the documentation tree — every index is linked from it |
| `docs/process/ENGINEERING-STANDARDS.md` | binding rules for every change |
| `docs/process/clean-code.md` | the code-quality rules |
| `docs/anno1800/ANNO1800-00-INDEX.md` | Anno 1800 subsystem knowledge (33 documents + evidence TSVs) |
| `docs/anno117/ANNO117-00-INDEX.md` | Anno 117 read-only reference |
| `docs/evidence/INDEX.md` | dated, immutable run evidence |
| `docs/anno1800/readers/` | per-format readers (`.rda`, `.a7minfo`, `.ctt`, `.tmc`, `.dds`, `.fxo`, …) |

## Gallery

Headless captures of IslandViewer's own renderer, reconstructed from the shipped island documents.
Region stills are 1600×900 (the water table's close-ups are 960×540). The animated GIFs are
**fixed-camera** frame sequences: only the water and the waterfall particles move, the camera does not. No game installation data is included in this
repository.

<table>
  <tr>
    <td><img src="docs/media/old-world.jpg" width="420" alt="Old World island"></td>
    <td><img src="docs/media/cape-trelawney.jpg" width="420" alt="Cape Trelawney island"></td>
  </tr>
  <tr>
    <td><b>Old World</b> — <code>moderate_l_01</code></td>
    <td><b>Cape Trelawney</b> — <code>moderate_c_01</code></td>
  </tr>
  <tr>
    <td><img src="docs/media/arctic.jpg" width="420" alt="Arctic island"></td>
    <td><img src="docs/media/enbesa.jpg" width="420" alt="Enbesa island"></td>
  </tr>
  <tr>
    <td><b>The Passage / Arctic</b> — <code>colony03_a03_01</code></td>
    <td><b>Enbesa</b> — <code>colony02_l_05</code></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><img src="docs/media/new-world.jpg" width="420" alt="New World island"></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><b>New World</b> — <code>colony01_l_01</code></td>
  </tr>
</table>

### Water and waterfalls — every region

Fixed-camera captures, one per region: a 1600×900 still and a short animated GIF. Only the water and
the waterfall particles move — the camera does not. Waterfalls are the viewer's baked particle streams
(`waterfall_*.cfg` / `.rdp`), placed by the island's own effect objects.

<table>
  <tr><th>Region</th><th>Still</th><th>Water animation</th></tr>
  <tr>
    <td><b>Old World</b><br><code>moderate_l_14_river_01</code><br>river and cascades</td>
    <td><img src="docs/media/water-old-world.jpg" width="300" alt="Old World river and cascades"></td>
    <td><img src="docs/media/water-old-world.gif" width="320" alt="Old World river animation"></td>
  </tr>
  <tr>
    <td><b>Cape Trelawney</b><br><code>moderate_3rdparty06_01</code><br>cliff, sea, balloon and lighthouse</td>
    <td><img src="docs/media/water-cape-trelawney.jpg" width="300" alt="Cape Trelawney cliff and sea"></td>
    <td><img src="docs/media/water-cape-trelawney.gif" width="320" alt="Cape Trelawney sea animation"></td>
  </tr>
  <tr>
    <td><b>New World</b><br><code>colony01_c_01</code><br>waterfalls and coast</td>
    <td><img src="docs/media/water-new-world.jpg" width="300" alt="New World waterfalls and coast"></td>
    <td><img src="docs/media/water-new-world.gif" width="320" alt="New World waterfall animation"></td>
  </tr>
  <tr>
    <td><b>Enbesa</b><br><code>colony02_l_05</code><br>savanna river and sea</td>
    <td><img src="docs/media/water-enbesa.jpg" width="300" alt="Enbesa river and sea"></td>
    <td><img src="docs/media/water-enbesa.gif" width="320" alt="Enbesa river animation"></td>
  </tr>
  <tr>
    <td><b>Arctic</b><br><code>colony03_a03_01</code><br>ice coast and igloo camp</td>
    <td><img src="docs/media/water-arctic.jpg" width="300" alt="Arctic ice coast"></td>
    <td><img src="docs/media/water-arctic.gif" width="320" alt="Arctic ice-coast animation"></td>
  </tr>
</table>

## Layout

```
src/IslandEditor.Viewer     IslandViewer: the DX12 viewer and WPF host
src/IslandEditor.Sequence   island/session loading, settings, CLI (SequenceCore)
src/IslandEditor.Formats    archives, FileDB, effects, images
src/IslandEditor.Core       shared types and profiles
src/IslandEditor.Dds        DDS inspector
tests/IslandEditor.Tests    xunit suite (723 tests)
tools/projects              standalone C# tools (RdaConsole, DdsAudit, ShaderAudit, …)
tools/annore/re             reproducer scripts for the exe knowledge (Python)
tools/annore/shipped        shipped-data probes (C#)
tools/annore/ghidra.ps1     the Ghidra wrapper
third_party                 tracked vendored build inputs (see third_party/README.md)
docs/anno1800               Anno 1800 subsystem knowledge + evidence TSVs
docs/anno117                Anno 117 reference
docs/evidence               dated run reports
docs/generated              generated listings
docs/process                standards, the RE method, docs system, ownership table
docs/tooling                per-tool notes (dual-game scripts, Binary Ninja)
```

## Build

One solution covers the viewer, the readers, the tests and every tool (24 projects):

```
dotnet build IslandEditor.slnx -c Release
dotnet test  IslandEditor.slnx -c Release      # 723 tests
```

Warnings are errors (`Directory.Build.props`), so a build that succeeds has no warnings. The
vendored libraries the projects reference are tracked under `third_party/`, so a clone builds
without a network fetch.

## Run

```
# over the game's own install: a bare launch asks which game first (real shipped logos)
IslandViewer

# what is installed, without a window
IslandViewer --list-games

# one game, skipping the picker
IslandViewer --game 117
IslandViewer --game 1800 moderate_l_01 --screenshot out.png --size 320x180

# one frame from a folder you name
IslandViewer "<game>" <islandStem> --screenshot out.png --size 320x180

# all-island placement gate (one process)
IslandViewer --scan-placements

# all-island reader audit
SequenceCore --island-audit "<game>" island-audit.csv
```

The game is installed at
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`; only `<game>\maindata` is read.

## Rules that are not negotiable

- Every island/material/geometry value comes from the shipped game data, never from a viewer
  constant. A missing value is printed as `RenderOmission` / `NOT FOUND`, not guessed.
- A claim is only "confirmed" when two independent methods agree; otherwise it is marked inferred
  or open.
- A single island is a smoke check. Acceptance needs the all-island gates in `AGENTS.md`.

## License

The original source code, tests and tooling are **MIT-licensed** — see [LICENSE](LICENSE). Anno 1800 /
Anno 117 names, assets and game-derived data belong to Ubisoft Entertainment and are **not** covered by
that license; see [NOTICE.md](NOTICE.md) for the full disclaimer and third-party components.
