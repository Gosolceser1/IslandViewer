# Anno 117 — notifications: everything we know

Game: 117        Topic: notifications
Status: current
Last verified: 2026-11-15 (MD5 compared against the master)
Supersedes: NOTIFICATIONS-STUDY.md, NOTIFICATIONS-SIDE-UI.md        Superseded by: -

Master document. Supersedes `NOTIFICATIONS-STUDY.md` and `NOTIFICATIONS-SIDE-UI.md` (both merged here
and deleted). Install measured: `v3.0.1733841.313942` (build string
`Anno8 Steam GoldmasterSteam Win64 Retail v3.0…`).

Sources: `assets.xml`, `templates.xml`, `properties-meta.xml`, `texts_german.xml`,
`data/infotips/export.bin`, `data/ui/pwl/**` (88 JSON), `data/ui/studio/generated/*` (4,824 scenes),
`script.rda` (2,535 Lua files), `Anno117.exe` (396 MB), `Anno1800.exe` (431 MB), the mod
`Cheat Keybinds (Serp) 1.14.0`, the loader's own `xmltest.exe`, and in-game screenshots.

Each claim is either **measured** (file/offset/GUID quoted) or **inferred**.

---

## 1. Notification types (measured)

| template | assets | text fields used | chars | surface |
|---|---:|---|---|---|
| `SideNotification` | 136 | `NotificationText` (132), `Subtitle` (45), `NotificationSideTitle` (19) | 13–279, median 80 | small toast |
| `CharacterNotification` | 33 | `NotificationText` (22), `NotificationTextFemale` (20), `Subtitle` (13) | 141–167 | portrait popup + rewards |
| *(no template → default `CharacterNotification`)* | 266 | `Subtitle` (226), `NotificationText` (111) | 6–271 | same |
| `MajorNotification` | 20 | `Subtitle`/`NotificationText` (16), `SublineText` (18), `HeadlineText` (17) | 24–168 | headline banner |
| `MainNotification` | 2 | `Title`, `NotificationText` | 35 | large banner |
| `OnScreenNotification` | 1 | — | — | floating text |
| `CampaignNotification` | 1 | `CampaignNotificationTitle/Subtitle` | — | campaign banner |

`NotificationType` group: Character, Main, Side, OnScreen, Campaign, Audio, Major, GovernorRequest.

`CharacterNotification` requires a `Profile` — **33/33** vanilla assets set one. `MajorNotification`
needs none (0/20).

## 2. The toast object model (measured)

`rdgs.CActiveNotificationPopup`:

```
IconTextData        -> Icon + CTextData{ Text, ID }      one text object
BtnData             primary / jump-to
BtnJumpToIsVisible
BtnHide
BtnMute
IsStopTimer
NotificationTones
```

No second body field, no expand/detail action. `rdgs.CNotificationsSceneData` hosts **all** types
(`Type` = Character/Main/Side/OnScreen/Campaign/Major) plus per-type data objects, so the toast is a
sub-tree of one scene.

## 3. Where the height comes from (measured)

The toast label is a Phoenix text widget. Auto-stretch is defined by two **enum assets** in
`data/ui/pwl/enums/`:

| enum | values |
|---|---|
| `VerticalOverflow` (`7584EE8B…`) | 0 DeprecatedAutosize (*auto-height*), 1 Ellipsis, 2 ClipPixel, 3 ClipLine, 4 Visible (*all lines*) |
| `TextBoxSizing` (`B761DA4F…`) | 0 TextPlane, 1 DisplayedContent, 2 Largest, 3 Smallest |

The toast uses Ellipsis with a fixed line budget. Measured in game from screenshots: **3 lines,
≈22 characters per line** (`Kontor/Villa: the whol…` is one full line; a 2-line text shrinks the box,
so height adapts up to the cap).

**The cap is a compiled engine default, not data.** Evidence:

| probe | result |
|---|---|
| `notificationsscene` searched for `MaxLineCount`, `MaxCharCountPerLine`, `VerticalOverflow`, `Sizing_Y`, `Overflow_Y`, `TextPlane` … as `CRC32(name)` (110 engine schema names + 232 PWL property names) | **0 hits** |
| all 88 PWL JSONs grepped | `MaxLine` 0 files, `LineCount` 0 files; `TextPlane`/`Overflow`/`Sizing` only in the enums, the `TextSizing` component (`TextSizingFactor`, default 1.0) and `inputtext` |
| `NotificationConfiguration` (`25000040`) | timings only |
| `DefaultFlyoutHeightOffset` (Float) | declared in `properties-meta.xml`, set in **no** asset and **no** template default |
| `NotificationsScene` template | prompt texts/icons only |
| Lua `data/script/types/phoenix.lua` | four integer aliases; no widget classes, no setters (all 2,535 Lua files) |

