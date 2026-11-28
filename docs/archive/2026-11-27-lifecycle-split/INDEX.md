# Anno 1800 engine knowledge base - index

Single entry point for the engine documentation in this repository.

**Snapshot.** Every file present in `docs/anno1800/engine/` and `docs/anno1800/readers/` at the time
of writing was read: **86 engine `.md`, 30 engine `.tsv`, 22 reader `.md` = 138 files**. The engine
directory was being written by another session during the audit (files added or rewritten between
11:29 and 11:58 on 2026-11-08: `ENGINE-EXE-KNOWLEDGE.md`, `ENGINE-GRAPHICS-SETTINGS.md`,
`ENGINE-RTTI-VTABLES.md`, `ENGINE-TREE.md`, `ENGINE-PHOENIX-MODULES.md`, `ENGINE-CALLGRAPH-FULL.md`,
`ENGINE-VTABLE-NAMES.md`, `ENGINE-CLASS-HIERARCHY.md`, `ENGINE-PE-MAP.md`, `ENGINE-GRAPHICS-OPTION-TABLES.md` and their TSVs; `engine-shader-cache.tsv` was added later the same day). Line numbers in the Findings
section are the ones in the files as they stood at that moment; re-check before editing. Rows 69-70 and TSV rows 10-12 are the files that appeared in the last minutes of the run.

**How the numbers were produced.** TSV row counts are data rows only (header excluded), counted with
`Import-Csv -Delimiter "`t"`; a trailing newline adds one to the physical line count, so
`engine-tree.tsv` is 2,868 physical lines = 1 header + 2,866 rows. File sizes and dates are as stated
inside each document; a file's mtime is **not** treated as a stated date.

**Link check.** No real Markdown link `](...)` in either directory points at a missing file; the ten `](...)` patterns that fail a file test are C expressions inside code blocks (`](pass)`, `](0xff)`, `](this)`, ...), not links. All 73 distinct
path-qualified `docs/...` references resolve, except the backticked glob `docs/READER-*.md` in
`ENGINE-TOOLONE-LIVE-STATE.md:272` (readers live under `docs/anno1800/readers/`). Details in Findings
F23.

---

## 0. Where things live

