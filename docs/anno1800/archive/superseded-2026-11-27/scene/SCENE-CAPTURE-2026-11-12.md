# Scene capture — the island as a graph, not a table

Game: 1800        Topic: scene
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Tool: `SequenceCore --scene-capture <game> <island> <out.json>`
(`src/IslandEditor.Sequence/SceneCapture.cs`). Output for the river population:
`anno-editor-trunk\work\scenes\*.json` + `scene-capture-report.csv`.

## Why this exists

The CSV exports answered "what is in the file" one entity kind at a time. A scene is the graph
instead: island identity and region, the terrain header every other value is placed against, the
ambient document, the water payload (grids, splines with their geometry, placed waterfalls), and every
static placement with its own **raw property tree** and the **references it resolves to**.

The CSVs are now diagnostics generated from this; they are not the representation.

## Population run, 2026-11-12

| | |
|---|---|
| islands | **114 / 114 river islands, 0 failed** (all 9 regions: data 67, dlc06 16, dlc12 13, scenario03 8, dlc03 4, dlc01 2, scenario02 2, eoy21 1, scenario04 1) |
| output | 114 JSON, **291,584,915 B** |
| splines | **536 River**, 271 CoastLine, 4 Lake, 1,663 with no water child — 2,474 total |
| knots | **24,482**, of which **0 malformed** |
| placements | **72,367**, each with its raw tree and resolved asset record |
| waterfalls | **3,105 visual + 1,646 audio** = 4,751 placements on river islands (the whole-install count is 4,765, so 14 sit on islands without a river) |
| repeated GUIDs | **2,677** |
| splines with no `kind` | **1,663** |
| water splines with no `WaterColor` | **296** (coastlines carry none by design; 21 of these are rivers) |

## What the capture carries that the tables did not

| relationship | example from the run |
|---|---|
| object → sub-path identity | GUID **`1001608`** owns **5 rivers**, **`1003910`** owns **3 coastlines** — so a GUID is the owning object, and a spline is `(guid, sub-path index)`. This is why "one GUID = one spline" was wrong (2,677 repeated GUIDs across the run) |
| placement → asset → config | `guid 100961` → `waterfall [VisualObject]` → **`data/graphics/effects/water/waterfall_02_bttm.cfg`**, reason *"variation 2 selects entry 2/4"*. `configFilename` is null on **all 184** placements of the test island, so this link exists only through `assets.xml` |
| spline → geometry | knots with `p`, `in`, `out`, `w`; river widths `1.80 / 2.62 / 10.0 / 8.16 …`, absent on coastlines; plus the path's 3-D `minimum`/`maximum` bounds |
| object → sub-object transform | the placement's own `Mesh` child repeats `Scale` and `Orientation` (`1.5139713`, `0.0098518925 -0.45429546 -0.004557641 -0.8907853`) beside `Flags` and `SequenceData` — the same values the placement carries, so a consumer should read one and check the other |
| placement → transform | `position 281.9416 -3.3408377 281.9267`, `direction 5.3399725`, `scale 1.5139713`, `orientation` quaternion `0.0098518925 -0.45429546 -0.004557641 -0.8907853` |
| island → water grids | `WaterInfos 192×192 (4 B/cell)`, `WaterFlow 192×192`, `WorldWater`/`RiverGrid` `384×384 (0.125 B/cell)` |

This closed a real discrepancy: the scene's water data reported **0 waterfalls** while the renderer
reported **21** on the same island. After asset resolution both say 21 (visual). Two consumers of one
relationship disagreed because only one of them resolved it.

## Raw vs decoded

- `raw.*` — the exact strings the shipped document stores (guid, container, position, direction, scale,
  orientation, colour, config filename, kind, water colour text).
- computed, named separately — `region`, `waterColorArgb`, `grids[].bytesPerCell`, `waterfalls.resolved`.
- absent — `null`. No defaults are substituted.

## UNKNOWN, and bounded

| unknown | evidence for the bound |
|---|---|
| spline closure / interpolation | the whole `BezierPath` subtree holds only `BezierPath / Path / BezierCurve / Minimum / Maximum / TangentScale / p / i / o` — **no closure attribute exists in the document**, so a viewer must not claim one |
| `GameObject` splines with no water child | 1,663 of them; counted, sampled per scene, **not** classified as roads (that would be a guess) |
| rotation semantics | `direction` and `orientation` are preserved as stored; **no quaternion or Euler conversion is derived** |
| waterfall visuals | placement + effect document resolved, but the `.rdp` particle streams still have no reader |
| knot attribute `u0` | a river knot carries `p i o w u0`, e.g. `u0 = 1 2.8995419 1`. The **raw tree keeps it** (the whole `BezierPath` subtree is captured), but no meaning is claimed: `u0` is not decoded into the spline record and is not used anywhere |
| node-name coverage | 196 distinct node names across 40 scenes (`ID`, `ParticipantID`, `ObjectFolderID`, `Mesh`, `Conditions`, `QuestIDs`, `AmbientMoodProvider`, …). The capture keeps them raw; none is interpreted |

