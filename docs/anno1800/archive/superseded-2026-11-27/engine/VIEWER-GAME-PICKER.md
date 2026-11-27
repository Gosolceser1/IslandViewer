# Viewer — the launch game picker (Anno 1800 / Anno 117)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -

The viewer is one executable that opens either game, so a bare launch asks which game first. The
picker shows, per game, the game's **own shipped wordmark**, its name and the install the editor found.
Everything below was read from the two installed games on this machine on 2026-11-14:

```
Anno 1800              C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
Anno 117 - Pax Romana  C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana
```

---

## 0. Short answer

| question | answer |
|---|---|
| which games can this build open? | `GameProfiles.All`: Anno 1800 (first, and `EngineIni.DefaultPath` relies on that order) and Anno 117 |
| how is an install found? | `GameInstallLocator`: per-game environment variable, the saved choice, then Steam libraries, Ubisoft Connect install records and Epic manifests; every candidate must pass `GameInstall.TryDetect` |
| how is a game identified? | by the archives it ships — 1800 confirms with `data0.rda`, 117 with `provinces_roman.rda` + `provinces_celtic.rda` (`GameInstallEvidence.ConfirmingArchivePatterns`) |
| what is on a card? | the shipped wordmark (decoded from that install), `GameProfile.DisplayName`, the install path, Open / Locate… |
| where is the choice remembered? | `%LOCALAPPDATA%\IslandEditor\game-folder.txt` — the install root, written by the picker and by File &gt; Open Game Folder |
| can the picker be skipped? | yes: `--game 1800`, `--game 117` or a folder as the first argument |

## 1. The shipped wordmarks

Both games ship their own logo; the picker reads it out of the selected install's `maindata` and
decodes it with the viewer's own DDS path (`DdsTexture`, then `GpuTextureDecode` for BC7). Nothing is
downloaded and no logo is drawn from a resource of the viewer.

| game | shipped page | decoded |
|---|---|---|
| Anno 1800 | `data/ui/2kimages/main/assets16/logo_large_nomention_0.dds` | 1948×656, the silver "ANNO 1800" wordmark, no publisher mention |
| Anno 1800 (same wordmark, other treatments) | `logo_large_bigshine_0.dds`, `logo_large_blur_shine_0.dds`, `logo_large_mention_0.dds` | used in that order if the clean page is absent |
| Anno 117 | `data/ui/4k/base/features/mainmenu/logo_anno117paxromana_880x328_0.dds` | 1792×704, the bronze "ANNO 117: PAX ROMANA" wordmark |
| Anno 117 (2K page) | `data/ui/2kimages/main/assets/logo/logo_anno117paxromana_880x328_0.dds` | fallback when the 4K page is absent |

The list lives in `src/IslandEditor.Core/Games/GameBranding.cs`. A page the install does not hold is
**NOT FOUND** and the card shows the name only; the log line
`NOT FOUND  branding <game>: none of the N shipped logo page(s) ...` records it. The picker reads each
install's index on a worker thread, so the window appears at once and the logos fill in.

## 2. Names

The card title is `GameProfile.DisplayName` — the shipped product name the profiles already carry
(`Anno 1800`, `Anno 117 - Pax Romana`); the wordmark above it is the game's own art, so the two agree.
No name is typed into the picker.

## 3. Detection

`GameInstallLocator.Installed()` returns one `GameInstall` per installed game, in `GameProfiles.All`
order:

1. the per-game environment variable — `ANNO1800_DIR`, `ANNO117_DIR` (one per game, not one shared);
2. the saved choice (`game-folder.txt`);
3. Steam libraries (`SteamLibraryGames`), Ubisoft Connect install records, Epic manifests.

Each candidate is accepted only when `GameInstall.TryDetect` recognises the game's confirming archives
**and** the folder does not hold another game's executable. A folder containing both games is rejected
with "this folder contains several games". `--list-games` prints this table without opening a window:

```
games  2 in this build, 2 installed on this machine
  Anno 1800                  ...\Anno 1800\maindata  executable ...\Anno 1800\Bin\Win64\Anno1800.exe
  Anno 117 - Pax Romana      ...\Anno 117 - Pax Romana\maindata  executable ...\Anno 117 - Pax Romana\Bin\Win64\Anno117.exe
```

## 4. The card actions

* **Open** (or clicking the card, or `1`/`2` then `Enter`) — remembers the install root and launches
  the viewer for that game; the island chooser then lists *that* game's islands.
* **Locate…** — opens the folder dialog with the card's game as the validator
  (`GameInstallLocator.IsInstallOf(folder, profile)`), so the Anno 117 card cannot accept an Anno 1800
  folder. A located install is remembered and its wordmark is read immediately.
* **Esc** — cancels the launch (exit 0, nothing opened).

## 5. CLI

```
IslandViewer                                   # bare launch: the game picker
IslandViewer --list-games                      # what is installed, no window
IslandViewer --game 117                        # skip the picker
IslandViewer --game 1800 moderate_l_01         # skip the picker, open one island
IslandViewer "D:\Games\Anno 117 - Pax Romana"  # a folder still works as the first argument
```

`--game` accepts `1800`, `117`, `anno1800`, `anno117` (and `pax-romana`); a named game that is not
installed is an error (`NOT FOUND  --game 117: no Anno 117 - Pax Romana install was found...`), never a
silent fall back to the other game.

## 6. Where the picker sits in the launch

```
bare launch
  → game picker (real wordmark + names + installs)          ← this document
  → viewer for the chosen game
      → loading screen (shipped painting/tips, measured %)   ← docs/anno1800/engine/ENGINE-LOADING-SCREEN.md
      → island chooser (that game's .a7minfo index)
      → terrain / tint / placements / props / waterfalls
      → D3D12 device, viewer window shown
```

## 7. Limits

* A game that neither the launchers nor its environment variable record is not on a card until the
  user Locates it.
* The picker draws the logos at their shipped aspect ratio; it does not compose the game's main-menu
  layout (that is a scene document, see `docs/anno117/NOTIFICATIONS.md` §7).
* Anno 117 is opened with the profiles and readers, but the **renderer is the Anno 1800 forward path**;
  the viewer prints the `RenderOmission game.renderer117` line on every 117 island
  (`docs/anno117/16-PORT-ENGINE.md` §6.10).