| kind | location |
|---|---|
| reproduced evidence (TSV) and the document that explains it | `docs/anno1800/engine/` |
| format readers | `docs/anno1800/readers/` |
| dated run evidence | `docs/audit/` — start at `docs/audit/INDEX.md` |
| reproducer scripts (Python) | `tools/annore/re/` (PE parser in `pe/`; `exe_bytes.py` reads/disassembles any VA in the installed exe) |
| shipped-data probes (C#) | `tools/annore/shipped/` |
| Ghidra projects and the binary copy | `%TEMP%\opencode\annore\` — scratch, not part of the repo |

Naming: `ENGINE-<subsystem>.md` explains a subsystem, `engine-<thing>.tsv` is its evidence, and
`READER-<format>.md` documents a shipped format. The TSV is the data; the Markdown says how it was
produced and what it does not prove.

---

## 1. Engine documents (`docs/anno1800/engine/`, 87 Markdown files)

| # | path | one-line purpose | authoritative for | date / status (as stated) |
|---:|---|---|---|---|
| 1 | `ANNO1800-117-PORT-TRANSFORM-SPEC.md` | Per-field 1800 <-> 117 island conversion rules. | What each island field converts to, how, and which conversion is PROVEN / INFERRED / NOT FOUND; the porting contract. | draft, 2026-11-07 |
| 2 | `ANNO1800-GPU-MIPS-DESIGN.md` | Viewer design for GPU mip generation of the terrain material arrays. | Bit-exactness of the albedo path vs normals, phases, acceptance criteria. | design, 2026-11-07; viewer-only |
| 3 | `ANNO1800-MATERIAL-BLOCK-RULES.md` | Terrain material-block format, coverage and compositing. | 6 x 5-bit ID/alpha packing, `GetCoverageFromInfo`, grit-first splat order, 117 comparison; feeds port validator rule 7. | 2026-11-07 |
| 4 | `ANNO1800-PORT-VALIDATOR-DESIGN.md` | Design of `SequenceCore --validate-island`. | The eight port rules, exit codes, `FolderIslandSource` contract. | design, 2026-11-07 |
| 5 | `ANNO1800-RENDER-MESSAGES.md` | The complete render-message opcode set. | 339 opcode names, dispatcher case addresses, group counts; companion to the TSV. | 2026-11-07; 339 opcodes |
| 6 | `ANNO1800-WATER-WEATHER-PLAN.md` | Survey of shipped water, river, waterfall and weather assets, plus a work plan. | What exists in `maindata` for water/weather; explicit one-island sample. | survey, 2026-11-07; all-island scan not done |
| 7 | `ARCHIVE-ORDER.md` | Short version of the archive/boot order. | The ordered boot chain, `file.db` statistics, "latest island" answer. | summary of `ENGINE-BOOT-ORDER.md`, 2026-11-07 |
| 8 | `CAMERA-SEQUENCES.md` | Separates the four things the game calls a "sequence". | `.a6cam` camera sequences and benchmark ids, `.cfg`/`.ifo` animation sequences, scenario Lua, `flow`. | - |
| 9 | `ENGINE-AA-SSAO-BLOOM.md` | Anti-aliasing, SSAO and bloom pipelines. | AA is MSAA-only, SMAA is dead, SSAO is a compute chain with its gate, bloom chain and constants. | measured 2026-11-07 (mtime only) |
| 10 | `ENGINE-ANTIALIASING.md` | What the AA settings actually do. | The 13-slot quality table at `CEngineSettings+0x4c..+0x7c`, AA = MSAA mode index, SMAA at `+0x64` unread. | 2026-11-07 |
| 11 | `ENGINE-ARCHITECTURE.md` | Symbol tree and render loop. | Namespace/class counts from symbols, the `rd3d` class list, BeginFrame/EndFrame order. | - (parts superseded by `ENGINE-PRIORITY.md`) |
| 12 | `ENGINE-ARCHIVE-OVERRIDE.md` | How `file.db` picks one copy of a path shipped in many archives. | One record per path, archive 33 for `assets.xml`, `LastArchiveFile` meaning. | - |
| 13 | `ENGINE-ARCHIVE.md` | `.rda` and FileDB containers as the engine's own readers implement them. | 0x318 header, 32-byte block descriptors, 0x230 directory entries, compression, no writer. | 2026-11-03 (mtime only) |
| 14 | `ENGINE-ATMOSPHERE-IMPL.md` | Implementation contract for scattering, sky, clear colour and pass order. | `ComputeSkyColorHelper`, graph inputs, the clear-colour finding, sky pass position, DX12 binding. | -; two duplicate "7" sections (F25) |
| 15 | `ENGINE-ATMOSPHERE.md` | Atmosphere, scattering and colour grading (LUT). | `cbScattering` layout, the exact scattering formula, graph data, tone-map/LUT chain. | - |
| 16 | `ENGINE-BOOT-ORDER.md` | Boot order, `maindata\file.db` and archive priority. | `entry -> main -> boot`, file.db record layout and parser chain, duplicate priority, mods, loader comparison. | install/build facts dated 2026-06-13 |
| 17 | `ENGINE-CALLGRAPH-FULL.md` | Whole-population direct call graph. | 1,155,392 mapped `E8` calls, 761,622 unique edges, fan-in/fan-out extremes and distributions. | new 2026-11-08 (mtime only) |
| 18 | `ENGINE-CAMERA.md` | Camera handedness, projection and up axis. | LH view/projection, `[0,1]` depth, FOV/pitch/height from `camera.xml`, no shipped azimuth. | - |
| 19 | `ENGINE-CLASS-HIERARCHY.md` | MSVC RTTI inheritance tree. | 22,427 classes, 38,493 base edges, depth and root statistics, base-list layout. | new 2026-11-08 (mtime only) |
| 20 | `ENGINE-DEBUGGING.md` | `engine.ini` debug switches, failure highlighting, logging. | The `Debugging`/`Window`/`Capture` blocks, failure assets, `CLogger` entry points, viewer behaviour. | - |
| 21 | `ENGINE-EXE-KNOWLEDGE.md` | Consolidated facts about `Anno1800.exe`. | Orientation hub: PE layout, runtimes, Phoenix, `.fxo`, bake, readers, named map, RTTI counts. | - |
| 22 | `ENGINE-EYE-ADAPTATION.md` | Auto-exposure implementation. | 64-bin histogram chain, the nine settings constants, gate byte off, viewer implementation. | - |
| 23 | `ENGINE-FILE-RULES.md` | File classes and which field names which file. | The path -> file.db record -> bytes rule, per-class counts (scoped by path pattern), material-set trap. | - (counts are path-scoped; see F16) |
| 24 | `ENGINE-GRAPHICS-SETTINGS.md` | Menu -> engine -> renderer settings chain. | Registry names/addresses, tier record at `+0x90`, the two culls, texture `_N` selection, gamma, per-tier tables (8b). | 2026-11-08 for sections 8b/9 |
| 25 | `ENGINE-LIGHTING.md` | How `cLgtAmbient` and `cLgtDiffuse` are produced. | Graph x variance, `pow(...,2.2)`, the four-step copy chain, live-capture verification. | status "solved ... verified numerically" |
| 26 | `ENGINE-LOGGING.md` | `rdsdk::CLogger`: line format, levels, channels, sinks, file naming. | The log line grammar and the mapping from the viewer's `DebugLog` onto it. | - |
| 27 | `ENGINE-PASS-INVENTORY.md` | The engine's 70 render-pass registrations. | Pass table at `0x141c389b0` with callbacks/name strings, the 5-context split, the missing-pass roadmap. | - |
| 28 | `ENGINE-PHOENIX-MODULES.md` | Storm/Phoenix module registry (name -> id). | The 155-entry table, FNV-1a keying, 132 Storm + 21 Phoenix + 2 roots. | 2026-11-08 (mtime only) |
| 29 | `ENGINE-PIPELINE-INVENTORY.md` | Engine vs viewer pipeline coverage. | 26 RTT stages, 363 techniques, what the decompiled renderer has that the viewer lacks. | - |
| 30 | `ENGINE-POST-CONSTANTS.md` | Post-effect values the viewer substitutes, plus pass order. | `cLUTWeights`, `cDarkeningFactor`, `cGammaAdjust` offsets/formula, blue-noise path, `default.pfx` order. | - |
| 31 | `ENGINE-PRIORITY.md` | How the engine orders and executes passes. | The 5-context split, serial pass list, job creation, `EndFrame` submit path; retractions of earlier claims. | status legend CONFIRMED / OPEN |
| 32 | `ENGINE-PROP-SHADING.md` | Prop pixel-shader formulas and the viewer change. | `Prop/Type` -> effect table, vertex contract, Plant/SimplePBR/Terrain/Grass shading, dead `.prp` keys. | viewer status 2026-11-06 |
| 33 | `ENGINE-RENDERER.md` | Renderer overview. | Engine identity (RD3D / AnnoEngine), DX12 on this install, frame order, swapchain, terrain/water/post pipelines. | - |
| 34 | `ENGINE-RTTI-VTABLES.md` | RTTI type descriptors, locators and vtables. | 30,000 descriptors, 24,963 vtables, slot-count rule, named-slot bridge counts. | new 2026-11-08 (mtime only) |
| 35 | `ENGINE-RUNTIME-CHAIN.md` | The runtime chain as the engine log states it. | Log-order evidence, `.a7t` sessions, the DX11 run and the later DX12 run. | log build v18.4.1412158.165273 (2024-11-11) |
| 36 | `ENGINE-SEQUENCE-ARCHIVES.md` | Virtual path -> bytes after `file.db` is parsed. | Archive mount, path trie, `CFileIO_*`, resident buffers, the step table. | - |
| 37 | `ENGINE-SEQUENCE-CONFIG.md` | The config files read after boot. | Which config is read where (material set, ambient, camera), with the byte-scan method for xref-free literals. | - |
| 38 | `ENGINE-SEQUENCE-ISLANDS.md` | How a session and its islands load. | Object model, ordered call chain, step table, selectable water/river/material data. | - |
| 39 | `ENGINE-SETTINGS-GAPS-RE.md` | RE work order for unmodelled settings rows. | Registry key addresses and the open questions per row. | - |
| 40 | `ENGINE-SETTINGS-MENU-DATA.md` | What the shipped settings menu and camera settings contain. | The 17 graphics controls and the camera presets, read from `assets.xml`. | - |
| 41 | `ENGINE-SETTINGS-MENU.md` | The shipped settings-menu asset chain. | Nine menu assets/GUIDs and option key -> engine field mapping. | - |
| 42 | `ENGINE-SETTINGS-RE-RESULTS.md` | Answers to the settings work order. | Gamma, FSR, Posteffects, Shadow tier, Feedback, adapter and the remaining rows. | 2026-11-07 |
| 43 | `ENGINE-SHADER-CACHE-KEY.md` | The `.fxo` cache filename. | hash1 constant in all 56,832; hash2 = MD5 of the `.fx` for 80/89 sources and 55,104/56,832 containers; hash3 = `MD5(stem|variant|GlobalDefines|LocalDefines)`, verified on **8,736 containers / 58 families** with the `LocalDefines` rule (`ENGINE-SHADER-CACHE-HASH3.md`, "LocalDefines — the fourth hash component"); the 18 bytecode-less families characterised. | population checked 2026-11-08 |
| 44 | `ENGINE-SHADOW-CPU-PARTITIONS.md` | The default-path CPU shadow-partition builder. | `141ea1380` path, frustum corners, 1/2/3-partition geometry, per-partition matrix and bias. | in progress, 2026-11-07 |
| 45 | `ENGINE-SHADOW-PASS.md` | Implementation detail for a DX12 shadow pass. | Resource set/format, partition assignment, caster list, sampler, corrections to `ENGINE-SHADOWS.md`. | -; declares itself newer than SHADOWS |
| 46 | `ENGINE-SHADOWS.md` | The SDSM shadow algorithm. | One 2048x2048 map, split rule, off-centre ortho, cube-root bias, `cbShadow` layout. | - (several claims corrected by SHADOW-PASS) |
| 47 | `ENGINE-STREAMING.md` | Island page streaming, the `.rdm` reader and the prop draw path. | Page load/eviction, `.rdm` decode, `.prp` vs `.brp`, the addresses of both. | - |
| 48 | `ENGINE-TECHNIQUE-SETS.md` | The engine's pass/technique-set contract and its adoption in the viewer. | The four-function contract, the viewer's `PassRegistry` shape, what was and was not applied. | contract proven; viewer now uses it |
| 49 | `ENGINE-TERRAIN-BAKE-ARRAYS.md` | Creation of the baked terrain arrays, the slice pool and group descriptors. | `0x141eba720`, `DepthOrArraySize` = 1068 at defaults, free-slice pool, 512/128 targets. | Q1-Q3 answered; 2026-11-07 second pass |
| 50 | `ENGINE-TERRAIN-MESSAGE-MAP.md` | Terrain/session message map, `0x7f`-`0x9b`. | Names, handlers, `0x8f` payload, per-handler island offsets, confirmed-vs-hypothesis table. | - |
| 51 | `ENGINE-TERRAIN-PARITY-BAKE.md` | Bake-side parity between the engine's material path and the viewer. | Which shipped rule each surface step follows, the remaining deviations, cliff-normal-only. | status: per-pixel material path |
| 52 | `ENGINE-TERRAIN-PARITY-RUNTIME.md` | Runtime-side parity patch recipes. | R1/R2 applied; R3 (tangent-space normal + height bump) is an exact recipe, not applied. | R1+R2 applied 2026-11-04; R3 recipe |
| 53 | `ENGINE-TERRAIN-SCENE-GRAPH.md` | Terrain scene groups, LOD/fade and message dispatch. | The seven group maps and gates, LOD selection, which messages mutate the scene. | 2026-11-07 |
| 54 | `ENGINE-TERRAIN-SPLAT.md` | `psBakeSplat`, the four-target bake and what the surface reads. | Bake techniques, 512x512 MRT, coverage source, triplanar, dispatch, memory; U1-U3 unknowns. | - |
| 55 | `ENGINE-TERRAIN-SURFACE.md` | `psTerrain` per-pixel formula, layers, triplanar, normals. | The execution-order formula, inputs, coverage, normal production, lighting; supersedes the "x0.25" claim. | status: recovered and confirmed |
| 56 | `ENGINE-TOOLONE-LIVE-STATE.md` | `CToolOneManager`, the record stream and `/uset9export`. | Seven float slots, TLS record transport, `TextSources` distinction; lists five remaining unknowns. | closed for read/write path |
| 57 | `ENGINE-TREE.md` | The tree of what the binary holds. | Section layout, PE directories, imports, 2,866-symbol class tree, exports/Python bridge, direct call graph summary. | measured against exe SHA-256 `c323fd6b...` |
| 58 | `ENGINE-VEGETATION.md` | How the engine places and fades vegetation. | Prop-set -> prop-file chain, instance data, per-type fade rule, layers the viewer must add. | - |
| 59 | `ENGINE-VTABLE-NAMES.md` | Naming obfuscated RTTI classes from their named virtual slots. | 237 vtable/class bridges, 49 with 2+ votes, the semantic-name candidates and vote counts. | new 2026-11-08 (mtime only) |
| 60 | `ENGINE-WATER-IMPL.md` | Water pass implementation checklist. | Exact resource list, constants, sampling order, pass order/dispatch sizes, FFT split, sky cube; six corrections to `ENGINE-WATER.md`. | - |
| 61 | `ENGINE-WATER.md` | The water pass chain, targets, constants and viewer change. | Three producers, RTT formats, `psWaterFFT` formula, XML -> GPU constant path. | - |
| 62 | `ENGINE-WINDOW.md` | Window, message loop, swapchain and device. | Two windows, Win32 table, keyboard polling, DPI, swapchain format, resize, mode switching; second pass in section 19. | - |
| 63 | `ENGINE-WPF-D3DIMAGE.md` | Hosting D3D12 in WPF through `D3DImage`. | The five-stage bridge, its rules, measured fps. | measured on RTX 4090 |
| 64 | `SHADER-DEFINE-TABLE.md` | Where the per-effect `#define` table lives. | Six define-emitter functions, `.fxo` `GlobalDefines`, the 84-macro caveat. | - |
| 65 | `SHADER-SOURCE-MAP.md` | Every viewer shader function vs the shipped HLSL. | Per-function `file:line` mapping, invented viewer lines, the omissions the map implies. | map only; 21:08 revision cited |
| 66 | `TERRAIN-BAKE-PORT.md` | Design of the baked-terrain port. | Array/slice/level rules, memory budget, acceptance; supersedes its own section 4. | design only, not implemented, 2026-11-07 |
| 67 | `TERRAIN-BAKE.md` | The real island bake pass sequence. | Ten techniques, render targets, coverage math, triplanar, `cbTerrainBaking`, compression, chain measurements. | - |
| 68 | `TERRAIN-DEFINES-RE.md` | Terrain effect defines from binary evidence. | Define model (global vs per-effect), `USE_COMPLEX_LIGHTING`, `TERRAIN_BAKED_TEX_SIZE` = 512. | 2026-11-05 (mtime only) |
| 69 | `ENGINE-PE-MAP.md` | Static PE map read from the file bytes only. | Headers, sections (virtual and raw sizes), data directories, exports/imports, load config, resources, relocations, Rich header; verifies the counts in `ENGINE-EXE-KNOWLEDGE.md`. | new 2026-11-08; "no Ghidra, no game data" |
| 70 | `ENGINE-GRAPHICS-OPTION-TABLES.md` | The graphics option tables found in the executable. | The six-entry GraphicsQuality preset enum at `0x145e64f08`, the 13-entry option/maxima tables at `0x145f046a0`/`0x1451e3780`, the finding that per-preset values come from `engine.ini` (not the exe), and section 7's corrections to three earlier settings documents. | new 2026-11-08; Capstone only, no Ghidra |
| 71 | `ENGINE-PYTHON-BRIDGE.md` | The Python 3.5 binding surface (`PyInit_*`). | 13,285 rows over six modules, the pybind11 record shape, evidence rules, the shipped-script cross-check and its two open names. | new 2026-11-08 |
| 72 | `ENGINE-SHADER-FAMILIES.md` | The 18 bytecode-less `.fxo` families identified by their constant headers. | One-to-one mapping of the 18 hash2 families to `constants_*.fxh` layouts, with the shared names and the variant grid. | new 2026-11-08 |
| 73 | `ENGINE-SESSION-LOADER-JOB.md` | What drives the session-create dispatcher `FUN_1411762d0`. | `CSessionLoaderJob::Execute` (vtable QCA slot 2) -> `LoadTemplate` -> `FUN_1411762d0` -> `0x81` terrain create, `0x83` load island (XOR-masked submit), `0x85` finalize loading; job at `session+0x2d0`, submitted by `CGameSessionLoader` slot 12 -> `FUN_1400ca070`. | new 2026-11-08 |
| 74 | `ENGINE-PYTHON-NAMES.md` | The two Python names missing from the bridge table, and the 10 lowercase aliases. | `.pyc` contains both; the benchmark scripts are stale against this exe; 112/112 registrations use static literals; the 10 aliases are second spellings set by `FUN_1415f1c00`. | new 2026-11-08 |
| 75 | `ENGINE-FUNCTION-INVENTORY.md` | Every function in the executable, addressable. | 279,568 rows, 3,686 named addresses, fan-in/out from 761,622 edges; `.pdata` is the whole `.data` section; `.text1` coverage 1.3% (inferred). | new 2026-11-08 |
| 76 | `ENGINE-SHADER-CACHE-HASH3.md` | The `.fxo` hash3 rule and its evidence. | `MD5(stem|variant|GlobalDefines|LocalDefines)`; **8,736 containers / 58 families reproduced**; `LocalDefines` = `EffectFile+0xa0`, producers `RegisterTerrainTechnique 0x141da5990` and `InitTerrainBakingPass 0x141de8900`; 4 partial families + 18 unmatched remain. | new 2026-11-08 |
| 77 | `ENGINE-PYTHON-DEPTH2.md` | The two Python-bridge depth gaps, closed. | `uiscenes` Python keys are the qualified names; the short literal is a C++ type descriptor. All 1,374 `TextSources` owners confirmed (0 inferred). | new 2026-11-08 |
| 78 | `ENGINE-SETTINGS-APPLY.md` | What each graphics option actually changes. | 6/13 options end to end, 2 derived, 5 located; Lighting is the SSAO preset; Shadow is slot 2 (`+0x54`), not Lighting; apply order Object, ViewDistance, Lighting, Water, Shadow, Terrain. | new 2026-11-08 |
| 79 | `ENGINE-SETTINGS-BINDINGS.md` | The viewer binding table for the graphics menu. | Each of the 13 controls → exe slot, max, apply helper, and whether the value is game data or user state; the preset-row rule and the controls outside the 13. | new 2026-11-08 |
| 80 | `ANNO1800-WATER-CONSTANTS-TRACE.md` | Where the ocean shader constants come from. | Address + store per constant; instruction-read, second method (live buffer read) pending. | 2026-11-08 |
| 81 | `ENGINE-CORPUS.md` | Decompiled C for every Ghidra-defined native function. | **213,160 functions, 24/24 windows complete**; 213,155 bodies (5 documented failures); 3,686/3,686 named addresses; stored body is 1 B, the C is recovered by flow. | complete 2026-11-08 |
| 82 | `ENGINE-SHADER-RUNTIME-CACHE.md` | The user's runtime `Documents\Anno 1800\shaders\precompiled` cache. | 81 runtime-compiled `.fxo`; one `hash1`, five `hash2` families, all equal to a shipped `.fx` MD5; empty-`LocalDefines` hash3 matches 0/81; `phoenix_gui` and `local_update_mask_blur` compiled on demand. | new 2026-11-08; user state, not shipped data |
| 83 | `ENGINE-PUBLIC-CROSSCHECK.md` | Public sources vs the local evidence, and what they may and may not be used for. | 14 claims corroborated (763 slices, 2048/1365 lights, 64×64 sky, `R32_UINT` 5-bit material map, MSAA/`R16G16B16A16_FLOAT`, Phoenix UI, ground-cover `GroundObjects`); 8 open observations; §5 the five priority leads (`.cfg` decals + `ShaderID 2`, `.rdp`, river splines, `WaveSize`/4096, ground cover), the island data model, and the Blender-addon schema; includes the full `.cfg` `ShaderID` histogram (7,927 files, 13 ids) with the **unresolved conflict** against the addon's own table (1 and 6 differ, 4 and 5 were unmapped), the `DECAL` node with its detail-scatter fields, and the material/`PropGrid` ordering contracts; engine naming (no official name, `rd3d`, Empire Engine = 117). | new 2026-11-08; secondary sources, never evidence for an address |
| 84 | `ANNO1800-CFG-DECALS.md` | `.cfg` `DECAL` nodes: population, four types and the shader each uses. | 2,570 files / 3,573 nodes; `Terrain` 3,497 (id 1, `decal_pbr.fx`), `Terrain-Baked` 67 (id 2, baked), `Vehicle` 7, `Projected` 2; vertex/instance data, terrain-height placement, three decal passes; five open items. | new 2026-11-08 |
| 85 | `ENGINE-DATA-VS-CODE.md` | Every render-path value classified as shipped data, engine default, or engine constant. | Code defaults verified at instruction (`MaterialIDBlockSize 4`, `MaxMeshLevel 8`, bake 310 MiB / 1.4f, LOD bias −0.3, `LightBoundToCamera` +0x38); code constants (512, 0.45, 0.5, 240, 4096); data that looks like code (800 in `shadow.fx`); `Terrain/Version` has no default; five traps. | new 2026-11-08; Capstone, no Ghidra |
| 86 | `ENGINE-SETTINGS-DEFAULTS.md` | Every `engine.ini` key the exe reads, its struct offset, code default and shipped value. | 51 ini keys in 8 sections + 13 `enginesettings` keys; a missing key leaves the constructor value (read mode jumps to the epilogue); `DeviceType` code default is **DX11**, not DX12; `default.xml`/`extended.xml` state none of the ini keys; preset reader split (`FUN_140a70370` vs `FUN_140a70580`). | new 2026-11-08; instruction-level, 51/51 machine-checked |
| 87 | `ENGINE-INPUT-ACTIONS.md` | The engine's input-action id → name → ordinal tables. | `0x144257690` emits `  [<id>, "<Name>"]` (`std::string::append` `0x14004f460`, decimal `to_string` `0x140051040`), **299 entries** (299 `call 0x140051040` / 598 `call 0x14004f460` in a 16,491-byte body), 0 duplicates; five callers wrap it as `{ "selection" : "<n>", "options" : [ … ] }}`; `0x1441f96b9` proves the id is a stored value (`Invalid` `0x5044C610` sentinel, `AnyKey` `0x58DEC725`); ladder `0x14247ADC0`-`0x14247C070` (299 ids, 299 ordinal blocks, no `.pdata` entry) is called from `0x1423C1200` at `0x1423C1253`, i.e. id in, ordinal out. **Ordinal join incomplete**: 222-prefix resolves to `0…220` + `0xFFFFFFFF`, 17 tail pairs in §4.1, rest unmeasured. The id's derivation is UNKNOWN (30 hash families, 5 encodings, 11 prefixes, 0 matches). No viewer impact. | new 2026-11-08; instruction-level, extractor in `tools\annore\re\input_actions.py` (TSV still the 222-row prefix, §7) |
---

## 2. TSV tables (`docs/anno1800/engine/`, 31 files)

Row counts are data rows (header excluded), counted with `Import-Csv`. The physical line count is one
higher because of the trailing newline.

| # | path | columns | rows (counted) | what it holds / where documented |
|---:|---|---|---:|---|
| 1 | `ANNO1800-RENDER-MESSAGES.tsv` | `opcode`, `name`, `case` | **339** | One row per render-message opcode `0x000`-`0x152`; case = dispatcher case address. Documented in `ANNO1800-RENDER-MESSAGES.md`. |
| 2 | `engine-callgraph.tsv` | `caller_address`, `caller`, `callee_address`, `callee`, `calls` | **2,557** | Direct `E8` edges where both ends carry a log-string name; the named subset of `ENGINE-CALLGRAPH-FULL.md`. Summarised in `ENGINE-TREE.md` section 7 and `ENGINE-EXE-KNOWLEDGE.md` section 7. |
| 3 | `engine-callgraph-hubs.tsv` | `address`, `fan_in`, `fan_out`, `body_bytes`, `name` | **1,000** | The 1,000 highest fan-in functions; documented in `ENGINE-CALLGRAPH-FULL.md`. |
| 4 | `engine-class-hierarchy.tsv` | `child_td`, `child_code`, `base_td`, `base_code`, `num_bases` | **38,493** | One row per unique base edge, self excluded; documented in `ENGINE-CLASS-HIERARCHY.md`. |
| 5 | `engine-phoenix-registry.tsv` | `order`, `frame_offset`, `id`, `name`, `string_address`, `family` | **155** | The Storm/Phoenix module registry; documented in `ENGINE-PHOENIX-MODULES.md`. |
| 6 | `engine-rtti-types.tsv` | `type_descriptor`, `mangled_name`, `class_code`, `kind`, `has_vtable`, `vtable`, `slots`, `vtable_count` | **30,000** | All MSVC RTTI type descriptors; documented in `ENGINE-RTTI-VTABLES.md`. |
| 7 | `engine-tree.tsv` | `namespace`, `class`, `method`, `string_address`, `function_addresses` | **2,866** | Log-string symbol -> `.pdata` function address(es); documented in `ENGINE-TREE.md` section 4 and `ENGINE-EXE-KNOWLEDGE.md` section 7. |
| 8 | `engine-vtable-names.tsv` | `class_code`, `vtable`, `slots`, `named_slots`, `semantic_name`, `owner_votes`, `evidence` | **237** | Every vtable -> class-name bridge; documented in `ENGINE-VTABLE-NAMES.md`. |
| 9 | `engine-vtables.tsv` | `vtable`, `section`, `locator`, `type_descriptor`, `class`, `class_code`, `slots`, `first_slot`, `last_slot`, `named_slot`, `named_name` | **24,963** | All complete-object vtables; documented in `ENGINE-RTTI-VTABLES.md`. |
| 10 | `engine-imports.tsv` | `dll`, `name_or_ordinal`, `ordinal`, `hint`, `rva` | **762** | Regular (load-time) imports; documented in `ENGINE-PE-MAP.md` sections 0 and 10.1. |
| 11 | `engine-delay-imports.tsv` | `dll`, `name_or_ordinal`, `ordinal`, `hint`, `rva` | **35** | Delay-load imports; documented in `ENGINE-PE-MAP.md` sections 0 and 10.1. |
| 12 | `engine-exports.tsv` | `ordinal`, `name`, `rva`, `forwarder` | **374** | All named exports; appendix A of `ENGINE-PE-MAP.md` and its section 4. |
| 13 | `engine-shader-cache.tsv` | `fx_path`, `bytes`, `md5`, `fxo_count`, `hash3_count` | **89** | One row per shipped `.fx`, with its MD5 and how many `.fxo` containers use it; documented in `ENGINE-SHADER-CACHE-KEY.md`. |
| 14 | `engine-python-api.tsv` | `module`, `name`, `kind`, `evidence_address`, `string_address`, `confidence` | **13,285** | Python-bridge registrations; documented in `ENGINE-PYTHON-BRIDGE.md`. |
| 15 | `engine-tree-labeled.tsv` | `namespace`, `class`, `method`, `string_address`, `function_addresses`, `kind`, `link_status`, `name_confidence` | **3,128** | Derived symbol table with link/name confidence labels. No document references it and its provenance is not recorded; treat it as working data, not an authoritative table. |
| 16 | `engine-shader-families.tsv` | `hash2`, `containers`, `size_range`, `top_source`, `shared_names`, `subsystem`, `confidence`, `layout_header`, `fx_users` | **18** | The 18 bytecode-less families and their constant headers; documented in `ENGINE-SHADER-FAMILIES.md`. |
| 17 | `engine-python-names.tsv` | `file`, `name`, `offset`, `kind`, `confidence` | **6** | The two names across `.py`/`.pyc`/exe, with offsets; documented in `ENGINE-PYTHON-NAMES.md`. |
| 18 | `engine-python-aliases.tsv` | `alias`, `alias_string`, `target`, `target_string`, `evidence` | **10** | The lowercase module aliases set by `FUN_1415f1c00`; documented in `ENGINE-PYTHON-NAMES.md` §10. |
| 19 | `engine-functions.tsv` | `address`, `size`, `section`, `named`, `names`, `fan_in`, `fan_out` | **279,568** | Every `.pdata` function with direct-call degrees; documented in `ENGINE-FUNCTION-INVENTORY.md`. |
| 20 | `engine-shader-hash3.tsv` | `family`, `hash3`, `candidate_input`, `computed_hash`, `match`, `note` | **8,776** | 8,736 matching container rows + family summaries; documented in `ENGINE-SHADER-CACHE-HASH3.md`. |
| 21 | `engine-python-depth2.tsv` | `module`, `name`, `previous_owner`, `resolved_owner`, `status`, `evidence_address` | **1,385** | 1,374 `TextSources` owners + 11 `uiscenes` samples; documented in `ENGINE-PYTHON-DEPTH2.md`. |
| 22 | `engine-settings-apply.tsv` | `option_index`, `option_name`, `settings_field`, `helper`, `renderer_field`, `tier`, `value`, `evidence_address` | **137** | Per-option renderer fields and tier values; documented in `ENGINE-SETTINGS-APPLY.md`. |
| 23 | `engine-shader-runtime-cache.tsv` | `file`, `hash1`, `hash2`, `hash3`, `stem`, `source`, `defines`, `empty_localdefines_match`, `bytes` | **81** | The runtime-compiled `.fxo` cache; documented in `ENGINE-SHADER-RUNTIME-CACHE.md`. |
| 24 | `engine-shader-localdefines.tsv` | `family`, `condition`, `define`, `value`, `evidence_address`, `matched_rows` | **102** | The `LocalDefines` conditions per family (62 families), with the address that proves each; documented in `ENGINE-SHADER-CACHE-HASH3.md`, "LocalDefines — the fourth hash component". |
| 25 | `engine-cfg-shaderid.tsv` | `shader_id`, `occurrences`, `files`, `viewer_family`, `verdict`, `example_path` | **13** | Every `<ShaderID>` in all 7,927 shipped `.cfg` (6,850 carry one), with the viewer's family and the shipped evidence; documented in `ENGINE-PUBLIC-CROSSCHECK.md` §5.1. |
| 26 | `engine-a7minfo-activemaprect.tsv` | `path`, `map_size`, `active_map_rect`, `grid`, `rect_w`, `rect_h`, `offset_x`, `offset_y`, `differs_from_map` | **301** | Every shipped `.a7minfo` decoded; proves the rect order `x0,y0,x1,y1` and that 252/301 are smaller than the map; documented in `ENGINE-PUBLIC-CROSSCHECK.md` C15. |
| 27 | `engine-cfg-shaderid-vertexformat.tsv` | `shader_id`, `vertex_format`, `materials` | **36** | The `(ShaderID, VertexFormat)` cross-tab over 27,588 material blocks; proves the id is half the signature and refutes `1 = Model`; documented in `ENGINE-PUBLIC-CROSSCHECK.md` §5.1. |
| 28 | `engine-settings-defaults.tsv` | `key`, `struct_offset`, `kind`, `code_default`, `xml_value`, `evidence` | **64** | 51 `engine.ini` keys + 13 `enginesettings` keys with the constructor default and the evidence site; documented in `ENGINE-SETTINGS-DEFAULTS.md`. |
| 29 | `engine-corpus-index.tsv` | `address`, `name`, `bytes`, `section`, `chunk`, `line_in_chunk`, `symbol_count` | **213,160** | Every Ghidra-defined native function with its chunk and header line; `bytes` is the stored body (1 for all), not the C size; documented in `ENGINE-CORPUS.md`. |
| 30 | `engine-vertex-formats.tsv` | `rdata_va`, `name`, `format`, `bytes_computed` | **25** | The shipped `{char* name, char* format}` vertex-format registry at `.rdata 0x145f24520`; entry count proved by the consumer loop bound `0x141d4cf62 cmp r9d,0x19` and by reading all 25 pairs (the first extraction stopped at 23 and missed `StreetTangentVertex`, `DClusterVertex`). `InlandWaterVertex` = `P3f_T4b_T4b_T4b_T2f_T3f_T1u`; `NuggetsVertex` = `C4u_C4c_C4c` = 16 B, the proven `.tmc` terrain stride. `bytes_computed` is derived from unit widths (`u=2`, forced by that stride), **not** read from the file. Referenced from `ANNO1800-WATER-WEATHER-PLAN.md` §2. |

| 31 | `engine-input-actions.tsv` | `ordinal`, `resolved`, `id_hex`, `id_dec`, `name`, `json_site`, `name_literal` | **222 (of 299)** | The engine's input-action table: the id the option list at `0x144257690` prints, the ordinal the ladder at `0x14247ADC0` returns, and the name literal. **Incomplete**: this file is the 222-row prefix produced before the extractor's window was fixed to the `.pdata` size of 16,491 B, so the tail (from `MPLobbyManageMode` onward) is missing and `resolved` is misleading there; regenerate per `ENGINE-INPUT-ACTIONS.md` §7. |

Cross-checks that hold: 339 opcodes = `0x153` entries (`ANNO1800-RENDER-MESSAGES.md:1,14`) and, re-read from
the installed exe on 2026-11-08, **339/339 opcode names match `qword[0x1451f0d10 + op*8]` with 0 mismatches
and 339/339 case addresses fall inside `ProcessRenderMessage`** (`ANNO1800-RENDER-MESSAGES.md` "Validation"); 2,557
named edges (`ENGINE-TREE.md:3635`, `ENGINE-CALLGRAPH-FULL.md` "2557 / 2557"); 155 registry entries
(`ENGINE-PHOENIX-MODULES.md`); 30,000 descriptors and 24,963 vtables (`ENGINE-RTTI-VTABLES.md:50-55`);
38,493 base edges (`ENGINE-CLASS-HIERARCHY.md:28`); 279,568 inventory rows and 761,622 edges reproduced (`ENGINE-FUNCTION-INVENTORY.md`); 8,736 hash3 matches / 58 families (`ENGINE-SHADER-CACHE-HASH3.md`); 237 bridges, 49 with 2+ votes
(`ENGINE-VTABLE-NAMES.md` "Counts"); 762 + 35 = 797 imports and 374 exports (`ENGINE-PE-MAP.md`
section 0); 80/89 sources and 55,104/56,832 containers (`ENGINE-SHADER-CACHE-KEY.md`).
---

## 3. Reader documents (`docs/anno1800/readers/`, 23 Markdown files)

| # | path | one-line purpose | authoritative for | date / status (as stated) |
|---:|---|---|---|---|
| 1 | `DDS-READER.md` | Classifies every `.dds` the game ships. | Format/mip census of 160,374 `.dds` (0 unreadable, 0 missing), produced by `DdsReader`. | generated; index md5 `4e72cc88...` |
| 2 | `FORMAT-INVENTORY.md` | Inventory of every file format in `maindata`. | Live-file and byte counts per extension over the 442,067-record index; `.data` record decode. | sections dated 2026-11-05 / 2026-11-07 |
| 3 | `READER-CBTERRAINNODE.md` | Who fills `cbTerrainNode` (b1, space 3). | The producer `0x141de4da0`, the 0x3c-byte upload, block layout, mirroring quadrant. | producer found |
| 4 | `READER-COMMAND-STREAM.md` | The per-thread command queue and its drain. | `rd3d::CMessageQueue` (0x88 B, vtable `0x1451f1a60`, 11 slots), wire format, drain, `0x81` payload, drain order. | closed for the island load path |
| 5 | `READER-CONTAINER-AND-TINT.md` | RDA `.a7m` container reader and the tint `.dds` path. | 0x318 header, 0x20 block header, 0x230 directory entry, member fetch, tint page layout. | PROVEN/INFERRED/UNKNOWN labelled |
| 6 | `READER-CTTPAGE.md` | The island page object and the `.ctt` height-page decoder. | Page object layout, `.ctt` container/decode, border texels, normal production, tint difference. | recovered from the binary |
| 7 | `READER-DDS.md` | What the engine does when it reads a DDS. | `0x141db9090` format decision, the 41 DX10 cases, sRGB/mips/array rules, reader-vs-engine diff. | - |
| 8 | `READER-EXE-TOOLS.md` | Inventory of the engine's own readers/tools. | Named read entry points and which are strings-only vs decompiled; the in-exe editor. | rows are leads unless decompiled |
| 9 | `READER-FILEDB.md` | The island document reader (`.a7m`/`.a7minfo`/`file.db`) and the `.prp`/`.cfg` tokeniser. | FileDB v3 layout, footer/name table, the pseudo-XML grammar, address index. | replaces the spec-only version |
| 10 | `READER-FXO.md` | The game's compiled shaders (`data/shaders/cache/*.fxo`). | Container tags, naming, the base-cache population, DXBC records. | measured from shipped bytes |
| 11 | `READER-GAMEDATA.md` | The engine's `gamedata.data` reader. | Document envelope, `ObjectGroups`/`Nuggets`/`Regions`, the complete `PropGrid` layout in `rd3d.data`. | PROVEN/INFERRED/UNKNOWN |
| 12 | `READER-INVENTORY.md` | Every format the game ships and where our reader comes from. | Provenance (exe/spec/shipped/tool/none) per format; the ranked gaps. | measured via `RdaConsole list` |
| 13 | `READER-ISLAND-RULES.md` | Island reader rules from the executable. | Version gate, defaults (`MaterialIDBlockSize` 4, `MaxMeshLevel` 8), the four registration routes, load order. | derived 2026-11-07; supersedes parts of RD3D-HEADER |
| 14 | `READER-ISLAND-XPATHS.md` | Full XPath catalogue for island documents. | Every path a reader must address, per document, with engine read site. | catalogue; engine sites not separately justified (F24) |
| 15 | `READER-NODE-TREE.md` | The terrain node tree and the uint16 -> world chain. | Direction table for the three serializers, the 0x30-byte node, level document, node->world placement. | 1 of 301 decoded islands examined |
| 16 | `READER-RD3D-HEADER.md` | The `rd3d.data` island header reader. | Chain that reads the header, field tables A/B/C, squared distances, island+0xa4 map. | replaces the `FUN_1411763e0` claim |
| 17 | `READER-TMC-DIRECTION.md` | Direction gating for the `.tmc` chain, `doc+0x40`, `GroundObjects`. | READER/WRITER/POLYMORPHIC verdicts per function, the setter of `doc+0x40`, the 0x70-byte record. | - |
| 18 | `READER-TMC-MESH.md` | The `.tmc` mesh chunk decode path. | Read entry, page handler, per-cluster wrapper, writer identification, 16-byte vertex, index format, LOD framing. | independent re-derivation |
| 19 | `READER-TMC.md` | The `.tmc` page reader (document shape and field table). | FileDB document shape, field table, 16-byte vertex proof, LOD vs `.ctt`, what changed. | corrected against the decompiled engine |
| 20 | `READER-UNREAD-FORMATS.md` | The nine formats the island renderer does not read. | `.ifo`/`.bfg`/`.brp`/`.fc`/`.rdp`/`.a7me`/`.fxo`/`.wem`/`.bnk` classification and "needed?" verdict. | nothing implemented |
| 21 | `SOUND-INVENTORY.md` | Sound shipped by the game. | `.bnk`/`.wem` counts, container layouts (`BKHD`/`DIDX`/`DATA`, `RIFF`/`fmt `). | read-only inventory |
| 22 | `READER-CODE-DEFAULTS.md` | Every island/terrain field the exe substitutes when the document omits it. | 38 fields: `Terrain/Version` reject, `MinY/MaxY` −999, `CoarseHeightMap` regeneration, block-map widths 4/8/4, `MaterialSetFileName` `terra_01.xml` (98/301 absent), `UnitScale` data 301/301, `NodesPerMeshCluster` 0 fatal, 1-byte `Locked`/`Rotation90`; the serializer omits fields equal to default. | new 2026-11-08; instruction-level |
| 23 | `READER-RDM.md` | The `.rdm` prop mesh container: address map, direction, header, block framing, records. | The read path `0x144287460` → `0x144287560` with `0x144288E80`/`0x144288F40`/`0x144286700`/`0x144289E70`; **writers** `0x144288360` (root) and `0x144286BE0` (meta) excluded from the read path; 20-byte header with the byte-order swap decided by the version byte; count at `payload-8` / stride at `payload-4`; root caps `0x34`/`0x48`; descriptor size table `.xtext 0x1454DAF50`. Consolidates `ENGINE-STREAMING.md` §2.3-2.4 and `READER-AUDIT.md` §1 rather than re-deriving them; records the stale line range in `READER-AUDIT.md:57`. | new 2026-11-08; consolidation + direction table, no tool run |
---

## 4. Start here

For someone who wants to understand the executable, in this order. Each step is short and produces a
mental model the next step assumes.

1. **`ENGINE-EXE-KNOWLEDGE.md`** - one page of measured facts: PE layout, runtimes, Phoenix, `.fxo`,
   readers, the named-method map, RTTI. Read this first; it points at the long documents.
2. **`ENGINE-TREE.md` sections 1-4** with `engine-tree.tsv` - what the binary is made of: sections,
   imports/exports, and the 2,866-symbol namespace/class tree.
3. **`ENGINE-ARCHITECTURE.md`** then **`ENGINE-RENDERER.md`** - the object model (40 managers,
   26 renderers) and the frame. Both are older than step 4; treat their pass-order details as
   superseded where `ENGINE-PRIORITY.md` retracts them (`ENGINE-PRIORITY.md` section 0 lists exactly
   which claims are wrong).
4. **`ENGINE-PRIORITY.md`** then **`ENGINE-PASS-INVENTORY.md`** then **`ENGINE-TECHNIQUE-SETS.md`** -
   how passes are registered (70 entries), split over contexts, executed, and what a pass object is.
5. **`ENGINE-CALLGRAPH-FULL.md`** + `engine-callgraph-hubs.tsv`, and **`ENGINE-RTTI-VTABLES.md`** +
   **`ENGINE-CLASS-HIERARCHY.md`** - who calls whom, and the real class/vtable structure behind the
   obfuscated names. This is the object-model layer the named tree cannot show.
6. **`ENGINE-BOOT-ORDER.md`** -> **`ENGINE-SEQUENCE-ARCHIVES.md`** -> **`ENGINE-SEQUENCE-CONFIG.md`**
   -> **`ENGINE-SEQUENCE-ISLANDS.md`** -> **`ENGINE-STREAMING.md`** - from process start to an island
   on screen: file.db, archives, VFS, config, session, island pages.
7. **`ANNO1800-RENDER-MESSAGES.md`** (+ TSV) and **`READER-COMMAND-STREAM.md`** - the message
   interface between gameplay and renderer; **`ENGINE-TERRAIN-MESSAGE-MAP.md`** for the terrain and
   session subset with payloads.
8. **Domain deep dives**, in whatever order the task needs:
   terrain (`ENGINE-TERRAIN-SPLAT.md`, `ENGINE-TERRAIN-SURFACE.md`, `TERRAIN-BAKE.md`,
   `ENGINE-TERRAIN-BAKE-ARRAYS.md`, `TERRAIN-BAKE-PORT.md`), water (`ENGINE-WATER.md`,
   `ENGINE-WATER-IMPL.md`), atmosphere/light (`ENGINE-ATMOSPHERE.md`,
   `ENGINE-ATMOSPHERE-IMPL.md`, `ENGINE-LIGHTING.md`, `ENGINE-EYE-ADAPTATION.md`), shadows
   (`ENGINE-SHADOWS.md`, `ENGINE-SHADOW-PASS.md`), props (`ENGINE-PROP-SHADING.md`,
   `ENGINE-VEGETATION.md`), post (`ENGINE-AA-SSAO-BLOOM.md`, `ENGINE-POST-CONSTANTS.md`), window and
   device (`ENGINE-WINDOW.md`).
9. **Shaders**: `SHADER-SOURCE-MAP.md` (viewer function -> shipped HLSL), `SHADER-DEFINE-TABLE.md`
   (where defines come from), `TERRAIN-DEFINES-RE.md` (terrain defines proven from the binary).
10. **Readers**: `READER-INVENTORY.md` -> `READER-FILEDB.md` -> `READER-CONTAINER-AND-TINT.md` ->
    `READER-RD3D-HEADER.md` -> `READER-NODE-TREE.md` -> `READER-TMC.md` / `READER-TMC-MESH.md` /
    `READER-TMC-DIRECTION.md` -> `READER-CTTPAGE.md` -> `READER-GAMEDATA.md` -> `READER-DDS.md` ->
    `READER-FXO.md` -> `READER-UNREAD-FORMATS.md`.
11. **Python bridge**: `ENGINE-PYTHON-BRIDGE.md` (13,285 registrations, the six `PyInit_*` modules,
    and the shipped-script cross-check with its two open names).

If you only need one subsystem, use the cross-reference map below and ignore the rest.

---

## 5. Cross-reference map

| question | read | section / table |
|---|---|---|
| What is in the executable overall? | `ENGINE-EXE-KNOWLEDGE.md`, `ENGINE-TREE.md` | all; TREE sections 1-4, 6-7 |
| PE layout: sections, imports, exports | `ENGINE-TREE.md` | sections 1-3, 6 |
| PE map from the file bytes (headers, directories, load config, resources, relocations) | `ENGINE-PE-MAP.md` | sections 0-9, appendices A-C |
| Imports / delay imports / exports as lists | `engine-imports.tsv`, `engine-delay-imports.tsv`, `engine-exports.tsv`; `ENGINE-PE-MAP.md` | section 0, section 10, appendix A |
| PE data directories | `ENGINE-TREE.md` section 2; `ENGINE-EXE-KNOWLEDGE.md` section 1 | tables |
| Named methods and their addresses | `ENGINE-TREE.md` section 4 + `engine-tree.tsv` | namespace/class/method tables |
| Direct call graph (named only) | `ENGINE-TREE.md` section 7 + `engine-callgraph.tsv` | summary block |
| Direct call graph (whole population) | `ENGINE-CALLGRAPH-FULL.md` + `engine-callgraph-hubs.tsv` | Counts / Extremes |
| Class hierarchy and vtables | `ENGINE-RTTI-VTABLES.md`, `ENGINE-CLASS-HIERARCHY.md`, `ENGINE-VTABLE-NAMES.md` | Counts / Depth distribution / named bridge |
| Python bridge and runtimes | `ENGINE-TREE.md` section 6; `ENGINE-EXE-KNOWLEDGE.md` section 2 | export table |
| Boot, `file.db`, archive priority | `ENGINE-BOOT-ORDER.md`; short version `ARCHIVE-ORDER.md` | sections 1-5, 13-16 |
| Which archive supplies a path | `ENGINE-ARCHIVE-OVERRIDE.md` | sections 1-2 |
| `.rda` / FileDB container format | `ENGINE-ARCHIVE.md`; `READER-CONTAINER-AND-TINT.md`; `READER-FILEDB.md` | container sections |
| Virtual path -> bytes | `ENGINE-SEQUENCE-ARCHIVES.md` | sections 1-6 |
| Config files read after boot | `ENGINE-SEQUENCE-CONFIG.md` | table in section 2 |
| Session/island load order | `ENGINE-SEQUENCE-ISLANDS.md`; `ENGINE-RUNTIME-CHAIN.md` | step table |
| Island page streaming / `.rdm` | `ENGINE-STREAMING.md` | sections 1-3 |
| File classes and naming fields | `ENGINE-FILE-RULES.md` | sections 1-4 |
| Render loop and pass order | `ENGINE-PRIORITY.md`; `ENGINE-RENDERER.md`; `ENGINE-ARCHITECTURE.md` | PRIORITY sections 0-5 |
| The 70 passes and what they draw | `ENGINE-PASS-INVENTORY.md` | section 2 |
| Pass objects / technique sets | `ENGINE-TECHNIQUE-SETS.md` | sections 1-4 |
| Render-target stages and coverage | `ENGINE-PIPELINE-INVENTORY.md` | section 2 |
| Opcodes and dispatcher cases | `ANNO1800-RENDER-MESSAGES.md` + TSV | "Every opcode" |
| Command queue and drain | `READER-COMMAND-STREAM.md` | sections 2-4 |
| Terrain/session message payloads | `ENGINE-TERRAIN-MESSAGE-MAP.md` | sections 1, 4, 5 |
| Terrain bake passes and targets | `TERRAIN-BAKE.md`; `ENGINE-TERRAIN-SPLAT.md` | pass table / section 1-2 |
| Baked texture arrays and slice pool | `ENGINE-TERRAIN-BAKE-ARRAYS.md`; `TERRAIN-BAKE-PORT.md` | sections 1-3 / 5-9 |
| Terrain surface formula | `ENGINE-TERRAIN-SURFACE.md` | sections 2-9 |
| Terrain material blocks (IDs/alphas) | `ANNO1800-MATERIAL-BLOCK-RULES.md` | sections 1-4c |
| Terrain scene groups and LOD | `ENGINE-TERRAIN-SCENE-GRAPH.md` | sections 1-2 |
| Water pass, FFT, constants | `ENGINE-WATER.md`; `ENGINE-WATER-IMPL.md` | WATER-IMPL sections 1-8 |
| Water/river/weather assets | `ANNO1800-WATER-WEATHER-PLAN.md` | section 1 |
| Atmosphere, scattering, sky | `ENGINE-ATMOSPHERE.md`; `ENGINE-ATMOSPHERE-IMPL.md` | sections 1-4 |
| Light colours (`cLgtAmbient`/`cLgtDiffuse`) | `ENGINE-LIGHTING.md` | sections 1-7 |
| Auto-exposure | `ENGINE-EYE-ADAPTATION.md` | sections 2-4 |
| Shadows (algorithm) | `ENGINE-SHADOWS.md` | sections 0-6 |
| Shadows (DX12 implementation) | `ENGINE-SHADOW-PASS.md`; `ENGINE-SHADOW-CPU-PARTITIONS.md` | sections 1-6 |
| Props and vegetation | `ENGINE-PROP-SHADING.md`; `ENGINE-VEGETATION.md` | PROP sections 4-12; VEG sections 1-4 |
| AA / SSAO / bloom | `ENGINE-AA-SSAO-BLOOM.md`; `ENGINE-ANTIALIASING.md` | sections 1-3 |
| Post constants and pass order | `ENGINE-POST-CONSTANTS.md` | sections 1-5 |
| Settings: menu -> engine | `ENGINE-GRAPHICS-SETTINGS.md`; `ENGINE-SETTINGS-MENU.md`; `ENGINE-SETTINGS-MENU-DATA.md`; `ENGINE-GRAPHICS-OPTION-TABLES.md` | GRAPHICS sections 1-3, 8b-9; OPTION-TABLES sections 3-5 |
| Settings: RE results per row | `ENGINE-SETTINGS-RE-RESULTS.md`; `ENGINE-SETTINGS-GAPS-RE.md` | sections 1-7 |
| Window, swapchain, resize, device | `ENGINE-WINDOW.md`; `ENGINE-RENDERER.md` (Swapchain) | WINDOW sections 0-14, 19 |
| Camera handedness/FOV/pitch | `ENGINE-CAMERA.md`; `ENGINE-SETTINGS-MENU-DATA.md` section 2 | sections 1-7 |
| Camera/object sequences | `CAMERA-SEQUENCES.md` | sections 1-4 |
| Logging and debug switches | `ENGINE-LOGGING.md`; `ENGINE-DEBUGGING.md` | LOGGING sections 0-11 |
| Live-state / ToolOne | `ENGINE-TOOLONE-LIVE-STATE.md` | sections 1-4 |
| Shader sources and defines | `SHADER-SOURCE-MAP.md`; `SHADER-DEFINE-TABLE.md`; `TERRAIN-DEFINES-RE.md` | all |
| `.fxo` cache and its name | `READER-FXO.md`; `ENGINE-SHADER-CACHE-KEY.md` | FXO sections 0-4 |
| Runtime-compiled `.fxo` (user cache) | `ENGINE-SHADER-RUNTIME-CACHE.md` + `engine-shader-runtime-cache.tsv` | all |
| What the engine is called | `ENGINE-EXE-KNOWLEDGE.md`; `ENGINE-PUBLIC-CROSSCHECK.md` | §1.1; §3 |
| Public sources vs local evidence | `ENGINE-PUBLIC-CROSSCHECK.md` | §1 (corroborated), §2 (open) |
| Is a value data or code? | `ENGINE-DATA-VS-CODE.md` | §1 defaults, §2 constants, §3 data, §5 traps |
| `engine.ini` keys and their defaults | `ENGINE-SETTINGS-DEFAULTS.md` + `engine-settings-defaults.tsv` | all |
| DDS formats | `READER-DDS.md`; `DDS-READER.md` | DDS section 3; DDS-READER census |
| `rd3d.data` header | `READER-RD3D-HEADER.md`; `READER-ISLAND-RULES.md`; `READER-ISLAND-XPATHS.md` | field tables A-C |
| `.a7m` / `.a7minfo` / `file.db` | `READER-FILEDB.md`; `READER-CONTAINER-AND-TINT.md` | sections 1-5 |
| `gamedata.data` | `READER-GAMEDATA.md` | sections 0-9 |
| Terrain node tree | `READER-NODE-TREE.md`; `READER-CBTERRAINNODE.md` | sections 1-7 |
| `.tmc` mesh pages | `READER-TMC.md`; `READER-TMC-MESH.md`; `READER-TMC-DIRECTION.md` | all |
| `.ctt` height pages | `READER-CTTPAGE.md`; `READER-RD3D-HEADER.md` | sections 1-5 |
| Formats we do not read | `READER-UNREAD-FORMATS.md`; `FORMAT-INVENTORY.md` | per-extension sections |
| Sound | `SOUND-INVENTORY.md` | sections 1-3 |
| Island porting (1800 <-> 117) | `ANNO1800-117-PORT-TRANSFORM-SPEC.md`; `ANNO1800-PORT-VALIDATOR-DESIGN.md`; `ANNO1800-MATERIAL-BLOCK-RULES.md` | all |
| Viewer-only designs | `ANNO1800-GPU-MIPS-DESIGN.md`; `TERRAIN-BAKE-PORT.md`; `ENGINE-WPF-D3DIMAGE.md` | all |
---

## 6. Findings

The audit found no file changes made outside this `INDEX.md`. Everything below is a reading of what
the documents say; where two documents disagree, both are quoted and the item is marked
**UNRESOLVED** rather than resolved in favour of one. "Confirmed" items below are inside a document
and were checked against the other documents that mention the same fact.

### 6.1 Contradictions: same address, table or count

**F1. `0x141c46150`: the dispatcher table address and the number of cases.**
`ENGINE-TERRAIN-SCENE-GRAPH.md:217` calls it a "310-case opcode switch (`CMP EDX,0x152` /" and
`:218` writes the dispatch as `JMP [0x1451f0d10 + EDX*4]`. But `ANNO1800-RENDER-MESSAGES.md:13` says
`0x1451f0d10` is the **name** table (8-byte `char*`) and `:14` puts the dispatcher cases at
`0x141c53648` with `0x153` entries; `ENGINE-TERRAIN-MESSAGE-MAP.md:6-7` says the same;
`READER-COMMAND-STREAM.md:312` says "**0x153 entries (opcodes 0..0x152)**". Two conflicts here: the
jump table address (name table vs `0x141c53648`) and the case count (310 vs 339). **UNRESOLVED.**

**F2. `0x14006ba80`: XOR obfuscation or checksum?**
`ENGINE-ARCHIVE.md:28` says the payload is "optionally XOR-obfuscated (`0x14006ba80`)", `:66` and
`:78` call it the "seeded-XOR obfuscation path"; `ENGINE-SEQUENCE-ARCHIVES.md:550` agrees
("`srand(0x71c71c71)` + 16-bit `rand()` XOR"). `READER-CONTAINER-AND-TINT.md:156` says the same
address is "verify checksum after decompress ... `0x14006ba80(buf,size)`" and `:351` repeats
"checksum when `flags&2`". **UNRESOLVED.**

**F3. The `.tmc` read chain has two different middle members.**
`ENGINE-EXE-KNOWLEDGE.md:121` and `READER-EXE-TOOLS.md:34` both give
`0x141ddcbe0 -> 0x141ddbe80 -> 0x141e238b0 -> 0x141ddecd0`. `READER-TMC-MESH.md:60-64` says the
read path does **not** pass through `0x141e238b0` and gives
`0x141ddcbe0 -> 0x141ddbe80 -> 0x141e14700 -> 0x141e280e0 -> 0x141ddecd0`, with `0x141e238b0` the
write-side iterator; `READER-TMC-DIRECTION.md:85-106` and `READER-INVENTORY.md:34` say the same.
The two stale rows call their chain "confirmed" / list it under "already exe-derived". **UNRESOLVED**
(the corrected chain is the one two other reader docs derive at instruction level, but the index does
not pick a winner).

**F4. RTTI kind split (classes vs structs) — RESOLVED 2026-11-08.**
The 30,000 descriptors are **28,122 `. ?AV` + 1,715 `. ?AU` + 163 other** prefixes.
The old 24,550 / 413 pair counts **vtable rows** (24,963 rows, 22,427 distinct types), not
descriptors; both totals are now labelled by population in `ENGINE-RTTI-VTABLES.md`.

**F5. Root classes and the depth distribution — RESOLVED 2026-11-08.**
The depth histogram is now computed over the **22,427 graph nodes** and sums to 22,427; depth 0 is
**667**, matching "classes with no base other than self". The earlier 2,660 counted the closure of
referenced parent types (including types without a base list), not the graph nodes.

**F6. Named-slot counts for the same two vtables — RESOLVED 2026-11-08.**
`vtable_names.py` counted log-name **aliases**, not slots: a shared function with several log names
added several hits. After the fix, `.?AVSQR` has **6** named slots (6/6 `rdgs::CEventRouter`) and
`.?AVVHU` has **4** (2/4). Across the table: 49 vtables with 2+ votes, 188 single-vote candidates.

**F7. The terrain bake MRT format: LDR or 16F?**
`TERRAIN-BAKE.md:202` labels `RTT_TERRAIN_BAKE` "(RGBA16F-ish, 4 targets)". `ENGINE-TERRAIN-SPLAT.md`
gives the four formats as `R8G8B8A8_UNORM` / `R8_UNORM` / `R8G8_UNORM` / `R8G8B8A8_UNORM`
(`:282-285`, repeated at `:658`) and quotes the shipped shader comment "because the baked texture
format is LDR, not HDR" (`:301`); SPLAT itself labels the format reading "high-confidence inference"
(`:307`). **UNRESOLVED.**

**F8. The shadow-map depth format.**
`ENGINE-SHADOWS.md:21` says "2048x2048 `D32` shadow map" (also `:587`, `:602`).
`ENGINE-SHADOW-PASS.md:112-126` derives two readings from the descriptor (`+0x34 = 2` =
`D24_UNORM_S8_UINT`, or a fallback to `D32_FLOAT_S8X24_UINT`), and `:126` says explicitly
"`ENGINE-SHADOWS.md` section 0 asserts "`D32`" without a proof line. **That assertion is not
supported by** ...". **UNRESOLVED.**

**F9. Shadow filter kernel: 16 taps or 6?**
`ENGINE-SHADOWS.md:28` says "a **16-tap Poisson disc**"; `:364` says "a 2x2 PCF per tap, plus up to 15
additional Poisson taps". `ENGINE-SHADOW-PASS.md:28` says "The default kernel is **6 taps, radius 1.5
texels** - *not* 16" (`defines.fxh:41-47`, `BRDF_SHADOW_SAMPLES 6`), and `:482` lists the change in
its correction table. **UNRESOLVED.**

**F10. Shadow light-space up vector test.**
`ENGINE-SHADOWS.md:261` (and `:593`) says `up = (1,0,0)` when `light.x == 0 && light.y == 0`.
`ENGINE-SHADOW-PASS.md:33`, `:279` and `:480` say the test is on `dir.x` and `dir.z` (`+0x18`,
`+0x20`) and that SHADOWS section 4.1 is wrong. **UNRESOLVED.**

**F11. Cliff albedo on terrain: live code or dead code?**
`ENGINE-TERRAIN-SURFACE.md:288` presents `albedo = lerp(albedo, cliffAlbedo.rgb, gritCoverage.y)`
inside section 3.9 without qualification, while the same document at `:735` says "the cliff layer
**normal only** - `psTerrain` passes `sampleCliff = false` ... so the shipped cliff-albedo block ...
is not compiled". `ENGINE-TERRAIN-PARITY-BAKE.md:18` and `:44` agree with `:735`. An implementer
reading only section 3.9 would add a dead layer. **UNRESOLVED** (internal to one document).

**F12. Baked-array slice count: UNKNOWN or 1068?**
`ENGINE-TERRAIN-SPLAT.md:506`, `:600` and `:660` list U1 ("slice count of the baked arrays") as
**UNKNOWN** and tell the viewer to "decide it, do not copy it". `ENGINE-TERRAIN-BAKE-ARRAYS.md:10`,
`:86` and `:105` answer it: `DepthOrArraySize` = **1068** with the shipped defaults (also
`TERRAIN-BAKE-PORT.md:104`). The SPLAT document predates the answer and does not point at it.
**UNRESOLVED.**
**F13. How many render contexts: 5 or 6?**
`ENGINE-ARCHITECTURE.md:112` and `ENGINE-RENDERER.md:118` both say "6 contexts at +0x28".
`ENGINE-PRIORITY.md:18` says "There are **5 contexts**, 4 of which run on worker jobs and one on the
main thread", and its table `:120-125` shows `ctx[1]` as "**unused** (no push, no job)". Six context
objects vs five executing contexts would reconcile the two, but neither document says which count it
means. **UNRESOLVED.**

**F14. Gamma: which `cbPerFrame` slot, and which formula.**
`ENGINE-POST-CONSTANTS.md:216-217` (from `constants.fxh:143-144`) puts `cInvGammaAdjusted` at
`+0x19c` and `cGammaAdjust` at `+0x1a0`, and `:254` gives
`cInvGammaAdjusted = 1 / ((device+0x34 - 1) + fVar41)`, `cGammaAdjust = cInvGammaAdjusted * fVar41`,
with `fVar41` a +/-1 sign. `ENGINE-SETTINGS-RE-RESULTS.md:18` writes "`cGammaAdjust` /
`cInvGammaAdjusted` = `1/g` at `cbPerFrame+0x19c`/`+0x1a0`" (names swapped relative to the layout,
formula simplified). `ENGINE-GRAPHICS-SETTINGS.md:267` labels the store to `+0x19c` `cGammaAdjust`
and `:272` states `cGammaAdjust = 2.2 / ((device+0x34 - 1) + 2.2)`, i.e. treats the +/-1 constant as
2.2. **UNRESOLVED** (one disassembly read of the constant in XMM9 settles it).