## 4. Timing (measured)

`NotificationConfiguration` defaults from the template: `Side: Delay 1000, MinDisplayTime 5000,
QueueTimeout 30000`; asset sets `AdditionalDisplayTime 5000`, `QueueTimeout 120000`.
`NotificationDurationSettings` = 2000 / 5000 / 10000 ms (player option Short/Standard/Long).
`FallbackSubtitleDisplayTimePerChar` exists for **subtitles only** — no per-character time for
notifications: a 177-char text gets the same ~7–15 s as a 13-char one.
Serp patches `Side/Delay = 0` globally.

Per-type numbers from the shipped `NotificationConfiguration` (25000040):

| type | MinDisplayTime | QueueTimeout | AdditionalDisplayTime | Delay |
|---|---|---|---|---|
| Character | 3000 | 300000 | 5000 | — |
| Side | inherit | 120000 | 5000 | 1000 (Serp: 0) |
| Major | 5000 | 120000 | 5000 | — |
| Main | 6000 | inherit | inherit | — |
| Campaign | 10000 | inherit | inherit | — |
| Audio | 5000 | 5000 | — | 1000 |

Player setting `NotificationDurationSettings`: Short 2000 / Standard 5000 / Long 10000 ms. A character
popup therefore auto-hides after the setting's time (observed fading in `15:59:57`).
Character tones map to sounds `43255`–`43259` (Neutral/Positive/Celebration/Negative/Critical).

## 5. Flags — the vanilla convention for long text (measured)

`SideNotification` (136 assets):

| flag | vanilla |
|---|---|
| `Infotip` | 122 inherit `500664`, **14 set `0`** — every `0` text is ≤102 chars |
| `IsArchivable` | 132 inherit (`1`), 4 set `0` |
| `IsSilent` | 127 inherit, 9 set `1` |
| `IsWarning` | 123 inherit, 13 set `1` |
| `HasJumpLocation` | 92 inherit, 44 set `0` |
| `NotificationPriority` | 84 inherit; 500 ×22, 800 ×7, 300 ×5, −1 ×5 |

**Rule with zero counter-examples: long text always keeps the tooltip and the archive.**
Tooltip asset `500664 SideNotificationInfoTip` is an empty `InfoTip`, and the `InfoTip` template has
no authored fields → content is built at runtime (**inferred**: that is the intended reading path;
3.0 patch notes mention missing specialist descriptions in the notification infotip).

## 6. How a notification is created (measured)

No Lua creation API. Only 3 non-generated Lua files mention notifications:

* `modules/specialguids.lua` — 22 notification GUID constants (`NotificationCityStatus 5348`,
  `GameSavedNotification 501312`, `NotificationMilitaryResult 501688`, …)
* `types/rdgs.lua` — `NotificationID` alias
* `version/press.lua` — `Conditions:RegisterTriggerForCurrentParticipantNet(87154)`

`CNotificationManager` is read-only: `ByID`, `GetGovernorRequest`, `JumpToLastNotification`,
`PlayAudioGuid`, `PlayProfileNotificationFromOasisID`, `SelectDebugProfile`, `Current`.
`CCheatBindings.ShowNotification / ShowTextPopup / ShowOnScreenText` exist only in stubs — the strings
are absent from the retail exe.

Only path: `CConditionManager.RegisterTriggerForCurrentParticipantNet(assetGUID)` (+ `SatisfyTrigger`)
firing a **Trigger** asset:

```xml
<Asset><Template>Trigger</Template><Values>
  <Standard><GUID>…</GUID><Name>…</Name></Standard>
  <Trigger>
    <TriggerCondition><Template>ConditionAlwaysTrue</Template>
      <Values><Condition/><ConditionAlwaysTrue/></Values></TriggerCondition>
    <TriggerActions><Item><TriggerAction>
      <Template>ActionNotification</Template>
      <Values><Action/><ActionNotification>
        <Notification><Template>SideNotification</Template><Values>…</Values></Notification>
      </ActionNotification></Values>
    </TriggerAction></Item></TriggerActions>
  </Trigger>
  <TriggerSetup><AutoRegisterTrigger>0</AutoRegisterTrigger><UsedBySecondParties>0</UsedBySecondParties></TriggerSetup>
</Values></Asset>
```

Vanilla has 5 trigger-driven notification actions; the rest are quest/sequence `ActionNotification`s.
`NotificationChain` (71 vanilla assets) is the vanilla multi-notification mechanism, structurally the
same as several `ActionNotification` items on one trigger.

## 7. Scene decoding — what was tried and what it proved

Scene naming rule (measured): **`data/ui/studio/generated/<lowercase class name>`** —
`CNotificationsSceneObject` → `notificationsscene`, `CTextPopupSceneObject` → `textpopupscene`,
`CInfotipSceneObject` → `infotipscene`. That is why the literal file names exist in no binary.

