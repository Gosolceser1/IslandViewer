# Serp Cheat Character Notifications

Turns every notification of **Cheat Keybinds (Serp)** into a `CharacterNotification` popup, so the
complete cheat description is shown in one window instead of a 3-line side-notification toast.

* 14 cheat descriptions: full text, and **the cheat's own icon in the portrait slot**.
* 16 failure messages: full text + a warning icon in the portrait slot.
* No character face, no reward row, no `+1`.
* Serp's texts are untouched — each trigger keeps its own text id.

## How the icon gets into the portrait slot

`CharacterNotification` has no icon field; its large visual is `Profile` → `Participant/Portrait`.
Vanilla already ships 2D portraits: a `Portrait` asset without `OasisCharacterId` displays its
`Standard/IconFilename` (e.g. `Unknown Character Portrait` 38676, the hooded silhouette used by
`Neutral Player`). This mod uses exactly that:

* 15 `Portrait` assets `1500001401`–`1500001415`, each `Standard/IconFilename` = one cheat icon and
  no 3D character id;
* 15 participants `1500001451`–`1500001465` (`Participant Narrative Character (Can Not Own Objects)`),
  each `Participant/Portrait` = its portrait, `Standard/IconFilename` = the same icon;
* each trigger's `Profile` = its participant.

Both the portrait and the participant carry the icon path, so the slot resolves the same icon whether
the popup reads the portrait asset or the participant's icon.

## Requirements

* Anno 117, game data version 8.
* `Cheat Keybinds (Serp)` (`cheat-keybinds-serp`); loaded in the late phase (`LoadAfter: ["*"]`) so
  his triggers exist before this mod patches them.

## Files

```
data/base/config/export/assets.xml   # 30 new assets + 60 notification ModOps
modinfo.json
```

## Design limits (measured)

`CharacterNotification` supports exactly `Profile`, `NotificationTextGroupFemale`,
`NotificationTextFemale`, `IsInvisible`, `IsArchivable`, `RewardList` — there is no icon field for
the portrait slot. `RewardList` is the only 2D icon row, and it always renders an `Amount` (`+1`),
which is why this mod does not use it.

See `docs/anno117/NOTIFICATIONS.md` §15–16 for the full evidence.
