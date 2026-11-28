# Scale cross-reference — every shipped island

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

What the game data says about prop-instance and game-object scales, measured over the whole
population. Produced by `SequenceCore --scale-audit`.

```
SequenceCore --scale-audit "<game>" <csv> [islandFilter]
```

Run:

```powershell
.\src\IslandEditor.Sequence\bin\Release\net10.0\SequenceCore.exe --scale-audit `
  "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" `
  "$env:TEMP\opencode\scaleaudit\SCALE-CROSSREF-2026-11-07.csv"
```

Result: **301/301 islands audited, 0 failed** — 300 playable islands plus the
`data/sessions/_benchmark/islands/benchmark_island` fixture, which is audited and reported
(`ws` 320, 13,547 prop instances, scales 0.171–4.194, no absent field). CSV:
`docs/evidence/1800/audit/SCALE-CROSSREF-2026-11-07.csv` (301 rows). Full generated report with every
per-island row: `%TEMP%\opencode\scaleaudit\SCALE-CROSSREF-2026-11-07.md`.

Every number below comes from a shipped field:

| value | shipped source |
|---|---|
| `ws` | `rd3d.data` `Terrain/GridWidth` · `Terrain/UnitScale` |
| prop scale | `rd3d.data` `PropGrid/Instances/None/Scale` (3 × f32 per instance) |
| placement scale | `gamedata.data` `AreaObjectManager/*/objects/*/Mesh/Scale` or `Prop/Scale` |
| mesh extent | `.rdm` `meta+0x1C` / `meta+0x28` (`docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` §4.3) |

## Population

| measure | value |
|---|---|
| islands | 301 (287 carry prop instances, 14 carry none) |
| prop instances | 2,181,668 (6,545,004 scale components) |
| non-finite prop scales | **0** |
| placement objects | 93,195 |
| placements with a shipped scale | 45,813 (137,439 components); 47,382 carry none and use the engine's `Vector3.One` |
| unparsable placement scales | 0 |

## Distributions

All three axes of every finite instance; buckets are half-open `[from, to)`.

| bucket | prop components | placement components |
|---|---:|---:|
| < 0.5 | 182,138 (2.78 %) | 10,778 (7.84 %) |
| 0.5 – 0.9 | 1,557,968 (23.80 %) | 46,947 (34.16 %) |
| 0.9 – 1.1 | 1,854,153 (28.33 %) | 37,327 (27.16 %) |
| 1.1 – 2 | 2,925,535 (44.70 %) | 32,405 (23.58 %) |
| 2 – 4 | 24,246 (0.37 %) | 7,657 (5.57 %) |
| ≥ 4 | 964 (0.01 %) | 2,325 (1.69 %) |

- prop scale range over the population: **−0.1360 … 36.3979**, mean **1.0915**
- 96.83 % of prop components and 84.9 % of placement components lie in `[0.5, 2.0]`
- **0 of 287** prop-carrying islands have every instance at unit scale: the prop grid is
  randomised per instance everywhere. On `moderate_l_01` 17,103 of 17,213 instances have a
  distinct scale triple; the population has 2,181,668 instances and no island is uniform.
- **280 of 287** prop-carrying islands have at least one prop scale outside `[0.5, 2.0]`.
  Extremes: `colony01_l_04`, `colony01_l_04_river_01`, `colony01_l_06`,
  `colony01_l_06_river_01`, `scenario03_l_04` reach 36.3979 at 320 WS; `colony02_m_02`
  reaches −0.1360 (a mirrored instance); the low end runs to 0.0010
  (`scenario02_l_01`, `scenario02_s_01`). The full 280-row list is in the generated report.

## Does scale correlate with the island frame?

Pearson r over islands, using each island's mean prop scale:

| pair | r | n |
|---|---:|---:|
| prop mean ~ `ws` | **0.1016** | 287 |
| prop mean ~ `gridWidth` | **0.1016** | 287 |
| prop mean ~ `unitScale` | n/a — `UnitScale` is 0.03125 on all 301 islands (constant, so r is undefined) | — |
| placement mean ~ `ws` | **−0.0441** | 261 |
| placement mean ~ `unitScale` | n/a — constant | — |

`ws` is `GridWidth · UnitScale` and `UnitScale` never changes, so `ws` and `gridWidth` are the
same variable up to a constant; the two rows are one measurement, not two.

| ws | islands | prop instances | prop min | prop max | prop mean | placement mean |
|---:|---:|---:|---:|---:|---:|---:|
| 64 | 28 | 2,259 | 0.2750 | 6.136 | 1.0850 | 1.2755 |
| 128 | 105 | 62,097 | −0.1238 | 11.990 | 1.0105 | 1.2097 |
| 192 | 41 | 105,161 | 0.0013 | 11.990 | 0.9954 | 1.2107 |
| 256 | 13 | 19,633 | 0.0188 | 12.458 | 0.9611 | 1.1045 |
| 320 | 82 | 1,223,795 | −0.1360 | 36.398 | 1.0797 | 1.0290 |
| 384 | 29 | 544,694 | 0.0098 | 11.990 | 1.1334 | 1.0632 |
| 768 | 3 | 224,029 | 0.0694 | 19.540 | 1.1336 | 1.5304 |

The mean is 0.96–1.13 at every size class; there is no 2×, 4× or 8× step anywhere.

## Prop world size — bounds × instance scale

The five prop files that occur on the **most islands**, selected by measured occurrence (not by
name): `underwater_plant_02.prp` (253 islands), `underwater_plant_01.prp` (199),
`bush_jungle_01_large.prp` (115), `rock_jungle_17.prp` (115).