Inventory: **4,824 scenes, no duplicate paths** — 2,213 `ui.rda`, 1,914 `zz_patchfiles_300`, 437 `_200`,
239 `_150`, 10 `_210`, 7 `_160`. `notificationsscene` = `ui.rda`, **1,906 B**, one copy. Scenes shipping
through patch archives proves the engine resolves scenes through the same path override as every file.

Format observations (`notificationsscene`):

* magic `PHXSC`; header bytes then differ per scene: `1C 07`, `17 0A`, `1C 00`, `1C 09`; then `01 09 01`
* `0x0B–0x190`: high-entropy block (16-byte GUID-like values, ≈7.1 bits/byte)
* `0x190+`: tag/value stream — one-byte tags with small operands (`40 01`, `42 05`, `08 01`, `51 01`),
  periodic per widget
* tail: plaintext object names, `<len> 01 <name>` — `Notifications_SceneContainer`, `GameContext`,
  `NotificationsScene`; `textpopupscene` also has `Show`/`Hide` states, `infotipscene` has `Show`/`HIde`
  (typo in shipped data)
* controlled diff `daynightscene` ↔ `daynightsceneconsole`: ratio 0.9236, only ~84 differing bytes;
  object records repeat and contain 6-byte references (`cf ed 09 7f 80 02`, `bd a1 46 c3 05 78`,
  `0e 7f 5a 6e 03 60`, `66 2d b7 1b 04 70`)

Reference-scheme probes, all negative:

| probe | result |
|---|---|
| 88 PWL asset GUIDs, 16-byte LE and canonical (and reversed) | 0 |
| GUID prefixes (4 and 8 bytes, head and tail) | 0 |
| `CRC32(name)` of 232 PWL custom-property names (verified 1:1 against `PropertyNameCrc`, 329/329 pairs) | 0 for text properties; 3 `Color` hits are inside `02 00 <4B> 04 70` records |
| `CRC32(name)` of 110 engine schema names | 0 |
| 16-byte blocks of the scene located in the exe | 2 hits (`0x6d63d89`, `0x6cdfed8`) inside the engine's static class metadata (a name pointer there resolves to `OnCurrentEnumValueChanging`) — classes are compiled in, the scene only references them |

**Conclusion:** the scene stores no text-layout value; the notification label runs on the class
default compiled into the exe. Replacing the scene could only help if we could *write* a valid scene
with an explicit override, which requires the class/property table the file does not carry.

## 8. Engine RE — addresses and why the loader is not decompiled

* `rdgs::CNotificationManager::AddNotificationOnScreen` — `engine-tree.tsv` slot `0x14509c6f0`,
  function `0x1403d3440`; resolves into `FUN_1403d26c0` (`0x1403d26c0`–`0x1403d3453`, 1,017
  instructions), called from vtable slot `0x1453f7e70` (`.tls$`). Body is pure virtual dispatch, **no
  string/data references** → title/body/tooltip are fetched through vtables not yet resolved.