**F15. Does the Shadow quality tier change the map size or partition count?**
`ENGINE-SETTINGS-RE-RESULTS.md:50` is titled "Shadow - the tier changes neither partition count nor
map size", `:61` concludes the Shadow row "cannot be a partition-count or map-size selector", and
`:98` says "do not implement a per-tier partition count". `ENGINE-GRAPHICS-SETTINGS.md:246-247`
(added 2026-11-08) gives a tier helper that writes `+0x108`/`+0x10c` "map edge" as
2048, 2560, 3072, 4096, 5120 and `+0x120` "partition-like count" as 2, 2, 3, 3, 4 for the `+0x54`
(Shadow-shaped) tier. The two documents may be describing different objects (settings record vs
`CShadowManager`); neither says so, and neither cross-references the other. **UNRESOLVED.**

**F16. File-class counts differ between documents.**
`ENGINE-FILE-RULES.md:36-40` (scoped to `data/graphics/**`) gives `.cfg` 3,360, `.prp` 1,525, `.rdm`
10,104, `.bfg` 3,315, `.ifo` 4,366. `READER-INVENTORY.md:36-37` gives `.prp` 3,405 and `.cfg` 7,927
(whole index, with exe provenance); `ENGINE-PROP-SHADING.md:197` also uses "3,405 shipped `.prp`".
`READER-UNREAD-FORMATS.md:63` gives `.ifo` 10,206 and `:118` `.bfg` 7,885; `FORMAT-INVENTORY.md:9`
gives `.rdm` 23,790. The path scope explains the differences, but no document states the relationship,
so a reader comparing them sees five conflicting counts. **UNRESOLVED.**

