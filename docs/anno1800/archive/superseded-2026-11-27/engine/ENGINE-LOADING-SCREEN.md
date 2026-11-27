# Anno 1800 — the loading screen

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -

The viewer's loading window is built from the game's own loading-screen data. Every value below was
read from the installed `<game>\maindata` on 2026-11-14; the line numbers are the shipped
`data/config/export/main/asset/assets.xml` (289,292,488 B) and
`data/config/gui/texts_english.xml` (8,527,337 B) of that install.

What is the **viewer's** and not the game's is listed in §6: the layout, the typefaces, the progress
bar and its weights. The compiled scene document carries element names only (§5), so the game's own
positions and fonts are **NOT RECOVERED** and nothing here pretends otherwise.

---

## 0. Short answer

| element | where the game keeps it | value on this install |
|---|---|---|
| the asset that configures the screen | `assets.xml`, `<ID>LoadingScene</ID>` (GUID 501477, lines 2403933–2404590) | one asset, 18 fields read below |
| paintings | `BackgroundImageFolderMain` / `BackgroundImageFolderDLCs` | 13 paintings (main) + 4 (DLC), each 4 mips |
| tips | `LoadingTips` (text ids) | 140 tips, ids `14364…` |
| tip rotation | `LoadingTipInterval` | `20000` ms |
| loading message | `DefaultLoadingMessageText` | text `145005` = "Loading..." |
| strings | `data/config/gui/texts_<language>.xml` | resolved by text GUID |
| layout | `data/ui/studio/generated/loadingscene` (PHXSC, 12,630 B) | element names only (§5); positions NOT RECOVERED |

The viewer reads all of the data rows, shows the shipped painting with the shipped brush-stroke bands,
prints a shipped tip and the shipped loading message, rotates the tip on the shipped interval, and adds
a **measured percentage** of its own load (§6).

---

## 1. The shipped asset, field by field

`assets.xml` lines 2403933–2404590. The reader is
`src/IslandEditor.Sequence/LoadingSceneData.cs`; it cuts the `<Asset>` block whose `<ID>` is
`LoadingScene` and reads these leaves:

| field | value (shipped) | used by the viewer |
|---|---|---|
| `<Template>` | `LoadingScene` | identifies the asset |
| `<Name>` / `<ID>` | `LoadingScene` | the needle |
| `<GUID>` (Standard) | `501477` | printed |
| `<BackgroundImageFolderMain>` | `data/ui/2kimages/main/assets16/loadingmoodmain` | yes — the painting folder |
| `<BackgroundImageFolderDLCs>` | `data/ui/2kimages/main/assets16/loadingmooddlcs` | listed and counted, not drawn (§9) |
| `<LoadingTipInterval>` | `20000` | yes — the tip rotation |
| `<LoadingTips>` | 140 `<Item><Texts><Item><Text>NNNNN</Text><RelevantGameMode>Regular</RelevantGameMode>` | yes — the tip list |
| `<LoadingMessageTexts>` | 1 item: `<Text>0</Text><TextGroup>1446699558</TextGroup>` | no — see §4 |
| `<DefaultLoadingMessageText>` | `145005` | yes — the message |
| `<GamepadActionButtonPrompts>` | `8929` (cycle previous), `8930` (cycle next) | no — gamepad-only prompts |

## 2. The paintings

`maindata` files matching `loadingmoodmain/*_0.dds` — 13, each with four mips
(`_0` 1920×1080, `_1` 960×540, `_2` 480×270, `_3` 240×135), BC7_UNorm:

```
asset_mood_painting_01, _02, _03, _05, _06, _10, _12, _14
bgr_loading_mood01, 02, 03, 04, 05
```

The DLC folder ships four more: `asset_mood_painting_04`, `_15`, `_16`, `sunken_treasures_final`.

The two families are both paintings; the `bgr_` set is full-bleed 16:9, the `asset_mood_painting_` set
is letterboxed inside the 1920×1080 page (measured by decoding them: painting 03 has black bars top and
bottom, painting 14 does not). The asset does not say which family is the loading background and the
compiled scene only names a `LoadingImage` element, so **the rule that picks one painting for a session
is NOT FOUND**. The viewer picks one from the folder per run and prints the path (§6).

