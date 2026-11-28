# Anno 117 — the mod system

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Scope: `<game>\mods`, the loader compiled into `Bin\Win64\Anno117.exe`, the per-user mod folders, the
`modinfo` schema, and the one large user map import. Everything here is a measurement of the install
as it stood on **2026-11-07**; nothing was written to the install or to `Documents`.

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`
Exe: `Bin\Win64\Anno117.exe`, 396,163,064 B (matches `FORMAT-SURVEY.md` §1).

Read `FORMAT-SURVEY.md` §5 first. **One statement there is wrong and is corrected here** (§9.4):
`mods/` does *not* consist of dash-prefixed folders — 16 of 143,712 directories are dash-prefixed.
What is dash-prefixed is the single container folder that holds every user mod.

Companion data file: [`mods-inventory.csv`](data/mods-inventory.csv) — the census in machine-readable form.

---

## 0. Method and sample sizes

| measurement | method | sample |
|---|---|---|
| file/byte census | one `os.walk` of `mods/`, every file sized | **138,367 files / 5,117,453,801 B / 143,712 dirs** — all of them |
| `modinfo` census | every `modinfo.json`/`.jsonc` parsed with a JSONC stripper (comments + trailing commas), then key/type/value tallied | **28,976 / 28,976 parsed, 0 failures** |
| loader strings | full 396,163,064-byte scan for ASCII and UTF-16 strings (5,095,856 ASCII, 2,582 UTF-16 ≥4 chars) plus a raw byte scan | whole file |
| code references | unaligned 4-byte RIP-relative-displacement scan over the whole file; hits verified with Capstone 5.0.7 | whole file |
| vanilla path comparison | `%TEMP%\opencode\anno117\islands\index.tsv` (produced by the index walk; 452,477 data lines = every record, 429,641 live + 22,836 deleted) | every record |
| log/profile files | read verbatim | 3 files, 1,290 B total |

Offsets below are **file offsets**, not RVAs. The PE has `FileAlignment == SectionAlignment` but the
raw pointers are shifted: `.sdata` VA `0x1000` / raw `0x400`, so `RVA = file offset + 0xC00` inside
`.sdata`. Section table measured with a PE header parse (§10 evidence index, "PE section VA/raw
mapping"). This matters: an address quoted from a file offset is not loadable as-is.

---

## 1. Census of `<game>\mods`

`mods/` has exactly **three** entries at its root — a complete listing, not a sample:

| entry | type | files (recursive) | bytes |
|---|---|---:|---:|
| `-temp disable current mods` | dir | 138,358 | 5,117,448,623 |
| `.ubi` | dir | 8 | 4,060 |
| `how-to.txt` | file | 1 | 1,118 |
| **total** | | **138,367** | **5,117,453,801** |

`FORMAT-SURVEY.md` §5 quotes `5,117,452,683 B` — that is the two directories only
(`5,117,448,623 + 4,060`); adding the root `how-to.txt` gives `5,117,453,801`. Both numbers are
correct for what they measure.

Everything of substance is one level down. `-temp disable current mods` holds **27 entries**:

- 21 mod folders that carry a `modinfo.json` at their root;
- `.ubi` — a second, byte-identical copy of the 8 shipped example files;
- `-Mods Do Not Delete` (123,426 files / 1,534,310,718 B), which holds 3 more dash-prefixed mods and
  a `TESTS MODS` tree (123,412 files / 1,533,394,034 B);
- `Anno_tools_for _AI_Agents` (225 files / 77,324,065 B) — a tool folder with no manifest, so not a
  mod as far as the loader is concerned;
- 3 files: `[Content] roman-quay-ground-patterns.zip`, `[UI] taller-warehouse-storage-only_POWERSHELL.zip`,
  `how-to.txt`.

The bulk is generated, not hand-written. Inside `TESTS MODS\-How-To- Mod-Anno 117 Pax Romana\Anno117`:

| directory | files | bytes | what it is |
|---|---:|---:|---|
| `output_xml_anno117_mods` | 86,178 | 170,762,423 | Asset-Splitter export: **28,934** one-asset mods, each a folder with `modinfo.json` + one XML |
| `output_xml_anno117` | 32,695 | 77,643,195 | the same assets as flat XML, no modinfo |
| `output_templates_anno117` | 1,027 | 1,054,127 | template XML |
| `source_xml_anno117` | 20 | 129,454,720 | the unsplit source XML (largest files in the tree) |

Depth histogram of all 143,712 directories (`mods-inventory.csv` carries the per-path numbers):

```
depth  1:      2     depth  8:  29,002
depth  2:     28     depth  9:  28,772
depth  3:     40     depth 10:  28,596
depth  4:     47     depth 11:  28,089
depth  5:     52     depth 12:  27,790
depth  6:     70     depth 13:      33
depth  7:  1,119     depth 14/15:  12/60
```

`mods-inventory.csv` lists every directory to depth 3 (all 70 of them), every file at depth ≤ 3, and
the four splitter bulk roots, with a `<TOTAL mods/ recursive>` row. **Each row is a recursive
subtotal**, so rows must not be summed — a depth-1 row already contains its depth-2 and depth-3 rows.
Deeper rows would be 143,712 lines of one-asset folders; the depth histogram above is their complete
summary.

**Nothing in `mods/` is read by the engine except as a mod source.** `maindata` is the only game-data
input (`FORMAT-SURVEY.md` §1, `AGENTS.md` rendering rules). `mods/` is an overlay, and §8 shows the
overlay is applied per path, not as a second data source.

---

## 2. `modinfo.json` / `modinfo.jsonc`

### 2.1 How many, and where

| location | count |
|---|---:|
| `-temp disable current mods\-Mods Do Not Delete\TESTS MODS\-How-To- …\Anno117\output_xml_anno117_mods\…` | 28,934 |
| `-temp disable current mods` (mod roots, incl. 3 under `-Mods Do Not Delete`) | 24 |
| `-temp disable current mods\-Mods Do Not Delete\TESTS MODS\*` (10 files; two folders share one ModID) | 10 |
| `-temp disable current mods\.ubi\*` (second copy of the shipped examples) | 4 |
| `.ubi\*` (shipped) | 4 |
| **total** | **28,976** |

By extension: `modinfo.json` × 28,968, `modinfo.jsonc` × 8. The 8 `.jsonc` are exactly the two copies
of the four shipped examples; **no user mod in this tree uses `.jsonc`**. `modinfo.jsonc` is the
loader's documented form (§2.2) but the shipped example set is its only user here.

### 2.2 The schema, as the loader itself names it

The loader's key names are a contiguous string block at `0x054a2f38`–`0x054a3158` (file offsets).
These are the paths the loader validates, in its own spelling:

```
Anno                                    Dependencies/Deprecate        GameSetup/Campaign          Scripts/Modules
ModID                                   Dependencies/Require          GameSetup/Multiplayer       Scripts/Init
CreatorName                             Dependencies/LoadAfter        Category/English            Scripts/Load
Difficulty                              Dependencies/Incompatible     Category/{}                 Scripts/Unload
                                        GameSetup/SafeToRemove        ModName/English             Scripts/Tick
                                        GameSetup/RequiresNewGame     ModName/{}                  Options
                                                                      Description/English