**F17. The function population of the same binary is quoted as five numbers.**
`ENGINE-EXE-KNOWLEDGE.md:23` 279,568 `.pdata` entries and `:24` 213,148 Ghidra functions;
`ENGINE-TERRAIN-BAKE-ARRAYS.md:6` 213,155; `ENGINE-BOOT-ORDER.md:659-660` 213,148 vs 272,473 total /
272,338 with a body (the same table documents its own rise); `ENGINE-VEGETATION.md:7` 272,473;
`ENGINE-LOGGING.md:9` and `ENGINE-TERRAIN-SPLAT.md:35` 272,536. Different project copies and dates
explain some of it, but no document states one canonical population. **UNRESOLVED.**

**F18. "Named functions" means three different populations.**
`ENGINE-EXE-KNOWLEDGE.md:28` and `ENGINE-TREE.md:84` say 2,866 **symbols**; `ENGINE-TREE.md:3635`
says "named functions: 3560"; `ENGINE-LOGGING.md:10` says `named.c` has 5,121 **named functions**.
The label is used interchangeably for symbols, symbol->function pairs and corpus functions.
**UNRESOLVED.**

**F19. `.fxo` count: 605,409 or 56,832?**
`READER-FXO.md:9` says "`maindata` ships **605,409** `.fxo` files under `data/shaders/cache/`"; the
same document `:132` and `:143` gives 56,832 in `data1.rda` and explains in section 4 that later
archives carry 0-byte tombstones. `FORMAT-INVENTORY.md:11` lists 56,832 live. The opening sentence
counts records including tombstones without saying so. **Apparent, resolved inside READER-FXO section
4** - but the first paragraph reads as a contradiction.

