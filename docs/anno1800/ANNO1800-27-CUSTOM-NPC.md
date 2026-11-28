# Adding a completely new AI opponent (2nd party NPC) to Anno 1800

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-15 (review fixes applied 2026-11-15, see §9)
Supersedes: -        Superseded by: -
Scope: the 2nd-party participant data model (`Profile`, `Portrait`, `PlayerLogo`,
`QuestPool`, `DifficultySetup`, `DifficultySettings`), the executable's 169-entry
participant table and profile registry, the proof-of-concept mod `mods/ASAI_CustomNPC_Test`,
and what is still unverified without a running game.

**Question.** Can Anno 1800 get a *new, independent* AI opponent — not a stat tweak of
Bente Jorgensen or Lady Margaret Hunt — and if so, how?

**Answer.** Yes, with one hard limit. Every participant in the game is identified by a
16-bit index into a fixed, 169-entry table in `Anno1800.exe`; a participant id string
that is not in that table is silently read as `[NONE]`. The table reserves **20 free
slots, `Mod1` … `Mod20` (engine indices 149–168)**, which is the intended room for modded
participants. Everything else about an opponent — name, portrait, 3D portrait config,
company logo, colour, quest pool, diplomacy, construction AI, military AI — is an
**asset** (a `Profile` block on a profile asset) and can be new. So a new AI opponent is a
new profile asset bound to one free participant slot.

The proof of concept is `mods/ASAI_CustomNPC_Test` (participant `Mod1`): **Ada
Sterling**, a masked **Nightmare-tier** rival with her own archetype asset
(`Profile_Template_2ndParty_Nightmare`, GUID 2001000004) derived from the Hard template
and tuned past **every** shipped profile on every difficulty knob. The build is validated
**150/150** against the shipped data (including a per-knob "harder than all 11 rivals"
gate), applies to the real `assets.xml` under a reproduction of the loader's Anno 1800
rules with 0 warnings, and was run in the game on 2026-11-15: the official loader loaded
it, the rival-selection screen showed Ada Sterling with her icon, name, biography and a
new 3D portrait, a session started with her as an AI that owns and builds on an island,
and the loaded autosave picked up the recoloured Pyrophorian mask portrait.

Status labels used below: **VERIFIED** (data + a second method, or an instruction),
**EXPERIMENTAL** (offline result from the loader reproduction / linter),
**HYPOTHESIS** (not testable in this install).

---

## 1. What an AI opponent is made of

An AI opponent in Anno 1800 is a *2nd party* — a participant with `ProfileType =
SecondParty`, which the dataset describes as "Played by the AI, but comparable to a
Human (can build, attack, settle, etc.)" (`datasets.xml`, dataset `ProfileType`, id 350).
It is not the same thing as a 3rd-party NPC (Queen, Blake, pirates, traders), which uses
`Profile_3rdParty*` templates and does not settle or expand. Bente, Margaret and the
other nine rivals are 2nd parties.

### 1.1 The asset chain

Three levels, all in `data/config/export/main/asset/assets.xml`:

| level | GUID | asset name | `Template` | `BaseAssetGUID` |
|---|---|---|---|---|
| template master | 167 | `Profile_MASTER_Template_2ndParty` | `Profile_2ndParty` | — |
| difficulty archetype | 168 | `Profile_Template_2ndParty_Easy` | — | 167 |
| difficulty archetype | 169 | `Profile_Template_2ndParty_Medium` | — | 167 |
| difficulty archetype | 170 | `Profile_Template_2ndParty_Hard` | — | 167 |
| concrete rival | 47 | `Second_ai_01 (Bente Jorgensen)` | — | 168 |
| concrete rival | 85 | `Second_enemy_02 (Lady Margaret Hunt)` | — | 170 |
| **mod archetype** | **2001000004** | **`Profile_Template_2ndParty_Nightmare`** | — | **170** |
| **mod rival** | **2001000001** | **`ASAI_CustomNPC_Test (Ada Sterling)`** | — | **2001000004** |

`Profile_2ndParty` is declared in `templates.xml` (line 21258) and carries the *shape*:
`Standard`, `Text`, `Profile`, `Diplomacy`, `ConstructionAI`, `MilitaryAI`,
`ParticipantMessages`, `Interaction`, `BuyShares`, `Locked`, … The archetypes 168/169/170
fill that shape with three difficulty tunings; the concrete rival overrides a few dozen
values and the identity block. A concrete rival carries **no `Template` element** — it
inherits through `BaseAssetGUID`.

### 1.2 The `Profile` block — the NPC's identity

`properties.xml` (group `MetaProfile`, `DefaultValues/Profile`) declares the fields a
`Profile` may carry: `Portrait`, `CompanyIcon`, `ProfileType`, `InfoCornerInfoTip`,
`InfoCornerDescription`, `ParticipantID`, `QuestStarterObject`, `QuestPoolList`,
`DefaultColor`, `HostileTakeoverEnabled`, `BackgroundText`, `TakeoverBehaviour`,
`ShipDropRewardPool`, `CreateModeMeta`, `CreateModeSession`,
`AttackableThroughPirateFlagItem`, `ChooseNPC`, `FeedbackBalancingOverwrite`, `IsChildOf`.

The shipped rivals set 13 of them. Bente's block, complete:

```xml
<Profile>
  <ProfilePicture>data/ui/2kimages/main/profiles/ai_01.png</ProfilePicture>
  <Portrait>100530</Portrait>                     <!-- Portrait asset GUID -->
  <CompanyIcon>500986</CompanyIcon>               <!-- PlayerLogo asset GUID -->
  <InfoCornerInfoTip>25000162</InfoCornerInfoTip> <!-- InfoTip asset GUID -->
  <InfoCornerDescription>3098</InfoCornerDescription>
  <ParticipantID>Second_ai_01_Jorgensen</ParticipantID>
  <NotificationBackground>data/ui/2kimages/main/assets/character_bg/bgr_character_01.png</NotificationBackground>
  <QuestStarterObject>100549</QuestStarterObject> <!-- QuestLighthouse asset -->
  <QuestPoolList><Item><QuestPool>150082</QuestPool></Item><Item><QuestPool>151097</QuestPool></Item></QuestPoolList>
  <DefaultColor>Color5</DefaultColor>
  <BackgroundText>14364</BackgroundText>
  <ShipDropRewardPool>193195</ShipDropRewardPool>
  <ChooseNPC><Item><AudioText>251009</AudioText></Item>…</ChooseNPC>
</Profile>
```

`ProfilePicture` and `NotificationBackground` are not listed in `properties.xml`'s
`MetaProfile` group, but both are read by the profile reader (`FUN_14233ca90`: property
names `ProfilePicture` at `0x1452f64c8`, `NotificationBackground` at `0x1452f6510`), so
`properties.xml` is not a complete schema — the reader is. The validator therefore
accepts a field only if a shipped asset of the same family uses it, which covers both.

### 1.3 What is inherited, and what is overridden

Counting leaf fields (paths with text) over the shipped profile assets:

| section | Bente (47) | Margaret (85) |
|---|---:|---:|
| `Profile` | 13 | 13 |
| `Diplomacy` | 89 | 77 |
| `ConstructionAI` | 73 | 73 |
| `MilitaryAI` | 82 | 91 |
| `ParticipantMessages` | 74 | 104 |
| `Interaction` | 18 | 12 |
| `BuyShares` | 9 | 4 |

Of 367 Bente fields and 383 Margaret fields, 309 are the same path; 58 exist only on
Bente, 74 only on Margaret. The archetype supplies the rest: the Medium template (169)
has 400 `ConstructionAI` elements, the Hard one (170) 440. So a new rival written as
`BaseAssetGUID 169` + identity + a handful of overrides is a complete AI.

### 1.4 Bente vs Margaret — the differences that make them opponents

The two are the same *kind* of object; the difference is almost entirely numbers, and
the numbers come from the archetype they sit on.

