# Docs payload audit — 2026-11-14

Game: both (repo infrastructure)        Topic: process
Status: snapshot — 2026-11-14 01:22 pre-move measurement; executed 2026-11-14
Last verified: 2026-11-14 01:22 — **measured**, not an mtime guess
Supersedes: -        Superseded by: -

`docs/` is 480.6 MB of which the text is 79.5 MB (16.6%) and the Markdown is 11.7 MB (2.4%).
The bulk is one vendored third-party guide plus its Blender/Photoshop sources.

> **Executed 2026-11-14 — this document is now the record of a pre-move measurement.** The moves
> proposed in §9 were carried out; the ledger is `MOVED.md` → "docs payload — 2026-11-14 (executed)".
> The vendored tree is at **`external\modding-guide-1800\`** and 10 of the 23 `scratch` files are at
> **`work\docs-scratch\anno1800\modding-guide-main\`**. Every path in this document is the 01:22 path
> *as measured* (`MG\` = `docs\anno1800\modding-guide-main\`), not the current layout.
> Measured after the move: **`docs/` 480.68 → 74.15 MB, 1,719 → 665 files, 498 → 391 `.md`**.
> Two corrections to the text below are already known: **10** of the 23 `scratch` files have no
> referrer, but **13** are linked from the vendored readmes (the reason §6 used for the 144
> screenshots), so those 13 stayed with the guide instead of being moved — `MOVED.md` has all 23 rows.

This document only **measures and classifies**. Nothing was moved, and no file was deleted.

## 0. Scope, method, and what was not touched

- Read-only. No file under `docs/` was created, moved or modified except this one (and the appended
  `planned` section of `docs/MOVED.md`).
- No `dotnet` run, no build, no test gate — this is a payload measurement, not a code change.
- Rollback artifact: `%TEMP%\opencode\docs-backup\docs-2026-11-14.zip` (232,248,631 bytes).
  **It is older than the current tree.** Verified by diff: the zip's `docs/MOVED.md` has **143**
  lines, the working copy has **727**, and its first 143 lines are byte-identical to the zip's.
  The extra lines are the concurrent `.md` refactor's work, not this audit's. So the zip restores
  `docs/` to its pre-refactor state; it is not a byte-for-byte rollback of the tree as it stands at
  01:22.
- Sizes are `os.path.getsize` recursion over `docs/`; counts are files, not directories.
- **Reparse-point check: none.** A forced recursive scan for
  `FileAttributes & ReparsePoint` returned **0** entries in `docs/`, so no junction or symlink was
  followed and no byte count is double-counted through one.
- **Concurrency caveat.** `docs/process/` and `docs/tooling/` did **not** exist at the first scan of
  this audit and were created at **01:18:29** by another session running the `.md` refactor
  (`docs/tools/` disappeared at the same moment). The binary payload — which is everything this
  audit classifies — is unaffected: the `>256 KB` file count was 207 before and after. The numbers
  below are a snapshot at 01:22:33.

## 1. Total

| measure | value |
|---|---|
| total | **480.6 MB**, 1,717 files (before this audit file) |
| text (md, csv, tsv, json, txt, c, lua, xml, py, cfg, ps1, log, yml, ifo, cf7, materialset) | 79.5 MB (16.6%) |
| Markdown alone | 11.7 MB (2.4%), 496 files |
| binary payload | 401.1 MB (83.4%) |
| files > 256 KB | 207 |

## 2. By top-level folder

| folder | MB | files | share |
|---|---:|---:|---:|
| `anno1800` | 466.07 | 1,475 | 97.0% |
| `anno117` | 12.79 | 177 | 2.7% |
| `audit` | 1.25 | 49 | 0.3% |
| `(root files)` | 0.37 | 7 | 0.1% |
| `process` | 0.06 | 5 | 0.01% |
| `tooling` | 0.02 | 3 | <0.01% |
| `shaders` | 0.01 | 1 | <0.01% |

### `anno1800` breakdown (466.07 MB)

| folder | MB | files |
|---|---:|---:|
| `modding-guide-main` | **406.50** | 1,054 |
| `engine` | 31.60 | 133 |
| `water` | 13.00 | 41 |
| `reference` | 7.60 | 53 |
| `audit` | 3.00 | 54 |
| `rendering` | 1.90 | 4 |
| `island` | 0.60 | 20 |
| `readers` | 0.60 | 24 |
| `archive` | 0.50 | 37 |
| `preview` | 0.40 | 6 |
| `decompiled` | 0.20 | 35 |
| `scene` | 0.10 | 3 |
| `process`, `tools` | <0.01 | 8 |

One folder is 84.6% of all of `docs/`.

## 3. By extension

| ext | MB | files |
|---|---:|---:|
| `.md` | 11.70 | 496 |
| `.png` | **92.73** | 122 |
| `.dds` | 2.78 | 5 |
| `.csv` | 27.14 | 38 |
| `.json` | 0.92 | 12 |
| `.tsv` | 29.18 | 38 |
| `.zip` | 0.31 | 1 |
| **other** | **315.83** | 1,005 |

`other`, largest first:

| ext | MB | files | what |
|---|---:|---:|---|
| `.blend1` | 87.37 | 4 | Blender previous-save autosaves |
| `.blend` | 87.28 | 4 | Blender source projects |
| `.jpg` | 57.33 | 255 | tutorial screenshots |
| `.a7t` | 37.18 | 1 | built session-map archive |
| `.psd` | 10.65 | 2 | Photoshop texture sources |
| `.a8s` | 7.41 | 1 | shipped benchmark session |
| `.a7m` | 6.16 | 2 | built island bundles |
| `.data` | 6.16 | 4 | `gamedata.data` / `rd3d.data` members |
| `.txt` | 4.76 | 27 | decompiled dumps |
| `.fc` | 4.42 | 5 | world-map UI archives |
| `.xml` | 4.14 | 48 | game data / schema |
| `.c` | 0.72 | 132 | decompiled C |
| `.lua` | 0.65 | 460 | scripts |
| `.glb` | 0.47 | 2 | mesh |
| `.dll` | 0.32 | 3 | FileDBReader binaries |
| `.rdm` | 0.28 | 2 | mesh |
| `.exe` | 0.14 | 1 | FileDBReader binary |
| `.cf7`, `.py`, `.cfg`, `.a7te`, `.log`, `.ps1`, `.materialset`, `.ifo`, `.a7minfo`, `.bat`, `.yml`, `.a7tinfo`, `.a7me`, `.yaml`, `.lnk` | 0.37 | 47 | tail |

The four `.blend` and four `.blend1` files are **174.65 MB — 36.3% of `docs/`**. Two are Tutorial 5's
ship-path project (80 MB of `.blend` + `.blend1`); the whole set belongs to the vendored guide.

## 4. The 40 largest files

`MG\` = `docs\anno1800\modding-guide-main\`.

| # | path | MB | ext |
|---|---|---:|---|
| 1 | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_tutorial.blend` | 40.71 | `.blend` |
| 2 | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_tutorial.blend1` | 40.71 | `.blend1` |
| 3 | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_start.blend1` | 39.42 | `.blend1` |
| 4 | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_start.blend` | 39.33 | `.blend` |
| 5 | `MG\hier0nimus-tutorials\05-making-a-new-session\[Map] Americana\data\sessions\maps\americana\americana.a7t` | 37.18 | `.a7t` |
| 6 | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\small_cargo_ship_diff_0.psd` | 10.54 | `.psd` |
| 7 | `docs\anno1800\engine\engine-corpus-index.tsv` | 8.91 | `.tsv` |
| 8 | `docs\anno1800\engine\engine-functions.tsv` | 8.06 | `.tsv` |
| 9 | `MG\anno-117\03-guides-and-docs\scripts\gamefiles\benchmark\benchmark.a8s` | 7.41 | `.a8s` |
| 10 | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_54.png` | 5.81 | `.png` |
| 11 | `...\07-skinning-island\_sources\screenshots\skinning_island_53.png` | 5.65 | `.png` |
| 12 | `...\07-skinning-island\_sources\screenshots\skinning_island_36.png` | 5.57 | `.png` |
| 13 | `docs\anno117\shaders-117.csv` | 5.54 | `.csv` |
| 14 | `...\07-skinning-island\_sources\screenshots\skinning_island_22.png` | 5.32 | `.png` |
| 15 | `docs\anno1800\water\data\water-assets-1800.csv` | 5.28 | `.csv` |
| 16 | `...\07-skinning-island\_sources\screenshots\skinning_island_38.png` | 5.28 | `.png` |
| 17 | `...\07-skinning-island\_sources\screenshots\skinning_island_1.png` | 5.17 | `.png` |
| 18 | `docs\anno1800\water\data\water-splines-1800.csv.knots.csv` | 4.95 | `.csv` |
| 19 | `docs\anno1800\engine\engine-shader-hash3.tsv` | 4.90 | `.tsv` |
| 20 | `...\07-skinning-island\_sources\screenshots\skinning_island_25.png` | 4.15 | `.png` |
| 21 | `...\07-skinning-island\_sources\screenshots\skinning_island_35.png` | 4.13 | `.png` |
| 22 | `...\07-skinning-island\_sources\screenshots\skinning_island_29-3.png` | 3.82 | `.png` |
| 23 | `...\07-skinning-island\_sources\screenshots\skinning_island_39.png` | 3.77 | `.png` |
| 24 | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\small_cargo_ship.blend1` | 3.73 | `.blend1` |
| 25 | `...\small_cargo_ship\small_cargo_ship.blend` | 3.73 | `.blend` |
| 26 | `...\07-skinning-island\_sources\screenshots\skinning_island_28.png` | 3.57 | `.png` |
| 27 | `MG\hier0nimus-tutorials\06-basics-modelling\[Building] Lumberjacks variation\...\agriculture_05_variation_01.blend1` | 3.51 | `.blend1` |
| 28 | `...\agriculture_05_variation_01.blend` | 3.51 | `.blend` |
| 29 | `...\07-skinning-island\_sources\screenshots\skinning_island_24.png` | 3.50 | `.png` |
| 30 | `...\07-skinning-island\_sources\screenshots\skinning_island_29-2.png` | 3.39 | `.png` |
| 31 | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\...\colony01_s_05_skinned.a7m` | 3.12 | `.a7m` |
| 32 | `...\07-skinning-island\_sources\screenshots\skinning_island_29.png` | 3.05 | `.png` |
| 33 | `...\colony01_s_07_skinned.a7m` | 3.04 | `.a7m` |
| 34 | `docs\anno117\port-assets.csv` | 2.99 | `.csv` |
| 35 | `MG\documentation\properties-toolone.xml` | 2.92 | `.xml` |
| 36 | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\...\small_cargo_ship_diff_0.png` | 2.72 | `.png` |
| 37 | `...\colony01_s_05_skinned\colony01_s_05_skinned\rd3d.data` | 2.63 | `.data` |
| 38 | `...\colony01_s_07_skinned\colony01_s_07_skinned\rd3d.data` | 2.54 | `.data` |
| 39 | `MG\guides\_sources\cloth10.png` | 2.28 | `.png` |
| 40 | `...\small_cargo_ship\maps\small_cargo_ship_diff_0.dds` | 2.08 | `.dds` |

