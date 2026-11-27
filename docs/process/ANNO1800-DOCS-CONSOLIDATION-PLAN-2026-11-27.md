# Anno 1800 — documentation consolidation: inventory and proposed structure (2026-11-27)

Game: 1800        Topic: process
Status: **APPROVED and executed 2026-11-27** — 24 subsystem docs written, 297 sources archived with pointer stubs (see `docs/MOVED.md`), entry point `docs/anno1800/ANNO1800-00-INDEX.md`.
Last verified: 2026-11-27

## 1. What was inventoried

| set | files | size |
|---|---:|---:|
| `docs/anno1800/**/*.md` | 305 | — |
| `docs/audit/*.md` (Anno 1800 + 6 Anno 117 files) | 54 | — |
| **total** | **359** | **9.7 MB** |

Per file: path, bytes, lines, number of `0x14xxxxxxx` addresses cited, newest date in the text, title, `##`
headings, and any "superseded / replaced by / merged into" line. Raw table (TSV, one row per file):
`docs/process/ANNO1800-DOCS-INVENTORY-2026-11-27.tsv`. Appendix A below groups every file under the
target it would merge into.

Already consolidated by earlier passes (precedent, not redone):

- `water/ANNO1800-WATER.md` — 24 water docs merged 2026-11-24 (731 KB, 9,417 lines; old files are
  staged deletes in git, rows in `MOVED.md`).
- `engine/PERFORMANCE.md` — merged 2026-11-14 from `audit/ENGINE-PERFORMANCE-{2026-11-13,WHERE,DECOMPILED}.md`,
  but the three sources were never archived (they still sit in `docs/audit/`).

Main overlaps found (same subject, several docs, different dates):

| subject | docs | note |
|---|---:|---|
| containers / RDA / `file.db` / FileDB | 19 + catalogue §1–2, §8–9 | catalogue (2026-11-27, deepseek) is the newest and best-evidenced; `ENGINE-BOOT-ORDER` (79 KB) and `ENGINE-SEQUENCE-ARCHIVES` repeat most of it |
| island documents (`gamedata.data`, `rd3d.data`) | 27 | three generations: 2026-11-02 testings, 2026-11-07 readers, 2026-11-24/26 coverage + content gaps |
| terrain materials / bake / tint | 22 | `ENGINE-TERRAIN-SPLAT`, `-SURFACE`, `TERRAIN-BAKE`, `-PORT`, `RD3D-TERRAIN-BAKE` describe the same bake |
| renderer core (`rd3d`) | 26 | ~1 MB of 2026-11-02…07 agent dossiers in `reference/testings/` (marked "uncited" in their README) vs `ENGINE-RENDER-CONTRACT` 2026-11-14 |
| exe map / tooling | 26 | mostly generated tables; `ENGINE-TREE.md` is 247 KB generated |
| viewer literal audits | 21 | 7 HARDCODE-* (400 KB, 2026-11-06/07) superseded in practice by `TYPED-FALLBACKS-2026-11-24` |
| graphics settings | 12 | `SETTINGS-AUDIT-2026-11-12` + `TIER-COPY` newest |
| have/missing trackers | 9 | `RUNTIME-DELIVERY`, `RENDER-GAPS`, `ISLAND-CONTENT-GAPS`, `RENDERING-DELIVERY-STATUS`, … all compete with the gap ledger |

## 2. Proposed target structure

One numbered document per subsystem/format under `docs/anno1800/`, named `ANNO1800-NN-<TOPIC>.md`
(mirrors `docs/anno117/01-CONTAINER.md …`; the name carries the game). Each one has the same header
(`Game: 1800`, Status, Last verified, Supersedes), a **section map** (old doc § → new §, as the water doc
does), facts labelled **CONFIRMED / INFERRED / OPEN / NOT FOUND**, one evidence line per fact
(`address — instruction`, or shipped-data counts), a **Corrections** subsection for every contradiction
(older claim, newer claim, which evidence decided), and a **Ledger rows** line linking its rows in
`audit/ANNO1800-GAP-LEDGER.md`.

