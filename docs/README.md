# Documentation index

Game: tool        Topic: index
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Documents are split by game. Everything about Anno 1800 lives under [`anno1800/`](anno1800); the
Anno 117 reference lives under [`anno117/`](anno117). The shared rules live under
[`process/`](process) and the tool notes under [`tooling/`](tooling).

1. **Start here** — this file is the single index; each line is one document, its purpose and its status.
2. **Then read [ENGINEERING-STANDARDS.md](process/ENGINEERING-STANDARDS.md)** — it is binding before any change.
3. **Before creating, moving, renaming or deleting any document, read [DOC-SYSTEM.md](process/DOC-SYSTEM.md)** — the only five places a document may live, the rules, the gate, and the live migration plan.
3. **Then use [`anno1800/audit/`](anno1800/audit) and [`anno117/`](anno117)** for dated measurements. Legend: **current** = believed correct now, **active** = being changed by the render refactor, **snapshot** = dated measurement, **superseded** = banner at top points elsewhere, **historical** = kept for the record only.

## 0. Which game?

| folder | game | what is in it |
|---|---|---|
| [`anno1800/`](anno1800) | Anno 1800 | every engine, reader, island, preview, audit, process and archive document; the viewer's data path |
| [`anno117/`](anno117) | Anno 117 - Pax Romana | the read-only format survey: container, index, formats, islands, config, shaders, executable, mods, comparison, gaps |
| [`process/`](process) | both | the standards and working method: `ENGINEERING-STANDARDS`, the RE methodology, `clean-code`, the ownership/lock table and the live refactor plan |
| [`tooling/`](tooling) | tool | per-tool notes: the dual-game script rules, Binary Ninja settings and keybindings |
| this folder | both | `INDEX.md` and `INVENTORY.md` (generated), `RULES.md`, the move ledgers, this page |

Anno 117 documents never describe the viewer: the reader refuses `file_h.db` until the schema
decision in [`anno117/GAPS.md`](anno117/GAPS.md) is taken.

## Anno 117

[anno117/README.md](anno117/README.md) — index of the Anno 117 reference (A to Z) — current
[FORMAT-SURVEY.md](anno117/FORMAT-SURVEY.md) — install, shared container, index schema, checksum, `mods/` — current
[FORMAT-COMPARISON.md](anno117/FORMAT-COMPARISON.md) — Anno 1800 vs Anno 117 reader assumptions, field by field — current
[READER-PLAN.md](anno117/READER-PLAN.md) — the three index changes, the anti-empty-index guard and the test matrix — current
[GAPS.md](anno117/GAPS.md) — every question the shipped files did not answer — current

## Anno 1800 — start here

