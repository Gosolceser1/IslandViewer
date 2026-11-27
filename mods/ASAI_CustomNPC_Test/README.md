# ASAI_CustomNPC_Test

One new, independent Anno 1800 AI opponent: **Ada Sterling**, participant `Mod1`, a
masked **Nightmare-tier** rival. She is not a clone of a shipped character:

* her own profile asset (GUID 2001000001) and participant slot `Mod1`;
* her own archetype asset, `Profile_Template_2ndParty_Nightmare` (GUID 2001000004),
  derived from the Hard template (170) and tuned past **every** shipped rival on every
  difficulty knob (the hardest shipped holders are Alonso Gravez's 7-minute attack cycle
  and Vicente Silva's 58-ship war fleet; hers are 5 minutes and 60 ships);
* a recoloured Pyrophorian mask portrait (campaign rig, crimson robe, bone mask) — no
  vanilla rival uses that face;
* her own company logo, colour (`Color14`), 30-point selection cost (the highest in the
  game) and her own quest lighthouse, "Sterling's Lighthouse".

**Every feature of the current build — including the random house looks for all players — is listed in
`FEATURES.md`.** The analysis behind every field is in `docs/anno1800/CUSTOM-NPC.md`.

## Files

```
modinfo.json
data/config/export/main/asset/assets.xml     14 ModOps: 7 new assets + 2 list patches + 5 house-model patches
data/config/gui/texts_<13 languages>.xml     7 text ids each: name, biography, infotip, lighthouse, quest title/story/hint
data/graphics/portraits/narrative/asai_nightmare/asai_nightmare.cfg
                                             shipped Pyrophorian campaign rig, 2 tints
data/graphics/buildings/3rd_party/asai_questobject/asai_questobject.cfg
                                             shipped quest lighthouse, 4 tints
data/config/portraitcam/creategameasai.portraitcam
                                             copy of the shipped Bente camera (132 B)
data/ui/2kimages/main/profiles/asai_nightmare_01_{0..3}.dds
data/ui/2kimages/main/profiles/playerlogos/{large,small}/player_logo_asai_{0..3}.dds
art/make_icons.py                            regenerates the icons from the shipped portrait
art/source/*.png                             icon sources
tools/make_texts.py                          regenerates the 13 text patches
tools/make_portrait_cfg.py                   regenerates the portrait cfg from the game
tools/make_questobject_cfg.py                regenerates the lighthouse cfg from the game
tools/loader_test.py                         applies the mod with the loader reproduction
tools/text_test.py                           applies the text patch the same way
validate.py                                  reference / enum / hardness / file gate
```

## Install

Anno 1800's PC build has an integrated mod loader. Copy this whole folder to
`Documents\Anno 1800\mods\ASAI_CustomNPC_Test` (that is the folder the loader logs to,
`Documents\Anno 1800\log\mod-loader.log`; a community loader reads `<game>\mods` instead).
The `modinfo.json` uses `"Anno": 7`, the 1800 value.

Start a **new** game. Ada Sterling appears as a pickable rival; the `Normal` preset roster
also contains her, so she spawns even if the selection screen does not list her. A save
made before this build keeps the old quest lighthouse; a new game places
"Sterling's Lighthouse".

Remove the folder to uninstall.

## What is verified, and what is not

Verified against the shipped data and the executable (see `validate.py`, **150/150**):

* the ModOps apply to the real 289 MB `assets.xml` under a reproduction of the
  loader's 1800 rules, with **0 warnings**;
* `Mod1` is a known participant id: entry 149 of the engine's 169-entry table and in the
  shipped `ParticipantID` dataset;
* the new archetype is real: the profile on 2001000004 on 170, and on 20 direction-checked
  knobs Nightmare is strictly beyond every shipped profile that sets one (Gravez's attack
  cycle 420,000 -> 300,000 ms; Silva's war fleet 58 -> 60 ships; etc.);
* no shipped profile has the same 30-knob tuple, and Nightmare differs from Margaret on
  all 30;
* the doctrine itself is new: capital-ships-only fleet (Liner/Battle Cruiser/Monitor), a
  harbour-first five-entry target priority list, construction budget 100, no cultural
  modules — no shipped profile shares the fleet, target list, budget or their combination;
* her quest pool now serves one real quest: asset 2001000008 (`A7_QuestDeliveryObject`,
  "The Nightmare's Toll") — deliver 30 timber to her lighthouse, money reward and +5
  reputation, 30-minute cooldown, offered from the early game. The quest is cloned from the
  shipped Mercier delivery quest and fully retargeted (giver, texts, reward, participant).
* her starting relations are a full 13-slot web: Bente 70 + trade rights (her friend),
  Qing 45, Wibblesock 35, O'Mara 30 + trade rights, Smith 25, Gasparov 20, Mercier 20,
  Silva 15, Malching 5, Gravez 0 and Margaret Hunt 0 (her enemies), and both pirate
  factions 60 + trade rights (she does business with them); default 10/20 for everyone
  else. Vanilla rivals do not list `Mod1`, so they start at their own default (about 50,
  Peace) toward her — she is colder toward them than they are toward her.
* the mod linter reads all 14 files / 60 ModOps with 0 findings (it flags two expected
  1800 `modinfo.json` deltas: `Anno` 7, the spec's 1800 value, and no 117-only `Difficulty`);
* every field path used is one a shipped asset of the same family uses; every referenced
  asset and text id resolves; the new GUIDs and text ids are free;
* the DDS pages are BC7 with the same sizes, mip counts and byte sizes as the shipped
  `campaign_portrait_pyrophorianleader_*` and `player_logo_28_*` pages;
* both model configs reference shipped meshes, animations and textures (only the
  `cDiffuseColor` tints differ);
* her quest lighthouse is a new `QuestLighthouse` asset (2001000007) with its own name
  text, and her own empty `QuestPool` (2001000003) is wired through
  `Profile/QuestStarterObject` and `Profile/QuestPoolList`. This is **quest setup, not
  AI**: the lighthouse is the landmark the player clicks for quests, and the pool is what
  makes it part of her profile. With no pool there is no quest landmark. A quest building
  also needs its `.ifo` (bounds/feedback) and `.bfg` (build geometry) beside the `.cfg`;
  without them the asset does not load and is never placed. All three files are shipped,
  and the live tooltip reads "Sterling's Lighthouse — Property of Ada Sterling".

**In the game (2026-11-15):** the loader log shows `Load [Gameplay] ASAI Custom NPC Test`
and `Loading complete` with no error; the rival-selection screen showed the Ada Sterling
card with her name, biography and mask portrait; a Normal sandbox started with her as an
AI that owned and built on an island; a save from the earlier build loaded with this
build renders the new masked Pyrophorian portrait on her island banner; and a new game
places her own lighthouse, the tooltip reading "Sterling's Lighthouse — Property of Ada
Sterling". Proof images: `docs/anno1800/evidence/custom-npc-*.jpg`.

**Not yet verified live** (data-verified only): the 13-slot relationship web on the
diplomacy screen, her capital-ship fleet and war behaviour (the watched sessions ran only
a couple of minutes), a save written *by* the current build and reloaded, and the new
delivery quest being accepted and completed. See §5.2 of `docs/anno1800/CUSTOM-NPC.md`
for the full matrix.

Not yet exercised: the diplomacy screen, a second-island expansion, war, quests, a save
written by this exact build, multiplayer. See `docs/anno1800/CUSTOM-NPC.md` §5.2.

## Customise

* **Name and biography** — `tools/make_texts.py`, ids 2001000001 / 2001000005 /
  2001000006 / 2001000007.
* **Portrait art** — edit the tint in `art/make_icons.py`, run it (it reads the shipped
  Pyrophorian portrait and recolours it).
* **3D look** — `tools/make_portrait_cfg.py` (two material tints); a fully new body needs
  a new `.rdm` mesh + animations.
* **AI personality** — the `ConstructionAI`, `MilitaryAI`, `Diplomacy` and `BuyShares`
  blocks of the archetype asset 2001000004 in `assets.xml`.
* **Another NPC** — take `Mod2` (or any free slot), a new GUID block in
  2,001,000,000–2,001,009,999, and a new profile asset.
* **Quests** — not authored: the profile carries no `QuestPoolList`. Quests are
  `Quest`/`TriggerQuest` assets inside a `QuestPool`; the wiring is in the analysis
  document §7.
