# Inland — rivers, lakes and coastlines: spline geometry, the ribbon rule, inland colour, flow, shore blend

Game: 1800        Topic: water/inland
Status: current
Sources: exe, captures, shipped files
Last verified: 2026-11-14
Supersedes: `anno1800/water/WATER-POPULATION-2026-11-11.md` (the shipped-feature and viewer-state parts),
`anno1800/water/RIVER-FLOW-MAP.md`, `anno1800/island/WATER-AUDIT.md` (the findings, payload and
draw-state parts), `anno1800/water/WATER-ANIMATION-SPEC-2026-11-12.md` §1.6, §2.1 and §9, and the
rivers portion of `anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md`

Scope: the water the islands carry — `WaterInfos`/`WaterFlow`, the `River`/`Lake`/`CoastLine` bezier
splines, the geometry a renderer must build, the cluster flow map, and what the viewer draws. The
ocean surface that these sit in is `OCEAN.md`; the per-region colour profiles are `DATA.md` §1; the
waterfall effects that stand at the ends of the falls are `EFFECTS.md`.

Inland water cannot be spline-only. **187 islands have non-zero `WaterInfos` and no `River` spline at
all**, and **295 of 301 have no `Lake` spline**; the 4-byte water-info grid is the only water source
present on the whole population. The splines are authoring data and the only carrier of `WaterColor`.

---

## 0. Corrections this document carries

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| I1 | "`WaterInfos` is not sampled by the pass" (`WATER-AUDIT.md` §5) | the ocean pass samples it at `positionWS.xz * cWaterInfoCoord` and the viewer binds it (t40). The 2026-11-14 correction #9 changed the *grid* (session-wide 2 m), not whether it is sampled. `OCEAN.md` §4.1, §8. | CONFIRMED (shader + capture) |
| I2 | "the inland-water grid is 64×64" | the island grid is `terrainGrid / 2` per side — 2 world units per cell at every world size, 64×64 only at 128 m; the **session** map is the one at 2 m with every island placed at its cell | CONFIRMED (`ENGINE-WATER` #9; `WATER-AUDIT` §2 payload sizes 32²…384²) |
| I3 | "the blocky shallow edge is the shipped resolution" | it is the viewer's point fetch + invented out-of-grid value; the engine bilinearly samples a pre-filled `(1,1,0,0)` map. `OCEAN.md` §8.2-§8.5. | CONFIRMED (shader + exe fill/`blit`) |
| I4 | "rivers are parsed but never drawn" (`DELIVERY-WATER` row 20, 2026-11-10) | rivers and lakes **are** tessellated and drawn (`Water/RiverMesh.cs`, `Dx12Viewer.Frame.cs:625`); coastlines are not | CONFIRMED (source + the lake gate) |
| I5 | "the `.rdp` semantics are not recovered" (`WATER-ANIMATION-SPEC` §1.7, 2026-11-12) | recovered 2026-11-13 and implemented; `EFFECTS.md` | CONFIRMED |
| I6 | "the lake rule is the engine's" | it is **INFERRED** (no capture shows a lake); printed as `water.lake.rule` | INFERRED, unchanged |
| I7 | "`WaterFlow` is consumed" | the island `WaterFlow` grid is still parsed and not uploaded; the river pass consumes the **CPU-built cluster flow map** instead. §6, §7. | CONFIRMED (source) |
| I8 | "rivers: 521 paths / 8,217 knots / 114 islands" (the 2026-11-08 `--water-audit` run) | the 2026-11-11 spline reader counts **536 river paths / 8,357 knots / 114 islands**; the 2026-11-11 audit then counted 29,150 knots of all kinds with 515 rivers carrying a `WaterColor`. The difference is the reader's path/node split, not new data — quote the spline reader's numbers. | CONFIRMED (two runs of different readers) |
| I9 | "the ribbon is two vertices per knot, so it is a chord" (this document §2) | true of the **engine's upload** and of the capture; the viewer now flattens the shipped cubic with the engine's own tessellator rule (`0x141fb71d0`, 0.001 / 0.1) and keeps two vertices per *ribbon point*. §2.3. | CONFIRMED (instructions) + INFERRED (leaf endpoints, interpolated width) |
| I10 | "opacity: `:1030-1036 saturate((y - scene.y) * 8 * turbidity)`, scaled by the fade" (this document §2.2) | the **river** block is `:1036` `saturate(length(positionWS − scenePositionWS) * 6 * cInlandWaterTurbidity)` used as a **colour lerp** toward the raw scene sample (`:1038`), with the blend alpha `:1043 output.Color.a = input.Alpha` under `sbInlandWater` (ZEnable/ZWriteEnable TRUE, `:1319-1336`). The vertical `×8` form is `psLake`'s (`:583-589`). The viewer carried the lake form as the river's blend weight, which made every river a ~10-20 % colour wash over the rock — the dry-channel defect. | CONFIRMED (shipped `.fx` + state block); fixed in `Shaders/Water.hlsl RiverPS` |
| I11 | "`<Turbidity>` is a float field" | the document stores the **IEEE-754 bits** in an `Int32` attribute (`Anno1800Island.GameData.xml:142`): `1056964608` = 0x3F000000 = 0.5, `1069547520` = 0x3FC00000 = 1.5. The captured `cInlandWaterTurbidity` 0.5 on `colony01_c_01` matches the 0.5 its rivers store. A decimal parse read 1.07e9 and saturated the opacity. | CONFIRMED (document bytes + capture) |

---

## 1. What ships

`SequenceCore --water-splines "<game>" <csv>` (added 2026-11-11,
`src/IslandEditor.Sequence/IslandWaterSplines.cs`) writes one row per spline and one per knot:

| file | rows |
|---|---|
| `data\water-splines-1800.csv` | **3,125 splines** (every `BezierPath`, with its water child tag) |
| `data\water-splines-1800.csv.knots.csv` | **29,150 knots** (`p`, `i`, `o`, `w` as stored) |
| `data\water-splines-1800.csv.waterfalls.csv` | **4,765 waterfall placements** (asset, template, container, stored position) |

By kind (whole population):

| kind | count | knots | with `WaterColor` | islands |
|---|---|---|---|---|
| **River** | **536** | **8,357** | 515 | **114** |
| Lake | 6 | 59 | 0 | 6 |
| CoastLine | 369 | 2,968 | 0 | 159 |
| **Waterfall** (placements) | **4,765** | — | — | **100** |
| no water child (roads / paths) | 2,214 | 17,766 | 0 | 152 |

The `no water child` rows are Bezier paths whose object declares no `River`/`Lake`/`CoastLine`; they
are kept in the CSV with their own tag rather than dropped, and they are **not** water. 0 malformed
knots on all 301 islands.

### 1.1 Water features per region

| region | islands | rivers | lakes | coastlines | knots (all kinds) | waterfalls |
|---|---|---|---|---|---|---|
| `data` | 137 | 305 | 5 | 241 | 18,007 | 3,180 |
| `dlc12` | 18 | 100 | 0 | 48 | 4,301 | 670 |
| `scenario03` | 37 | 29 | 1 | 10 | 1,260 | 311 |
| `dlc01` | 18 | 24 | 0 | 4 | 929 | 280 |
| `dlc06` | 27 | 56 | 0 | 37 | 2,145 | 242 |
| `eoy21` | 12 | 11 | 0 | 6 | 1,135 | 64 |
| `scenario04` | 5 | 2 | 0 | 5 | 861 | 18 |
| `dlc03` | 33 | 6 | 0 | 11 | 310 | **0** |
| `scenario02` | 14 | 3 | 0 | 7 | 202 | **0** |
| **total** | **301** | **536** | **6** | **369** | **29,150** | **4,765** |

### 1.2 River islands, per region

Every island that carries at least one `River` spline — **114 of 301**, and all nine regions have
rivers (`data\river-islands-1800.csv`: stem, region, rivers, knots, distinct colours, bundle path):

| region | river islands | rivers |
|---|---:|---:|
| `data` | 67 | 67 |
| `dlc06` | 16 | 16 |
| `dlc12` | 13 | 13 |
| `scenario03` | 8 | 8 |
| `dlc03` | 4 | 4 |
| `dlc01` | 2 | 2 |
| `scenario02` | 2 | 2 |
| `eoy21` | 1 | 1 |
| `scenario04` | 1 | 1 |
| **total** | **114** | **114** |

`data\river-gate.ps1` renders one frame per island in that list (`320x180`, `--scene-time 100`,
`--no-props`) and records per island: exit code, PNG bytes, the `water    splines:` counts, the
`water    grids:` sizes, whether `RO-WATER` was reported, and the omission total. A frame there is
evidence that the island loads and draws with its water payload in hand, and the log lines are
evidence of what the viewer did with it. It is **not** a GPU capture — no capture tool attaches on
this install — so it does not prove the water looks like the game.

### 1.3 The island payload, per island

From `rd3d.data` and island `gamedata.data` (301/301 islands):

| grid | islands | payload | sizes |
|---|---|---|---|
| `WaterInfos` (`rd3d`) | 301/301, non-zero bytes on 301 | 4 B/cell | 32²×28, 64²×105, 96²×41, 128²×13, 160²×82, 192²×29, 384²×3 |
| `WaterFlow` (`rd3d`) | 301/301 | 4 B/cell | same as `WaterInfos` |
| `World Water` (`gamedata`) | 301/301 present, non-zero on 299 | 1 bit/cell | 64²×28, 128²×105, 192²×41, 256²×13, 320²×82, 384²×29, 768²×3 |
| `RiverGrid` (`gamedata`) | 301/301 present, non-zero on 68 | 1 bit/cell | same as `World Water` |

`width == height == terrainGrid / 2` in every case, i.e. **2 world units per cell** — 32² on a 64 WS
island, 384² on a 768 WS island. The one-row-per-island table is
`data\water-islands-1800.csv` (the `--water-audit` output); the largest payload measured is
`colony01_c_01`'s 384×384 = 589,824 B with 203,947 non-zero bytes (a populated coastal band plus zero
filler — see `OCEAN.md` §8.2 for why that matters). `RiverGrid` is non-zero on only 68 islands, which
is the second reason a spline-only renderer is wrong.

