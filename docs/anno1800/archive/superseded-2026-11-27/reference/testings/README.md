# docs/reference/testings

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Every test log goes here. Nothing else.

## Rule

- **Logs only.** Markdown reports, CSV result tables, console captures. No extracted game files.
- No `.a7m`, `.ctt`, `.tmc`, `.dds`, `.fxo`, `.bin`, `.xml` copied out of the archives.
- The tools read the game in place through `maindata\file.db`; a probe that needs bytes writes them
  to `%TEMP%`, never here.
- One file per run, named for what was tested: `island-audit-<date>.md`, `stream-<island>.md`,
  `index-verify-<date>.md`.

## What belongs here

| File | Produced by |
|---|---|
| `..\..\archive\testings\AUDIT-ISLANDS.md` | per-island page audit (subagent) |
| `..\..\archive\testings\AUDIT-PROPS.md` | prop audit (subagent) |
| `AUDIT-SHADERS.md` | shader audit (subagent) |
| `..\..\archive\testings\index-verify.md` | `SequenceCore --verify-all "<game>" "<out>"` |
| `stream-<island>.md` | `SequenceCore --stream "<game>" <island>` |

## What does not

- extracted documents, textures, shaders, page files, session templates;
- build output (`bin`, `obj`) — those stay under `%TEMP%\opencode\build-*`;
- anything copied out of `maindata\*.rda`.

## Current state

- Population: **301** `.a7minfo` island bundles — **300 playable islands** plus the
  `data/sessions/_benchmark/islands/benchmark_island/` fixture.
- `SequenceCore --island-audit "<game>" <csv>` with no island filter: **300 PASS, 1 FINDING** (the
  fixture, whose document omits `Terrain/MinMeshLevel` and `Terrain/Levels/None/HasMeshArray`).
- `IslandViewer --dump-props` over the playable list: `0 unresolved reference(s)`, or a classified
  `RenderOmission`.
- Render gates: one headless frame per island, at least one render per world size.
- Gate table, population failures and report paths: `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.
