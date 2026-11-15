# Documentation audit report - 2026-11-06

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: every Markdown file in the project. Vendored Ghidra documentation is excluded from
editing because it belongs to a depended-on third-party tool.

## 1. Totals

| set | files |
|---|---:|
| `.md` files in the repository (excluding `bin/`, `obj/`, `.git/`, `node_modules/`) | **457** |
| vendored Ghidra documentation (`tools\ghidra_12.1.4_PUBLIC`, `tools\ghidra_12.2_PUBLIC`) - inspected, not modified | 284 |
| **project-owned `.md` files after the audit** (172 audited + this report) | **173** |
| project `.md` files modified or created | **125** |
| project `.md` files deleted (obsolete subsystem / duplicates / empty stub) | **10** |
| Cursor rule files (`.mdc`, not `.md`) rewritten | 4 |
| Cursor rule files deleted (describe a removed editor) | 2 |
| source, csproj, tool or game-data files modified by this audit | **0** |

The 10 deleted files: `docs/PACKAGE.md`, `docs/reference/testings/PACKAGES.md`,
`docs/reference/testings/PACKAGE-SCENE-*.md` (5), `docs/reference/testings/AUDIT-ALL-ISLANDS.md`,
`docs/anno1800/engine/ENGINE-RENDERER.md` (duplicate of the `docs/` file), and the 0-byte root
`RD3D-SHADERMANAGER.md` stub.

## 2. What was wrong, and what it says now

### Removed subsystems