33 of the top 40 are in `MG\`. The 7 exceptions are all ours and all text: `engine-corpus-index.tsv`
(8.91), `engine-functions.tsv` (8.06), `shaders-117.csv` (5.54), `water-assets-1800.csv` (5.28),
`water-splines-1800.csv.knots.csv` (4.95), `engine-shader-hash3.tsv` (4.90), `port-assets.csv`
(2.99). The highest non-`MG\` entry is #7.

## 5. Top 10 — what each is, and who references it

`python -I tools\docs_refs.py <basename>`; the `--count` form was used for each.

| # | file | what it is | referrer |
|---|---|---|---|
| 1 | `shippaths_tutorial.blend` | Blender project: Tutorial 5 ship-path network, finished state | **0 references in 0 files** |
| 2 | `shippaths_tutorial.blend1` | Blender's previous-save copy of #1 (hash differs — see §6) | **0 / 0** |
| 3 | `shippaths_start.blend1` | previous-save copy of the start-state project | **0 / 0** |
| 4 | `shippaths_start.blend` | Blender project: ship-path network, start state | **1 / 1** (inside the vendored tutorial) |
| 5 | `americana.a7t` | built session-map archive for Tutorial 5 (a mod output) | **9 / 2** — all inside that tutorial's own `readme.md` |
| 6 | `small_cargo_ship_diff_0.psd` | Photoshop diffuse-texture source for the Tutorial 4 ship | **0 / 0** |
| 7 | `engine-corpus-index.tsv` | **ours**: Ghidra corpus index, one row per named function | **5 / 2** (`ENGINE-EXE-KNOWLEDGE.md`, `ENGINE-FUNCTION-INVENTORY.md`) |
| 8 | `engine-functions.tsv` | **ours**: 279,568-row function inventory, 8,456,681 B | **19 / 6** (`ENGINE-FUNCTION-INVENTORY.md` ×14, `ENGINE-BOOT-ORDER.md`, `ENGINE-EXE-KNOWLEDGE.md`, …) |
| 9 | `benchmark.a8s` | shipped benchmark session file, from the Anno 117 guide's `gamefiles/` | **1 / 1** — and it is a false positive: `docs/anno117/formats-117.csv:28` discusses the `.a8s` *format*, not this file |
| 10 | `skinning_island_54.png` | 2560×1440 tutorial screenshot (Tutorial 7, skinning an island) | **1 / 1** — `.../07-skinning-island/readme.md:2378` |

Only #7 and #8 are project-generated data, and both are cited. Every other top-10 entry is
third-party.

### A caveat about `docs_refs.py`

Its `TOKEN` regex only matches tokens ending in `.md`, so it is **blind to `.png`, `.jpg`, `.dds`,
`.blend`, `.a7t`** unless the name also appears in a scanned text file. Two consequences:

1. A `0` from `docs_refs.py` on an image means "no *text* file mentions this name", not "no doc
   displays it". For images I therefore also grepped all 496 `.md` files for the basename.
2. Generic basenames (`gamedata.data`, `rd3d.data`, `rd3d_patch.xml`) match because our docs discuss
   the *container format*, not those specific files. Treating those as citations is a false
   positive; this audit does not.

**Our own 388 non-vendored docs contain 0 image embeds** (`![...](...)` matched once, inside a code
fence, as a string literal). This documentation set is text-first: no audit cites a screenshot. That
is why no binary file below qualifies as `evidence` — see §6.

## 6. Classification of every non-text file > 256 KB

Threshold 262,144 bytes. "Non-text" excludes `.md`, `.tsv`, `.csv`, `.txt`, `.json`, `.xml` — so the
174 files below are images, Blender projects, textures, archives and data blobs. Full per-file table
in §8.

| class | files | MB | proposal |
|---|---:|---:|---|
| **evidence** | **0** | **0.0** | `docs\anno1800\captures\assets\` — nothing to put in it yet |
| **scratch** | **23** | **242.2** | `work\vendored\modding-guide-main\<same relative path>` |
| **unknown** | **151** | **136.8** | no move; listed, not guessed |
| total | 174 | 379.0 | |

**Zero evidence files is the honest result, not an omission.** Evidence means "a doc cites this file
to support a claim". No such file exists above 256 KB: the project's own captures are small
(`tintdump.png` 0.16 MB) and its large data files are `.tsv`/`.csv`, i.e. text, which this
classification excludes by definition. The 33 large text files are covered in §7.

### Rules applied

| class | rule |
|---|---|
| evidence | cited by one of the 388 non-vendored `.md` files |
| scratch | duplicate, authoring intermediate, or build output — one of: `.blend1` (previous-save autosave of the sibling `.blend`); `.blend`/`.psd` whose baked output ships beside it; `.a7t`/`.a7m`/`.data`/`.fc`/`.dds`/`.glb`/`.zip` produced by following the tutorial |
| unknown | unique third-party file whose disposition is not established — either linked from its own readme as a *display* image (moving it breaks the guide), or having no referrer anywhere |

### The `.blend1` correction

The four `.blend1` files were first assumed to be byte-identical copies of the `.blend` files
because the sizes match to 2 decimals. **They are not.** MD5 over all four pairs:

```
DIFFERENT  small_cargo_ship.blend
DIFFERENT  shippaths_start.blend
DIFFERENT  shippaths_tutorial.blend
DIFFERENT  agriculture_05_variation_01.blend
```

They are Blender's `save-and-backup` previous-save copies: same project, one save older, and
`shippaths_start.blend1` is 0.09 MB **larger** than `shippaths_start.blend`. The classification
`scratch` stands on the redundancy, but the claim "exact duplicates" would have been false and is
not made.

### Why 144 screenshots are `unknown` and not `scratch`

144 of the 149 large vendored images are embedded by a relative link in a vendored `readme.md`
(`![alt](./_sources/screenshots/x.png)`). Moving them into `work\` breaks those links and the guide
renders with broken images. Deciding whether to slim the guide at the cost of its images is a
**policy decision for the owner**, not a classification this audit can make — so they are `unknown`.

## 7. The large text files (excluded from §6 by definition)

33 files exceed 256 KB and are text:

- **27** are ours — `engine-*.tsv`, `water-*.csv`, `port-*.csv`, `SCALE-CROSSREF-*.csv`,
  `RD3D-*-DECOMPILED.txt` — all under `anno1800/engine`, `anno1800/water`, `anno1800/reference`,
  `anno1800/audit`, `anno117`, `anno1800/rendering`. **Every one is cited**: a grep of the 388
  non-vendored `.md` files for all 27 basenames returned hits in 1–8 docs each. These stay.
- 6 belong to the vendored tree (`Trigger_Guide.md`, `ENUMs.md`, `properties-toolone.xml`,
  `textsourcelist.json`, and two more `.xml`).

## 8. Full classification table — all 174 non-text files > 256 KB

`MG\` = `docs\anno1800\modding-guide-main\`. Sorted by size.

| # | size | ext | class | path | why |
|---|---|---|---|---|---|
| 1 | 40.71 | `.blend` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_tutorial.blend` | authoring source whose baked output ships beside it |
| 2 | 40.71 | `.blend1` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_tutorial.blend1` | Blender previous-save autosave of the sibling .blend (hash differs; not identical) |
| 3 | 39.42 | `.blend1` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_start.blend1` | Blender previous-save autosave of the sibling .blend (hash differs; not identical) |
| 4 | 39.33 | `.blend` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\shippaths_start.blend` | authoring source whose baked output ships beside it |
| 5 | 37.18 | `.a7t` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\[Map] Americana\data\sessions\maps\americana\americana.a7t` | produced mod payload of the tutorial (build output) |
| 6 | 10.54 | `.psd` | **scratch** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\small_cargo_ship_diff_0.psd` | authoring source whose baked output ships beside it |
| 7 | 7.41 | `.a8s` | **unknown** | `MG\anno-117\03-guides-and-docs\scripts\gamefiles\benchmark\benchmark.a8s` | unique third-party file, no referrer, disposition not established |
| 8 | 5.81 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_54.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 9 | 5.65 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_53.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 10 | 5.57 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_36.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 11 | 5.32 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_22.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 12 | 5.28 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_38.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 13 | 5.17 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_1.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 14 | 4.15 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_25.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 15 | 4.13 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_35.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 16 | 3.82 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_29-3.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 17 | 3.77 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_39.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 18 | 3.73 | `.blend1` | **scratch** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\small_cargo_ship.blend1` | Blender previous-save autosave of the sibling .blend (hash differs; not identical) |
| 19 | 3.73 | `.blend` | **scratch** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\small_cargo_ship.blend` | authoring source whose baked output ships beside it |
| 20 | 3.57 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_28.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 21 | 3.51 | `.blend1` | **scratch** | `MG\hier0nimus-tutorials\06-basics-modelling\[Building] Lumberjacks variation\data\graphics\buildings\production\agriculture_05_variations\agriculture_05_variation_01.blend1` | Blender previous-save autosave of the sibling .blend (hash differs; not identical) |
| 22 | 3.51 | `.blend` | **scratch** | `MG\hier0nimus-tutorials\06-basics-modelling\[Building] Lumberjacks variation\data\graphics\buildings\production\agriculture_05_variations\agriculture_05_variation_01.blend` | authoring source whose baked output ships beside it |
| 23 | 3.50 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_24.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 24 | 3.39 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_29-2.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 25 | 3.12 | `.a7m` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_05_skinned\colony01_s_05_skinned.a7m` | produced mod payload of the tutorial (build output) |
| 26 | 3.05 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_29.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 27 | 3.04 | `.a7m` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_07_skinned\colony01_s_07_skinned.a7m` | produced mod payload of the tutorial (build output) |
| 28 | 2.72 | `.png` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\maps\small_cargo_ship_diff_0.png` | third-party image with no referrer anywhere; role not decisive |
| 29 | 2.63 | `.data` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_05_skinned\colony01_s_05_skinned\rd3d.data` | produced mod payload of the tutorial (build output) |
| 30 | 2.54 | `.data` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_07_skinned\colony01_s_07_skinned\rd3d.data` | produced mod payload of the tutorial (build output) |
| 31 | 2.28 | `.png` | **unknown** | `MG\guides\_sources\cloth10.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 32 | 2.08 | `.dds` | **scratch** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\maps\small_cargo_ship_diff_0.dds` | produced mod payload of the tutorial (build output) |
| 33 | 2.01 | `.png` | **unknown** | `docs\anno1800\reference\testings\fresh-run.png` | our own 2560x1440 capture in reference/testings; no doc cites it by name |
| 34 | 1.61 | `.fc` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\[Map] Americana\data\graphics\ui\3d_objects\world_map\world_map_01.fc` | produced mod payload of the tutorial (build output) |
| 35 | 1.56 | `.fc` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world_map_01-START.fc` | produced mod payload of the tutorial (build output) |
| 36 | 1.35 | `.png` | **unknown** | `MG\guides\rdm-edit\image10.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 37 | 1.34 | `.png` | **unknown** | `MG\guides\rdm-edit\image12.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 38 | 1.30 | `.png` | **unknown** | `MG\guides\rdm-edit\image1.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 39 | 1.28 | `.png` | **unknown** | `MG\guides\rdm-edit\image11.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 40 | 1.25 | `.png` | **unknown** | `MG\guides\rdm-edit\image20.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 41 | 1.21 | `.png` | **unknown** | `MG\guides\rdm-edit\image6.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 42 | 1.18 | `.png` | **unknown** | `MG\guides\_sources\meshheightmap3.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 43 | 1.12 | `.fc` | **scratch** | `MG\hier0nimus-tutorials\05-making-a-new-session\[Map] Americana\data\graphics\ui\3d_objects\world_map\world_map_01-orig.fc` | produced mod payload of the tutorial (build output) |
| 44 | 0.90 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_10_1.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 45 | 0.89 | `.png` | **unknown** | `MG\guides\rdm-edit\image18.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 46 | 0.86 | `.png` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\maps\small_cargo_ship_diff_1.png` | third-party image with no referrer anywhere; role not decisive |
| 47 | 0.78 | `.png` | **unknown** | `MG\guides\_sources\meshheightmap2.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 48 | 0.77 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-routes-1.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 49 | 0.74 | `.png` | **unknown** | `MG\guides\rdm-edit\image13.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 50 | 0.66 | `.png` | **unknown** | `MG\guides\_sources\cloth3.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 51 | 0.64 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-30.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 52 | 0.61 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-46.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 53 | 0.60 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-18.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 54 | 0.60 | `.png` | **unknown** | `MG\guides\rdm-edit\image15.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 55 | 0.59 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-45.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 56 | 0.59 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-42.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 57 | 0.59 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-29.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 58 | 0.58 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-44.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 59 | 0.57 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_11.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 60 | 0.57 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-125-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 61 | 0.56 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-22.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 62 | 0.56 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_10.png` | third-party image with no referrer anywhere; role not decisive |
| 63 | 0.56 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-13.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 64 | 0.55 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-14.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 65 | 0.55 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-23.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 66 | 0.54 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-42-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 67 | 0.52 | `.dds` | **scratch** | `MG\hier0nimus-tutorials\04-making-new-ship\[Gameplay] Small Cargo Ship\data\graphics\vehicle\small_cargo_ship\maps\small_cargo_ship_diff_1.dds` | produced mod payload of the tutorial (build output) |
| 68 | 0.51 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-27.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 69 | 0.51 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-28.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 70 | 0.50 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-26.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 71 | 0.50 | `.data` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_07_skinned\colony01_s_07_skinned\gamedata.data` | produced mod payload of the tutorial (build output) |
| 72 | 0.50 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-39.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 73 | 0.50 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-88-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 74 | 0.49 | `.data` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\[Map] Tutorial 7 - Skinning island\data\tutorial\sessions\islands\pool\skinned_islands\colony01_s_05_skinned\colony01_s_05_skinned\gamedata.data` | produced mod payload of the tutorial (build output) |
| 75 | 0.48 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-51-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 76 | 0.48 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_5.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 77 | 0.48 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-112-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 78 | 0.47 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-38.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 79 | 0.46 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-2.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 80 | 0.46 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-54.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 81 | 0.46 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-22-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 82 | 0.46 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-58-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 83 | 0.44 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-90-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 84 | 0.44 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-52-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 85 | 0.44 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-28-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 86 | 0.44 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-143-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 87 | 0.44 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-122-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 88 | 0.43 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-3.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 89 | 0.43 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-40.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 90 | 0.43 | `.png` | **unknown** | `MG\guides\_sources\meshheightmap1.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 91 | 0.42 | `.png` | **unknown** | `MG\guides\_sources\cloth2.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 92 | 0.42 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-4.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 93 | 0.42 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-109-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 94 | 0.42 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-1-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 95 | 0.42 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-43-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 96 | 0.41 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-2.jpg` | third-party image with no referrer anywhere; role not decisive |
| 97 | 0.41 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-32.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 98 | 0.41 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-105-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 99 | 0.40 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-47.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 100 | 0.39 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-35.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 101 | 0.39 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_0.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 102 | 0.39 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-34.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 103 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-24.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 104 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-110-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 105 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-25.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 106 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-132-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 107 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-47-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 108 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-135-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 109 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-41.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 110 | 0.38 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-48-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 111 | 0.37 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-36.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 112 | 0.37 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-48.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 113 | 0.36 | `.png` | **unknown** | `MG\guides\rdm-edit\image9.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 114 | 0.36 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-43.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 115 | 0.36 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-37.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 116 | 0.36 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-26-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 117 | 0.36 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-19-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 118 | 0.36 | `.png` | **unknown** | `MG\guides\rdm-edit\image5.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 119 | 0.36 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-5.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 120 | 0.35 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-31-2.jpg` | third-party image with no referrer anywhere; role not decisive |
| 121 | 0.35 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-21.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 122 | 0.34 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-103-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 123 | 0.34 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-123-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 124 | 0.34 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-15.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 125 | 0.34 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-131-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 126 | 0.33 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-98-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 127 | 0.33 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-120-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 128 | 0.33 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-11-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 129 | 0.32 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-17.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 130 | 0.32 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-108-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 131 | 0.32 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-15.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 132 | 0.32 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-23.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 133 | 0.31 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-33.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 134 | 0.31 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-49-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 135 | 0.31 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-8.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 136 | 0.31 | `.zip` | **scratch** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\files\skinning_island_files.zip` | produced mod payload of the tutorial (build output) |
| 137 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-89-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 138 | 0.30 | `.glb` | **scratch** | `MG\hier0nimus-tutorials\06-basics-modelling\[Building] Lumberjacks variation\data\graphics\buildings\production\agriculture_05_variations\rdm\agriculture_05_variation_01_lod0.glb` | produced mod payload of the tutorial (build output) |
| 139 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-54-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 140 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-7.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 141 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-44-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 142 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-57-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 143 | 0.30 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-24.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 144 | 0.29 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-20.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 145 | 0.29 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-142-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 146 | 0.29 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-18.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 147 | 0.29 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-14.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 148 | 0.29 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-39-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 149 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-111-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 150 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-17.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 151 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-64-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 152 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-55-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 153 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-106-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 154 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-116-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 155 | 0.28 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-104-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 156 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-25.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 157 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-53-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 158 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-72-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 159 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-56-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 160 | 0.27 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_3.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 161 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-63-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 162 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-6.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 163 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-91-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 164 | 0.27 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-19.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 165 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-101-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 166 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-10.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 167 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-9.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 168 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\05-making-a-new-session\_sources\world-map-americana-blender-13.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 169 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-124-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 170 | 0.26 | `.png` | **unknown** | `MG\guides\_sources\tutorial_crane_8.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 171 | 0.26 | `.png` | **unknown** | `MG\hier0nimus-tutorials\07-skinning-island\_sources\screenshots\skinning_island_14.png` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 172 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\06-basics-modelling\_sources\blender-100-0.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 173 | 0.26 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-8.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |
| 174 | 0.25 | `.jpg` | **unknown** | `MG\hier0nimus-tutorials\04-making-new-ship\_sources\blender-16.jpg` | third-party tutorial screenshot, linked by its own readme; moving breaks the guide |

