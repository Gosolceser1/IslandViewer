# Coverage — what is tested, what is not

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Every row is a domain the game ships. "Tested" means a run whose log exists in this folder.

## Tested

| Domain | Size | Test | Report |
|---|---|---|---|
| Index (`file.db`) | 442,067 live, 38 archives | `SequenceCore --archive-audit` (merge, duplicates, location) and `--verify-all` (every member read) | console, `..\..\archive\testings\index-verify.md` |
| Islands | 301 `.a7minfo` (300 playable + 1 benchmark fixture) | `SequenceCore --island-audit`, no island filter | `%TEMP%\opencode\island-audit-all.csv` |
| Island pages | 78,886 in the index (52,547 `.ctt` + 26,339 `.tmc`) | every page decoded by the reader audit; render smoke per island | `island-audit-all.csv`, `island-render-all-tint.csv` |
| Page sets | per island | height/tint/mesh sets derived from `rd3d` and matched to the index | `island-audit-all.csv` |
| Props | 15,927 entries, 2,181,668 instances | `IslandViewer --dump-props`: every path resolved, every index in range | `%TEMP%\opencode\island-material-all.csv` |
| Materials | 20 shipped sets | set resolution from `rd3d MaterialSetFileName`, material list, textures | `AUDIT-MATERIALS.md` |
| Textures of materials | 560 `.dds` per set | `.psd` → `<stem>_N.dds` mip chain | `AUDIT-MATERIALS.md` |
| Renders | 300 islands, one frame each; one render per world size | `IslandViewer --screenshot` (terrain, materials, props, tint, water, camera, DX12) | `%TEMP%\opencode\island-render-all-tint.csv` |
| Compiled shaders | 56,832 `.fxo` | FileDB decode + DXBC extraction + fxc disassembly | `AUDIT-SHADERS.md` |
| DDS corpus | 160,374 | classifier vs texconv, 0 unknown | `docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md` (earlier run) |
| Sound | 59 `.bnk`, 70,997 `.wem` | chunk walk, codecs, DIDX | `docs/anno1800/readers/SOUND-INVENTORY.md` (earlier run) |
| Streaming | 2 islands (475 pages) | 8 MiB budget, evictions, byte-identical re-read, 0 writes | `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` |

The gate table and the population failures fixed are in `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.

## Not tested yet

| Domain | Count | Why it matters |
|---|---:|---|
| `.a7t` session templates | 93 | the session → island list link |
| `.a7tinfo` session metadata | 93 | per-session metadata (`.a7minfo` is read by the reader audit) |
| `.rdm` animations | 23,790 | object animation clips |
| `.cfg` / `.ifo` / `.bfg` models | ? | the objects placed on the island |
| `.prp` / `.brp` prop contents | 653 distinct | only existence is checked today |
| localization texts | 15 languages | UI only, low priority |
| `data/infotips` | 498 | UI only, low priority |
| `.bk2` videos | ? | intro/menu, not island |
| `assets.xml` / `properties.xml` / `templates.xml` | 289 MB + 2 | the asset database itself |

## Next runs

1. `SequenceCore --verify-all "<game>" "docs\anno1800\archive\testings\index-verify.md"` — every live entry.
2. Session audit: every `.a7t`, its entries and `gamedata.data`.
3. Animation audit: every `.rdm` header/key layout.
4. Model audit: every `.cfg`/`.ifo` referenced by `assets.xml`.

Only logs go in this folder; probes that need bytes use `%TEMP%`.