```

Two absences are worth stating precisely, because they are absences in the *loader's own table*:

- **`Dependencies/Optional` is not named anywhere in the executable** (full string scan, §6.1).
  28,942 of the 28,976 files use it. So unknown sub-keys are tolerated — `INFERRED`, but forced: if
  they were rejected, 28,942 mods would fail to parse.
- **`Version` is not in the loader's key table either.** All 28,976 files carry it. The bare string
  `Version` does exist at `0x054a0300`, but that block (`FileName`, `Position`, `Flags`,
  `ArchiveFileIndex`, …) is the FileDB attribute-name list, not the modinfo schema. It is presumably
  read and never validated; `UNKNOWN` which.

The generic validator messages next to the table (`0x054a2b88`–`0x054a2c08`) show per-key type
checking: `'{}' must be a string` / `an array` / `a boolean` / `a number` /
`'{}' can only contain simple values` / `'{}' is missing`.

### 2.3 Keys and value types observed in all 28,976 files

| key | type | files with it | note |
|---|---|---:|---|
| `Anno` | int | 28,976 | **always `8`** |
| `ModID` | string | 28,976 | lowercase-dash form; loader rejects other shapes (`0x054a2f70`) |
| `Version` | string | 28,976 | 16 distinct values |
| `Difficulty` | string | 28,976 | see §2.5 |
| `Category` | object | 28,975 | `{English: …}` (+ `{}` localisations) |
| `ModName` | object | 28,975 | `{English: …}` (+ `ModName/{}`) |
| `Description` | object | 28,974 | `{English: …}` |
| `GameSetup` | object | 28,973 | 6 distinct shapes |
| `Dependencies` | object | 28,948 | 6 distinct shapes |
| `CreatorName` | string | 15 | |
| `CreatorContact` | string | 9 | |
| `DLCDependencies` | array / null | 6 (+3 null) | |
| `KnownIssues` | array | 5 | |
| `Options` | object | 5 | mod-option definitions; loader logs `{} mod options found` |
| `Scripts` | object | 4 | `{Modules[], Init, Load, Unload, Tick}` |
| `Author` | object | 3 | `{English: …}` — not in the loader's table |
| `DLC` | array | 2 | |
| `Image` | null | 5 | |
| `IncompatibleIds` | null | 2 | legacy 1800 key; not in the loader's table |
| `ModDependencies` | null | 2 | legacy 1800 key |
| `LoadAfterIds` | array | 1 | legacy 1800 key |
| `ModioResourceId` | int | 1 | mod.io id of the mod itself |
| `changelog` | object | 1 | `{version: text}` |

**Required vs optional, honestly:** the data shows `Anno`, `ModID`, `Version`, `Difficulty` at
100 %, and `Category`/`ModName`/`Description`/`GameSetup` at 99.99 %. That is a *distribution*, not a
proof of requirement — the loader's validator may well default the missing ones. `INFERRED`:
`Anno` and `ModID` are mandatory (the loader has a dedicated wrong-`Anno` message and a dedicated
`ModID`-format message, and a mod with no `ModID` cannot be named in a profile); everything else is
optional or defaulted. What would settle it: the `{key, type, required}` table the validator reads,
found by following the `'{}' is missing` format string at `0x054a2bb8` to its callers.

`Anno` distribution: **`8` in 28,976 / 28,976 files (100 %)**. The loader's message is
`{}: is not the correct game version. Expected "Anno": 8 in modinfo.json` (`0x054a2ef0`) — the
literal 8 is the engine's Anno-generation id, and it matches `InternalName = Anno8.exe`
(`FORMAT-SURVEY.md` §1). No file in the tree uses 1800's id.

`Version` distribution (16 values): `1.0.0` ×28,943 (the splitter default), then `1.0` ×8, `1.1.0` ×4,
`1.0.1` ×4, `2.1.0` ×2, `2.0.0` ×2, `2.1.1` ×2, and 9 singletons including
`0.3.8-usedmaterialbits-synth`.

18 distinct key-sets exist. The dominant one — 28,936 files — is
`Anno, Category, Dependencies, Description, Difficulty, GameSetup, ModID, ModName, Version`, i.e. the
Asset-Splitter template. The remaining **40 files** are spread over the other 17 key-sets and are the
hand-written and shipped mods (§2.1).

### 2.4 Three full examples

**(a) shipped, `.jsonc`, minimal** — `mods\.ubi\hot-reload-ubi\modinfo.jsonc` (445 B):

```jsonc
{
  // Modloader Documentation: 
  // https://jakobharder.github.io/anno-mod-loader/

  "Anno": 8,
  "ModID": "hot-reload-ubi",
  "Version": "1.0.1",
  "Difficulty": "unchanged",
  "GameSetup": {
    "SafeToRemove": true
  },
  "Category": {
    "English": "Tools"
  },
  "ModName": {
    "English": "Hot Reload"
  },
  "Description": {
    "English": "Reload mods with Shift+F3. Intended for mod development purposes."
  }
}
```

**(b) user mod, largest key set in the tree** — `mods\-temp disable current mods\[Cheat] cheat-keybinds-serp\modinfo.json` (1,223 B):

```json
{
  "Version": "1.021",
  "ModID": "cheat-keybinds-serp",
  "Anno": 8,
  "IncompatibleIds": null,
  "ModDependencies": null,
  "LoadAfterIds": ["hot-reload-ubi"],
  "Category": { "English": "Cheat" },
  "ModName": { "English": "Cheat Keybinds (Serp)" },
  "Description": { "English": "Adds several cheat commands to keybinds (see readme). Helpful to test mods or simply to cheat." },
  "Difficulty": "cheat",
  "GameSetup": { "RequiresNewGame": false, "SafeToRemove": true, "Multiplayer": true, "Campaign": true },
  "DLCDependencies": null,
  "CreatorName": "Serp",
  "CreatorContact": "https://github.com/Serpens66",
  "ModioResourceId" : 5426208,
  "changelog": {
    "1.01" : "Release",
    "1.011" : "- Add keybind 'Shift;Home' to instant research the current active research (thanks JohnyBgood)",
    "1.020" : "- Add verified new cheat/debug shortcuts from the current game build: cheat page, ignore fertilities, unlock-all-for-humans, and cooldown reset helpers",
    "1.021" : "- Continue update investigation: reserve Ubisoft's Alt+Shift+Delete invincibility combo, add more current-build cheats, and document extra unbound binding hooks"
  }
}
```

**(c) the 3.36 GB map import** — `mods\-temp disable current mods\wm-island-native_wm_import_010941\modinfo.json` (375 B):

```json
{
  "Anno": 8,
  "Version": "0.1.0",
  "ModID": "wm-island-native-wm-import-010941-native",
  "Difficulty": "unchanged",
  "GameSetup": {
    "RequiresNewGame": true,
    "SafeToRemove": false,
    "Multiplayer": true,
    "Campaign": false
  },
  "Dependencies": {
    "Require": [],
    "Optional": [],
    "LoadAfter": [],
    "Deprecate": [],
    "Incompatible": []
  }
}
```

Minimal contrast — `[Gameplay] depot-storage-increase\modinfo.json` is 8 keys, 1,360 B, and the whole
mod is `modinfo.json` + `data\base\config\export\assets.xml` + a stray `.vscode\settings.json`.

### 2.5 `Dependencies` and `GameSetup` shapes

`Dependencies` — 6 distinct shapes across 28,948 files:

| shape | count |
|---|---:|
| `{Deprecate: [], Incompatible: [], LoadAfter: [], Optional: [], Require: []}` (all empty) | 28,942 |
| `{Deprecate: [], Incompatible: ["local-test-1800-moderate-s-01-port-wip"], LoadAfter: [], Optional: [], Require: []}` | 2 |
| `{Deprecate: [], Incompatible: ["local-test-1800-port-replace-small-01"], LoadAfter: [], Optional: [], Require: []}` | 1 |
| `{LoadAfter: ["combat-ai-overhaul-vadim"], Require: ["combat-ai-overhaul-vadim"]}` | 1 |
| `{Incompatible: ["ixam-ambient-celtic-tweaks","ixam-ambient-roman-tweaks"], LoadAfter: [same two]}` | 1 |
| `{LoadAfter: []}` | 1 |

Every member is an array of `ModID` strings. The loader's messages for the consequences are
`{}: is incompatible with {}` (`0x054a0590`), `{}: is missing a dependency {}` (`0x054a05b0`) and
`{}: is replaced by {}@{}` (`0x054a06d0`).

`GameSetup` — 6 distinct shapes across 28,973 files:

| shape | count |
|---|---:|
| `{Campaign: true, Multiplayer: true, RequiresNewGame: false, SafeToRemove: true}` | 28,956 |
| `{SafeToRemove: true}` | 7 |
| `{Campaign: false, Multiplayer: false, RequiresNewGame: true, SafeToRemove: true}` | 3 |
| `{RequiresNewGame: false, SafeToRemove: true}` | 3 |
| `{Campaign: true, Multiplayer: true, RequiresNewGame: false, SafeToRemove: false}` | 2 |
| `{Campaign: false, Multiplayer: true, RequiresNewGame: true, SafeToRemove: false}` | 2 |

`Difficulty` values in the tree: `unchanged` (dominant), `cheat`, `harder`, and one `normal`
(`Roman_Pools_v1.0.0_Release_Candidate`). The loader's own difficulty table is
`Cheat, Unknown, Unchanged, Easier, Harder` (`0x054a2e10`–`0x054a2e34`) — capitalised, while the
shipped files are lowercase, and `normal` is not in the table at all. So the comparison must be
case-insensitive and unknown values must fall through to `Unknown`; otherwise every shipped example
would read as `Unknown`. `INFERRED` (the compare site was not read).

---

## 3. The four `.ubi` example mods

`mods\.ubi` — 4 folders, **8 files, 4,060 B**, complete listing:

```
.ubi\free-farmfields-ubi\modinfo.jsonc                              411
.ubi\free-farmfields-ubi\data\base\config\export\assets.xml         295
.ubi\hot-reload-ubi\modinfo.jsonc                                   445
.ubi\hot-reload-ubi\data\base\config\export\assets.xml              564
.ubi\infinite-material-ubi\modinfo.jsonc                            657
.ubi\infinite-material-ubi\ubi\infinite-material-ubi.lua            664
.ubi\infinite-money-ubi\modinfo.jsonc                               610
.ubi\infinite-money-ubi\ubi\infinite-money-ubi.lua                  414
```

A second, byte-identical copy exists at `-temp disable current mods\.ubi` (8/8 files match by
SHA-256; sizes above are identical).

One `modinfo.jsonc` is quoted in full in §2.4(a); the other three have the same shape with
`ModID`/`ModName`/`Category`/`Description` changed, and the two cheat mods add the `Scripts` block
below.

| ModID | Version | Difficulty | GameSetup | payload | what it changes |
|---|---|---|---|---|---|
| `free-farmfields-ubi` | 1.0.1 | unchanged | — | `assets.xml` 295 B | one `ModOp Property="ModuleOwner" Merge="self::node()[FarmType='PlantFarm']"` setting `ModuleBuildRadius` to 20 — removes the "farmfield must touch the farm" rule |
| `hot-reload-ubi` | 1.0.1 | unchanged | `SafeToRemove: true` | `assets.xml` 564 B | adds an `Item` to `ShortcutConfig/InputBindings` on GUID 2001271, `KeyType Shift;F3`, `Command Mods:LoadMods()`, active in `Session;WorldMap;Popup;Menu;Pause` |
| `infinite-material-ubi` | 1.0 | cheat | `SafeToRemove: true` | `ubi/infinite-material-ubi.lua` 664 B | `Tick()` refills 7 material ids (`2174,2176,2178,2179,2152,2169,31709`) to `GetStorageCapacity` in the current area |
| `infinite-money-ubi` | 1.0.2 | cheat | `SafeToRemove: true` | `ubi/infinite-money-ubi.lua` 414 B | `Tick()` tops `Economy.MetaStorage` material `1010017` up to `1001000000` |

The two script mods also declare a `Scripts` block, e.g.

```jsonc
  "Scripts": {
    "Modules": [ "ubi/infinite-money-ubi.lua" ],
    "Init": "InfiniteMoneyUbi = require(\"infinite-money-ubi\")",
    "Tick": "InfiniteMoneyUbi:Tick()"
  }