**F20. Total shipped files: 441,373 or 442,067?**
`READER-INVENTORY.md:9` says "**441,373 files across 115 distinct extensions** (plus 6,439
extension-less files)"; `FORMAT-INVENTORY.md:5` and `ENGINE-FILE-RULES.md:19` say **442,067** live
records. The 694-record difference is not explained in either document (the 695 memory-resident
`.data` records are the likely cause). **UNRESOLVED.**

**F21. `0x141dd6890` called a "reader" while another document proves it is direction-polymorphic.**
`ENGINE-TREE.md:9` calls it "the reader address already established"; `ENGINE-EXE-KNOWLEDGE.md:123`
lists it under reader entry points; `READER-ISLAND-RULES.md:17` titles its section
"`CTerrainIsland::SerializeBinary 0x141dd6890`". `READER-NODE-TREE.md:43` classifies it
**DIRECTION-POLYMORPHIC** with the predicate branch, and `:52` says "`0x141dd6890` is **not** a pure
reader". **UNRESOLVED** (a naming defect, not a byte-level one).

**F22. One dispatcher, three names (navigation hazard).**
`0x141c46150` is called `ProcessRenderMessage` (`ENGINE-TERRAIN-SCENE-GRAPH.md:217`,
`ANNO1800-RENDER-MESSAGES.md:6`), `ProcessCommands` (`ENGINE-SEQUENCE-ISLANDS.md:78`) and
`ConfigCommandHandler` (`ENGINE-SEQUENCE-CONFIG.md:59`). All three describe the same dispatch, but a
search for one name does not find the others. Not a factual contradiction; recorded so the next
reader does not treat them as three functions.

