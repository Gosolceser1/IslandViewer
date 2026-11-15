# Notification Full Text (Anno 117)

A side notification in Anno 117 is a **fixed-size toast**. It cannot be expanded, and clicking it
does not reveal the rest of the message. This mod gives the message a surface that *can* hold it:
the large `MainNotification` banner.

## What the game actually allows

| question | answer |
|---|---|
| Is the text capped at N characters? | No. It is a Phoenix label with a fixed line budget: `MaxLineCount`, `MaxCharCountPerLine`, `VerticalOverflow = Ellipsis` (`Anno117.exe` file offsets `0x6358290`, `0x63582A0`, `0x6359180`). Overflow becomes `…`. |
| Can I click to expand it? | No. The toast is `rdgs.CActiveNotificationPopup`, which exposes only `IconTextData`, `BtnData`, `BtnHide`, `BtnMute`, `BtnJumpToIsVisible`, `IsStopTimer`, `NotificationTones`. There is no expand action. |
| Do vanilla notifications expand? | No. 136 vanilla `SideNotification` assets use the same toast; their texts reach 279 characters (`Diplomacy_PeaceDeclaredBetweenRivals_withPlayerAlliance`). |
| What fields does a side notification have? | `IconAsset`, `NotificationSideTitle`, `IsArchivable`, `IsSilent`, `IsWarning`, `Infotip`, `ForceOpenArchive`, `HasJumpLocation` — none of them changes the text area. |
| Where does long text fit? | In `MainNotification` (large banner, vanilla `501688 MilitaryResultNotification` / `5348 Notification City Status`), which has its own `Title` plus `NotificationText`. |

The only other per-notification text surface is the tooltip: `SideNotification` binds
`Infotip 500664` (`SideNotificationInfoTip`, an empty `InfoTip` asset whose content is built at
runtime). That is why this mod keeps the `Infotip` field on the toast variant.

## What the mod ships

```
notification-fulltext/
  modinfo.json
  data/base/config/export/assets.xml      two demo notifications + keybinds + patch block
  data/base/config/gui/texts_german.xml   German text LineIds
  data/base/config/gui/texts_english.xml  English text LineIds
```

* `2001100001` — demo **side** notification (`Alt+F9`): the same long text in the normal toast,
  so you can see the `…` cut.
* `2001100002` — demo **main** notification (`Alt+F10`): the same long text as a banner.

Both keybinds are added to `ShortcutConfig` `2001271` the same way the working
"Cheat Keybinds (Serp)" 117 mod does it. They are `Configurable=1`, so you can rebind them under
Options → Controls.

The two demo notifications and the keybind `ModOp` are there so you can see the difference before
patching your own asset. Delete the `<ModOp Type="add" GUID="2001271" …>` block and the two demo
`<Asset>` nodes before you publish the mod to other players.

## Install

Copy the `notification-fulltext` folder into one of the mod folders and restart the game:

* `<Steam>\steamapps\common\Anno 117 - Pax Romana\mods\`
* or `Documents\Anno 117 - Pax Romana\mods\`

`modinfo.json` must sit in the top level of the mod folder. `Anno` must be `8` for 117.

Check `Documents\Anno 117 - Pax Romana\mods\mod-loader.log` (or the log in the mod folder you used)
after starting; a patch that does not match prints a warning there.

## Test

1. Load any save.
2. Press `Alt+F9` → toast, text ends in `…`.
3. Press `Alt+F10` → banner with the complete text.
4. Hover the toast from step 2 → the notification tooltip opens (it is the only surface that
   survives the truncation for a side notification).

## Use it for *your* notification

Open `data/base/config/export/assets.xml`, find the commented block marked
`THE ACTUAL FIX FOR YOUR OWN NOTIFICATION`, uncomment it and set `TARGET_GUID` to your
`Notification` asset's `<Standard><GUID>`. Keep your own title/body LineIds instead of
`2001100012` / `2001100013` if you have them. Options that stay untouched because only the
`NotificationType` subtree is replaced: icon, priority, `IsArchivable`, topic.

If you only want the toast tooltip and not the banner, use the second commented `ModOp` instead; it
merges `Infotip 500664` into your `SideNotification` block.

## Building a notification that always fits

* Title: the headline only (`NotificationSideTitle` / `MainNotification/Title`).
* Body: what the player must act on, in the first two lines (`NotificationText`).
* Everything else: the tooltip (`Infotip`) or a `MainNotification`.

## Uninstall

Delete the folder. `GameSetup.SafeToRemove` is `true`: no save data is touched. The keybinds and
texts disappear with the mod; a save taken with the mod loads without it.

## GUIDs

The demo uses `2001100001`, `2001100002` and text LineIds `2001100010`–`2001100021`. Before
publishing a mod, register your own range at <https://github.com/anno-mods/GuidRanges> and renumber.
