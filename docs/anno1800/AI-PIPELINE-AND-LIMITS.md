# Anno 1800 — the AI pipeline, and how far an NPC can be transformed

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

Scope: how a 2nd-party AI is built at run time, which parts of its behaviour are data,
which are native code, and what a mod can and cannot turn it into. The worked example is
`mods/ASAI_CustomNPC_Test` (Ada Sterling, the Nightmare doctrine) and its gate
`validate.py` (114/114). Labels: **VERIFIED** (instruction or data + a second method),
**EXPERIMENTAL** (offline or live result, stated as such), **HYPOTHESIS**.

---

## 0. The answer in one page

An Anno 1800 AI is **native decision code driving data parameters**. The code owns the
decision tree — when to build, what to settle, which target to attack, which diplomatic
action to offer. The data owns the numbers, lists and weights the tree reads: pacing,
building palette weights, ship composition, target priorities, defence factors, budgets,
diplomacy thresholds, share strategy.

* **Transform an existing NPC's behaviour**: yes, at the data level, and structurally —
  fleet composition, target-priority list, construction doctrine, budgets, diplomacy.
  Demonstrated with Ada Sterling's archetype: capital-ships-only fleet, harbour-first
  target order, no cultural modules, construction budget 100, no-alliance diplomacy. No
  shipped profile has that combination (gate §9b).
* **Change the decision logic itself** (new actions, new goals, pirate hiring, new naval
  tactics, new economic mechanisms): **no** in XML. The action sets are fixed enums
  (`DiplomaticAction` has 19 entries and no "hire pirate"; `AITargetType` has 7 entries),
  and the AI code that consumes them is native.
* **Scripting**: the engine embeds **Lua 5.3** (`CScriptEngineLUA`) and a **Python 3.5**
  bridge, and data can execute a Lua file through the `ActionExecuteScript` quest action.
  That is a real route for new *world* behaviour, but it is a quest/scenario carrier, not
  an AI-decision hook, and it was not run in this session (see §6).
* **New NPCs are possible** — participant slots `Mod1`…`Mod20` — so "transform an
  existing NPC instead" is a choice, not a necessity. Both routes hit the same native
  wall: the AI thinks with shipped actions.

---

## 1. The pipeline

### 1.1 Data layer — what a profile carries

A 2nd-party profile asset (`Profile` block) is turned into participant properties at
asset load. The AI-relevant blocks and their readers:

| block | what it parameterises | consumer class |
|---|---|---|
| `ConstructionAI` | settling, build pacing, economy rules, city plan, trade ships, defences, budgets, culture | `CPropertyConstructionAI`, `CConstructionAI` |
| `MilitaryAI` | fleet size/composition, target priority, attack/patrol/defend/escort/bombard, repair, strength levels | `CPropertyMilitaryAI` |
| `Diplomacy` | initial relation, action thresholds, gifts, debuffs, AI trigger list | `CPropertyDiplomacy`, diplomacy AI |
| `BuyShares` | takeover strategy, decision interval, share priorities | `CMetaPropertyBuyShares` |
| `ParticipantMessages` | reactions/notifications, not decisions | message manager |
| `Profile` | identity, portrait, colour, logo, quest object, quest pools | profile reader (`FUN_14233ca90`) |

