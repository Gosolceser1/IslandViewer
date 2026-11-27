# Anno1800IslandEditorPreview — complete module inventory

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit of the reference tool `Anno1800IslandEditorPreview.exe`, produced from its shipped
bytecode only. No source of the tool was read, nothing was executed, and no file outside
`docs/audit/` was touched.

**Corpus.** 113 `.pyc` under
`reference/Anno1800IslandEditorPreview.exe_extracted\PYZ.pyz_extracted\anno2070_to_117\` (all sub-folders)
plus the top-level `launcher.pyc` — 114 modules, **2,538,448 bytes of marshalled code,
4,389 code objects**. Every `.pyc` is Python 3.14 (`header=2b0e0d0a...`, marshal format of
`py -3.14.10`).

**Evidence used for every row.**

| kind | where it comes from |
|---|---|
| module purpose | `co_consts[0]` of the module code object (the module docstring) |
| code objects, line numbers | `co_name`, `co_firstlineno` of each nested `CodeType` |
| constants | `LOAD_CONST`/`LOAD_SMALL_INT` + `STORE_NAME` (and `BUILD_MAP`) in the **module** code object, with the source line from the instruction's position table |
| who imports what | every `IMPORT_NAME`/`IMPORT_FROM`/`IMPORT_STAR` in every code object, with the relative-import level (`LOAD_SMALL_INT n` before `IMPORT_NAME`) resolved against the package |

Disassembly used: `C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dis\*.dis.txt`
(one file per module, full bytecode, names, varnames, consts). Regenerate a single file with
`py -3.14 C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dump314.py <file.pyc> <out.txt>`.

**How to use this document under `AGENTS.md`.** The tool is a *data-pull* reference, not a look
reference: the parts that read shipped files (`formats/*`, `othergames/island1800`,
`islands/islandview`, `islands/gameterrain`, `gamelook.read_lut`) show which field of which shipped
file drives which number, and those are what we may copy the *source* of. The parts that type a
number in — sun, sky, exposure, 2070's look, marker colours, renderer taste values — are the
reference's own behaviour and are collected in §4.3 so they are never mistaken for game data.

**Tags used in the "used by" column** (derived from the import graph plus the entry-point
analysis in §1 — not from the docstrings):

- `1800` — on the path the shipped exe actually takes: `launcher → workbench.run →
  MainWindow.open('anno1800', …) → editorapp.App._open_other → a7mviewer.A7mViewer`
- `3D` — imported by `desktoprender` / `desktopview` / `desktopmodels` / `desktopgeometry`
- `UI` — imported by `workbench` / `desktop*` panels / `desktopribbon` / `desktopislands`
- `EDIT` — the edit document and its file format (`editsession`, `islandedits`, `island117edit`,
  `island1800edit`, `slotcheck`)
- `CONV` — 2070→117 converter; loaded at startup through `editorapp`, executed only by the
  build/convert jobs
- `FMT` — format reader/writer or shared utility, no game policy
- `DEAD-IN-PYZ` — imported by shipped code but **the module is not in the PYZ** (§5.3)

---

## 1. The shipped entry point — proven from bytecode

`launcher.pyc` is a 902-byte file whose module code object has 17 `co_names` and fully determines
what the application can do.

```
launcher.py:5   IMPORT_NAME anno2070_to_117.editor.desktop.workbench ; IMPORT_FROM run
launcher.py:7   LOAD_CONST 11 (('anno1800',)) ; STORE_NAME GAMES
launcher.py:10  ap.add_argument('--mod',   type=Path)
launcher.py:11  ap.add_argument('--edits', type=Path)
launcher.py:12  ap.add_argument('--smoke', type=Path)
launcher.py:14  sys.exit(run(args.island, args.mod, args.edits, GAMES, args.smoke))
```

`workbench.run` (`workbench.py:550`, `argcount=5`, varnames
`('island','mod','edits','games','smoke',…)`):

```
workbench.py:564  QSurfaceFormat.setDefaultFormat(desktopview.surface_format())
workbench.py:568  MainWindow(games=games)
workbench.py:570  if island and games:   QTimer.singleShot(0, lambda: window.open(games[0], island))
workbench.py:572  elif island:            QTimer.singleShot(0, lambda: window.open_file(island, mod, edits))
workbench.py:574  if smoke:  timer(500 ms) → check() → smoke_report(...); stop/close/quit
```

**Consequence (proven, not inferred):** because `launcher` always passes
`GAMES = ('anno1800',)`, the `elif island:` arm at `workbench.py:572` is unreachable from the
shipped exe. `--mod` and `--edits` are parsed but never reach `open_file`, and the CLI argument
is always interpreted as an **Anno 1800 island** (a name in the 1800 list), not as a file path.
`--smoke` is live and gates the self-test (`SMOKE_MIN = 4.0`, `SMOKE_WAIT = 90.0`,
`workbench.py:46`).

`MainWindow.open` (`workbench.py:388`) → `_load((kind, name), lambda: self.app.open(kind, name))`
(`workbench.py:391`); `MainWindow.open_file` (`:393`) → `_load(('file', island, mod, edits),
lambda: self.app.open_path(island, mod, edits))` (`:395`). `_load(self, request, opener)`
(`workbench.py:397`) is the whole open transaction: return if `request` is already open, ask
`close_island()`, run `opener()`, wrap the result in `IslandDoc(..., request=request)` and
`_attach` it; any `Exception` becomes a `QMessageBox.warning(TITLE, f'{type(exc).__name__}: {exc}')`
plus `sync()`. `editorapp.App.open` (`editorapp.py:467`):

```
editorapp.py:472  if not self.wants(kind) and kind in (*installs.GAMES, 'anno117', 'anno2070', 'built'):
                      raise ValueError('this application only opens …')
editorapp.py:474  if kind == 'anno2070':  return self._open2070(name)
editorapp.py:476  if kind in installs.GAMES:  return self._open_other(kind, name)
editorapp.py:478  if kind == 'built':  … _open117(...)
editorapp.py:484  if kind == 'anno117': … _open117(...)
```

`othergames.installs` fixes what `kind` means (`installs.py:80-124`, one `Game(...)` call per
record; `Game` is a frozen dataclass at `installs.py:49`):

| key | name | generation | exe marker | island dirs | suffix | `editor` |
|---|---|---|---|---|---|---|
| `anno1404` | Anno 1404 (with Venice) | 4 | `Anno1404Addon.exe`, `Anno1404.exe` | `data/levels/islands/`, `addondata/levels/islands/` | `.isd` | `isd` |
| `anno1701` | Anno 1701 | 3 | `Anno1701.exe` | `data/levels/islands/` | `.isd` | `isd1701` |
| `anno1800` | Anno 1800 | 7 | `Bin/Win64/Anno1800.exe` | `data/` | `.a7m` | `a7m` |
| `anno2205` | Anno 2205 | 6 | `Bin/Win64/Anno2205.exe` | `data/` | `.a6m` | `a6m` |

`App._open_other` (`editorapp.py:539`) → `viewer_class(game.editor)`
(`editorapp.py:549`). `viewer_class` (`editorapp.py:44`):

```
editorapp.py:47  if kind in ('a7m','a6m'): from . import a7mviewer ; return {'a7m':A7mViewer,'a6m':A6mViewer}[kind]
editorapp.py:51  from . import gameviewers ; return gameviewers.VIEWERS[kind]      # ← module not shipped
```

So for `anno1800` the chain ends at **`a7mviewer.A7mViewer`** (`a7mviewer.py:23`), a subclass of
`islandeditor.IslandEditor` (`a7mviewer.py:23`, `LOAD_NAME IslandEditor` + `CALL 3`). It imports
`othergames.island1800` inside `__init__` (`a7mviewer.py:35`) and again in `_view` (`:48`),
`_models` (`:60`) and `model` (`:117`), and builds the island through
`othergames.island1800.Island1800`.

**The 1800 execution path in one line:**

```
launcher → workbench.run → MainWindow.open → App.open → App._open_other
        → viewer_class('a7m') → A7mViewer → Island1800 → islandview.IslandView
        → editsession.EditSession → desktopview.IslandView3D → desktoprender.Renderer
```

---

## 2. Folder tree, with one line of purpose and measured size

```
anno2070_to_117/                      the converter package; shipped entry here is the island editor
├── __init__.pyc                      package marker + __version__ '0.1.0'
├── paths.pyc                         PACKAGE_DIR / REPO_ROOT
├── editor/                    9 mods,  256,786 B,  493 code objects
│                                     the island editor: app state, edit document, 117/1800 modes
│   └── desktop/              13 mods,  486,324 B,  846 code objects
│                                     the Qt/PySide6 + moderngl application (window, panels, 3D view)
├── formats/                   9 mods,  201,993 B,  420 code objects
│                                     byte-level file formats: RDA, FileDB, ISD, RDM, RDP
├── infra/                     3 mods,   32,246 B,   84 code objects
│                                     build cache + external tool (texconv/ffmpeg) lookup
├── islands/                  22 mods,  557,041 B,  706 code objects
│                                     2070 islands as 117 islands: terrain, rivers, coast, ground,
│                                     slots, objects, trees, grass, relief, plus the offline preview
│   └── falls/                 3 mods,   29,621 B,   41 code objects
│                                     waterfall placement and the "fall runs through rock" test
├── mod/                       9 mods,   83,958 B,  177 code objects
│                                     writing a 117 mod: GUID block/registries, assets, modinfo, XML
├── models/                   22 mods,  559,993 B,  956 code objects
│                                     one 2070 model → 117: cfg, meshes, materials, textures,
│                                     particles, feedback, cloth, shaders, spin
├── othergames/                5 mods,   77,294 B,  145 code objects
│                                     other Anno games: install detection, 1701 / 1800 / 2205 readers
├── sources/                   8 mods,   79,192 B,  194 code objects
│                                     the two installed games as data sources (archives, assets, texts)
├── systems/                   4 mods,   90,807 B,  164 code objects
│                                     2070 gameplay systems as 117 data (population, deposits, resources)
├── ui/                        2 mods,   60,812 B,   99 code objects
│                                     2070 status/slot markers on 117's info layer
└── world/                     2 mods,   21,464 B,   62 code objects
                                      the takeover sweep's building blocks (ModOps, asset index)
```

Largest modules by code objects: `editsession` 197, `desktopeditor` 166, `desktopview` 140,
`desktoprender` 134, `editorapp` 117, `workbench` 113, `cfg117` 101, `statusicons2070` 98,
`islandeditor` 96, `islandview` 84.

---

## 3. Module inventory — all 113 `.pyc`

Format: `file — purpose | key API (line) | used by | notable constants (file:line = value)`.
A constant is listed only where the module code object stores a literal at module level; values
are exact, not rounded. Long strings (GLSL, help text) are named, not quoted.

### 3.1 `anno2070_to_117/` (2)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Package marker; docstring says the project converts a local Anno 2070 install into an Anno 117 mod. | `__version__` | FMT | `__init__:3 = '0.1.0'` |
| `paths.pyc` | Where the package and the checkout are, for code that reads files beside the package. | `PACKAGE_DIR`, `REPO_ROOT` | FMT (imported by `infra.buildcache`, `infra.tools`, `mod.guidregistry`) | `paths:9 PACKAGE_DIR = Path(__file__).resolve().parent`; `paths:10 REPO_ROOT = PACKAGE_DIR.parents[1]` |

> `REPO_ROOT = PACKAGE_DIR.parents[1]` skips **two** levels above the package directory. If the
> package sat directly in the repo root (`<repo>/anno2070_to_117`), `REPO_ROOT` would be the
> *parent of the repo*. Either the checkout has an extra level (e.g. `<repo>/src/anno2070_to_117`)
> or this is an off-by-one. Not resolved — see §6.

### 3.2 `editor/` (9)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring of the editor package (names `desktop/`, `editorapp`, `islandeditor`, `editsession`, `editlists`, `slotcheck`, `island117edit`, `island2070edit`, `gameviewers`, `roadeditor`). | — | FMT | — |
| `a7mviewer.pyc` | The new-engine games' islands in the editor: `A7mViewer` (Anno 1800 `.a7m`) and `A6mViewer` (2205 session map), both as `IslandEditor` subclasses. | `A7mViewer` (23), `A6mViewer` (141); methods `_view` (46), `_assets_xml` (52), `_models` (58), `objects`, `island`, `model`, `library` | **1800** (the shipped viewer class) | `a7mviewer:20 NO_LIBRARY = {'117': [], '2070': [], 'editor': []}`; class body: `:30 FINE_MAX=512`, `:31 EDITABLE=('GameObject','EditorObject')`, `:32 CACHE_FORMAT=b'3'`, `_assets: dict[int,bytes]` |
| `editlists.pyc` | What the panels list and the view hides: object tree by category/model, library picks by group, and `Hidden` (view-only). | `Hidden` (10), `object_groups` (47), `library_items` (56) | UI | — |
| `editorapp.pyc` | Application state behind the window: settings in `%LOCALAPPDATA%`, island lists per game, opening an island, build/install jobs that run `islandmod` in a thread. | `viewer_class` (44), `other_prefix` (56), `detect` (136), `is_2070` (152), `Settings` (156), `Job` (205), `App` (232); `App.open` (467), `_open117` (506), `_open_other` (539), `build1800` (616) | **1800 / UI** | `:25 MOD_ID='anno2070-islands'`, `:27 MOD_ID_117='anno117-islands'`, `:29 MOD_ID_1800='anno1800-islands'`, `:31 BUILDABLE=('anno117','anno2070','anno1800')`, `:33 ISLANDS_2070='data/levels/islands/normal/'`, `:35 EXE_117='Bin/Win64/Anno117.exe'`, `:36 RDA_2070='maindata/data0.rda'`, `:37 EXE_2070='Anno5.exe'`, `:38 NEW_SIZES=(128,160,192,224,256)`, `:40 RELEASE_ORDER=('anno117','anno1800','anno2205','anno2070','anno1404','anno1701')`, `:41 POOL='data/anno2070/islands/pool'` |
| `editsession.pyc` | The edit document without a window: the island as opened, the edit file its tools build, every tool operation, undo/redo. Positions are Anno's (left-handed); only the view mirrors x. | `Command` (68), `UndoStack` (75), `Entry` (126), `Change` (158), `EditSession` (171) with 116 methods (`begin_height` 505, `height_to` 516, `end_height` 551, `begin_paint` 690, `begin_forest` 788, `end_water` 882, `place` 434, `duplicate` 405, `save` 943) | **1800 / EDIT / 3D / UI** | `:23 UNDO_MAX=200`, `:24 GRASS_LIMIT=200`, `:25 FOREST_LAND=0.3`, `:26 MATERIAL_SLOTS=32`, `:30 LAYERS=('objects','markers','props','grass','forest')` |
| `island117edit.pyc` | 117 mode: a vanilla 117 island with hand edits written into a mod, in place (`replace`) or as a new island (`new`). | `IslandFile` (30), `edit_name` (69), `new_name` (74), `apply` (78), `build` (96) | CONV / EDIT (imported at `editorapp.py:23`, i.e. at startup) | `:26 EDIT_PREFIX='117_'`, `:27 NEW_DIR='data/anno2070/islands117'` |
| `island1800edit.pyc` | 1800 mode: apply the edit file's object/prop/copy edits to an 1800 island and write the mod folder that replaces it. Heights/ground/water/forest are not edited. | `edit_name` (27), `place_copies` (44), `apply` (66), `_modinfo` (76), `build` (88) | **1800** (imported at `editorapp.py:23`; called by `App.build1800`) | `:24 EDIT_PREFIX='1800_'` |
| `islandeditor.pyc` | An island opened in the editor: heights, ground, water, objects, props, forest, each model's parts as glTF and its textures as PNG, the edit file, the model library. Files come from the mod folder first, then the game. | `parse_cfg` (56), `model_parts` (125), `library_group` (165), `IslandEditor` (194) with 70 methods (`objects` 249, `island` 365, `materials` 385, `ground` 433, `game_heights` 491, `grade_lut` 504, `library` 529, `mesh_glb` 591, `texture_png` 608, `convert2070` 557), `finish_png` (629), `full_normal` (640) | **1800 / 3D** | `:33 FINE_TERRAIN_MAX=512`, `:34 ALBEDO_MAX=2048`, `:35 GROUND_MAX=2048`, `:36 GROUND_TEXELS=4`, `:50 VANILLA_TREE_GUID=27743` |
| `slotcheck.pyc` | The slot check: each river slot needs both banks on the build plateau and joined to the build grid, using the converter's own bank rules. | `check` (20), `plateau_level` (86) | EDIT (called from `desktopeditor` Checks panel) | `:16 BUILD_GRID_MIN=100`, `:17 PLATEAU_STEP=0.05` |

### 3.3 `editor/desktop/` (13)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring of the Qt application; names `desktoproads`, which is **not** in the PYZ. | — | FMT | — |
| `desktopcamera.pyc` | Orbit camera about a pivot; projection/view matrices as GLSL takes them; the ray through a pixel and where it meets the terrain. View space mirrors x. | `perspective` (12), `ortho` (25), `look_at` (32), `gl` (45), `OrbitCamera` (50), `ground_hit` (115) | **3D** | `gl(m)` docstring: "A row-major matrix as GLSL reads it (column-major)" — returns `np.ascontiguousarray(np.asarray(m,'f4').T).tobytes()` |
| `desktopeditor.pyc` | The island open in the workbench: panels (Material Gallery, Object Groups, objects, properties, layers, checks, history) and what the ribbon's buttons do. | `game_rank` (77), `material_game` (82), `game_tools` (103), `modes` (109), `MaterialGallery` (119), `LibraryPanel` (202), `ObjectsPanel` (281), `PropertiesPanel` (383), `LayersPanel` (489), `ChecksPanel` (515), `HistoryPanel` (540), `IslandDoc` (567) | **UI** | `:40 LIBRARY_SHOWN=400`; `:41 LOOKS` = 5 entries: `game_terrain`, `game_ground`, `game_light`, `game_water`, `look2070`; `:48 SOURCES=(('2070','2070'),('117','117'),('editor','117 editor-only'),('anno1800','Anno 1800 (on this island)'))`; `:54 GAMES_BY_RELEASE=('Anno 117','Anno 1800','Anno 2205','Anno 2070','Anno 1404','Anno 1701')` |
| `desktopgeometry.pyc` | Scene geometry the renderer builds itself: terrain grid from the editor's heights, river ribbon, lake surface by ear clipping, marker pin. | `terrain_vertices` (11), `terrain_indices` (28), `ribbon` (33), `triangulate` (49), `pin_mesh` (84) | **3D** | — |
| `desktopicons.pyc` | Ribbon icons drawn as vectors on a 64×64 grid, no image files. | `set_foreground` (14), `_stroke`…`_falls` (20-300), `ICONS`, `icon` (345) | UI | `:11 SIZE=64` |
| `desktopislands.pyc` | The Islands dock: per game a tab with Native/Edited/Converted lists, the converter tab, and the game-folders dialog. | `tab_title` (43), `folders_for` (48), `SettingsDialog` (59), `IslandList` (98), `GameTab` (150), `ConvertTab` (204) | **UI** | `:39 THEME_LABELS={'system':'System (follows Windows)','light':'Light','dark':'Dark'}` |
| `desktopmodels.pyc` | Models for the 3D view: a cfg resolved into parts, each part's mesh from a GLB (or banner cards from its RDM), diffuse+normal textures loaded on threads, drawn instanced. No animation, no particles. | `quat_matrix` (28), `trs` (40), `mirror` (48), `instance_matrices` (55), `read_glb` (73), `banner_arrays` (132), `bounds` (148), `ModelLibrary` (159) | **3D** | `:22 BANNER_ALBEDO=0.55`, `:23 MAX_DEPTH=4`, `:25 _TYPES={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}` |
| `desktoprender.pyc` | The 3D renderer (moderngl, no Qt): terrain, ground, sea, rivers/lakes, instanced models, marker pins, sun shadows, sky, and three frame finishes. Draws on demand. | `srgb_hex` (54), `lin` (59), `ViewOptions` (63), `Loader` (74), `Batch` (106), `Renderer` (119, 89 methods: `_upload_terrain` 271, `_sync_batches` 361, `light` 542, `_shadow_pass` 641, `render` 682, `_lut` 782, `_draw_water_game` 926, `_inner_once` 997, `pick` 1037), `_water_look` (1118) | **3D** | `:27 LAYERS=('objects','markers','props','grass','forest','water')`, `:28 MARKER_COLORS` (8 editor asset types → ints, §4.3), `:38 GROUND_TEXTURE_MAX=1024`, `:39 SHADOW_SIZE=2048`, `:40 DEEP=(0.004,0.018,0.03)`, `:41 GRASS_FAR=220.0`, `:42 SUN_EDITOR = normalize((120,200,-80))`, `:43 LOOK2070` (§4.3) |
| `desktopribbon.pyc` | The ribbon after Anno 1800's internal editor: tabs of labelled groups; `TABS` is plain data, `Ribbon` draws it. | `Item` (54), `tabs_for` (164), `items` (185), `available` (191), `tool_action` (204), `mode_of` (213), `make_actions` (222), `Ribbon` (243) | **UI** | `:45 MODES={'none':'No island','view':'View only','object':'Object Mode','terrain':'Terrain Mode','path':'Path Mode'}`, `:151 ITEM_GAMES` (which game each item is offered for), `:161 WITH_TOOL={'materials':'paint','models':'place'}` |
| `desktopshaders.pyc` | GLSL 330 sources of the 3D view: ground blends, water model, banner leaves, sky, three finishes. | `pick_vs` (239); literal sources `LIGHT` (9), `PERTURB` (48), `TERRAIN_VS` (60), `MODEL_VS` (154), `BANNER_VS` (202), `DEPTH_FS` (217), `PICK_FS` (227), `FLAT_VS` (246), `FLAT_FS` (253), `SKY_VS` (260), `SKY_FS` (268), `WATER_VS` (310), `WATER_GAME_FS` (320), `FINAL_FS` (378), `OVERLAY_VS` (413), `OVERLAY_FS` (421); `TERRAIN_FS` (68), `MODEL_FS` (167) and `WATER_PLAIN_FS` (291) are assembled with `+`; `FINAL_VS` (377) is an alias of `SKY_VS` | **3D** | shader names/ids live in `models.cfg117` (§3.9); `PICK_FS` encodes the instance id in 24 bits; `FINAL_FS` `finish` 0=editor ACES, 1=game grade cube, 2=2070 |
| `desktoptheme.pyc` | The editor's look: dark and light palettes with an orange accent, follows the system live, status-bar colour per mode. | `scheme` (105), `colors` (110), `resolve` (114), `stylesheet` (122), `palette` (128), `apply` (153) | UI | `:48 MODE_TEXT={'dark':'#ececec','light':'#ffffff'}`, `:49 SETTINGS=('system','light','dark')` |
| `desktopview.pyc` | `desktoprender` in a `QOpenGLWidget` plus all tool input: orbit/pan/zoom, selection, brushes, gizmo, river point editing; every change goes through the edit session. | `surface_format` (33), `qmul` (43), `qaxis` (54), `qrot` (60), `to_view_quat` (66), `euler_of` (71), `quat_of` (87), `closest_on_axis` (96), `ray_plane` (105), `Gizmo` (113), `IslandView3D` (168, 106 methods: `initializeGL` 307, `paintGL` 312, `to_view` 334, `from_view` 337, `ground_at` 343, `_hit_handle` 566, `mousePressEvent` 581, `pick_entry` 752, `_start_brush` 804) | **3D / UI** | `:27 TOOLS=('select','height','paint','water','forest','place')`, `:28 BRUSHES=('height','paint','forest')`, `:29 CLICK=4`, `:30 IDLE_MS=66`; `surface_format()` = OpenGL 3.3 core, depth 24, set before `QApplication` (`desktopview.py:35-38`) |
| `workbench.pyc` | The one workbench window over `editorapp.App`: ribbon, view tabs, Islands dock, panels, status bar; loads one island at a time and never restarts. | `gizmo_action` (54), `Holder` (61), `MainWindow` (83), `smoke_report` (533), `run` (550) | **UI / entry point** | `:44 TITLE='Anno Island Editor'`, `:45 PAGES=('Viewport','Layers','Checks','History','Log')`, `:46 SMOKE_MIN=4.0`, `SMOKE_WAIT=90.0`, `:47 HELP` (mouse/key map) |

### 3.4 `formats/` (9)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: "The file formats of both games, read and written byte for byte; no game logic lives here." Names `phoenix*`, `bnk*`, `wwvorbis`, `savegame117`, **none of which are in the PYZ**. | — | FMT | — |
| `filedb.pyc` | FileDB — the binary tree of 1800/117 level data, three layouts; `read` tells them apart by the tail. Used by `.a7m` members `gamedata.data` / `rd3d.data` / `.a7minfo` and by `.tmc`. | `Attrib` (19), `Tag` (28), `version` (62), `read` (126), `write` (182), `name_ids` (243), `Span` (252), `scan` (283), `patch` (312), `dump` (330) | **1800 / FMT** | `:14 MAGIC=-3`, `:15 MAGIC_V2=-2`, `:16 ALIGN=8` |
| `isd2070.pyc` | 2070 island files (`.isd`, also `.www`): tagged text tree with `CDATA[` binary blocks; `parse` keeps surrounding white space so `serialize` round-trips. | `Node` (21), `parse` (62), `serialize` (106), `IslandObject` (134), `Island` (148), `outline` (334), `blank_island` (361) | CONV | `:18 CRLF=b'\r\n'`, `:127 FIXED=4096.0`, `:130 RENDER_AT=30`, `:354 BLANK_LAND=0.7`, `:355 BLANK_SEA_BED=-40.0`, `:356 BLANK_SHELF=14.0`, `:357 CHUNK_TILES=16` |
| `rda.pyc` | RDA archives: "Resource File V2.0" (2070) and V2.2 (2205/1800/117), plus "Crypted Resource File V1.1" (1701); zlib + XOR LCG key stream. | `RdaError` (31), `RdaVersion` (48), `detect_version` (90), `decrypt` (121), `RdaEntry` (145), `RdaArchive` (162), `write_v22` (331), `write_v22_stored` (337), `write_v20` (342), `write_v11` (348) | **1800 / FMT** | `:21 FILE_PATH_BYTES=520`, `:23 FLAG_COMPRESSED=1`, `:24 FLAG_ENCRYPTED=2`, `:25 FLAG_CONTIGUOUS=4`, `:26 FLAG_DELETED=8`, `:28 INDEX_CACHE_VERSION=2`, `:86 V1_HEADER=260`, `:101 _LCG_MUL=214013`, `:102 _LCG_INC=2531011` |
| `rdmglb.pyc` | An `.rdm` mesh as binary glTF for the views: one glTF mesh per RDM mesh at its stored pose, unit normals, first UV set, no skin/materials. | `_unit` (20), `_first` (25), `_normals` (29), `_uvs` (38), `rdm_to_glb` (43) | **3D** | — |
| `rdmio.pyc` | RDM header constants and where a mesh's vertex/index buffers lie, read at fixed offsets (for in-place patching). | `u32` (19), `MeshBlocks` (23), `mesh_blocks` (39), `all_mesh_blocks` (47) | FMT (CONV patchers) | `:12 RDM_MAGIC=b'RDM\x01\x14\x00\x00\x00'`, `:13 HEADER1_OFFSET=28`, `:15 VERTEX_POINTER_INDEX=3`, `:16 INDEX_POINTER_INDEX=4` |
| `rdmread.pyc` | Read a whole `.rdm` the way the 2070 engine does: meshes, materials, skeletons, animations, extra streams; both byte orders, little-endian output. | `RdmReadError` (31), `VertexElement` (35), `Submesh` (62), `Mesh` (69), `Material` (127), `Skeleton` (143), `Track` (157), `Animation` (163), `RdmFile` (180), `_Reader` (192), `read_rdm` (349) | **3D / FMT** | `:13 MAGIC=b'RDM'`, `:14 HEADER_WORDS=(20,0,4)`, `:15 LETTERS='PNGBTCWI'`, `:16 TYPE_SIZES=(1,1,2,2,4,4,2,4,8,4)`, `:17 NO_INDEX=4294967295` |
| `rdmwrite.pyc` | Write RDM files from scratch (meshes, skeletons, animations) in the layout 117 and 2070 read; blocks in shipped order so pointers point forward. | `pack_direction` (22), `RdmSubmesh` (42), `RdmMeshData` (49), `_Writer` (73), `write_rdm` (175), `write_animation_rdm` (238) | CONV | `:38 CLOTH_STRIDE=60`, `:39 HEADER1_SIZE=48`; format names `FORMAT_P4H_N4B_G4B_B4B_T2H[_C4B[_C4B]]`, `..._I4B_W4B`, `FORMAT_CLOTH_117`, `FORMAT_CLOTH_117_UV2` |
| `rdp117.pyc` | 117's baked particle files (`.rdp`): read, write, quantise. Per particle first/last frame and material; per tick position, rotation, scale, colour. | `RdpMaterial` (25), `Rdp` (39), `validate` (79), `write_rdp` (131), `parse_rdp` (240), `BakedParticle` (271), `quantise` (299), `dequantise` (350) | CONV | `:16 CRLF=b'\r\n'`, `:17 BLOBS=('P_Starts','P_Ends','P_Materials','T_Positions','T_Rotations','T_Scales','T_Colors')`, `:18 FRAME_TIME_MS=33.333336`, `:19 MAX_FRAMES=256`, `:20 MAX_MATERIALS=8`, `:21 POSITION_RANGE=32767`, `:22 ANGLE_STEPS=255` |

### 3.5 `infra/` (3)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: the step cache and the external tools. | — | FMT | — |
| `buildcache.pyc` | Content-addressed caches of slow deterministic build steps; a hit returns the bytes produced before. | `enabled` (41), `disable` (45), `digest` (57), `file_digest` (72), `code_version` (108), `fingerprint` (134), `pack`/`unpack` (158/166), `get`/`put` (200/212), `get_files`/`put_files` (220/225), `put_tree`/`get_tree` (237/253), `stats` (276), `clear` (321) | CONV | `:26 ENV_DISABLE='ANNO2070_NO_CACHE'`, `:28 STEPS_DIR='steps'`, `:29 BLOBS_DIR='blobs'` |
| `tools.pyc` | Locate and run texconv (required), ffmpeg and the Vorbis codebooks (optional); job count. | `jobs` (37), `set_jobs` (46), `tool_id` (51), `ToolResult` (56), `find_tool` (68), `require_tool` (88), `run_tool` (98), `require_converters` (116) | CONV | `:21 _TOOL_SPECS={'texconv':('ANNO_TEXCONV',('texconv.exe','texconv')),'ffmpeg':('ANNO_FFMPEG',…),'wwcodebooks':('ANNO_WW_CODEBOOKS',…)}`, `:27 JOBS_ENV='ANNO2070_JOBS'`, `:28 MAX_DEFAULT_JOBS=12` |

### 3.6 `islands/` (22)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring of the converter: `islandmod.build`, `islandbatch`, `island117.IslandBuilder` and its mixins. Names `islandmod`, `islandbatch`, `islandobjects`, `islandlights`, `islandmaps`, `islandrender` — **none shipped**. | — | FMT | — |
| `donor117.pyc` | What a converted island borrows from 117's own islands: the donor island `roman_island_small_01` and the vanilla objects cloned into it. | `read_a7m` (32), `donor_files` (44), `donor_gamedata` (50), `area_objects` (55), `load_templates` (61), `vanilla_objects` (81), `load_template` (100), `copy_control` (115) | CONV | `:18 DONOR='roman_island_small_01'`, `:21 TEMPLATE_ISLANDS={'River':…medium_03…,'Lake':…medium_08…,'CoastLine':…medium_08…}`, `:28 TEMPLATE_ISLAND='data/base/provinces/roman/islands/pool/roman_island_medium_03/…a7m'`, `:29 SIMPLE_CFG_GUID=37676` |
| `editorassets.pyc` | 117's editor-only assets: kinds the game never offers (markers, audio spots, herds, flocks, blockers, feedback-grid modifiers), placed by cloning a vanilla instance. | `catalogue` (38), `load` (55), `samples` (77), `template_map` (96), `clone` (107), `place` (130) | CONV (and `islandedits`) | `:24 POINT_TEMPLATES=('PositionMarker','AudioSpots','Herd','Flock','DummySequenceAsset','StaticBlockingObject','FeedbackGridModifier','MapExitBlocker')`, `:34 GROUPS=('GameObject','EditorObject')` |
| `gamelook.pyc` | 117's light and colour grade for the editor's "game look": 32³ HDR cube decoded from the install at run time; sun, 9 SH coefficients, sky colours, exposure are the spec's Roman daytime values **inferred, not measured in game**. | `lut_path` (41), `read_lut` (50), `look` (84), `water` (108) | **3D** (via `IslandEditor.grade_lut`) | `:17 DEFAULT_AMBIENT='amb_roman_01'`, `:18 AMBIENT_DIR='data/base/config/engine/ambientsettings/'`, `:19 LUT_SIZE=32`, `:22 SUN_ELEVATION=58.0`, `:23 SUN_DIFFUSE=(4.45,4.05,3.47)`, `:24 SKY_ZENITH=(0.13,0.33,0.77)`, `:25 SKY_HORIZON=(1.26,2.31,2.83)`, `:26 SKY_SH=(9×vec3)`, `:37 AMBIENT_FACTOR=0.7`, `:38 EXPOSURE=0.55`, `:98 OCEAN_KEYS`, `:101 RIVER` (11 water keys) |
| `gameterrain.pyc` | The ground as 117 draws it near the camera: each height page rebuilt from 66×66 samples by three Catmull-Rom upsamplings, coarse heightmap + page delta clamped to one world unit. | `rebuild_page` (28), `coarse` (46), `near_heights` (57) | **3D** (`game_terrain` look) | `:22 PAGE_TEXELS=528`, `:23 PAGE_BORDER=8`, `:24 PAGE_TILES=16`, `:25 PAGE_RANGE=1.0` |
| `island117.pyc` | Build a 117 island from the donor and a 2070 `.isd`: `IslandBuilder` replaces heights, rivers, lakes, coast, ground materials, slot banks, land/water logic, active map and herd areas. | `Shaping` (59), `IslandBuilder` (77) | CONV | `:41 ENV_COAST=8.0`, `:42 ENV_HILLS=5.0`, `:43 ENV_MOUNTAINS=16.0`, `:44 ENV_DEEP_SEA=-9.0`, `:45 BUILD_MAX_RANGE=0.3`, `:46 BANK_MAX_RANGE=0.6`, `:47 SLOT_AREA_RADIUS=3.0`, `:49 AREA_HOLE=16`, `:52 AREA_SPECK=8`, `:53 HERD_RADIUS=10.0`, `:55 HERD_AREA_MIN=40`, `:56 ACTIVE_MARGIN=24` |
| `islandcoast.pyc` | Coast: 2070's coast building lines as 117 coast lines, the coast band, the river grid trimmed at the estuary, coastal strip lowered to harbour height. | `CoastMixin` (31) | CONV | `:12 COAST_WATER_LEVEL=0.45`, `:13 COAST_BAND=3`, `:14 COAST_WATER_REACH=24`, `:15 COAST_WATER_TILE=0.01`, `:18 COAST_SHIFT=(-2,3)`, `:19 RIVER_GRID_COAST=6.0`, `:26 COAST_PROFILE=(0.38,0.49,0.5,0.5)`, `:27 COAST_RAMP=2.0`, `:28 COAST_FLAT=(0.45,0.85)` |
| `islandedits.pyc` | Hand edits kept in their own file and applied on top of every conversion; an object is keyed by model + position, not list index. | `key` (27), `load` (49), `save` (56), `set_object` (84), `apply_heights` (119), `water` (150), `apply_forest` (157), `apply_paint` (200), `apply` (211) | **1800 / EDIT** | `:24 VERSION=1` |
| `islandgrass.pyc` | 2070 grass and bushes on converted islands: `GroundTextures.xml` entries with a `GrassMesh`, scattered by the island's density layer into the 117 `PropGrid`. | `empty_prop_set` (35), `grass_models` (56), `scatter` (93), `append_props` (187) | CONV | `:24 GROUND_TEXTURES='data/config/engine/GroundTextures.xml'`, `:28 PROP_SET='ls_anno2070_none'`, `:29 GRASS_SCALE=(0.7,1.5)`, `:30 PROPS_PER_TILE=3.0`, `:31 MAX_PROPS=60000`, `:32 UNDERWATER_LAYERS=(104,)` |
| `islandgrid.pyc` | What the island modules share: heights in world units, FileDB bit/sparse grids, polygon tests. | `map_height` (20), `read_bits` (32), `write_bits` (39), `read_sparse` (51), `write_sparse` (76), `fixed_pairs` (106), `dist_to_polygon` (115), `ground_at` (125), `point_in_polygon` (137) | **1800 / CONV** | `:10 HEIGHT_UNITS=4.0`, `:14 AREA_ISLAND=8193`, `:15 AREA_NONE=1` |
| `islandground.pyc` | The ground of a built island: 2070's materials over the island, hand-painted strokes, coverage, beach. | `painted_layers` (87), `paint_strokes` (99), `stroke_cover` (123), `blend_alpha` (155), `layer_opacities` (169), `beach_map` (191), `bleed_materials` (234), `blend_materials` (276), `GroundMixin` (288) | CONV | `:13 BASE_TEXTURE=0`, `:15 BASE_COVER=0.6`, `:18 MATERIAL_BLEED=6.0`, `:23 MATERIAL_BLEED_STRENGTH=0.45`, `:37 BLEED_ORDER=('rock','grass','soil','sand')`, `:40 BLEED_REACH={('grass','sand'):12.0}`, `:42 MATERIAL_BLEND=0.5` |
| `islandrelief.pyc` | Ground shaped to 2070's rock models: the `--relief` pass and the paused `cover_rocks` option; also `top_surface` for the slot fill. | `rock_surfaces` (29), `top_surface` (44), `relief_field` (64), `cover_rocks` (111) | CONV | `:17 RELIEF_ERODE=1`, `:18 RELIEF_SINK=0.5`, `:23 COVER_REACH=0.3`, `:24 COVER_MARGIN=0.05`, `:25 COVER_SEA_REACH=3.0`, `:26 COVER_GRASS=0.05` |
| `islandslots.pyc` | The slots of a converted island: 2070 slot table, slot assets/fertility sets, ground filled under slot models, river-slot banks at the build plateau, slot objects, slot-group manifest. | `SlotSpec` (33), `kind_slot_types` (95), `slot_rules` (100), `fertility_set_xml` (123), `load_slot_templates` (147), `slot_models` (162), `river_slot_yaw` (182), `slot_yaw` (203), `slot_turn` (208), `SlotPlateauMixin` (229), `fill_slots` (361), `buried_slots` (400), `place_slots` (427), `write_slot_meta` (484), `slot_groups` (578), `group_manifest` (600), `slot_asset_xml` (658) | CONV (+ `slotcheck` reads its constants) | `:30 SLOT_KINDS=('shared','own')`, `:56 EMPTY_MODEL='…/mining_blocker_empty.cfg'`, `:90 ARK_SLOT_TYPE='Ark2070'`, `:92 OWN_SLOT_TYPE_FIRST=7`, `:120 FERTILITY_TEMPLATE_GUID=4049`, `:178 RIVER_SLOT_2070=350`, `:179 RIVER_SLOT_REACH=6.0`, `:223 SLOT_PLATEAU_ALONG=2.5`, `:225 SLOT_PLATEAU_TOLERANCE=0.05`, `:226 SLOT_FILL_ALLOWANCE=0.3`, `:306 TURN_STEP=1.0`, `:307 TURNS=45`, `:339 SLOT_FILL_SINK=0.1`, `:340 SLOT_FILL_FLOOR=0.1`, `:397 SLOT_CLEARANCE=0.05`, `:514 GROUP_FORMAT=2`, `:515 GROUP_SUFFIX='.slotgroups.json'`, `:519 GROUP_PAIRS=((342,0),(346,0),(50013,0),(50013,1))`, `:523 GROUP_TEMPLATE='VisualObjectEditor'`, `:524 GROUP_ANCHOR=37676`, `:527 KEEPS_GROUP_2070=(10111,10169,10192)`, `:536 HIDDEN_WHEN_FREE=(346,)` |
| `islandterrain.pyc` | Terrain of a built island: heights, coarse height map, stored LOD meshes, height and tint pages and their deltas. | `with_skirts` (36), `_node_mesh` (93), `page_up2` (144), `page_delta` (171), `page_error` (193), `smooth_sample` (210), `coarse_weight` (228), `page_ground_sampler` (242), `set_i16` (266), `bilinear` (273), `replace_dds_pixels` (292), `set_bytes` (303), `TerrainMixin` (312) | CONV | `:17 FINE_PAGE_LEVELS=2`, `:18 PAGE_ERROR=0.0`, `:19 HEIGHT_PAGE_FINEST=0`, `:23 PAGE_FLAT_NEAR=1.0`, `:24 PAGE_FLAT_FADE=3.0`, `:25 LOD_MESH_CELLS=64`, `:33 SKIRT_DROP=0.64`, `:138 PAGE_TAPS` (4-tap Catmull-Rom weights) |
| `islandview.pyc` | Offline preview and checks for 117 islands: `Files` resolves mod-folder-then-game; `IslandView` composites material maps, weights, albedo, hill shading, LOD and the check list. | `Files` (29), `IslandView` (82) with 59 methods (`texture` 136, `material_maps` 158, `coverage` 167, `weights` 178, `albedo` 195, `shaded` 219, `check_*` 300-700), `render_all` (728) | **1800 / 3D** | `:77 PAGE_AGREE=0.05`, `:79 BRIDGE_MAX=16` |
| `islandwater.pyc` | Water of a built island: lakes carved from 2070 outlines, river/lake/coast spline editor objects cloned from vanilla, sea shading maps. | `Spline` (28), `lake_network` (37), `last_serial` (48), `next_serial` (60), `fill_spline` (76), `WaterMixin` (113) | CONV | `:19 LAKE_DEPTH=0.4`, `:20 LAKE_RIM=0.1`, `:24 WATER_DEPTH_FULL=5.2`, `:25 SHORE_MASK_FULL=12.0` |
| `materialorder.pyc` | Draw order when materials from different games share one material set: brought-in materials go where their family ranks (water, sand, soil/grass, rock). | `family` (40), `merged_order` (47), `ranks` (61) | **3D** (`IslandEditor.materials`) / CONV | `:16 FAMILY_WORDS` (20 stem→family pairs, e.g. `('gras','grass')`, `('mountain','rock')`) |
| `objects2070.pyc` | 2070's island objects: asset types, converted models, and the maths of placing one (direction ×4096, quaternions copied). | `ObjectType` (37), `read_types` (45), `type_named` (60), `is_decor` (65), `pick_variation` (71), `render_flags` (82), `model_complete` (88), `mesh_of` (110), `placed_quat` (126), `rotate` (133), `prop_turn` (142), `object_turn` (148) | CONV | `:21 ASSETS_2070='data/config/game/assets.xml'`, `:23 TREE_TEMPLATE='Tree'`, `:34 UNDERWATER_DECOR='/underwater'` |
| `riverbanks.pyc` | The ground under a converted island's rivers: beds raised over the sea, channels carved or ribbons cleared and rimmed, banks levelled/softened, plus the "no pools" check. | `river_cover` (71), `rivers_cover` (87), `river_nearest` (97), `ribbon_rivers` (123), `river_bank_wet` (131), `soften_straight_banks` (144), `RiverBanksMixin` (187) | CONV (+ `slotcheck`) | `:21 RIVER_BED_MIN=0.05`, `:23 RIVER_SEA_BED=0.05`, `:29 RIVER_DEPTH=0.25`, `:30 RIVER_DEPTH_PER_WIDTH=0.06`, `:31 RIVER_DEPTH_MAX=0.6`, `:32 RIVER_BANK=1.0`, `:33 RIVER_CORE=0.55`, `:34 RIVER_RIM=0.05`, `:35 BANK_FLATTEN=1.0`, `:42 RIVER_CLEAR_WIDTH=1.0`, `:43 RIVER_CLEAR_DEPTH=0.25`, `:44 RIVER_BANK_IN=0.75`, `:45 RIVER_EDGE_TUCK=0.1`, `:46 RIVER_BANK_SLOPE=0.6`, `:47 RIVER_BANK_REACH=3.0`, `:48 RIVER_BLOCK_TOLERANCE=0.05`, `:49 RIVER_OPEN_SHARE=0.75`, `:50 SLOT_KEEP=4.0`, `:58 BANK_RUN=3`, `:59 BANK_SPREAD=(0.55,0.85)` |
| `rivercourse.pyc` | Where a converted island's rivers run: 2070 river pieces joined into 117 rivers, water levels (pools, falls, rapids), mouths, lake joins, flow speeds, smoothed course. | `is_fall_step` (46), `river_speeds` (61), `smooth_river` (92), `resample_river` (123), `nearest_on_polygon` (150), `into_lakes` (161), `river_mouth` (239), `_join_pieces` (289), `_water_levels` (372), `RiverCourseMixin` (413) | CONV | `:11 RIVER_JOIN=2.5`, `:12 RIVER_STEP=0.25`, `:13 RIVER_STEEP=1.0`, `:14 RIVER_FALL_REACH=3.0`, `:15 RIVER_FAST_REACH=2.0`, `:16 RIVER_FALL_COAST=0.5`, `:17 RIVER_SEA_FALL=0.8`, `:19 RIVER_FALL_LIP=1.5`, `:20 RIVER_SIDE_DROP=0.5`, `:22 RIVER_ESTUARY=6.0`, `:23 RIVER_END_WATER=-0.3`, `:24 RIVER_MOUTH_CUT=-1.0`, `:29 RIVER_MOUTH_REACH=0.5`, `:30 RIVER_MOUTH_SINK=1.5`, `:31 RIVER_MOUTH_WATER=0.1`, `:34 LAKE_INLET=2.0`, `:35 LAKE_WIDEN=1.5`, `:36 LAKE_RISE=0.05`, `:41 RIVER_FLOW=(1,1,1)`, `:42 RIVER_FLOW_STEP=(1,8,1)`, `:43 RIVER_FLOW_RAPID=(1,4,1)` |
| `terrain2070.pyc` | Port 2070's ground textures as one 117 terrain material set: 512² DXT5 diffuse+normal → four 1024² maps per material; header and defaults from the vanilla Roman set. | `GroundTexture` (36), `read_ground_textures` (62), `paint_curve` (96), `convert_texture` (109), `material_style` (224), `texture_scale` (233), `build_material_set` (244), `material_class` (300), `vanilla_materials` (322), `material_colour` (356), `material_draw_order` (396), `island_material_set` (407), `class_share` (423) | CONV | `:25 CACHE='ground'`, `:27 GROUND_TEXTURES='data/config/engine/GroundTextures.xml'`, `:28 ROMAN_SET='data/base/graphics/library/environment/material_sets/roman_materialset_02.xml'`, `:29 OUT_DIR='data/anno2070/terrain'`, `:202 MATERIAL_STYLES` (10 stems → (scale, class)), `:214 DEFAULT_STYLE=(0.6,'None')`, `:217 DEFAULT_TEXTURE_SCALE=4.0`, `:288 MATERIAL_CLASSES`, `:318 VANILLA_SET_DIR='/graphics/library/environment/material_sets/'` |
| `trees2070.pyc` | 2070's trees as 117 tree props: one `Tree` asset per 2070 type, one prop per tree in the `PropGrid`, a stable number per tree in a side table, and a "Trees" decoration menu. | `TreeKind` (42), `tree_types` (65), `guid_of` (70), `convert` (80), `region_trees_xml` (98), `forest_kinds` (111), `tile_pick` (125), `yaw_of` (130), `tree_asset_xml` (139), `asset_modops` (161), `TreeTable` (165), `building_rules` (215), `plan_buildings` (238), `building_modops` (250) | CONV (+ `editsession.tile_pick`) | `:26 TREE_ANCHOR_GUID=27743`, `:27 TREE_COST=10`, `:28 TREE_ICON='data/ui/fhd/base/icon_content/ornaments/icon_3d_tree_roman_lush.png'`, `:29 TABLE_SUFFIX='.trees.json'`, `:30 TABLE_VERSION=1`, `:39 REGION_PLANT_PERCENT=100`, `:108 FOREST_KINDS=6`, `:200 FIXED=4096`, `:201 INFLUENCE_RADIUS=8`, `:202 FARMFIELD_COUNT=1`, `:203 RESOURCE_NEEDED=1000`, `:204 OVERBUILD_FRAME=8192` |

### 3.7 `islands/falls/` (3)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring; names `fallplan`, `fallcompose`, `fallsheet`, `fallsound`, `falllab` — **none shipped**. | — | FMT | — |
| `fallcheck.pyc` | Which waterfalls run through rock: every vertex of a fall's sheet tested against nearby rock meshes by a straight-up ray (odd crossings = inside). | `Scene` (29), `StockPose` (42), `mesh` (69), `placed` (93), `inside` (103), `surface` (146), `is_fall` (189), `is_rock` (194), `check` (199), `rocks_of` (237), `fit` (274) | CONV | `:23 FALL_PIECES=('waterfall_thin','waterfall_mid','waterfall_sheet','waterfall_0')`, `:24 NOT_FALLS=('bttm','bottom','splash')`, `:25 NOT_ROCK=('tree','bush','grass','plant','leaves','waterfall','effect')`, `:26 REACH=8.0`, `:140 CELL=0.5`, `:143 SAMPLES=4`, `:271 STRETCHES=(1.0,1.25,1.5,1.75)` |
| `fallrules.pyc` | The numbers the fall code shares, so placement, the rock test and sheet generation cannot drift apart. Stdlib only. | `rotation` (22) | CONV | `:8 WATERFALL_SINK=0.3`, `:9 WATERFALL_WIDE=3.0`, `:10 CLIP=0.02`, `:11 BURIED=0.6`, `:12 SIDES=(0.0,-0.5,0.5,-1.0,1.0)`, `:13 NARROWER=(1.0,0.85,0.7,0.5)`, `:15 COST_STAND_OFF=0.04`, `:18 LIP_ZONE=0.6`, `:19 FALL_RUN_MAX=0.45` |

### 3.8 `mod/` (9)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: the mod folder, its assets, its GUIDs. | — | FMT | — |
| `asset117.pyc` | 117 assets written by us: from the ground up (template + the values we mean) or cloned from a vanilla one; plus the donor-profile/gap analysis. | `set_value` (17), `build` (35), `clone_asset` (47), `donor_profile` (66), `consensus` (94), `compose` (113), `template_paths` (128), `gaps` (137), `words` (159), `culture` (166), `name` (171), `ground_up` (201), `identity` (213) | CONV | `:79 IDENTITY=('Standard','Text/OasisId')`, `:155 CULTURE='2070'`, `:156 FACTIONS=('Ecos','Tycoons','Techs')`, `:179 NOT_2070` (9 fields 117 must not carry) |
| `guidblock.pyc` | The converter's GUID block, 2,070,000,000–2,070,999,999, with fixed sub-blocks per kind. | `Span` (14), `Family` (50), `family` (133), `fixed` (137), `note_source` (150), `source_of` (158), `asset_name` (162), `name_assets` (174) | CONV | `:47 PREFIX='a2070_'`, `:74 _ASSETS_TABLE` (13 families), `:89 _WORLD_TABLE` (19 families), `:110 _UI_TABLE` (2 families) |
| `guidkeys.pyc` | Allocator keys for assets without a 2070 GUID: crc32 in a key space, collisions resolved and saved with the registry. | `KeyCollision` (17), `KeySpace` (21), `claim` (36), `adopt_names` (45), `adopt` (52), `adopt_registry` (57), `adopt_committed` (69), `text_key` (81) | CONV | — |
| `guidregistry.pyc` | The 2070 key → 117 GUID registries, one per mod, kept stable in `data/guids/`; concurrent runs serialised by a lock file. | `default_registry` (26), `read_names` (38), `GuidAllocator` (53), `_registry_lock` (181) | CONV | `:21 REGISTRY_ENV='ANNO_GUID_REGISTRY_DIR'`, `:22 LOCK_WAIT=30.0`, `:23 LOCK_STALE=120.0` |
| `luadata.pyc` | Python data as a Lua table module — how a 2070 database travels in a mod when 117 has no field for it. | `literal` (33), `module` (57), `_scalar` (63), `element_to_data` (70), `parse_2070_xml` (87), `xml_to_data` (92) | CONV | — |
| `modgen.pyc` | The `convert` ornament mod and every mod's `modinfo.json`. | `OrnamentAsset` (50), `faction_of` (62), `ModSpec` (71), `modinfo` (82), `render_modinfo` (120), `render_ornament` (124), `render_assets_modops` (148), `render_texts_modops` (163), `write_mod` (171) | CONV | `:19 ORNAMENT_ANCHOR_GUID=80629`, `:24 VANILLA_TARGET_CATEGORY_GUID=80954`, `:27 LOAD_AFTER_2070=('anno2070','anno2070-takeover')`, `:28 FACTIONS=('Ecos','Tycoons','Techs','Others')`, `:29 DEFAULT_ICON='…icon_3d_statue_community.png'`, `:30 DEFAULT_CATEGORY_ICON='…icon_3d_construction_category_ornament.png'`, `:31 DEFAULT_COST=100`, `:34 TEXT_LANGUAGES` (12) |
| `modxml.pyc` | Write mod files the 117 loader accepts: a `ModOps` root, well-formed XML; `close_tags` repairs the game's `</>` shorthand. | `close_tags` (16), `modops` (40), `modop` (45) | CONV | — |
| `xmlbuild.pyc` | Small element builders shared by the modules that write assets as XML trees. | `sub` (9), `el` (17), `asset` (26), `items` (37), `item` (45), `add_after` (53), `add_values` (58), `int_text` (63), `plain` (71), `tag_ints` (78) | CONV | — |

### 3.9 `models/` (22)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: one 2070 model and everything hung on it, converted into a 117 mod; `pipeline.convert_cfg` is the entry. Names `ornaments`, `rdmcheck` — not shipped. | — | FMT | — |
| `billboards.pyc` | 2070's leaves: the cards of an `INSTANCING_BBCLUSTER` as geometry for the banner shader (one quad per card, corner offsets in the normal). | `banner_mesh` (50), `read_banner` (89), `leaf_tint` (120), `convert_cluster` (136) | CONV (+ `IslandEditor.banner` for 3D) | `:21 STRIDE=24`, `:25 LEAF_LUMA=77.7`, `:26 LEAF_SHADE_MIN=0.6`, `:27 LEAF_FACTOR_MAX=1.5` |
| `cfg117.pyc` | Anno 117 model configs written from converted parts: MAIN/FILE/MODEL/MATERIAL/CLOTH/LIGHT/PARTICLE/DECAL/SEQUENCE; `*Spec` dataclasses + `render_cfg`. | `MaterialSpec` (63), `AnimationSpec` (89), `ModelSpec` (96), `MotionSpec` (115), `SequenceSpec` (133), `FileSpec` (281), `DecalSpec` (292), `ClothSpec` (301), `LightSpec` (327), `ParticleSpec` (348), `CfgSpec` (367), `render_cfg` (1168), `aabb_from_bounds` (1212) | CONV | `:14-17` render-flag sets (`ORNAMENT` 134349952, `BUILDING` 134350464, `LANDSCAPE` 402785408, `TREE` 131200), `:20 LOD_LEVELS=5`, `:21-23` default height/diffuse/normal maps, shader ids `:24 MODEL=8`, `:25 DECAL=1`, `:26 CUTOUT=5`, `:27 PLANT=22`, `:31 GLASS=6`, `:33 WATER=7`, `:40 BANNER=28`, `:54 FRAME_CYCLE=9`, `:320 CLOTH=0`, `:30 LEAF_SHADOW_ALPHA=0.75`, `:32 GLASS_OPACITY=0.55`, `:34 WATER_COLOR=(0.227451,0.623529,0.647059)`, `:37 WATER_SURFACE_TEX='data/anno2070/graphics/engine/water_surface_diff.dds'`, `:38 WATER_SURFACE_RGBA=(46,88,96,153)`, `:39 DECAL_VERTEX_FORMAT='P3f_N3f_G3f_T2f_T1f_T1f_T1f'`, `:44 PLANT_WIND` (7 keys), `:53 MATERIAL_KINDS=('model','cutout','plant','glass','water','banner','video')`, `:151 IDLE_SEQUENCE_ID=100691457`, `:152 WORK_SEQUENCE_ID=251691777`, `:323 CLOTH_VERTEX_FORMAT='P3f_N3b,T2f'`, `:324 CLOTH_RIPPLE_TEX='…clothripple01_1404.psd'` |
| `cfg2070.pyc` | Parser for 2070 `.cfg`: `<m_Config>` nodes typed by `<m_ConfigType>`; fields `m_`-prefixed, vectors flattened `m_Position.x`. | `config_type` (91), `qmul` (100), `Transform` (112), `Spin` (161), `ColorTransform` (178), `Material` (230), `Animation` (256), `Model` (263), `Cloth` (303), `Effect` (330), `SubFile` (366), `Billboard` (384), `BillboardCluster` (394), `Decal` (438), `Light` (455), `Sequence` (494), `Cfg` (529), `parse_cfg` (592), `parse_cfg_bytes` (628) | CONV | `:19 TEXTURE_FIELDS` (6 map slots), `:27 COLOR_FIELDS` (4), `:28 FLAG_FIELDS` (5), `:37 FILE_KINDS` (6) |
| `cloth.pyc` | 2070 cloth (flags, sails) as 117 cloth: `P3f_T2f_C4c` → `P3f_N3f_G3f_B3f_T2f_C4c` with a tangent frame computed from triangles+UVs. | `ClothConversionError` (31), `ClothMesh` (38), `read_cloth_meshes` (48), `tangent_frames` (92), `cloth_file` (158), `convert_cloth_mesh` (164), `cloth_colour` (175), `painted_banner` (188), `convert_cloth` (209) | CONV | `:27 CLOTH_COLOUR_BOOST=1.25`, `:28 CLOTH_PAINTED_SHARE=0.2` |
| `context.pyc` | What one conversion run remembers: source tree, mod folder, every file converted so far. | `ConversionContext` (21) | CONV | `:18 DATA_PREFIX='data/'` |
| `fc117.pyc` | Feedback config (`.fc`) output: writes a 2070 file as a 117 one over the converted actors; empty file, or a hidden actor for a work sequence. | `ActorRef` (46), `render_empty_fc` (92), `render_actor_fc` (176), `read_groups` (237), `convert_fc` (622) | CONV | `:24 ACTOR_GUID=28635`, `:25 ACTOR_IDLE_SEQUENCE=251690498`, `:27 STATES=(0,1)`, `:38 WALK_SPEED=0.23`, `:39 WALK_CYCLE_MS=1027`, `:41 SPLINE_STEP=0.25`, `:42 FADE_OFFSET=30`, `:43 DUMMY_FLAGS=8` |
| `feedback2070.pyc` | 2070's feedback people and vehicles: residents/workers/carriers/gliders/drones as 117 inhabitant assets over their converted models. | `ActorAsset` (44), `template_of` (55), `pace_of` (66), `FeedbackActors` (82), `render_actor` (169) | CONV | `:27 ACTOR_ANCHOR_GUID=28635`, `:28 BIRD_ANCHOR_GUID=1000142`, `:29 ANIMAL_ANCHOR_GUIDS` (7 names), `:38 FLYING_TEMPLATES` (3), `:39 GROUPS_FILE='data/config/game/feedbackconfigdata.xml'`, `:41 VEHICLE_SPEED=0.3` |
| `ifo117.pyc` | Convert 2070 `.ifo` (hit boxes, blockers, dummies) to 117: fixed point 4096/world unit → `xf/yf/zf/wf`, plus a Transform/Pivot block per box. | `fx` (25), `Box` (32), `Ifo2070` (40), `turn_point` (69), `turn_rotation` (73), `to_sea` (78), `parse_ifo2070` (128), `water_blockers` (174), `render_ifo117` (203), `is_offshore` (240), `is_harbour` (253), `convert_ifo` (258) | CONV | `:18 FIXED=4096.0`, `:56 SEA_TURN=(0,-0.7071067811865476,0,0.7071067811865476)`, `:57 QUAY_HEIGHT=0.0`, `:59 BUILD_HEIGHT_2070=0.7`, `:60 HARBOUR_BASE=0.51`, `:237 OFFSHORE_SHARE=0.95` |
| `materials.pyc` | A 2070 material as a 117 one: shader family, converted maps, player colour, the movie a video screen plays. | `material_kind` (28), `model_player` (49), `material_spec` (55), `decal_material` (113), `convert_video` (131), `screen_movies` (163), `video_station` (170) | CONV | `:17 SHADER_CUTOUT=4`, `:18 SHADER_WATER=(1,3)`, `:19 SHADER_DYE=6`, `:20 SHADER_VIDEO=13` |
| `meshes.pyc` | The meshes of a cfg in the mod: each `.rdm` converted once (native), LOD chain, skinned copy, animations, laid on terrain where ground, split for a single spinning joint. | `MeshConversionError` (34), `write_static_mesh` (46), `write_skinned_mesh` (61), `skinned_bones` (88), `animation_entries` (93), `convert_mesh` (101), `lod_key` (149), `drop_back_faces` (154), `lay_on_terrain` (163), `raised` (181), `convert_skinned_mesh` (189), `animation_path` (235), `skinned_path` (248), `part_path` (261), `spin_parts` (322) | CONV | `:26 MESH_MODES=('native','copy')`, `:27 DEFAULT_MESH_MODE='native'`, `:28 GROUND_LEVEL=0.05`, `:29 GROUND_LIFT=0.03` |
| `particlebake.pyc` | Bake one emitter of a 2070 `.efc` into the particles of a 117 `.rdp`; a looped effect is baked as the steady state of whole cycles. | `BakeError` (33), `Baked` (37), `orientation` (120), `_emitter_matrix` (129), `_intervals` (138), `_births` (148), `_timing` (165), `material_of` (193), `bake` (205) | CONV | `:21 DYNAMIC_WAVE=5`, `:22 ADDITIVE=1`, `:23 MAX_PARTICLES=1500`, `:24 MAX_TICKS=150000`, `:25 BLANK_TICKS=2`, `:26 PADDING_FRAMES=3`, `:28 DEFAULT_PEP_MS=100` |
| `particles117.pyc` | 2070's particle effects in a 117 cfg: each `.efc` emitter baked to an `.rdp` and placed as a `PARTICLE`; what 117 cannot express is counted and left out. | `Emitter` (37), `EffectResult` (52), `fnv1a32` (62), `emitters_of` (81), `bone_hash` (174), `convert_effects` (185), `effect_only_sequences` (258) | CONV | `:31 CACHE='particles'`, `:32 BAKE_MODULES=('models.particlebake','formats.rdp117','models.particles2070')`, `:33 WIND_SCALE=1.0` |
| `particles2070.pyc` | 2070's `.efc` files read into curves and settings (7 effect kinds, knot curves in hex-indexed tags). | `Knot` (23), `Curve` (29), `Effect` (66), `parse_efc` (137) | CONV | — |
| `pipeline.pyc` | One 2070 cfg as a 117 one, with its info and feedback files: `convert_cfg` runs the stages over a shared `_Build`. | `Growth` (32), `CfgRequest` (41), `_Build` (58), `convert_cfg` (91), `_convert_models` (226), `_convert_sequences` (377), `_convert_files` (487), `_convert_decals` (566), `_convert_lights` (586), `_write_ifo` (646), `_write_fc` (667), `_harbour_ifo` (694), `_to_sea` (708), `_turned` (723) | CONV | `:23 ACTOR_SUFFIX='_actor'`, `:25 LOSSY_TRANSFORMS` (3), `:26 CONVERTED_PARTS` (5), `:27 OPEN_SHELL_MIN=0.02`, `:28 GROWTH_STAGES=5`, `:29 MAX_DEPTH=8` |
| `rdmfix.pyc` | Edits and reads of converted 117 `.rdm` by raw layout: bounds, shifts, surfaces, shells, flat-mesh subdivision. | `meta_size` (30), `bounds` (56), `stored_box` (71), `write_bounds` (80), `shift_vertices` (96), `surface` (119), `open_share` (163), `drop_back_faces` (201), `_flat_mesh` (269), `subdivide_flat` (304) | CONV | `:26 META_SIZE_NEW=92`, `:27 BOX_INSERT_AT=28`, `:150 BACK_FACE_GRID=0.001`, `:246 GROUND_EDGE=0.36` |
| `rdmnative.pyc` | Native 2070 → 117 mesh conversion (static, skinned, skeletons, animations), every vertex element copied byte for byte; `Notes` records what was filled/approximated/dropped. | `NativeError` (33), `Notes` (37), `Converted` (51), `static_format` (62), `_mesh_data` (170), `convert_static` (228), `merge_skeletons` (252), `file_bones` (277), `convert_skinned` (286), `pick_animation` (320), `convert_animation` (327), `bones_of` (354), `animation_count` (363) | CONV | `:21 SKINNED_FORMAT='P4h_N4b_G4b_B4b_T2h_I4b_W4b'`, `:22 STATIC_FORMAT='P4h_N4b_G4b_B4b_T2h'`, `:23 MAX_JOINTS=256` |
| `shader117.pyc` | Shaders a mod adds in 117's free "Tech Artist" slots (ShaderID 28): 2070's banner leaves, the game's own footer with a turn added. | `banner_fx` (177), `write_banner` (202), `remove_banner` (211) | CONV | `:17 BANNER_FX='data/shaders/fx/model_tech_artist_example.fx'`, `:18 FOOTER='data/shaders/include/model_tech_artist_footer.fxh'`, `:19 BANNER_UNIT=4.0`, `:20 BANNER_CUTOFF=0.35`, `:21 BANNER_AO=0.2`, `:22 BANNER_ALBEDO=0.4`, `:23 BANNER_SHADOW_PUSH=2.0`, `:24 BANNER_FLATTEN=0.85`, `:25 BANNER_FRONT=2.0`, `:26 STALE=(…tech_artist_02.fx, …tech_artist_02.fxm)`, `:31 PIXEL`, `:102 CAMERA_AXES`, `:105 SUN_AXES`, `:110 TURN`, `:118/122/126 SWAY_*`, `:133 FACING` |
| `spin2070.pyc` | A 2070 skeleton animation that only turns one joint about a fixed axis → 117's spin transformer, with the mesh split into turning and standing parts. | `Spin` (29), `read_joints` (40), `read_tracks` (46), `find_spin` (78), `subtree` (124), `_first_mesh` (157), `vertex_bones` (166), `positions` (190), `split_mesh` (196) | CONV | `:22 AXIS_TOLERANCE=0.001`, `:23 STILL=0.0001`, `:24 LINEAR=0.02` |
| `texturerefs.pyc` | The 117 texture references of a cfg's materials: names (`<stem>.psd` in the cfg, `<stem>_0.dds` on disk), decal crops, dye masks, metal maps. | `convert_texture` (21), `convert_particle_texture` (46), `convert_decal_texture` (73), `_crop_png` (108), `convert_dye_mask` (125), `synth_metal` (154), `leaf_mean` (173) | CONV | `:18 FULL_TEXCOORDS=(0.0,0.0,1.0,1.0)` |
| `textures.pyc` | The texconv layer: DDS→PNG and PNG→BC7 DDS, the maps 117's PBR shader wants, 117's own texture formats. | `TextureConversionError` (21), `dds_to_png` (25), `png_to_bc7` (71), `synthesize_metal_png` (109), `dye_mask_png` (127), `painted_share` (145), `write_solid_dds` (165), `dds_info` (184), `bc7_like` (192), `format_problem` (210), `convert_dds` (219) | CONV (+ `IslandEditor.texture_png` uses `dds_to_png`) | `:18 ALIAS_CACHE='dds2bc7'`, `:38 GPU_TIMEOUT=30.0`, `:44 MIP_ARGS=('-m','0','-sepalpha')`, `:162 DXGI_R8G8B8A8_UNORM=28`, `:180 DXGI_BC7=98`, `:181 DXGI_BC7_SRGB=99` |
| `videos2070.pyc` | 2070's video screens (shader 13) as flipbooks of the bound movies, played by the Frame Cycle shader; needs ffmpeg. | `Atlas` (33), `movies_by_cfg` (42), `screen_index` (64), `screen_movie` (70), `channel_movies` (78), `station_movies` (91), `inventory` (110), `grid` (133), `plan` (145), `atlas` (154) | CONV | `:20 ASSETS_XML='data/config/game/assets.xml'`, `:21 FEATURE_FILES` (3 globs), `:26 CELL=256`, `:27 MAX_SIDE=16` |

### 3.10 `othergames/` (5)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: the other games the editor opens, read-only. | — | FMT | — |
| `installs.pyc` | How an install is told apart, its engine generation, archives in override order, island folders, which editor opens it. | `family` (45), `Game` (49), `GAMES`, `detect` (124), `islands` (137) | **1800** (`App._open_other` line 542) | `GAMES` at lines 80-124: the four `Game(...)` calls of §1; `OLD='old'`, `NEW='new'` at `:42` |
| `isd1701.pyc` | Anno 1701 islands (`.isd` terrain/objects, `.isc` header): the old family's dialect of the tag tree. | `Line1701` (47), `Texture1701` (59), `Island1701` (70), `palette` (239), `Tree1701` (276), `source_tree` (291), `islands` (296), `load` (301) | unreachable path: imported by `installs` at module level, but `editor='isd1701'` is never selected by the shipped exe | `:21 TILE=32.0`, `:22 FIXED=4096.0`, `:23 ISLAND_PREFIX='data/levels/islands/'` |
| `island1800.pyc` | An 1800 `.a7m` read into what the 117 editor works on: 1800 is 117's island format one generation earlier (same managers, schema, grids); differences handled in `Island1800`. | `GameFiles` (35), `Island1800` (60; `material_maps`, `heights`, `game_heights`, `active_rect`, `size_class`, `objects`, `asset_details`, `asset_models`, `prop_parts`), `IslandFile1800` (200) | **1800** | `:28 DEFAULT_MATERIAL_SET='data/config/engine/material_sets/terra_01.xml'`, `:29 OBJECT_GROUPS=('GameObject','EditorObject','NaturePreset','Prop')`, `:31 SIZE_CLASSES=(('Small',192),('Medium',272),('Large',384))` |
| `session2205.pyc` | Anno 2205 maps (`.a6m`): a whole 1024-tile session, map info inside the archive; `Assets2205` reads 2205 asset files. | `Session2205` (35), `_composite` (114), `_object` (144), `Assets2205` (165) | unreachable path: `A6mViewer` only, and the launcher always passes `anno1800` | `:22 OBJECT_GROUPS=('GameObject','EditorObject','NaturePreset')`, `:23 FIXED=4096`, `:24 ID_BLOCK=4`, `:25 BAND=256`, `:26 ASSETS='data/config/game/asset/assets.xml'`, `:27 TEMPLATES='data/config/game/asset/templates.xml'` |

### 3.11 `sources/` (8)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: the two installed games as the converter reads them. Names `survey` — not shipped. | — | FMT | — |
| `anno117.pyc` | The installed 117 as the converters read it: `<Asset>` blocks by GUID, any file of the install. | `Anno117Assets` (18), `game_build` (64), `Anno117Files` (76) | CONV | `:14 ASSETS_XML_PATH='data/base/config/export/assets.xml'`, `:15 TEMPLATES_XML_PATH='data/base/config/export/templates.xml'`, `:61 ARCHIVE_INDEX_SUBDIR='index117'` |
| `assetdb.pyc` | Typed model of the ToolOne asset database used by 2070. | `Asset` (72), `Template` (117), `ValueDef` (125), `PropertyDef` (132), `AssetDatabase` (142) | CONV | — |
| `balancingfiles.pyc` | 2070's balancing files and one way to read them; a missing or broken file is said, never skipped silently. | `say` (14), `read_texts` (22), `load` (37) | CONV | `:8 BASE='data/config/game/properties.xml'`, `:9 ADDON='addondata/config/balancing/addon_01_assets.xml'`, `:11 OPTIONAL='addondata/'` |
| `icons2070.pyc` | 2070 build-menu icons: `icons.xml` GUID → (file id, index), `iconfilemap.xml` → atlas and tile size; atlas shipped as `_0.dds`. | `IconAtlas` (23), `IconRef` (31), `IconTable` (37), `export_icon` (129) | CONV | `:19 ICONS_FILE='data/config/game/icons.xml'`, `:20 ICON_FILE_MAP='data/config/gui/iconfilemap.xml'` |
| `loca2070.pyc` | 2070 localisation: UTF-16 `GUID=text` files under `data/loca/<lang>/txt/`; text GUIDs share the asset GUID space. | `decode_text_file` (16), `parse_guid_text` (27), `resolve_references` (46), `load_texts` (68) | CONV | `:65 DEVELOPER_TEXT_FILES=('test.txt',)` |
| `overlay.pyc` | A 2070 install as the game sees it: `data0..5`, language pack, `patch1..8`, `exedata`, add-on, `patch9`, later archive replaces earlier path by path. | `Archive` (40), `classify_archive` (60), `normalize` (81), `cache_base` (90), `default_cache_dir` (100), `SourceTree` (107) | CONV | `:36 TEXTURE_EXTENSIONS=('.dds','.png','.jpg')`, `:37 CACHE_ENV_VAR='ANNO2070_CACHE'` |
| `toolone.pyc` | Parsers for the ToolOne XML exports (assets, templates, properties), same shapes in 2070 and 117. | `RepeatedList` (27), `iter_assets` (86), `resolve_inheritance` (120), `apply_template_defaults` (156), `load_assets_file` (168), `iter_templates` (173), `iter_properties` (183), `load_database` (206) | CONV | `:18 ASSET_FILE_PATTERNS` (3 globs), `:23 TEMPLATE_FILE='data/config/game/templates.xml'`, `:24 PROPERTY_FILE='data/config/game/properties.xml'` |

### 3.12 `systems/` (4)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: 2070's gameplay systems as 117 data; names 20 modules, **3 shipped** (`population`, `deposits2070`, `randommap2070`). | — | FMT | — |
| `deposits2070.pyc` | 2070's exhausted deposits in 117: a buff with an infolayer and −100 % productivity, two notifications, texts in 7 languages. | `Deposit` (69), `DepositsSpec` (97), `text_part` (135), `texts_for` (141), `plan` (170), `load_languages` (203), `render_modops` (228) | CONV (imported by `ui.statusicons2070`) | `:36 TOOLTIP_EXHAUSTED=11800069`, `:37 SYMBOL_CFG='data/graphics/ui/symbols/exclamation_mark_red.cfg'`, `:38 WARNING_ICON=2600017`, `:39 FALLBACK_CFG='…/infolayer_production_paused.cfg'`, `:40 LOW_THRESHOLD=100`, `:42 DEPOSIT_NAMES` (8 ores), `:53 LANGUAGES_2070` (7), `:62 AREA_NAME='{NotificationContext:GetValue("Area").Area.CityName}'`, `:66 INFOLAYER_CONFIG=140695` |
| `population.pyc` | Own populations for converted 2070 houses: a level per faction tier, its needs from 2070 balancing, four shared public needs; no workforce. | `Balancing` (40), `parse_balancing` (85), `load_balancing` (129), `PopulationLevelSpec` (141), `NeedSpec` (152), `ServiceSpec` (162), `GroupSpec` (172), `PopulationSpec` (183), `HouseNeeds` (193), `NeedTable` (203), `hash_key` (351), `render_population_modops` (447) | CONV (imported by `island117edit`) | `:25 ROMAN_GROUP_GUID=1494`, `:26 UI_POPULATION_GUID=32744`, `:27 NEED_PRODUCT_LIST_GUIDS=(28752,37670)`, `:28 FACTION_ORDER=('Ecos','Tycoons','Techs')`, `:29-33` Roman need/buff/effect GUIDs, `:34 CATEGORY_MAP={'Food':'Food','Drink':'Fashion','Lifestyle':'Household'}`, `:35 PUBLIC_CATEGORIES` (4), `:36 RATE_DIVISOR=40000.0`, `:360 SERVICE_CATEGORY='-6914369542672157320'`, `:361 NEED_POPULATION={'goods':'2','public':'1'}` |
| `randommap2070.pyc` | 2070 island resources: crops/ores per island kind and setting, names and order, what a product draws on, slot kind and amount; written as 117 `Fertility` assets + a Lua table. | `ResourceSet` (42), `RandomMapDatabase` (77), `parse` (182), `read` (212), `MappedSet` (226), `mapped_sets` (235), `vanilla_sets_to_move` (254), `fertility_asset_xml` (269), `fertility_assets` (289), `lua_data` (307), `deposits` (325) | CONV | `:18 PATHS` (2 files), `:19 PROPERTIES`, `:20 DATASETS`, `:26 AMOUNT_117={'Plenty':'High','Medium':'Medium','Spare':'Low'}`, `:27 WILDCARD='Wildcard'`, `:37 SET_PREFIX='Fertility Set 2070 '`, `:38 UNLIMITED=-1`, `:39 LODE_SIZES=('Small','Medium','Large','XL','Continental')` |

### 3.13 `ui/` (2)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: 2070's UI on 117's HUD; names `ui2070build`, `uipanel`, `infobar2070`, `objectmenus2070`, `uipanels2070`, `menubar2070`, `dialogs2070`, `gui2070`, `hud117`, `panelwriter`, `uikit117`, `uipictures`, `uibindings`, `infotips117` … — **1 shipped**. | — | FMT | — |
| `statusicons2070.pyc` | 2070's status and slot markers on 117's info layer: where the two mean the same the 117 asset gets 2070's symbol; states 117 lacks become ready-made icons + a buff for the helper DLL. | `Gap` (110), `slot_marker_guid` (175), `State` (184), `read_states` (192), `Icon117` (209), `read_icons` (216), `Row` (232), `classify` (242), `disposition` (274), `symbol_spin` (323), `symbol_distance_scale` (334), `render_marker` (344), `render_ifo` (396), `Writer` (406), `NewMarker` (549), `StatusMarkers` (599), `build` (701), `add_to_sweep` (748) | CONV (imported by `islandslots` at module level) | `:42 TEMPLATE_CFG='data/base/graphics/ui/infolayer3d/fire_icident.cfg'`, `:43 ANCHOR_ICON=500297`, `:44 MARKER_HEIGHT=0.7`, `:45 MARKER_SIZE=0.9`, `:46 UPRIGHT_ALIGNMENT=0`, `:47 DISTANCE_SCALE_FIELDS`, `:48 CENTRE_MIN=0.002`, `:49 STATUS_DIR='graphics/ui/status'`, `:50 ICON_DIR='ui/status'`, `:85 KEPT_WHY` (8 groups), `:97 SLOT_STATES` (9), `:164 NOTIFICATION_ICONS` (6), `:172 ICON_SCALE=4`, `:261 COVERED_BY` (9) |

### 3.14 `world/` (2)

| file | purpose | key API | used by | notable constants |
|---|---|---|---|---|
| `__init__.pyc` | Index docstring: the 2070 world on 117's map (takeover mod etc.); names `takeover`, `province`, `sweepmenus`, `sweepsetup`, `landcombat`, `godmode`, `viewdistance`, `sectors2070` — none shipped; only `sweep` is. | — | FMT | — |
| `sweep.pyc` | The takeover sweep's building blocks: asset index, the ModOp forms, and records counting what each group did. "Nothing here reads a file." | `tokens` (19), `strip_roman` (24), `merge_op` (32), `remove_op` (40), `replace_op` (44), `append_ops` (48), `GameBuild` (57), `AssetIndex` (72), `Group` (144), `Sweep` (162), `region_group` (212) | CONV (imported by `ui.statusicons2070`) | `:16 BASE_CHAIN_LIMIT=12` |

---

## 4. The top 40 functions that matter for our viewer

"Ours" = the DX12 island viewer in this repo. "Why it matters" says what the reference tool
proves or does that we can use (or must not copy). Address-free: the evidence is
`module.py:line` of the code object in the shipped pyc.

| # | module.codeobject | what it does | why it matters | evidence |
|---|---|---|---|---|
| 1 | `workbench.run` | Creates the QApplication/`MainWindow`, opens the island, optional smoke report, enters the Qt loop | The only entry point; tells us the shipped exe is a GUI that opens exactly one game | `workbench.py:550`; `launcher.py:14` |
| 2 | `workbench.MainWindow.open` | `_load((kind, name), lambda: app.open(kind, name))` | The island-open transaction, incl. "close the open one first, asking to save" | `workbench.py:388`, docstring `:389`, call `:391` |
| 3 | `workbench.MainWindow._load` | The open transaction: already-open check, `close_island()`, `opener()`, `IslandDoc`, `_attach`; exceptions become a `QMessageBox` warning | Shows exactly where a failed island load is caught and surfaced — the analogue of our loader's error path | `workbench.py:397` |
| 4 | `editorapp.App.open` | Dispatch on island kind; raises for kinds the app does not serve | Proves which island kinds the exe can open at all | `editorapp.py:467` |
| 5 | `editorapp.App._open_other` | Builds the viewer for another game, keyed by `installs.Game.editor` | The exact 1800 entry; shows the 5-arg viewer constructor `(game, tree, path, cache, edits)` | `editorapp.py:539`; call at `:549` |
| 6 | `editorapp.viewer_class` | `'a7m'/'a6m' → a7mviewer`, else `gameviewers.VIEWERS` (module absent) | Explains why the 1800 path works and every other game's path cannot | `editorapp.py:44-53` |
| 7 | `othergames.installs.GAMES` | The four `Game(...)` records (gen, exe, island dirs, suffix, editor) | The authoritative table of what "anno1800" means to this tool | `installs.py:80-124` |
| 8 | `a7mviewer.A7mViewer` | 1800 island in the 117 editor's shape: heights, ground from material maps, rivers, props, objects, markers | The reference implementation of "read an 1800 `.a7m` into an editable island" — the closest analogue to our loader | `a7mviewer.py:23`; `FINE_MAX=512`, `EDITABLE`, `CACHE_FORMAT=b'3'` |
| 9 | `othergames.island1800.Island1800` | `islandview.IslandView` subclass for 1800: material maps from `rd3d.data`, default material set, 2 texels/tile | Names the three concrete format differences between 1800 and 117 islands | `island1800.py:60`; consts `:28-31` |
| 10 | `othergames.island1800.IslandFile1800` | Writes an edited 1800 island back in the layout it was read in | Round-trip writer = the proof that the reader is understood | `island1800.py:200` |
| 11 | `islands.islandview.Files` | Resolves a file: mod folder first, then the game archives | The precedence rule a viewer must reproduce or explicitly not have | `islandview.py:29` |
| 12 | `islands.islandview.IslandView.material_maps` | Material IDs → per-material maps out of the packed material bytes | Directly comparable with our material-ID space work | `islandview.py:158` |
| 13 | `islands.islandview.IslandView.weights` / `coverage` | Per-tile weights and coverage per material | The ground-weight semantics our terrain splat must match | `islandview.py:178` / `:167` |
| 14 | `islands.islandview.IslandView.albedo` / `shaded` | Composites material diffuse textures; hill-shades from the heightmap | The reference's own top-down composite — a cross-check for the material data, not a render path: our viewer has no CPU albedo atlas and splats per pixel in the shader | `islandview.py:195` / `:219` |
| 15 | `formats.filedb.read` | Reads all three FileDB layouts, telling them apart by the tail | 1800 ships all three layouts; a single-layout reader will fail on some islands | `filedb.py:126`; `MAGIC=-3`, `MAGIC_V2=-2` |
| 16 | `formats.filedb.write` | Writes the layout it is given | Needed for any edit-and-save feature | `filedb.py:182` |
| 17 | `formats.rda.RdaArchive` | RDA V2.0/V2.2/V1.1 reader with the LCG keystream | The archive layer under every asset we read | `rda.py:162`; `_LCG_MUL=214013`, `_LCG_INC=2531011` |
| 18 | `formats.rdmread.read_rdm` | Whole `.rdm`: meshes, materials, skeletons, animations, extra streams, both byte orders | Our mesh reader's completeness reference | `rdmread.py:349` |
| 19 | `formats.rdmglb.rdm_to_glb` | `.rdm` → binary glTF at stored pose, unit normals, first UV set, no skin/materials | Proves the mesh→GPU path can be done without re-deriving the format | `rdmglb.py:43` |
| 20 | `formats.rdmio.mesh_blocks` | Vertex/index buffer offsets at fixed header positions | Fast path for patching a mesh in place | `rdmio.py:39`; `HEADER1_OFFSET=28`, `VERTEX_POINTER_INDEX=3` |
| 21 | `editor.islandeditor.model_parts` | A cfg resolved into parts (nested configs included), each with transform/visibility | The cfg→draw-list resolver; our scene graph needs the same nesting rules | `islandeditor.py:125` |
| 22 | `editor.islandeditor.IslandEditor.mesh_glb` | Per-part GLB, cached | Where converted meshes come from and how they are cached | `islandeditor.py:591` |
| 23 | `editor.islandeditor.IslandEditor.texture_png` | Per-material PNG via texconv, cached | Texture path incl. the external tool dependency | `islandeditor.py:608` |
| 24 | `editor.islandeditor.IslandEditor.ground` / `ground_weights` | Ground layers and weights for the 3D view | Same data as #12/#13, in the editor's own shape | `islandeditor.py:433` |
| 25 | `editor.islandeditor.IslandEditor.game_heights` | Near-camera heights as the game draws them | The "game view" height source (see #26) | `islandeditor.py:491` |
| 26 | `islands.gameterrain.near_heights` | Coarse heightmap + rebuilt height-page delta, clamped to 1 world unit | Reproduces the engine's near-terrain from `.ctt` pages, not the heightmap — exactly the parity trap we must not skip | `gameterrain.py:57`; `rebuild_page` `:28`; `PAGE_TEXELS=528`, `PAGE_BORDER=8` |
| 27 | `islands.gamelook.read_lut` / `look` | Decodes the 32³ HDR grade cube named by the island's ambient; returns sun/SH/sky/exposure | The LUT half is shipped data (`<LUTTexturePath>`); the sun/SH/sky/exposure constants beside it are marked "inferred" in the module's own docstring. `gamelook.water` reads the same document's `<Water>` block | `gamelook.py:50` / `:84`; `LUT_SIZE=32`, `EXPOSURE=0.55` |
| 28 | `editor.desktop.desktoprender.Renderer.render` | The frame: terrain, ground, models, water, overlays, then the finish | The pass order to compare our renderer against | `desktoprender.py:682` |
| 29 | `editor.desktop.desktoprender.Renderer._shadow_pass` | Sun shadow map at 2048² | Shadow parameters (`SHADOW_SIZE=2048`) | `desktoprender.py:641`; `:39` |
| 30 | `editor.desktop.desktoprender.Renderer._draw_water_game` | Two-pass water: absorption/scattering + reflection/specular, GGX, depth from the height texture | A concrete water model with every uniform named — the best reference we have for the sea | `desktoprender.py:926`; shader `desktopshaders.py:320` |
| 31 | `editor.desktop.desktoprender.Renderer._lut` | Uploads the grade cube and sets `finish`/`exposure`/`mood` | Where the three finishes are selected | `desktoprender.py:782` |
| 32 | `editor.desktop.desktoprender.Renderer.pick` | Renders instance IDs into a 24-bit target and reads the pixel back | Picking without CPU geometry — useful for our editor | `desktoprender.py:1037`; `desktopshaders.py:227` |
| 33 | `editor.desktop.desktopshaders.FINAL_FS` | Three finishes: editor ACES (three.js), game grade cube + ACES, 2070 Uncharted-2 + mood | Shows that "the game's look" is a grade, not the scene shader | `desktopshaders.py:378` |
| 34 | `editor.desktop.desktopcamera.ground_hit` | Ray through a pixel → terrain hit | Input mapping reference | `desktopcamera.py:115` |
| 35 | `editor.desktop.desktopgeometry.terrain_vertices` / `terrain_indices` | Terrain grid built from the editor's heights, x mirrored | The exact vertex layout/order the reference draws | `desktopgeometry.py:11` / `:28` |
| 36 | `editor.desktop.desktopmodels.instance_matrices` | Per-object instance matrices composed in Anno space, mirrored once at the end | The transform convention (mirror x at the end) that everything else assumes | `desktopmodels.py:55`; `mirror` `:48` |
| 37 | `editor.editsession.EditSession.begin_height` / `height_to` / `end_height` | Height brush as a recorded, undoable operation | The edit-operation granularity a viewer/editor needs | `editsession.py:505`, `:516`, `:551` |
| 38 | `editor.editsession.EditSession.save` | Writes the edit file (`islandedits` format) | The on-disk edit contract the converter applies | `editsession.py:943`; `islandedits.py:56` |
| 39 | `editor.slotcheck.check` | River-slot bank test against the build plateau/grid | The only "game rule" check in the editor; thresholds are explicit | `slotcheck.py:20`; `BUILD_GRID_MIN=100`, `PLATEAU_STEP=0.05` |
| 40 | `islands.materialorder.merged_order` | Draw order when materials of several games share a set | Solves the ordering question our material-ID work keeps hitting | `materialorder.py:47`; `family` `:40`, `FAMILY_WORDS` `:16` |

### 4.1 The renderer's program table (from `Renderer.__init__`)

`desktoprender.py:122` compiles **13** programs with these keys:
`terrain`, `model`, `banner`, `depth_model`, `depth_banner`, `pick_model`, `pick_banner`, `flat`,
`sky`, `water`, `water_game`, `final`, `overlay` (+ the GLSL strings from `desktopshaders`).
Evidence: `Renderer.__init__` consts
`['terrain', ('vertex_shader','fragment_shader'), 'model', 'banner', 'depth_model', 'depth_banner', 'pick_model', 'pick_banner', 'flat', 'sky', 'water', 'water_game', 'final', 'overlay', None, True, ('structure','heights','water'), False, 'u1', ('dtype',), 'NEAREST', 9728, 'f4', '<=', 'ids', 'layers', 'size', 'coverage', 'alpha2070', 'albedo', 'ground', ('sky','final'), (1,1), (128,128,128,255), (1,1,1), (2,2,2)]`.

### 4.2 The 3D view's tool set

`desktopview.py:27` `TOOLS = ('select','height','paint','water','forest','place')`,
`:28` `BRUSHES = ('height','paint','forest')`, `:29 CLICK = 4` (a press→release whose
`QPoint.manhattanLength()` is ≤ 4 counts as a click), `:30 IDLE_MS = 66` (the interval of the
`QTimer(self, IDLE_MS, self._tick)` that drives draw-on-demand). Surface format: OpenGL 3.3 core,
24-bit depth, set **before** `QApplication` exists (`desktopview.py:35-38`).

### 4.3 Constants that are *typed in*, not read from a shipped file — flag, do not copy

These are the reference tool's own numbers. Under this repo's first rule (`AGENTS.md`, "No
hardcoded content. Read the shipped data.") they are **the reference preview's behaviour, not game
data**: if our viewer ever uses one, it must be labelled as the reference's default and reported,
never presented as a shipped value. They are exactly the class of literal that rule forbids
adopting as evidence about Anno.

- `desktoprender.py:42` `SUN_EDITOR = normalize((120.0, 200.0, -80.0))` — the *editor's* sun.
- `desktoprender.py:43` `LOOK2070 = {'sun': (1.507,1.235,1.021), 'ambient': (0.612,0.772,0.788),
  'elevation': 47.9, 'zenith': (0.246,0.464,0.594), 'horizon': (0.672,1.301,1.483),
  'fall_off': 9.792, 'mood': (0.877,0.867,0.819,0.2)}` — the whole "2070 look".
- `desktoprender.py:28` `MARKER_COLORS = {'PositionMarker':16732067,'AudioSpots':5231103,
  'Herd':12946234,'Flock':3833285,'DummySequenceAsset':12931071,'StaticBlockingObject':16734774,
  'FeedbackGridModifier':16765503,'MapExitBlocker':10132122}` — packed marker colours per editor
  asset kind.
- `gamelook.py:22-38` (`SUN_ELEVATION`, `SUN_DIFFUSE`, `SKY_ZENITH`, `SKY_HORIZON`,
  `SKY_SH`, `AMBIENT_FACTOR`, `EXPOSURE`) — the module docstring itself says these are
  "inferred, not measured in game". `RIVER` (`:101`) is likewise a hand-set water preset.
- `desktopmodels.py:22` `BANNER_ALBEDO = 0.55` and `desktoprender.py:40` `DEEP=(0.004,0.018,0.03)`
  — renderer taste values.

By contrast, `gamelook.lut_path`/`read_lut` **do** read shipped data
(`data/base/config/engine/ambientsettings/` → `LUTTexturePath` → the EXR cube), and
`gameterrain.near_heights` reads the shipped `.ctt` height pages. Those two are the parts worth
mining.

---

## 5. Dead or unreachable in the shipped entry point

Three separate questions, three separate answers. The method is stated with each so the absence
claim can be checked.

### 5.1 Import reachability: **no module is import-dead**

Scan: every `IMPORT_NAME`/`IMPORT_FROM`/`IMPORT_STAR` in all 114 modules (4,389 code objects),
relative levels resolved against the package, fromlist entries expanded to sub-modules; BFS from
`launcher`.

Result: **111 of the 113 package modules are reached by name** (plus `launcher`, i.e. 112 of the
114 files). The two not named by any import are
`anno2070_to_117/__init__` and `anno2070_to_117/world/__init__`; both still execute, because
importing any sub-module runs its package initialisers (`anno2070_to_117.world.sweep` is imported at
module level by `ui.statusicons2070`, which `islands.islandslots.slot_asset_xml` imports inside the
function, `islandslots.py:658`). So the package has
**no unreachable module**; the interesting dead code is at the *path* and *name* level, below.

### 5.2 Unreachable from the shipped entry point (proven by the argument, not by the import graph)

`launcher.py:7` fixes `GAMES = ('anno1800',)`, and `workbench.run` branches on
`if island and games` **before** `elif island` (`workbench.py:570-573`). Therefore, from the
shipped exe:

| code path | why it cannot run | evidence |
|---|---|---|
| `MainWindow.open_file` / `App.open_path` (the generic "island file + mod + edits" mode) | needs `games` falsy; launcher always passes a 1-tuple | `workbench.py:572`, `launcher.py:7,14`; `App.open_path` at `editorapp.py:489` |
| `--mod`, `--edits` arguments | only consumed by that branch | `launcher.py:10-11` vs `workbench.py:573` |
| `App._open2070` (kind `'anno2070'`), `island2070edit` | `kind` is always `'anno1800'` | `editorapp.py:474-475`; `_open2070` at `:519` |
| `App._open117` via `'anno117'` / `'built'` | same | `editorapp.py:478-487` |
| `viewer_class` → `gameviewers.VIEWERS`, `a7mviewer.A6mViewer`, `othergames.session2205`, `othergames.isd1701` | those branches need `kind` ≠ `anno1800` | `editorapp.py:51`; `installs.py` records for 1404/1701/2205 |
| every `CONV`-tagged module's *build* work (`islands.*`, `models.*`, `mod.*`, `systems.*`, `ui.*`, `world.*`, `sources.*`, `infra.*`) | imported at startup, executed only from `App.build`/`build117`/`build1800`/`build2070` (background `Job`s) | `editorapp.py:568` (`build`), `:600`, `:616`, `:639` |

This is not "dead code" — it is live code behind UI buttons and behind `App.build1800`
(`editorapp.py:616`), which **is** reachable from the 1800 window. What it does mean: nothing in
the converter runs merely by starting the exe.

### 5.3 Modules imported by shipped code but **absent from the PYZ**

These `IMPORT_NAME` targets exist in the bytecode and have no `.pyc` in the tree. Calling them
raises `ModuleNotFoundError` (an `ImportError`), so the paths through them are dead in this build:

| missing module | imported by (function) | line | what it would have provided |
|---|---|---|---|
| `anno2070_to_117.editor.gameviewers` | `editorapp.viewer_class` | `editorapp.py:51` | `VIEWERS` map for 1404/1701/2205/2070 |
| `anno2070_to_117.editor.island2070edit` | `App.islands`, `App._open2070`, `App.build2070`, `App.uninstall2070` | `editorapp.py:365`, `:520`, `:642`, `:666` | `Island2070Editor`, 2070 edit files, patch9.rda |
| `anno2070_to_117.editor.roadeditor` | `App.road_sheets`, `App.road_sheet` | `editorapp.py:308`, `:315` | 2070 street types and sheets |
| `anno2070_to_117.editor.desktop.desktoproads` | `MainWindow.open_roads` | `workbench.py:454` | `RoadWindow` |
| `anno2070_to_117.islands.islandmod` | `App.open_path`, `App.build.work` | `editorapp.py:501`, `:577` | `build`, `Options` — the actual island build |

Evidence for "absent": the directory listing of `anno2070_to_117` (113 `.pyc`, §2) contains no
such file, and the import graph resolves the name to a module path that is not in the corpus.
The package `__init__` docstrings additionally name modules that are not shipped **and not imported
anywhere**: `island2070edit` / `gameviewers` / `roadeditor` (`editor/__init__`), `desktoproads`
(`editor/desktop/__init__`), `islandbatch` / `islandobjects` / `islandlights` / `islandmaps` /
`islandrender` (`islands/__init__`), `phoenix` / `phoenixread` / `phoenixwrite` / `phoenixedit` /
`bnk` / `bnksfx` / `bnkmusic` / `wwvorbis` / `savegame117` (`formats/__init__`), `ornaments` /
`rdmcheck` (`models/__init__`), `survey` (`sources/__init__`), `uipanel` / `infobar2070` /
`menubar2070` … (`ui/__init__`), `takeover` / `province` / `godmode` / `viewdistance` /
`sectors2070` (`world/__init__`). Those are documentation of a larger source tree, not code in
this build.

### 5.4 Names with no reference anywhere in the PYZ (130) — "no in-PYZ caller", not "dead"

Method (stated so the claim can be falsified): for every top-level `def`/`class` of every module,
a name counts as referenced when (a) a `LOAD_GLOBAL`/`LOAD_NAME` of that name occurs in the same
module, or (b) another module binds a local alias to this module (`import X`, `from . import X`,
`from . import m as X`, `from pkg.X import a, b` …) and then does `alias.NAME` — where the load may
be `LOAD_GLOBAL`, `LOAD_NAME`, `LOAD_FAST`, `LOAD_FAST_BORROW` or `LOAD_DEREF` (3.14 emits
`LOAD_FAST_BORROW` for most local reads; missing it was a bug in the first pass of this audit and
gave 139 names instead of 130) — or (c) another module does `from <this module> import NAME`
/ `import *`. Blind spots: `getattr`/`__getattr__` dispatch, names looked up from strings, and
callers outside the PYZ (the repo's `scripts/*.py`, which are **not** shipped and therefore not in
this corpus).

130 of 1,114 top-level names have no such reference. They cluster:

- **converter entry points with no in-PYZ caller** (the repo's CLI scripts are the likely callers —
  *inferred*, those scripts are not shipped): `islands.island117.IslandBuilder` (`:77`),
  `islands.islandgrass.scatter` (`:93`), `islands.islandrelief.relief_field` (`:64`),
  `islands.islandslots.place_slots` (`:427`), `islands.terrain2070.build_material_set` (`:244`),
  `islands.trees2070.convert` (`:80`), `islands.islandview.render_all` (`:728`),
  `islands.islandedits.apply_heights` (`:119`) / `water` (`:150`) / `apply_paint` (`:200`),
  `mod.modgen.write_mod` (`:171`), `systems.population.render_population_modops` (`:447`),
  `systems.deposits2070.render_modops` (`:228`),
  `systems.randommap2070.fertility_assets` (`:289`), `world.sweep.Sweep` (`:162`),
  `ui.statusicons2070.add_to_sweep` (`:748`).
- **internal helpers whose owner reaches them without a name load** (they are called from the same
  class through a stored reference, or are the unused half of a pair): `infra.buildcache`
  (`disable` `:45`, `fingerprint` `:134`, `put_tree` `:237`, `get_tree` `:253`, `stats` `:276`,
  `add_stats` `:281`, `summary` `:286`, `namespace_sizes` `:311`, `clear` `:321`),
  `mod.xmlbuild` (`el` `:17` … `tag_ints` `:78`, nine builders), `mod.asset117.donor_profile`
  (`:66`) / `template_paths` (`:128`) / `gaps` (`:137`), `models.pipeline.Growth` (`:32`),
  `models.textures.bc7_like` (`:192`) / `format_problem` (`:210`),
  `islands.materialorder.ranks` (`:61`), `islands.objects2070.type_named` (`:60`) /
  `is_decor` (`:65`) / `object_turn` (`:148`), `islands.falls.fallcheck.Scene` (`:29`) /
  `StockPose` (`:42`) / `rocks_of` (`:237`) / `fit` (`:274`).
- **format helpers that only a test or an outside caller would use**: `formats.filedb.scan`
  (`:283`) / `patch` (`:312`), `formats.isd2070.serialize` (`:106`) / `blank_island` (`:361`),
  `formats.rda.write_v20` (`:342`) / `write_v11` (`:348`) / `write_v22_stored` (`:337`),
  `formats.rdp117.parse_rdp` (`:240`) / `dequantise` (`:350`),
  `formats.rdmwrite.write_animation_rdm` (`:238`).
- **viewer/UI names the 1800 path does not reach**: `editor.desktop.desktopmodels.mirror` (`:48`),
  `editor.desktop.desktopshaders.pick_vs` (`:239`), `editor.desktop.desktoptheme.scheme` (`:105`),
  `editor.island1800edit.edit_name` (`:27`), `othergames.island1800.asset_models` (`:168`),
  `othergames.isd1701.palette` (`:239`) / `islands` (`:296`) / `load` (`:301`).

The full list, by module (line = `co_firstlineno` of the top-level code object):

| module | names with no resolved reference (line) |
|---|---|
| `editor.desktop.desktopmodels` | `mirror` (48) |
| `editor.desktop.desktopshaders` | `pick_vs` (239) |
| `editor.desktop.desktoptheme` | `scheme` (105) |
| `editor.island1800edit` | `edit_name` (27) |
| `formats.filedb` | `scan` (283); `patch` (312) |
| `formats.isd2070` | `serialize` (106); `blank_island` (361) |
| `formats.rda` | `write_v22_stored` (337); `write_v20` (342); `write_v11` (348) |
| `formats.rdmwrite` | `write_animation_rdm` (238) |
| `formats.rdp117` | `parse_rdp` (240); `dequantise` (350) |
| `infra.buildcache` | `disable` (45); `fingerprint` (134); `put_tree` (237); `get_tree` (253); `stats` (276); `add_stats` (281); `summary` (286); `namespace_sizes` (311); `clear` (321) |
| `infra.tools` | `jobs` (37); `set_jobs` (46); `require_converters` (116) |
| `islands.donor117` | `donor_files` (44); `load_templates` (61); `copy_control` (115) |
| `islands.falls.fallcheck` | `Scene` (29); `StockPose` (42); `rocks_of` (237); `fit` (274) |
| `islands.island117` | `IslandBuilder` (77) |
| `islands.islandedits` | `apply_heights` (119); `water` (150); `apply_paint` (200) |
| `islands.islandgrass` | `empty_prop_set` (35); `grass_models` (56); `scatter` (93) |
| `islands.islandrelief` | `relief_field` (64); `cover_rocks` (111) |
| `islands.islandslots` | `kind_slot_types` (95); `slot_rules` (100); `fertility_set_xml` (123); `load_slot_templates` (147); `slot_models` (162); `turn_of` (324); `fill_slots` (361); `buried_slots` (400); `place_slots` (427); `group_asset_xml` (557); `group_members` (590); `group_manifest` (600); `slot_asset_xml` (658) |
| `islands.islandview` | `render_all` (728) |
| `islands.materialorder` | `ranks` (61) |
| `islands.objects2070` | `type_named` (60); `is_decor` (65); `object_turn` (148) |
| `islands.terrain2070` | `splat_ids` (50); `build_material_set` (244); `material_classes` (308); `material_colour` (356); `island_material_set` (407) |
| `islands.trees2070` | `convert` (80); `region_trees_xml` (98); `forest_kinds` (111); `yaw_of` (130); `asset_modops` (161); `plan_buildings` (238); `building_modops` (250) |
| `mod.asset117` | `donor_profile` (66); `template_paths` (128); `gaps` (137) |
| `mod.guidblock` | `source_of` (158) |
| `mod.guidkeys` | `adopt` (52) |
| `mod.guidregistry` | `read_names` (38) |
| `mod.luadata` | `module` (57); `xml_to_data` (92) |
| `mod.modgen` | `OrnamentAsset` (50); `faction_of` (62); `ModSpec` (71); `write_mod` (171) |
| `mod.xmlbuild` | `el` (17); `asset` (26); `items` (37); `item` (45); `add_after` (53); `add_values` (58); `int_text` (63); `plain` (71); `tag_ints` (78) |
| `models.feedback2070` | `render_actor` (169) |
| `models.ifo117` | `is_offshore` (240) |
| `models.materials` | `video_station` (170) |
| `models.pipeline` | `Growth` (32) |
| `models.shader117` | `write_banner` (202) |
| `models.textures` | `bc7_like` (192); `format_problem` (210) |
| `models.videos2070` | `inventory` (110) |
| `othergames.isd1701` | `palette` (239); `islands` (296); `load` (301) |
| `othergames.island1800` | `asset_models` (168) |
| `sources.anno117` | `game_build` (64) |
| `sources.assetdb` | `entry_values` (27) |
| `sources.icons2070` | `export_icon` (129) |
| `systems.deposits2070` | `plan` (170); `render_modops` (228) |
| `systems.population` | `load_balancing` (129); `NeedTable` (203); `render_population_modops` (447); `needs_list` (477); `threshold_block` (483) |
| `systems.randommap2070` | `extracts` (141); `read` (212); `mapped_sets` (235); `vanilla_sets_to_move` (254); `fertility_assets` (289); `lua_data` (307) |
| `ui.statusicons2070` | `add_texts` (537); `add_to_sweep` (748) |
| `world.sweep` | `remove_op` (40); `replace_op` (44); `append_ops` (48); `AssetIndex` (72); `game_build` (130); `Sweep` (162); `region_group` (212) |

**Do not read this list as "delete this".** It says: in *this* 113-module corpus, nothing calls
that name. Several of them are the only implementation of a format we care about
(`filedb.patch`, `isd2070.serialize`, `rdmwrite.write_animation_rdm`), and they are exactly the
ones a reader should study rather than trust as "used".

---

## 6. What we still do not know

1. **`REPO_ROOT` off-by-one.** `paths.py:10` is `PACKAGE_DIR.parents[1]`. With the package
   directly in a repo root that is the repo's *parent*. Either the checkout has an extra level or
   the constant is wrong; both change where `data/guids/`, `island-edits/` and `tools/` are
   looked for (`infra.tools:REPO_TOOLS_DIR`, `mod.guidregistry`, `editorapp.edits_dir`). Not
   resolvable from the pyc alone.
2. **The PYZ is a cut-down build.** Five modules are imported and missing (§5.3). Whether the
   shipped `.exe` contains them under a different archive (e.g. a second PYZ, or an on-disk
   `anno2070_to_117/` folder) was **not** checked — only `PYZ.pyz_extracted\anno2070_to_117` was
   in scope. Until that is checked, "the 2070 mode cannot run" is "not found in the code paths
   examined", not "does not exist".
3. **What `App.wants(kind)` gates.** `App.open` line 472 calls `self.wants(kind)` before the kind
   checks; `wants` is defined on `App` but its body was not read, so the exact allow-list semantics
   of `--games` are unverified.
4. **The `_assets` cache format.** `A7mViewer` declares `_assets: dict[int, bytes]` and
   `CACHE_FORMAT = b'3'`; the on-disk cache directory is `App.cache_dir/<key>`
   (`editorapp.py:549-551`). The file naming and header inside that cache were not read.
5. **Whether an 1800 island really carries 2 material-map texels per WS.** The layout itself is
   settled: `Island1800.material_maps` (u32 per `MaterialIDBlockSize²` block of ids, u32 per texel
   of alphas, both length-checked), `coverage()` (six 5-bit slots, alphas `/31`) and `weights()`
   (slot-5→0 alpha-over) are disassembled line by line in `PREVIEW-ISLAND-DATA.md` §3.1–§3.2,
   together with the writer's packing (`encode_materials`, §3.4). What that audit could not do is
   measure a shipped 1800 island — it had no install — so the `2 texels/WS` figure there is the
   code's division by the island's own span, not a measurement. Our viewer reads the same two
   arrays out of `rd3d.data` and prints their ids/alphas sizes per island, so the ratio can be read
   off each shipped document.
6. **Whether the tool reads `file.db`/`maindata` the way our viewer must.** `sources.overlay` is
   the 2070 archive order; the 117/1800 side uses `formats.rda.RdaArchive` directly
   (`sources.anno117`, `othergames.island1800.GameFiles`). No `GameFileDatabase`-equivalent was
   found in this corpus — the tool opens `.rda` files by path, our viewer opens a database. That
   difference was not reconciled.
7. **The engine values behind the "game look".** `gamelook` reads the ambient settings and the LUT,
   but the sun/SH/sky/exposure constants next to it are the author's model — its own module
   docstring says "inferred, not measured in game". Whether the real values can be recovered from
   `amb_roman_01` alone is unknown.
8. **`gameterrain`'s page reconstruction — traced, with a parity gap on our side.**
   `rebuild_page` (`gameterrain.py:28-43`) is disassembled in `PREVIEW-ISLAND-DATA.md` §2.4: the
   `(u16−32768)/256` base, one 2× `page_up2` per `Deltas` band, and the per-band
   `f = page_up2(f) + (code−half)·256/(scale·half)` rule are quoted with their instructions, and
   `PAGE_TAPS` (`islandterrain.py:138`) gives the two 4-tap parities. What is still open is on our
   side: `TerrainHeightPages` sums the bands and upsamples bilinearly instead of using that kernel
   (`docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md`, "Retraction").
9. **Nothing here was run.** No frame was compared, no island was opened, no smoke report was
   produced. Every statement above is static bytecode evidence.
