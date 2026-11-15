# Settings menu and camera settings — what `maindata` actually contains

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Both are read from the same install the renderer uses; nothing in this document is typed from the
game's UI or from memory. Reproduce with:

```
SequenceCore --dump-settings "<game>"
SequenceCore --dump-camera   "<game>"
```

## 1. Graphics menu (Options → Graphics)

**Source:** `data/config/export/main/asset/assets.xml`, asset `SettingsMenu`, `<ID>GraphicSettings</ID>`
(GUID 500513). Each control names its headline and its choice strings by text-asset GUID.

Measured controls (17 graphics + 2 interface toggles in the same asset):

| # | label | option key | kind | choices | restart |
|---:|---|---|---|---|---|
| 1 | FidelityFX Super Resolution 1.0 | `[Options Upscaling]` | combobox | Off · Ultra Quality · Quality · Balanced · Performance | yes |
| 2 | Window Mode | `[Options WindowMode]` | combobox | Windowed · Fullscreen · Windowed Fullscreen | |
| 3 | Graphics Quality | `[Options GraphicsQuality]` | combobox | Low · Medium · High · Very High · Ultra High · Custom | yes |
| 4 | Adjust Gamma | `[Options Gamma]` | slider | — | |
| 5 | Enable V-Sync | `[Options VSync]` | toggle | — | |
| 6 | Anti-Aliasing | `[Options AntiAlias]` | combobox | Off · 2x · 4x · 8x | yes |
| 7 | Texture Quality | `[Options Texture]` | combobox | Low · Medium · High | yes |
| 8 | Shader Quality | `[Options Shader]` | combobox | Low · Medium · High | yes |
| 9 | Lighting Quality | `[Options Lighting]` | combobox | Low · Medium · High · Very High | yes |
| 10 | Shadow Quality | `[Options Shadow]` | combobox | Low · Medium · High · Very High · Ultra High | yes |
| 11 | Water Quality | `[Options Water]` | combobox | Low · Medium · High | yes |
| 12 | Post-Processing | `[Options Posteffects]` | combobox | Low · High | yes |
| 13 | Object Quality | `[Options Object]` | combobox | Low · Medium · High · Very High · Ultra High | yes |
| 14 | View Distance | `[Options ViewDistance]` | combobox | Low · Medium · High · Very High · Ultra High | yes |
| 15 | Terrain Quality | `[Options Terrain]` | combobox | Low · Medium · High | yes |
| 16 | Fix Sun Position | `[Options FixSunPosition]` | toggle | — | |
| 17 | Crowds (`[Options Feedback]`) | `[Options Feedback]` | combobox | Low … Ultra High | |
| 18 | No Italics | `[Options RomanLettersOnlyEnabled]` | toggle (hidden) | — | |
| 19 | Only Use Sans-Serif Fonts | `[Options SansSerifOnlyEnabled]` | toggle | — | |

**Not in the asset:** Resolution, DirectX version and Graphics Adapter. The game builds those from
the device at run time, so the viewer prints its own renderer facts for those three rows.

**Not in `maindata`:** the *active* value of every option. The game writes the selection to user
state, so the viewer labels each such row `NOT FOUND (the active value is user state, not shipped in
maindata)` instead of inventing one. The viewer's own live values (MSAA, V-Sync, quality tier, view
distance) are labelled as viewer state.

The per-option quality *tables* (what "Texture Quality = High" changes in the engine) are compiled
into the executable, not shipped as XML; only `ViewDistance` has a shipped tier table
(`data/config/engine/enginesettings/default.xml`, `extended.xml`).

Where it appears:
- Win32 path: **Rendering → Shipped options (maindata)**, one submenu per control, choices listed.
- `--wpf` path: **F10** opens the panel over the viewport (built off the dispatcher).

## 2. Camera settings

**Source:** `data/config/game/camera.xml` (resolved through `file.db`; the live copy in the archive
is the 6,563-char version, richer than the 3,062-char copy in `data0.rda`).

It carries two camera modes:

- `<Normal>` — presets `ID=-1…21`, each `Height`, `Pitch`, `MinPitch`, `MaxPitch`, `Fov`,
  `ExtendedZoom`, `EdgeScrollingSpeed`, `GamepadPanningSpeed`, `WorldMapTransition`.
- `<Simple>` — presets `ID=1…4`, the same attributes.

and one `<Settings>` block per mode:

```
MinZoomPreset MaxZoomPreset DefaultPreset ZoomDuration ZoomSensivity MouseRotSpeed
MinFromHeight MinTerrainDistance DriftFriction DriftAmplifier DriftDurationFactor DriftEpsilon
HeightSoftness GamepadRightStickThreshold GamepadPanBoostSpeedMultiplier
GamepadPanAcceleration GamepadPanDeceleration GamepadZoomSpeed GamepadZoomAcceleration
GamepadZoomDeceleration GamepadYawSpeed GamepadPitchSpeed
```

`data/config/game/camera_2kmap.xml` and `camera_region_view.xml` exist in `data0.rda` but are **not
in the live `file.db` index** (reported `NOT FOUND` by `--dump-camera`), so the viewer does not read
them.

The viewer's `EngineCameraPreset` consumes the subset it needs (presets, zoom bounds, FOV, pitch
limits, zoom duration). The remaining attributes — drift, height softness, gamepad speeds — are
read and dumped but not yet applied; they are listed above so the gap is explicit.