- **Package path.** `docs/PACKAGE.md`, `PACKAGES.md` and the five `PACKAGE-SCENE-*.md` described
  `PackageGameDataSource`, `--package-scene`, `--bake-package`, `--package-compare` and a
  `packages\` folder that does not exist. `PackageGameDataSource` is absent from `src`,
  `IslandPacker` has no call site, and `--package` is refused by design. The files are deleted.
- **Bake tooling.** `--bake`, `--bake-all` and `--pack-island` no longer exist. Every doc that
  prescribed them as a current gate now uses the all-island gates (reader audit, `--dump-props`,
  one frame per island, one render per world size). Recorded measurements stay as measurements,
  without the removed command.
- **Old editor.** Six Cursor rules described `IslandEditor.App`, `IslandEditor.Render`,
  `ViewportController`, `settings.json`, `AdvancedSettings`, `rda-resources` and WPF frame pacing.
  Four were rewritten for the current five-project DX12 viewer; `settings-contract.mdc` and
  `rendering-performance.mdc` (whose glob pointed at a non-existent project) were deleted.
  `island-scale.mdc` was already correct and is unchanged.

### Incorrect technical statements

- `AGENTS.md`: the `0x81` session-create-terrain payload is **3 x u32** (`WorldSizeX`,
  `WorldSizeY`, `sessionObjectId`), not 5; and the command object is a per-thread
  **`rd3d::CMessageQueue`** (`0x88 B`, vtable `0x1451f1a60`, begin/append/submit
  `0x141c36620/680/6e0`, drain `FUN_141c45f30` -> jump table `0x141c53648`), not a `0x68`-byte
  pool item from `FUN_141d2c9c0`.
- `AGENTS.md`: the Ghidra section pointed at `...\annore\scripts\AnnoTool.java` and its
  `strings`/`xrefaddr`/`findbytes`/`nameapply` commands. That tool is not present; the section now
  documents `tools\annore\ghidra.ps1` and its real subcommands, and says the corpus is generated.
- `docs/anno1800/engine/ENGINE-BOOT-ORDER.md`: RDA entry field order. `+0x218` is `UncompressedSize` and `+0x220`
  is the Unix mtime (`RdaDirectory.cs:35-38`, measured on 57,294 entries), not the reverse.
- `docs/anno1800/engine/ENGINE-RENDERER.md` and `docs/anno1800/reference/testings/RUNTIME-LOG.md`: "the `.fx` HLSL sources are
  not shipped". The install ships **89 `.fx` + 67 `.fxh`** in `data1.rda` (e.g. `terrain.fx`,
  `terrain_baking.fx` 42,828 B, `terrain.fxh` 79,545 B) plus 56,832 `.fxo`. Only individual
  variants such as `terrain_tundra.fx` are absent.
- `docs/anno1800/engine/ENGINE-SEQUENCE-CONFIG.md`: `0x141dd6890` was called `LoadMaterialSetVariant`; it is
  `rd3d::CTerrainIsland::SerializeBinary` in eleven other docs and in `AGENTS.md`.
- `docs/anno1800/reference/testings/TERRAIN-MATERIAL-SET.md`: `MaterialIDs2`/`MaterialAlphas2` are **six** 5-bit
  fields per u32 (shifts 0/5/10/15/20/25, alphas /31), not four. Verified in the shipped
  `functions_terrain_internal.fxh:54-83`.
- `docs/anno1800/island/STREAMING.md`: the page-residency budget is the engine's hard **80 MiB** (`0x5000000`),
  not an 8 MiB editor constant; `TerrainCacheSizeFactor` is reported data.
- `docs/anno1800/engine/ARCHIVE-ORDER.md`: "38 data archives plus four locale" (42) -> 34 data + 4 locale = 38.
- `docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md`: `0.39347` -> `0.39363` (bytes `6c 89 c9 3e`), the exact
  mis-read `AGENTS.md` records.
- `docs/anno1800/island/ISLAND-READER-CHAIN.md`: the terrain vertex is a **16-byte** Int16 record (stride 16,
  `141ddf2dd TEST AL,0xf`), not a 10-byte `PositionsXZ/RotationsY/Coverages` struct.
- `docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md`: `GritMap2` is BC5_UNORM, 256x256 texels, 16 B per 4x4 block,
  not a 128x128 2x2-texel block map.
- `docs/anno1800/reference/testings/APPDATA-FINDINGS.md`: the island document **does** name its material set -
  `Terrain/MaterialSetFileName` in `rd3d.data`, 203 islands present / 98 absent.
- `docs/anno1800/engine/CAMERA-SEQUENCES.md`: `bench.py`/`benchmark.py` -> the shipped `bench.lua` /
  `benchmark.lua` (+ compiled `.pyc`); 27 Lua files, not 26.
- `docs/anno1800/audit/ISSUES-AND-FIXES.md` / `CURSOR-TROUBLESHOOT.md`: gloss is bound at **t18** on the
  per-pixel path, not descriptor 8; `BakeAlbedo`/`CreateGlossTexture` no longer exist.
- `docs/anno1800/island/CONTENT-LAYERS.md`, `../anno1800/audit/HARDCODE-AUDIT.md`, `../anno1800/audit/HARDCODE-AUDIT-TABLES.md`,
  `../anno1800/audit/PREDEFINED-VALUES.md`: counts regenerated against the live index and the current `src`
  (e.g. `assets.xml` 289,292,488 B; 644 hardcode findings: 33 P0 / 183 P1 / 360 P2 / 68 P3;
  360 predefined literals in 74 files).

### Obsolete implementation descriptions

- A **CPU whole-island albedo atlas** (`BakeAlbedo`, `_orderNoGrit`, `CreateAlbedoTexture`,
  "one 1024^2 composite") is described in about a dozen docs. The viewer is a **per-pixel
  material path** (`MaterialIDs2`/`MaterialAlphas2` + shipped diffuse/normal arrays, shipped
  splat order, per-material `clip`/`BlendSplat`). Every such section now says so.
- A **fixed 0.5 WS near grid** and a **512^2 / 2048^2 tint atlas** were the old rules. Now: the
  near grid derives from the island span under a printed 600,000-vertex budget (602,176 vertices
  at 0.083-0.991 WS), and the tint atlas is the finest shipped level whose whole-island edge fits
  the D3D12 16384 limit (768 WS -> level 1, 12288x12288).
- `docs/anno1800/process/BUILD.md` described two projects and no viewer. It now documents all five projects
  (`Core`, `Formats`, `Dds`, `Sequence`, `Viewer`), the real build/run commands, and the gates.

## 3. New verified information added

- `docs/audit/DOC-AUDIT-FACTS.md` - the evidence base for this audit (population, data source,
  textures, renderer rules, gates).
- `docs/anno1800/audit/ALL-ISLAND-TESTS.md` - the gate table, the failures the population run found, and
  the open findings.
- `docs/anno1800/audit/DDS-INVENTORY.md` - all 160,374 shipped `.dds`, 0 unreadable, with the decoder for
  every format.
- `docs/anno1800/audit/RDA-DATA-00-11.md`, `../anno1800/audit/RDA-DATA-12-22.md`, `../anno1800/audit/RDA-DATA-23-33.md` - per-archive inventory.
- `docs/anno1800/process/BUILD.md` - the current project layout and commands.
- `docs/anno1800/reference/testings/README.md` - current gate list and population split (301 bundles / 300
  playable / 1 benchmark fixture).

## 4. Contradictions resolved

| contradiction | resolution | evidence |
|---|---|---|
| `MaterialIDs2`: 4 vs 6 fields per word | 6 | shipped `functions_terrain_internal.fxh:54-83` |
| `Levels`: 7 vs 10 | the island's own list; 10 for 384 WS, 8 for 128 WS | `rd3d.xml`, reader audit `levelGrid` |
| `0x81` payload: 5 vs 3 words | 3 | `141c4b66f/665/65b`, `READER-COMMAND-STREAM.md` |
| command object: `0x68` pool vs `CMessageQueue` | `CMessageQueue` 0x88 B | vtable `0x1451f1a60`, `FUN_141c36140` |
| `0x141dd6890`: `LoadMaterialSetVariant` vs `SerializeBinary` | `SerializeBinary` | 11 docs + log literal |
| RDA `+0x218`/`+0x220` order | UncompressedSize, then mtime | `RdaDirectory.cs:35-38`, 57,294 entries |
| shader sources shipped or not | shipped (89 + 67) | live `file.db` |
| residency budget 8 vs 80 MiB | 80 MiB | `Dx12Viewer.EngineResidencyBudget`, `0x5000000` |
| archive count 42 vs 38 | 38 | `--db-info` |
| height-page table sampler unnamed | labelled "nearest" | the text below the table |

## 5. Unverified information that remains

These are labelled or scoped in the docs; none is presented as current behaviour.

- Decompiled `.pyc` line numbers in `ANNO1800-PREVIEW-DECOMPILED.md` and the `PREVIEW-*` set: not
  re-disassembled.
- Measurements produced by the removed `--bake` tool (37 materials, 112 slots, page counts,
  1,848 prop instances) - kept as measurements, not reproducible with the current CLI.
- Corpus statistics for the 730-`.rdm` sample and the decoded island zips: the extracted samples
  are no longer on disk.
- Ghidra addresses: the temp project (`...\annore\ghproj_anim`) is not present in this workspace,
  so no address was re-decompiled. `ghidra.ps1 info` reports this.
- `SOUND-INVENTORY.md` BNK/WEM counts, `FORMAT-INVENTORY.md` extension totals: not re-parsed.
- `ENGINE-CAMERA.md` yaw sign and pitch origin: still marked open.

## 6. Gaps and unresolved issues

- **Empty shipped mesh page - classified.** `moderate_dst_04/05/06` and `colony03_a01_01/03/04`
  ship level-2 `.tmc` pages with 1,024 chunk nodes and **0 with data**. `--mesh-stats` proves the
  file is complete and empty (21,622 B, `max index -1`, no stride, against a filled page of the
  same level: 828,347 B, `max index 88`, stride 16), and the island's coverage report puts the page
  outside the built content (244 of 2,304 node tiles touched). The viewer now reports it as a
  `RenderOmission` ("empty shipped page, not a lost page") and still builds the island from the
  `.ctt` height pages.
- **Stale material path.** `campaign_moderate_enemy01_01` resolves `construction_site_01.cfg`,
  whose `<cModelDiffTex>` points at `data/graphics/buildings/public/world_fair/...`, a directory
  the install does not carry; the texture ships under `data/graphics/campaign/buildings/tunnel/`.
  No shipped file maps the old path to the new one, so the viewer reports one unresolved texture.
- **Test gates 5-7 are still running** over the 300 playable islands; the final counts will land
  in `%TEMP%\opencode\island-material-all.csv` and `island-render-all-tint.csv`.
- **Vendored Ghidra docs** (284 files) were not edited by policy; they describe Ghidra, not this
  project.

## 7. Validation performed

- 173 project `.md` files re-scanned: **0 broken relative links**, **0 files without a heading**,
  **0 remaining "OBSOLETE" banners**, **0 references to a removed CLI flag** outside the four docs
  that record the removal (`AGENTS.md`, `DOC-AUDIT-FACTS.md`, `../anno1800/audit/ALL-ISLAND-TESTS.md`, this report),
  **0 references to a deleted doc** outside this report's own deletion list (`PACKAGE.md`,
  `AUDIT-ALL-ISLANDS`, `BakeSequence.cs`, `HARDCODE-PROVENANCE.md`, `RdaSearch`,
  `GettingStarted.md`, `DDS-FORMATS.csv`).
- Inline path references checked against disk: one intentional "does not exist" correction
  (`READER-CTTPAGE.md`); no other dangling repo path.
- Source, csproj, tools and game data: **0 files modified during the documentation audit**
  (verified by modification time over `src`, `tools`). The empty-mesh-page classification fix made
  afterwards is a renderer change, recorded in `docs/anno1800/audit/ALL-ISLAND-TESTS.md`, not part of this
  documentation pass.
