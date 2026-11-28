# The Anno first-person mode (Ctrl+Shift+R): what both games ship, and what is proven

Game: 117        Topic: first
Status: current
Last verified: 2026-11-24 (mtime)
Supersedes: -        Superseded by: -
Date: 2026-11-15. Game builds: the installs this checkout reads (`Anno1800.exe` 430,808,600 B,
sha256 `c323fd6b…`; `Anno117.exe` 396,163,064 B). Tooling: **Ghidra 12.2** (`tools/ghidra_12.2_PUBLIC`,
retired 2026-11-24 — the install is now `tools/Ghidra_12.3-DEV_2026-11-24`, see
`tools/ANNO_GHIDRA_UPDATE.md`; Java 25), projects `%TEMP%\opencode\annore\ghproj` (1800) and
`ghproj_117` (117), both imported
**without analysis** (0 instructions) — the `tools/annore` model: recover/decompile on demand, never a
full auto-analysis.

> The community name for the feature ("Ctrl+Shift+R enters first person", console/controller codes) is
> context, not evidence: [gamerant](https://gamerant.com/anno-117-pax-romana-how-enter-third-first-person-mode-explore-city/),
> [polygon](https://www.polygon.com/anno-117-pax-romana-how-to-enter-first-person-mode/),
> [netzwelt](https://www.netzwelt.de/anno-1800/170527-anno-1800-geheimer-first-person-modus.html).
> Everything below is read from the shipped executables and data.

## 1. What the feature is, from the shipped side

Both games carry an engine **free camera** whose enable flag is an option (`FreeCameraEnabled`) and a
log/perf category named `FIRST_PERSON`. It is not a viewer camera mode — it is a gameplay feature with
its own interactions (117) and weather variants (1800).

### Anno 1800 — evidence

| finding | evidence |
|---|---|
| gameplay feature flag `FirstPersonFeature` | `.rdata` table of session feature names, sorted, at `0x145f0ad98`: `AttractivenessFeature, BlacklistFeature, BuildModeFeature, ConstructionAIFeature, CoopFeature, DayNightFeature, DiscoveryFeature, EconomyStatisticFeature, EcoSystemFeature, ElectricityFeature, **FirstPersonFeature** (0x145f0ae00 → string 0x1452ae430), GameSpeedFeature, GameUpdateFeature, HappinessFeature, HarborPropFeature, HardFarmsFeature, HeatFeature, HighscoreFeature, HostileTakeoverFeature, InfluenceFeature, IrrigationConfig …`. Consumers of the table: `FUN_141ff4d70` (`0x141ff6337`/`0x141ff6355` read the array). |
| option `FreeCameraEnabled` (+ accessor names `GetFreeCameraEnabled`, `SetFreeCameraEnabled`) | string `0x14515ffa0`, referenced by `FUN_14120dfb0` (the settings registration function, `0x141232f93`) and `FUN_1417dc170` (the VM instruction emitter for the same properties, `0x1417ddf23`). |
| log/perf category `FIRST_PERSON` | string `0x1450944d0`; registered with the other categories by `FUN_14033ec10` (`0x14033eec8`), and re-emitted by the console/VM table `FUN_1415ec380` (`0x1415ecdd1`). |
| weather variants | `FirstPersonNonsense_Snow` (0x145076608), `FirstPersonNonsense_Rain` (0x145076678). |
| BezierPath property `first_person_path` | string `0x14516e678`, referenced from `FUN_1413f5490` (`0x1413f5717`) and `FUN_1413fd860` (`0x1413fd8a2`) — the trunk's `FUN_1413fd860` (closed = 1) is the Bezier consumer. |
| first-person asset | `data/graphics/buildings/ornamental/cdlc03/lake/swan_boat_firstperson.cfg`. |

### Anno 117 — evidence

| finding | evidence |
|---|---|
| the same option, exposed to Lua | `data/script/types/generated/rdgs/coptionsmanagerluabindings.lua`: `FreeCameraEnabled boolean`, `DefaultRightclickMenuEnabled`, …; the registration/VM emitter is `FUN_14448d7f0` (binds getter `FUN_1444c2a60` and setter `FUN_1444c2ab0` around the option string `0x1458295a8` = `FreeCameraEnabled`, `DefaultFreeCameraEnabled` at `0x145829487`). |
| camera gates | `FreeCameraMovement` (0x1456dce68), `EnableFreeCameraPrototype` (0x1456dcde0) — string-keyed config/flag lookups through `FUN_140430b10` in `FUN_142932600` and `FUN_142933230`. |
| log category | `data/script/types/rdsdk.lua`: `.FIRST_PERSON = 24` in the log-category enum (string `0x1454a0138`); the category enum value is what the engine passes to the logger. |
| the mode is integrated with quests/interactions | shipped enums and strings: `FirstPersonInteractObjects`, `FirstPersonOnInteract`, `FirstPersonInteractFeedbackUnit`, `FirstPersonVisitBuilding`, `FirstPersonEnterMovingBuilding`, `FirstPersonCollectObjectsLegacy`, `FirstPersonDefeatCharacter`, `FirstPersonSpawnConfig` (0x14569cea8..0x1456ce0f0); `sequence_event.lua` `FirstPersonEnterMovingBuilding = 56`; `properties.lua` `FirstPersonInteractFeedbackUnit = 32`; text group `First Person Quests` (0x145797b98). |
| camera modes | `PostcardView` (0x145532ff0), `Postcard` (0x1456b2d68), `Postcard01..04`. |

## 2. Cross-reference — what is shared and what differs

| element | Anno 1800 | Anno 117 |
|---|---|---|
| free-camera option | `FreeCameraEnabled` + Get/Set accessors | same option, Lua-visible (`COptionsManager.FreeCameraEnabled`), getter/setter VM bindings |
| log/perf category | `FIRST_PERSON` (category table) | `.FIRST_PERSON = 24` (enum) |
| gameplay feature flag | `FirstPersonFeature` in the session feature registry | no `FirstPersonFeature` string; instead `FreeCameraMovement` / `EnableFreeCameraPrototype` gating |
| first-person gameplay content | `first_person_path` (BezierPath), `FirstPersonNonsense_Snow/_Rain`, `swan_boat_firstperson.cfg` | first-person **quest interactions** (interact objects, visit building, enter moving building, defeat character, collect objects, spawn config, interact feedback unit) |
| other camera modes | — | `PostcardView` (the 1800 F1 postcard overview equivalent) |

So the answer to "did we get it correctly for both games": **the shared part is the free camera plus
the FIRST_PERSON log category and the `FreeCameraEnabled` option; 117 is the superset on gameplay
interactions (first-person quests), 1800 adds its own weather variants and the `first_person_path`
Bezier property.** Treating them as "the same feature" is right for the camera/option, wrong for the
gameplay surface.

## 3. Not yet proven (open)

- **The toggle itself** (the Ctrl+Shift+R key check and the controller sequence): not located. The
  input mapping is engine-side — neither install ships an input-mapping document under
  `data/config/engine` (1800: 154 files, 140 XML, no input file; 117: 0 files there), so it is in the
  binaries. A no-analysis import cannot find it by string; it needs either the key-code instruction
  pattern (`VK_CONTROL 0x11`, `VK_SHIFT 0x10`, `'R' 0x52`) in the input manager, or a full analysis.
- **The mode's state machine and movement constants** (walk/jump/run speeds, collision, camera
  transition): the 117 movement/config functions are located (`FUN_142932600`, `FUN_142933230`) but the
  Ghidra C without prototypes/types is not yet readable enough to state the rules; the 1800 camera
  switch is not located.
- **What `first_person_path` drives** in 1800 (a tour path? a quest path?) — the property is consumed
  by `FUN_1413f5490` / `FUN_1413fd860`, not yet decompiled to the behaviour.
- No frame-level verification was attempted (the viewer has no first-person mode; this is RE-only).

## 4. Reproduce

```
# Ghidra was missing from this machine; installed and imported without analysis:
#   tools\Ghidra_12.3-DEV_2026-11-24  (JDK 25 already present)  [2026-11-15: tools\ghidra_12.2_PUBLIC]
# projects: %TEMP%\opencode\annore\ghproj (Anno1800.exe) and ghproj_117 (Anno117.exe)
$env:ANNO_GHIDRA_INSTALL_DIR='C:\Users\vadim\Desktop\IslandEditor-Old\tools\Ghidra_12.3-DEV_2026-11-24'
tools\annore\ghidra.ps1 --game 1800 --project ghproj searchbytes "46 49 52 53 54 5F 50 45 52 53 4F 4E"   # FIRST_PERSON
tools\annore\ghidra.ps1 --game 1800 --project ghproj refs 1450944d0
tools\annore\ghidra.ps1 --game 117 --project ghproj_117 py-query <script.py>     # memory scans
python -I tools\annore\pe_unwind.py %TEMP%\opencode\annore\bins\Anno1800.exe <va>  # .pdata -> function
```

Note for the next session: the wrapper's default 1800 project is `ghproj_anim`; the projects created
here are `ghproj` (pass `--project ghproj`) and `ghproj_117`.