| | Bente Jorgensen | Lady Margaret Hunt |
|---|---|---|
| profile GUID | 47 | 85 |
| asset name | `Second_ai_01 (Bente Jorgensen)` | `Second_enemy_02 (Lady Margaret Hunt)` |
| `BaseAssetGUID` | 168 (`…_Easy`) | 170 (`…_Hard`) |
| `ParticipantID` | `Second_ai_01_Jorgensen` (engine index 25) | `Second_ai_10_Hunt` (engine index 34) |
| portrait asset | 100530 `ai_01` | 100587 `enemy_02` |
| portrait icon | `…/profiles/ai_01.png` | `…/profiles/enemy_02.png` |
| portrait model | `…/portraits/narrative/ai_01/ai_01.cfg` | `…/portraits/narrative/enemy_02/enemy_02.cfg` |
| company icon | 500986 `PlayerLogo28` | 500977 `PlayerLogo19` |
| colour | `Color5` | `Color8` |
| quest starter | 100549 `HB QuestObject (Jorgensen)` | 100706 `HB QuestObject (Hunt)` |
| quest pools | 150082, 151097 | 150258, 151114 |
| ship drop pool | 193195 `Bente Drop Pool` | 193204 |
| biography text | 14364 | 14373 |

Behaviour differences (all data, selected from the diff):

| field | Bente | Margaret | what it does |
|---|---|---|---|
| `ConstructionAI/IslandSettlement/Settle2ndIslandDelay` | 2,400,000 | 1,200,000 | Margaret settles a second island twice as fast |
| `ConstructionAI/DefenseStructuresGround/Moderate/SecurityFactor/EndGame/Factor` | 2.25 | 4 | Margaret fortifies much harder late |
| `ConstructionAI/LookAndFeel/CityBlocks/RegularLayout` | — | 1 | Margaret uses a regular grid |
| `Diplomacy/DiplomacyAI/ReputationTrigger/MinTriggerReputation` | 20 | 10 | Margaret reacts at lower reputation |
| `Diplomacy/DiplomacyAI/MaxMoneyRequest` | 20 | 40 | Margaret demands more money |
| `Diplomacy/ActionDebuffs/DebuffSettings/ThreatWar/DiceDebuff` | 50 | 200 | Margaret's threats weigh more |
| `Diplomacy/DiplomacyActionBalancing/RequestAlliance/AgreementThreshold` | — (75 partial) | 120 | Margaret is far harder to ally |
| `MilitaryAI/Attack/AttackInterval` | — | 600,000 | Margaret attacks on a 10-minute cadence |
| `MilitaryAI/StrengthLevels/Levels/Inferior/MaxDefendRatio` | — | 80 | she defends weaker allies |
| `BuyShares/MaxAmountOfOtherShares` | 0 | 13 | Margaret buys into other players' islands |
| `BuyShares/TakeoverIslandProbability` | 0 | — | Bente never takes over by shares |

The dependency set is the same for both: one portrait asset, one `PlayerLogo`, one
`QuestLighthouse`, one or two `QuestPool`s, one `RewardPool`, one info tip, text ids,
and the archetype that supplies diplomacy/AI/messages. Nothing is hardcoded per rival
in the data.

### 1.5 The Nightmare tier — a new archetype past every shipped profile

The shipped tuning tops out at the Hard template (170), but the real extremes are not on
Margaret: **Alonso Gravez** sets the shortest attack cycle (`AttackInterval` 420,000 ms)
and **Vicente Silva** the largest late fleet (58 war ships, 40 air ships, patrol size 7).
The PoC therefore adds a fourth archetype, `Profile_Template_2ndParty_Nightmare`
(GUID 2001000004). It derives from 170 — every field it does not set keeps the shipped
Hard value — and overrides 30 values across `ConstructionAI`, `MilitaryAI`, `Diplomacy`
and `BuyShares`:

| knob | Nightmare | best shipped value | holder |
|---|---:|---:|---|
| `IslandSettlement/Settle1stIslandDelay` | **1,000** | 5,000 | Alonso Gravez |
| `IslandSettlement/Settle2ndIslandDelay` | **60,000** | 1,200,000 | Alonso Gravez |
| `BuildRules/MinTimeBetweenBuilds` | **500** | 2,000 | Alonso Gravez |
| `BuildRules/RubberbandSlowDown` | **0** | 0.5 | Alonso Gravez |
| `Attack/AttackInterval` | **300,000** | 420,000 | Alonso Gravez |
| `Attack/AirAttackInterval` | **300,000** | 600,000 | Gravez, Silva, Hunt (tie) |
| `Repair/CheckRepairInterval` | **2,000** | 5,000 | Alonso Gravez |
| `StrengthLevels/UpdateInterval` | **5,000** | 15,000 | Alonso Gravez |
| `Patrol/CheckPatrolInterval` | **10,000** | 30,000 | all 11 rivals (tie) |
| `Patrol/CheckAirPatrolInterval` | **10,000** | 30,000 | all 11 rivals (tie) |
| `BuyShares/NextDecisionMinTime` | **300,000** | 1,800,000 | Willie Wibblesock |
| `BuyShares/NextDecisionMaxTime` | **600,000** | 2,700,000 | Willie Wibblesock |
| `InitialRelation/DefaultReputation` | **10** | 40 | Carl von Malching |
| `DefenseStructuresGround/Moderate/SecurityFactor/EndGame` | **6** | 4 | Alonso Gravez |
| `…/Moderate/HighProtectIslandSecurityFactor` | **4** | 2.5 | Alonso Gravez |
| `WarFleet/…/War/EndGame/MaxShipCount` | **60** | 58 | Vicente Silva |
| `AirWarFleet/…/War/EndGame/MaxShipCount` | **48** | 40 | Vicente Silva |
| `Patrol/MaxSize` | **10** | 7 | Vicente Silva |
| `DiplomacyAI/MaxMoneyRequest` | **100** | 40 | Beryl O'Mara |
| `RequestAlliance/AgreementThreshold` | **200** | 130 | Vicente Silva |

`validate.py` recomputes the effective values through each rival's `BaseAssetGUID` chain
and asserts, per knob, that Nightmare is strictly beyond every profile that sets it
(150/150 checks). It also asserts that no shipped profile has the same 30-knob tuple and
that Nightmare differs from Margaret on all 30. The full block also sets
`SecondPartyDifficulty Hard`, `RespectReservations 0`, `ExpandForever 1`,
`MilitaryStrengthRatio 95`, `AdditionalUnitsRatio 2`, `OverkillAttackThreshold 40`,
`WarFleet`/`AirWarFleet` counts x1.5, `TakeoverIslandProbability 80`,
`MilitaryTakeoverProbability 60` and a regular city layout.

Beyond the values, the archetype also changes the **doctrine**, not just the numbers. The
gate checks each of these against all 11 shipped profiles and finds no match:

* **fleet composition** — `WarFleet/ShipList` is Liner 6 / Battle Cruiser 4 / Monitor 2:
  capital ships only, no gunboat and no frigate (Bente is gunboat-heavy, Mercier uses all
  five classes);
* **target priority** — a five-entry `AttackTargetPrio`: `Kontor` (larger harbour) →
  `MilitaryTakeoverTarget` (low morale) → `MilitaryTakeoverTarget` (smaller harbour) →
  `TradeShip` (nearer) → `WarShip` (weaker); Margaret's list starts at
  `OngoingWarTarget`;
* **construction doctrine** — construction budget weight 100, shares 25, cultural modules
  0, regular grid, double-row blocks only, harbour defence weight 100;
* **diplomacy doctrine** — 5–60 s trigger delay, no money offerings, alliance threshold
  200, trade rights 120, reputation 10.

The data blocks and the native code that consumes them are mapped in
[`AI-PIPELINE-AND-LIMITS.md`](ANNO1800-28-AI-PIPELINE-AND-LIMITS.md).

### 1.6 Starting relations — how vanilla rivals define friends and enemies

A 2nd party's starting diplomacy is `Diplomacy/InitialRelation`:

* `DefaultReputation` / `DefaultMemory` — the value toward every participant not listed;
* `Exceptions` — a list **indexed against the master profile GUID 167**, whose list is fixed:
  `0` Bente, `1` Qing, `2` Wibblesock, `3` Smith, `4` O'Mara, `5` Gasparov, `6` Malching,
  `7` Gravez, `8` Silva, `9` Hunt, `10` Harlow (pirate), `11` LaFortune (pirate), `12` Mercier.
  Each item overrides `Reputation`, `Memory` and (optionally) `Treaties` — the shipped
  `DiplomacyState` values `Peace`, `TradeRights`, `Alliance`, `War`, `CeaseFire`, `NonAttack`.
  The master (167) keys each item by `<Participant>` and sets 50/50/Peace for all 13. The 11 rivals
  address a slot with `<VectorElement><InheritedIndex>N</InheritedIndex><InheritanceMapV2>…</InheritanceMapV2></VectorElement>`,
  where every map entry's `Index` equals `N`: slots 0–11 list `2ndParty` + `Profile_2ndParty`, slot 12
  (Mercier, added later) lists `Profile_2ndParty` only. The mod copies this exact form (the first
  build omitted the map).

Ada's web (in the Nightmare archetype, `DefaultReputation 10`, `DefaultMemory 20`):

| slot | participant | rep | memory | treaties | meaning |
|---:|---|---:|---:|---|---|
| 0 | Bente Jorgensen | 70 | 70 | Peace;TradeRights | her only friend |
| 1 | Princess Qing | 45 | 40 | Peace | cordial |
| 2 | Willie Wibblesock | 35 | 30 | Peace | neutral |
| 4 | Beryl O'Mara | 30 | 25 | Peace;TradeRights | trading partner |
| 3 | George Smith | 25 | 20 | Peace | neutral |
| 5 | Artur Gasparov | 20 | 15 | Peace | neutral |
| 12 | Hugo Mercier | 20 | 15 | Peace | neutral |
| 8 | Vicente Silva | 15 | 10 | Peace | cold |
| 6 | Carl von Malching | 5 | 0 | Peace | hostile |
| 7 | Alonso Gravez | 0 | 0 | Peace | **enemy** |
| 9 | Lady Margaret Hunt | 0 | 0 | Peace | **biggest enemy** |
| 10 | Anne Harlow (pirate) | 60 | 50 | Peace;TradeRights | she does business with pirates |
| 11 | Jean LaFortune (pirate) | 60 | 50 | Peace;TradeRights | she does business with pirates |

`validate.py` checks all 13 slots resolve, every treaty is a shipped `DiplomacyState`, Bente
is the friend at 70, Hunt and Gravez are at 0, and both pirate slots carry trade rights.

**Reverse direction.** This table is how *Ada* sees the others. How the vanilla rivals see
*her* is their own `InitialRelation` data, and none of them lists `Mod1` (the mod slots did
not exist when they were authored), so they start at their `DefaultReputation` (typically 50)
and `Peace` toward her. She begins colder toward them than they are toward her. Changing
that direction would mean patching each vanilla profile — not done here.

The doctrine also sets `RequestAlliance/AgreementThreshold 200` (above the scale), so her
"friends" are trade partners, not allies: Bente is the only one she will trade with and not
attack early, the pirates are paid in trade rights, and Hunt/Gravez are the ones she is
programmed to move against first.

---

## 2. The engine side: identity, registration, AI

### 2.1 Participant identity is a 16-bit enum, not a string

`Anno1800.exe` holds a table of 169 `char*` at **`0x14506e1e0`**. `FUN_142092440` maps the
game-setup string `AIParticipantID` onto an index by walking it:

```
FUN_142092440:
  FUN_140077b40(doc, "AIParticipantID", &str)          // read the setup string
  if str == "[NONE]" -> 0xffff
  for (i = 0; i < 0xa9; i++)                            // 169 entries
      if (str == table[i]) { index = i; break; }
  *(u16*)(this + 0x10) = index
```

`FUN_142092440` loops with the same bound (`uVar14 < 0xa9` in its decompiled form,
base `&UNK_14506e1e0`); the matching instruction in the `Profile` reader is
`14233cdc7 CMP R13D,0xa9`. The 169 entries are, in
order: `Human0`–`Human7`, `Neutral`, `General_Enemy`, `Test_Doedel`, the advisors, the
3rd parties, **`Second_ai_01_Jorgensen` … `Second_ai_10_Hunt`** (indices 25–34),
residents/campaign/scenario characters, `Second_ai_11_Mercier` (64), and finally
**`Mod1` … `Mod20` (indices 149–168)**.

The same list is shipped as data, `datasets.xml` dataset `ParticipantID` (id 349), with
the description **"DO NOT CHANGE ORDER! Enumeration of all possible participants.
H0 - H7 are reserved for Human (Multi-)Players."** The dataset `Id`s are sparse
(legacy), but the *order* matches the engine table entry for entry — checked: 169 names,
169 entries, 0 differences.

**Consequence:** a name outside those 169 — e.g. `Second_ai_12_MyNPC` — is **not**
resolvable. The reader's loop finds no match and the field keeps its previous value
(`0xffff`, "none", on a fresh profile). No error, no log. A new NPC therefore takes one of `Mod1`…`Mod20`.

### 2.2 The profile reader turns the XML into that index

`FUN_14233ca90` (vtable slot `0x1452f0d38`) reads the `Profile` block:

| element | code | table |
|---|---|---|
| `ProfileType` | 4-entry loop, `14233cc5f CMP R13D,0x4`, stored at `+0x20` | `0x1452c4fd8` |
| `ParticipantID` | 169-entry loop, `14233cdc7 CMP R13D,0xa9`, stored at `+0x2c` | `0x14506e1e0` |
| `DefaultColor` | 16-entry loop, stored later in the block | `0x14506e7d0` |

`[NONE]` (length 6, compare) maps to `0xffff` for both `ParticipantID` and the other
enum fields. The value is stored as `u16` on the profile object, so the whole engine
sees an NPC as a number.

### 2.3 Profiles are registered by participant index and looked up by binary search

`CSessionParticipantManager::CreateParticipant` (`0x1402655c0`) takes a `short`
participant id, not a string:

```
140265842  MOV RCX,[0x1462da320]     ; the profile registry (singleton)
140265849  CALL 0x142042ab0          ; profile = Find(registry, participantId)
```

`FUN_142042ab0(registry, short id)` binary-searches a sorted array of `0x20`-byte records
between `registry+0xf60` and `registry+0xf68`, keyed by the `u16` at record offset 0,
and returns `0` when the id is absent. `CParticipantManager::CreateParticipant_IfNecessary`
(`0x1409b9840`) uses the same call at `0x1409b9ae8`.

So a profile asset whose `ParticipantID` is `Mod1` enters the registry under key 149, and
`CreateParticipant(149)` finds it. The only per-participant branch seen in
`CreateParticipant` is `param_2 != 0x40 || FUN_14031f8c0()` — a special case for
participant 64 (`Second_ai_11_Mercier`, a DLC rival); it cannot fire for `Mod1`. Apart
from that, the enum parse in §2.2 is the only gate.

### 2.4 The AI itself is driven by the profile's property blocks

The game exposes `rdgs::CPropertyConstructionAI` (`0x145077878`) and
`rdgs::CPropertyMilitaryAI` (its methods, e.g. `OnGameTick` at `0x145144508`) as first-class participant properties, with
methods such as `GrantSettlePermission`, `StartAttack`, `TryFindFittingTarget`,
`UpdateFleet`, `StartDefend`, `StartEscort`, and a `ConstructionAI2` sub-object used by
the construction threads. The values they read are the `ConstructionAI` / `MilitaryAI`
blocks of the profile asset — which is why Bente and Margaret differ by numbers, not by
code, and why a new profile with its own numbers is a new personality.

### 2.5 Where the setup lists live

* `DifficultySettings` asset **2002450** (`Template DifficultyBalancing`) carries
  `/Values/DifficultySettings/AvailableSecondParties`: one `Item` per selectable rival,
  `Profile` (profile asset GUID) + `Points` (10 / 15 / 20). This is the data behind the
  opponent-selection screen. `PointsNeeded` (Normal 130, Hard 260, Classic 999) is the
  budget.