The profile reader and the property readers are the same generic XML-property machinery;
unknown field names are silently dropped (see the gate's "every field path is one shipped
data uses" check).

### 1.2 Runtime layer — the objects and their ticks

Addresses are function starts from `engine-tree.tsv` (string → `.pdata` function), checked
against the installed exe. The call graph below is from the decompiled tick functions
(`14106f9c0`, `14148e710`).

```
session setup
  CGameSessionManager::SpawnStartShips 0x140891d70
    -> CSessionParticipantManager::CreateParticipant 0x1402655c0
         -> profile registry lookup 0x142042ab0 (participant id -> Profile)
              -> the participant's property objects (Construction/Military/Diplomacy/BuyShares)

every AI tick
  CPropertyMilitaryAI::OnGameTick            0x14106f9c0
    -> UpdateStrengthLevel                   0x141072ad0
    -> UpdateFleet                           0x14107b640
    -> StartAttack 0x141077230 | StartDefend 0x141079b20 | StartEscort 0x14107a300
    -> TryStartBombardement                  0x141084a70
    -> target providers: GetKontorTargets 0x14107c860, GetTradeShipTargets 0x14107c400,
       GetWarShipTargets 0x14107bee0, GetMilitaryTakeoverTargets 0x14107e920,
       GetAnyHarbourBuildingTargets 0x14107de40, GetDefenseBuildingTargets 0x14107d2b0

  CConstructionAI::GameSyncTick              0x14148e710
    -> FinalizeAllPendingRequests            0x141495460
    -> build/settle requests -> CConstructionArea:
         CreateInitialKontor                 0x140b0bc80
         BuyShare 0x140b07b70 | SellShare 0x140b06990 | ReleaseShares 0x140b077a0
         ChangeOwner                         0x140b0e270
    -> settle permission: CPropertyConstructionAI::GrantSettlePermission 0x140d3dd40

  CPropertyDiplomacy::ChangeStatistics       0x140d40310
  CMetaPropertyBuyShares                     (SetCalcPrio text source 0x14512c490)
```

The `Get*Targets` family is where `MilitaryAI/Attack/AttackTargetPrio` is consumed: each
entry names an `AITargetType` (7 values), an `AttackCondition` (8 values), a skip
probability and a cap. The AI then scores/sorts the candidates — the code that scores is
native; the list is data.

### 1.3 Global layer — shared by every AI

| asset | GUID | what it holds |
|---|---|---|
| `GlobalConstructionAIBalancing` | 141032 | `PlacementScoreTypes`: one `PlacementScore` asset per building category (CulturalCompound, CityResidence, HarborDefenseCoastal, ProductionFarmCompound, …) — the placement scoring every construction AI uses |
| `ConstructionAIFeature` | 140784 | the construction-AI feature record |
| `ConstructionAIFeature` / `GlobalConstructionAIBalancing` are per-game, not per-profile: changing them changes every AI |

This is why a mod NPC cannot get a *new placement algorithm* from its profile: placement
scoring is global.

### 1.4 The workflow, in one sentence

Session → participant id → profile asset → property objects → native ticks
(`CPropertyMilitaryAI::OnGameTick`, `CConstructionAI::GameSyncTick`) → target lists /
build requests → `CConstructionArea` and fleet orders. Data enters at the arrows, not at
the decisions.

---

## 2. What the data can change — verified

Ada Sterling's archetype (2001000004) is a **doctrine**, not a value copy:

| doctrine | value | shipped rival with the same? |
|---|---|---|
| war fleet | Liner 6 / Battle Cruiser 4 / Monitor 2 — no gunboat, no frigate | none (Bente gunboat-heavy; Mercier uses all five) |
| target priority | `Kontor` (larger harbour) → `MilitaryTakeoverTarget` (low morale) → `MilitaryTakeoverTarget` (smaller harbour) → `TradeShip` (nearer) → `WarShip` (weaker) | none (Margaret's list starts `OngoingWarTarget`) |
| construction | construction budget weight 100, shares 25, no cultural modules, regular grid, double-row blocks only | none (3 profiles also use 0 culture, none has the rest) |
| settling/build pace | first island 1 s, second 60 s, 500 ms between builds, no rubber-band slow-down | none (Gravez 5 s / 2 s / 0.5) |
| defence | end-game security factor 6, high-protect 4, harbour defence weight 100 | none (Gravez 4 / 2.5 / 60) |
| diplomacy | reputation 10, alliance 200, trade rights 120, money request 100, no money offerings, 5–60 s trigger delay | none |
| shares | 40 shares, decision every 5–10 min, takeover 80 / military takeover 60 | none |

`validate.py` recomputes the effective values through every shipped profile's inheritance
chain and asserts: 20/20 direction-checked knobs are strictly beyond the best shipped
holder; the 30-knob tuple matches no profile; the fleet, target, budget and combined
doctrines match no profile (114/114 checks).

**EXPERIMENTAL**: the same build was loaded by the game's official loader
(`mod-loader.log` 2026-11-15 18:26:23, `Loading complete`, no error). The live selection
card shows the masked portrait. A new-game observation of the doctrine's combat behaviour
was not completed (the session was left at the player's start island).

---

## 3. Capability matrix

| subsystem | configurable (XML/ModOps) | scriptable | modifiable (native) | hardcoded | inaccessible |
|---|---|---|---|---|---|
| identity, portrait, logo, colour, participant slot | **yes** (asset + `Portrait`/`PlayerLogo` + `Mod1`…`Mod20`) | – | – | the 169-entry participant enum | – |
| build pace, settle pacing, budgets, culture | **yes** (`ConstructionAI`) | – | – | decision to build | – |
| building palette / placement scoring | partly (crafter list, per-category placement is global) | – | **yes** | placement algorithm | – |
| economy rules, trade ships | **yes** (weights/rules that exist) | – | new economic mechanisms | production/consumption logic | – |
| fleet composition, fleet caps | **yes** (`ShipList`, `ShipLimits`) | – | new ship roles | ship classes are assets | – |
| target priority, attack conditions | **yes** (`AttackTargetPrio`, fixed enums) | – | new target types/conditions | target scoring | – |
| attack/patrol/defend/escort/bombard | **yes** (intervals, ratios, sizes) | – | new tactics | the tactics themselves | – |
| diplomacy actions/thresholds | **yes** (19 fixed actions) | – | new actions (hire pirate, protection) | action set | – |
| diplomacy AI trigger list | **yes** (5 special + 2 reputation triggers) | – | new triggers | trigger evaluation | – |
| quests and quest chains | **yes** (`Quest`, `TriggerQuest`, `QuestPool`, 5,941 assets) | Lua via `ActionExecuteScript` in a quest/trigger | new quest actions | quest compiler logic | – |
| new world interactions | existing `Interaction`/PaMSy types only | Lua (quest carrier) | **yes** | interaction registry | – |
| AI decision logic | – | – | **yes** | **yes** | – |

`scriptable` evidence: the exe embeds **Lua 5.3** (`"Lua 5.3"` at `0x1454aa9a0`,
`rdgs::CScriptEngineLUA::RunScriptFile` at `0x145182030`, `RequireScriptFile`,
`RunScript`, `ScriptGame`/`ScriptGameSession`/`ScriptNet`/`ScriptUI`), and the
`ActionExecuteScript` quest action has a `ScriptFileName` (e.g.
`data/dlc11/scenario03/sessions/maps/scenario_03_colony_01/scenario_03_start.lua`). The
Python side has `scriptengine.ScriptEngine` (`get_data`/`set_data`/`isFileExisting`/
`debugOutput`) and `Console.startScript` (`Anno6` module). The mod loader's own Lua
`Init/Load/Tick` hooks are **117-only** (`jakobharder.github.io/anno-mod-loader/lua-scripts`);
they do not exist for 1800.

---

## 4. The seven questions

1. **AI logic — can decision-making change?** Priorities, target order, fleet composition,
   pacing, thresholds and budgets: **yes, data**. The decision code: **no**. Proof: the
   `AttackTargetPrio` list changes *which* targets are considered and in what order, but
   `CPropertyMilitaryAI::StartAttack`/`TryFindFittingTarget` decide *whether/how* to
   attack; there is no data field for a new tactic.
2. **World interaction — new interactions/mechanics?** Only the shipped interaction types
   (`ParticipantMessages`, PaMSy interaction blocks). A new mechanic needs native code or
   a Lua script carried by a quest/trigger (`ActionExecuteScript`).
3. **Economy & expansion — new logic?** New *parameters* yes (settle delays, expand
   forever, budgets, defence, trade-ship ratio). New economic mechanisms (new market
   rules, new production logic) are native. New production chains are assets the AI can
   use if flagged (`SecondPartyRelevant`, `IsConsideredByAI`), which is a data extension,
   not new AI logic.
4. **Pirates & warfare.** The diplomatic action set is fixed (`DiplomaticAction`: 19
   entries — war, peace, trade rights, alliance, ceasefire, non-attack, threats, gifts,
   flatter/insult, quest demand). There is **no hire/mercenary/protection action**;
   pirates are 3rd-party participants with the same treaty states. New naval strategies
   are limited to the existing attack/patrol/defend/escort/bombard behaviours, tuned and
   re-targeted. New ones need native code.
5. **New behaviours?** XML: no. Lua: possible for *world* behaviour through a quest or
   trigger, not for the AI's own decision loop. Native: yes.
6. **Engine limitations — classification.** See §3. The short version: data is rich but
   closed (fixed enums); the AI is native; scripting exists but is quest/scenario-carried.
7. **Experiments.** See §6.

---

## 5. Roadmap

| level | what | effort | risk |
|---|---|---|---|
| data (done) | identity + doctrine: fleet, targets, construction, budgets, diplomacy, shares | hours | low; gate-verified |
| data | custom quests/events attached to the NPC (`QuestPool`, `Quest`, `TriggerQuest`) | days | medium; quest assets are data but the flow is complex |
| script | a Lua `ActionExecuteScript` carrier (quest/trigger) for new world behaviour, tested in a scenario map first | days–weeks | high; no documentation of the `ts.*` API beyond the 32 shipped scripts |
| native | new AI actions/targets/pirate hiring/new economic logic | weeks–months | requires exe patching; breaks "no original files" |

**Answer to the final goal**: an existing NPC can be turned into a *fundamentally
different opponent* in strategy, personality, economy and diplomacy **within the
shipped action set** — that is what the Nightmare doctrine does. It cannot be given
*new* mechanics or *new* decision logic without native code, and the only scripting route
is a quest/scenario Lua carrier, not an AI hook.

---

## 6. Experiments — what ran

| experiment | method | result |
|---|---|---|
| new participant + profile | `Mod1` slot, profile asset 2001000001 | **live**: loader, selection card, session, island construction (2026-11-15) |
| doctrine archetype | 2001000004 on 170, 30 overrides + fleet/targets/budgets/culture/diplomacy | **gate 114/114**; **live**: loaded, masked portrait renders |
| modinfo/loader | official loader, `Documents\Anno 1800\mods` | **live**: `Load [Gameplay]…`, `Loading complete`, 0 errors |
| new quest lighthouse | `QuestLighthouse` 2001000007, own text, 4 tinted materials, `.ifo` + `.bfg` siblings | **live**: a new game places "Sterling's Lighthouse — Property of Ada Sterling" (`evidence/custom-npc-lighthouse.jpg`). A quest building needs all three files; with only the `.cfg` it never loads and is never placed |
| Lua scripting | inspect `CScriptEngineLUA`, `ActionExecuteScript`, `ts.*` scripts | **not run**: no sandbox carrier; would need a quest/trigger or a scenario map |
| Python scripting | `scriptengine` module, `Console.startScript`, developer console (`open_console` 0x144ff07e8), DebugInfoServer port 1800 | **not run**: developer-build console/debug server not exercised |
| native AI change | – | out of scope (exe patch) |

---

## 7. Evidence index

**Executable** (installed `Anno1800.exe`; starts are `.pdata` function entries):

| address | fact |
|---|---|
| `0x14106f9c0` | `CPropertyMilitaryAI::OnGameTick`; calls 0x141072ad0, 0x14107b640, 0x141077230, 0x141079b20, 0x14107a300, 0x141084a70 |
| `0x14148e710` | `CConstructionAI::GameSyncTick`; calls 0x141495460 |
| `0x140d3dd40` | `CPropertyConstructionAI::GrantSettlePermission` |
| `0x140d40310` | `CPropertyDiplomacy::ChangeStatistics` |
| `0x140b0bc80` | `CConstructionArea::CreateInitialKontor` |
| `0x140b07b70` | `CConstructionArea::BuyShare` |
| `0x1402655c0` | `CSessionParticipantManager::CreateParticipant`; 0x142042ab0 profile lookup at `140265849` |
| `0x1454aa9a0` | `"Lua 5.3"` |
| `0x145182030` | `rdgs::CScriptEngineLUA::RunScriptFile` |
| `0x1415f0f50` | `PyInit_scriptengine` registration body |
| `0x144ff07e8` | `open_console` command string |

**Shipped data**: `assets.xml` (profiles, `GlobalConstructionAIBalancing` 141032,
`ConstructionAIFeature` 140784, `ActionExecuteScript` script paths), `datasets.xml`
(`AITargetType`, `AttackCondition`, `DiplomaticAction`, `DiplomacyAITrigger`,
`DiplomacyAISpecialTrigger`), `templates.xml` (`Profile_2ndParty`, `Budgets`,
`CrafterConfiguration`), `engine-tree.tsv` (method → address).

**Prototype**: `mods/ASAI_CustomNPC_Test` (`validate.py` 114/114, `tools/loader_test.py`).
