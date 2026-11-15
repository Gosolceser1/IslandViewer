# Serp Cheat Notifications (Anno 117)

Companion mod for **`Cheat Keybinds (Serp)` 1.14.0**. It changes no cheat, no key and no gameplay
value — only how the notification text is delivered.

## Why

The side-notification toast holds **3 lines of ~22 characters** and that limit is a **compiled engine
default** (`MaxLineCount = 3`, `VerticalOverflow = Ellipsis`). Measured, not assumed:

* `data/ui/studio/generated/notificationsscene` contains **no** text-layout property value — all 110
  engine schema names and 232 PWL property names, tested as `CRC32(name)`, return 0 hits;
* the Phoenix library (`data/ui/pwl/**`, 88 JSON assets) has no `MaxLine`/`LineCount` field at all;
* `NotificationConfiguration`, `NotificationsScene` template and `DefaultFlyoutHeightOffset` hold
  timings/icons/prompts only;
* Lua exposes `phoenix.VerticalOverflow` etc. as bare integer aliases — no widget access.

So no asset, template, JSON or Lua field can raise the cap, and a 100+ character description can never
fit one toast.

## What it does

**Selection notices** (the 14 cheats) are delivered as **2–4 consecutive toasts** — the full text, not
a shortened one. Part 1 replaces the body text of the trigger, parts 2..n are extra
`ActionNotification` actions on the same trigger (the mechanism vanilla's `NotificationChain` uses,
71 vanilla assets). Text is chunked at word boundaries so every part is ≤ 68 characters.

**Precondition-failure notices** (14) are hints; they are replaced by ≤ 66-character versions so they
fit a single toast.

Both languages: 50 text entries each, German and English.

## Load order

Late phase — `"LoadAfter": ["*"]` — so it applies after every normal mod, including other patches to
the same cheat-mod triggers. `Require: cheat-keybinds-serp`.

## Test

1. Restart, load a save.
2. `Alt+C` / `Alt+B` to a cheat → its text arrives as 2–4 complete toasts, no `…`.
3. `Alt+V` executes; if a precondition is missing you get one short hint toast.

## Uninstall

Delete the folder, or prefix it with `-`. `SafeToRemove: true`; his mod keeps its own long texts.

## Verified offline (loader patcher, Serp's patch applied first)

```
assets modops: 50        (14 body replacements + 22 extra actions + 14 failure replacements)
texts: 50 per language, longest 64 (DE) / 68 (EN)
action counts per trigger: 1 coin 3, 2 goods 3, 3 workforce 3, 4 buildcosts 3, 5 upgrades 2,
   6 fertility 2, 7 recruitment 3, 8 monument 2, 9 research 3, 10 research all 3,
   11 items 1, 12 owner 3, 13 emperor 2, 14 diplomacy 3
text ids sequential per trigger, no collisions with vanilla or his mod
```