## 9. Proposed moves (nothing executed)

The single decision that matters is about a **tree**, not a file: `docs\anno1800\modding-guide-main\`
is 406.50 MB / 1,054 files of vendored third-party guide, and it holds 84.6% of `docs/`. Its 107
`.md` files (2.0 MB) are indexed in `docs/INDEX.md` and are legitimate reference material; its
400 MB of binary payload is tutorial source art.

Three options, in increasing order of disruption:

| option | result | cost |
|---|---|---|
| **A. Keep the tree** | `docs/` stays 480.6 MB | no work, no benefit |
| **B. Move only the 23 provable `scratch` files** | `docs/` 480.6 → **238.4 MB** (−242.2 MB, −50.4%) | no broken links; all 23 have no referrer |
| **C. Also drop the 144 link-referenced screenshots** | `docs/` → ~101 MB | **breaks the vendored guide's images** |

**B is the recommendation**, because it needs no policy call: every one of its 23 files is redundant
by construction. C is listed only so the option is visible, not endorsed — it breaks links, and
those images are the guide's only visual content.

### Per-file moves (the `scratch` set)

All to `work\vendored\modding-guide-main\<same relative path below `MG\`>`.

| # | path | MB | reason |
|---|---|---:|---|
| 1 | `_sources\...\shippaths_tutorial.blend` | 40.71 | Blender source; tutorial's rendered result ships as images |
| 2 | `_sources\...\shippaths_tutorial.blend1` | 40.71 | previous-save autosave |
| 3 | `_sources\...\shippaths_start.blend1` | 39.42 | previous-save autosave |
| 4 | `_sources\...\shippaths_start.blend` | 39.33 | Blender source |
| 5 | `[Map] Americana\data\sessions\maps\americana\americana.a7t` | 37.18 | built mod archive (build output) |
| 6 | `_sources\small_cargo_ship_diff_0.psd` | 10.54 | PSD source; the `.dds` beside it is the baked texture |
| 7 | `...\small_cargo_ship\small_cargo_ship.blend1` | 3.73 | previous-save autosave |
| 8 | `...\small_cargo_ship\small_cargo_ship.blend` | 3.73 | Blender source |
| 9 | `...\agriculture_05_variation_01.blend1` | 3.51 | previous-save autosave |
| 10 | `...\agriculture_05_variation_01.blend` | 3.51 | Blender source |
| 11 | `...\colony01_s_05_skinned.a7m` | 3.12 | built island bundle |
| 12 | `...\colony01_s_07_skinned.a7m` | 3.04 | built island bundle |
| 13 | `...\small_cargo_ship_diff_0.dds` | 2.08 | baked texture inside the tutorial mod |
| 14 | `...\world_map_01.fc` | 1.61 | built UI archive |
| 15 | `_sources\world_map_01-START.fc` | 1.56 | intermediate UI archive |
| 16 | `...\world_map_01-orig.fc` | 1.12 | original UI archive |
| 17 | `...\small_cargo_ship_diff_1.dds` | 0.52 | baked texture |
| 18 | `_sources\files\skinning_island_files.zip` | 0.31 | file bundle for the tutorial |
| 19 | `...\agriculture_05_variation_01_lod0.glb` | 0.30 | built mesh |
| 20 | `...\colony01_s_05_skinned\rd3d.data` | 2.63 | built bundle member |
| 21 | `...\colony01_s_07_skinned\rd3d.data` | 2.54 | built bundle member |
| 22 | `...\colony01_s_05_skinned\gamedata.data` | 0.49 | built bundle member |
| 23 | `...\colony01_s_07_skinned\gamedata.data` | 0.50 | built bundle member |

