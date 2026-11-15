# Graphics settings — the viewer binding table

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

One table for wiring the shipped menu: each control, the exe slot it writes, the maximum, where the
engine applies it, and whether the value is game data or user state. Sources: `assets.xml`
`SettingsMenu` `GraphicSettings` (19 controls, read by `--dump-settings`), the exe tables at
`0x145f046a0`/`0x1451e3780`, and `ENGINE-SETTINGS-APPLY.md`.

## The 13 engine options

`CEngineSettings + 0x4c + 4*index`, `u32`. Maxima are `0x1451e3780` except where noted.

| idx | option | field | max | shipped control | choices | apply path |
|---:|---|---|---:|---|---|---|
| 0 | Water | `+0x4c` | 2 | Water Quality | 3 | `0x14f8dc270` |
| 1 | Lighting | `+0x50` | 3 | Lighting Quality | 4 | `0x14f8db900` (SSAO preset) |
| 2 | Shadow | `+0x54` | 4 | Shadow Quality | 5 | `0x14f8dcd00` |
| 3 | Terrain | `+0x58` | 2 | Terrain Quality | 3 | `0x14f8dd560` |
| 4 | Texture | `+0x5c` | 2 | Texture Quality | 3 | inline: `+0x180 = 2 − tier` |
| 5 | Anti-Aliasing | `+0x60` | **3**\* | Anti-Aliasing | 4 | inline slot copy |
| 6 | SMAA | `+0x64` | 1 | *(no control)* | — | inline slot copy |
| 7 | Shader | `+0x68` | 2 | Shader Quality | 3 | inline slot copy |
| 8 | PostEffects | `+0x6c` | 1 | Post-Processing | 2 | inline: six booleans `+0x184…+0x189` |
| 9 | VSYNC | `+0x70` | 1 | Enable V-Sync | toggle | inline slot copy |
| 10 | Object | `+0x74` | 4 | Object Quality | 5 | `0x14f8da980` (LOD floor `+0x80`) |
| 11 | ViewDistance | `+0x78` | 4 | View Distance | 5 | `0x14f8db090` (tier record `0x58` stride) |
| 12 | FSRUpscaling | `+0x7c` | **5**\* | FidelityFX Super Resolution | 5 | inline slot copy |

\* **Anti-Aliasing** is the one dynamic cap: `min(3, ViewDistanceTierCount − 1)` in
`CGraphicsSettings_ApplyAndClamp` (`0x141c35770`). **FSRUpscaling** is the one off-by-one: 5 choices
but max 5 (0…5), recorded as open.

## The preset row

`GraphicsQuality` is a separate enum, not one of the 13: six `char*` at `0x145e64f08` —
`Low`, `Medium`, `High`, `VeryHigh`, `UltraHigh`, `Custom` (index 0…5). It selects a row of 13
`u8` values; the row is what the apply step copies into the 13 slots. The menu has exactly those six
choices.

## Game data vs user state — the rule the viewer must follow

| item | where it lives | viewer rule |
|---|---|---|
| option list, indices, maxima, apply fields | exe (tables above) | read from the exe; never invent |
| shipped menu controls and their choices | `assets.xml` `SettingsMenu` in `maindata` | read; never hardcode |
| the six preset rows (6 × 13 `u8`) | the client config document, not `maindata` | **user state**: read as configuration, label it, never present it as shipped data |
| absent preset rows | `0x7fffffff` sentinel written by `CEngineSettingsCtor` (`0x141c34cd0`) | apply the engine's rule: `cmovge` selects the **highest** tier; print the omission, do not substitute a plausible row |

The engine does not seed the preset rows (the constructor writes only the sentinel), and no
`maindata` XML scanned so far contains them. A viewer that wants a default must either read the
user's config or report `RenderOmission` and use the engine's unset rule.

## Controls outside the 13

`Window Mode`, `Gamma`, `Fix Sun Position`, `No Italics`, `Only Use Sans-Serif Fonts` are shipped
controls but not in the 13-option table. `Crowds` (`Options Feedback`) is an `engine.ini` key, not
one of the 13. SMAA is the reverse: in the 13, no menu control.

## Verification

- `SequenceCore --dump-settings "<game>"` prints the 19 controls and their shipped choices.
- `ENGINE-GRAPHICS-OPTION-TABLES.md` has the table addresses and the menu cross-check.
- `ENGINE-SETTINGS-APPLY.md` has the per-option fields, tier values, change bits and the six helper
  bodies.