* `halo::CSceneLoader::LoadSceneInternal` — log strings at `.tls$` file offset `0x5852688`
  (`Loading scene {}`, `Tried to load scene {} but the file was not found`, `Scene failed. Error code {}`).
  The `engine-tree.tsv` address `0x14422aa50` resolves into an unrelated ICF-folded function because it
  is an **Anno 1800** address (1800's string sits at `0x1454c4d46`), not 117.
* No pointer to either string exists (qword VA, RVA, or RIP-relative) in either exe → the names are
  reached by hash/offset, so no call site can be located.
* Both Ghidra projects (`ghproj_117`, `ghproj_anim`) report `instructions 0` (function stubs only), so
  decompilation at an arbitrary address recovers an unrelated function.

## 9. Mod loader capabilities (from the official docs)

Patchable: `assets.xml` (Replace/Add/Merge/Append/Prepend/Remove, `GUID=`/`Property=` lookups,
`ModValue` calculations, `ModItem` merges, `Condition`, `Group`, `Include`, `AllowNoMatch`),
`templates.xml` (`Template=` lookup), `texts_<lang>.xml`, `data/infotips/export.bin` (via
`export.bin.xml`), `*.cfg`/`*.fc` (1800). Any other file can only be **replaced whole**.

Two load phases; `"LoadAfter": ["*", …]` = late phase, applied after all normal mods.

**No ModOp target exists for `data/ui/studio/generated/*` or `data/ui/pwl/*.json`** — the UI scene and
the Phoenix library are replace-only, and the scene cannot be authored.

## 10. Measured experiments in game

| experiment | result |
|---|---|
| short text (`Coins: +100,000 (Alt+G: −100,000)`, `Research: all (Alt+G: reset)`) | shown **completely**, 2 lines, box shrank → height adapts, cap 3 lines |
| 80-char ruler on cheat #13 | set, but the session log shows no `Fire Shortcut` for it (not read out) |
| `MajorNotification` banner for cheat #13 with his 166-char text | banner shows **only** `HeadlineText` (“Cheat Keybind”) + gear/close; **no body text** → banner layout is headline/subline, not a text block |
| 3 `ActionNotification` actions on one trigger (chain test) | structurally valid (xmltest: 3 actions, texts 2001700001–003), not yet confirmed visually |

## 11. Reference mod: `Cheat Keybinds (Serp)` 1.14.0

* 14 selection triggers (`1500001201`–`1214`, `1252`, `1253`), 14 precondition failures (`1260`–`1273`);
  `1256`/`1257` are `ActionChangeReputation`.
* Lua `notify(guid)` → `Conditions:RegisterTriggerForCurrentParticipantNet(guid)`; selection in
  `CheatKeybinds_Serp.ActiveCheat`; keybinds call the module (`ChangeCheat(±1)`, `StartCheat(alt)`).
* Every trigger: shared title `1500000000`, body 62–177 chars (median 100), `Infotip 0`,
  `IsArchivable 0`, `IsSilent 0`, `HasJumpLocation 0`, `Priority −1`, `IsUnique 1`, `BlockingTime 0`.

Cross-reference:

| | vanilla | his mod |
|---|---|---|
| tooltip | 122/136 on, 14 off (all ≤102 chars) | 30/30 off |
| archive | 132/136 on | 30/30 off |
| priority | mostly 500/800 or inherit; −1 in 5 | −1 on all 30 |
| title | per notification, median 38 | one shared 23-char label |
| `NotificationSubtitle` | 45 use it | never |
| text | median 80, max 279 | median 100, max 177 (DE ≈ EN) |

Unique in the shipped data: long text with both recovery paths switched off, lowest priority and a
fixed timer.

Also relevant: his Lua guards each cheat (`goods_area`, `workforce_area`, `factory_selection`, …). A
cheat that "does nothing" usually logged `not executed: N (reason)` — e.g. 58 × `goods_area` in one
session. `Alt+V` = normal (positive), `Alt+G` = alternative (negative).

## 12. Conclusions

1. A side notification cannot show more than **3 × ~22 characters**; the cap is a compiled default,
   not data. No asset, template, PWL JSON, InfoTip or Lua field raises it.
2. The game's own answers for longer text are the **tooltip** (kept on 122/136), the **archive**, a
   **character popup** (141–167 chars, needs a profile), or a **TextPopup** (≤1,917 chars, scrollable).
3. Timing never adapts to text length.
4. Data-only ways to show the full text: fit it (short version), or deliver it in **2–4 consecutive
   toasts** by adding `ActionNotification` items to the trigger (vanilla `NotificationChain` pattern).
5. A `MajorNotification` banner is *not* a text surface — headline only, verified in game.
6. A true auto-stretch needs a written `PHXSC` scene with an explicit `MaxLineCount`/
   `VerticalOverflow` override; that needs the class/property table, which is compiled into the exe and
   not reachable with the tools used here.

## 13. Delivered

* `[UI] Serp Cheat Notifications` (late phase, `Require: cheat-keybinds-serp`): 14 selection triggers
  delivered as 2–4 complete toasts (full text, chunked ≤68 chars, DE+EN), 14 failure hints shortened to
  ≤66 chars. 50 ModOps, 50 texts per language, verified with the loader patcher.
  **Superseded by `[UI] Serp Cheat Character Notifications` (§16)** — the toast chain splits the text
  across popups, which is exactly what the character popup avoids.
* Glossaries, probes and negative results are above so they are not re-run.

## 14. Open questions

1. Does the runtime fill `SideNotificationInfoTip` (500664) with the full body? (hover test)
2. Exact `MaxLineCount` / `VerticalOverflow` in the compiled class defaults (needs the class table).
3. Could a modified `textsizing_d7973902-…json` (static file replacement) scale the notification text?
   Untested; likely inert because the scene references no PWL GUIDs.
4. Does the 3-toast chain actually render in game (the only unverified link in the delivered mod)?

## 15. CharacterNotification is the answer for long text (measured, in game)

Confirmed in game (`screenshot_2026-11-14-15-07-06.jpg`): one `CharacterNotification` popup shows the
complete 114-character text of cheat #13 (no ellipsis, no second popup). Delivery supersedes the toast
mod: **`[UI] Serp Cheat Character Notifications`** (see §16).

### 15.1 The complete field set — there is no icon field (measured)

`properties-meta.xml:31683-31723` declares the whole `CharacterNotification` property, and it has
exactly five fields:

| field | type | note |
|---|---|---|
| `Profile` | Asset | `NeededProperty: Participant`; 33/33 vanilla assets set one |
| `NotificationTextGroupFemale` | TextGroup | |
| `NotificationTextFemale` | Text | |
| `IsInvisible` | Boolean | |
| `IsArchivable` | Boolean | |
| `RewardList` | Vector | `IconAsset` (Asset), `Infotip` (Asset), `Amount` (Integer) |

There is **no** icon/portrait field. The popup's visual is a portrait widget, not an icon slot.

### 15.2 Why an icon cannot replace the face (measured + inferred)

`CCharacterNotificationPopup` (`data/script/types/generated/rdui/gameobjects/characternotificationpopup.lua`)
owns `CharacterPortrait` (`rdgs.CPortraitData`) and `CharacterSummary` (`CTextData`), plus
`CharacterNotificationRewards`, `IsEmptyRewards`, `IsEmptyMessage`.
`CPortraitData` has `Portrait2D` (string) and `Portrait3D` (`CPortrait3Ddata`).

* 2D/3D selection is set by the C++ popup, not by Lua: none of the 2,535 shipped Lua files calls
  `SetPortrait2D` (only the generated stubs mention it).
* The portrait asset comes from `Profile` → `Participant/Portrait`, a **`Portrait` asset**
  (`PortraitName` text id + `OasisCharacterId` + `Object`). All **74** shipped `Portrait` assets are
  character faces (`data/ui/fhd/base/icon_content/portraits/…`); none is a crest, emblem or logo.
* A `Profile` whose participant has no `Portrait` (`42060`, `167`, `42573`) renders **no face** — the
  popup shows its round medallion frame (screenshot 15:25). That is the only data-controlled way to
  remove the face.
* Conclusion (**inferred**, falsifiable only by disassembling the C++ popup): the portrait slot cannot
  be fed a 2D icon through asset data. `RewardList` is the popup's only 2D icon slot — vanilla never
  fills it (0/33), but it renders (gear `501705` + "+1", screenshot 15:07).

### 15.3 Text capacity

Vanilla character-notification bodies run 141–167 characters (§1), so 177 characters is beyond the
widest measured vanilla case. If a text clips, the remainder goes into `NotificationSubtitle`
(vanilla subtitles reach 271 characters) instead of a second popup.

## 16. Delivered: `Cheat Keybinds (Serp) with Character Notifications` (one mod)

Repo: `mods/serp-cheat-keybinds-notifications/` (ModID `serp-cheat-keybinds-notifications-vadim`,
v3.1.0). **Single mod**: Serp's `assets.xml`, Lua module, keybinds and 12 language files are copied in
verbatim as "part 1"; the notification work is appended as "part 2" in the same `assets.xml`, so the
triggers exist before the overrides run. No second mod, no `Require`, no cross-mod load order.

Deprecated IDs (loader warning if an old copy is re-enabled): `cheat-keybinds-serp`,
`serp-cheat-notifications-vadim`, `serp-cheat-shorttext-vadim`, `serp-chain-test-vadim`,
`serp-banner-test-vadim`, `serp-characternotif-test-vadim`.

Game folder: `<install>/mods/Cheat Keybinds (Serp) with Character Notifications/`; the two previous
folders are disabled with a `-` prefix (`-Cheat Keybinds (Serp)`,
`-[UI] Serp Cheat Character Notifications`).

### 16.1 Icon in the portrait slot — the 2D `Portrait` mechanism (measured + inferred)

`Portrait` assets carry two independent representations: `Portrait/OasisCharacterId` (3D head render,
`characternotification.portraitcam`) and `Standard/IconFilename` (a 2D PNG). **8 of the 74 shipped
`Portrait` assets have no `OasisCharacterId`** and are used as 2D portraits — e.g. `38676 Unknown
Character Portrait` (`portrait_hooded.png`), the profile portrait of `38673 Unknown Character`,
`34 Neutral Player`, `44 General Enemy`. `CPortraitData` exposes `Portrait2D` (string) and `Portrait3D`,
selected by `halo.PortraitVersion { Portrait2D, Portrait3D }`, so the 2D path is a first-class popup mode.

v2.0.0 therefore authors its own 2D portraits instead of a 3D character:

```xml
<!-- 1500001401..1415 -->
<Asset><Template>Portrait</Template><Values>
  <Standard><GUID>15000014xx</GUID><Name>…</Name>
            <IconFilename>…/icon_2d_income.png</IconFilename></Standard>
  <Portrait /><Object><Variations /></Object>
  <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>
  <OwnershipLostReplacement />
</Values></Asset>

<!-- 1500001451..1465, profile -->
<Asset><Template>Participant Narrative Character (Can Not Own Objects)</Template><Values>
  <Standard><GUID>15000014xx</GUID><Name>…</Name><IconFilename>…same icon…</IconFilename></Standard>
  <Text /><Participant><Portrait>15000014xx</Portrait>
    <CompanyIcon>152645</CompanyIcon><DefaultColor>91314</DefaultColor></Participant>
  <ParticipantMessageObject /><Locked />
</Values></Asset>
```

Both the portrait and the participant carry the icon path, so the slot resolves the same image whether
the popup reads the portrait asset (`Portrait2D`) or the participant's icon.

Notification patch (no `RewardList` → no `+1` row):

```xml
<ModOp Type="replace" GUID="TRIGGER" Path="…/ActionNotification/Notification/Template">
  <Template>CharacterNotification</Template></ModOp>
<ModOp Type="replace" GUID="TRIGGER" Path="…/ActionNotification/Notification/Values/SideNotification">
  <CharacterNotification>
    <Profile>15000014xx</Profile>              <!-- icon participant -->
    <IsArchivable>0</IsArchivable>             <!-- keeps Serp's "no archive" intent -->
  </CharacterNotification></ModOp>
```

`NotificationText` is **not** touched: Serp's text id stays, so the full 2-line description renders.

### 16.2 Modloader compliance (`jakobharder.github.io/anno-mod-loader`, checked 2026-11-14)

* 117 path `data/base/config/export/assets.xml`, `modinfo.json` + `README.md` present;
* `Anno: 8`, `Version: 2.0.0`, `ModID: serp-cheat-keybinds-notifications-vadim`, `Difficulty: cheat`
  (the mod adds cheats), `Scripts` block of the base mod kept;
* `LoadAfter: ["*"]` = late phase; `Deprecate` lists the standalone mod and the five superseded
  variants;
* all new GUIDs (`1500001401`–`1465`) inside the mod range 1,337,471,142–2,147,483,647; no new LineIDs;
* new assets use the same `addNextSibling GUID="31973"` pattern Serp's mod uses in this install (no
  `Asset`-element workaround needed);