23 files, 242.2 MB.

## 10. Unknown — listed, not guessed

151 files, 136.8 MB. Three groups:

1. **144 vendored screenshots** — every row in §8 marked `unknown` with the reason "linked by its own
   readme". They are the guide's only visual content; moving them breaks it.
2. **5 images with no referrer anywhere**: `small_cargo_ship_diff_0.png` 2.72,
   `small_cargo_ship_diff_1.png` 0.86, `tutorial_crane_10.png` 0.56, `world-map-americana-2.jpg`
   0.41, `blender-31-2.jpg` 0.35. They look like orphaned tutorial images, but "looks orphaned" is a
   guess, so they are not called `scratch`.
3. **2 singletons**: `benchmark.a8s` 7.41 — shipped 117 benchmark session; the one `docs_refs.py`
   hit is a *format* row in `docs/anno117/formats-117.csv:28`, not a citation; and
   `docs\anno1800\reference\testings\fresh-run.png` 2.01 — our own 2560×1440 capture, no referrer.
   It may be a render baseline, which is why it is not called `scratch`.

144 + 5 + 2 = 151.

## 11. What this audit did not do

- Moved nothing, deleted nothing, rewrote no `docs/**/*.md`.
- Ran no `dotnet`, no build, no test gate.
- Did not classify the 33 large *text* files beyond confirming they are cited (§7).
- Did not verify that the 27 cited large text files are *correct*, only that a doc names them.
- Did not open the `.blend`, `.psd`, `.a7t`, `.a7m`, `.data`, `.fc`, `.dds` or `.glb` contents to
  confirm their role; the role comes from the file name, its folder, and the tutorial that ships it.
  That is the weakest inference in this document and is stated as such.
