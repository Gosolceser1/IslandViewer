# Serp Notification Infotip (Anno 117)

Companion mod for **`Cheat Keybinds (Serp)` 1.14.0** (`ModID cheat-keybinds-serp`).

## What it changes

Exactly one leaf value per trigger: the `Infotip` of the notification inside the trigger.

```xml
<ModOp Type="replace" GUID="1500001201"
       Path="/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification/Values/SideNotification/Infotip">
  <Infotip>500664</Infotip>
</ModOp>
```

30 triggers: `1500001201`–`1500001214`, `1500001252`, `1500001253`, `1500001260`–`1500001273`.
`1500001256`/`1257` are `ActionChangeReputation`, not notifications, and are not touched.

Nothing else is written: `IconAsset`, `NotificationSideTitle`, `IsSilent`, `IsArchivable`,
`HasJumpLocation`, the whole `BaseNotification` block, the trigger condition and every text stay
byte-identical to the other mod's version.

> Version 1.0.0 of this mod merged the whole `SideNotification` node instead. That is what broke the
> notifications, and it is why 1.0.1 replaces only the leaf element.

## Why

His bodies are 62–177 characters, but a side notification is a fixed-size toast: the text label has
`MaxLineCount` / `MaxCharCountPerLine` and `VerticalOverflow = Ellipsis`
(`data/ui/studio/generated/notificationsscene`), so everything past the visible lines becomes `…`.

The triggers also set `Infotip=0`. Vanilla keeps the tooltip on 122 of 136 side notifications
(`SideNotification` template → `Infotip 500664`); the 14 that disable it all have texts of ≤102
characters. Restoring the field is the smallest way to give the cut text a place to live.

## Install

Copy `serp-notification-infotip` next to `Cheat Keybinds (Serp)` in the game's `mods` folder.
It requires `cheat-keybinds-serp` and loads after it.

## Test

1. Start the game, load a save.
2. `Alt+C` / `Home` selects the next cheat → the toast appears as before, unchanged.
3. **Hover the toast** → the notification tooltip should open with the full text.
4. If the tooltip stays empty, we drop this and shorten the texts instead (title = cheat name,
   body = the `Normal/alternativ` hint only).

## Uninstall

Delete the folder. `SafeToRemove: true`; the other mod's `Infotip=0` returns.

## Verification (offline, loader patcher)

Serp's patches applied first, then this mod:

* 30/30 triggers have `Infotip 500664`
* 30/30 `SideNotification` nodes identical to Serp's, except that one leaf
* `BaseNotification` identical on all 30
* example after patch: title `1500000000`, icon `500271`, `IsArchivable 0`, `IsSilent 0` (untouched)