## Relationships present in the shipped documents (population census)

Counted over 135 captured scenes / **74,772 placements**, as direct children of the placement document:

| relationship node | placements | share |
|---|---:|---:|
| `ParticipantID` | 74,772 | **100 %** |
| `Mesh` (transform block: `Scale`, `Orientation`, `Flags`, `SequenceData`) | 57,095 | 76.4 % |
| `ObjectFolderID` | 51,658 | **69.1 %** — **191 distinct folders** |
| `AmbientMoodProvider` | 14,549 | 19.5 % |
| `Conditions`, `QuestIDs` | deeper in the tree, not direct children | — |

The folder relationship is decoded faithfully, which was worth proving rather than assuming: the
placement's `objectFolderId` equals the document's `ObjectFolderID` on **51,659 / 51,659** placements —
**0 dropped, 0 invented**. So hierarchy is available and correct today; it is simply not used by any
consumer yet.

## Validation over the 114 scenes

Every check below ran over all 114 JSONs, not a sample:

| check | result |
|---|---|
| placements with a GUID | **72,367 / 72,367** |
| placements with a position | **72,367 / 72,367** |
| placements with an orientation quaternion | **72,367 / 72,367** (direction 61,236, scale 34,135 — both optional in the document) |
| drawable placements that resolve to a config path | **65,378 / 65,378** |
| water splines with a GUID | **2,474 / 2,474** |
| knot count in the list vs the diagnostic total | **0 mismatches** |
| visual waterfalls with a config path | **3,105 / 3,105** (the 1,646 audio spots have none by design) |

Two findings the validation produced, both real:

- **2 river sub-paths carry no knots.** One is genuinely empty: `moderate_l_03` GUID `1001608` has
  `minimum = 3.4028235E+38 …` and `maximum = -3.4028235E+38 …`, i.e. an **empty bounding box written
  as ±FLT_MAX** (min > max). The other, on `moderate_l_03_river_01`, has a real bounding box but no
  `BezierCurve` knots. A consumer must treat "no knots" as *absent geometry*, not as a zero-length
  spline, and must not read the ±FLT_MAX box as coordinates.
- **`scale` is optional and `direction` is optional, `orientation` is not**: the four shapes are
  `(dir, ori, scale)` 32,147, `(dir, ori)` 29,089, `(ori)` 9,686, `(ori, scale)` 1,988. Reading
  "missing transform" from an absent `scale` would be wrong.

## No invented values — audit of this capture's own code

`SceneCapture.cs`, `IslandWaterSplines.cs` and `TerrainHeightPages.Dump.cs` were scanned for numeric
literals. Everything they contain falls into three classes, none of them a game value:

| literal | class | source |
|---|---|---|
| `Math.Round(…, 6)`, column widths (`-22`, `,6:N0`), `.Take(50)` / `.Take(20)` | output formatting and report caps | viewer rule |
| `* 255`, `>> 8`, the `[0,1]` check in the height-page dump | **binary-format constants** | `R8_UNORM` range and the high byte of a `uint16`; the file states it writes the engine's own `csSynthesize` encoding |
| `region` | project convention | the path segment before `sessions`, the same rule `IslandGeometryAudit` uses |
| `waterColorArgb`, `bytesPerCell`, `waterfalls.visual` | **decoded from the document** | the shipped decimal water colour, payload length ÷ cell count, and the asset record's `Template` |

Everything else is read: `IslandScene`, `IslandWater`, `AreaObjectPlacement`, `GameDataTree`,
`IslandAssetIndex`, `AmbientWater`. No colour, size, rate, count or coordinate is typed in.

The same rule binds the animation work (`WATER-ANIMATION-SPEC`): a term enters the renderer only with a
shipped shader line **and** the measured constant that drives it. A term with no shipped source stays
out of the shader and is printed as a `RenderOmission`; the water surface stays static rather than
moving to an invented formula.

## Reproduce

```
SequenceCore --scene-capture "<game>" moderate_l_01_river_01 out.json
python work\scenes-capture.py          # the 114-island sweep, writes scene-capture-report.csv
```

Next: the same capture over all **301** islands, so the non-river islands' scenes (and the 14
waterfalls they carry) are covered too.
