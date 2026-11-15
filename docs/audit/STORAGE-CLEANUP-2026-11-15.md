# Storage cleanup — 2026-11-15

Game: tool        Topic: process
Status: current
Last verified: 2026-11-15
Supersedes: the archive step in `docs/process/REFACTOR-EXECUTION-2026-11-15.md`
Superseded by: -

The refactor brief of 2026-11-15 changed the storage policy: **delete regenerable data instead of
archiving it**. The earlier move to `C:\Users\vadim\Desktop\IslandEditor-Old-data\` with junctions in
the repository is superseded; the junctions were removed and the following trees deleted.

## Deleted (measured before removal)

| tree | size | files | why it is safe |
|---|---:|---:|---|
| `IslandEditor-Old-data\dist` | 253.9 MB | 421 | published viewer build; regenerable with `dotnet publish` |
| `IslandEditor-Old-data\workspace` | 128.0 MB | 809 | run/quarantine scratch from 2026-11-06…09; the brief names it as leftover |
| `IslandEditor-Old-data\work` | 7,550.5 MB | 11,770 | snapshots (`ocean117/ctl|snap|snap-base`), repeated `test-run*` outputs, probes; only 5 files were `*.md`, all generic README copies. Findings from these runs live in `docs/` |
| `IslandEditor-Old-data\reference` | 863.8 MB | 98,499 | extracted game assets, decoded files and shipped shader copies; re-extractable from `<game>\maindata` with the scripts in `tools/annore` (`extract_shaders.py`, `--dump-island`, `--doc-save`) |
| **total** | **8,796.2 MB** | **111,499** | |

Deletion was verified against the explicit absolute paths under the data folder; no repository file
was removed by this pass.

## Kept

| item | size | why |
|---|---:|---|
| `IslandEditor-Old-data\external` | 262.2 MB / 1,045 files | vendored third-party modding guide (moved out of `docs/` on 2026-11-14). Not regenerable from the installation and not part of the evidence base; keep until its owner says otherwise |
| `IslandEditor-Old-data\cleanup-gates` | 108.5 MB / 53 files | characterization evidence for the loader splits: five fingerprint files (13 MB each), their status TSVs, the current `viewer-step4` binary and three frame baselines. Intermediate binaries and raw per-island logs were deleted |
| `src`/`tests` `bin`/`obj` | 96.2 MB | rebuildable; deleted with `dotnet clean` after the in-flight teammate build, recorded in the same round |

## Not deleted, and why

- `third_party/` — build input (`HintPath`s in three csproj, plus `AgilityRuntimeTests` discovers the
  repo root by looking for it). Not regenerable without re-downloading the exact versions.
- `tools/Anno1800.exe`, `Anno117.exe`, Ghidra distributions and `.bndb` databases — inputs for the
  reverse-engineering work, not build outputs. Their removal would force a re-install/re-analysis and
  is outside what the brief authorises (it names extracted files and decompiler *output*, not the
  analysis tools themselves).

## Frame baselines (the brief's renderer gate)

Captured from the step-4 binary at 1280×720, `--scene-time 12.5 --warmup 1`, stored under
`cleanup-gates\frames`:

| island | SHA-256 of the PNG | determinism |
|---|---|---|
| Anno 1800 `moderate_l_01` | `88DED0E204A92F694BAA0247D3DF4A709A63B58A5F64D6EEC6B6EB06849B4C6A` | repeated render gave the same hash |
| Anno 117 `celtic_island_large_01` | `4322A9C193DE3F2AB53B307E738573D037755007BB3EECB8394CD781B6B94D88` | one capture; re-check before the first renderer change |
| Anno 117 `celtic_island_3rdparty_pirate_01` | `853C1AB2900190F5…` | one capture |

Any renderer/PSO change must reproduce these hashes before it is accepted.
