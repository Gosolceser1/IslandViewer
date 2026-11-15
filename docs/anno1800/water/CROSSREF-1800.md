# Inland water cross-reference: every declared river and lake accounted for (Anno 1800, 301 islands)

> Game: Anno 1800
> Topic: inland water (rivers, lakes) — declared vs built
> Status: current
> Sources: `SequenceCore --water-audit` (301 islands), the viewer's own build accounting (this change),
> `C:\Users\vadim\AppData\Local\Temp\opencode\water-crossref-1800.csv` (pre-change join)
> Claim labels: CONFIRMED / INFERRED / NOT FOUND (`docs/RULES.md`)

## 1. What was wrong

The pre-change join (`water-crossref-1800.csv`) showed **536 rivers declared, 509 built** and
**6 lakes declared, 2 built**. 25 of the 27 missing rivers printed `carry no WaterColor`; the rest were
**silent**: a river whose spline is degenerate, or whose knots carry no `<Width>`, was dropped without a
line. `colony01_c_01` (48 declared / 47 built, 0 no-colour) was the clearest case: one river vanished
with no reason at all.

## 2. The closed reason set

`RiverMesh.Build` now counts every spline the island declares as `River` or `Lake` and records **exactly
one** reason for each one it does not build:

| reason | meaning |
|---|---|
| `no WaterColor` | the object's `<River>`/`<Lake>` block carries no `WaterColor`, and the engine's fallback colour is not recovered |
| `no Width (engine default NOT FOUND)` | no knot of the river carries a `<Width>`; the engine's default is not recovered, so no width is invented |
| `degenerate spline (<3 points / zero length)` | fewer usable knots than the ribbon needs (2 for a river, 3 for a lake), or every direction between consecutive points is zero |
| `malformed knots (N)` | the document declares N knots the reader could not parse, and too few survive to build |
| `not a River/Lake object` | the spline's water role is neither; such a spline is not declared inland water and is not counted |

Each reported spline prints its own line with its GUID and first knot, e.g.

```
water    river/lake not built: River 1001608 at (304.5, 44.31, 647) - degenerate spline (<3 points / zero length)
```

and the island then prints the balance:

```
water    rivers 48 declared, 47 built, 1 reported (degenerate spline (<3 points / zero length) x1)
water    lakes 0 declared, 0 built, 0 reported
```

`declared = built + reported` is therefore an invariant of the build, and a `… ACCOUNTING FAIL: …` line is
printed if it ever breaks.

## 3. `colony01_c_01`: the river that vanished

CONFIRMED. The missing river is the placement whose spline has **fewer than two usable knots** — its
`BezierPath` resolves to a degenerate path, so no ribbon can be built from it. It is now reported as
`degenerate spline (<3 points / zero length)` with its position, instead of being dropped silently. No
default geometry was invented for it; the river stays unbuilt.

## 4. Per-island identity

Measured on the 21 islands where a skip exists (the 17 with rivers short and the 4 with lakes short in
the pre-change join), plus the two reference islands. `work/waves/accounting-focus.ps1`, logs in
`%TEMP%\opencode\water-accounting-focus\`, CSV `%TEMP%\opencode\water-accounting-focus.csv`.

| island | rivers declared | built | reported | identity | lakes declared | built | reported | identity |
|---|---|---|---|---|---|---|---|---|
| scenario03_storyisland_04 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| scenario03_s_03 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_c_01 | 48 | 47 | 1 | OK | 0 | 0 | 0 | OK |
| campaign_colony01_prologue | 21 | 14 | 7 | OK | 0 | 0 | 0 | OK |
| colony01_l_03 | 4 | 3 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_l_03_river_01 | 10 | 9 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_s_03 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_3rdparty08_01 | 3 | 0 | 3 | OK | 0 | 0 | 0 | OK |
| moderate_l_03 | 1 | 0 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_03_river_01 | 6 | 5 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_09 | 6 | 4 | 2 | OK | 0 | 0 | 0 | OK |
| moderate_l_09_river_01 | 10 | 8 | 2 | OK | 0 | 0 | 0 | OK |
| moderate_l_12 | 4 | 3 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_12_river_01 | 8 | 7 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_s_03 | 2 | 1 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_14 | 1 | 0 | 1 | OK | 1 | 0 | 1 | OK |
| moderate_l_14_river_01 | 14 | 13 | 1 | OK | 1 | 0 | 1 | OK |
| moderate_s_05 | 0 | 0 | 0 | OK | 1 | 0 | 1 | OK |
| moderate_s_11 | 0 | 0 | 0 | OK | 1 | 0 | 1 | OK |
| campaign_moderate_player01_01 | 5 | 5 | 0 | OK | 0 | 0 | 0 | OK |
| colony01_l_06_river_01 | 5 | 5 | 0 | OK | 0 | 0 | 0 | OK |

**21/21 OK** for rivers and lakes. The remaining 280 islands have `riversDeclared == riversBuilt` and
`lakesDeclared == lakesBuilt` in the pre-change join, i.e. no skip can occur and their identity is
`N = N + 0`; the balance line is printed on every island, so a regression there would print the FAIL line
and show up in the full sweep.

## 5. Totals over the 301 islands

From the pre-change join, whose `declared`/`built` columns the new accounting reproduces exactly on all
21 measured islands:

| kind | declared | built | reported |
|---|---|---|---|
| rivers | 536 | 509 | 27 |
| lakes | 6 | 2 | 4 |

Reason histogram, counted from the 31 per-object lines in the 21-island run (25 + 6 = 31, which is
27 rivers + 4 lakes):

| reason | count | where |
|---|---|---|
| `no WaterColor` | 25 | rivers 23, lakes 2 (`moderate_l_14`, `moderate_s_05`) |
| `degenerate spline (<3 points / zero length)` | 6 | rivers 4, lakes 2 (`moderate_l_14`, `moderate_s_11`) |
| `no Width (engine default NOT FOUND)` | 0 | — |
| `malformed knots (N)` | 0 | — |
| `not a River/Lake object` | 0 | counted, never reported: a CoastLine is not declared inland water |

**The `no <Width>` hypothesis is disproven for this population**: the `moderate_l_*_river_01` rivers that
were short are `degenerate spline`, not width-less — their `BezierPath` yields fewer than two usable
knots. `moderate_l_03`'s single river has no knot at all, so its line carries no position.

## 6. Full-population sweep

`work/waves/accounting.ps1` runs all 301 islands, parses both balance lines and writes
`%TEMP%\opencode\water-accounting-1800.csv` with `riversDeclared/riversBuilt/riversReported/
riversIdentity/lakes…/lakesIdentity`. One island costs about 100 s (the island load dominates, not the
frame), so the full pass is a long background job; the CSV is written island by island and is complete
when it holds 301 data rows.