```

Three things this proves about the loader's feature set: it can patch XML (`assets.xml` + `ModOps`
against the 46,440,056 B `data/base/config/export/assets.xml`, §8.3), it can load Lua modules from a
`ubi/` folder with `Init`/`Load`/`Unload`/`Tick` hooks, and it understands `Mods:LoadMods()` as a
callable from an input binding (which is what `rdsdk::CModArchive::LoadMods` is).

`free-farmfields-ubi` is the only one of the four with no `GameSetup` block at all, so its
`SafeToRemove` value is not declared by the mod.

---

## 4. Loader state on disk

### 4.1 The four loader files, and where they are not

| path | exists | bytes |
|---|---|---:|
| `<game>\mods\profile.txt` | **no** | — |
| `<game>\mods\active-profile.txt` | **no** | — |
| `<game>\mods\active-options.jsonc` | **no** | — |
| `<game>\mods\profiles\` | **no** | — |
| `%USERPROFILE%\OneDrive\Documents\Anno 117 - Pax Romana\mods\profile.txt` | **yes** | 347 |
| `…\mods\profiles\default.txt` | **yes** | 465 |
| `…\mods\mod-loader.log` | **yes** | 478 |
| `…\mods\active-profile.txt` | **no** | — |
| `…\mods\active-options.jsonc` | **no** | — |
| `%USERPROFILE%\Documents\Anno 117 - Pax Romana\mods` | **no such folder** | — |
| `C:\Users\Public\mod.io\11358\mods` | **no such folder** | — |
| `C:\Users\Public\mod.io\11358\metadata\state.json` | yes, 0 B | 0 |

The `<game>\mods` absence is proven by a complete listing (§1: three entries, none of them a profile
file). The `Documents` absence is proven by `Test-Path` on both the OneDrive and the non-OneDrive
path — only the OneDrive one exists, which is why the loader logged the OneDrive path (§5).

`C:\Users\Public\mod.io` holds two game ids: `11358` (Anno 117, empty apart from a 0-byte
`metadata\state.json`) and `4169` (a second game's folder, 3,973 entries — not examined; the id is
**not** verified to belong to any particular title). The `11358` number is therefore **the id the
loader uses in its mod.io path** — but see §6.2, it is *not* a literal in the executable.

### 4.2 `profile.txt` (347 B) — verbatim

```
## Change the value after "ActiveProfile " to configure which mod profile will be loaded by the game on startup.
## Example: "ActiveProfile default" will cause the game to read the profile located at "/profiles/default.txt"
## Not specifying the active profile or leaving the value empty will start the game without any mods.
ActiveProfile default
```

### 4.3 `profiles\default.txt` (465 B) — verbatim

```
## Download mods at: https://mod.io/g/anno-117-pax-romana
##
## Disable a mod:
## - Add a single `#` before it.
## Enable a mod:
## - Remove the `#` before it.
##
## Disable mods not listed:
## - Add `#` before `EnableNewMods` to automatically disable new mods.
## - That's useful if you want to backup your activation list as a mod profile.
EnableNewMods
DisplayName Mod Profile