* `DifficultySetup` assets carry `/Values/DifficultySetup/SecondParties`: one `Item` per
  spawned rival, `Participant` (participant id string → enum). The shipped rosters are
  Easy 141148 (Wibblesock/O'Mara/Qing), Normal 141149 (Jorgensen/Smith/von Malching),
  Hard 141150 (Gasparov/Hunt/Gravez), Anarchist 142654 (von Malching/Mercier/Jorgensen).
  These rosters are the observable source of "Normal spawns Bente, Smith and Malching",
  which is exactly what the game does — a data/behaviour cross-check.

So the two requirements "appears in the selection screen" and "spawns in a new game"
have two different, both data-driven, answers: add the profile GUID to
`AvailableSecondParties`, add `Mod1` to a `SecondParties` roster.

### 2.6 Portraits and icons are assets too

A `Portrait` asset (template `Portrait`) holds the 2D icon path, a `PortraitName`
(the profile GUID), a `PortraitCameraAmbientConfig` pointing at `.portraitcam` files,
`IsFemale` (Margaret's 100587 sets 1; the mod's portrait now sets 1 too), and `Object/Variations/Item/Filename` → a `.cfg` model config. The shipped
`ai_01.cfg` (8,270 B) is one `MODEL` (mesh `…/ai_01/rdm/ai_01.rdm`), one `MATERIAL`
(diffuse/normal/metallic textures) and **nine `ANIMATION` entries**
(`ai_01_neutral_idle`, `…_neutral_talk`, `…_friendly_*`, `…_angry_*`). The portrait
camera files are binary (132 B for Bente's).

UI textures are mip pages: the asset names `…/ai_01.png`, the archive holds
`ai_01_0.dds` (256×256, 9 mips), `_1` (128, 8), `_2` (64, 7), `_3` (32, 6), all
BC7_UNORM (DXGI 98). The pages are separate textures with their own full mip chains —
the same sizes as the mod's generated pages (87,556 / 22,020 / 5,636 / 1,540 bytes).

Text is keyed by text GUID; for an asset's own name the text GUID **is the asset GUID**.
Measured over the whole file: 57,469 assets carry an inline English name, all 57,469
resolve by their asset GUID in `texts_english.xml`, and 43,934 of them are byte-identical
— the other 13,535 differ because the asset's inline `LocaText` is a stale export
(`Anarchy Defector` vs `Anarchist Defector`, `Old Town Description` vs the final line).
So the texts file, not the asset's `LocaText`, is what the game shows. The asset's
`<Text><LineID>` is not the runtime key either (Bente's LineID 3763 resolves to an
unrelated line). A new NPC needs its name under its own asset GUID in every language file
the player may use — the game does not fall back between languages.

---

## 3. Requirement by requirement

| requirement | possible? | how (verified) |
|---|---|---|
| unique identity and GUID | **yes, within one of 20 slots** | new profile asset in 2,001,000,000–2,001,009,999; `ParticipantID = Mod1…Mod20`; engine table confirmed at index 149–168 |
| custom appearance and portrait | **yes** | new `Portrait` asset + own BC7 icon pages + own `.cfg` (shipped Pyrophorian rig, crimson/bone tint) + shipped `.portraitcam`; the mask renders live (`evidence/custom-npc-nightmare-face.jpg`) |
| independent AI strategy/personality | **yes** | a new archetype asset (2001000004) with 30 overrides across `ConstructionAI` / `MilitaryAI` / `Diplomacy` / `BuyShares`, strictly beyond every shipped rival on 20 checked knobs; read by `CPropertyConstructionAI` / `CPropertyMilitaryAI`; the live NPC built her island |
| diplomacy, trade, warfare, alliances | **yes (data); interaction not yet exercised** | the `Diplomacy` block (`RequestAlliance` 200, `RequestTraderights` 120, `DefaultReputation` 10, `MaxMoneyRequest` 100, `ThreatWar` debuff 300) |
| settlement expansion | **yes** | `ConstructionAI/IslandSettlement`: first island in 1 s, second in 60 s, `RespectReservations 0`; live first-island construction observed |
| custom quests and events | **yes, data-driven; needs quest assets** | `QuestPoolList` → own `QuestPool` asset; the game ships 550 `Quest`, 909 `TriggerQuest`, 316 `QuestPool` assets; quests are ordinary assets, so a mod can add them |
| appears in the opponent selection | **yes — verified live** | `DifficultySettings/AvailableSecondParties` (profile GUID + Points); the card showed live with icon, name and biography |
| spawns in a new game | **yes — verified live** | `DifficultySetup/SecondParties` roster entry (`Mod1`); the session started with `Janburg / Ada Sterling` and she built there |
| a brand-new participant id string | **no** | the 169-entry enum is the only accepted set; unknown strings become `[NONE]` silently |

**Practical limit.** Any single mod NPC must share one of 20 slots, so 20 new AI
opponents is the ceiling without patching the executable. The `u16` index is what the
setup object carries, which is why the data marks the order as frozen.

---

## 4. Prior art and the rest of the game files

**In this repository.** `mods/` holds Anno 117 mods only (cheat keybinds, character
notifications); there is no 1800 mod and no prior NPC work. `docs/anno1800/` documents
participants only as island/session data (`SessionParticipantManager`, `ParticipantID` on
props), never as a roster to extend. The notification work in `mods/serp-cheat-characternotif`
uses the same `Participant`/`Portrait` assets for 117, which is the closest existing code.

**Scripts shipped by the game.** 32 `.lua` files under `data/dlc*/scenario*/sessions/maps/`
— all scenario intro/outro camera sequences plus small `ts.*` start scripts (e.g.
`scenario_03_start.lua`: `ts.GetAreaManagerByIslandGUID(103784).AreaPopulation.SetFillAllResidencesOnIsland()`).
No Lua file creates a participant or a profile. The 4,341 `.py` files are the Python
bridge/benchmark scripts, likewise no participant creation. So the NPC roster is not
script-driven.

**Community.** A web search (not evidence for addresses) finds:

* *AI Shipyard* (Spice it Up) spawns an extra AI **ship** of an existing opponent in a
  running game; the reports note the diplomacy screen only handles a limited number of AIs
  ([Steam discussion](https://steamcommunity.com/app/916440/discussions/0/3824159062928210385)).
* *Formidable Rivals* retunes the 11 shipped opponents' pacing and aggression
  ([mod.io](https://mod.io/g/anno-1800/m/formidable-rivals)) — data-only, no new identity.
* the community modding guide states "most of the AI logic is hardcoded outside of xml"
  and documents the data switches that do exist (`SecondPartyRelevant` on buildings,
  `IsConsideredByAI` on needs)
  ([modding-guide](https://github.com/anno-mods/modding-guide/blob/main/guides/AI%20using%20new%20buildings.md)).

No public mod was found that adds a *new participant* (a 12th opponent with its own
profile). The 20 `Mod1…Mod20` slots make it possible; the work here is the first
data-level implementation of that path that this repository holds.

---

## 5. The proof of concept: `mods/ASAI_CustomNPC_Test`

One new rival, **Ada Sterling**, participant `Mod1`: a masked Nightmare-tier AI on the
new archetype 2001000004, with her own profile GUID 2001000001, portrait GUID
2001000000 (Pyrophorian campaign rig, crimson/bone), company logo 2001000002, colour
`Color14`, a 30-point selection cost and a recoloured mask icon. The patch has nine ModOps (seven new assets — portrait, logo, quest pool, archetype, profile, quest lighthouse, quest — and the two list entries) and 13 language files with seven text ids each.

The **quest starter object** (the lighthouse) is part of the quest setup, not the AI: the
player clicks it on her island to receive quests, and the shipped field
`Profile/QuestStarterObject` otherwise points at the shared `HB QuestObject (Jorgensen)`
asset 100549 — which is why the first build showed "Jorgensen's Lighthouse" on her
island. She now has her own `QuestLighthouse` 2001000007 ("Sterling's Lighthouse",
crimson-tinted) and her own `QuestPool` 2001000003 (empty: no quests authored yet). The
pool is what makes the quest-starter landmark part of her setup; without a pool the
profile has no quest landmark. Remove the pool and the `QuestStarterObject` if a pure AI
without a quest landmark is wanted.

A quest building is a **three-file** object: the `.cfg` model config, an `.ifo` with its
bounds and feedback area, and a `.bfg` with its build geometry. The first builds shipped
only the `.cfg`; the asset never loaded, so the map never placed a lighthouse. With the
two siblings copied beside the cfg (`asai_questobject.ifo`, `asai_questobject.bfg`) the
object loads and a new game places "Sterling's Lighthouse" on her island — confirmed live
(`evidence/custom-npc-lighthouse.jpg`).

**Her quest.** The pool is no longer empty. Asset **2001000008** (`A7_QuestDeliveryObject`,
`ASAI_Ada_Quest_TimberToll`) is a delivery quest cloned from the shipped Mercier quest
110745 and retargeted at her: giver `2001000001`, story text 2001000012, title
"**The Nightmare's Toll**" (2001000011), a 30-unit timber delivery (`Product timber`
1010196) to her own starter object (the lighthouse, `HasStarterObject QuestGiver` — the template default, which resolves the giver's `QuestStarterObject`), money reward
`MoneyPool` 150038, +5 reputation with `Mod1` on success and −4/−3 on failure/decline. The
pool 2001000003 serves it at top level with a 30-minute cooldown and offers it from the
early game (`NeededProgressLevel EarlyGame…EndGame`, `DelayTimer` 3 min). The shipped text
ids, Mercier's reward pool, his subtitle group and his spawned starter object were all
removed; the hint bubble points at the lighthouse and her portrait.

### 5.1 What was tested, and how

| test | method | result |
|---|---|---|
| patch applies to the real asset database | `annotoolbox.modloader` (a reproduction of the loader's Anno 1800 rules) on the shipped 289,292,488-byte `assets.xml` | **8 ops, 0 events, 0 warnings** (run before the quest ModOp was added; the patch now has **9** ops and has **not** been re-run); the profile on 2001000004 on 170, `AvailableSecondParties` 11→12 entries, Normal roster gains `Mod1` |
| text patch applies | same loader on the shipped 8,527,337-byte `texts_english.xml` | **0 warnings**, all ids present with the right strings (the file now holds **seven** ids; not re-run since) |
| every field is real | `validate.py`: every element path of the new assets must occur in shipped assets of the same family ∪ the template's declared properties | **PASS** (no invented field) |
| enums | `validate.py`: `ParticipantID`, `ProfileType`, `ParticipantColors` from `datasets.xml` | **PASS** (`Mod1`, `SecondParty`, `Color14`) |
| references | `validate.py`: `BaseAssetGUID`, `Portrait`, `CompanyIcon`, `QuestStarterObject`, `ShipDropRewardPool`, `InfoCornerInfoTip` | **PASS** (all resolve: 2001000004, 2001000000, 2001000002, 2001000007, 193204, 25000162) |
| **her own quest lighthouse** | `validate.py`: a new `QuestLighthouse` asset 2001000007, four tinted materials, own name text, and the `.ifo` + `.bfg` siblings a quest building needs | **PASS and live** — the new game places it; the tooltip reads "Sterling's Lighthouse — Property of Ada Sterling" (`evidence/custom-npc-lighthouse.jpg`). The first builds shipped only the `.cfg`, so the building never loaded and was never placed |
| **quest setup, not AI** | `validate.py`: `QuestStarterObject` 2001000007 and `QuestPoolList` → `QuestPool` 2001000003, both new | **PASS** — the landmark is part of her profile; it does not change AI decisions |
| **starting relations** | `validate.py`: all 13 master slots, shipped treaty states, Bente 70, Hunt/Gravez 0, pirates 60 + trade rights | **PASS in data** — the diplomacy screen has not yet been read live (§5.2) |
| **her own quest** | `validate.py`: quest 2001000008 is a shipped `A7_QuestDeliveryObject` with Ada as giver, a 30-timber delivery, shipped reward/reputation refs and all three text ids; the pool offers it | **PASS in data** — not yet played live (§5.2) |
| engine knows the id | `validate.py` reads the 169 `char*` at `0x14506e1e0` out of `Anno1800.exe` | **PASS** — `Mod1` is entry 149, `Second_ai_01_Jorgensen` is entry 25 |
| text ids free | `validate.py`: 3 ids against the shipped English text file | **PASS** |
| **harder than every rival** | `validate.py` merges each rival's `BaseAssetGUID` chain and compares 20 knobs, direction-aware | **PASS, 20/20** — every value is strictly beyond the best shipped holder (Gravez's 7-minute attack cycle, Silva's 58/40-ship fleets, etc.) |
| **unique** | `validate.py` compares the 30-knob tuple of Nightmare against all 11 rivals | **PASS** — no rival matches it, and it differs from Margaret on 30/30 knobs |
| **different doctrine** | `validate.py` compares the fleet list, target list, construction budget and the combined doctrine against all 11 rivals | **PASS** — no rival shares the fleet, target list or budget, and the combination is unique |
| icon pages | `validate.py`: BC7 (DXGI 98), widths 256/128/64/32, 512/256/128/64, 128/64/32/16, full mip chains | **PASS**, byte sizes equal to the shipped `ai_01_*` / `campaign_portrait_pyrophorianleader_*` pages |
| loader lint | `annotoolbox.mod.modlint` (written for the community 117 loader) | **0 findings on 14 files / 60 ModOps** (an earlier build; the current files hold 9 + 13×7 = **100** ModOps, not re-linted); it reports two expected 1800 deltas in `modinfo.json`: `Anno` is 7 (the spec's 1800 value) where the linter demands 8, and the 117-only `Difficulty` key is absent |
| **live: the loader loads it** | the game's own loader, `Documents\Anno 1800\log\mod-loader.log`, 2026-11-15 18:12 | `Load [Gameplay] ASAI Custom NPC Test (1.0.0, asai-custom-npc-test)`, `Loading complete`, no warning or error |
| **live: the new portrait applies** | the autosave from the earlier run loaded with the Nightmare build | the island banner for `Pikerweg / Ada Sterling` renders the recoloured Pyrophorian mask (silver mask, crimson robe); `evidence/custom-npc-nightmare-face.jpg` |
| live: earlier build | selection screen and session, 2026-11-15 17:55–18:05 | Ada card with the previous icon/name/bio, and a session where she owned `Janburg` and built; `evidence/custom-npc-*.jpg` |

`validate.py` result: **150/150 checks passed**. The gate reads the game's own files
(`assets.xml`, `datasets.xml`, `properties.xml`, `templates.xml`, `texts_english.xml`,
`Anno1800.exe`), extracts them through `tools/projects/RdaConsole`, and writes them to a scratch
folder — no shipped data is stored in the repository.

### 5.2 Verification status — what is proven, and what is not

**Verified live** (game process, official loader, screenshots in `evidence/`):

| item | evidence |
|---|---|
| the mod loads with no error | `mod-loader.log` `Load [Gameplay] ASAI Custom NPC Test`, `Loading complete` |
| Ada is selectable as a rival | the selection card with the mask portrait, her name and her biography (earlier build); the icon DDS is the same BC4/BC7 contract |
| she is created as a 2nd-party AI and owns/builds on an island | two sandbox sessions, island banners "Upperhill"/"Chiesstemeeer — Ada Sterling", harbour and village under construction |
| her own quest lighthouse is placed | "Sterling's Lighthouse — Property of Ada Sterling" tooltip, `evidence/custom-npc-lighthouse.jpg` |
| an earlier build's save loads with a later build | the old save opened with the Nightmare build and kept participant `Mod1`, with the new portrait |

**Verified offline** (data + executable, no game):

| item | evidence |
|---|---|
| every asset/reference/text is shipped-shaped | `validate.py` **150/150** |
| the patch applies to the real asset database | `annotoolbox.modloader` reproduction, **8 ops, 0 warnings** (earlier build; current 9 ops not re-run) |
| the mod lints | `annotoolbox.mod.modlint`, **14 files / 60 ModOps, 0 findings** (earlier build; current 100 ModOps not re-linted) |
| all 13 languages carry the seven text ids | `tools/text_test.py` |
| the AI doctrine is unique (fleet, targets, budgets, culture) | `validate.py` §9b |
| the 13-slot relation web is complete and uses shipped treaty states | `validate.py` §9c |

**Not yet observed live** (honest list):

* **the relationship values on the diplomacy screen** — the 13-slot web is data-verified,
  but the game's diplomacy panel has not been read, so the values are not yet confirmed
  in a running session. The web was added after the last live session.
* **the selection card of the current build** — the mask card was photographed with the
  earlier icon; the current icon uses the same DDS contract and is gate-checked, but the
  card was not recaptured.
* **second-island expansion, fleet composition and war** — the settlement was watched for
  about two minutes, long enough to see construction but not an expansion, a capital-ship
  fleet or an attack.
* **a save written by the current build and reloaded** — only the earlier-build save was
  loaded. A save from the current build (doctrine + relations + lighthouse) has not been
  reloaded after a change.
* **quests** — one delivery quest is authored (2001000008, "The Nightmare's Toll") and
  data-verified, but it has not been accepted or completed in a running game; the pool is
  top-level with a 30-minute cooldown.
* **multiplayer** — not run; `modinfo.json` marks it unsupported for that reason.

**Why the live checks are not closed in this session:** reaching a clean New Game required
the test save to be moved aside; the game then stopped accepting synthetic mouse input on
the Profile Selection screen (the click helper moves the cursor but the cards do not
react), so no new session could be started. The saves were restored to
`Documents\Anno 1800\accounts\...\Dratto Drianka` (`Autosave 0.a7s`, `Session Backup.a7s`)
and the game was closed. The remaining checks need a human to click the profile and start
a sandbox; then they can be read off the diplomacy screen and the military overview, and
the save can be reloaded.

Re-run once a new sandbox exists: open Diplomacy and compare the list above (Bente +70,
Hunt 0, Gravez 0, pirates +60), open the military overview to see her fleet composition,
fast-forward 10–15 minutes to see a second island or a war, save and reload.

---

## 6. Risks and open questions

1. **The 20-slot ceiling** is the real limit. A 21st NPC needs an executable patch, which
   breaks the "no original files" rule.
2. **Silent failure is the default.** An unknown `ParticipantID`, an unknown field name,
   a missing base asset or a missing text id does not raise: the value is dropped or the
   text renders as the id. `validate.py` exists to make those failures visible before the
   game runs.
3. **`AvailableSecondParties` point budget.** A new entry costs points against
   `PointsNeeded` (Normal 130). The Nightmare rival costs **30**, the highest in the
   list (Margaret 20), which still fits a Normal budget of three rivals; Classic's
   budget is 999.
4. **DLC gating.** The shipped list marks DLC rivals with `HasDifficulty` / a DLC warning
   (`SecondPartyDlcWarningText`). A mod NPC has no DLC requirement, so it should be
   always visible; not tested.
5. **Text in 13 languages.** The mod writes the English strings into all 13 language
   files; a real release should translate them.
6. **Voice.** `ChooseNPC/AudioText` points at Margaret's shipped lines (258382–258384) as
   a placeholder. A new voice set needs new audio assets; no silence-tolerated field was
   found, so the placeholder is deliberate.
7. **Portrait rig.** The PoC reuses the shipped Pyrophorian campaign model
   (`campaign_portrait_02.rdm`) and its nine `3rd_party_07` animations with two tinted
   materials. A different body/face means new `.rdm` files and a new `.cfg`; that is a 3D
   art task, not an engine limit.
8. **Hardness is data, not a new behaviour tree.** The engine runs the same AI for every
   2nd party; the Nightmare tier is 30 values pushed past the shipped extremes. The 20
   knobs the gate direction-checks are unambiguous (delays, intervals, factors, counts).
   Three values (`MilitaryStrengthRatio 95`, `BudgetThreshold 150`,
   `OverkillAttackThreshold 40`) are aggressive by intent but their exact trade-off is
   **inferred** from the shipped Hard/Margaret values, not proven by a frame.
9. **Quests.** One delivery quest is authored (2001000008) and data-verified, not played.
   Real quests are `Quest` / `TriggerQuest` assets with conditions and actions inside a
   `QuestPool`; the shipped population (5,941 quest-related assets, 316 `QuestPool`) shows
   the schema is data. This one is cloned from a shipped `A7_QuestDeliveryObject` (110745),
   so its field shape, objective template and reward contract are shipped ones. Of the 316
   pools, 315 carry `Groups`, `Quests` or `SubPools`; the only one without a list is the
   disabled placeholder `Paloma_DLC11_Reactions` (1385, `DisabledByDefault 1`), so an empty
   list was not used as a guess — ours now holds `Quests → 2001000008`.

---

## 7. Roadmap to a production NPC

1. **Pick a slot** (`Mod1`…`Mod20`) and a GUID block in 2,001,000,000–2,001,009,999.
2. **Profile asset**: `BaseAssetGUID` 168/169/170 for the difficulty archetype; identity
   `Profile` block; `ProfileType SecondParty`.
3. **Personality**: override `ConstructionAI`, `MilitaryAI`, `Diplomacy`,
   `ParticipantMessages`, `BuyShares` with values copied from a shipped rival and tuned.
   Every path must exist on a shipped profile (`validate.py` enforces it).
4. **Appearance**: new `Portrait` asset + BC7 pages + a `.cfg`; for a new body, author
   the `.rdm` (the Anno Toolbox converts `.rdm` ↔ glTF) and its animations, and a
   `.portraitcam` for each scene.
5. **Identity art**: new `PlayerLogo` asset (large 512 + small 128 pages).
6. **Quests**: a `QuestPool` per rival, then `Quest`/`TriggerQuest` assets that reference
   the participant and a `QuestStarterObject`; the profile's `QuestPoolList` lists the
   pools.
7. **Selection and spawn**: add the profile GUID to
   `DifficultySettings/AvailableSecondParties`; add the participant to the intended
   `DifficultySetup/SecondParties` rosters.
8. **Texts**: name / biography / infotip under the profile GUID and the referenced text
   ids, in all 13 languages.
9. **Gate**: run `validate.py`, the loader test and the linter; then the in-game plan of
   §5.2.

---

## 8. Evidence index

**Executable (Anno 1800, SHA-256 `c323fd6b…`, image base `0x140000000`)**

| address | fact | method |
|---|---|---|
| `0x14506e1e0` | 169 `char*` participant table, `Mod1`–`Mod20` at 149–168 | read as bytes, cross-checked with dataset 349 |
| `0x142092440` | reads `AIParticipantID`, `[NONE]` → `0xffff`, walks 169 entries, stores `u16` at `+0x10`; also reads `AILogoGuid` | decompile + `recover` refs |
| `0x14233ca90` | `Profile` reader: `ProfileType` 4-entry loop (`14233cc5f CMP R13D,0x4`), `ParticipantID` 169-entry loop (`14233cdc7 CMP R13D,0xa9`), `DefaultColor` 16-entry table `0x14506e7d0` | decompile + `verify` |
| `0x142042ab0` | profile registry lookup: binary search over `0x20`-byte records at `registry+0xf60…+0xf68`, keyed by `u16` | decompile |
| `0x1462da320` | profile registry singleton | `refs`, call at `140265842` |
| `0x1402655c0` | `CSessionParticipantManager::CreateParticipant(longlong, short id, …)`; `140265849 CALL 0x142042ab0` | decompile + `verify` |
| `0x1409b9840` | `CParticipantManager::CreateParticipant_IfNecessary`; call to the lookup at `0x1409b9ae8` | decompile + `refs` |
| `0x145077878` / `0x145144508` | `CPropertyConstructionAI` / `rdgs::CPropertyMilitaryAI::OnGameTick` (class + first method strings) | defined strings + `ENGINE-TREE` |

**Shipped data (`<game>\maindata`, read with `tools/projects/RdaConsole`)**

| path | fact |
|---|---|
| `data/config/export/main/asset/assets.xml` (289,292,488 B) | profile assets 47, 79, 80, 81, 82, 83, 11, 48, 84, 85, 220; archetypes 167/168/169/170; `DifficultySettings` 2002450; `DifficultySetup` 141148/141149/141150/142654; `Portrait` 100530/100587; `PlayerLogo` 500986; `QuestPool` 150082; `QuestLighthouse` 100549; `RewardPool` 193195; `InfoTip` 25000162 |
| `data/config/export/main/asset/datasets.xml` | `ParticipantID` (169, "DO NOT CHANGE ORDER"), `ProfileType` (4), `ParticipantColors` (16) |
| `data/config/export/main/asset/properties.xml` | `MetaProfile/Profile` field list; `GameSetup/Computer/AIParticipantID` |
| `data/config/export/main/asset/templates.xml` | `Profile_2ndParty`, `Portrait`, `PlayerLogo`, `QuestPool`, `DifficultySetup` property shapes |
| `data/config/gui/texts_english.xml` (8,527,337 B) | text GUID = asset GUID (141148 → `NORMAL`, 47 → `Bente Jorgensen`) |
| `data/graphics/portraits/narrative/ai_01/ai_01.cfg` | 1 MODEL, 1 MATERIAL, 9 ANIMATION, mesh `ai_01.rdm` |
| `data/ui/2kimages/main/profiles/ai_01_{0..3}.dds` | BC7 256/128/64/32, 9/8/7/6 mips, 87,556 / 22,020 / 5,636 / 1,540 B |
| `data/config/portraitcam/creategamebente.portraitcam` | 132 B binary portrait camera |

**Reproductions**

* `mods/ASAI_CustomNPC_Test/validate.py` — 150 checks against the files above (§5.1).
* `mods/ASAI_CustomNPC_Test/tools/loader_test.py` — the patch under the loader reproduction.
* `mods/ASAI_CustomNPC_Test/tools/text_test.py` — the text patch under the loader reproduction.
* `annotoolbox.modloader` / `annotoolbox.mod.modlint` (Anno Toolbox, MIT) — loader rules and lint.

---

## 9. Review fixes (2026-11-15)

An independent review against the shipped `assets.xml` / `templates.xml` found and fixed:

| # | was | fix | evidence |
|---|---|---|---|
| 1 | quest 2001000008: `HasStarterObject None` with delivery place `ConditionObjectStarterObject`, plus Mercier's spawn block (`ExecutionObject` 2001000007 at `PlayerKontor`) | `HasStarterObject QuestGiver`, spawn block removed | 159 shipped delivery quests deliver to the starter object; 153 use `Specific`, 1 inherits; **0** use `None`. Template `A7_QuestDeliveryObject` default is `QuestGiver` |
| 2 | relation exceptions addressed by bare `InheritedIndex` | added `InheritanceMapV2` exactly as the 11 rivals carry it (slot 12 `Profile_2ndParty` only) | 11 rivals' `InitialRelation/Exceptions`; map `Index` = `InheritedIndex` in all |
| 3 | portrait 2001000000 without `IsFemale` | `IsFemale 1` | Margaret's portrait 100587 |
| 4 | comments/table credited best `AirAttackInterval` / patrol intervals to one rival | ties named | effective values through each `BaseAssetGUID` chain |
| 5 | stale counts (8 ops, 3 ids, 60 ModOps, 64 checks) | marked as earlier-build results | file contents |

**Not yet done:** `loader_test.py`, `text_test.py`, `modlint` and `validate.py` have not been re-run on
the fixed build, and the quest and relations are still unobserved live (§5.2).

---

## 10. What a custom AI could get beyond the shipped rivals (exe scan, 2026-11-15)

Method: Ghidra 12.2 headless on `Anno1800.exe` SHA-256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`
(213,148 functions), raw byte search plus a scan for RIP-relative `LEA` instructions that load each string.
Data side: `templates.xml` / `assets.xml` read in place. The Ghidra project and extracted files were deleted after the scan.

**Property blocks per participant template (CONFIRMED, `templates.xml`).** `Profile_2ndParty` has 17 blocks
(`BuyShares ConstructionAI Diplomacy Interaction KontorOwner Locked MetaBuffHandler MetaInfluence MilitaryAI
Object ParticipantMessageObject ParticipantMessages Profile ProfileCounter Standard Text UniqueBuildingHandler`).
Other templates add `Trader` (3rd parties, pirates), `ItemCrafter` (`Profile_3rdParty_ItemCrafter`), `Pirate`,
`ThirdParty`, and for the human `ExpeditionUser`, `ItemTransferHandler`, `MetaBuildPermits`, `Highscore`.

**Template names are data, not code (INFERRED).** The string `Profile_2ndParty` (ASCII, NUL-terminated) does not
occur in the exe, while the property names do (`CPropertyTrader` @`0x145077c41`, `CPropertyPirate` @`0x145077b89`,
`CPropertyItemCrafter` @`0x145077a91`). So the block set per participant comes from `templates.xml`; whether the
engine runs `Trader`/`Pirate` correctly on a participant that also has `ConstructionAI` is **NOT FOUND** (needs a
live test with a patched template). Hint: next to `Pirate` @`0x145144dbc` the MilitaryAI debug text says
"Currently Only supported for ConstructionAIs" (@`0x145144dc8`, loaded at `0x141076e3c`).

**Data fields the engine reads on other characters but no rival sets (CONFIRMED in data, usable now):**
`Diplomacy/Memory/UpdateTable` (Blake, Sarmento), `DiplomacyAI/SpecialTrigger`, `ReactOnAlliance` (S03 La Fortune),
`DiceRollThreatMin/Max`, `ActionDebuffs/.../CeaseFire`, `GiftBalancing/counterProposal` (pirates),
`IsDiscoveredOnStart`, `DiscoverAnyoneOnInit`, `DefaultTreatiesUndiscovered` (Pyrophorian characters),
`Profile/AvoidIslandsOnEnterSession` (pirates), `HideOnStrategicMap`, `MoodImage`.

**Scripting hook (CONFIRMED).** Quest/trigger action `ActionExecuteScript` with `ScriptFileName` runs a Lua file;
shipped use: one trigger running `data/dlc11/scenario03/sessions/maps/scenario_03_colony_01/scenario_03_start.lua`.
The exe holds 290 distinct `TextSources.TextSourceRoots.*` call strings (the `ts.` API); those relevant to an AI:

| call | what it suggests |
|---|---|
| `AiConstruction.Cheats.SetSkinGuid(buildingGuid, skinGuid)`, `AiConstruction.Cheats.ResetSkins()` | the AI construction module has a per-building **skin** choice |
| `AreaManager.Railway.SetRandomSkin({})` | engine-side random skin for railways |
| `Participants.SetChangeParticipantReputationTo(a, b, ±5)` | scripted reputation changes |
| `Discovery.ShowParticipant(i)` / `HideParticipant(i)` | scripted reveal/hide |
| `Participants.GetParticipant(i).ConstructionAI2.MetaShipHandler.*`, `.CheatEnterSession(s)` | scripted session entry and ship requests |
| `Objects.GetObject(id).Trader.ForceBuild()`, `.Pirate.DebugIncreaseAreaOfActivityRange(n)` | trader/pirate controls |
| `Contracts.SetTraderGUID(…)`, `ScenarioItemTrade.SpawnItemTraderAtSelection()` | trader setup |

These strings come from the exe's debug/cheat menus. Whether `Cheats.*` calls run in the retail build when called
from a mod's Lua is **NOT FOUND**; each needs an in-game test.

### 10.1 In-game test built (not yet run)

`mods/ASAI_CustomNPC_Test` ModOp 10 adds `TriggerQuest` **2001000020** (`ASAI_ScriptTest_Trigger`):
`TriggerSetup/AutoRegisterTrigger 1`, condition `ConditionTimer` 300,000 ms, action `ActionExecuteScript` →
`data/asai/asai_ai_test.lua`. The script calls `ts.AiConstruction.Cheats.SetDebugParticipant(149)`,
`ts.AiConstruction.Cheats.SetSkinGuid(1010343, 694)` (farmer house → base-game skin `Skin Residence T01_S01`,
no `DLCDependency`) and `ts.Participants.SetChangeParticipantReputationTo(149, 0, 5)`.
Expected if the calls work in retail: farmer houses Ada builds **after** minute 5 use skin 694; the Ada↔player
reputation moves by 5. If nothing changes, the cheat calls are gated in the retail build (record the result here).

### 10.2 Skin rotation for every skinned building (built, not yet run)

All building skins from the shipped `assets.xml`: **75 building types, 109 skin entries** (every asset with a
`SkinList`, minus `TradeShip`, `WarShip`, `AirShip`, `WarAirShip`, `TradeShipPermit` and template-less assets,
because ship skins are not part of the AI construction module). The install owner owns all DLC/cosmetic packs,
so DLC skins are included (131 `Skin` assets in total; 48 carry `Locked/DLCDependency`, others are DLC by their
`data/cdlcNN/` file paths).

* `asai_ai_test.lua` (trigger 2001000020, once at 5 min) now gives every type a random skin instead of one.
* `asai_skin_rotation.lua` (new `TriggerQuest` **2001000021**, `ConditionTimer` 600,000 ms, re-armed by
  `ResetTrigger`/`AutoCreateTrigger` with a 1,000 ms `ConditionTimer`, the shape of shipped trigger 112094)
  re-rolls one random skin per type for Ada every 10 minutes, so her town mixes skins over time.
* `SetSkinGuid` holds one skin per building type at a time; buildings keep the skin they were built with
  (INFERRED, to be seen live). Lua syntax checked by bracket/`function`/`end` balance only (no interpreter here).

### 10.3 First live run and fixes (2026-11-15)

* **Live, game session 19:39–19:49** (mod loaded 19:39:40, single-skin test: farmer house → 694
  `Skin Residence T01_S01` = cosmetic DLC06 *brick*, `data/cdlc06/.../residence_tier01_01_*`). Ada's island
  Cattenwijk was built entirely in the **CDLC15 pirate** look (41529 `CDLC15 Skin Residence T01`), and her
  earlier island Prosciuttino in the default look. Pirate was not set by any mod script, so the AI construction
  module chooses skins by itself (INFERRED; `SetSkinGuid`/`ResetSkins` are debug overrides of that choice).
  The brick override was **not** seen. The game log has no line for `ActionExecuteScript` or Lua errors, so
  whether the script ran is NOT FOUND from the log.
* **Fix 1, randomness:** both scripts now use their own Park-Miller generator (seeded from a fresh table's
  address and, if available, `os.time()`/`os.clock()`, state kept in global `ASAI_RNG_STATE`) instead of
  `math.random`, which may be seeded identically every run.
* **Fix 2, mix within a type:** trigger 2001000021 now re-rolls every **60,000 ms** (was 600,000), so houses
  of one type built a minute apart can get different skins.
* Open: the log errors `Could not load image 'data/ui/2kimages/main/profiles/asai_nightmare_01.png'` and
  `asai_nightmare.bfg` not found (mod-only; shipped portraits log neither). Not fixed.

### 10.4 The two portrait log errors, fixed (not yet re-run)

* **`asai_nightmare.bfg` not found.** Every shipped portrait ships three siblings (`enemy_02.{cfg,ifo,bfg}`,
  `campaign_portrait_03.{cfg,ifo,bfg}`), as quest buildings do (§5). The mod's portrait `.cfg` uses the
  `campaign_portrait_02` mesh, so the mod now ships that model's shipped `.ifo` (1,993 B) and `.bfg` (72,584 B) as
  `asai_nightmare.ifo` / `asai_nightmare.bfg`.
* **`Could not load image '…/asai_nightmare_01.png'`.** Logged by `rdsdk::CImageInfos::GetInfo` (string
  `0x1452a58a8`, loaded at `0x141fcdef1`): on a cache miss it calls `0x141fcd480`, which opens the literal path;
  the log line before it is `Failed to open file data/ui/2kimages/main/profiles/asai_nightmare_01.png`. Shipped
  icons are `_0…_3.dds` pages only and never log this, so their info comes from the cache (INFERRED). The DDS
  pages themselves match the shipped `ai_01_0.dds` header byte for byte. Fix: the mod now also ships the 256×256
  source PNG at that literal path.

### 10.5 Skins: pick once per game (supersedes the rotation of §10.2–10.3)

The user wants Ada's look chosen once per game, not re-rolled. Trigger 2001000021 and
`asai_skin_rotation.lua` are **removed**. Trigger 2001000020 now fires 1,000 ms after start (was 300,000) and
runs `asai_ai_test.lua` once: one random skin per building type (75 types / 109 skins), kept for the whole game,
plus the one-off reputation test. A save made with the rotation build references trigger 2001000021, which
no longer exists; start a new game.

### 10.6 Skins per house (supersedes §10.5)

Live result of §10.5 (island Heartpool): every house of a type had the same skin, because
`SetSkinGuid(building, skin)` holds **one skin per building type** at a time (INFERRED from the call shape and
both live runs). The user wants every house random. There is no per-object skin call among the 290 `ts.` strings,
so per-house variety comes from timing: trigger 2001000020 now repeats (`ConditionTimer` 1,000 ms, re-armed by
`ResetTrigger` with a 100 ms timer) and re-rolls all 75 types each run. Ada's `MinTimeBetweenBuilds` is 500 ms,
so consecutive houses get different skins; a built house keeps its skin (INFERRED from §10.3: the pirate town did
not change). The one-off reputation call was removed from the script so it does not repeat every second.

### 10.7 `SetSkinGuid` repaints live (CONFIRMED, supersedes §10.6)

Live: with the 1-second re-roll, Ada's existing houses switched skins every second. So
`AiConstruction.Cheats.SetSkinGuid(building, skin)` sets the skin of **every** building of that type the
participant owns, immediately, not only future builds. Per-house variety is therefore impossible through this
call. The trigger runs once again (no `ResetTrigger`). Per-house random skins need a different mechanism
(the building's own `Object/Variations`, which the engine picks per house).

### 10.8 Per-house random skins through `Object/Variations` (supersedes §10.5–10.7)

The skin script and trigger 2001000020 are removed (`SetSkinGuid` repaints a whole building type live, §10.7).
Instead ModOps 10–14 (`Type="add"`, `Path="/Values/Object/Variations"`) append every skin model of each
Old World house tier to that tier's own variation list, so the engine's per-house variation pick chooses among
the default and all skin looks. User's choice: this applies to **every** participant's houses, not only Ada's.

| tier | GUID | shipped variations | skins (GUIDs) | added |
|---|---|---:|---|---:|
| 1 | 1010343 | 4 | 694, 702, 716, 41529 | 16 |
| 2 | 1010344 | 5 | 698, 709, 717, 5244, 30488 | 20 |
| 3 | 1010345 | 4 | 699, 710, 718, 5248, 30493 | 20 |
| 4 | 1010346 | 8 | 700, 722, 711, 50357 | 32 |
| 5 | 1010347 | 7 | 701, 723, 712, 33022, 50356 | 35 |

Every skin's `SkinVariations` count equals its building's variation count (CONFIRMED, all 23 skins), i.e. a skin
swaps model *i* for skin model *i*. After this change a house can hold a variation index beyond a skin's list;
the engine already handles tiers with different counts on upgrade (4→5→4→8→7), so this is expected to be safe
(INFERRED). Risk to watch live: applying a cosmetic skin by hand to such a house. Not yet run in game.

**Live result (§10.8, 2026-11-15): CONFIRMED.** New game, Alonso Gravez's island La Tránsfuga: neighbouring houses
of the same tier show different looks (default, cosmetic DLC06 brick/colourful/inverted, DLC09/13/14/16 styles,
DLC15 pirate) and keep them. No flicker, no visible error. Still untested: applying a cosmetic skin by hand to a
house holding an added variation index.
