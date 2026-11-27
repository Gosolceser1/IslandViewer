# ASAI Custom NPC Test — every feature in the mod

Anno 1800 mod, single player. Version 1.0.0, ModID `asai-custom-npc-test`.
Research notes behind every value: `docs/CUSTOM-NPC.md` (in the zip) — section numbers are given as §.

The mod has two independent parts:

1. **Ada Sterling**, a new AI rival (ModOps 1–9).
2. **Random house looks** for every Old World house of every player (ModOps 10–14).

All changes are mod-loader patches (`ModOps`). No shipped game file is replaced.

---

## Part 1 — Ada Sterling, a new AI rival

### 1.1 Who she is

| | |
|---|---|
| Name | **Ada Sterling** |
| Profile GUID | 2001000001 (`ASAI_CustomNPC_Test (Ada Sterling)`) |
| Participant slot | `Mod1` (engine index 149 — one of the 20 free mod slots `Mod1`…`Mod20`, §2.1) |
| Type | 2nd party (`ProfileType SecondParty`): builds, settles, trades, fights like the shipped rivals |
| Difficulty archetype | her own **Nightmare** archetype, GUID 2001000004 (based on the shipped Hard template 170) |
| Colour | `Color14` (used by no shipped rival) |
| Company logo | own "AS" logo, crimson, GUID 2001000002 (`PlayerLogoASai`) |
| Portrait | GUID 2001000000: the shipped Pyrophorian campaign face rig (`campaign_portrait_02` mesh, `3rd_party_07` animations), recoloured crimson robe / bone mask; female (`IsFemale 1`) |
| Portrait icon | `asai_nightmare_01` (256/128/64/32 BC7 pages + a 256×256 PNG) |
| Portrait cameras | own `creategameasai.portraitcam` for game creation / profile screens; shipped Pyrophorian left/right cameras; shipped active-trade camera |
| Voice lines | Lady Margaret Hunt's three "choose NPC" lines (258382–258384), placeholder |
| Notification background | shipped `bgr_character_01` |
| Ship drop reward pool | 193204 (Hunt's) |
| Info-corner tip | shipped 25000162 (`ProfileInfoCorner`) |
| Texts | name, biography, info-corner description — 13 languages (English text in all) |

Biography (2001000005): *"No one has seen Ada Sterling's face. The silvered mask is the only thing her partners,
rivals and creditors agree on. …"*
Info-corner description (2001000006): *"Nightmare opponent. Builds and settles faster than any rival, fields the
largest fleet, attacks without pause and does not make alliances."*

### 1.2 Where she appears

| Feature | How | ModOp |
|---|---|---|
| Rival-selection screen | added to `DifficultySettings` 2002450 `AvailableSecondParties`, cost **30 points** (most expensive rival; Margaret is 20) | 7 |
| Always in "Normal" games | `Mod1` added to the Normal roster (`DifficultySetup` 141149) beside Jorgensen, Smith, von Malching | 8 |

### 1.3 The Nightmare AI (archetype 2001000004)

Inherits everything from the shipped Hard template (170) and overrides these values. "Best shipped" is the most
extreme value among the 11 shipped rivals (§1.5).

**Construction**

| Setting | Nightmare | Best shipped |
|---|---:|---:|
| `Settle1stIslandDelay` | 1,000 ms | 5,000 |
| `Settle2ndIslandDelay` | 60,000 ms | 1,200,000 |
| `RespectReservations` | 0 (ignores island reservations) | — |
| `MinTimeBetweenBuilds` | 500 ms | 2,000 |
| `RubberbandSlowDown` | 0 (never slows when ahead) | 0.5 |
| Ground defence `SecurityFactor` Early → End game | 2.5 / 3 / 3.5 / 4 / 5 / 6 | Margaret 1.5 … 4 |
| `HighProtectIslandSecurityFactor` | 4 | 2.5 |
| City layout | regular grid, double-row blocks only | — |
| Culture modules | 0, no fences | — |
| Budget weights | construction 100, shares 25 | — |
| `ExpandForever` | 1 | — |
| `SecondPartyDifficulty` | Hard | — |

**Military**

| Setting | Nightmare | Best shipped |
|---|---:|---:|
| `AttackInterval` | 300,000 ms (5 min) | 420,000 (Gravez) |
| `AirAttackInterval` | 300,000 ms | 600,000 (Gravez, Silva, Hunt) |
| `MilitaryStrengthRatio` | 95 | Margaret 110 |
| `AdditionalUnitsRatio` | 2 | Margaret 1 |
| `OverkillAttackThreshold` | 40 | Margaret 20 |
| `OwnedShareThreshold` | 1 | Margaret 3 |
| `StrengthLevels/BudgetThreshold` | 150 | Margaret 110 |
| `StrengthLevels/UpdateInterval` | 5,000 ms | 15,000 |
| `CheckRepairInterval` | 2,000 ms | 5,000 |
| `CheckPatrolInterval` / `CheckAirPatrolInterval` | 10,000 ms | 30,000 (all rivals) |
| Patrol `MaxSize` | 10 | 7 (Silva) |
| War fleet | capital ships only: Liner 6, Battle Cruiser 4, Monitor 2 (no gunboats, no frigates) | — |
| Ship limit, peace (Early → End) | 8 / 12 / 17 / 21 / 26 / 30 | — |
| Ship limit, war (Early → End) | 15 / 24 / 33 / 42 / 51 / **60** | 58 (Silva) |
| Airship limit, peace (LateMid → End) | 10 / 15 / 22 | — |
| Airship limit, war (Mid → End) | 18 / 27 / 37 / **48** | 40 (Silva) |

Attack target priority, in order:
1. `Kontor` — larger harbour (up to 60 targets considered)
2. `MilitaryTakeoverTarget` — low takeover morale (50)
3. `MilitaryTakeoverTarget` — smaller harbour (40, skip 25 %)
4. `TradeShip` — nearer (30, skip 10 %)
5. `WarShip` — weaker (20, skip 40 %)

**Diplomacy**

| Setting | Value |
|---|---|
| Default reputation / memory toward unlisted players | 10 / 20 (best shipped default: 40) |
| `MaxMoneyRequest` | 100 (Margaret 40) |
| `MaxMoneyOffering` | 0 (never pays) |
| Reputation trigger delay | 5–60 s, dice −10…0 |
| Alliance threshold | 200 / partial 180 (above the scale: effectively never allies) |
| Trade rights threshold | 120 / 100 |
| Peace, ceasefire | 80 / 60 |
| Non-aggression | 120 / 100 |
| War-threat debuff | 300 for 3 h (Margaret 200) |

Starting relations (how *she* sees others; vanilla rivals start at their own default toward her):

| Rival | Rep. | Memory | Treaties |
|---|---:|---:|---|
| Bente Jorgensen | 70 | 70 | Peace, Trade rights — her only friend |
| Princess Qing | 45 | 40 | Peace |
| Willie Wibblesock | 35 | 30 | Peace |
| Beryl O'Mara | 30 | 25 | Peace, Trade rights |
| George Smith | 25 | 20 | Peace |
| Artur Gasparov | 20 | 15 | Peace |
| Hugo Mercier | 20 | 15 | Peace |
| Vicente Silva | 15 | 10 | Peace |
| Carl von Malching | 5 | 0 | Peace |
| Alonso Gravez | 0 | 0 | Peace — enemy |
| Lady Margaret Hunt | 0 | 0 | Peace — biggest enemy |
| Anne Harlow (pirate) | 60 | 50 | Peace, Trade rights |
| Jean LaFortune (pirate) | 60 | 50 | Peace, Trade rights |

**Shares**

| Setting | Value |
|---|---|
| `MaxAmountOfOtherShares` | 40 (Margaret 13) |
| Decision interval | 300,000–600,000 ms (best shipped 1,800,000–2,700,000) |
| `TakeoverIslandProbability` | 80 |
| `MilitaryTakeoverProbability` | 60 |
| Share priorities | currently needed 10 (+5 per share), later needed 5 (+2), random 0, own share 5 |

### 1.4 Sterling's Lighthouse (GUID 2001000007)

Her own quest building, placed on her island at game start (the shipped rivals' lighthouse, renamed and tinted
crimson). Model: `asai_questobject.cfg` (4 tinted materials) with its `.ifo` and `.bfg`. Tooltip: "Sterling's
Lighthouse — Property of Ada Sterling". Profile field `QuestStarterObject` points to it.

### 1.5 Her quest: "The Nightmare's Toll" (GUID 2001000008)

| | |
|---|---|
| Type | delivery quest (`A7_QuestDeliveryObject`), cloned from shipped Mercier quest 110745 |
| Pool | her own `QuestPool` 2001000003: top-level, 30 min pool cooldown, 30 min quest cooldown |
| Available | Early game → End game, first offer after 3 min |
| Task | deliver **30 timber** (product 1010196) to Sterling's Lighthouse |
| Delivered to | the quest giver's starter object (`HasStarterObject QuestGiver`) |
| Reward | money (`MoneyPool` 150038) and **+5** reputation with Ada |
| Fail / decline | −4 / −3 reputation with Ada |
| Texts | title 2001000011, story 2001000012, hint 2001000013 (13 languages) |
| Hint bubble | points at her lighthouse with her portrait |

---

## Part 2 — Random house looks for every player (ModOps 10–14)

Every Old World house tier gets **all** its cosmetic skin models added to its own model list. The game picks one
model at random for each house when it is built, so every house — yours, Ada's, every AI's — gets its own look
and keeps it. No script, no flicker (§10.8, confirmed live).

| House | GUID | Shipped models | Added | Skins added |
|---|---|---:|---:|---|
| Farmers | 1010343 | 4 | 16 | 694, 702, 716, 41529 |
| Workers | 1010344 | 5 | 20 | 698, 709, 717, 5244, 30488 |
| Artisans | 1010345 | 4 | 20 | 699, 710, 718, 5248, 30493 |
| Engineers | 1010346 | 8 | 32 | 700, 722, 711, 50357 |
| Investors | 1010347 | 7 | 35 | 701, 723, 712, 33022, 50356 |

Skins come from the cosmetic packs **Vibrant City** (06), **Old Town** (09), **Eldritch** (13), **Steampunk** (14),
**Pirate** (15) and **Celebration** (16). Players without them may see wrong houses.
Untested: applying a cosmetic skin by hand to a house that rolled one of the added models.

---

## GUIDs used

All in the community "Personal use" range 2,001,000,000–2,001,009,999
(github.com/anno-mods/GuidRanges). Reserve an own range before publishing.

| GUID | Asset / text |
|---|---|
| 2001000000 | Portrait |
| 2001000001 | Profile + name text |
| 2001000002 | Company logo |
| 2001000003 | Quest pool |
| 2001000004 | Nightmare archetype |
| 2001000005 | Biography text |
| 2001000006 | Info-corner description text |
| 2001000007 | Lighthouse + name text |
| 2001000008 | Quest |
| 2001000011–13 | Quest title, story, hint texts |

Free: 2001000009–10. 2001000020–21 were used by removed test triggers; start new assets at 2001000022.

## All ModOps (`data/config/export/main/asset/assets.xml`)

| # | Type | Target | Adds |
|---|---|---|---|
| 1 | addNextSibling | 101301 | Portrait 2001000000 |
| 2 | addNextSibling | 500986 | Logo 2001000002 |
| 3 | addNextSibling | 150082 | Quest pool 2001000003 |
| 4 | addNextSibling | 170 | Nightmare archetype 2001000004 |
| 5 | addNextSibling | 47 | Profile 2001000001 |
| 6 | addNextSibling | 100549 | Lighthouse 2001000007 |
| 7 | add | 2002450 `AvailableSecondParties` | selection entry, 30 points |
| 8 | add | 141149 `SecondParties` | `Mod1` in Normal roster |
| 9 | addNextSibling | 110745 | Quest 2001000008 |
| 10–14 | add | 1010343–1010347 `Object/Variations` | 123 house models |

Text patches: `data/config/gui/texts_<language>.xml`, 13 languages × 7 entries.

## Files

| Path | Purpose |
|---|---|
| `modinfo.json` | mod-loader manifest |
| `data/config/export/main/asset/assets.xml` | the 14 ModOps above |
| `data/config/gui/texts_*.xml` | 13 language patches |
| `data/config/portraitcam/creategameasai.portraitcam` | portrait camera (copy of Bente's) |
| `data/graphics/portraits/narrative/asai_nightmare/*.cfg/.ifo/.bfg` | portrait model |
| `data/graphics/buildings/3rd_party/asai_questobject/*.cfg/.ifo/.bfg` | lighthouse model |
| `data/ui/2kimages/main/profiles/asai_nightmare_01*` | portrait icon (4 DDS pages + PNG) |
| `data/ui/2kimages/main/profiles/playerlogos/{large,small}/player_logo_asai_*.dds` | logo |
| `README.md` | build notes |
| `validate.py`, `tools/`, `art/` | developer scripts (validation, generators, loader tests, icon sources); ignored by the game |

## Known limits and open points

* The game logs nothing when the mod's data is used; check `Documents\Anno 1800\log\mod-loader.log` for
  `Loading complete`.
* Ada's diplomacy screen values, fleet composition, second-island expansion and her quest have not all been
  watched in a full game (§5.2).
* Voice lines are Margaret's (placeholder).
* Texts are English in all 13 languages.
* Multiplayer is not supported.

## History of removed experiments (see §10 of the notes)

Lua scripts run by triggers (`ActionExecuteScript`) were used to set AI building skins through
`ts.AiConstruction.Cheats.SetSkinGuid`. They were removed: that call repaints **every** building of a type at
once, so per-house looks were impossible with it, and re-rolling made houses flicker. Part 2 replaced them.