# free-farmfields-ubi
# hot-reload-ubi
# infinite-material-ubi
# infinite-money-ubi
```

Only the four `.ubi` ModIDs are listed, all `#`-commented. `EnableNewMods` is **present**, i.e. new
mods are auto-enabled. The file is `profiles\` (plural) and the directive is `ActiveProfile ` /
`DisplayName ` — exactly the loader strings at `0x054a03f0`/`0x054a0400`.

**`how-to.txt` is stale on this point**: it tells the user to edit
`<documents>/Anno 117 - Pax Romana/mods/active-profile.txt`, which does not exist and which this
loader version does not create. The executable knows the name (`active-profile.txt` at `0x054a0460`)
as well as `profile.txt` (`0x054a0410`), so one of them is legacy — `UNKNOWN` which, and which one
this build reads first. The live file is `profile.txt`.

### 4.4 `active-options.jsonc`

Absent from every folder examined. The loader knows both `active-options.json` (`0x054a0438`) and
`active-options.jsonc` (`0x054a04c8`, and a message `active-options.jsonc: {}` at `0x054a0c78`). The
file is only written when a mod declares `Options` (5 mods in the tree do). It is therefore absent
because nothing that declares options has ever been enabled — consistent with `Enabled mods: 0`.

---

## 5. `mod-loader.log` — every line

`%USERPROFILE%\OneDrive\Documents\Anno 117 - Pax Romana\mods\mod-loader.log`, 478 B, 7 lines, all
timestamps `2026-11-01 13:26:55.9xx`:

```
[2026-11-01 13:26:55.911] [info] Search mods...
[2026-11-01 13:26:55.911] [info] Path: "<game dir>/mods/.ubi"
[2026-11-01 13:26:55.912] [info] Path: "<game dir>/mods" (enabled by default)
[2026-11-01 13:26:55.912] [info] Path: "C:/Users/vadim/OneDrive/Documents/Anno 117 - Pax Romana/mods" (enabled by default)
[2026-11-01 13:26:55.913] [info] Path: "C:/Users/Public/mod.io/11358/mods" (enabled by default)
[2026-11-01 13:26:55.942] [info] Enabled mods: 0 (plus 0 nested)
```

(7 lines including the trailing blank.)

What each line proves:

1. **`Search mods...`** — the scan starts before any mod is loaded. Format string `Search mods...`
   at `0x054a0740`; the `Path:` format is `Path: "{}{}"{}` at `0x054a07d8`, i.e. `<game dir>/` +
   relative path + optional suffix. `<game dir>/` is a literal at `0x054a0778`.
2. **Search order is the log order**: `.ubi` first, then `<game>/mods`, then the user Documents
   folder, then the Public mod.io folder. This is the order the loader *scans*; whether it is also
   the order mods *override* each other in is not in the log (`INFERRED`: later paths win, which is
   the only order that makes the user folder useful).
3. **`.ubi` is special**: it is the only path without `(enabled by default)` — the suffix literal is
   at `0x054a0760`. So mods found there are *not* auto-enabled; they must be listed in the profile.
   This is exactly what `how-to.txt` says ("By default mods are activated when you place them.
   Except for the Ubi example mods.").
4. **Three paths are auto-enabling.** With `EnableNewMods` present in the active profile, any mod
   discovered under `<game>/mods`, the Documents mods folder or the mod.io folder should be enabled
   without a profile line. The log says 0 were.
5. **`Enabled mods: 0 (plus 0 nested)`** — nothing was active at that timestamp, and nothing was
   found nested inside an active mod either. `(plus {} nested)` is `0x054a0658`; the `[SubMod]`
   marker is `0x054a0620`.
6. **No error lines.** In particular there is no
   `{}: is disabled. It is missing a modinfo.json file` (`0x054a2af0`) and no
   `{}: is disabled because of missing modinfo.json` (`0x054a2eb8`) — which is the single most
   informative absence in the file (§7.2).
7. **Load order between mods** cannot be read from this log at all: with 0 enabled there is no
   `Load "{}" {}@{} (from "{}")` (`0x054a0558`) or `-- Load {}@{} (from {})` (`0x054a0578`) line.
   Ordering evidence would need a run with mods on.

---

## 6. What the loader is: strings, and what they do and do not prove

### 6.1 The string block

The whole file-based mod loader's vocabulary is one contiguous run of `.sdata` at
`0x054a03f0`–`0x054a0d08` (file offsets), with the schema/validator block at
`0x054a2a88`–`0x054a3158` and the path constants at `0x054a38b0`–`0x054a38e8`:

| offset | string | proves |
|---|---|---|
| `0x054a03f0` | `ActiveProfile ` | the profile key name |
| `0x054a0400` | `DisplayName ` | the profile display-name key |
| `0x054a0410` | `profile.txt` | the active-profile pointer file name |
| `0x054a0438` | `active-options.json` | legacy options file name |
| `0x054a0460` | `active-profile.txt` | legacy profile file name (not present on disk) |
| `0x054a0488` | `Init modloader (see mods/mod-loader.log for mod related logs)` | the loader is a named subsystem with its own log |
| `0x054a04c8` | `active-options.jsonc` | options file name |
| `0x054a04f8` | `rdsdk::CModArchive::Init` | engine class name |
| `0x054a0538` | `unversioned` | a version fallback for a mod without `Version` |
| `0x054a0548` | `mod-loader.log` | log file name |
| `0x054a0558` | `Load "{}" {}@{} (from "{}")` | per-mod load line: name, version@ModID, path |
| `0x054a0578` | `-- Load {}@{} (from {})` | second load-line form (dependency pass) |
| `0x054a0590` | `{}: is incompatible with {}` | `Dependencies/Incompatible` enforcement |
| `0x054a05b0` | `{}: is missing a dependency {}` | `Dependencies/Require` enforcement |
| `0x054a05f0` | `Activated mods: 0` | the zero form of the count line |
| `0x054a0608` | `export.bin` | the patched export binary |
| `0x054a0620` | `[SubMod]` | nested mods are labelled |
| `0x054a0630` | `Activated mods: {} (plus {} nested)` | count line |
| `0x054a0658` | `Enabled mods: {} (plus {} nested)` | count line (the one the log uses) |
| `0x054a0680` | `Enabled mod: {} {} ({}@{})` | per-mod enabled line |
| `0x054a06a0` | `Option: {}: {}` | per-option line |
| `0x054a06b0` | `rdsdk::CModArchive::LoadMods` | engine class name |
| `0x054a06d0` | `{}: is replaced by {}@{}` | `Dependencies/Deprecate` enforcement |
| `0x054a06f0` | `{} mod options found` | options count |
| `0x054a0708` | `Patching completed in {:.0f}s` | the loader rewrites XML, timed |
| `0x054a0728` | `FilesChanged: {}` | patch result count |
| `0x054a0740` | `Search mods...` | the log's first line |
| `0x054a0750` | `Unload all mods` | hot-reload support |
| `0x054a0760` | ` (enabled by default)` | the path suffix |
| `0x054a0778` | `<game dir>/` | how the game-dir path is rendered in the log |
| `0x054a0790` | `data/base/config/export/assets.xml` | the file the loader patches |
| `0x054a07d8` | `Path: "{}{}"{}` | the log's path line |
| `0x054a0918` | `{}: Can't find file to patch: {}` | patch failure message |
| `0x054a0940` | `rdsdk::CModArchive::Log` | engine class name |
| `0x054a0978` | `profiles` | the profile folder name |
| `0x054a0988` | `## Download mods at: https://mod.io/g/anno-117-pax-romana` | the header written into a new profile |
| `0x054a09c8` | `EnableNewMods` | the auto-enable switch |
| `0x054a0b38` | ` # not installed` | profile annotation for a listed-but-absent mod |
| `0x054a0b50` | `Empty` | profile state |
| `0x054a0b68` | `Mod Profile` | default `DisplayName` |
| `0x054a0b80` | `Default` | default profile name |
| `0x054a0c78` | `active-options.jsonc: {}` | options parse message |
| `0x054a2a88` | `modinfo.json` | the manifest file name |
| `0x054a2aa8` | `modinfo.jsonc` | the JSONC variant |
| `0x054a2ac8` | `data` | the payload folder name |
| `0x054a2ad8` | `.zip` | a mod may be a zip |
| `0x054a2af0` | `{}: is disabled. It is missing a modinfo.json file` | disabled-because-no-manifest |
| `0x054a2e40` | `{}: modinfo.json: {}` | manifest parse error |
| `0x054a2eb8` | `{}: is disabled because of missing modinfo.json` | second wording |
| `0x054a2ef0` | `{}: is not the correct game version. Expected "Anno": 8 in modinfo.json` | the Anno gate |
| `0x054a2f70` | `{}: Invalid ModID format. Please use only lowercase letters, numbers and dashes, e.g. "fancy-mod-creatorname"` | ModID syntax |
| `0x054a38b0` | `mods{}` | path join fragment |
| `0x054a38b8`/`0x054a38c0` | `mods` | the mods folder name |
| `0x054a38d0` | `mods/.ubi` | **the `.ubi` search path is a compiled-in constant** |
| `0x054a38e8` | `data/dev/mods` | a dev-tree mods path, not used by this install |

