# Cheat Keybinds (Serp) 1.15.0 — notification rework

This is Serp's mod (same ModID `cheat-keybinds-serp`, same keybinds and cheats) with the notification
layer reworked. Drop it in as a replacement for `Cheat Keybinds (Serp)`; do not keep a second copy of
the mod active.

Two parts in one `assets.xml`:

| part | origin | content |
|---|---|---|
| 1 | **Cheat Keybinds (Serp) 1.14.0 by Serp** | his ModOps, keybinds, Lua, 12 language files |
| 2 | notifications (vadim) | 15 framed icons, 15 profiles, 28 confirmation triggers, 30 failure triggers, 14 selection overrides, texts × 12 languages, Lua routing |

Part 1 is Serp's `assets.xml` verbatim; part 2 is appended after it in the same file, so the triggers
exist before the notification overrides run — no second mod, no late-phase dependency.

## Selection vs. execution

| key | result |
|---|---|
| `Alt+C` / `Alt+B` | compact toast (Serp's 3-line side notification): **cheat name + "Selected."** — nothing is executed |
| `Alt+V` | character popup: **name / effect / "Normal action executed."** |
| `Alt+G`, cheat has an alternative | character popup: **name / alternative effect / "Alternative action executed."** |
| `Alt+G`, cheat has no alternative | character popup: **name / "No alternative is available." / "Nothing was executed. Press Alt+V for the normal action."** — **nothing runs** |
| any failure | character popup with the failed cheat's icon: **name / reason / "Execution failed."** |

Selection is a toast again (no full-size popup while cycling); the character popup is reserved for
results, warnings and failures. The cheat name is the first line of every execution message, the effect
the second, the state the third.

`Alt+G` never executes the normal action: the 8 cheats whose Lua ignores the alternative flag
(build costs, upgrades, fertility, recruitment, monument, items, takeover, diplomacy cooldowns) are
blocked before execution (`NoAlternative` in the Lua) and only show the warning.

Where the effect line has a `prefix: a / b` shape (coins, goods, emperor reputation), it is split and
only the direction that ran is shown: `+100,000` vs `−100,000`.

## Icons

Fitted on the 4K screenshots with sub-pixel edges (4 shots, 2 builds, residuals ≤ 0.4 px):

```
screen_x = 110.77 + canvas_x * 0.73190
screen_y = 138.11 + canvas_y * 0.61186
```

* quad **374.73 × 313.27** at screen (110.77, 138.11), stretch **1.1962** (pre-squash 0.8360)
* medallion face: **⌀306.8**, centre screen (279.17, 367.24) = **canvas (230.1, 374.5)**
* the quad's bottom (451.4) is **69 px above the face bottom** (520.8)

The composition is the **game's own 2D-portrait rule**, measured from all 8 shipped character portraits
(1024×1024, alpha):

| | shipped portraits | mod icons |
|---|---|---|
| subject height | 0.786 – 0.856 (median **0.802**) | 0.67 – 0.80 |
| bottom edge | **0.999** (all 8) | 0.977 – 0.998 |
| horizontal centre | 0.468 – 0.561 (median **0.508**) | 0.496 – 0.500 |

So each icon is: alpha-bbox crop → scaled to 80.2 % of the canvas height → **bottom-aligned** →
**horizontally centred**. No pre-squash and no manual offset: the slot's 1.196 stretch applies to the
icons exactly as it does to the game's own portraits.

| # | cheat | source art |
|---|---|---|
| 1 | coins | narrative item coin |
| 2 | all goods | All Goods Icon (storage) |
| 3 | workforce | Icon Attribute Population |
| 4 | build without material checks | Construction (tools) |
| 5 | upgrade without requirements | Icon Upgrade (arrow up) |
| 6 | factory fertility | Missing Fertility |
| 7 | complete ship/unit | Noti Ship (penteconter) |
| 8 | monument phase | Noti Monument (colosseum) |
| 9 | current research | Tech Effect Icon (knowledge) |
| 10 | all research | Tech Icon Gate (eureka) |
| 11 | random items | Governor Request Gift |
| 12 | takeover | Noti Hostile Takeover (flag) |
| 13 | emperor reputation | Noti Attractiveness (lyre) |
| 14 | diplomacy cooldowns | Noti Diplomacy (sealed scroll) |
| — | context-free failures | Noti Generic Warning |

## Runtime log (real-time numbers)

The popup text cannot contain live values: `ActionNotification` exposes only `Notification` and
`PerformIntegrityCheck`, placeholders such as `[NotificationContext …]` need an event context that a
trigger does not carry, and the engine has no runtime-text API (`ShowNotification` / `ShowTextPopup`
are absent from `Anno117.exe`). What the game state actually changed is written to the log/console:

```
CheatKeybinds_Serp #01 | normal
  before: 3412300
  after:  3512300
  delta:  100000
CheatKeybinds_Serp #04 | state after: true
```

Probes: #1 shared treasury (`Economy.MetaStorage:GetStorageAmount(1010017)`), #3 island workforce total
(`AreaWorkforce.Workforces`), #4 ignore-building-costs state (`Cheat.GlobalCheats.IgnoreBuildingCosts`).
Every probe is pcall-wrapped, so a missing API just skips its line.

Where to look: the game log (`Anno117_LOGFILE_*.log`) or the in-game console (Shift+F4) if
`console-ubi` is installed.

## Texts

* Selection toasts: ids `1500003001`–`3014`, cheat name + "Selected.".
* Execution confirmations: ids `1500003101`–`3128` (name / effect / state per cheat and direction).
* Failure popups: ids `1500003201`–`3256`, **name + Serp's reason + "Execution failed."**, one trigger per
  (cheat, reason) pair — 35 triggers `1500001701`–`1756`, selected by the Lua `FailureGUIDs[index][reason]`
  table, so the failed cheat is named in the text as well as in the icon.
* Cheat names are a new localised table (14 × 12 languages); effects come from Serp's own first line,
  so his wording and translations are reused. His files are never edited.

The long explanations (Serp's second line) are no longer shown in game — they live in this README and
in the original texts. Adding them back as a fourth popup line is a one-line change if wanted.

## Why not a subtitle

`NotificationSubtitle` is a `ScriptId` + `AudioTextPool` field, timed by
`FallbackSubtitleDisplayTimePerChar` (50 ms per character) — built for voiced lines, can disappear on
its own. Details stay in the body text.

## Rebuilding

`build.py` regenerates the whole mod from the base mod + the game's own data:

```
python build.py                     # build into this folder
python build.py --install           # build and copy into the game's mods folder
python build.py --serp <folder>     # merge a different base version (e.g. Serp 1.15.0)
```

It extracts the icon textures with `RdaConsole` + `texconv`, pads them with PIL, merges the base
`assets.xml`, appends the notification ModOps, regenerates the 12 text files and the Lua table, then
validates the result with `xmltest.exe` (77 checks).

## Legacy

The earlier add-on ModID `serp-cheat-keybinds-notifications-vadim` is obsolete; this build carries
Serp's own ModID so the game profile, keybindings and savegame flags stay attached to the same mod.

Serp's own `ReadMe.txt` is kept unchanged next to this file.