### 1.4 The per-island inputs that actually vary

| input | shipped location | cardinality | viewer |
|---|---|---|---|
| water depth / coast waves / beach / static foam | island `.a7m` → `rd3d.data` `<WaterInfos>` (1 cell per 2 world units) | 301/301 grids (192×192 on a 384-WS island) | bound as `cWaterInfoMap` (t40), `water_ocean.fx:454-455`, `:517`, `:680` |
| flow direction / coast distance | `<WaterFlow>` | 301/301 grids | parsed, **not uploaded**; the river pass uses the cluster flow map (§6) |
| inland water colour | island `gamedata.data`, `River`/`Lake` → `<WaterColor>` | **112 islands, 20 distinct values** (`-16573390` = RGB 3,28,50 on 51 islands; `-15557966` = RGB 18,154,178 on 14) | river/lake ribbon vertex colour = bytes/255, no decode (matches the captured `cInlandWaterColor` 18,154,178) |
| world water mask | `GameSessionManager/WorldManager/Water`, 1 bit per cell | 301/301 | read for the audit; **unused by the render** (the sea quad uses the scene depth as its coverage test) |
| coastline | `CoastLine` spline | 369 | no `WaterColor` in any of them; the engine's CoastLine template carries no water mesh, so they are not drawn |

Measured in the frame (960×540, `--scene-time 1`, same camera; four corner tiles = open ocean):

| island | document | corner ocean RGB |
|---|---|---|
| `moderate_3rdparty06_01` (Old World) | `Moderate_01` | 9,35,51 |
| `colony02_l_01` (Enbesa) | `Colony_02` | 8,33,42 |
| `scenario03_l_04` (New World) | `south_america_caribic_01` | 13,41,63 |
| `colony03_a01_02` (Arctic) | `DLC03_01` | 1,39,66 |

The colours differ in the frame, in the same order as the documents. What still keeps the water from
looking like the game is not the colour: it is the engine-generated shading (large-wave FFT normals
and displacement, the sun/moon spot, the planar reflection, caustics) — `RO-WATER` omissions or in
port (`OCEAN.md` §10, `EFFECTS.md` §10).

---

## 2. Spline geometry: the ribbon rule

The engine's rule, recovered from a GPU capture of `colony01_c_01` (24 rivers, 376 vertices, position
error ≤ 0.39 mm; `anno-editor-trunk/work/AUDIT-INLAND-WATER.md` §2) and implemented in
`src/IslandEditor.Viewer/Water/RiverMesh.cs:36-166`:

* **two vertices per knot**, at `p ± (w/2)·perp`, `y = p.y`;
* `perp` = the **left-hand perpendicular of the normalised bisector of the unit XZ directions** of the
  two adjacent segments — not a mitre, not the curve's analytic normal;
* one segment at each end (the first and last knot are not extended);
* the width `w` is the knot's own `w` field (`<BezierCurve><Path>` knots store `p`, `i`, `o`, `w`, `u0`);
* the surface height is the knot's `y` — the ribbon follows the authored spline, not the terrain.

`tests/IslandEditor.Tests/RiverMeshTests.cs` pins the arithmetic. The engine's *builder* address is
not traced (`functions_water.fxh:24-33` proves the vertex flags `IVF_IS_RIGHT_SHORE`,
`IVF_IS_START`, `IVF_IS_END` and `IWF_BLEND_AT_START/END`, i.e. that the engine builds ribbon geometry
from knots, but not which function does it).

The population check is `EveryShippedIslandsRiversFitInsideTheirFlowMapBounds`: all 301 shipped `.a7m`
bundles — **111 have river strips**, 16,276 ribbon vertices, 2,060,735 texels allocated — and every
one of those vertices lies inside the bounds its own flow map is allocated for. The other 190 islands
carry no `River` spline.