### 6.2 Broken links and referenced files that do not exist

**F23. References.**
- **No broken file link** was found: every one of the ten `](...)` patterns that do not resolve is a C expression inside a code block (`](pass)`, `](pass->context)`, `](0xff)`, `](this)`, `](sink,&hwnd,...)`), not a Markdown link.
- All 73 distinct path-qualified `docs/...` references resolve except one:
  `ENGINE-TOOLONE-LIVE-STATE.md:272` uses `docs/READER-*.md`, a glob that matches nothing; the reader
  documents are in `docs/anno1800/readers/`.
- `READER-CTTPAGE.md:635` references `src\IslandEditor.Viewer\HeightPageTerrain.cs`; the same line
  says it does not exist and names `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs`. Self-flagged,
  not a live broken link.
- The two `.csproj` references that appeared unresolved in a first pass were regex artefacts (`.cs`
  matching the prefix of `.csproj`); both projects exist.
- A class of references cannot be checked from this repository: the evidence paths under `%TEMP%`
  (e.g. `%TEMP%\opencode\annore\...`, `%TEMP%\opencode\shaders-src\...`, `%TEMP%\opencode\passes\...`).
  Many documents derive their claims from those scratch dumps; they are not versioned, so a claim can
  only be re-checked by re-running the extraction.

