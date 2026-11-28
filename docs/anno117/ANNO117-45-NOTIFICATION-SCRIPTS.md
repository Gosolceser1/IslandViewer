# Scripts used for the notification / icon work

Game: 117        Topic: notification
Status: current
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -
Everything here is read-only tooling: it parses the game's data, measures screenshots, and generates
the mod. None of it modifies game files.

## Requirements

* Python 3 with `Pillow` and `numpy`
* `RdaConsole.exe` — reads entries out of `maindata` (list / find / read / extract / filedb)
* `texconv.exe` — DDS → PNG (`-y -f BC7_UNORM -ft png`)
* `xmltest.exe` (ModTool) — simulates the mod loader on a patch file

Paths used during the work:

```
game        C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana
source xml  ...\AnnoAssets Update 3.0 ...\Anno117\source_xml_anno117   (assets/templates/properties/texts)
RdaConsole  tools\projects\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe
texconv/xmltest  ...\ModTool_5.55\ModTool\bin\
```

## generators/

The mod generators, in the order they were written. The last one is the one that ships (the mod's
`build.py` is the same code with the paths parameterised).

| script | what it generates |
|---|---|
| `make_full_characternotif.py` | first CharacterNotification test (cheat #13 only, advisor profile) |
| `make_icon_portraits.py` | the 2D `Portrait` assets + participants (icon in the portrait slot) |
| `make_combined_mod.py` / `make_combined_mod2.py` / `make_combined_mod3.py` | the single merged mod; v3 adds confirmations, probes, failures |
| `make_icons.py` | extracts the 15 icon DDS, converts, composes the PNGs |
| `make_fulltext_mod.py`, `make_shorttext_mod.py`, `make_chain_test.py`, `make_banner_test.py`, `make_final_mod.py`, `make_characternotif_test.py`, `make_icon_test.py` | earlier delivery variants (toast chains, short text, banner) — superseded |
| `patch_texts.py` | rewrites the marker/name tables when the wording changed to primary/alternate |
| `gen117.py` | generic asset/scene helper used during the study |
| `make_sheet.py` | contact sheet of the icons for visual review |

## analysis/

Studies of the notification system and of Serp's mod.

| script | what it answers |
|---|---|
| `study_notif_types.py` | every notification template, its fields and text-length ranges |
| `study_surfaces.py`, `study_major.py`, `study_warning.py`, `study_char_major.py` | which surface fits which text length; MajorNotification limits |
| `serp_texts.py`, `serp_split.py`, `serp_counts.py`, `serp_triggers.py` | Serp's triggers, texts and chunking |
| `char_notif_profiles.py` | CharacterNotification profile usage (33 assets) and body lengths |
| `crossref_serp.py`, `crossref_lang.py` | trigger ↔ text ↔ language cross-references |
| `scan_lua_notif.py`, `ui_census.py` | what the shipped Lua can do with notifications |
| `scene_probe.py`, `scene_inventory.py`, `decode_scene1.py`, `scene_strings.py`, `scene_names.py`, `extract_pwl.py` | scene/PWL decoding attempts and results |
| `crc_probe.py`, `find_prop_crcs.py`, `probe_guid_prefix.py`, `find_components.py` | CRC32 property-name probes in the scene |
| `dump_tails.py`, `diff_daynight.py`, `diff_pairs.py` | scene tail strings, controlled scene diffs |
| `simulate_fulltext.py`, `simulate_infotip.py`, `test_text_add.py`, `verify_shorttext.py` | loader simulations of the text/patch variants |
| `compare_v114.py` | compares Serp 1.11/1.14 data |
| `imgstat.py`, `imgchan.py` | image statistics / channel checks for the icon textures |

## icons/

Sub-pixel measurement of the portrait slot from the 4K screenshots and visual verification.

| script | what it produces |
|---|---|
| `measure.py` | sub-pixel 50 % edge crossings → `screen = origin + canvas * scale` |
| `fitimg.py`, `fitncc.py` | affine registration of a source PNG onto the screenshot (residuals) |
| `overlay.py` | warps an icon through the fitted affine and diffs it against the shot |
| `medallion.py`, `rim.py`, `edges.py` | RANSAC circle fit of the medallion face / gold rim |
| `final.py` | prints the final numbers and the per-icon table |

## ui/

Scene and asset-model decoding.

| script | what it answers |
|---|---|
| `structure.py` | PHXSC record structure (property CRC + 4-byte value, length-prefixed strings) |
| `cam.py` | decodes `characternotification.portraitcam` (FoV, From, At, Up, Direction) |
| `crc.py`, `crc2.py`, `crc3.py` | CRC32(name) probes against the scene bytes |
| `mask.py`, `radial.py`, `alpha.py`, `compose.py` | medallion mask / ring / mosaic analysis |
| `floats.py`, `stats.py`, `scanexe.py`, `hexdump.py` | float scans, exe string scans, hexdumps |
| `match_strings.py`, `match2.py` | string matching between scene and exe |

## Reproducing the key results

```
# 1. fit the portrait slot (needs the 4K screenshots)
python icons/measure.py
python icons/overlay.py

# 2. build the mod (the shipped builder)
cd "Cheat Keybinds (Serp)" && python build.py --install
```