[AGENTS.md](../AGENTS.md) — project working rules: data-only content, all-island gates, RE discipline — current
[ENGINEERING-STANDARDS.md](process/ENGINEERING-STANDARDS.md) — binding standards: evidence before claims, no silent fallback, smallest change, warning-free build — current
[ANNO1800-ANNO117-RE-METHODOLOGY.md](process/ANNO1800-ANNO117-RE-METHODOLOGY.md) — the full reverse-engineering method behind `AGENTS.md`, both games — current
[BUILD.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — the five projects, the reader stack and the renderer, and how to build them — current
[REFACTOR-SPLIT.md](process/REFACTOR-SPLIT.md) — ownership agreement between the two refactoring agents, file by file — active
[REFACTOR-PLAN-2026-11-14.md](process/REFACTOR-PLAN-2026-11-14.md) — the live documentation refactor: steps, status and what is left — current
[clean-code.md](process/clean-code.md) — clean-code rules for this codebase — current
[MOVED.md](MOVED.md) — every document move, 2026-11-07 and 2026-11-14 (old path → new path) — current
[SEQUENCE-FIRST.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — decision: game data is read only through the engine's own sequence — current
[CURSOR-TROUBLESHOOT.md](anno1800/archive/superseded-2026-11-27/archive/CURSOR-TROUBLESHOOT.md) — working method plus current evidence for troubleshooting the editor — snapshot

## 2. Engine (binary + runtime)

[ENGINE-ARCHITECTURE.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — symbol tree and render loop, real symbols from the binary — current
[ENGINE-BOOT-ORDER.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — boot order, `maindata\file.db` parsing and archive priority — current
[ENGINE-SEQUENCE-ARCHIVES.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — virtual path → bytes once `file.db` is parsed — current
[ENGINE-SEQUENCE-CONFIG.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — the config files the engine loads after boot — current
[ENGINE-SEQUENCE-ISLANDS.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — how a session and its islands are loaded — current
[ENGINE-WINDOW.md](anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md) — window/output subsystem: creation, styles, message pump, input — current
[ENGINE-CAMERA.md](anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md) — handedness, projection, up axis and camera numbers — current
[ENGINE-LOGGING.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — `rdsdk::CLogger`: levels, channels, file naming, console — current
[ENGINE-DEBUGGING.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — engine debugging, logging and failure highlighting — current
[ENGINE-FILE-RULES.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — the engine's file map: which file classes exist and which field names them — current
[ENGINE-GRAPHICS-SETTINGS.md](anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md) — the menu → engine → renderer settings chain — current
[ENGINE-RUNTIME-CHAIN.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — the runtime chain as the engine's own log records it — current
[ENGINE-TOOLONE-LIVE-STATE.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — `CToolOneManager`, the record stream and `/uset9export` — current
[ENGINE-RENDERER.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — what the shipped renderer actually is and how its parts are named — current

## 3. Render

[ANNO1800-CBPERFRAME-FILL.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — `cbPerFrame` fill `0x141e678a0` mapped field by field onto `constants.fxh` — current
[ENGINE-AA-SSAO-BLOOM.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — the anti-aliasing, SSAO and bloom pipelines, address by address — current
[ENGINE-ANTIALIASING.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — what the AA settings actually do (exe, shaders, `engine.ini`) — current
[ENGINE-ATMOSPHERE.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — atmosphere/scattering and LUT colour grading, with sources — current
[ENGINE-ATMOSPHERE-IMPL.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — implementation contract for porting scattering, graphs, clear colour, pass order — current
[ENGINE-EYE-ADAPTATION.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — how the renderer derives `cExposureBuffer[0]` — current
[ENGINE-LIGHTING.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — how `cLgtAmbient` and `cLgtDiffuse` are produced — current
[ENGINE-PASS-INVENTORY.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — the 70-entry render-pass registration table and which passes the viewer implements — current
[ENGINE-PIPELINE-INVENTORY.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — what the game has versus what the viewer has — current
[ENGINE-POST-CONSTANTS.md](anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md) — the four post-effect values substituted with identity, plus the pass order — current
[ENGINE-PRIORITY.md](anno1800/engine/PERFORMANCE.md) — how the engine prioritises work, decompiled — current
[ENGINE-PROP-SHADING.md](anno1800/ANNO1800-12-PROPS-RENDER.md) — exact prop pixel-shader formulas and the viewer change — active
[ENGINE-SHADOW-CPU-PARTITIONS.md](anno1800/ANNO1800-15-SHADOWS.md) — the default-path shadow partition builder, decoded (in progress) — active
[ENGINE-SHADOW-PASS.md](anno1800/ANNO1800-15-SHADOWS.md) — implementation detail for a DX12 shadow pass — current
[ENGINE-SHADOWS.md](anno1800/ANNO1800-15-SHADOWS.md) — the SDSM shadow implementation — current
[ENGINE-TECHNIQUE-SETS.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — the engine's pass contract (`frame.setup`/`opaque`/`post`) and the viewer's adoption — active
[ENGINE-WATER.md](anno1800/water/ANNO1800-WATER.md) — water pass chain, targets, constants and the viewer change — active
[ENGINE-WATER-IMPL.md](anno1800/water/ANNO1800-WATER.md) — water pass implementation checklist — active
[SHADER-DEFINE-TABLE.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — where the engine keeps the per-effect `#define` table — current
[SHADER-SOURCE-MAP.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — every viewer shader function mapped to the shipped HLSL line — current
[TERRAIN-DEFINES-RE.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — which defines `terrain.fx` is compiled with — current
[D3D12-RULES.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — digest of the D3D12 rules the viewer must obey — current

## 4. Readers and formats

[ENGINE-ARCHIVE.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — containers, from the engine's own readers — current
[ISLAND-READER-CHAIN.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — the engine's island reader chain (its `rd3d.data` header-reader claim is corrected in READER-RD3D-HEADER) — historical
[DDS-READER.md](anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md) — every texture the game ships, classified — snapshot
[FORMAT-INVENTORY.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — file formats shipped in `maindata` — snapshot
[READER-INVENTORY.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — every shipped format and where our reader comes from — snapshot
[SOUND-INVENTORY.md](anno1800/readers/SOUND-INVENTORY.md) — the sound the game ships — snapshot
[READER-CBTERRAINNODE.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — who fills `cbTerrainNode` (b1, register space 3) — current
[READER-COMMAND-STREAM.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — the per-thread command queue, its class and its drain — current
[READER-CONTAINER-AND-TINT.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — RDA `.a7m` container reader and the tint `.dds` page path — current
[READER-CTTPAGE.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — the island page object and the `.ctt` height-page decoder — current
[READER-DDS.md](anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md) — what the engine's DDS/texture reader does — current
[READER-FILEDB.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — `.a7m`/`.a7minfo`/`file.db` document reader and the `.prp`/`.cfg` tokeniser — current
[READER-GAMEDATA.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — the engine's island `gamedata.data` reader — current
[READER-NODE-TREE.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — the terrain node tree and the uint16 → world chain — current
[READER-RD3D-HEADER.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — the engine's `rd3d.data` island header reader — current
[READER-TMC.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — the `.tmc` terrain chunk-mesh page reader — current
[READER-TMC-MESH.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — the `.tmc` mesh chunk decode path, vertex/index layout, page framing — current
[READER-TMC-DIRECTION.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — `.tmc` direction gating and the `GroundObjects` record — current
[READER-UNREAD-FORMATS.md](anno1800/ANNO1800-22-UNREAD-FORMATS-SOUND.md) — the nine shipped formats the viewer does not read — current
[PROMPT-SEQUENCER-READER.md](anno1800/archive/superseded-2026-11-27/archive/PROMPT-SEQUENCER-READER.md) — one-off brief: how to find the engine's real island sequencer — historical

## 5. Island and props

[ISLAND-PIPELINE-MASTER.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — single entry point for how an island loads, evidence per row — current
[ISLAND-PAGES.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — `.ctt` height pages and `.tmc` mesh pages decoded from one island — snapshot
[ISLAND-OVERWRITES.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — every site that replaces a value read from the island's documents — current
[ISLAND-REFERENCE-COVERAGE.md](anno1800/island/ISLAND-REFERENCE-COVERAGE.md) — whether every shared file an island's documents name resolves — active
[HEIGHT-PAGE.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — height data as the engine does it (delta-pyramid claim corrected) — current
[GROUND-OBJECTS.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — the `.tmc` page's `GroundObjects` vegetation/decoration instances — current
[OBJECT-CONFIG.md](anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md) — `.cfg` object configs: how a placement's material and geometry are read — current
[PROP-MODELS.md](anno1800/ANNO1800-04-RDM-MESH-SKELETON.md) — how props an island places are loaded and drawn — active
[TINT-COMPOSITION.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — the island tint atlas and how the engine composes it — active
[STREAMING.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — the streaming contract: `file.db` → island pages, bounded memory, nothing written — current
[ENGINE-STREAMING.md](anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) — island pages, the `.rdm` reader and the prop draw path — current
[MATERIAL-ID-SPACE.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — what `Terrain/MaterialIDs2` actually stores — current
[MATERIAL-ID-SPACE-CURRENT.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — the 2026-11-04 material-ID snapshot — superseded
[AUDIT-MATERIALS.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — terrain material-set selection audit over the shipped islands — snapshot
[TERRAIN-VERTEX-TRANSFORM.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — `.tmc` uint16 → world space, from the shipped shader — current
[CONTENT-LAYERS.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — what ships where: `script`, `config`, `infotips` and the rest — current
[CAMERA-SEQUENCES.md](anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md) — the four meanings of "sequence" and the one that is a timeline — current
[DECODED-ISLANDS-STUDY.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — study of every entry of the decoded native-island zips — snapshot
[ENGINE-VEGETATION.md](anno1800/ANNO1800-11-VEGETATION.md) — how the engine places and fades vegetation — current
[ENGINE-VEGETATION-IMPL.md](anno1800/ANNO1800-11-VEGETATION.md) — implementing the two vegetation prop omissions — current
[ARCHIVE-ORDER.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — short summary of boot order and the "latest island" question — superseded

## 6. Terrain and bake

[TERRAIN-BAKE.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — the real bake pass sequence from `terrain_baking.fx` — current
[TERRAIN-BAKE-PORT.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — design for porting the engine bake (design only, not implemented) — active
[ENGINE-TERRAIN-BAKE-ARRAYS.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — baked terrain texture arrays: creation, slice pool, group descriptors — active
[ENGINE-TERRAIN-PARITY-BAKE.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — bake-side per-pixel material path — current
[ENGINE-TERRAIN-PARITY-RUNTIME.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — runtime-side parity patch recipes (R1/R2 applied, R3 open) — current
[ENGINE-TERRAIN-SCENE-GRAPH.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — terrain scene groups, LOD and the render-message dispatch — active
[ENGINE-TERRAIN-SPLAT.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — `psBakeSplat`, the 4-target bake and what the surface shader reads — current
[ENGINE-TERRAIN-SURFACE.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — the terrain surface shader: per-pixel formula, layers, triplanar, normals — current

## 7. Preview reference

[ANNO1800-PREVIEW-DECOMPILED.md](anno1800/preview/ANNO1800-PREVIEW-DECOMPILED.md) — how the reference tool pulls an island and produces its preview — current
[preview/PREVIEW-3D-VIEW.md](anno1800/preview/PREVIEW-3D-VIEW.md) — full audit of the reference tool's 3D view, from its bytecode — snapshot
[preview/PREVIEW-EDITOR-PIPELINE.md](anno1800/preview/PREVIEW-EDITOR-PIPELINE.md) — the reference tool's interactive editor/render pipeline — snapshot
[preview/PREVIEW-FORMATS.md](anno1800/preview/PREVIEW-FORMATS.md) — formats, readers and asset pipeline of the reference converter — snapshot
[preview/PREVIEW-ISLAND-DATA.md](anno1800/preview/PREVIEW-ISLAND-DATA.md) — the reference tool's island data path — snapshot
[preview/PREVIEW-MODULE-INVENTORY.md](anno1800/preview/PREVIEW-MODULE-INVENTORY.md) — complete module inventory of the reference tool — snapshot

## 8. Audits and gates

[ALL-ISLAND-TESTS.md](anno1800/audit/ALL-ISLAND-TESTS.md) — the all-island test gates and their population — current
[ARCHIVE-SCAN-2026-11-07.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — every file family, archive by archive, and which this build reads — snapshot
[DDS-INVENTORY.md](anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md) — DDS formats actually shipped — superseded
[DEBUGGER-AUDIT.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — the viewer's logging and debugging surface as it stood — snapshot
[DOC-AUDIT-FACTS.md](anno1800/archive/superseded-2026-11-27/docs-audit/DOC-AUDIT-FACTS.md) — verified facts used as the base of the documentation audit — snapshot
[DOC-AUDIT-REPORT.md](anno1800/archive/superseded-2026-11-27/docs-audit/DOC-AUDIT-REPORT.md) — documentation audit over every project Markdown file — snapshot
[DOCS-REFACTOR-REPORT-2026-11-07.md](anno1800/archive/superseded-2026-11-27/docs-audit/DOCS-REFACTOR-REPORT-2026-11-07.md) — the documentation refactor: moves, evidence counts, duplicate decisions, code-reference changes — snapshot
[HANDOFF-DEEPSEEK-DOCS-2026-11-07.md](anno1800/archive/superseded-2026-11-27/docs-audit/HANDOFF-DEEPSEEK-DOCS-2026-11-07.md) — the documentation refactor brief (structure, evidence gate, move rules) — historical
[HANDOFF-DEEPSEEK-2026-11-07.md](anno1800/archive/superseded-2026-11-27/audit/HANDOFF-DEEPSEEK-2026-11-07.md) — the four prop data-path defects (all fixed) — superseded
[HARDCODE-AUDIT-2026-11-07.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — hardcoded/predefined values audit and fixes — snapshot
[HARDCODE-CORE.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — literal audit of `IslandEditor.Core` — snapshot
[HARDCODE-FORMATS.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — literal audit of `IslandEditor.Formats` and `IslandEditor.Dds` — snapshot
[HARDCODE-SEQUENCE.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — hardcode audit of `IslandEditor.Sequence` — snapshot
[HARDCODE-VIEWER-REST.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — hardcode audit of viewer files not owned by the terrain/render agent — snapshot
[ISLAND-REFS-2026-11-07.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — island shared-asset reference audit — snapshot
[LIVE-READ-2026-11-06.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — live read of a running session and `cbPerFrame` — snapshot
[LIVE-READ-2026-11-07.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — live read of terrain bake and scene groups — snapshot
[MODLOADER-SIGNATURES-2026-11-07.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — cross-check against the mod loader's native file reading — snapshot
[RDA-DATA-00-11.md](anno1800/audit/RDA-DATA-00-11.md) — audit of `data0.rda` … `data11.rda` — snapshot
[RDA-DATA-12-22.md](anno1800/audit/RDA-DATA-12-22.md) — inventory and content audit of `data12.rda` … `data22.rda` — snapshot
[RDA-DATA-23-33.md](anno1800/audit/RDA-DATA-23-33.md) — archive audit of `data23.rda` … `data33.rda` — snapshot
[SCALE-CROSSREF-2026-11-07.md](anno1800/audit/SCALE-CROSSREF-2026-11-07.md) — prop-instance and game-object scales across every shipped island — snapshot
[audit/islands/moderate_3rdparty06_01.md](anno1800/audit/islands/moderate_3rdparty06_01.md) — the full generated `--scale-audit` output (301 islands, 2,181,668 prop instances); the curated summary is `anno1800/audit/SCALE-CROSSREF-2026-11-07.md` — snapshot
[SESSION-MAP-ARCHIVES-2026-11-07.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — `.a7t`/`.a7te`/`.a7tinfo` and why they are not island gaps — superseded
[VERIFY-ARCHIVE-SCAN-2026-11-07.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — second-pass verification of the archive scan and prop work — snapshot
[file-survey.md](anno1800/audit/file-survey-2026-11-07/file-survey.md) — per-extension survey: files, decode state, first failure — snapshot
[HARDCODE-AUDIT.md](anno1800/audit/HARDCODE-AUDIT.md) — index/summary of the hardcode audits — superseded
[HARDCODE-AUDIT-TABLES.md](anno1800/audit/HARDCODE-AUDIT-TABLES.md) — generated hardcode tables over every `*.cs` under `src/` — current
[HARDCODE-SWEEP.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — hardcode sweep of the streaming/render-data path — historical
[PREDEFINED-VALUES.md](anno1800/audit/PREDEFINED-VALUES.md) — predefined values in `src/`, cited versus uncited — current
[INVENTED-AUDIT.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — invented detail in the viewer and the real source that replaces it — snapshot
[PROJECT-AUDIT-CORE.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — audit of `IslandEditor.Core` and `IslandEditor.Formats` — snapshot
[PROJECT-AUDIT-SEQUENCE.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — audit of `IslandEditor.Sequence` — snapshot
[PROJECT-AUDIT-TOOLS.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — audit of `tools/`, `docs/reference/testings/` and the build configuration — snapshot
[READER-AUDIT.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — the viewer's readers against the decompiled engine, with fixes — snapshot
[VIEWER-VS-PREVIEW-AUDIT.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — island reader audit against the decompiled reference pull — snapshot
[ISSUES-AND-FIXES.md](anno1800/audit/ISSUES-AND-FIXES.md) — status of the render-path issues after the 4K frame pass — snapshot

## 9. Tools and capture

[RUNTIME-CAPTURE.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — live reads for values static analysis cannot settle — current
[DUAL-GAME-SCRIPTS.md](tooling/DUAL-GAME-SCRIPTS.md) — how every script resolves an Anno 1800 or Anno 117 install, and which tools refuse 117 — current
[BINJA-SETTINGS.md](tooling/BINJA-SETTINGS.md) — the Binary Ninja settings set used for agent work — current
[BINJA-KEYBINDINGS.md](tooling/BINJA-KEYBINDINGS.md) — Binary Ninja keybindings and what each action is for — current
[RENDERDOC-CAPTURE.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — capturing a real game frame with RenderDoc — current
[SHADER-DECODE.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — decoding the compiled effects — current
[PROMPT-GHIDRA-TOOLING-REVIEW.md](anno1800/archive/superseded-2026-11-27/archive/PROMPT-GHIDRA-TOOLING-REVIEW.md) — one-off review brief for the Ghidra RE tooling — historical

## 10. Archive

[archive/testings/README.md](anno1800/archive/superseded-2026-11-27/archive/testings/README.md) — provenance for the 30 archived 2026-11-02…06 investigation reports — historical
[archive/testings/AGENT-ARCHIVE.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — Anno 1800 container readers/writers — engine reference — historical
[archive/testings/AGENT-ENDFRAME.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — Anno 1800 RD3D — EndFrame chain, 0x141c56340, and the real GPU submit path — historical
[archive/testings/AGENT-JOB.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — Anno 1800 / RD3D — what the job worker threads actually run — historical
[archive/testings/AGENT-LOD.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — AGENT-LOD — how `LODDistances` is stored and consumed in Anno1800.exe — historical
[archive/testings/AGENT-LODFN.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — AGENT-LODFN — the exact distance→LOD rule in Anno1800.exe — historical
[archive/testings/AGENT-PASS0.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — AGENT PASS0 — pass object 0, engine+0x300 bit 0, +0x360 membership, dead pass ids, pass 16 — historical
[archive/testings/AGENT-SKIRT.md](anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md) — AGENT-SKIRT — Anno 1800 terrain skirt (LOD crack) geometry — historical
[archive/testings/AGENT-SUBMIT.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — Anno 1800 RD3D — real GPU submission path (D3D12) — historical
[archive/testings/AUDIT-ISLANDS.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) —  — historical
[archive/testings/AUDIT-PROPS.md](anno1800/ANNO1800-12-PROPS-RENDER.md) —  — historical
[archive/testings/CRENDERENGINE.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — `rd3d::CRenderEngine` - complete dossier — historical
[archive/testings/ENGINE-SETTINGS.md](anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md) — Engine settings (`enginesettings/default.xml`) — what is actually in it — historical
[archive/testings/FILEDBREADER-SCHEMAS.md](anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) — FileDBReader schemas — the authoritative document layouts — historical
[archive/testings/FXO-RENDER-TARGETS.md](anno1800/ANNO1800-06-SHADERS-FXO.md) — Where `.fxo` declares render targets (and where it does not declare formats) — historical
[archive/testings/GHIDRA-WORKFLOW.md](anno1800/ANNO1800-20-EXE-MAP-TOOLING.md) — Ghidra workflow used for Anno 1800 — historical
[archive/testings/ISLANDS-CORPUS.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — Island corpus — historical
[archive/testings/LINKAGE.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — Island linkage — historical
[archive/testings/MANAGERS-ALL.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — Manager census — historical
[archive/testings/NAMES-COVERAGE.md](anno1800/archive/testings/NAMES-COVERAGE.md) — Name catalog vs schema — historical
[archive/testings/NAMES.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — Document name catalog — historical
[archive/testings/RD3D-ANIMATION.md](anno1800/ANNO1800-04-RDM-MESH-SKELETON.md) — RD3D-ANIMATION — animation / skinning / cloth simulation in `Anno1800.exe` — historical
[archive/testings/RD3D-CLASSES.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — rd3d renderer classes - Ghidra analysis — historical
[archive/testings/RD3D-CONFIG-KEYS.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — `engine.ini` → code: every render key, its reader and the field it fills — historical
[archive/testings/RD3D-TERRAIN-BAKE.md](anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) — RD3D terrain **bake** pipeline — `Anno1800.exe` — historical
[archive/testings/RENDER-FEATURE-INVENTORY.md](anno1800/ANNO1800-16-RENDERER-CORE.md) — Render feature inventory — Anno 1800 (`rd3d`) — historical
[archive/testings/ROUND10.md](anno1800/archive/superseded-2026-11-27/archive/testings/ROUND10.md) — Round 10 — props, camera, window, culling — historical
[archive/testings/SESSIONS.md](anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) — Session templates — historical
[archive/testings/TEXT1-COVERAGE.md](anno1800/archive/testings/TEXT1-COVERAGE.md) — `.text1` — 320 MB of code, only 10 % analyzed — historical
[archive/testings/VIEWER-SUPPORT.md](anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md) — Viewer support — verified island features vs. the editor — historical
[archive/testings/index-verify.md](anno1800/archive/superseded-2026-11-27/archive/testings/index-verify.md) — Index audit — historical
