# Settings menus — the shipped asset chain

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**Source:** `data/config/export/main/asset/assets.xml`, archive **33** (`data33.rda`, 289,292,488 B;
the copy `file.db` selects — `docs/anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md`). The nine assets
below are `Template SettingsMenu` / `CameraSettings` / `DifficultyBalancing` / `FontRendering`
records. Their option keys are the game's own `[Options …]` names; the renderer reads the values
through `CEngineSettings` (`settings+0xNN`), not from these documents.

## Menus

| GUID | template | name |
|---:|---|---|
| **500513** | `SettingsMenu` | **GraphicSettings** |
| 500527 | `SettingsMenu` | AudioSettings |
| 501073 | `SettingsMenu` | GameplaySettings |
| 7354 | `SettingsMenu` | InterfaceSettings |
| 3771 | `SettingsMenu` | LanguageSettings |
| 4482 | `SettingsMenu` | ControllerSettings |
| 2001215 | `CameraSettings` | CameraSettings |
| 2002450 | `DifficultyBalancing` | DifficultySettings |
| 501331 | `FontRendering` | FontRenderingSettings |

## GraphicSettings (500513) — the render settings

In menu order, each with the shipped option key and the engine value it drives:

| # | control | shipped key | engine value (evidence) |
|---:|---|---|---|
| 1 | `OptionCombobox` | `[Options Upscaling]` | FSR / upscaling mode (`cUpscaleMipBias`; not implemented in the viewer) |
| 2 | `OptionCombobox` | `[Options WindowMode]` | window / borderless (viewer menu) |
| 3 | `OptionCombobox` | `[Options GraphicsQuality]` | the preset that selects a `QualityLevel` (the viewer's **Graphics Quality**) |
| 4 | `OptionSlider` | `[Options Gamma]` | `cGammaAdjust` |
| 5 | `OptionToggle` | `[Options VSync]` | swap-chain present mode |
| 6 | `OptionCombobox` | `[Options AntiAlias]` | AA mode; MSAA is `settings+0x?` (viewer uses hardware MSAA) |
| 7 | `OptionCombobox` | `[Options Texture]` | `TextureQuality` tier → mip bias |
| 8 | `OptionCombobox` | `[Options Shader]` | `SHADER_QUALITY` define (`0x141e98726` passes `settings+0x68`) |
| 9 | `OptionCombobox` | `[Options Lighting]` | lighting graph / quality tier |
| 10 | `OptionCombobox` | `[Options Shadow]` | shadow partition tier |
| 11 | `OptionCombobox` | `[Options Water]` | water tier; `Water >= 2` enables SSR (`0x141e4a36e` → `posteffect_ssr.fx`) |
| 12 | `OptionCombobox` | `[Options Posteffects]` | post chain on/off tier |
| 13 | `OptionCombobox` | `[Options Object]` | `ObjectViewDistance` + `MinimumObjectSizeInPixels` tiers |
| 14 | `OptionCombobox` | `[Options ViewDistance]` | `ViewDistance` / cluster distances |
| 15 | `OptionCombobox` | `[Options Terrain]` | `TerrainCacheSizeFactor` tier |
| 16 | `OptionToggle` | `[Options FixSunPosition]` | `LightBoundToCamera` |
| 17 | `OptionCombobox` | `[Options Feedback]` | feedback quality level |

Shipped entry counts (the `<Item><Text>` ids in the asset):

| key | entries |
|---|---:|
| `Upscaling` | 5 (`114817`, `23869`, `23868`, `23867`, `23866`) |
| `WindowMode` | 3 (`10207`, `10208`, `10209`) |
| `GraphicsQuality` | 6 (`10174`, `10175`, `10176`, `10212`, `10213`, `10211`) |
| `AntiAlias` | 4 (`10217`–`10220`) |
| `Texture` / `Shader` / `Water` / `Terrain` | 3 (`10174`, `10175`, `10176`) |
| `Lighting` | 4 (`10174`, `10175`, `10176`, `10212`) |
| `Shadow` | 5 (`10174`, `10175`, `10176`, `10212`, `10213`) |
| `Posteffects` | 2 (`10174`, `10176`) |
| `Object` / `ViewDistance` / `Feedback` | 5 (`10174`, `10175`, `10176`, `10212`, `10213`) |

Most entries are shared text ids: `10174`/`10175`/`10176` are the Low/Medium/High labels,
`10212`/`10213` add VeryHigh/UltraHigh. Accessibility entries are also present under the same menu:
`[Options HighContrastEnabled]`, `[Options RomanLettersOnlyEnabled]`,
`[Options SansSerifOnlyEnabled]`, and the percentage label `[Options Gamma >> percentage]`.

The shipped `enginesettings/default.xml` carries the per-tier values (`ViewDistance`,
`ObjectViewDistance`, `ClusterViewDistance`, `TerrainCacheSizeFactor`, `MinimumObjectSizeInPixels`)
for `QualityLevel0..4`; `EngineQualitySettings` parses them and the viewer already applies the
preset, View Distance and the object cull.

## CameraSettings (2001215)

`<CameraSettings>`: `FpsSmoothness 0.5`, `RotatingCameraViewSpeed 10`,
`CustomizableSensitivityMin 0.1`, `CustomizableSensitivityMax 3`.
The viewer's orbit camera is its own, so these are UI/input values, not render values.

## FontRenderingSettings (501331)

A per-resolution table (`Width`, `Height`, `Thickness 0.55`, `Gradient 0.48`) for 1920×1200 down
to 1280×1024. UI only.

## AudioSettings (500527) / GameplaySettings (501073) / InterfaceSettings (7354) / LanguageSettings (3771) / ControllerSettings (4482)

These are the non-render menus. Their complete key lists (e.g. `[Options SubtitlesEnabled]`,
`[Options EdgeScrollingEnabled]`, `[Options BuildGridEnabled]`,
`[Options ControllerVibrationIntensity]`) are in the asset record; the viewer has no audio, input
or UI subsystem, so only the camera-related ones (`FreeCameraEnabled`, `ExtendedCameraDistanceEnabled`,
controller pan/rotate/zoom multipliers) touch anything the viewer owns.

## Why the viewer greys some of them

`Window/Win32Window.Menus.cs` keeps `NotImplementedGraphics` as the truthful list of render paths
the viewer does not model. The option **keys** above are the correct names for a future
implementation; the missing pieces are the passes/permutations (SMAA, SSR, shader defines, shadow
partitions, texture mips, lighting graph, FSR, feedback), not the menu mapping.

## Exe side — where these keys are bound

The settings UI is script/VM driven; the native side registers one name → getter/setter pair per
option in **`FUN_14120dfb0`** (`0x14120dfb0`, a very large registration function; the second
registration path is `FUN_1417dc170` at `0x1417dc170`, which emits the VM instructions for the same
properties). The pattern per property is:

```
LEA RDX,[0x14515f…]       ; the property name string ("AntiAlias", "FixSunPosition", …)
LEA RAX,[0x1417f…]        ; the getter or setter function
CALL 0x1412a0370 / 0x14128f2b0 / 0x14128acb0 / 0x1412e1b60 …
```

Instruction-level examples:

| property | string | registration site | getter / setter |
|---|---|---|---|
| `AntiAlias` | `0x14515fbd8` | `0x141231ded` (name), `0x141231e11` (getter) | get `FUN_1417f31b0`, set `FUN_1417f3660` (`SetAntiAlias` at `0x141231e63`) |
| `FixSunPosition` | `0x14515fec0` | `0x1412323f1` (name), `0x141232415` (getter) | get `FUN_1417f8340`, set `FUN_1417f87d0` (`SetFixSunPosition`, `0x141232450`) |
| `Posteffects` | `0x14515ff38` | setter bound at `0x1412321e8`/`0x1412321ff` | set `FUN_1417f6a20` |

The same block registers `GetFixSunPosition` (`0x14515fdc0`), `SetFixSunPosition`
(`0x14515fdd8`), `GetAntiAlias` (`0x14515fbe8`), `SetAntiAlias` (`0x14515fb08`),
`GetPosteffects` (`0x14515fe50`) and `SetPosteffects` (`0x14515fe60`).

The getters/setters are thin wrappers; the actual value lives in the engine settings object
(`CEngineSettings`), whose per-tier fields are the ones the renderer reads
(`settings+0x98 ObjectViewDistance`, `+0xb8 MinimumObjectSizeInPixels`, `+0xbc PropFadeMultiplier`,
tier array at `+0x160`; `docs/anno1800/engine/ENGINE-VEGETATION.md §3.1` and
`ENGINE-GRAPHICS-SETTINGS.md`). `CGraphicsSettings_ApplyAndClamp` (`0x141c359bc`) applies and
clamps the resulting tier values; `0x141e98726` passes `settings+0x68` as the `SHADER_QUALITY`
define; `0x141e4a36e` gates water SSR on `Water >= 2`.

**Not traced further:** which field each property setter writes. The wrappers call a generic
property dispatch (the VM path uses `DispatchOptionProperty`), so the property→offset table is the
next target; until then the offsets in `ENGINE-GRAPHICS-SETTINGS.md` are the values read by the
renderer, not the UI write path.
