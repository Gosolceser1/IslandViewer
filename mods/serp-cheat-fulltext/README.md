# Serp Cheat Fulltext (Anno 117)

Shows the **complete** description of the cheat currently selected in *Cheat Keybinds (Serp)* —
not the cut-off part.

## Why a popup and not the notification

The side-notification toast is a fixed-size label: `MaxLineCount` / `MaxCharCountPerLine` /
`VerticalOverflow = Ellipsis` (`data/ui/studio/generated/notificationsscene`). Serp's bodies are
129–177 characters, so the toast can only ever show a part of them — no asset field, no scaling and
no clicking changes that.

A `TextPopup` is a scrollable page (`Type = ScrollVertical01`), so it holds the whole string.

## What it adds

* 14 `TextPopup` assets (`2001500001`–`2001500014`), one per selectable cheat, each showing the
  **same text LineId** the cheat mod already uses (`1500001221`–`1500001232`, `1254`, `1255`).
* 14 `Trigger` assets (`2001510001`–`2001510014`): `ConditionAlwaysTrue` +
  `ActionTriggerTextPopup` → the popup, `AutoRegisterTrigger = 0` (only fires when asked).
* One keybind, `Alt+H` → `SerpCheatFulltext.Show()`.
* `data/serp_cheat_fulltext.lua`: reads `CheatKeybinds_Serp.ActiveCheat` (his module, same Lua state),
  maps it to the matching trigger and calls
  `Conditions:RegisterTriggerForCurrentParticipantNet(<trigger>)` — the same call his own
  notifications use.

**Nothing of his mod is patched.** No asset, text, keybind or script of `Cheat Keybinds (Serp)` is
modified; its notifications and keys behave exactly as before.

## Install

Copy `serp-cheat-fulltext` next to `Cheat Keybinds (Serp)` in the game's `mods` folder.
Requires `cheat-keybinds-serp`, loads after it.

## Test

1. Start the game, load a save.
2. `Alt+C` / `Home` cycles the cheat → his toast appears, as usual.
3. `Alt+H` → a scrollable popup with the **whole** text of the selected cheat.
4. Cycling to another cheat and pressing `Alt+H` again shows that cheat's text.

`Alt+H` is unused in vanilla (`<KeyType>Alt;H</KeyType>` appears 0 times in the shipped
`ShortcutConfig`) and can be rebound in Options → Controls.

## Uninstall

Delete the folder. `SafeToRemove: true`; the keybind and the popups disappear, his mod is untouched.

## Verified offline (loader patcher)

```
TextPopups added: 14      Triggers added: 14
popup type      : ScrollVertical01
popup page      : 1500001221          (his text id, unchanged)
trigger condition: ConditionAlwaysTrue
trigger action  : ActionTriggerTextPopup -> 2001500001
auto register   : 0
keybind item    : SerpCheatFulltext.Show() | Alt;H | text 2001500099
```
