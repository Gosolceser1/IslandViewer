# Cheat Keybind Display (Anno 117)

Companion mod for **`[Cheat] cheat-keybinds-serp`**. It does not add or change a cheat — it makes the
existing ones *show* something.

## Problem

In that mod every keybind entry carries the same label, `Cheat Keybind` (LineId `1500000000`), so
Options → Controls shows 25 identical rows, and pressing a key gives no feedback at all.

## What this mod changes

For each of the 25 active keybind items in `ShortcutConfig` `2001271`:

1. **`<Text>`** → its own LineId, so Controls shows a real name
   (e.g. *Cheat: ignore building costs*).
2. **`<Command>`** → the original command plus a guarded notification:

```xml
<Command>Cheat.GlobalCheats:ToggleIgnoreBuildingCosts();if Cheats and Cheats.ShowNotification then Cheats:ShowNotification(2001300003) end</Command>
```

3. **25 notification assets** (`2001300000`–`2001300024`, one per keybind, all `IsSilent`) carrying
   that name as the title, so the press produces a real notification.

### Why `ShowNotification` and not `ShowOnScreenText`

The first version appended `Cheats:ShowOnScreenText(<id>)`. In a live session the game logged

```
Fire Shortcut Cheat.GlobalCheats:ToggleIgnoreBuildingCosts();Cheats:ShowOnScreenText(2001200003)
```

for every press, with no error and no text on screen. `ShowOnScreenText` is listed in the 117 Lua
stub (`rdgs.CCheatBindings`) but the string does not exist in `Anno117.exe`, while
`ShowNotification` does. So the feedback now uses the notification system, which is also the surface
the game itself uses for this kind of message.

The call is **guarded** (`if Cheats and Cheats.ShowNotification then … end`). If a future build removes
the binding, the cheat still executes — only the message is skipped.

## Keybinds and labels

| key | label |
|---|---|
| F11 | reload mods |
| Alt+Home | upgrade check |
| Ctrl+Shift+End | debug cheat page |
| Ctrl+Insert | ignore building costs |
| Ctrl+Shift+Insert | ignore fertilities |
| Alt+Delete | ignore threats |
| Alt+Shift+Insert | unlock everything |
| Alt+Insert | +1,000 denarii |
| Shift+Insert | +100,000 to storage |
| Shift+End | instant recruitment |
| Ctrl+End | monument upgrade |
| Insert | change population |
| Alt+End | all research |
| Shift+Home | finish current research |
| Ctrl+Shift+Home | shorten emperor quest timers |
| Ctrl+Home | factory fertility |
| Home | all items |
| Shift+PageUp | productivity |
| Shift+PageDown | incidents |
| Ctrl+PageUp | heal selection |
| Ctrl+PageDown | damage selection |
| Alt+Shift+Delete | invincible selection |
| Shift+Delete | diplomacy cooldowns |
| Ctrl+Shift+Delete | quest timers |
| Alt+PageDown | earlier major incidents |

## Install

Copy `cheat-keybind-display` next to `[Cheat] cheat-keybinds-serp` in

* `<Steam>\steamapps\common\Anno 117 - Pax Romana\mods\`
* or `Documents\Anno 117 - Pax Romana\mods\`

`modinfo.json` requires `cheat-keybinds-serp` and loads after it (`Dependencies.LoadAfter`), so the
items exist before this mod patches them.

## Test

1. Restart the game (patches are read at start; the mod loader log must list both mods).
2. Options → Controls: the entries read *Cheat: ignore building costs*, *Cheat: +1.000 Denare*, …
3. Load a save, press `Ctrl+Insert`: the cheat toggles and a notification titled
   *Cheat: ignore building costs* appears.
4. If the name changed but no notification appears, the mod loader applied the XML but the game
   dropped the notification: check `mods\mod-loader.log` and the game log
   (`Documents\Anno 117 - Pax Romana\log\Anno117_LOGFILE_*.log`) for the `Fire Shortcut …` line —
   it shows the exact command that ran.

## Uninstall

Delete the folder. It changes no save data (`SafeToRemove: true`). With it removed, the cheat mod is
back to its original labels and silent behaviour.

## Notes

* Matching is by the **original** command string. If Cheat Keybinds (Serp) changes a command in an
  update, that one `ModOp` stops matching — the loader prints a *no match* warning and only that
  keybind loses its label/notification.
* Text LineIds `2001200000`–`2001200024` (names) and `2001200099` (body) are new, so are the
  notification GUIDs `2001300000`–`2001300024`. They do not exist in the shipped data.
* The mod is additive: it never edits the other mod's files, so that mod can be updated or
  re-downloaded without breaking this one.