### 6.3 Documents that cite an address without saying how it was established

**F24. Addresses with no provenance statement.**
- `READER-ISLAND-XPATHS.md:5` says only "Engine sites are from `Anno1800.exe` (image base
  `0x140000000`)" for **68** addresses. No tool, project, instruction or source document is named per
  row; the catalogue appears to be derived from `READER-RD3D-HEADER.md` but does not say so.
- `ENGINE-ARCHIVE.md:3` says "Everything here is read out of `Anno1800.exe` with addresses" for **25**
  addresses, with no tool, project or instruction. It presents itself as the reference the .NET reader
  is checked against.
- `ANNO1800-MATERIAL-BLOCK-RULES.md:33`, `:96` and `:117` cite `0x141de6f50` / `0x141de70be` (splat
  order) and `0x141c72aaa...0x141c72b3b` (size cross-check) with "order from the exe" but no method
  and no instruction.
- `ENGINE-TERRAIN-PARITY-BAKE.md:13` and `:21` cite `0x141de6f50` and `0x141e09d10` with no method;
  the only method statement is a pointer to `SHADER-SOURCE-MAP.md` section 0 for the shader sources,
  which does not cover the exe addresses.
- `ANNO1800-WATER-WEATHER-PLAN.md:20`, `:39-40` and `:52` contain addresses, but the document is
  explicit that they are citations/leads (from `ENGINE-PASS-INVENTORY.md` and `strings.tsv`), not
  measurements - acceptable, listed for completeness.