| # | document | covers | sources |
|---|---|---|---:|
| 01 | `ANNO1800-01-CONTAINERS-FILEDB.md` | `file.db`, RDA header/member table, nesting, archive order/override, FileDB dialect A/B + name tables, root `gamedata.data` opener, maindata map/census, loader map | 19 + live |
| 02 | `ANNO1800-02-PSEUDOXML.md` | tag walker, CDATA, escape table, `+0x91` direction, grammar over 24,643 files | catalogue §6.5/§10 (live) |
| 03 | `ANNO1800-03-CFG-OBJECT-CONFIG.md` | ConfigType table, per-type serializers, `.prp`, decals, `ShaderID` → effect | 4 + dispatch doc (live) |
| 04 | `ANNO1800-04-RDM-MESH-SKELETON.md` | `.rdm` mesh/skeleton, BONELINK, `LowPolyData`, animation | 5 |
| 05 | `ANNO1800-05-TEXTURES-DDS-PNG.md` | DDS reader `0x141db9090`, shipped formats, PNG sniffer, texture upload | 6 |
| 06 | `ANNO1800-06-SHADERS-FXO.md` | `.fxo` schema, cache key/hash3, families, define table, technique sets, PSO cache, shader source map | 17 |
| 07 | `ANNO1800-07-ISLAND-DOCUMENTS.md` | `gamedata.data` + `rd3d.data` sections, xpaths, code defaults, reference fields, implicit loads, coverage, placement gates | 27 |
| 08 | `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | boot order, session loader job, `CMessageQueue` command stream, 339 render opcodes, terrain message map, page streaming | 16 |
| 09 | `ANNO1800-09-TERRAIN-PAGES-MESH.md` | `.ctt` height pages, `.tmc` mesh/direction/GroundObjects, node tree, `cbTerrainNode`, skirts, LOD rule | 15 |
| 10 | `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | material id space, material sets, blocks, splat bake, surface shader, bake arrays, tint atlas, node textures | 22 |
| 11 | `ANNO1800-11-VEGETATION.md` | `cbPropGenerate`, scatter, generated-prop placement, grass | 7 + live |
| 12 | `ANNO1800-12-PROPS-RENDER.md` | prop pixel shading, prop delivery, placed-prop audit | 3 |
| 13 | `water/ANNO1800-WATER.md` (exists) | add a part **E** for the 17 water docs still outside it (engine/WATER-*, ENGINE-WATER(-IMPL), WATER-CONSTANTS-TRACE, WEATHER-PLAN, island/WATER-AUDIT, inland gate, reader audit, DELIVERY-WATER, WATER-STENCIL, DECOMP-WAVES, WAVES-RESULT) | 17 |
| 14 | `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | `cLgtAmbient/Diffuse`, scattering producers, eye adaptation, `cbPerFrame` fill and post tail, post constants, AA/SSAO/bloom, terrain SSAO | 14 |
| 15 | `ANNO1800-15-SHADOWS.md` | SDSM, shadow pass, CPU partitions | 4 |
| 16 | `ANNO1800-16-RENDERER-CORE.md` | device/frame/submit/job threads, pass inventory, render targets/formats, render contract, `rd3d` vtables | 26 |
| 17 | `ANNO1800-17-GRAPHICS-SETTINGS.md` | option tables, apply, defaults, bindings, menu, tier copy `+0x90`, `engine.ini` keys | 12 |
| 18 | `ANNO1800-18-CAMERA-WINDOW-INPUT.md` | camera, sequences, window, input actions, loading screen, WPF host | 6 |
| 19 | `engine/PERFORMANCE.md` (exists) | add memory/priority docs; archive its three already-merged sources | 7 |
| 20 | `ANNO1800-20-EXE-MAP-TOOLING.md` | PE map, RTTI/vtables, function inventory, corpus, constants, logging, Python bridge, live reads, Ghidra/BN/RenderDoc how-to. Generated tables (`ENGINE-TREE`, `ENGINE-FUNCTION-INVENTORY`, `*.tsv`) stay as files; the doc links them | 26 |
| 21 | `ANNO1800-21-PHX-UI.md` | PHX class table, header grammar | 3 |
| 22 | `ANNO1800-22-UNREAD-FORMATS-SOUND.md` | families the viewer does not decode, sound, `.a7t*` | 3 |
| 24 | `ANNO1800-24-PORT-1800-117.md` | port transform spec + validator design | 2 |
| 25 | `ANNO1800-25-VIEWER-LITERALS-AUDIT.md` | the current list of viewer literals/fallbacks (from `TYPED-FALLBACKS-2026-11-24`), older HARDCODE/INVENTED audits archived behind it | 21 |
| — | `audit/ANNO1800-GAP-LEDGER.md` | **the single have/missing tracker**; rows from `RUNTIME-DELIVERY`, `RENDER-GAPS`, `ISLAND-CONTENT-GAPS`, `RENDERING-DELIVERY-STATUS`, `ISLAND-DRESSING-AND-WATER-GAPS`, `EXE-DATA-CROSSREF` folded in as rows | 9 |

Kept unchanged (no merge): gameplay/modding singles (`CUSTOM-NPC`, `AI-PIPELINE-AND-LIMITS`,
`PARTICIPANT-ID-EXTENSION`, `ENUM-EXTEND`, `BEZIERPATH`, `decompiled/`) — one topic each, no overlap;
`preview/*` (6 docs about the third-party reference tool); dated gate/run reports and corrections
ledgers in `docs/audit/` (evidence, cited by `AGENTS.md`); CSV/TSV/JSON data.

Archived (findings extracted first, then moved to `docs/anno1800/archive/superseded-2026-11-27/` with a
one-line pointer stub at the old path, row in `MOVED.md`): 25 handoffs, briefs, prompts and
doc-refactor reports, plus every merged source.

Out of scope: 6 Anno 117 files in `docs/audit/` (`ANNO117-*`, `OCEAN117-GPU`) — proposed follow-up move
to `docs/anno117/audit/`.

## 3. Merge method and the "no lost fact" gate

- **Distil, not concatenate.** Each fact once, with its best evidence; the water doc's verbatim carry
  produced a 9,417-line file that repeats itself.
- **Mechanical coverage check per merged doc** (script, run before any source is archived): every
  `0x14xxxxxxx` address, every `file:line`, every number ≥ 3 digits and every backticked identifier in the
  sources must appear in the merged doc **or** in its "Not carried" list with a reason (duplicate of §x,
  superseded by §y, wrong — corrected in §z). Zero unexplained misses = done.
- Contradictions: the later or better-evidenced claim wins; the loser is kept in the Corrections
  subsection with both dates.
- **Live files** (`ENGINE-READERS-CATALOG.md`, `MAINDATA-CENSUS-2026-11-27.md` — deepseek;
  `ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md`, `GENERATED-PROP-PLACEMENT-2026-11-27.md`, the ledger —
  viewer session) are **not touched**. The new docs 01/02/03/11 link to them as the current primary for
  their sections; folding them in waits for the owners' go.
- Links: `tools/docs_refs.py` + grep over `src/`, `tools/`, `AGENTS.md`, `docs/` (187 code/tool files cite
  doc paths today); comment-only edits in `src/`.
- Order: one subsystem at a time, smallest first (21, 24, 15, 04, 05, 03 …), biggest (16, 20, 07)
  last. Nothing is committed.

## 4. Decisions needed

1. Approve the 24-document structure above (or change the split).
2. Distilled merge + coverage gate (recommended), or verbatim carry like the water doc?
3. Superseded sources: move to `archive/superseded-2026-11-27/` with pointer stubs (recommended), or
   delete like the water merge did?
4. Water: append the 17 outside docs as part E of the existing 731 KB doc (recommended), or split it?

## Appendix A — every file, grouped by target

`addr` = number of `0x14xxxxxxx` addresses in the file; date = newest date written in it.

### LIVE → `LIVE — leave in place, merge after owner done` — 4 file(s), 78 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md` | 2026-11-27 | 11 | 95 | Anno 1800: `.cfg` ConfigType dispatch and per-type serializers |
| `anno1800/readers/ENGINE-READERS-CATALOG.md` | 2026-11-27 | 51 | 377 | Engine readers and loaders — the catalogue (living document) |
| `anno1800/readers/MAINDATA-CENSUS-2026-11-27.md` | 2026-11-26 | 10 | 21 | maindata census — every shipped family, its bytes, and the engine's handling |
| `anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md` | 2026-11-27 | 4 | 12 | Anno 1800: generated-prop placement (the CPU step after `prop_generate.fx`) |

### L → `GAP-LEDGER (keep)` — 9 file(s), 158 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/audit/ANNO1800-GAP-LEDGER.md` | 2026-11-27 | 6 | 23 | Anno 1800 — what we have, what is missing (living ledger) |
| `anno1800/audit/ANNO1800-ISLAND-CONTENT-GAPS-2026-11-26.md` | 2026-11-26 | 20 | 64 | Anno 1800 — what the islands ship with, and what the loader drops (2026-11-26) |
| `anno1800/engine/INDEX.md` | 2026-11-08 | 63 | 64 | Anno 1800 engine knowledge base - index |
| `anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md` | 2026-11-13 | 5 | 0 | Rendering assets outside water — what is inventoried, and what is delivered |
| `audit/EXE-DATA-CROSSREF-2026-11-12.md` | 2026-11-13 | 6 | 16 | Exe ↔ game data cross-reference (water and graphics settings) |
| `audit/INDEX.md` | 2026-11-13 | 15 | 33 | Audit evidence index |
| `audit/ISLAND-DRESSING-AND-WATER-GAPS-2026-11-12.md` | 2026-11-13 | 8 | 3 | Island dressing and water: what is missing, with the shipped source of each item |
| `audit/RENDER-GAPS-2026-11-10.md` | 2026-11-14 | 14 | 2 | Every known rendering gap — measured inventory, 2026-11-10 |
| `audit/RUNTIME-DELIVERY.md` | 2026-11-12 | 16 | 1 | Runtime data-to-rendering audit — master index |

### 01 → `ANNO1800-01-CONTAINERS-FILEDB` — 19 file(s), 270 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/AGENT-ARCHIVE.md` | 2026-11-06 | 25 | 1 | Anno 1800 container readers/writers — engine reference |
| `anno1800/archive/testings/FILEDBREADER-SCHEMAS.md` | 2026-11-06 | 6 | 0 | FileDBReader schemas — the authoritative document layouts |
| `anno1800/ARCHIVE-PATH-CANDIDATES.md` | 2026-11-09 | 20 | 335 | Anno 1800 — archive OPEN / DESCRIPTOR-READ candidates (file-only scan) |
| `anno1800/audit/ARCHIVE-SCAN-2026-11-07.md` | 2026-11-07 | 11 | 0 | Archive scan — every file family, archive by archive (2026-11-07) |
| `anno1800/audit/MODLOADER-SIGNATURES-2026-11-07.md` | 2026-11-07 | 7 | 26 | Mod loader cross-check — native file reading (2026-11-07) |
| `anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md` | 2026-11-07 | 14 | 0 | `.a7t` / `.a7te` / `.a7tinfo` — what they are, and why they are not island gaps |
| `anno1800/audit/VERIFY-ARCHIVE-SCAN-2026-11-07.md` | 2026-11-07 | 11 | 0 | Verification — archive scan + prop data-path work (2026-11-07) |
| `anno1800/engine/ARCHIVE-ORDER.md` | 2026-11-07 | 5 | 0 | Archive order, patches and the "latest island" question |
| `anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md` | 2026-11-07 | 5 | 12 | Archive override — how `file.db` selects the copy of a path that ships in several `.rda` |
| `anno1800/engine/ENGINE-ARCHIVE.md` | 2026-11-03 | 3 | 25 | Containers, from the engine's own readers |
| `anno1800/engine/ENGINE-FILE-RULES.md` | 2026-11-02 | 5 | 0 | Engine file rules — the map, without extracting anything |
| `anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md` | 2026-11-08 | 36 | 255 | Anno 1800: virtual path → bytes, after `file.db` is parsed |
| `anno1800/readers/ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md` | 2026-11-24 | 6 | 110 | Anno 1800 — engine file-type to loader map (2026-11-24) |
| `anno1800/readers/ANNO1800-MAINDATA-MAP-2026-11-24.md` | 2026-11-25 | 46 | 187 | Anno 1800 — maindata, level by level: archives, file types, readers (2026-11-24) |
| `anno1800/readers/FORMAT-INVENTORY.md` | 2026-11-07 | 16 | 3 | File formats shipped in maindata |
| `anno1800/readers/READER-EXE-TOOLS.md` | 2026-11-07 | 4 | 53 | The engine's own readers and tools (Anno1800.exe) |
| `anno1800/readers/READER-FILEDB.md` | 2026-11-08 | 28 | 115 | READER-FILEDB — the island document reader (`.a7m` / `.a7minfo` / `file.db`) and the prop- |
| `anno1800/readers/READER-INVENTORY.md` | 2026-11-07 | 7 | 24 | Reader inventory — every format the game ships, and where our reader comes from |
| `anno1800/reference/testings/APPDATA-FINDINGS.md` | 2026-11-06 | 4 | 0 | %APPDATA% / %LOCALAPPDATA% sweep for Anno 1800 clues |

### 03 → `ANNO1800-03-CFG-OBJECT-CONFIG` — 4 file(s), 73 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-CFG-DECALS.md` | 2026-11-08 | 4 | 14 | Anno 1800: `.cfg` DECAL nodes (trace, 2026-11-08) |
| `anno1800/island/CFG-AUDIT.md` | 2026-11-07 | 19 | 3 | `.cfg` audit — every shipped object config, and what the viewer reads out of it |
| `anno1800/island/OBJECT-CONFIG.md` | 2026-11-07 | 9 | 0 | `.cfg` object configs — how a static placement's material and geometry are read |
| `audit/READER-PRP-2026-11-10.md` | 2026-11-10 | 40 | 9 | `.prp` / `.cfg` material reader — keys the shipped files carry and the reader ignores |

### 04 → `ANNO1800-04-RDM-MESH-SKELETON` — 5 file(s), 117 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/RD3D-ANIMATION.md` | 2026-11-03 | 29 | 108 | RD3D-ANIMATION — animation / skinning / cloth simulation in `Anno1800.exe` |
| `anno1800/island/PROP-MODELS.md` | 2026-11-07 | 32 | 14 | Prop models — how Anno 1800 loads and draws the props an island places |
| `anno1800/readers/READER-LOWPOLYDATA.md` | 2026-11-15 | 8 | 27 | `LowPolyData` — the shipped distance-cluster geometry |
| `anno1800/readers/READER-RDM.md` | 2026-11-08 | 13 | 39 | `.rdm` — the prop mesh container |
| `audit/READER-RDM-2026-11-10.md` | 2026-11-10 | 32 | 44 | `.rdm` reader audit — partial reads, 2026-11-10 |

### 05 → `ANNO1800-05-TEXTURES-DDS-PNG` — 6 file(s), 150 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/audit/DDS-INVENTORY.md` | 2026-11-07 | 5 | 0 | DDS formats actually shipped |
| `anno1800/readers/DDS-READER.md` |  | 23 | 0 | DDS reader: every texture the game ships, classified |
| `anno1800/readers/READER-DDS.md` | 2026-11-08 | 33 | 185 | DDS / texture reader — what the engine does |
| `anno1800/reference/testings/AGENT-CODEC.md` | 2026-11-07 | 18 | 100 | Anno 1800 — RD3D texture pipeline (DDS → GPU) and block-codec audit |
| `anno1800/reference/testings/RD3D-TEXTURES.md` | 2026-11-03 | 34 | 291 | RD3D-TEXTURES — Anno 1800 texture / GPU-resource pipeline |
| `audit/READER-DDS-2026-11-10.md` | 2026-11-10 | 34 | 5 | DDS / texture reader — partial-read audit (2026-11-10) |

### 06 → `ANNO1800-06-SHADERS-FXO` — 17 file(s), 388 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/FXO-RENDER-TARGETS.md` | 2026-11-03 | 4 | 4 | Where `.fxo` declares render targets (and where it does not declare formats) |
| `anno1800/engine/ENGINE-SHADER-CACHE-HASH3.md` | 2026-11-08 | 22 | 185 | ENGINE-SHADER-CACHE-HASH3 — the third field of the `.fxo` cache name |
| `anno1800/engine/ENGINE-SHADER-CACHE-KEY.md` | 2026-11-08 | 7 | 13 | The `.fxo` cache filename — proven from the shipped set |
| `anno1800/engine/ENGINE-SHADER-FAMILIES.md` | 2026-11-08 | 29 | 0 | The 18 bytecode-less `.fxo` families — classified against the shipped shader sources |
| `anno1800/engine/ENGINE-SHADER-RUNTIME-CACHE.md` | 2026-11-08 | 2 | 0 | The runtime shader cache (`Documents\Anno 1800\shaders\precompiled`) |
| `anno1800/engine/ENGINE-TECHNIQUE-SETS.md` | 2026-11-07 | 7 | 22 | Technique sets and passes — the engine's pass contract, and how the viewer adopts it |
| `anno1800/engine/SHADER-DEFINE-TABLE.md` | 2026-11-07 | 19 | 94 | Where the engine keeps the per-effect `#define` table |
| `anno1800/engine/SHADER-SOURCE-MAP.md` | 2026-11-07 | 51 | 1 | Shader source map — every viewer shader function ↔ the shipped HLSL |
| `anno1800/engine/TERRAIN-DEFINES-RE.md` | 2026-11-05 | 23 | 345 | Terrain effect defines — binary evidence |
| `anno1800/readers/READER-FXO.md` | 2026-11-07 | 7 | 2 | READER-FXO — the game's compiled shaders (`data/shaders/cache/*.fxo`) |
| `anno1800/reference/testings/AGENT-MATSHADER.md` | 2026-11-07 | 20 | 23 | Terrain material sampling — `MaterialIDs2` / `MaterialAlphas2` → per-pixel colour |
| `anno1800/reference/testings/AUDIT-SHADERS.md` | 2026-11-02 | 20 | 0 | Compiled shader audit — every `.fxo` under `data/shaders/cache` |
| `anno1800/reference/testings/RD3D-FXO-SCHEMA.md` | 2026-11-07 | 35 | 283 | RD3D `.fxo` effect-document schema — `Anno1800.exe` |
| `anno1800/reference/testings/RD3D-PSO-CACHE.md` | 2026-11-07 | 24 | 16 | `pso_cache.xml` — rd3d PSO cache: writer, reader, payload layout |
| `anno1800/reference/testings/RD3D-SHADERMANAGER.md` | 2026-11-02 | 44 | 279 | `rd3d::CShaderManager12` — manager object, vtable, and the DX12 shader-load path |
| `anno1800/reference/testings/RD3D-SHADERS.md` | 2026-11-02 | 59 | 238 | rd3d shader / effect-file / post-processing layer — Ghidra dossier |
| `anno1800/tools/SHADER-DECODE.md` | 2026-11-02 | 5 | 0 | Decoding the compiled shaders |

### 07 → `ANNO1800-07-ISLAND-DOCUMENTS` — 27 file(s), 596 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/DECODED-ISLANDS-STUDY.md` | 2026-11-07 | 15 | 3 | Decoded native islands — complete study |
| `anno1800/archive/testings/AUDIT-ISLANDS.md` |  | 12 | 0 | Anno 1800 sequence reader — every island, page-set audit |
| `anno1800/archive/testings/ISLANDS-CORPUS.md` | 2026-11-02 | 11 | 0 | Island corpus |
| `anno1800/archive/testings/LINKAGE.md` | 2026-11-02 | 18 | 0 | Island linkage |
| `anno1800/archive/testings/MANAGERS-ALL.md` | 2026-11-02 | 3 | 0 | Manager census |
| `anno1800/archive/testings/NAMES.md` | 2026-11-02 | 21 | 0 | Document name catalog |
| `anno1800/archive/testings/SESSIONS.md` | 2026-11-02 | 16 | 0 | Session templates |
| `anno1800/audit/ANNO1800-PLACEMENT-GATES-2026-11-26.md` | 2026-11-26 | 6 | 22 | Anno 1800 — placed particles, placement gates and object state (2026-11-26) |
| `anno1800/audit/ISLAND-REFS-2026-11-07.md` | 2026-11-07 | 29 | 0 | Island shared-asset reference audit |
| `anno1800/engine/ENGINE-PYTHON-NAMES.md` | 2026-11-08 | 23 | 145 | ENGINE — the two Python names the bridge table does not have |
| `anno1800/engine/ENGINE-VTABLE-NAMES.md` | 2026-11-08 | 5 | 51 | Naming the obfuscated RTTI classes |
| `anno1800/island/CONTENT-LAYERS.md` | 2026-11-06 | 7 | 0 | What ships where |
| `anno1800/island/ISLAND-DATA-AUDIT.md` | 2026-11-07 | 128 | 0 | Island data audit — every element and attribute in `rd3d.data` and island `gamedata.data` |
| `anno1800/island/ISLAND-OVERWRITES.md` | 2026-11-06 | 5 | 0 | Files that overwrite island values |
| `anno1800/island/SESSION-AUDIT-maps.md` | 2026-11-07 | 95 | 0 | Session map audit — every element tag in the decoded session files |
| `anno1800/island/SESSION-STUDY-colony01_l_01.md` | 2026-11-07 | 10 | 0 | What is inside `colony01_l_01` — the three session files, element by element |
| `anno1800/RE-NAMES.md` | 2026-11-09 | 3 | 27 | Anno 1800 — names applied in `Anno1800.exe.bndb` |
| `anno1800/readers/ANNO1800-ISLAND-DATA-COVERAGE-2026-11-24.md` | 2026-11-24 | 12 | 2 | Anno 1800 — island bundle data coverage (files and fields), 2026-11-24 |
| `anno1800/readers/ENGINE-IMPLICIT-LOADS-2026-11-24.md` | 2026-11-24 | 5 | 20 | Implicit island loads — the exe's naming conventions (2026-11-24) |
| `anno1800/readers/ENGINE-REFERENCE-FIELDS-2026-11-24.md` | 2026-11-24 | 8 | 32 | Which fields are file references — engine evidence (2026-11-24) |
| `anno1800/readers/READER-CODE-DEFAULTS.md` | 2026-11-08 | 30 | 332 | Anno 1800 island reader — code defaults and required fields |
| `anno1800/readers/READER-GAMEDATA.md` | 2026-11-07 | 36 | 386 | The engine's island `gamedata.data` reader |
| `anno1800/readers/READER-ISLAND-RULES.md` | 2026-11-07 | 7 | 94 | Anno 1800 island reader rules — from `Anno1800.exe` |
| `anno1800/readers/READER-ISLAND-XPATHS.md` | 2026-11-07 | 7 | 68 | Island reader — full XPath catalogue |
| `anno1800/readers/READER-RD3D-HEADER.md` | 2026-11-07 | 32 | 292 | The engine's `rd3d.data` island header reader |
| `audit/READER-BUNDLE-2026-11-10.md` | 2026-11-10 | 29 | 7 | Island bundle readers — partial-read audit |
| `audit/READER-REACH-2026-11-11.md` | 2026-11-11 | 10 | 1 | Do the readers reach their data in the shipped files? |

### 08 → `ANNO1800-08-LOAD-SEQUENCE-STREAMING` — 16 file(s), 344 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-RENDER-MESSAGES.md` | 2026-11-08 | 29 | 356 | Anno 1800 render messages — the full opcode set (339 opcodes, 2026-11-07) |
| `anno1800/engine/ENGINE-BOOT-ORDER.md` | 2026-11-08 | 77 | 373 | Anno 1800 engine boot order, `maindata\file.db`, and archive priority |
| `anno1800/engine/ENGINE-RUNTIME-CHAIN.md` | 2026-11-06 | 9 | 0 | The engine's runtime chain |
| `anno1800/engine/ENGINE-SEQUENCE-CONFIG.md` | 2026-11-08 | 14 | 210 | Engine sequence: the remaining config files after boot |
| `anno1800/engine/ENGINE-SEQUENCE-ISLANDS.md` | 2026-11-07 | 23 | 185 | Engine sequence: how Anno 1800 loads a session and its islands |
| `anno1800/engine/ENGINE-SESSION-LOADER-JOB.md` | 2026-11-08 | 12 | 113 | The session-loader job — what drives `FUN_1411762d0` |
| `anno1800/engine/ENGINE-STREAMING.md` | 2026-11-07 | 34 | 123 | Engine streaming: island pages, the `.rdm` reader, and the prop draw path |
| `anno1800/engine/ENGINE-TERRAIN-MESSAGE-MAP.md` | 2026-11-08 | 24 | 198 | Anno 1800 — terrain / session message map (the engine's island reader interface) |
| `anno1800/island/ISLAND-PIPELINE-MASTER.md` | 2026-11-07 | 12 | 74 | Island pipeline — master reference |
| `anno1800/island/ISLAND-READER-CHAIN.md` | 2026-11-07 | 10 | 22 | The engine's island reader chain |
| `anno1800/island/STREAMING.md` | 2026-11-07 | 7 | 6 | Streaming contract |
| `anno1800/process/SEQUENCE-FIRST.md` | 2026-11-07 | 7 | 1 | Sequence-first architecture |
| `anno1800/readers/READER-COMMAND-STREAM.md` | 2026-11-08 | 32 | 161 | READER-COMMAND-STREAM — the per-thread command queue, its class, and its drain |
| `anno1800/reference/testings/FILEIO-TRACE.md` | 2026-11-03 | 23 | 0 | FILEIO-TRACE — the engine's actual file access order |
| `anno1800/scene/SCENE-CAPTURE-2026-11-12.md` | 2026-11-12 | 8 | 0 | Scene capture — the island as a graph, not a table |
| `audit/TERRAIN-STREAM-2026-11-15.md` | 2026-11-15 | 16 | 1 | Terrain per-page load and height-field residency — 2026-11-15 |

### 09 → `ANNO1800-09-TERRAIN-PAGES-MESH` — 15 file(s), 308 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/AGENT-LOD.md` | 2026-11-06 | 14 | 153 | AGENT-LOD — how `LODDistances` is stored and consumed in Anno1800.exe |
| `anno1800/archive/testings/AGENT-LODFN.md` | 2026-11-06 | 12 | 125 | AGENT-LODFN — the exact distance→LOD rule in Anno1800.exe |
| `anno1800/archive/testings/AGENT-SKIRT.md` | 2026-11-07 | 21 | 84 | AGENT-SKIRT — Anno 1800 terrain skirt (LOD crack) geometry |
| `anno1800/island/GROUND-OBJECTS.md` | 2026-11-07 | 7 | 0 | GroundObjects — the `.tmc` page's vegetation/decoration instances |
| `anno1800/island/HEIGHT-PAGE.md` | 2026-11-06 | 7 | 12 | Height data — what the engine actually does |
| `anno1800/island/ISLAND-PAGES.md` | 2026-11-07 | 12 | 0 | Island pages: `.ctt` height pages and `.tmc` mesh pages |
| `anno1800/island/TERRAIN-VERTEX-TRANSFORM.md` | 2026-11-05 | 6 | 1 | Terrain vertex transform: `.tmc` uint16 → world space |
| `anno1800/readers/READER-CBTERRAINNODE.md` | 2026-11-07 | 18 | 12 | `cbTerrainNode` (b1, register space 3) — who fills it |
| `anno1800/readers/READER-CTTPAGE.md` | 2026-11-07 | 36 | 154 | READER-CTTPAGE — the island page object and the `.ctt` height-page decoder |
| `anno1800/readers/READER-NODE-TREE.md` | 2026-11-07 | 34 | 150 | The terrain node tree — `0x141de0c00`, `0x141de37e0`, `0x141dde390`, and the uint16 → worl |
| `anno1800/readers/READER-TMC-DIRECTION.md` | 2026-11-08 | 23 | 168 | `.tmc` direction gating, the `doc+0x40` setter, and the `GroundObjects` record |
| `anno1800/readers/READER-TMC-MESH.md` | 2026-11-08 | 47 | 200 | `.tmc` — the terrain mesh chunk reader, recovered |
| `anno1800/readers/READER-TMC.md` | 2026-11-07 | 21 | 71 | `.tmc` — the terrain chunk-mesh page reader |
| `anno1800/reference/testings/HEIGHT-PAGE-PROOF.md` | 2026-11-07 | 7 | 8 | Height page proof — raw measurements |
| `audit/READER-CTT-2026-11-10.md` | 2026-11-10 | 37 | 50 | `.ctt` / `.tmc` page readers — partial-read audit |

### 10 → `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT` — 22 file(s), 494 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md` | 2026-11-07 | 4 | 11 | Current terrain material ID evidence |
| `anno1800/archive/testings/RD3D-TERRAIN-BAKE.md` | 2026-11-03 | 42 | 164 | RD3D terrain **bake** pipeline — `Anno1800.exe` |
| `anno1800/audit/AUDIT-MATERIALS.md` | 2026-11-07 | 35 | 2 | Anno 1800 — terrain material-set selection audit |
| `anno1800/engine/ANNO1800-GPU-MIPS-DESIGN.md` | 2026-11-07 | 2 | 0 | Anno 1800 viewer — GPU mip generation for the terrain material arrays (design, 2026-11-07) |
| `anno1800/engine/ANNO1800-MATERIAL-BLOCK-RULES.md` | 2026-11-07 | 9 | 10 | Anno 1800 — terrain material blocks: format, coverage and compositing (2026-11-07) |
| `anno1800/engine/ANNO1800-SHIPPED-TERRAIN-EFFECT.md` | 2026-11-09 | 12 | 10 | Anno 1800 — running the shipped terrain effects (terrain / terrain_arctic / terrain_africa |
| `anno1800/engine/ENGINE-TERRAIN-BAKE-ARRAYS.md` | 2026-11-07 | 21 | 108 | The baked terrain texture arrays — creation, slice pool, and the group descriptors |
| `anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md` | 2026-11-11 | 5 | 3 | Engine terrain parity — bake side |
| `anno1800/engine/ENGINE-TERRAIN-PARITY-RUNTIME.md` | 2026-11-07 | 23 | 24 | Engine terrain parity — runtime-side patch recipes |
| `anno1800/engine/ENGINE-TERRAIN-SCENE-GRAPH.md` | 2026-11-07 | 13 | 143 | Terrain scene groups, LOD and the render-message dispatch (2026-11-07) |
| `anno1800/engine/ENGINE-TERRAIN-SPLAT.md` | 2026-11-07 | 38 | 13 | Engine terrain splat bake — `psBakeSplat`, the 4-target bake, and what the surface shader  |
| `anno1800/engine/ENGINE-TERRAIN-SURFACE.md` | 2026-11-07 | 38 | 14 | The terrain surface shader — per-pixel formula, layers, triplanar, normals |
| `anno1800/engine/MATERIAL-SET-CROSS-REFERENCE.md` | 2026-11-11 | 21 | 2 | Material-set cross-reference — shipped data vs viewer code |
| `anno1800/engine/TERRAIN-BAKE-PORT.md` | 2026-11-07 | 14 | 36 | Terrain bake port — design (2026-11-07) |
| `anno1800/engine/TERRAIN-BAKE.md` | 2026-11-07 | 14 | 0 | Island bake — the real pass sequence |
| `anno1800/island/MATERIAL-ID-SPACE.md` | 2026-11-07 | 22 | 40 | Terrain material id space — what `Terrain/MaterialIDs2` actually stores |
| `anno1800/island/TINT-COMPOSITION.md` | 2026-11-14 | 24 | 11 | The island tint atlas: what it actually is and how the engine composes it |
| `anno1800/readers/READER-CONTAINER-AND-TINT.md` | 2026-11-07 | 37 | 286 | RDA `.a7m` container reader and the tint `.dds` page path |
| `anno1800/reference/testings/RD3D-TERRAIN.md` | 2026-11-07 | 44 | 229 | RD3D terrain renderer — `Anno1800.exe` (Anno 7 / "AnnoEngine") |
| `anno1800/reference/testings/TERRAIN-MATERIAL-SET.md` | 2026-11-06 | 5 | 2 | Terrain material set (`terra_01.xml`) — the bake input table |
| `audit/DELIVERY-TERRAIN-2026-11-10.md` | 2026-11-11 | 52 | 26 | TERRAIN — runtime delivery audit (game file → reader → decoded → GPU → descriptor → shader |
| `audit/ENGINE-NODE-TEXTURES-2026-11-11.md` | 2026-11-11 | 12 | 0 | Engine node textures vs the viewer — what is generated, what is shipped |

### 11 → `ANNO1800-11-VEGETATION` — 7 file(s), 161 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ENGINE-VEGETATION-CROSSGAME.md` | 2026-11-10 | 10 | 0 | Vegetation — Anno 1800 vs Anno 117, compared from both games' own shaders |
| `anno1800/engine/ENGINE-VEGETATION.md` | 2026-11-07 | 22 | 72 | ENGINE-VEGETATION — how the engine places and fades vegetation |
| `anno1800/island/ENGINE-VEGETATION-IMPL.md` | 2026-11-13 | 52 | 48 | ENGINE-VEGETATION-IMPL — implementing the two prop omissions |
| `anno1800/scene/CBPROPGENERATE-RECOVERY-2026-11-12.md` | 2026-11-12 | 26 | 56 | `cbPropGenerate`: the CPU side of the vegetation scatter, recovered |
| `anno1800/scene/VEGETATION-SCATTER-2026-11-12.md` | 2026-11-12 | 21 | 62 | Vegetation scatter and the per-instance prop colour |
| `audit/DELIVERY-GRASS-2026-11-14.md` | 2026-11-14 | 9 | 1 | Grass props on the shipped `prop_grass` effect |
| `audit/DELIVERY-VEGETATION-2026-11-12.md` | 2026-11-13 | 17 | 0 | Vegetation shading — root cause, fix, and inventory (Anno 1800, 2026-11-12) |

### 12 → `ANNO1800-12-PROPS-RENDER` — 3 file(s), 119 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/AUDIT-PROPS.md` |  | 32 | 0 | Island props audit — every prop the shipped islands place |
| `anno1800/engine/ENGINE-PROP-SHADING.md` | 2026-11-07 | 59 | 9 | Engine prop shading — the exact pixel-shader formulas and the viewer change |
| `audit/DELIVERY-PROPS-2026-11-10.md` | 2026-11-10 | 26 | 15 | Props / vegetation / animation — runtime delivery audit, 2026-11-10 |

### 13 → `water/ANNO1800-WATER (exists)` — 17 file(s), 1223 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md` | 2026-11-24 | 7 | 21 | Anno 1800: where the ocean shader constants come from (trace, 2026-11-08) |
| `anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md` | 2026-11-08 | 33 | 227 | Anno 1800 — water, rivers, waterfalls and weather — what the game ships, and the port plan |
| `anno1800/engine/ENGINE-WATER-IMPL.md` | 2026-11-07 | 44 | 10 | The engine's water pass — implementation checklist |
| `anno1800/engine/ENGINE-WATER.md` | 2026-11-14 | 60 | 13 | The engine's water pass — pass chain, targets, constants, and the viewer change |
| `anno1800/engine/WATER-AMBIENT-CENSUS-2026-11-24.md` | 2026-11-24 | 4 | 0 | Water in the ambient documents — census of all 116 shipped files |
| `anno1800/engine/WATER-ASSET-MAP-2026-11-24.md` | 2026-11-24 | 10 | 56 | All water in `maindata` — the assets and the engine readers that consume them |
| `anno1800/engine/WATER-COMPLETENESS.md` | 2026-11-10 | 7 | 0 | Water — what the engine uses, what we use, what is missing |
| `anno1800/engine/WATER-CROSS-REFERENCE.md` | 2026-11-11 | 49 | 68 | Water rendering — cross-reference: viewer vs shipped Anno 1800 shaders/data vs `Anno1800.e |
| `anno1800/engine/WATER-FFT-PORT.md` | 2026-11-12 | 12 | 13 | Water FFT — port contract, taken from the shipped shaders |
| `anno1800/engine/WATER-FFT-RESOURCES.md` | 2026-11-12 | 40 | 35 | Water FFT — the resource map a dispatch needs |
| `anno1800/island/WATER-AUDIT.md` | 2026-11-07 | 74 | 0 | Island water audit — ambient sea, rivers, lakes and waterfalls |
| `anno1800/water/ANNO1800-INLAND-GATE-2026-11-25.md` | 2026-11-26 | 8 | 0 | Anno 1800 — inland water render gate, shipped river/lake pass as default (2026-11-25) |
| `anno1800/water/ANNO1800-WATER.md` | 2026-11-26 | 714 | 1190 | Anno 1800 — water: data, maths, engine and captures, all regions |
| `audit/DECOMP-WAVES-2026-11-23.md` | 2026-11-24 | 98 | 54 | Wave pipeline — decompilation target ledger |
| `audit/DELIVERY-WATER-2026-11-10.md` | 2026-11-13 | 35 | 28 | Water — the runtime delivery chain, 2026-11-10 |
| `audit/WATER-STENCIL-2026-11-14.md` | 2026-11-14 | 14 | 0 | Water stencil: the depth copy, the two state blocks and the decal test |
| `audit/WAVES-RESULT-2026-11-24.md` | 2026-11-24 | 4 | 0 | Wave pipeline — result summary (Anno 1800, 2026-11-24) |

### 14 → `ANNO1800-14-LIGHTING-ATMOSPHERE-POST` — 14 file(s), 388 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-CBPERFRAME-FILL.md` | 2026-11-08 | 17 | 60 | Anno 1800 — `cbPerFrame` fill (`0x141e678a0`) mapped onto the shipped layout |
| `anno1800/engine/DECODE-CBPERFRAME-POST.md` | 2026-11-11 | 24 | 149 | Anno 1800 — decoding the post-effect tail of `cbPerFrame` (`0x141e678a0`) |
| `anno1800/engine/ENGINE-AA-SSAO-BLOOM.md` | 2026-11-09 | 48 | 128 | ENGINE-AA-SSAO-BLOOM |
| `anno1800/engine/ENGINE-ANTIALIASING.md` | 2026-11-07 | 7 | 39 | Anti-aliasing in the engine — what the settings actually do (2026-11-07) |
| `anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md` | 2026-11-07 | 39 | 94 | Engine atmosphere — implementation contract (scattering, graphs, clear colour, pass order) |
| `anno1800/engine/ENGINE-ATMOSPHERE.md` | 2026-11-07 | 40 | 51 | Engine atmosphere / scattering and colour grading (LUT) |
| `anno1800/engine/ENGINE-EYE-ADAPTATION.md` | 2026-11-06 | 31 | 80 | Engine eye adaptation (auto-exposure) — rd3d |
| `anno1800/engine/ENGINE-LIGHTING.md` | 2026-11-07 | 23 | 42 | Engine lighting — how `cLgtAmbient` and `cLgtDiffuse` are produced |
| `anno1800/engine/ENGINE-POST-CONSTANTS.md` | 2026-11-07 | 27 | 115 | ENGINE-POST-CONSTANTS |
| `anno1800/engine/SCATTERING-PRODUCERS.md` |  | 25 | 193 | cbScattering producers — instruction-level trace |
| `anno1800/engine/SCATTERING-VIEWER-STATUS.md` | 2026-11-14 | 6 | 11 | cbScattering in the viewer: the four producers, and the frame they produce |
| `anno1800/engine/TERRAIN-SSAO-SPEC.md` | 2026-11-11 | 39 | 32 | Terrain ambient occlusion: what the engine ships, and how to add it to the viewer |
| `anno1800/reference/testings/AGENT-LIGHT.md` | 2026-11-06 | 14 | 44 | Anno 1800 — terrain lighting, recovered from the binary and the shipped shader |
| `audit/DELIVERY-LIGHTING-2026-11-10.md` | 2026-11-12 | 42 | 52 | Runtime delivery chain — lighting, shadows, reflections, post-processing |

### 15 → `ANNO1800-15-SHADOWS` — 4 file(s), 124 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ENGINE-SHADOW-CPU-PARTITIONS.md` | 2026-11-11 | 9 | 1 | ENGINE-SHADOW-CPU-PARTITIONS — the default-path shadow partition builder, decoded |
| `anno1800/engine/ENGINE-SHADOW-PASS.md` | 2026-11-07 | 29 | 9 | ENGINE-SHADOW-PASS — implementation detail for a DX12 shadow pass |
| `anno1800/engine/ENGINE-SHADOWS.md` | 2026-11-07 | 38 | 30 | ENGINE-SHADOWS — the SDSM shadow implementation |
| `anno1800/reference/testings/RD3D-SHADOW-WATER.md` | 2026-11-03 | 46 | 66 | RD3D shadow (SDSM) + water renderers — `Anno1800.exe` |

### 16 → `ANNO1800-16-RENDERER-CORE` — 26 file(s), 860 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/AGENT-ENDFRAME.md` | 2026-11-06 | 13 | 43 | Anno 1800 RD3D — EndFrame chain, 0x141c56340, and the real GPU submit path |
| `anno1800/archive/testings/AGENT-JOB.md` | 2026-11-06 | 17 | 161 | Anno 1800 / RD3D — what the job worker threads actually run |
| `anno1800/archive/testings/AGENT-PASS0.md` | 2026-11-06 | 18 | 143 | AGENT PASS0 — pass object 0, engine+0x300 bit 0, +0x360 membership, dead pass ids, pass 16 |
| `anno1800/archive/testings/AGENT-SUBMIT.md` | 2026-11-06 | 13 | 66 | Anno 1800 RD3D — real GPU submission path (D3D12) |
| `anno1800/archive/testings/CRENDERENGINE.md` | 2026-11-02 | 23 | 358 | `rd3d::CRenderEngine` - complete dossier |
| `anno1800/archive/testings/RD3D-CLASSES.md` | 2026-11-02 | 15 | 44 | rd3d renderer classes - Ghidra analysis |
| `anno1800/archive/testings/RD3D-CONFIG-KEYS.md` | 2026-11-03 | 33 | 144 | `engine.ini` → code: every render key, its reader and the field it fills |
| `anno1800/archive/testings/RENDER-FEATURE-INVENTORY.md` | 2026-11-07 | 37 | 82 | Render feature inventory — Anno 1800 (`rd3d`) |
| `anno1800/engine/ANNO1800-RENDER-FORMAT-IDS.md` | 2026-11-09 | 4 | 92 | Anno 1800 — engine render-format ids (`RF_*`) |
| `anno1800/engine/ENGINE-ARCHITECTURE.md` | 2026-11-07 | 7 | 11 | Engine architecture — symbol tree and render loop |
| `anno1800/engine/ENGINE-PASS-INVENTORY.md` | 2026-11-08 | 34 | 263 | ENGINE-PASS-INVENTORY |
| `anno1800/engine/ENGINE-PIPELINE-INVENTORY.md` | 2026-11-07 | 15 | 4 | Engine pipeline inventory — what the game has, what we have |
| `anno1800/engine/ENGINE-RENDER-CONTRACT.md` | 2026-11-14 | 75 | 452 | ENGINE-RENDER-CONTRACT — Anno 1800: the five contracts a renderer must copy |
| `anno1800/engine/ENGINE-RENDERER.md` | 2026-11-07 | 16 | 40 | Anno 1800 renderer - what the game actually uses |
| `anno1800/engine/ENGINE-WPF-D3DIMAGE.md` | 2026-11-07 | 3 | 0 | WPF hosting: D3D12 through `D3DImage` (`--wpf`) |
| `anno1800/process/D3D12-RULES.md` | 2026-11-07 | 11 | 0 | D3D12 rules the viewer must obey — digest of the official programming guide |
| `anno1800/reference/testings/RD3D-DEVICE12.md` | 2026-11-02 | 49 | 223 | rd3d device layer — Direct3D 12 / Direct3D 11 / DXGI |
| `anno1800/reference/testings/RD3D-PASSBIND.md` | 2026-11-03 | 38 | 90 | RD3D pass state binder — `Anno1800.exe` |
| `anno1800/reference/testings/RD3D-RENDER-MAP.md` | 2026-11-02 | 143 | 243 | RD3D render map — `CRenderEngine`, render passes, renderers, managers |
| `anno1800/reference/testings/RD3D-RENDERERS.md` | 2026-11-13 | 86 | 283 | RD3D renderers — concrete method bodies (Anno 1800) |
| `anno1800/reference/testings/RD3D-RTT-DEFINITIONS.md` | 2026-11-03 | 17 | 76 | Where the predefined `RTT_*` render targets get their formats |
| `anno1800/reference/testings/RD3D-SESSION.md` | 2026-11-02 | 57 | 356 | `rd3d` — sessions, window, present, frame graph |
| `anno1800/reference/testings/RD3D-TARGETS.md` | 2026-11-02 | 36 | 107 | `rd3d` render-target manager — complete dossier |
| `anno1800/reference/testings/RD3D-VTABLES.md` | 2026-11-13 | 61 | 1114 | RD3D vtables — authoritative list (CRenderEngine, CEngineSettings, renderers, managers) |
| `anno1800/reference/testings/RENDER-IMPROVEMENTS.md` | 2026-11-07 | 21 | 24 | Renderer improvements from the binary (round 1) |
| `anno1800/rendering/RENDERING-ASSETS-2026-11-12.md` | 2026-11-12 | 4 | 0 | Rendering assets outside water (Anno 1800) |

### 17 → `ANNO1800-17-GRAPHICS-SETTINGS` — 12 file(s), 212 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/ENGINE-SETTINGS.md` | 2026-11-07 | 3 | 2 | Engine settings (`enginesettings/default.xml`) — what is actually in it |
| `anno1800/engine/ENGINE-GRAPHICS-OPTION-TABLES.md` | 2026-11-08 | 38 | 559 | Graphics option tables in `Anno1800.exe` |
| `anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` | 2026-11-08 | 14 | 25 | Graphics settings: the menu → engine → renderer chain |
| `anno1800/engine/ENGINE-SETTINGS-APPLY.md` | 2026-11-08 | 31 | 310 | Graphics settings: the apply step, per option (Anno 1800) |
| `anno1800/engine/ENGINE-SETTINGS-BINDINGS.md` | 2026-11-08 | 3 | 12 | Graphics settings — the viewer binding table |
| `anno1800/engine/ENGINE-SETTINGS-DEFAULTS.md` | 2026-11-08 | 24 | 229 | Engine settings defaults: `engine.ini` keys → code defaults, and the shipped `enginesettin |
| `anno1800/engine/ENGINE-SETTINGS-GAPS-RE.md` | 2026-11-07 | 6 | 59 | Graphics settings — RE work order for the rows the viewer does not model |
| `anno1800/engine/ENGINE-SETTINGS-MENU-DATA.md` | 2026-11-07 | 4 | 0 | Settings menu and camera settings — what `maindata` actually contains |
| `anno1800/engine/ENGINE-SETTINGS-MENU.md` | 2026-11-07 | 7 | 28 | Settings menus — the shipped asset chain |
| `anno1800/engine/ENGINE-SETTINGS-RE-RESULTS.md` | 2026-11-07 | 8 | 108 | Graphics-settings RE results (2026-11-07) |
| `audit/SETTINGS-AUDIT-2026-11-12.md` | 2026-11-12 | 41 | 255 | Graphics settings audit — engine applier → shipped bytes → viewer |
| `audit/TIER-COPY-INVESTIGATION.md` | 2026-11-13 | 25 | 175 | Where the active quality tier is copied into `CEngineSettings + 0x90` |

### 18 → `ANNO1800-18-CAMERA-WINDOW-INPUT` — 6 file(s), 149 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/CAMERA-SEQUENCES.md` | 2026-11-06 | 8 | 0 | Sequences |
| `anno1800/engine/ENGINE-CAMERA.md` | 2026-11-07 | 23 | 66 | The engine camera: handedness, projection, up axis |
| `anno1800/engine/ENGINE-INPUT-ACTIONS.md` | 2026-11-08 | 18 | 123 | Input-action ids — the engine's own id → name → ordinal table |
| `anno1800/engine/ENGINE-LOADING-SCREEN.md` | 2026-11-14 | 11 | 0 | Anno 1800 — the loading screen |
| `anno1800/engine/ENGINE-WINDOW.md` | 2026-11-07 | 80 | 322 | Anno 1800 — window / viewer subsystem |
| `anno1800/engine/VIEWER-GAME-PICKER.md` | 2026-11-14 | 6 | 0 | Viewer — the launch game picker (Anno 1800 / Anno 117) |

### 19 → `engine/PERFORMANCE (exists)` — 7 file(s), 390 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` | 2026-11-10 | 13 | 54 | Anno 1800 — how the engine keeps memory and frame time under control |
| `anno1800/engine/ENGINE-PRIORITY.md` | 2026-11-06 | 16 | 38 | How the engine prioritises — decompiled, not inferred |
| `anno1800/engine/PERFORMANCE.md` | 2026-11-14 | 175 | 832 | Anno 1800 — performance: costs, mechanisms, and where each lives |
| `audit/ENGINE-PERFORMANCE-2026-11-13.md` | 2026-11-14 | 76 | 253 | ENGINE-PERFORMANCE — how Anno 1800 stays smooth, and why the viewer does not |
| `audit/ENGINE-PERFORMANCE-DECOMPILED.md` | 2026-11-13 | 53 | 426 | ENGINE-PERFORMANCE-DECOMPILED — the index that makes the performance dumps usable |
| `audit/ENGINE-PERFORMANCE-WHERE.md` | 2026-11-13 | 26 | 78 | Where the engine's performance code lives — Anno 1800, and where to look in Anno 117 |
| `audit/PERF-GAMEPLAY-2026-11-14.md` | 2026-11-14 | 28 | 145 | Performance & gameplay audit — 117 statistics, 117 terrain, 1800 LOD readers, both game ti |

### 20 → `ANNO1800-20-EXE-MAP-TOOLING` — 26 file(s), 693 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/GHIDRA-WORKFLOW.md` | 2026-11-07 | 7 | 6 | Ghidra workflow used for Anno 1800 |
| `anno1800/audit/LIVE-READ-2026-11-06.md` | 2026-11-08 | 12 | 26 | Live read of a running Anno 1800 session - 2026-11-06 |
| `anno1800/audit/LIVE-READ-2026-11-07.md` | 2026-11-07 | 3 | 3 | Live read 2026-11-07 — terrain bake and scene groups (`tools/annore/live_state.py`) |
| `anno1800/engine/ENGINE-CALLGRAPH-FULL.md` | 2026-11-08 | 3 | 42 | Full direct-call graph of `Anno1800.exe` |
| `anno1800/engine/ENGINE-CLASS-HIERARCHY.md` | 2026-11-08 | 4 | 0 | Class hierarchy of `Anno1800.exe` (MSVC RTTI) |
| `anno1800/engine/ENGINE-CONSTANTS.md` | 2026-11-24 | 6 | 17 | Engine constants: reading values out of `Anno1800.exe` instead of typing them in |
| `anno1800/engine/ENGINE-CORPUS.md` | 2026-11-08 | 19 | 64 | ENGINE-CORPUS — decompiled C for every Ghidra-defined native function of Anno1800.exe |
| `anno1800/engine/ENGINE-DATA-VS-CODE.md` | 2026-11-08 | 8 | 57 | Data vs code in the exe — the render-path ledger |
| `anno1800/engine/ENGINE-DEBUGGING.md` | 2026-11-07 | 13 | 34 | Engine debugging, logging and failure highlighting |
| `anno1800/engine/ENGINE-EXE-KNOWLEDGE.md` | 2026-11-08 | 20 | 81 | What `Anno1800.exe` holds — consolidated |
| `anno1800/engine/ENGINE-FUNCTION-INVENTORY.md` | 2026-11-08 | 53 | 64 | Engine function inventory — every addressable function in `Anno1800.exe` |
| `anno1800/engine/ENGINE-LOGGING.md` | 2026-11-07 | 33 | 186 | Anno 1800 engine logging — `rdsdk::CLogger`, levels, channels, file naming, console |
| `anno1800/engine/ENGINE-PE-MAP.md` | 2026-11-08 | 74 | 393 | `Anno1800.exe` — static PE map |
| `anno1800/engine/ENGINE-PHOENIX-MODULES.md` | 2026-11-08 | 19 | 80 | Storm / Phoenix module registry (name → id) |
| `anno1800/engine/ENGINE-PUBLIC-CROSSCHECK.md` | 2026-11-08 | 36 | 9 | Public sources vs the local evidence (Anno 1800) |
| `anno1800/engine/ENGINE-PYTHON-BRIDGE.md` | 2026-11-08 | 21 | 156 | ENGINE — the Python 3.5 binding surface (C++ → Python) |
| `anno1800/engine/ENGINE-PYTHON-DEPTH2.md` | 2026-11-08 | 23 | 139 | ENGINE — Python bridge, depth 2: `uiscenes` short names and `TextSources` property owners |
| `anno1800/engine/ENGINE-RTTI-VTABLES.md` | 2026-11-08 | 7 | 60 | RTTI and vtables in `Anno1800.exe` |
| `anno1800/engine/ENGINE-TOOLONE-LIVE-STATE.md` | 2026-11-07 | 14 | 126 | The engine's live-state path: `CToolOneManager`, the record stream, and `/uset9export` |
| `anno1800/engine/ENGINE-TREE.md` | 2026-11-08 | 241 | 7325 | Anno1800.exe - the tree of what the binary holds |
| `anno1800/process/BUILD.md` | 2026-11-08 | 4 | 0 | Build |
| `anno1800/reference/testings/ANNOTOOL.md` | 2026-11-07 | 14 | 2 | `ghidra.ps1` — the Ghidra query tool |
| `anno1800/tools/BINJA-MCP-TOOLS.md` | 2026-11-10 | 10 | 0 | Binary Ninja MCP tool inventory |
| `anno1800/tools/RENDERDOC-CAPTURE.md` | 2026-11-24 | 6 | 7 | Capturing a real game frame with RenderDoc (2026-11-07) |
| `anno1800/tools/RENDERDOC-PLAYBOOK.md` | 2026-11-11 | 13 | 0 | RenderDoc playbook for Anno |
| `anno1800/tools/RUNTIME-CAPTURE.md` | 2026-11-11 | 15 | 10 | Runtime capture — settling what static analysis cannot |

### 21 → `ANNO1800-21-PHX-UI` — 2 file(s), 45 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/readers/HANDOFF-PHX-READER-2026-11-24.md` | 2026-11-24 | 25 | 65 | PHX (Phoenix UI) resource format — what is proven, where to continue |
| `anno1800/readers/PHX-CLASS-TABLE-2026-11-24.md` | 2026-11-24 | 20 | 99 | PHX class table and header grammar — what the exe proves |

### 22 → `ANNO1800-22-UNREAD-FORMATS-SOUND` — 3 file(s), 98 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/readers/READER-UNREAD-FORMATS.md` | 2026-11-07 | 30 | 106 | The formats we do not read |
| `anno1800/readers/SOUND-INVENTORY.md` |  | 27 | 0 | Sound shipped by the game |
| `audit/READER-UNREAD-2026-11-10.md` | 2026-11-10 | 41 | 116 | The families the viewer does not decode — byte layout, engine reader, and the consumer eac |

### 23 → `gameplay (keep, rename only)` — 7 file(s), 106 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/AI-PIPELINE-AND-LIMITS.md` | 2026-11-15 | 15 | 48 | Anno 1800 — the AI pipeline, and how far an NPC can be transformed |
| `anno1800/BEZIERPATH.md` | 2026-11-10 | 15 | 157 | BezierPath / BezierCurve — Anno 1800, decompiled |
| `anno1800/CUSTOM-NPC.md` | 2026-11-15 | 57 | 37 | Adding a completely new AI opponent (2nd party NPC) to Anno 1800 |
| `anno1800/decompiled/full-2026-11-09/MANIFEST.md` | 2026-11-10 | 2 | 29 | Anno 1800 — BezierPath full dump manifest (2026-11-09) |
| `anno1800/decompiled/MANIFEST.md` | 2026-11-09 | 0 | 4 | Anno 1800 — BezierPath decompilation manifest |
| `anno1800/engine/PARTICIPANT-ID-EXTENSION.md` | 2026-11-16 | 4 | 6 | Participant id extension to 65,535 — runtime patch |
| `anno1800/modding/ENUM-EXTEND-2026-11-16.md` | 2026-11-16 | 10 | 16 | Anno 1800 — compiled enum extension: every DataSet with mod slots (2026-11-16) |

### 24 → `ANNO1800-24-PORT-1800-117` — 2 file(s), 16 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/engine/ANNO1800-117-PORT-TRANSFORM-SPEC.md` | 2026-11-07 | 7 | 4 | Anno 1800 ⇄ Anno 117 — island port transform spec (draft, 2026-11-07) |
| `anno1800/engine/ANNO1800-PORT-VALIDATOR-DESIGN.md` | 2026-11-07 | 9 | 4 | Anno 1800 — island port validator (design, 2026-11-07) |

### 25 → `ANNO1800-25-VIEWER-LITERALS-AUDIT` — 21 file(s), 746 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/HARDCODE-SWEEP.md` | 2026-11-07 | 15 | 15 | Hardcode sweep — streaming / render-data path |
| `anno1800/archive/testings/VIEWER-SUPPORT.md` | 2026-11-07 | 18 | 0 | Viewer support — verified island features vs. the editor |
| `anno1800/audit/ANNO1800-TYPED-FALLBACKS-2026-11-24.md` | 2026-11-24 | 38 | 0 | Anno 1800 viewer — typed fallbacks in place of game data (2026-11-24) |
| `anno1800/audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md` | 2026-11-08 | 29 | 100 | Anno 1800 viewer — stand-in audit: every value the viewer does not get from the island, th |
| `anno1800/audit/DATA-VS-CODE-VIEWER.md` | 2026-11-08 | 21 | 38 | Data vs code — the viewer's remaining literals |
| `anno1800/audit/DEBUGGER-AUDIT.md` | 2026-11-07 | 17 | 1 | Debugger / logging audit - 2026-11-06 |
| `anno1800/audit/HARDCODE-AUDIT-2026-11-07.md` | 2026-11-07 | 5 | 5 | Hardcoded / predefined values — audit and fixes, 2026-11-07 |
| `anno1800/audit/HARDCODE-AUDIT-TABLES.md` | 2026-11-07 | 92 | 2 | Hardcoded and predefined values — audit |
| `anno1800/audit/HARDCODE-AUDIT.md` | 2026-11-06 | 227 | 2 | Hardcoded and predefined values — audit |
| `anno1800/audit/HARDCODE-CORE.md` | 2026-11-07 | 17 | 2 | Hardcoded / predefined values — `src\IslandEditor.Core` |
| `anno1800/audit/HARDCODE-FORMATS.md` | 2026-11-07 | 23 | 43 | HARDCODE-FORMATS — literal audit of `IslandEditor.Formats` and `IslandEditor.Dds` |
| `anno1800/audit/HARDCODE-SEQUENCE.md` | 2026-11-07 | 17 | 10 | Hardcode audit — `src\IslandEditor.Sequence\*.cs` |
| `anno1800/audit/HARDCODE-VIEWER-REST.md` | 2026-11-07 | 22 | 6 | Hardcode audit — viewer files not owned by the terrain/render agent |
| `anno1800/audit/INVENTED-AUDIT.md` | 2026-11-07 | 31 | 12 | Invented detail in `src\IslandEditor.Viewer` — audit and replacements |
| `anno1800/audit/PREDEFINED-VALUES.md` | 2026-11-08 | 9 | 0 | Predefined values in `src/` |
| `anno1800/audit/PROJECT-AUDIT-CORE.md` | 2026-11-07 | 27 | 2 | Audit — `src\IslandEditor.Core` and `src\IslandEditor.Formats` |
| `anno1800/audit/PROJECT-AUDIT-SEQUENCE.md` | 2026-11-07 | 11 | 3 | Audit — `src\IslandEditor.Sequence` |
| `anno1800/audit/PROJECT-AUDIT-TOOLS.md` | 2026-11-24 | 37 | 7 | Audit — tools and build configuration |
| `anno1800/audit/READER-AUDIT.md` | 2026-11-07 | 29 | 57 | Reader audit — the viewer's data readers vs the decompiled engine |
| `anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md` | 2026-11-08 | 27 | 0 | Viewer vs. reference preview — island reader audit |
| `anno1800/water/ANNO1800-WATER-READER-AUDIT-2026-11-25.md` | 2026-11-25 | 25 | 0 | Anno 1800 water reader and loader audit (2026-11-25) |

### 26 → `preview (keep as is)` — 6 file(s), 374 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/preview/ANNO1800-PREVIEW-DECOMPILED.md` | 2026-11-07 | 42 | 7 | Anno 1800 island preview — decompiled, source-level |
| `anno1800/preview/PREVIEW-3D-VIEW.md` | 2026-11-07 | 65 | 0 | The reference 3D view — full audit of `Anno1800IslandEditorPreview` |
| `anno1800/preview/PREVIEW-EDITOR-PIPELINE.md` | 2026-11-07 | 56 | 0 | The editor/render pipeline of `Anno1800IslandEditorPreview` |
| `anno1800/preview/PREVIEW-FORMATS.md` | 2026-11-07 | 56 | 0 | PREVIEW-FORMATS — formats, readers and asset pipeline of `Anno1800IslandEditorPreview` |
| `anno1800/preview/PREVIEW-ISLAND-DATA.md` | 2026-11-07 | 60 | 0 | PREVIEW-ISLAND-DATA — the island data path of `Anno1800IslandEditorPreview` |
| `anno1800/preview/PREVIEW-MODULE-INVENTORY.md` | 2026-11-07 | 91 | 0 | Anno1800IslandEditorPreview — complete module inventory |

### E → `keep: dated evidence/report` — 22 file(s), 502 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/testings/NAMES-COVERAGE.md` | 2026-11-02 | 4 | 0 | Name catalog vs schema |
| `anno1800/archive/testings/TEXT1-COVERAGE.md` | 2026-11-03 | 4 | 13 | `.text1` — 320 MB of code, only 10 % analyzed |
| `anno1800/audit/ALL-ISLAND-TESTS.md` |  | 7 | 0 | All-island test gates |
| `anno1800/audit/file-survey-2026-11-07/file-survey.md` | 2026-11-07 | 53 | 0 | File survey |
| `anno1800/audit/islands/moderate_3rdparty06_01.md` | 2026-11-07 | 50 | 0 | Scale cross-reference — every shipped island |
| `anno1800/audit/ISSUES-AND-FIXES.md` | 2026-11-07 | 6 | 1 | Issues and fixes |
| `anno1800/audit/RDA-DATA-00-11.md` | 2026-11-06 | 74 | 0 | RDA audit — `data0.rda` … `data11.rda` |
| `anno1800/audit/RDA-DATA-12-22.md` | 2026-11-06 | 58 | 0 | RDA archives `data12.rda` … `data22.rda` — inventory and content audit |
| `anno1800/audit/RDA-DATA-23-33.md` | 2026-11-06 | 44 | 0 | RDA `data23.rda` … `data33.rda` — archive audit |
| `anno1800/audit/SCALE-CROSSREF-2026-11-07.md` | 2026-11-07 | 9 | 0 | Scale cross-reference — every shipped island |
| `anno1800/island/ISLAND-REFERENCE-COVERAGE.md` | 2026-11-07 | 25 | 1 | Island shared-asset reference coverage |
| `anno1800/reference/testings/COVERAGE.md` | 2026-11-07 | 3 | 0 | Coverage — what is tested, what is not |
| `anno1800/reference/testings/RUNTIME-LOG.md` | 2026-11-06 | 5 | 1 | Runtime log — what the engine actually did |
| `anno1800/reference/testings/VISUAL-TEST.md` | 2026-11-04 | 52 | 19 | Visual test - island viewer |
| `audit/ALL-ISLAND-RENDER-2026-11-08.md` | 2026-11-08 | 3 | 0 | All-island render gate — 2026-11-08 |
| `audit/CORRECTIONS-2026-11-13.md` | 2026-11-24 | 28 | 98 | Corrections ledger — 2026-11-13 |
| `audit/DOC-CORRECTIONS-2026-11-13B.md` | 2026-11-13 | 18 | 1 | Document corrections — 2026-11-13B: the waterfall particle pass exists |
| `audit/ISLAND-AUDIT-2026-11-08.md` | 2026-11-08 | 0 | 0 | Island reader audit — 2026-11-08 |
| `audit/PERF-BASELINE-2026-11-14.md` | 2026-11-15 | 20 | 2 | Performance baseline — Anno 1800 and Anno 117 viewers, 2026-11-14 |
| `audit/PLACEMENT-SCAN-2026-11-08.md` | 2026-11-08 | 21 | 0 | Placement scan |
| `audit/SIZE-CLASS-RENDER-2026-11-08.md` | 2026-11-08 | 1 | 0 | Size-class render gate — 2026-11-08 |
| `audit/STENCIL-FORMAT-2026-11-14.md` | 2026-11-14 | 6 | 0 | Frame depth format: why the stencil conversion removed the device |

### A → `archive: handoff/brief/report` — 24 file(s), 144 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `anno1800/archive/CURSOR-TROUBLESHOOT.md` | 2026-11-07 | 8 | 0 | Cursor brief — troubleshoot and fix IslandEditor |
| `anno1800/archive/PROMPT-GHIDRA-TOOLING-REVIEW.md` | 2026-11-06 | 8 | 0 | Prompt for Claude — general review of the Ghidra RE tooling |
| `anno1800/archive/PROMPT-SEQUENCER-READER.md` | 2026-11-07 | 10 | 27 | Prompt for Claude — how to find the engine's real island *sequencer* |
| `anno1800/archive/testings/index-verify.md` | 2026-11-02 | 3 | 0 | Index audit |
| `anno1800/archive/testings/README.md` | 2026-11-07 | 3 | 0 | Archived testings — the uncited 2026-11-02…06 reports |
| `anno1800/archive/testings/ROUND10.md` | 2026-11-07 | 1 | 0 | Round 10 — props, camera, window, culling |
| `anno1800/audit/HANDOFF-DEEPSEEK-2026-11-07.md` | 2026-11-07 | 5 | 1 | Task for deepseek — the four prop data-path defects (2026-11-07) |
| `anno1800/audit/HANDOFF-DEEPSEEK-PORT-STRATEGY-2026-11-07.md` | 2026-11-07 | 4 | 0 | Strategy for deepseek-v4.1-flash-1017 — island porting between Anno 117 and Anno 1800 (202 |
| `anno1800/audit/HANDOFF-DEEPSEEK-PROP-RESOURCE-2026-11-07.md` | 2026-11-07 | 2 | 0 | Anno 1800 — brief for deepseek: name the document behind NF-PROP-RESOURCE (2026-11-07) |
| `anno1800/audit/HANDOFF-DEEPSEEK-READER-SPEED-2026-11-07.md` | 2026-11-07 | 9 | 1 | Task for deepseek — Anno 1800 reader load-time fixes (2026-11-07) |
| `anno1800/audit/HANDOFF-NEXT-CHAT-2026-11-07.md` | 2026-11-07 | 4 | 4 | Anno 1800 viewer — handoff for the next chat (2026-11-07) |
| `anno1800/readers/NEWCHAT-BRIEF-2026-11-24.md` | 2026-11-24 | 6 | 16 | New-chat brief — Anno 1800 PHX (Phoenix UI) reader decode |
| `anno1800/reference/testings/README.md` | 2026-11-07 | 1 | 0 | docs/reference/testings |
| `audit/AUDIT-FOR-CLAUDE-2026-11-24.md` | 2026-11-24 | 21 | 4 | Full audit and handoff — ocean-wave pipeline work in `IslandEditor-Old` |
| `audit/CLEANUP-DEEPSEEK-2026-11-07.md` | 2026-11-07 | 4 | 0 | Clean-up — what is left after Claude's pass (2026-11-07) |
| `audit/DOC-AUDIT-FACTS.md` | 2026-11-06 | 7 | 0 | Documentation audit - verified facts (2026-11-06) |
| `audit/DOC-AUDIT-REPORT.md` | 2026-11-07 | 11 | 6 | Documentation audit report - 2026-11-06 |
| `audit/DOCS-BY-GAME-REPORT-2026-11-07.md` | 2026-11-07 | 5 | 0 | Docs split by game — report (2026-11-07) |
| `audit/DOCS-REFACTOR-REPORT-2026-11-07.md` | 2026-11-07 | 4 | 0 | Documentation refactor — report (2026-11-07) |
| `audit/HANDOFF-DEEPSEEK-ANNO117-2026-11-07.md` | 2026-11-07 | 4 | 0 | Task for deepseek — Anno 117 format survey: what is the same as Anno 1800, what differs (2 |
| `audit/HANDOFF-DEEPSEEK-DOCS-2026-11-07.md` | 2026-11-07 | 4 | 0 | Task for deepseek — refactor the documentation (2026-11-07) |
| `audit/HANDOFF-DEEPSEEK-DOCS-BY-GAME-2026-11-07.md` | 2026-11-07 | 2 | 0 | Task for deepseek — split the docs by game: `docs/anno1800/` and `docs/anno117/` (2026-11- |
| `audit/STORAGE-CLEANUP-2026-11-15.md` | 2026-11-15 | 4 | 0 | Storage cleanup — 2026-11-15 |
| `audit/WAVES-TEST-GUIDE-2026-11-24.md` | 2026-11-24 | 4 | 0 | Wave work — what to look at in this build (2026-11-24) |

### 117 → `out of scope: Anno 117 (follow-up move)` — 6 file(s), 138 KB

| source | date | KB | addr | title |
|---|---|---:|---:|---|
| `audit/ANNO117-FRAME-AND-LOD.md` |  | 30 | 190 | Anno 117 — frame pass order / Present, and the terrain-LOD lead |
| `audit/ANNO117-JOLT-LIFECYCLE.md` | 2026-11-13 | 33 | 125 | Anno 117 — Jolt Physics scheduler: complete lifecycle |
| `audit/ANNO117-MODEL-AND-STREAMING.md` |  | 37 | 383 | Anno 117 — model LOD, mesh-page budget, and the `DAT_1474f56c8+0x128` memory value |
| `audit/ANNO117-NAME-HYGIENE-2026-11-14.md` | 2026-11-14 | 2 | 3 | Anno 117 name hygiene - 1800 overlay leak scan |
| `audit/ANNO117-SCHEMA-2026-11-14.md` | 2026-11-14 | 4 | 0 | Anno 117 island FileDB schema set — change record and gates |
| `audit/OCEAN117-GPU-2026-11-14.md` | 2026-11-15 | 29 | 8 | Anno 117 ocean simulation on the GPU — 2026-11-14 |
