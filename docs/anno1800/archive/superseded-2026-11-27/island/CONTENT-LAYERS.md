# What ships where

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Question this answers: *are `data\script`, `data\config` and `data\infotips` the whole engine?*

Answer: **`data\config` is the rule layer and the asset database — yes. `data\script` is not
game code, it is a vendored CPython 3.5 install with 29 files of Anno code on top. `data\infotips`
is UI text. None of the three contains geometry.**

Every number below was read from the live index with `SequenceCore --find` (`file.db` v3,
442,067 live files, 38 archives). Sizes are the index entry's uncompressed size, so the
`assets.xml` row is the archive's 289,292,488 B document, not the smaller workspace copy.

## The three folders

| Folder | Files | Bytes | What it actually is |
|---|---:|---:|---|
| `data\script` | 4,850 | 70,091,825 | CPython 3.5 stdlib + PyCharm debugger + 29 Anno files |
| `data\config` | 417 | 658,168,857 | engine parameters, asset database, texts, UI data |
| `data\infotips` | 788 | 6,164,163 | one JSON per asset GUID: tooltip layout and icon |

### `data\script` — 99.9 % is not Anno code

| Part | Files | Bytes | Content |
|---|---:|---:|---|
| `lib\` | 4,630 | 68,682,814 | CPython **3.5** standard library (2,078 `.py`, 2,053 `.pyc`); `site-packages` = pip 8.1.2, requests 2.11.1, jira 1.0.7, tlslite 0.4.9, oauthlib, setuptools |
| `pydevd\` | 191 | 1,363,077 | PyCharm remote debugger |
| **Anno-authored** | **29** | **45,934** | `flow`, `benchmark`, `system`, `support`, `predefs`, `core`, `automation`, cached `.pyc` |

The 29 Anno files:

| File | Bytes | Role |
|---|---:|---|
| `flow\__init__.py` | 187 | exports `trigger`, `level`, `action`, `condition`, `delay` |
| `flow\trigger.py` | 1,341 | trigger/action sequencer, one action per tick |
| `flow\level.py` | 332 | holds triggers, `tick()` dispatches |
| `flow\decorator.py` | 1,095 | `@action`, `@condition`, `@delay(ms)` |
| `flow\condition.txt` | 63 | stub of the `condition` decorator |
| `benchmark\bench.lua` | 934 | camera-sequence benchmark driver (Lua) |
| `benchmark\benchmark.lua` | 1,907 | same, v2 playlist `{12,12,12,13,13,13,14,14,14}` |
| `benchmark\test1.py` | 688 | loads session 5100000 from the menu |
| `benchmark\__init__.py` | 25 | prints "benchmark loaded" |
| `system\__init__.py` | 565 | imports the `Anno6` module, installs the stdout hook |
| `system\stdoutcatcher.py` | 253 | redirects `sys.stdout` into `Anno6.Console.print` |
| `support\jira.py`, `jira.txt` | 2,171 / 235 | internal Jira helper |
| `predefs\anno6.pypredef` | 827 | IDE stub for `Console`, `Game`, `Session`, `UI`, `Cheat`, `Quest` |
| `core\json.lua` | 10,024 | JSON library for the script layer |
| `automation\visitallmarkets.lua` | 691 | automation helper |
| 13 cached `.pyc` | 24,596 | `bench`, `benchmark`, `test1`, `flow/*`, `jira`, `system/*`, `scripts/tls`, `scripts/tlsdb`, `feedback` (sources for `tls`, `tlsdb`, `feedback`, `bench` are not shipped) |

**Hosts, proven:**

| Host | Evidence |
|---|---|
| CPython 3.5 | `Bin\Win64\python35.dll`, 4,426,752 B; `.pyc` magic `16 0d 0d 0a` = 3350 |
| Lua 5.3 | `Anno1800.exe` string `Lua 5.3` (one hit, inside the Lua core) |

So the script layer tells us the **API surface**, not the engine rules.

### `data\config` — the rule layer

| Part | Files | Bytes | Content |
|---|---:|---:|---|
| `export\main\asset\assets.xml` | 1 | 289,292,488 | the asset database read at boot |
| `export\main\asset\properties.xml`, `templates.xml` | 2 | 2,076,316 | the other two boot documents |
| `gui\texts_*.xml` | 13 | 107,214,725 | 13 languages of UI text |
| `engine\` | 154 | 1,039,041 | the parameters below |
| `http\` | 78 | 8,685,289 | bundled JS libraries for the in-game browser |
| `portraitcam\` | 84 | 11,640 | portrait camera presets |
| `street\` | 47 | 14,583 | street layout rules |
| `game\` | 5 | 18,532 | `camera.xml`, `meta_background_camera.a6cam`, shortcuts |
| `online\` | 2 | 2,605 | online config |
| `defaultstamp\`, `scenedata.json` | 17 | 9,260 | stamp presets and the scene-data index |

`engine\` in detail:

| Subtree | Files | Bytes | What it governs |
|---|---:|---:|---|
| `ambientsettings\` (27 global + 89 local) | 116 | 465,766 | sun, sky, fog, colour grading, time of day |
| `material_sets\` | 19 | 156,527 | terrain material blends (`terra_01.xml` 11,606 B) |
| `posteffects\post\` | 12 | 11,002 | `.pfx` post chain |
| `prop_sets\prop_sets.xml` | 1 | 61,715 | vegetation sets |
| `enginesettings\default.xml`, `extended.xml` | 2 | 7,731 | view distance, LOD distances per quality level |
| `underwater\underwater.xml` | 1 | 1,788 | underwater height map |
| `unit_scales\unit_scales.xml` | 1 | 6,080 | unit scale by distance |
| `animations.db`, `imageinfos\` | 2 | 328,432 | animation clip table and image metadata |

This is where the **tuning values** are. It is not where the **semantics** are: a number here
means nothing until the exe is known to read it.

### `data\infotips` — UI only

788 JSON files, named by asset GUID (`25000020.json` is 186,862 B, most are < 1 KB). They carry
the tooltip layout, icon and text references for an asset. No geometry, no rules.

## Where the geometry actually is

| Geometry | Location | Count / example |
|---|---|---|
| island height pages | `<island>.a7m\|_gamedata/<island>/*.ctt` | 63 per medium island |
| island mesh pages | `<island>.a7m\|_gamedata/<island>/*.tmc` | 26 per medium island |
| island terrain grid | `<island>.a7m\|rd3d.data` | 35 attributes, 19 tags |
| island simulation state | `<island>.a7m\|gamedata.data` | 87 tags, 34 attributes |
| models / props / buildings | `data\graphics\**\*.cfg` + `.ifo` + `.bfg` | 244 models / 3,459 instances on one island |
| animations | `.rdm` | 23,790 files |
| textures | `.dds` | 160,374 files |
| shaders | `data\shaders\**` | 156 source `.fx`/`.fxh` (89 + 67), 56,832 cached `.fxo` |

None of these live under `data\script`, `data\config` or `data\infotips`.

## Where the behaviour lives

`Bin\Win64\Anno1800.exe` — 430,808,600 B. It is the only place that says *how* a config value is
used: boot order, `file.db` layout, DX11 pipeline, and the script bindings. Strings recovered from
it this pass:

| String | Meaning |
|---|---|
| `Lua 5.3` | Lua host version |
| `startSequence`, `startSequenceByAsset`, `startIslandSequence` | camera-sequence entry points |
| `recordCameraSequence` | the editor records camera sequences |
| `forceSequenceCamera` | sequence camera override |
| `OnCameraSequenceEnd` | event dispatch name |
| `CameraSequenceEventIdentifier`, `cameraSequenceID`, `MyCameraSequenceID` | the event payload |
| `MaterialSetFileName` | an rd3d field name — **not present** in this island's rd3d |

## Consequence for the editor

1. **Read parameters from `data\config`, never re-declare them.** Every ambient, material set,
   LOD distance and prop set is a shipped document.
2. **Read semantics from the exe**, cited by address. A config value whose reader is unknown is
   `NOT FOUND`, not a guess.
3. **Do not look for geometry in `config` or `script`.** It is in the island bundle and
   `data\graphics`.
4. `data\script` is useful only for the API contract: event names, `session.*`, `render.*`,
   `ts.*`, `game.*`, `system.*`, and the sequence entry points.