* legacy `Type="replace" Path=…` ModOps, no `Remove`/`Merge` on containers;
* `xmltest.exe` on the combined `assets.xml` **alone** (input = vanilla asset list): 30/30 PASS, plus
  the 30 trigger assets and the shortcut config — i.e. the single file is self-contained.

### 16.3 Coverage — all 30 of his notification triggers

| # | trigger | icon (asset GUID) | portrait / profile |
|---|---|---|---|
| 1 | `1500001201` coins | `38172` Icon Attribute Income | `1500001401` / `1500001451` |
| 2 | `1500001202` all goods | `501934` All Goods Icon | `1402` / `1452` |
| 3 | `1500001203` workforce | `38966` Icon Attribute Population | `1403` / `1453` |
| 4 | `1500001204` build w/o materials | `500271` Construction (tools) | `1404` / `1454` |
| 5 | `1500001205` upgrade w/o requirements | `29282` Icon Upgrade (arrow up) | `1405` / `1455` |
| 6 | `1500001206` factory fertility | `151458` Missing Fertility | `1406` / `1456` |
| 7 | `1500001207` instant ship/unit | `501372` Noti Ship | `1407` / `1457` |
| 8 | `1500001208` monument phase | `501377` Noti Monument | `1408` / `1458` |
| 9 | `1500001209` current research | `126203` Tech Effect Icon | `1409` / `1459` |
| 10 | `1500001210` all research | `37766` Tech Icon Gate (eureka) | `1410` / `1460` |
| 11 | `1500001211` random items | `68768` Governor Request Gift | `1411` / `1461` |
| 12 | `1500001212` takeover | `501358` Noti Hostile Takeover | `1412` / `1462` |
| 13 | `1500001252` emperor reputation | `501355` Noti Attractiveness | `1413` / `1463` |
| 14 | `1500001253` diplomacy cooldowns | `501369` Noti Diplomacy | `1414` / `1464` |
| 15–30 | `1213`, `1214`, `1260`–`1273` failure messages | the failed cheat's icon; warning only for `1213`, `1214`, `1263`, `1267`, `1270` | `1415` / `1465` |