### 6.4 Structural and status defects

**F25. Duplicate section number.** `ENGINE-ATMOSPHERE-IMPL.md:527` is "## 7. Evidence index" and
`:567` is "## 7. Ghidra trace of the `cbScattering` fill"; both are numbered 7. (`ENGINE-PRIORITY.md`
0 and 0.1, and `ENGINE-TERRAIN-BAKE-ARRAYS.md` 1 and 1.5, are intentional sub-numbering, not
defects.)

**F26. A stated fact in one document is only an inference in another.**
`TERRAIN-BAKE.md:26` states "`0/1` is the double buffer" as fact. `ENGINE-TERRAIN-SPLAT.md:272-274`
says the code that flips between the two groups "was **not located**", so "the double-buffer reading
stays *inferred*". **UNRESOLVED.**

**F27. Apparent, not real: DX11 vs DX12 in `ENGINE-RUNTIME-CHAIN.md`.**
The table at `:19` records `CDevice3D11::Create ... DirectX11 device` with the note "**DX11 device**",
while `ENGINE-RENDERER.md:28` says "This install runs **DirectX 12**". `ENGINE-RUNTIME-CHAIN.md:126`
is titled "The DX12 run (19:17:50)" and `:128` says "The next run used a different device", so the two
are different runs of the same install. Recorded because a reader who stops at the first table will
conclude DX11.

**F28. Section "bytes" are virtual in one table and split into virtual/raw in the other (clarification).**
`ENGINE-TREE.md:19-20` lists one "bytes" column per section - `.rdata` 6,811,648 and `.sxdata` 3,358,720, both VA spans - while `ENGINE-PE-MAP.md:166-167` lists virtual size and raw size separately (`.rdata` 6,811,648 / 4,453,888; `.sxdata` 3,358,720 / 512) and `:187` explains that the loader zero-fills the difference. Both are correct for their own column; the TREE header does not say which one it is. Not marked UNRESOLVED.

**F29. Three settings claims are corrected by a newer document but still stand in the older ones.**
`ENGINE-GRAPHICS-OPTION-TABLES.md` section 7 ("Corrections to earlier documents", a file that was being edited during this audit) states: `FUN_1417e3270` is `SetTerrain`, not the `ViewDistance` getter shim (`ENGINE-GRAPHICS-SETTINGS.md:46-47` still says the latter); `CEngineSettings+0x40` is the first qword of the 0x40-byte preset block, not an AA sample-count table (`ENGINE-SETTINGS-GAPS-RE.md:40` still calls its content "INFERRED ascending sample counts"); and the per-preset quality values are read from `engine.ini`, not compiled into the executable (`ENGINE-SETTINGS-MENU-DATA.md:48-49` still says "compiled into the executable"). **UNRESOLVED** (three stale claims; the newer document is explicit).

### 6.5 What this audit did not do

No binary was opened, no game data was read, no build or test was run. Every "UNRESOLVED" above can be
settled only by re-reading the cited instruction, the shipped file, or by regenerating the cited TSV;
this document deliberately does not choose between the competing claims.