### 6.2 `mod.io` and `11358`

`mod.io` occurs in 19 distinct strings, all in one block at `0x057c5770`–`0x057cd2e0` — that is the
**mod.io SDK** (error texts, `/games/{game-id}/mods/{mod-id}/…` REST routes, `mod.io/{}/{}/`,
`mod.io service initialization complete`), not the file-based loader. It is a separate subsystem that
happens to write into the same `mods` concept.

`11358` as a raw byte sequence: **0 occurrences in 396,163,064 bytes.** `4169` is also 0. So the id
in `C:/Users/Public/mod.io/11358/mods` is **not** a literal in the executable — it comes from a config
value or from the SDK's runtime initialisation. `UNKNOWN` where. What would settle it: the caller of
the `mod.io/{}/{}/` formatter at `0x057cd2e0`, or a grep of `config.rda`'s `data/base/config/…` for
`11358`.

### 6.3 What the strings do *not* prove

They prove **names the engine knows**: file names, folder names, the `.ubi` path, the log wording, the
`Anno: 8` gate, the `ModID` syntax rule, and that a `Dependencies` object with five named arrays is
understood. They do **not** prove any of: when each message fires, in what order mods load, whether a
dash prefix disables a folder, whether unknown keys are ignored, or which file wins when two paths
provide the same path. Each of those needs the predicate, not the name.

### 6.4 Where the code is

The strings are referenced from code that lives in `.sdata` (not in a `.text` section — this PE has no
`.text`; `.sdata` is 87,732,224 B and `.didata` is 265,580,680 B, i.e. 87.7 MB / 265.6 MB). Verified code references found by the
RIP-relative scan, with the referencing instruction:

| target string | code site (file offset) | instruction |
|---|---|---|
| `{}: is disabled. It is missing a modinfo.json file` | `0x00468de2` | `lea r8,[rip+0x503b507]`, then `mov edx,2`, `call 0x38c930` — a log call |
| `modinfo.json` | `0x004672d0` | `mov ecx,[rip+0x503c3b4]` (copies the 4-byte tail of the name into a built string) |
| ` (enabled by default)` | `0x004273d7`, `0x0042821d` | `lea r8,[rip+…]` / `lea rax,[rip+…]` in the path-logging code |

`Search mods...`, `mods/.ubi`, `active-profile.txt`, `active-options.jsonc`, `Enabled mods: {}` and
`modinfo.jsonc` have **no** 4-byte-relative reference and no 8-byte absolute reference anywhere in the
file (both scans over all 396,163,064 bytes). They are reached through a table or a computed pointer,
so a static xref walk from the string does not reach the loader. `INFERRED` consequence: the loader
holds its messages in a table, and the dash predicate has to be found from the table, not from a
string xref.

One near-miss worth recording so it is not repeated: `0x004300f1` is
`cmp byte ptr [r10], 0x2d` / `jne` — a first-character `-` test, but in a function that also tests
`[rcx+0x91]`, the same `+0x91` flag `AGENTS.md` records as the read-vs-write selector in the Anno 1800
FileDB serialiser. That makes it a FileDB value parser, **not** the mod-folder filter. Do not cite it
for the dash rule.