### 16.4 Improvements in 2.1.0 (vadim)

1. **Effect line — no markup.** 30 new text ids `1500003001`–`3030`, one per notification, generated
   from Serp's own texts in all 12 languages. `<b>…</b>` was tried and **does not render**: measured in
   the 4K screenshot, "cooldowns" on line 1 and line 2 has the same stroke weight, so the widget strips
   the tag (markup in this widget is parsed but has no bold face). Texts are shipped plain.
2. **Failure messages carry the icon of the cheat that failed**, not a generic warning: goods
   (`1260` → `1452`), workforce (`1261`, `1273` → `1453`), items (`1262` → `1461`), fertility
   (`1264` → `1456`), recruitment (`1265` → `1457`), monument (`1266` → `1458`), research
   (`1268` → `1459`), takeover (`1269` → `1462`), emperor (`1271` → `1463`), diplomacy
   (`1272` → `1464`); the warning icon (`1465`) is kept only for "requirement missing" (`1213`),
   "cheat failed" (`1214`), "no object" (`1263`), "foreign object" (`1267`), "no player" (`1270`).
3. **Why not `NotificationSubtitle`.** `NotificationSubtitle` is `Subtitle` (ScriptId) +
   `SubtitlePool` (AudioTextPool), and `NotificationConfiguration.FallbackSubtitleDisplayTimePerChar`
   = 50 ms/char — a voiced-line field with its own timeout. Details stay in the body, so they cannot
   disappear.
