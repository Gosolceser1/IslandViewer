# Evidence images

Game: 117        Topic: notification
Status: current
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -
Screenshots and measurement output behind the numbers in `docs/NOTIFICATIONS.md` §16 and the mod README.
All are 4K captures (3840×2160) or crops of them, unless noted.

## Slot fit (sub-pixel)

| file | what it shows |
|---|---|
| `overlay-goods.png`, `overlay-ship.png`, `overlay-fertility.png`, `overlay-diplomacy-fitted.png` | a source PNG warped through the fitted affine and composited onto the screenshot — the 1 px edge in the difference is the fit residual (≤ 0.4 px) |
| `verify-16-29-13.png`, `verify-16-28-11.png` | the same verification on two independent captures |
| `grid.png`, `grid2.png` | 25 px grids over the medallion used for the first manual reading |

## Medallion geometry

| file | what it shows |
|---|---|
| `med-16-29-13.png` | medallion crop with the fitted face circle |
| `maskrim-16-29-13.png`, `gold-16-29-13.png` | mask/rim and gold-ring detection used by the circle fit |
| `zoom-medallion.png`, `zoom-square.png` | zoomed medallion (empty) and the square glyph, used to read edges |

## Composition

| file | what it shows |
|---|---|
| `options.png` | A/B/C compositions (max without spill / centred / balanced) |
| `rule_ship.png` (in `docs/` root if present) | portrait-rule composition on the empty-medallion shot |
| `cmp_coins_raw.png`, `cmp_coins_port.png`, `cmp_diplomacy_raw.png`, `cmp_diplomacy_port.png` | raw untouched texture vs the game's 2D-portrait composition |

## Typography

| file | what it shows |
|---|---|
| `popup_zoom.png` | the working CharacterNotification popup |
| `text_zoom.png`, `lines.png` | stroke-weight comparison that proved `<b>` is ignored by the notification text widget |

## Icons

| file | what it shows |
|---|---|
| `sheet.png` | contact sheet of all 15 source icons that were chosen |