---

## 7. The dash-prefix rule

### 7.1 The counts

| measure | count | source |
|---|---:|---|
| directories in `mods/` | 143,712 | walk |
| directories whose own name starts with `-` | **16** | walk |
| directories whose own name starts with `.` | 7 | walk |
| all other directories | 143,689 | walk |
| directories that contain a `modinfo.json(c)` and are dash-named | **13** | walk |
| directories that contain a `modinfo.json(c)` and are not dash-named | 28,963 | walk |
| mod roots at depth 2 (`mods/*/*` with a manifest) | 25 | walk |

The 13 dash-named mods are: `-[Modding Tools] anno-117-guid-explorer`; three under
`-Mods Do Not Delete` (`-[Gameplay] aggressive-pirate-raids`, `-[Gameplay] all-rivals-become-extreme-vadim`,
`-[Gameplay] combat-ai-overhaul-vadim`); and six under `TESTS MODS`
(`-[Content] Temple of Jupiter_1_1`, `-[Gameplay] buildable-caeso-ships`,
`-[Landscaping] celtic-forest-denser-vadim`, `-[Map] Mare Nostrum (TAMPER)`,
`-[Misc] AmbientClearView (Ixam97)`, `-[Modding Tools] anno-117-guid-explorer`).

### 7.2 What the log correlates with

- `-temp disable current mods` is dash-named and is the **only** folder between the 21 depth-2 mod
  roots and the loader's `<game>/mods` search path. (The other 3 mods sit one level deeper, under
  `-Mods Do Not Delete`.)
- Under it there are **20 non-dash-named mod roots** at depth 2 (`[Gameplay] depot-storage-increase`,
  `[Cheat] cheat-keybinds-serp`, `[Graphics] natural-forests`, …).
- The active profile has `EnableNewMods` present, so those 20 would be auto-enabled *if they were
  discovered*.
- The log says `Enabled mods: 0 (plus 0 nested)`, and emits **no** `is disabled … missing a
  modinfo.json file` line — which is what it would print for a scanned directory that has no manifest
  (and `-temp disable current mods` has none at its root).

### 7.3 Verdict: INFERRED

**The dash rule is INFERRED, not proven.** Two mechanisms fit the log:

- **(a) dash-prefixed directories are skipped before the manifest check.** Fits every observation,
  including the absence of the missing-manifest message.
- **(b) the loader does not descend into directories that are not themselves mods**, and never
  reaches depth 2 under `<game>/mods` at all. Also fits, but requires that a non-mod directory be
  skipped silently — i.e. that the `is disabled … missing a modinfo.json` message is not emitted for
  scan candidates.

(a) explains one observation more than (b), so it is the better reading, and it matches the folder
names the user chose (`-temp disable current mods`, `-Mods Do Not Delete`, `-[Gameplay] …`). It is
still not proof. Note also that under either mechanism, `-temp disable current mods` is the *parent*
that matters: the 20 non-dash children inside it are irrelevant to the count.

**What would settle it**, in order of cost:

1. Find the directory-entry predicate in the loader and read it: start from the ` (enabled by default)`
   reference at `0x0042821d` (path logging, so the same function owns the scan loop) and walk the
   loop for a first-byte compare against `0x2d`. A hit inside that function is proof; the `0x004300f1`
   hit is not (§6.4).
2. Run the loader with one folder renamed: `mods\<name>` vs `mods\-<name>`, each with a valid
   `modinfo.json`, and diff `mod-loader.log`. **This cannot be done in this survey** — it writes to
   the install or to `Documents`, both forbidden here.
3. Compare against Anno 1800's loader on this machine, if its `mods/` and `mod-loader.log` still
   exist, with a dash-named mod known to be ignored.

Until one of those is done, every statement about the dash rule in this document is `INFERRED`.

---

## 8. The 3.36 GB map import: `wm-island-native_wm_import_010941`

### 8.1 Shape

`-temp disable current mods\wm-island-native_wm_import_010941` — **8,047 files / 3,355,775,881 B**,
the single largest entry in `mods/` (65.6 % of all bytes). Top level:

```
modinfo.json                     375
README.md                        252
PLAYTEST_README.txt              905
MAPTEMPLATE_SESSION_BLOCKED.md  1146
data\                         8,043 files
```