4. **XML lesson (caught before shipping):** XML comments may not contain `--`; decorative
   `<!-- ---- x ---- -->` made the combined `assets.xml` unparsable for ElementTree. The build now
   asserts well-formedness and rejects `--` inside comments before writing.



### 16.5 Icon framing — 2.2.0 (in-game finding + fix)

The first in-game screenshots (2026-11-14) show the 2D portrait working, with two defects:

* the popup's portrait quad is **larger than the medallion frame** and is drawn above it — a stock
  1:1 icon (scroll, lyre, flag, gift) spills over the gold rim and onto the panel;
* the flat glyphs (gift, income, storage, population, tools, arrow) are white symbols with no shading.

Fix: the mod ships 15 PNGs at `data/ui/cheatnotifications/icons/<key>.png`, each 512×512 with the
alpha bbox cropped and the art scaled to 72 % of the canvas, then centred on transparency. They are
generated from the shipped textures (`data/ui/4k/.../*.dds` → `texconv` → `PIL`), not hand-drawn.
The participants and portraits now reference the literal mod path instead of `data/ui/fhd/...`.

Path note: stock icons use `data/ui/fhd/...png`, which the texture-set mapper resolves to
`data/ui/4k/..._0.dds`. A literal path that exists in the mod is tried first by
`CTextureManagerFS::LoadTexture` (the log shows exactly that attempt for missing `fhd` PNGs), so the
mod PNG should load as-is; the fallback, if the popup insists on the set mapping, is to ship the same
images as `data/ui/4k/..._0.dds`.

Measured on the 4K screenshot (`15:59:26`): medallion ⌀ ≈ 335 px, scroll art bbox 272 px, i.e. the art
was 81 % of the disc at 68 % content, so the portrait quad is ≈1.19× the medallion. 72 % content puts
the art at ≈86 % of the disc. 3.1.0 also fixed two icon sources that did not match the asset's own
`IconFilename`: `emperor` had been built from `2kimages/3dicons/icon_attractivenessbtn` (a building)
instead of `2kimages/icons/icon_attractiveness` (the lyre the game shows), and `coins` now uses the
narrative-item coin instead of the flat income glyph.

### 16.5.2 Corrected fit — 3.7.0 (sub-pixel, 4 shots, 2 builds)

A dedicated fit over all 4K shots (goods = known square, ship/fertility/scroll independent validations)
gives the exact canvas→screen affine:

```
screen_x = 110.77 + canvas_x * 0.73190      (residual RMS 0.04 px on 4 edges)
screen_y = 138.11 + canvas_y * 0.61186      (residual 0.000 px)
quad     374.73 x 313.27 at (110.77, 138.11); stretch 1.1962; pre-squash 0.8360
face     diameter 306.8, centre (279.17, 367.24) = canvas (230.1, 374.5)
```

Independent checks: fertility base edge −0.30 px; ship NCC registration ±0.1 % / 0.4 px; the older
`15-59-26` build registers with anisotropy 1.1960 (same quad, different PNG composition).

**Hard geometric limit.** The quad bottom is screen 451.4 while the face bottom is 520.8, i.e. the quad
ends 69 px above the coin's lower quarter. For the art to be centred inside the canvas,
`374.5 + H/2 ≤ 512 → H ≤ 275` canvas px = 168 px on screen = **55 % of the face**. A bigger icon can
never be centred; the 232 px build was forced ~32 px high no matter where it was pasted.

3.7.0 composes every icon at **164 px** on screen (≈53 %), pre-squashed 0.836, pasted at canvas
(230.1, 374.5) — verified: all 15 alpha bboxes land at (229–230, 373–374).