## 3. The tips

140 text ids in `LoadingTips`, resolved from the shipped text document by `<GUID>` (the strings are the
characters' biographies and gameplay tips, e.g. `14364` = "Bente is the young heir to the Jorgensen
Trust…", `17443` = "Residences don't need to be located close to factories…"). A few entries carry
`<UnlockRequirement>`; the ids are still text references.

`<br/>` inside a shipped string is an HTML-escaped line break (`&lt;br/&gt;` in the XML); the reader
decodes it into a newline before the text is laid out.

Language: the shipped documents are `data/config/gui/texts_<language>.xml` (12 of them). The game's own
language lives in user state, which is not in `maindata`, so the viewer selects the document by the
current UI culture and prints the choice; English is the fallback.

## 4. The loading message

`DefaultLoadingMessageText` = `145005`, resolved at `texts_english.xml:146489–146490` to
**"Loading..."**. That is the string the window shows; nothing in the viewer types it.

`LoadingMessageTexts` (one item, `Text` 0, `TextGroup` 1446699558) is not used: the asset names no state
for it, and one island load has no multiplayer participant list to report. It is printed as unread
rather than guessed at.

## 5. The scene document — what it does and does not carry

`data/ui/studio/generated/loadingscene` (12,630 B; `data/ui/studio/generated/loadingsceneconsole`
11,572 B) is a compiled Phoenix scene, magic `PHXSC`. Its ASCII strings (46 of them, extracted from the
shipped bytes) name the elements:

```
LoadingScene, LoadingImage, LoadingAnimation3, PreloadingImage, LoadingTips_Centre, Text_Loading2,
MPPeerLoadingList, Txt_LoadingPlayers, Txt_ParticipantHeadline, ShowParticipant,
brush_stroke_top.png, brush_stroke_bottom.png, bg_gradient_1side.png, bg_morale_gradient_holder.png,
color_white_base.png, ui_mask, Headline_Divider, Constant, Constant_01..Constant_12,
FinishedLoadingSound_fx, fx_Multiplayer_02
```

That is enough to know the composition: a `LoadingImage` (the painting), the two brush-stroke bands,
a one-sided gradient, a centred `LoadingTips_Centre`, a `Text_Loading2` message and a
`LoadingAnimation3` indicator. The PHXSC property stream (positions, sizes, colours, typefaces) is not
decoded — the same conclusion as `docs/anno117/NOTIFICATIONS.md` §7 ("the scene stores no text-layout
value; the label runs on the class default compiled into the exe"). Layout is therefore the viewer's
(§6) and is printed as such on every run.

The two bands the scene names are real textures and the viewer draws them:

| texture | size | alpha (sampled) |
|---|---|---|
| `data/ui/2kimages/main/assets16/brush_stroke_top_0.dds` | 1920×56 BC7 | dark band ≈196, torn white edge |
| `data/ui/2kimages/main/assets16/brush_stroke_bottom_0.dds` | 1920×56 BC7 | dark band ≈156, white edge ≈1–184 |

## 6. What the viewer does

### 6.1 When the window opens

`Program.RunViewer` opens the archives first (`ViewerSession.OpenArchives`, `file.db` + index), then
starts the loading window, then reads the island index and the island (`ViewerSession.Resolve`), then
builds terrain, tint, placements, props and waterfalls, then creates the D3D12 device. The window
therefore covers the island load, which is the part that takes seconds.

### 6.2 Percentage — measured, not animated

`src/IslandEditor.Viewer/App/LoadProgress.cs`. The stages are the load's real steps and the shares are
viewer progress weights (printed by `LoadProgress.Describe()` every run):

```
index 12%, catalog 16%, island 8%, terrain 30%, tint 8%, scene 6%, props 14%, waterfalls 2%, device 4%
```

A `Fraction()` call inside a stage reports its own measured sub-progress: terrain reports 11 sub-steps
(header, finest level, page grid, mesh pages, coverage, ambient, materials, height sources, near path,
colourise, finish — `src/IslandEditor.Viewer/Terrain/Terrain.cs`), props report one unit per prop file
(`PropModels.cs`). The number on screen is `completed share + current share × fraction`; it does not move
unless a stage really finished.

### 6.3 Composition (viewer rules)

* the painting is scaled to **cover** the work area (crop, keep shape);
* the two shipped bands are stretched to the screen width and alpha-blended at the top and bottom edges;
* the tip is centred on a translucent plate (165/255), 62 % of the width;
* the shipped loading message sits bottom-left, the percentage bottom-right, the bar and the stage label
  below them; all sizes scale with the screen height (`height / 1080`);
* fonts are the shipped `data/fonts/kelvinch.ttf` (heading, percentage) and
  `data/fonts/roboto-light.ttf` (body), loaded through a `PrivateFontCollection`; the compiled scene
  carries no typeface, so this is a viewer choice and is printed.

### 6.4 No flicker

The first version painted the painting and then the text straight onto the window DC and flickered, and
a wrong `BitBlt` import (`user32.dll` instead of `gdi32.dll`) threw inside `WM_PAINT` and left a frozen
black window. Now:

* the window class has no background brush and `WM_ERASEBKGND` returns 1;
* the window is created **hidden**, one frame is composed into a 32-bit DIB, and only then is it shown
  (`ShowWindow` + `UpdateWindow`), so the first visible frame is already complete;
* each paint copies the composed background into the DIB, draws the text into it, and puts the whole
  frame on screen with **one** `BitBlt`;
* the 120 ms timer only invalidates when the percentage, the stage label or the tip actually changed;
* a paint failure is caught and logged as `NOT FOUND  loading screen paint: …` instead of killing the
  splash thread.

## 7. Diagnostics

* `ISLAND_LOADING_CAPTURE=<path.png>` — saves the composed screen once (background + text) as a PNG, so
  the loading window can be checked without a desktop screenshot tool.
* The log prints every field used: the scene asset and its counts, the text document and why it was
  chosen, the painting and that the selection rule is NOT FOUND, each band and its stretched size, the
  fonts, the progress table, and the layout/typeface omission.

## 8. Launch flow and the windows it creates

| before | now |
|---|---|
| a bare launch went straight to Anno 1800 (or a message box when it was not found) | a bare launch opens the **game picker**: one card per game with the game's own shipped wordmark, its name and the install found on the machine (`docs/anno1800/engine/VIEWER-GAME-PICKER.md`) |
| the engine-log **console window** was allocated for every interactive run | off by default: the log goes to `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\` and the in-scene panel (F1). `--log-window` brings the console back |
| the loading splash appeared only *after* the island was resolved | the splash appears after the archive index opens, so it covers the island load |
| the island chooser could be hidden behind the splash | the chooser is `Topmost` and is centred with `SetWindowPos` in physical pixels |
| the chooser was placed at x=3610 on a 3840-wide screen at 150 % scaling (WPF `CenterScreen`), i.e. off the right edge | explicit work-area centring (measured 2026-11-14: 690×960 at 1575,564 inside the work area 0,0..3840,2088) |
| the viewer window was shown before its device existed: a white, unpainted client area | created hidden and shown after the device is ready, then brought to the foreground |

The full launch is now: **game picker → (that game's) loading screen → island chooser → viewer**.

## 9. Remaining unknowns

* the rule that selects one painting (and whether DLC paintings are used for DLC sessions) — **NOT FOUND**;
* the scene's element positions, sizes and typefaces — **NOT RECOVERED** (PHXSC stream not decoded);
* the engine's own load-progress weights — **NOT FOUND**; the viewer's shares are labelled viewer rules;
* `LoadingMessageTexts`' state binding — the asset names no state string, so it is unread;
* `LoadingAnimation3`'s texture was not located by name in `maindata` (no `loadinganimation*` path);
  the viewer draws no independent loading animation, only the measured percentage.