`data\` splits into two trees only:

| path | files | what |
|---|---:|---|
| `data\dlc01\provinces\roman\islands\pool\roman_dlc01_island_continental_01\` | 8,041 | the island package |
| `data\base\config\export\assets.xml` | 1 | 536 B of `ModOps` |
| `data\base\config\engine\ambientsettings\NATIVE_AMBIENT_PROVENANCE.txt` | 1 | 466 B note; **no ambient XML shipped** |

Island package by extension (8,041 files / 3,355,772,201 B):

| ext | files | bytes | note |
|---|---:|---:|---|
| `.xml` | 2,514 | 2,438,717,608 | **authoring sidecars**, not game data (`meshes/*.xml`, `normalmaps/*.xml`); 1,430 of them are 1,142,090 B |
| `.dds` | 2,999 | 644,275,232 | tintmaps, `tintmaps\{1..6}\<x>x<y>.dds`; 2,988 are 131,200 B, 3 are 524,416 B |
| `.tmc` | 775 | 129,681,280 | mesh pages; 720 are 65,736 B |
| `.ctt` | 1,737 | 56,907,548 | normalmap pages, 1,696 distinct sizes |
| `.a7m` | 1 | 42,924,688 | the island document, regenerated |
| `.data` | 2 | 42,922,744 | `*.a7m_unpacked\gamedata.data` (12,893,008) and `rd3d.data` (30,029,736) — debug extracts, not a game path |
| `.png` | 4 | 329,771 | map images, replaced |
| `.a7minfo` | 1 | 6,240 | |
| `.a7me` | 1 | 4,360 | |
| `.txt` | 7 | 2,730 | bake stamps / provenance |

**73 % of the mod's bytes are the 2,514 `.xml` sidecars.** The engine reads `.tmc`/`.ctt`/`.dds`; the
XML mirrors are authoring output and add no game data.

### 8.2 Is it a delta or a complete session?

**It is a delta over one shipped island.** Measured against all 452,477 records of
`islands\index.tsv`:

| | count | bytes |
|---|---:|---:|
| vanilla records under `data/dlc01/provinces/roman/islands/pool/roman_dlc01_island_continental_01/` | 5,548 | 905,080,891 |
| mod files under the same prefix | 8,041 | 3,355,772,201 |
| paths present in **both** (i.e. overwritten) | 5,518 | 874,129,119 (mod side) |
| paths **only in the mod** (added) | 2,523 | 2,481,643,082 |
| paths **only in vanilla** (left untouched) | 30 | 48,620,848 |

So the island `roman_dlc01_island_continental_01` **already exists in the retail install** — its pages
ship in `dlc01` archive 6 and its document trio in archive 40 (`index.tsv` records carry archive `6`
for the tintmap/mesh/normalmap pages and `40` for `.a7m`/`.a7me`/`.a7minfo`). The vanilla document is
`roman_dlc01_island_continental_01.a7m` (17,898,714 B) whose two members are `gamedata.data`
(12,846,712 B uncompressed / 5,428,580 compressed) and `rd3d.data` (35,774,136 / 12,469,191). The mod
replaces that `.a7m` with a 42,924,688 B one.

The 2,523 added paths account for 2,481,643,082 B and break down exactly as
`2,438,717,608` (`.xml` sidecars) + `42,922,744` (`*.a7m_unpacked\*.data`) + `2,730` (`.txt`). **None
of it is content the engine loads**: the `.xml` mirror the binary pages, the `.a7m_unpacked` folder is
not a shipped namespace path, and the `.txt` are provenance notes.

Of the 5,518 overwritten paths, only three groups actually change content, measured by file size
(hashes were **not** compared, so "size-identical" means exactly that and no more):

| group | files | verdict |
|---|---:|---|
| `.a7m` | 1 | replaced: mod 42,924,688 B vs vanilla 17,898,714 B |
| `.png` | 4 | replaced: 0 of 4 size-identical |
| `.dds` | 2,999 | 2,995 size-identical, 4 differ |
| `.ctt` | 1,737 | 1,737 size-identical (vanilla has 1,765 — see below) |
| `.tmc` | 775 | 775 size-identical |
| `.a7me`, `.a7minfo` | 2 | size-identical |

The 30 untouched vanilla paths are the concrete risk: **28 `.ctt` normalmap pages** (vanilla has
1,765 `.ctt`, the mod ships 1,737) plus the two `.a7m` members, which the replacement `.a7m`
supersedes. So 28 normalmap pages keep their vanilla content while the heightmap, tintmaps and meshes
above them changed. That is a delta, and it is incomplete in a way the mod's own README does not
mention (`MAPTEMPLATE_SESSION_BLOCKED.md` only admits that `.a7t` and binary `.tmc` regen are
blocked).

The tintmap stamp states the bake parameters and the limits, and is the mod's own record:

```
stamp=2026-10-14T01:11:51.3231519Z
island=native_wm_import_010941
height=1537x1537   material=768x768
matSet=data/dlc01/graphics/library/environment/material_sets/roman_materialset_02_volcanic.xml
grid=24576x24576   pagesWritten=2987 pagesSkipped=0 bytes=391894400
replaced=Mode A continental tintmaps (no vanilla blend)
recipe=IE TerrainTintMapExportSynchronizer twin · MatSet roles + height/slope → YCC/pow2 DXT1
evidence=FUN_1422b6900 /tintmaps/ · TintMapPages.Apply · TINT_YCC_COMPRESSED
tmc=binary .tmc regen BLOCKED (LoadMeshCluster@0x1422e5110)
```

`NATIVE_AMBIENT_PROVENANCE.txt` records that the ambient is *not* shipped:
`GlobalAmbientName=amb_roman_01`, `runtime=game loads amb XML from config.rda — do not ship invented
sound banks`. Vanilla does ship `ambientsettings/amb_roman_01` (3 records), so the island runs on the
vanilla ambient.

### 8.3 The `assets.xml` it ships is a patch, not a replacement

`data\base\config\export\assets.xml` (536 B) is pure `ModOps`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<!-- Force spawn: overlay roman_dlc01_island_continental_01 pool files + Island name lock -->
<ModOps>
  <ModOp Add="/AssetList/Groups[last()]"><Group><Assets /></Group></ModOp>
  <Asset>
    <BaseAssetGUID>145426</BaseAssetGUID>
    <Values>
      <Standard><GUID>145426</GUID><Name>roman_dlc01_island_continental_01</Name></Standard>
      <Island><NameOfIsland>roman_dlc01_island_continental_01</NameOfIsland></Island>
    </Values>
  </Asset>
</ModOps>
```

The vanilla `data/base/config/export/assets.xml` is **46,440,056 B** (archive 3, plus a 32 B
`assets.xml.checksum` sibling). The loader patches that file — it does not swap it. This is the same
mechanism the shipped `free-farmfields-ubi` uses at 295 B. It confirms the loader is an XML-overlay
engine, not a file-replacement engine, for `data/base/config/**`.

`PLAYTEST_README.txt` is worth quoting because it is the user's own statement of intent and of the
limits: "Enable mod in game mod UI (turn off `-temp disable current mods` if it hides everything)" —
i.e. the user believes the dash prefix hides the folder, which is the user-side half of §7.

---

## 9. Shipped content vs user content

### 9.1 The answer

**Ubisoft-shipped, in `mods/`:** exactly two things —

1. `mods\how-to.txt` — 1,118 B, SHA-256
   `E7F40482AFF49A0E623224C92E91A4F6904EFCC924282A5F1A93584077D23B23`, mtime `2026-10-15 19:37:09`
2. `mods\.ubi\` — 8 files, 4,060 B, every one with creation time = mtime = `2026-10-15 19:37:09`
   (free-farmfields-ubi 411+295, hot-reload-ubi 445+564, infinite-material-ubi 657+664,
   infinite-money-ubi 610+414)

**Everything else — the 138,358 files under `-temp disable current mods` — is user content**,
including the user's own second copy of the same 9 files at `-temp disable current mods\.ubi` (8/8
SHA-256 identical to the shipped set) and `-temp disable current mods\how-to.txt` (identical to the
root one), plus the 24 user mods, the 28,934 generated Asset-Splitter mods, and the 3.36 GB import.

### 9.2 How that is known

Five independent facts, in descending strength:

1. **The engine hard-codes the `.ubi` path.** `mods/.ubi` is a compiled-in string at `0x054a38d0`,
   next to the generic `mods` fragments (`0x054a38b0`–`0x054a38c0`). A folder the executable names is
   an engine/Ubi concept, not a user's idea.
2. **The timestamps match the build, and nothing else does.** All 9 shipped files carry
   `2026-10-15 19:37:09`. The exe's own build strings are
   `3.0.1733841.313942 //Anno8/Anno117_v3_0` (`0x054a3460`) and `2026-10-15` (`0x054a34a8`). Every
   other entry in `mods/` carries a user date instead — the user's own copy of the same files was
   created `2026-06-08` and last written `2026-09-19`, the mod folders span `2026-07-04` to
   `2026-10-17`, and the two `.zip`s were touched `2026-11-01`. That is months of user activity, not
   one build.
3. **The content is the official documentation.** `how-to.txt` points at
   `https://mod.io/g/anno-117-pax-romana`, at `https://jakobharder.github.io/anno-mod-loader/` and at
   the GuidRanges reservation page, and names `<user documents>/Anno 117 - Pax Romana/mods/` as the
   install target — a Ubisoft-authored readme for a Ubisoft feature.
4. **The same text is byte-identical in three places** (`mods\how-to.txt`,
   `-temp disable current mods\how-to.txt` dated `2026-09-12`, and
   `…\TESTS MODS\how-to.txt` dated `2026-08-22`). Identical content under three user-chosen paths is
   a user copying the shipped readme, not three independent authors.
5. **The log treats `.ubi` differently from every other path** (§5, item 3): the one path with no
   `(enabled by default)`.

### 9.3 What cannot be proven here

Steam's local `appmanifest_*.acf` does not list depot files, so there is no local manifest to diff
against. The claim "shipped by Ubisoft" therefore rests on the engine string, the build-timestamp
match and the content, not on a signed file list. To prove it cryptically: fetch the depot manifest
for app 117's depots from Steam and compare SHA-1s. `UNKNOWN` — not attempted.

### 9.4 Correction to `FORMAT-SURVEY.md` §5

> "every folder there is dash-prefixed, which is why the log reports `Enabled mods: 0`"

Wrong on the count and imprecise on the cause. 16 of 143,712 directories are dash-prefixed; 13 of
them are mod roots. What is dash-prefixed is the one **container** folder (`-temp disable current
mods`) that holds the user's whole collection. Whether the dash is what stops the scan is `INFERRED`
(§7). The rest of §5 — 138,367 files, the Asset-Splitter export, `rdsdk::CModArchive::Init`, the
`mod-loader.log` reference — is correct and is extended here.

---

## 10. Evidence index

| claim | source |
|---|---|
| 138,367 files / 5,117,453,801 B / 143,712 dirs | `os.walk` of `mods/`, every file sized; `mods-inventory.csv` |
| 3 root entries, 27 entries under `-temp disable current mods` | complete directory listings |
| 28,976 modinfo, 18 key-sets, key/type/Anno/Difficulty distributions | JSONC-stripping parse of all 28,976 files, 0 failures |
| loader key names, message set, `mods/.ubi`, `Anno: 8` gate, `ModID` rule | full-file string scan; offsets in §6.1 |
| `11358` not a literal | raw byte scan of 396,163,064 B: 0 hits |
| code refs to three strings | unaligned 4-byte RIP-disp scan + Capstone 5.0.7 at `0x004672d0`, `0x00468de2`, `0x004273d7`, `0x0042821d` |
| PE section VA/raw mapping | PE header parse (§0) |
| 4 search paths, 0 enabled, no error lines | `mod-loader.log`, 478 B, quoted in full |
| `ActiveProfile default`, `EnableNewMods` present | `profile.txt` 347 B, `profiles\default.txt` 465 B, quoted in full |
| `.ubi` = 8 files, 4,060 B, all at build time | file listing + timestamps |
| two `.ubi` copies identical | SHA-256 of 8/8 files |
| island replaced, not added | `islands\index.tsv` (452,477 records) vs the mod's 8,041 paths: 5,518 both, 2,523 mod-only, 30 vanilla-only |
| vanilla `assets.xml` 46,440,056 B in archive 3 | `index.tsv` record `data/base/config/export/assets.xml` |
| vanilla `.a7m` 17,898,714 B with two members | `index.tsv` records for `…a7m`, `…a7m\|gamedata.data`, `…a7m\|rd3d.data` |
| bake parameters, ambient provenance | `NATIVE_TINTMAP_BAKE_STAMP.txt`, `NATIVE_AMBIENT_PROVENANCE.txt`, quoted in full |

---

## 11. Five findings

1. **The loader is Ubisoft's, the content is not.** `mods/.ubi` is a compiled-in string
   (`0x054a38d0`), the four `.ubi` example mods and `how-to.txt` carry the build timestamp
   `2026-10-15 19:37:09`, and 138,358 of the 138,367 files are user content — 28,934 of them an
   Asset-Splitter export that is not an install input.
2. **`Anno: 8` is the gate, and it is universal.** All 28,976 `modinfo` files declare `Anno: 8`, the
   loader's own message names the literal (`Expected "Anno": 8`, `0x054a2ef0`), and it matches
   `InternalName = Anno8.exe`. A 117 mod and an 1800 mod cannot be confused by the loader.
3. **The schema in use is wider than the schema the loader names.** The loader's key table
   (`0x054a2f38`–`0x054a3158`) has no `Version`, no `Dependencies/Optional`, no `ModioResourceId`,
   no `changelog`, yet 28,976 / 28,942 / 1 / 1 files use them. Unknown keys are therefore tolerated
   (`INFERRED`), which is why the ecosystem's manifests carry legacy 1800 keys (`IncompatibleIds`,
   `ModDependencies`, `LoadAfterIds`) without breaking.
4. **The 3.36 GB import is a delta on a shipped island, and 73 % of it is not game data.** It
   overwrites 5,518 of the 5,548 vanilla paths under
   `data/dlc01/…/roman_dlc01_island_continental_01/`, adds 2,523 paths of which 2,438,717,608 B are
   `.xml` authoring sidecars, and leaves 28 vanilla `.ctt` normalmap pages un-overridden.
5. **Nothing is enabled, and the reason is not in the log.** `Enabled mods: 0 (plus 0 nested)` with
   `EnableNewMods` active and 20 non-dash mod roots one level below `<game>/mods` means the scan
   stopped at `-temp disable current mods`. The dash rule explains it best but is `INFERRED`: the log
   records the outcome, not the predicate.

---

## 12. Unresolved

1. **The dash predicate.** `INFERRED` only (§7.3). Needs the loader's directory loop read, or a
   controlled rename in a writable mods folder.
2. **Which profile file this build reads first** — `profile.txt` or `active-profile.txt`. Both are
   strings; only `profile.txt` exists on disk; `how-to.txt` documents the other one.
3. **The `{key, type, required}` table** behind `'{}' is missing` (`0x054a2bb8`). The required-key set
   in §2.3 is a distribution, not a schema.
4. **Why `Dependencies/Optional` and `Version` are absent from the loader's key table** yet accepted
   by 28,942 and 28,976 files. Tolerated-unknown is `INFERRED`.
5. **Case handling of `Difficulty`.** `normal` is not in the table and every shipped file is
   lowercase against a capitalised table; the compare site was not read.
6. **Where `11358` comes from.** 0 occurrences in the exe; the path is real (§4.1).
7. **Mod override order across the four search paths.** The log gives scan order only.
8. **Whether the 28 un-overridden `.ctt` pages actually render stale normals** in game. The path
   comparison proves they are not shipped by the mod; the visual consequence is untested.
9. **What the 2,514 `.xml` sidecars are for.** They are not in the vanilla namespace and the engine
   reads `.tmc`/`.ctt`. `UNKNOWN` whether the loader or a tool consumes them.
10. **`data/dev/mods`** (`0x054a38e8`) — a mods path the log never mentions. `UNKNOWN` when it is used.
11. **Depot-level proof of the shipped set** (§9.3). Needs the Steam depot manifest.
12. **The 0-byte `C:\Users\Public\mod.io\11358\metadata\state.json`** — whether the mod.io SDK writes
    it on first launch or the folder is a stub from the installer. `UNKNOWN`; both are consistent with
    a never-used mod.io path.
