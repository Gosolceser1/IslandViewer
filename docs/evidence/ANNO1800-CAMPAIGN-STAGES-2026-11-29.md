# Anno 1800 — how the campaign selects its islands: chapter templates and stage roles (2026-11-29)

Game: **Anno 1800** only. Question: the nine `campaign_*` island records look like "after something
bad happened"; do the campaign islands have stages, and which one does the game load?

## 1. The campaign is loaded by chapter map templates, not by picking an island

`SequenceCore --sessions <game> <report>` reads every shipped `.a7tinfo` session map template: **93
templates, 176 island elements, 176 resolved, 0 missing**. The campaign owns four of them:

| template | distinct islands | chapter |
|---|---:|---|
| `data/sessions/maps/campaign/colony01/campaign_prologue_colony01/campaign_prologue_colony01.a7tinfo` | 2 campaign + 1 pool | prologue |
| `data/sessions/maps/campaign/moderate/campaign_chapter01_moderate_01/campaign_chapter01_moderate_01.a7tinfo` | 6 | chapter 1 (Old World) |
| `data/sessions/maps/campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01.a7tinfo` | 6 | chapter 3 (New World) |
| `data/dlc12/sessions/maps/campaign/colony01/.../campaign_chapter03_colony01_dlc12enlarged.a7tinfo` | 7 | chapter 3 with New World Rising |

There is **no chapter-2 or chapter-4 map template**. The chapter-4 island
`campaign_moderate_pyrphorians01` is placed by the **chapter-1** template
(`campaign_chapter01_moderate_01.a7tinfo` → `campaign_moderate_pyrphorians01.a7m`, at 464,848), so the
Old World map is reused for the later chapters and the story state changes inside it. The `chapter04`
folder in the island path records the chapter the asset was authored for, not a separate map.

## 2. The stage is the template element's role label

The `.a7tinfo` `MapTemplate/TemplateElement/Element` nodes carry a **role label** per island. Extract
from the shipped templates (`SequenceCore --archive-cat` + printable strings):

- **Prologue**: `prologue_island`, the decorative `_deco` island, and one pool island
  (`colony01_l_01`).
- **Chapter 1 (Old World)**: `PlayerStartIsland`, `EdvardIsland`, `BleakworthIsland`, `KahinaIsland`,
  `BlakeIsland` (pool `moderate_3rdparty02_01`), `KahinaIsland` (pool `moderate_3rdparty08_01`), the
  Pyrphorian island, and `RandomIsland` entries.
- **Chapter 3 (New World)**: `Campaign_SA_PlayerStartIsland` (`campaign_colony01_la_isla_01`),
  `Campaign_SA_IzabelIsland` (pool `colony01_3rdparty05_01`), **`Campaign_SA_IzabelBurntIsland`**,
  `Campaign_SA_ColonialistIsland`, `LaFortuneIsland` (pool `colony01_3rdparty04_01`), and
  `RandomIsland`.
- The DLC12-enlarged chapter-3 template adds one more island (7 vs 6).

`Campaign_SA_IzabelIsland` and `Campaign_SA_IzabelBurntIsland` are the two **stages of the same story
island**: the normal stage and the stage after it was burned. The burnt stage ships as its own island
record, `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_burnt_island_01/`; the
normal stage is a pool island the template names for the role. The template is the selector: the game
loads the template for the chapter and the element whose role matches the current story state. **No
island document carries a "stage" field** - the stage lives in the template's role label and in which
record the element points at.

The same mechanism explains the pool islands: several campaign roles are filled by ordinary sandbox
islands (`moderate_3rdparty02_01` = BlakeIsland, `moderate_3rdparty08_01` = KahinaIsland,
`colony01_3rdparty04_01` = LaFortuneIsland, `colony01_3rdparty05_01` = IzabelIsland), while
`RandomIsland` entries fill the rest from the pool. The campaign-specific `campaign_*` records exist
only for the islands whose state the story changes: the player's island, the enemy island, the
Pyrphorian island, the New World story islands, the burnt island, and the prologue pair.

## 3. Which one to load

- **For a chapter**: load that chapter's map template; it places exactly the island records the stage
  needs (Old World = `campaign_chapter01_moderate_01`; New World = `campaign_chapter03_colony01`, or
  the `_dlc12enlarged` template when New World Rising is installed; prologue =
  `campaign_prologue_colony01`).
- **For one story island**: load the record the element for the current stage points at - for Izabel's
  island, the normal pool island before the burning and
  `campaign_colony01_burnt_island_01` after it. Loading the burnt record "out of order" is what makes
  the campaign islands look like they are all post-disaster: the burn is the story's turning point, and
  the burnt stage is a shipped record just like the normal one.
- **The nine campaign records** are therefore not nine interchangeable stages of one place: they are
  the campaign map's cast (prologue 2, Old World player/enemy + the chapter-4 Pyrphorian island, New
  World 4), plus pool islands borrowed for roles.

## 4. Reproduce

```
SequenceCore --sessions "<game>" %TEMP%\sessions.tsv
SequenceCore --archive-cat "<game>" data/sessions/maps/campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01.a7tinfo
```

Counts from the audit: 93 templates, 176 elements, 0 missing; 301 island records.