### 2.1 The colour a shader sees

`water_inland_water.fx:904` (`baseWaterColor = cInlandWaterColor`), `:907`
(`* max(cDayNight.x, 0.025)`). The value is the object's `<WaterColor>`, a **signed ARGB int**,
carried as bytes/255 with **no sRGB decode**. Two spellings ship: a decimal value (`-16573390`) and
**unprefixed hex** (`321C03FF`); the decimal-only parser once dropped the hex form, which is exactly
the two `scenario03_3rdparty04_01` / `colony01_3rdparty04_01` lakes. Both forms now parse
(`IslandWater.ParseWaterColor`).

The captured block confirms the byte value and the no-decode rule: `cInlandWaterColor` =
`0.0705882 0.6039216 0.6980392` = **18/255, 154/255, 178/255 exactly**, i.e. `-15557966`. Cross-check
of the three colours that reach a shader (`CAPTURE-WATER-EVIDENCE.md` §4.1):

| capture bytes | signed int | islands carrying it as a river colour |
|---|---|---|
| 18, 154, 178 | −15557966 | 14 alone, 11 more alongside another colour |
| 235, 142, 28 | −1339876 | 6 alone, 4 more alongside another |
| 3, 28, 50 | −16573390 | 51 alone, 19 more alongside another |

So `cbInlandWater`'s colour is the island document's colour carried unmodified, **unlike** `cbWater`'s
ocean colours, which are linearised (`^2.2`, `DATA.md` §5). The landing exactly on byte fractions is
an **observation, not a decode** — it says the value is a byte-valued authored colour, and that is
why the two must not be "unified".

`Turbidity` (`cInlandWaterTurbidity`) and `RenderFlags` are per-object too: turbidity 0.5 (A), 1.5
(B), 1.0 (C) measured; 263 shipped rivers lack `<Turbidity>` and the count is printed
`NF-WATER-RIVER`.

The element is stored as the **float's IEEE-754 bit pattern** in an `Int32` attribute
(`AreaObjectManager/EditorObject/objects/None/River/Turbidity Type="Int32"`): `1056964608` = 0x3F000000
= **0.5**, `1069547520` = 0x3FC00000 = **1.5** — the two values the capture binds, and
`colony01_c_01`'s rivers store `1056964608` while its captured draws bind 0.5. The viewer decodes the
bits (`IslandWater.FloatBits`, correction I11); a decimal parse read 1.07e9 and saturated the shipped
opacity on those 258 rivers.

For a river object that ships **no** `<Turbidity>` (263 of 521, e.g. every river of the
`WaterColor` 3,28,50 family — `moderate_c_01`'s 22 and `campaign_moderate_player01_01`'s 5), the
storage default 0 is not usable: `:1038` then collapses the surface to the raw scene sample, i.e. the
bed with no water. The engine draws that family with `cInlandWaterTurbidity = 1.0`
(`anno1800_frame21198`, `anno1800_frame41884`, set C-1..C-4), and the viewer uses 1.0 for every river
that ships none, printed as `NF-WATER-RIVER water.river.turbidity` with the capture reference — a
substitution for an absent field, not a value read from the island document.

### 2.2 Start/end fade and opacity

* start/end fade: `water_inland_water.fx:630-638` `IWF_BLEND_AT_START/END`, per-vertex, from the
  object's `<RenderFlags>` (absent = 3, the captured mapping).
* shore transparency: `:1036` `opacity = saturate(length(positionWS − scenePositionWS) * 6 * cInlandWaterTurbidity)`
  and `:1038` `waterColor = lerp(refractionColorSample, waterColor, opacity)` — the shipped opacity is a
  **colour lerp toward the raw scene sample**, and the blend alpha is `:1043 output.Color.a = input.Alpha`,
  i.e. the start/end fade. `sbInlandWater` (`:1319-1336`) is `STANDARD_ALPHA_BLEND_STATES` with
  `ZEnable`/`ZWriteEnable` TRUE, so an interior river fragment is an **opaque, depth-tested** surface;
  the lake path is the same with a fixed alpha (`:583-589`). The vertical `(y − scene.y) * 8` form at
  `:583` is `psLake`'s and is not the river's.
* slow water: `:47-57` `RiverSlowWaterFactor`, damps the normal and flattens the absorption darkening.

**Corrected 2026-11-14** (correction I10): the viewer used the lake's vertical-delta form as the
*river's blend weight*, so every river colour was multiplied by ~0.1-0.2 and the rock added back at
~0.8-0.9 — a dry channel on every island whose rivers do not saturate the opacity. The measured
surface is not buried: on `campaign_moderate_player01_01` the ribbon centre line is **0.419 WS above
the height-page bed on average** (305/334 centre points above the ground, 311/334 above the bed of
their own width; `Water/RiverMesh.cs SurfaceReport`), which matches the converter's own river carve
(`riverbanks.pyc:29-31` `RIVER_DEPTH=0.25`, `RIVER_DEPTH_PER_WIDTH=0.06`, `RIVER_DEPTH_MAX=0.6`). The
old coarse-field report (2 texels/WS) cannot resolve a 2 m channel and is not a burial test.

### 2.3 The ribbon follows the shipped spline (2026-11-14)

§2 states the rule the **capture** shows: two vertices per knot, so the engine's own vertex buffer is a
strip of straight chords between the knots — 376 vertices for 24 rivers is `2 × 188` knots, and the
chord model matches it to 0.39 mm. That is still what the engine uploads. It is not what the document
says the river is, and a chord is a defect wherever the path bends or drops: it cuts *through* the rock
on a concave drop, and on a convex/steep run it stands in front of the cliff, so no depth test removes
it — a hard straight sliver of river water in the air, and a surface that floats or submerges instead
of lying in its channel.

The viewer now builds the ribbon on the **flattened cubic** the document carries (`o` handle of a knot,
`i` handle of the next: `p0, p0 + o, p1 + i, p1`), using the engine's own segmentation rule:

| element | value | evidence |
|---|---|---|
| flatness test | `ABS(1 − dot(chord, C1 − P0)) < thr` and the same for `C2 − P0` — an **angle** test, 0.001 = 2.56° | `0x141fb71d0` (the tessellator's recursive subdivision, called by `0x141fb6420`), loads the object's `+0x28` |
| `SegmentThreshold` | `0x3a83126f` = **0.001** at `[0x14550d460]` | `docs/anno1800/BEZIERPATH.md` §4, `Reset` `0x141fb5b10` |
| minimum size | split only while `|P0−C1|`, `|C1−C2|` and `|C2−P3|` are all `> SegmentMinimum` | `0x141fb71d0`, three `VSQRTSS` + three `if (min < arm)`, loads `+0x24` |
| `SegmentMinimum` | `0x3dcccccd` = **0.1 WS** at `[0x14550d580]` | same |
| split | de Casteljau at `t = 0.5`, both halves recursed in order | `0x141fb71d0`: every midpoint is `(a + b) * 0.5` |
| handles | read from the document, **not** recomputed | the shipped `i`/`o` reproduce the tangent rule `0x141fb5e80` on 6,141 of 6,142 curve ends over all 301 islands (BEZIERPATH §6b), and 1,813 curves store a non-default `TangentScale` (0.3 on 1,632) that the stored handles already carry |

No shipped curve overrides the two thresholds (`SegmentMinimum`/`SegmentThreshold` occur as element
names in 0 of 3,125 curves), so every river is flattened with 0.001 / 0.1. Every **river** knot carries
`w` (the tag is River-only, 8,357 samples = the river knot count), so the width filter never drops a knot
inside a river and each cubic always spans two adjacent knots; the handle of a knot that *was* skipped
would otherwise belong to a different segment.

**INFERRED, printed every run** (`RO-WATER water.river.spline.points`):

* the ribbon takes each flat leaf's **endpoint**; the engine's approximation list also carries the
  leaf's two control points (`0x141fb71d0` appends `P0, C1, C2, P3`), which as a ribbon would zig-zag;
* the width inside a knot interval is the two knots' widths interpolated along the curve parameter —
  the engine ships one width per knot and draws no interior point, so there is no shipped rule;
* the subdivision is **finer than the engine's own vertex buffer** (which is the chord strip), so this is
  a viewer rendering rule that keeps the surface on the authored spline
  (`RO-WATER water.river.spline.diagnostic` names the A/B switch, below).

Everything else is unchanged: the two vertices per point at `p ± (w/2)·perp`, `perp` the left-hand
perpendicular of the normalised bisector of the neighbouring points, one segment at the ends, the
per-river `WaterColor / 255`, `Turbidity`, and the `RenderFlags` start/end fade on the first and last
point only. **Lakes are unchanged**: they ship no per-knot width, so there is no ribbon to subdivide —
their surface stays the centroid fan of §4.

**Measured on `colony01_l_06_river_01`** (5 rivers, 108 width-bearing knots, 136 knots over all
splines): 216 vertices / 206 triangles → **888 vertices / 878 triangles**, 439 flattened sub-segments.
The maximum distance from the drawn polyline to the shipped cubic falls from **0.478 WS** (the chord)
to **0.078 WS**. Per river, |river y − ground y| over the vertices actually drawn:

| river | knots | points (chord → spline) | max abs gap (chord → spline) | vertices above ground (chord → spline) |
|---|---:|---|---|---|
| 0 | 13 | 13 → 42 | 0.968 → 1.025 | 5 / 26 → 12 / 84 |
| 1 | 48 | 48 → 221 | 2.117 → 2.117 | 2 / 96 → 6 / 442 |
| 2 | 3 | 3 → 3 | 5.031 → 5.031 | 0 / 6 → 0 / 6 |
| 3 | 29 | 29 → 111 | 2.634 → 2.634 | 1 / 58 → 9 / 222 |
| 4 | 15 | 15 → 67 | 2.311 → 2.775 | 3 / 30 → 12 / 134 |
| **total** | 108 | 444 | — | **11 / 216 → 39 / 888** |

The count rises because there are 4.1× more vertices; the *fraction* falls (5.1 % → 4.4 %), and the
max-abs-gap column can only grow when more points are sampled (rivers 1-3 are unchanged because their
worst point is a knot, which the old mesh also had). River 2 — three knots on a plateau 5 WS above the
ground under it — is a shipped-data mismatch no subdivision can fix. The ground here is the **coarse
height field the shader samples** (2 texels per WS, `water_cluster_flow.fx:150-153`), not the drawn
terrain surface, so it is the flow map's own quantity.

**Frame evidence** (960x540, `--scene-time 1 --warmup 8`, both arms the same binary):
`--target 170,0,380 --distance 28 --pitch 5 --yaw 25` differs by **2 px** — that view points at open sea
110 m south of the island's last river knot (the ribbons span x 86..197, z 133..269), so it cannot show a
river sliver in *either* arm; `--target 140,6,200 --distance 120 --pitch 55` differs by **683 px of
518,400 (0.13 %), of which 679 are 1-px edge pixels** — the five channels are intact, only their banks
moved; a side view of the falls at `--target 158,5,222 --distance 45 --pitch 10 --yaw 250 --no-props`
differs by 1,312 px and is where the chord's straight tongue over the rock and the pale band across the
notch disappear. `--no-water` in the first two views: **0 px**, so terrain, props and post did not move.

**Whole-population gate** (`docs/anno1800/water/data/river-islands-1800.csv`, one 320x180 frame per
island in each arm, `--no-props --scene-time 100`; `river-spline-gate.ps1`, report
`<gate>\river-spline-gate.csv`): **114/114 islands render in both arms, 0 failures**, 107 of 114 with a
geometry change and 7 identical (single straight 2-3 knot rivers, or only colourless/lake splines — the
exact cases the zero-handle fallback leaves alone). Population totals: **16,276 → 60,782 ribbon
vertices** (the chord arm reproduces the 16,276 of §2 exactly), and **1,567 differing pixels over
114 × 57,600**, i.e. 0.024 %, worst single island 159 px (0.28 %). World sizes present in the river
population: 128, 192, 256, 320, 384 and 768 WS (no 64 WS island carries a river strip).

`ISLAND_RIVER_CHORD=1` (diagnostic, printed as `RO-WATER water.river.spline.diagnostic`) restores the
chord strip in the same binary, so a with/without frame diff is one build: another agent's post or
terrain change otherwise moves the whole frame and makes two builds incomparable.

**Not changed, and why.** `RiverFlowMap` still rasterises the captured two-per-knot strip (its five
captured texels of frame 100367 stay byte-exact), but its rectangle now also contains the flattened
points — without that, 4 ribbon vertices on 2 of the 301 islands fall outside the map they sample
(`EveryShippedIslandsRiversFitInsideTheirFlowMapBounds`). `WaterPass.LoadRivers` still prints "...a
chord between two knots is drawn straight, not subdivided", which is now false; that line is the
water pass owner's.

---

## 3. Inland colour and turbulence at run time — `cbInlandWater`

`cbInlandWater` is bound in 7 of 9 captured frames (not in `anno1800_frame12456`, not in
`m01_frame18345`: a frame with no inland body in view does not prove the island has none). Colour and
turbidity take **three** combinations; the cluster-flow rectangle takes **six**; flags take
**0, 1, 2, 3**; the height offset is 0 except three draws in one capture.

| set | `cInlandWaterColor` | as bytes | `cInlandWaterTurbidity` | `cInlandWaterHeightOffset` | `cClusterFlowOriginWS` | `cClusterFlowTextureSize` (w, h, 1/w, 1/h) | flags seen | captures |
|---|---|---|---|---|---|---|---|---|
| **A** | `0.0705882 0.6039216 0.6980392` | 18, 154, 178 | 0.5 | 0.0 | 1715, 1865 | `251 477 0.0039841 0.0020964` | 0, 1, 2, 3 | 100367, 125265, 136537, 155420 |
| **A′** | same as A | 18, 154, 178 | 0.5 | **−12.2299995** | 1715, 1865 | `251 477 …` | 0 | 136537 (3 draws: 19561, 19563, 19565) |
| **B** | `0.9215686 0.5568628 0.1098039` | 235, 142, 28 | **1.5** | 0.0 | 1287, 1709 | `164 148 0.0060976 0.0067568` | 0, 2, 3 | day14099, 155420 |
| **C-1** | `0.0117647 0.1098039 0.1960784` | 3, 28, 50 | **1.0** | 0.0 | 1198, 819 | `192 64 0.0052083 0.015625` | 3 | 21198 |
| **C-2** | same as C | 3, 28, 50 | 1.0 | 0.0 | 1547, 1021 | `33 32 0.030303 0.03125` | 3 | 21198 |
| **C-3** | same as C | 3, 28, 50 | 1.0 | 0.0 | 794, 1592 | `69 73 0.0144928 0.0136986` | 2 | 41884 |
| **C-4** | same as C | 3, 28, 50 | 1.0 | 0.0 | 636, 1515 | `85 27 0.0117647 0.037037` | 2 | 41884 |

Structural facts, all read from the rows:

* **`cClusterFlowTextureSize.zw` is exactly `1/w, 1/h` in 6/6 sets** — one texel per world unit, so
  `uv = (worldXZ − origin) / size` covers the rectangle. `cClusterFlowRecSizeWS` repeats `.zw`.
* **The colour is per water body, not per island.** `anno1800_frame155420` binds **A and B in the same
  frame**, so one island carries at least two inland bodies with different colours and turbidities.
* **The same body appears with different `cInlandWaterFlags` inside one frame** (A: 0, 1, 3 in 100367
  and 125265; 0, 2, 3 in 136537 and 155420). Flags are a per-draw state, not a body property.
* **The rectangle is stable where the body is.** A is `1715,1865 251×477` in all four frames that bind
  it; B is `1287,1709 164×148` in both of its frames. C's four rectangles come from two frames that
  share **no** rectangle — either different islands or a view-dependent rectangle. UNKNOWN which; the
  captures do not settle it.
* **`cInlandWaterHeightOffset` is not always 0** — three draws of body A in `anno1800_frame136537`
  carry −12.23 while twelve other draws of the same body carry 0.0.

A `cbInlandWater` block is `{float3 cInlandWaterColor; float cInlandWaterTurbidity; float
cInlandWaterHeightOffset; uint cInlandWaterFlags; float2 cClusterFlowOriginWS; float2
cClusterFlowRecSizeWS; float2 cClusterFlowTextureSize}`.

---

## 4. The lake rule (INFERRED) and the coastlines

**Lakes.** A lake knot carries **no per-knot width**, so the river strip cannot build it. The viewer's
surface is the **closed knot polygon filled from its centroid**, at the knots' own `y`. That is
**INFERRED** — no capture shows a lake, and it is **printed as `RO-WATER water.lake.rule` on every
run**. Only `psRiver` reads the cluster flow map, so a lake contributes no flow texels.

Two of the six lakes were invisible until the colour parser learned the unprefixed-hex form (§2.1);
those two islands draw their lake (4 rivers + 1 lake each). The other four lake islands ship a lake
with **no `WaterColor`**; the engine's fallback is not recovered, so they stay `NF-WATER-RIVER` rather
than a guessed colour. Lake-island gate: 6/6 exit 0 (`%TEMP%\opencode\lake-gate\lake-gate.csv`).

**Coastlines.** 369 `CoastLine` splines on 159 islands, 2,968 knots, **no `WaterColor` in any of
them**. The engine's CoastLine template carries no water mesh and no capture shows one; they are
gameplay shoreline paths and stay **omitted** (printed, not drawn). They are the only water spline
family with no pass.

---

## 5. The cluster flow map (`cInlandWaterClusterFlowTex`)

The map `psRiver` reads for a river's flow direction, its height over the ground and its flow speed.
Shipped builder: `data/shaders/fx/water_cluster_flow.fx`. Viewer builder:
`src/IslandEditor.Viewer/Water/RiverFlowMap.cs`; tests `tests/IslandEditor.Tests/RiverFlowMapTests.cs`.

### 5.1 What the texture is

| fact | value | source |
|---|---|---|
| size on colony01_c_01, frame 100367 | **251 × 477** texels | capture (`cClusterFlowTextureSize`) |
| world rectangle | anchored at **(1715, 1865)** session = (115, 265) island | capture (`cClusterFlowOriginWS`) |
| texels per world unit | **1** (`cClusterFlowRecSizeWS` = 1/251, 1/477) | capture |
| format | `R8G8B8A8` | `water_cluster_flow.fx:345` |
| cleared to | 0 | `technique ClusterFlow` has no read of the previous content |
| read by | `psRiver` only | `GetFlowDirections` has one call site, `water_inland_water.fx:663` |

### 5.2 The layout the consumer assumes

`psRiver` computes `uv = (positionWS.xz - cClusterFlowOriginWS) * cClusterFlowRecSizeWS - halfTexel`
and then fetches the 2×2 texels at `floor(uv * textureSize)` with `frac` weights
(`water_inland_water.fx:77-111`). That is exactly:

* texel `(x, z)` covers `[origin + (x, z), origin + (x + 1, z + 1))` in world units,
* its centre is `origin + (x + 0.5, z + 0.5)`,
* row `z` of the texture is world Z increasing (`vsClusterFlow` flips Y at `:136`, so world Z maps to
  the row index without a further flip).

Channels (`water_cluster_flow.fx:45-61`, `:176`): `R,G = flowDir * 0.5 + 0.5`,
`B = LinearStep(0, MAX_WATER_HEIGHT, h)`, `A = flowSpeed / MAX_RIVER_FLOW_SPEED` (`:174`). `psRiver`
reads `.xy` as the direction and `.a` as the speed (`:663-697`); no code path in
`water_inland_water.fx` reads `.b` (scan: `flowSample.[zw]`, `.Sample00.z`, `GetFlowDirection(`, and
the only `GetFlowDirections` call).

### 5.3 The pipeline, as implemented

Per **vertex** (`vsClusterFlow`, `:127-144`) — the map walks the same strips `RiverMesh.Build` draws:

| shader line | rule |
|---|---|
| `:140` | `FlowDir = Tangent.xz` — the tangent is the normalised bisector of the unit **3D** segment directions, stored round-to-nearest in 8 bits (capture audit §4: 376 of 376 exact with rounding, 46 with truncation) |
| `:141` | `FlowSpeed = min(point.u0, MAX_RIVER_FLOW_SPEED)` (componentwise) |
| `:142` | `ShoreIndex = (Flags & IVF_IS_RIGHT_SHORE) ? 1 : 0` |
| `:143` | `IsStartEnd = (Flags & (IVF_IS_START \| IVF_IS_END)) ? 1 : 0` |
| `:131-136` | position → texel space; `Origin = floor(min)` so the offset is exact |

Per **texel** (`psClusterFlow`, `:148-180`), at pixel centres `(x + 0.5, z + 0.5)`:

| shader line | rule |
|---|---|
| `:150-153` | `h = PositionWS.y - terrainHeight(PositionWS - (0.125, 0, 0.125))` |
| `:84-93`, `:161` | `speed = dot(u0, shoreMask)` with `mask.x = saturate(2s-1)`, `mask.y = 1-2\|s-0.5\|`, `mask.z = saturate(1-2s)` |
| `:163-171` | `h <= 0`: direction and speed become 0; else `normalize(FlowDir.xz)` |
| `:174`, `:56-60`, `:176` | `speed /= 8`, direction packed `*0.5+0.5`, height packed `saturate(h/8)` |
| `:179` | the second target carries `1 - IsStartEnd` |

Blend (`STANDARD_SEPARATE_ALPHA_BLEND_STATES`, `defines.fxh:299-304`): colour is
`src·f + dst·(1-f)` with `f = SRC1_ALPHA = 1 - IsStartEnd`; the alpha channel keeps its own pair,
`SrcBlendAlpha = INV_DST_ALPHA`, `DstBlendAlpha = ONE`, i.e. `a = srcA + dstA·(1 - srcA)`. The target
is UNORM8, so the result rounds to nearest.

Then **one** `csDilateFlow` (`:290-327`): a texel whose alpha is 0 takes the unweighted mean of the
3×3 neighbours whose alpha is not 0, and stays 0 if none is; a texel with alpha > 0 is untouched. An
out-of-range neighbour reads 0 (`TEXELFETCH2D` is `Texture.Load`, `defines.fxh:160`).

### 5.4 Constants and where each comes from

| constant | value | source |
|---|---|---|
| `MAX_RIVER_FLOW_SPEED` | 8.0 | exe: `FUN_141e76f30` passes the float at **`0x145207e0c`** when it compiles this effect; used at `:141`, `:174` |
| `MAX_WATER_HEIGHT` | 8.0 | `water_cluster_flow.fx:10` |
| terrain sample offset | (0.125, 0, 0.125) | `:150` |
| texels per world unit | 1 | capture |
| clear value | 0 | `technique ClusterFlow` (`:343-356`) |
| dilate kernel | 3×3, one pass | `:290-327` |

Nothing else in the builder is a typed-in number: the widths, flow triples, render order, knot
positions and terrain heights all come from the shipped island data and its `CoarseHeightMap`.

### 5.5 The cluster bounds rule

Rivers whose squares of side `w` around each path point overlap belong to one cluster, and the cluster
spans `floor(min) .. ceil(max)` over its members (capture audit §4: on `colony01_c_01` the 41 touching
rivers give exactly the captured 251 × 477 at (115, 265) island / (1715, 1865) session). The square is
axis-aligned around the point and not the ribbon's perpendicular extent, which is why the captured
bounds are 3–8 m wider than the vertex extent.

The viewer builds **one** map over the union of every river's bounds, because it draws one island and
the consumer only needs `uv = (worldXZ - origin) / size`. On `colony01_c_01` that union is
605 × 477 at (115, 265): the height and the origin are the captured ones, the width is wider because
the island has rivers outside the captured cluster — the engine builds one map per connected cluster
(**INFERRED**, printed). Coverage 18,561 texels. Drawing order is `RenderOrder` ascending, ties by
spline index; a river with no `RenderOrder` draws first and is reported as `NOT FOUND`.

### 5.6 Measured, INFERRED, unproven

**Measured.** The layout and the 1-texel-per-unit scale. The origin and height of `colony01_c_01`'s
cluster. The tangent rule and its 8-bit round-to-nearest store (376 of 376). The cluster bounds rule
(251 × 477 exact). `MAX_RIVER_FLOW_SPEED` = 8.0. No `csExpandFlow` in the shipped map (the direction
channels match the raw raster on 73 % of water texels and the expanded one on 7 %). And the whole
build: **the five texels of `colony01_c_01`'s dumped map that the independent trunk port pinned all
match to the byte**:

| | captured | this build |
|---|---|---|
| origin | (115, 265) island | **(115, 265)** |
| height | 477 | **477** |
| width | 251 (the cluster) | 605 (the island's union) |
| texel (44, 72) | `1, 111, 0, 76` | `1, 111, 0, 76` |
| texel (88, 90) | `0, 123, 26, 88` | `0, 123, 26, 88` |
| texel (229, 230) | `38, 37, 20, 94` | `38, 37, 20, 94` |
| texel (219, 264) | `10, 176, 16, 159` | `10, 176, 16, 159` |
| texel (175, 334) | `127, 0, 37, 123` | `127, 0, 37, 123` |
| texels without a proven ground height | — | 0 |

`Colony01C01FlowMapMatchesTheCapturedTexels` is the test; the captured values come from the trunk's
port of the same shader, i.e. an independent implementation, so the agreement is not this code
checking itself.

**Read from the shipped code, not cross-checked byte for byte.** The 1/256 subpixel snap before
coverage (D3D's fixed-point rasteriser precision, 8 fractional bits — a device rule). The fill rule (a
pixel centre exactly on a shared triangle edge is drawn by both triangles; no test pixel hits one).
The map's membership (rivers with their own `WaterColor` and at least two knots with a width — the
exe's own cluster membership does not depend on colour and is not captured, so this alignment is
**INFERRED**; printed). `h`'s terrain source: the island's `Terrain/CoarseHeightMap`, the viewer's
standing substitution for the session BC5 height texture — `colony01_c_01`'s `B` matches the dump
exactly on all five pinned texels, better than the trunk's ±4 on 77 %, but that is one island.

**Unproven.** The per-cluster split (`CInlandWaterCluster` is not in the decompiled set, so how many
textures the game allocates per island, and where one cluster ends, is not established; a union map is
the same 1 m raster with empty margin, only memory differs). River points with no `u0`: their three
speeds are 0 and the count is reported `NOT FOUND` (17 of 8,219 shipped river points per the trunk's
reader; none on `colony01_c_01`). A river with no `RenderOrder`: the engine's default is not
recovered. Lakes contribute no flow texels (§4).

**Two findings that changed the code.**

1. **The shore index is the captured buffer's, and it is not the one the shader comment names.**
   `vsClusterFlow:142` puts `ShoreIndex = 1` on the vertex flagged `IVF_IS_RIGHT_SHORE`. In the
   captured buffer that is the vertex at `p + perp·w/2` (frame 100367's vertex 1 carries the flag), and
   `:88-90`'s mask is then 1 in **x** at shore index 1 — so `flowSpeeds.x`, which the shader comment
   calls "speed at left shore" (`:105`), is what the *flagged* side uses. Building the pair the other
   way round leaves the direction and height bytes identical and moves every speed byte: texels
   `(88, 90)` and `(219, 264)` read 75 and 210 where the dump has 88 and 159.
2. **The alpha channel does not carry the dual-source factor.** `:179`'s `1 - IsStartEnd` is only the
   colour blend factor (`SRC1_ALPHA`); the alpha channel uses `INV_DST_ALPHA`/`ONE` (`defines.fxh:303-304`)
   and therefore accumulates `a = src + dst(1 - src)`. That reproduces the dump at `(219, 264)`, a
   texel two rivers overlap, where a factor-weighted alpha would have to be smaller than either single
   river's. A ribbon's first and last rows still store their full flow speed; only their direction and
   height fade to the previously written value, which is 0.

### 5.7 The API and what is left

```csharp
// ground: the island's terrain height at a world XZ; false when not proven (the texel stays 0, counted)
RiverFlowMap map = RiverFlowMap.Build(islandWater.Splines, ground);
map.Origin;        // Vector2, world XZ of texel (0,0)'s corner  -> cClusterFlowOriginWS
map.Width;         // texels                                -> cClusterFlowTextureSize.xy
map.Height;
map.Texels;        // RGBA8, ((z * Width + x) * 4); row 0 = world Z = Origin.Y
map.Uv(x, z);      // (worldXZ - origin) / size, as psRiver computes it
map.TryTexel(...); // the texel holding a world XZ
```

`Build` prints one `water    river flow map: …` line and reports through `RO-WATER` / `NF-WATER-RIVER`:
no expand pass, the union-instead-of-cluster choice, no whole-map dump comparison, texels without a
proven ground height, river points without `u0`, rivers without `RenderOrder`, colourless rivers, and
lakes/coastlines. Still open: the whole-map comparison against the dumped 251 × 477 texture (13k
texels — the dump is not in this repository); the per-cluster split; `EncodeHeightTexBlock` (the game
samples a BC5 session height texture, this repo the island `CoarseHeightMap` — the five pinned texels
agree but channel B is the term most likely to differ elsewhere); the engine's defaults for a river
point without `u0` and a river without `RenderOrder`; the lake rule.

---

## 6. `psRiver` and the viewer's river pass

The shipped consumer is `water_inland_water.fx` (55,548 B) + `constants_inland_water.fxh`; the pass is
`"Render Inland Waters"` `0x141c39700 → 0x141e42270` (pass 46), with `"Inland Water SSR"`
`0x141c393c0` on renderer `0x09`. `0x141e42270` is the **pass body / consumer**, not the mesh builder.

**The geometry is page-based in the engine.** The water manager holds **three lists of 8-byte page
pointers** (`+0x30`/`+0x48`/`+0x60`, stride 0x18, proven from both ends: `FUN_1443d612c(+0x30, 0x18,
3, ctor, dtor)` in the ctor and `[+8]-[+0]`/`sar 3`/stride 0x18/loop bound 3 in the consumer), and
`0x141e42910` allocates one `W×H` resource per page from the packed extent at element `+0xac`
(`mov eax,[rcx+0xac]`, `shr r9d,0x10` = W, `movzx eax,ax` = H, `imul`, then `[r10+0xa0]` = area,
`[rax+0xa8]` = 2-D, `[rax+0x98]` = 1-D). **Nothing in that path reads knot/tangent data**, so a
spline-lofted mesh is inconsistent with the engine's own submit path; the water body arrives as a
caller-supplied vertex blob (`0x141c65c70` → `0x141e77310` → `FUN_141e3e3e0` copies it), and the
decision "spline ribbon vs `WaterInfos` grid" is made one hop earlier, by whoever posts the
`INLANDWATER_CREATE` (`0xa4`) message. **Who fills the three lists is UNKNOWN** (one writer — the
ctor — and 13 readers of `0x1462bc7b0`; the fillers receive the manager as an argument). **No viewer
behaviour depends on it**: the viewer reads the shipped `WaterInfos` grid and the splines.

The vertex format is shipped: `InlandWaterVertex P3f_T4b_T4b_T4b_T2f_T3f_T1u` (46 B, computed from the
format registry's unit rule, **INFERRED**), `OceanVertex`/`WaterVertex`/`WaterParticleVertex P2f` (8 B),
`UnderwaterVertex P3f` (12 B) — `.rdata 0x145f24520`, 25 interleaved `{name, format}` pairs, count
proved by `0x141d4cf62 cmp r9d,0x19`. **Open mismatch:** `FUN_141e3e3e0` scans the copied blob with a
28 B stride in one branch and 36 B in the other, so either the descriptor picks a different
declaration or the blob is a compact intermediate the render path expands. **Do not assume 46 B**
until that is settled.

Viewer state (`WATER-ANIMATION-SPEC` §9, implemented 2026-11-12):

| piece | shipped | viewer |
|---|---|---|
| cluster flow map | `water_cluster_flow.fx` (`vsClusterFlow` + `psClusterFlow`, then `csDilateFlow`) | `Water/RiverFlowMap.cs` builds it on the CPU (§5); five texels match the dump **to the byte** |
| binding | `cInlandWaterClusterFlowTex` | t58, plus `cClusterFlowOriginWS` / `RecSizeWS` / `TextureSize` in the water block (floats 128..134) |
| flow sample | `:77-127` 2×2 texel fetch with bilinear weights | `RiverFlow` / `RiverFlowDirection`, ported |
| directional waves | `:132-207` `GetWaveTexCoord` + `GetDirectionalWaves` (rotate into the flow, scroll by speed, twist, slow water) | ported; the river normal scrolls along the current instead of being a static sheet |
| slow water | `:47-57` | `RiverSlowWaterFactor` |
| foam | `:689-704`, `:855-880` (control-point foam gated by the painted mask, three channels, border boost) | ported, sampled through `GetDirectionalWaves` at 0.6 speed |
| turbidity | object `<Turbidity>` | per-vertex (`RiverVertex.Turbidity`); 263 rivers lack it, count printed `NF-WATER-RIVER` |
| refraction/absorption | `:883-985` on `cColorBufferCopy`, then `lerp((refraction+caustics)*absorption, waterColor, saturate(pow(viewDepth,0.08)*turbidity))` | ported on the shared t57 copy; river caustics stay 0 because the shipped river caustics are commented out (`[Frank] Disabled river caustics`) |
| start/end fade | `:630-638` | per-vertex from `<RenderFlags>` |
| opacity | `:1035-1043` shore lerp toward the refracted scene sample, alpha = the start/end fade | `:1036` distance × 6 × turbidity; `:1038` lerp; `:1043` `Color.a = input.Alpha` | **implemented** (2026-11-14, correction I10) |

**Not verified:** a frame diff of the *animation* (a still cannot show scrolling flow), and the
comparison for the map's other 251×477 texels (the dump is not in this repository). **Limitation,
printed:** only 215 of 816 ribbon vertices have the river above the *coarse* ground
(`water_cluster_flow.fx:150-153`), because the island's `CoarseHeightMap` is a 2 m grid that does not
resolve a narrow channel; the engine samples a session BC5 height texture. The other vertices store
`h <= 0` (no direction, no speed), which is the shipped rule for dry ground inside a ribbon rather
than a guess.

---

## 7. The river's own surface animation (as implemented 2026-11-12)

| term | shipped line | input | state |
|---|---|---|---|
| river ribbon geometry | the capture rule (§2) | `BezierCurve` knots `p`/`w`; per-object `WaterColor` (`0xAARRGGBB`) | **implemented** (`Water/RiverMesh.cs`), rivers only |
| river colour | `water_inland_water.fx:904`, `:907` (`* max(cDayNight.x, 0.025)`) | object `WaterColor` bytes / 255, no sRGB decode | **implemented** |
| river wave normal | `:659` `GetFFTWavesTexCoords(positionWS * 2)` → the same small-wave volume | the shipped volume, `cWaveTime` | **implemented** with the footprint filter |
| river shore blend | ocean `:680` formula on the river's own surface height | scene depth, `WaterInfos` | **implemented** |
| flow / foam / directional waves / slow water / refraction | `:606-720`, `:904-965` | `cInlandWaterClusterFlowTex`, `cWaterFlowMap`, `cColorBufferCopy` | **implemented** except the island `WaterFlow` lane (§6) |
| lakes | the engine's lake rule is not recovered | `Lake`/`CoastLine` splines | **lakes implemented** as the knot polygon from its centroid (§4); coastlines omitted |

The ocean surface's own flow term (`water_ocean.fx:606`,
`flowIntensity = sin(t*0.5)·|1−saturate(flow.b)|³·(2+info.b)`) needs the **island `WaterFlow` grid**,
which is still not uploaded — that lane is printed `RO-WATER water.flowgrid` and is `OCEAN.md`'s item,
not this pass's.

---

## 8. What the renderer draws, and what is omitted

| family | read | drawn |
|---|---|---|
| sea surface (`WaterColorShallow/Deep`, `ViewDepth`) | 301/301 | one sea-level quad, widened from the island footprint to the camera's view range (viewer rule; the engine ocean is unbounded) |
| `WaterInfos` | 301/301 | sampled as `cWaterInfoMap` (t40) — `.r` and `.b` consumed, `.g`/`.a` consumed by the foam/surf terms (`OCEAN.md` §8.4) |
| `WaterFlow` | 301/301 | **not uploaded** — the river pass uses the cluster flow map instead; printed `RO-WATER water.flowgrid` |
| river/lake/coastline splines | 911 paths (536 + 6 + 369) | rivers + lakes drawn; **coastlines not drawn** (gameplay shoreline paths) |
| waterfall visual effect objects | 100 islands, 3,113 objects | drawn as `.rdp` particle streams (`EFFECTS.md`); the 1,652 audio spots are sound-only (`RO-AUDIO`) |

Each undrawn family is printed by the viewer as an `RO-WATER` `RenderOmission` with the count, so a
missing river is never silent. That reporting was itself a fix: before it, the splines *were* read and
the viewer said nothing ("Read here so the scene carries it; the pass that draws it is a renderer
concern"), and **0 of 602 island logs** from the 2026-11-11 gate contained `RO-WATER` — on
`moderate_l_01_river_01`, an island named for its river, the only `WATER` line was about waterfalls.
The fix registers through `Log.Omission("RO-WATER", "water.splines", …)` (not a bare print, which does
not reach the run summary) and sits after the scene loads and **before** the `--no-props` branch. Every
island with at least one `River`/`Lake`/`CoastLine` spline now prints

```
water    splines: 5 river(s), 0 lake(s), 3 coastline(s), 122 Bezier knot(s)
RenderOmission  water: 5 river(s), 0 lake(s) and 3 coastline(s) — 122 Bezier knot(s) — are read from
the island document, but no pass draws a placed water spline; …
```

Verified both ways: that island reports 5/0/3 over 122 knots, and `scenario03_s_02` (6 non-water
Bezier paths, 0 water splines) reports nothing. Consequence for the gates: **165 of the 301 islands**
(114 river + 159 coastline + 6 lake, overlapping) carry `RO-WATER`, so the omission baseline had to be
rebuilt (`python -I tools/omission_baseline.py build`) before any comparison could be read as a
regression.

---

## 9. What is still missing, and how to get it

The captures on disk come from two regions' sessions (`frame12456` → `Colony_02`;
`frame100367`/`frame125265` → `south_america_caribic_01`, both identified by colour). To cover the
remaining profiles the game has to be in each region, because the water is rebuilt per region (§`DATA.md`
§1) — it is not a per-island override.

| # | region to be in | document to confirm | state |
|---:|---|---|---|
| 1 | `dlc06` / `scenario02` | `Colony_02` — confirmed (sRGB→linear deep matches within 0.0042) | **captured** (`frame12456`, all 403 actions) |
| 2 | base `data` pool | `Moderate_01` — confirmed live (`profileDelta 0.000000`) | **live row recorded** (`water-live-1800.csv`, 2026-11-12T05:31Z) |
| 3 | `dlc01` warm | `Moderate_01_warm` deep `0.0870 0.2464 0.4203` | needed (live read is enough) |
| 4 | `dlc03` | `DLC03_01` deep `0.0902 0.1569 0.2235`, `ViewDepth 6.2` | needed (live read is enough) |
| 5 | `dlc12` / `eoy21` / `scenario04` | `south_america_caribic_01` — confirmed (0.0038 deep / 0.0066 shallow) | **captured** (`frame100367`) |

The RenderDoc capture route is **blocked in this install as measured 2026-11-11 23:29**: `renderdoccmd
capture` on `Anno1800.exe` "finishes" in 2.4 s (the exe hands off to the launcher), launching through
Steam works, and the documented `renderdoc.dll` + `engine.ini`
(`RenderEngine.LoadRenderDocDLL = true`) setup is **absent** — no `renderdoc.dll` in `Bin\Win64`, no
`engine.ini` anywhere the game could read. What works without RenderDoc is a read-only live read of
`CAmbientSettings` (`tools\annore\live_read.py`), which prints the water state the engine will hand to
the shader:

```
CAmbientSettings 0x…   doc no shipped match
  wave amp 0.5 chop 1 size 850 damping 0.3 seed 13 viewdepth 12
  +0xB54 deep    ( 0.020000, 0.050000, 0.080000)     <- menu default, not a region
  +0xB60 shallow ( 0.000000, 0.770000, 0.820000)
```

`data\collect-live-water.py` wraps that into one CSV row per call (document, deep, shallow,
`ViewDepth`, waves, light, pid, time), so the five profiles can be collected **without** a capture,
one loaded save at a time, and each row is the engine's own value rather than the document's. The
capture remains the only way to get the FFT/pass constants; the live read gives the colours and wave
settings. Then the check that closes the loop: `cbWater`'s deep/shallow in the capture must equal the
live row; if it does not, the region was not the one assumed.

**Lake rule**, **coastlines** and the **island `WaterFlow` lane** remain the three open items in this
document: the first needs a capture that shows a lake, the second an engine template that carries a
coastline mesh (none found), the third an upload of the same grid `cWaterInfoMap` already uses.