**`underwater_plant_02.prp`** — mesh `plant_underwater_moderate_02_lod0.rdm`, extent
`(1.526, 0.710, 1.378)` WS, 133,396 instances on 253 islands, 58,430 distinct scale triples:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 469 | 0.6702 | 0.01047 |
| 128 | 11,276 | 0.6613 | 0.00517 |
| 192 | 11,601 | 0.6674 | 0.00348 |
| 256 | 3,266 | 0.6456 | 0.00252 |
| 320 | 65,839 | 0.6602 | 0.00206 |
| 384 | 37,631 | 0.5932 | 0.00154 |
| 768 | 3,314 | 0.7225 | 0.00094 |

The **absolute** world height is 0.59–0.72 WS at every island size, and the height/ws ratio
halves exactly when ws doubles. Height range 0.014–4.893 WS, 58,412 distinct world heights over
133,396 instances (max/min 344×). The same pattern holds for the other three: `plant_01`
(83,038 instances, mean height 0.98–1.21 WS at every ws class), `bush_jungle_01_large`
(0.20–0.62 WS), `rock_jungle_17` (4.06–17.8 WS, mesh extent 8.15 × 6.30 × 4.22 WS).

**Conclusion of the test:** the scale does *not* normalise the prop to a constant world size —
within one prop the world height varies by 69× to 3,580× depending on the instance — and it does
*not* normalise to the island either: the same prop is the same absolute size in WS on a 64 WS
island and on a 768 WS island. It is per-instance variation around 1.

## Verdict

**There is no missing global factor in the shipped scale data.** The numbers that prove it:

1. The mean prop scale is 0.96–1.13 in every world-size class (64 … 768 WS), r = 0.10 against
   `ws`; the mean placement scale is 1.03–1.53, r = −0.04. A missing constant would show up as
   the same factor at every size, not as a flat 1.0.
2. 96.8 % of prop components and 84.9 % of placement components sit in `[0.5, 2.0]`, centred on
   1.0 — the signature of a randomisation range, not of a unit conversion.
3. The same prop has the same absolute world height on every island size (table above), which is
   what a viewer that multiplies mesh bounds by the instance scale will reproduce.
4. Mesh extents are already in WS: the `.rdm` bounds of `tree_city_cypress_01_lod0` are
   `(−0.2078, −0.0515, −0.2048) … (0.2078, 1.0273, 0.2048)`, read from `meta+0x1C`/`+0x28` and
   identical to `docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` §4.3. A tree is ~1–9 WS tall, i.e. 0.3–2.3 % of a 384 WS
   island (`moderate_l_01`, `ws = 12288 · 0.03125 = 384`).

So a prop that renders oversized in the viewer is not missing a constant from the data: the
data's scale is a per-instance variation around 1.0 applied to WS-space bounds. The audit did
find one concrete reader defect that *does* make placement objects wrong (below); it is not a
global factor, but it is the only place where the shipped scales are read incorrectly.

## The one defect found: hex-form placement scales are decoded big-endian

626 of the 45,813 scaled placements ship their scale as a raw 24-hex-digit FileDB float3 payload
instead of decimal text (e.g. `0000803F0000803F0000803F`). The XML converter writes those bytes
in **file order (little-endian)**, so that payload is `1.0 1.0 1.0`.

`IslandPlacementAssets.TryParseHexFloats` assembles each 8-digit group as a big-endian `uint32`
before `UInt32BitsToSingle`, so it reads the same bytes as `2.35e-41` (printed `0`), and
`67E5A93F…` (1.327) as `2.17e24`. **All 626 hex-form placements decode differently from the bytes
the game ships**; the other 45,187 use decimal text and are unaffected.

Evidence (raw text, both readings):

```
'0000803F0000803F0000803F'  correct (1, 1, 1)          shipped reader (0, 0, 0)
'F135473FEF35473FF135473F'  correct (0.7781668, …)     shipped reader (−8.98e29, …)
'67E5A93F67E5A93F67E5A93F'  correct (1.327313, …)      shipped reader (2.17e24, …)
```

`moderate_3rdparty06_01` is the clearest case: the shipped reader gives a placement-scale range
of −8.98e29 … 1.20e9 where the file carries 0.148 … 17.904. This audit decodes the form
little-endian for every number it reports and leaves `TryParseScale` unchanged (changing it
would change `--dump-props` output and the viewer's placement transforms).

## What could not be read / absent

- **No field was absent on any island**: `ws`, `unitScale`, `gridWidth`, `gridHeight` are
  present on all 301 rows, so no CSV cell is `NOT FOUND` in those columns. 40 islands carry no
  placement with a shipped scale at all (mostly decorative islands with 0–22 objects); their
  `placementScaleMin/Max` are `NOT FOUND`, not `0`.
- **14 islands carry no prop instances** (`propInstances = 0`, so their prop columns are
  `NOT FOUND`): `colony03_d_02/04/06/07/09/10/11/12/14/15`, `scenario02_blocker_01`,
  `colony01_dggj_03/05/07`.
- **Non-finite prop scales: 0** across all 2,181,668 instances. `IslandPropInstance`'s comment
  says three shipped islands carry non-finite scales; this install's data does not reproduce
  that (the claim was not re-checked for rotations, which this audit does not read).
- The audit reads the prop grid through `IslandSceneLoader.ReadPropGrid`, which exposes the
  largest prefix the parallel arrays support. A short array (one transform array ending before
  the others) would therefore be invisible here; it was not measured, and the per-island CSV
  counts what that reader exposes.
- Mesh extents come from `meta+0x1C`/`+0x28` only; vertices were not decoded (the `.rdm` vertex
  decode is the viewer's, and `docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` §4.3 already validates the bounds against
  them for 98 meshes).