Data corroboration (UI scene decode): the medallion is a 280×280-unit mask with a **⌀156-unit** mosaic
face circle tangent to its bottom (`bg_mask_characternotification_portrait_280`, face fit 156.05 units),
drawn with a ⌀160 normal-mapped ring and a ⌀176 outer ring; the quad is 189.2×157.95 units, i.e. 1.21×
wider than tall. No rect exists in the scenes or in `CPortraitData` — the layout is code-side.

### 16.5.1 Quad geometry — 3.2.0 (superseded by 16.5.2)

The 3.1.0 icons still rendered off-centre and 1.2× too wide. Measurement of `screenshot_2026-11-14-16-29-13`
(the storage glyph, a known square in the texture):

| quantity | value (4K px) |
|---|---|
| rendered glyph | 272 × 227 (aspect **1.198**) |
| glyph centre | (302, 332.5) |
| medallion face | ⌀ 298, centre (283.5, 371.5) |
| derived quad | 378.4 × 315.9 at (113, 175) |
| canvas (256,256) → screen | (302.2, 332.9) |
| medallion centre in canvas | (231, 318) |

So the popup **stretches** the square texture into a 1.198:1 quad positioned above the medallion. The
fix in 3.2.0 pre-squashes the art by 0.836 and pastes it centred on canvas (231, 318); all 15 icons now
have their alpha bbox centred there (231±1, 318±1) and render at 232 px ≈78 % of the medallion.

### 16.6 Selection vs. execution — 3.0.0 (from the in-game question)

Serp's Lua fires the same description on selection and on successful execution:

```lua
ChangeCheat(add)   -> notify(NotificationGUIDs[ActiveCheat])
StartCheat(alt)    -> on success: notify(NotificationGUIDs[index])
```

So `Alt+C` then `Alt+G` showed the identical popup twice — and for the cheats whose function ignores
the `alternative` flag (`4/5/6` toggles, `7`, `8`, `11`, `12`, `14`) the action itself is identical too.
Only coins, goods, workforce, current research, all research and emperor reputation have a real
alternative.

3.0.0 separates the two: 28 new triggers `1500001601`–`1628` (two per cheat) with confirmation texts
`1500003101`–`3128` (effect line + one marker word per language), and the Lua success branch now calls
`ConfirmNotificationGUIDs[index][alternative and 2 or 1]`. Selection keeps the description. Failures
keep their existing triggers and icons.

3.3.0 makes the state explicit and fixes the false "alternative":

| key | text |
|---|---|
| `Alt+C/B` | description + `Selected.` |
| `Alt+V` | direction effect + `Executed.` |
| `Alt+G` with alternative | alternative effect + `Executed (alternative).` |
| `Alt+G` without alternative | effect + `No alternative — normal action executed.` |
| failure | reason + `Not executed.` |

Effect lines with a `prefix: a / b` shape (coins, goods, emperor) are split so the confirmation shows
only the direction that ran (`Coins: +100,000` / `Coins: −100,000`); free-form lines stay whole. The
8 cheats whose Lua ignores the `alternative` flag now say so instead of claiming an alternative action.

### 16.7 Reproducible build — 3.1.0

`mods/serp-cheat-keybinds-notifications/build.py` rebuilds the whole mod from the base mod and the
game's own data: extracts the icon textures (`RdaConsole`), converts them (`texconv`), frames them
(PIL), merges the base `assets.xml`, appends the notification ModOps, regenerates the 12 text files and
the Lua table, then validates with `xmltest.exe` (58 checks).

```
python build.py                  # build into the mod folder
python build.py --install        # build and copy into the game's mods folder
python build.py --serp <folder>  # merge a different base version (e.g. Serp 1.15.0)
```

Validation (`xmltest.exe` on the combined `assets.xml` alone, input = vanilla asset list): **30/30
PASS** — every portrait is 2D-only with the expected `IconFilename`, every participant links its
portrait, every trigger is `CharacterNotification` with the expected profile, `IsArchivable 0`, no
`RewardList`, and the original body text id; the 30 triggers and the shortcut config are produced by
the same file. Texts: 62–177 characters, all delivered whole in the popup.

**In-game status (2026-11-14):** confirmed — the 2D portrait renders in the popup. Screenshots of
`1500001253` (sealed scroll), `1500001252` (lyre), `1500001212` (flag), `1500001211` (gift) show the
icon inside the medallion. Two defects were visible and are fixed in 2.2.0: the portrait quad is
drawn **larger than the medallion frame** (a 1:1 icon spills over the frame and the panel), and the
gift glyph is a flat white symbol. The mod now ships framed 512×512 PNGs
(`data/ui/cheatnotifications/icons/`, art at 72 %) instead of the stock `fhd` paths.

The previous toast mods (`serp-cheat-notifications`, `serp-cheat-shorttext`, `serp-chain-test`,
`serp-banner-test`, `serp-characternotif-test`) are disabled in the game folder (`-` prefix).
