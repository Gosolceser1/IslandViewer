# cbScattering in the viewer: the four producers, and the frame they produce

Status of the port of `docs/anno1800/engine/SCATTERING-PRODUCERS.md` §2-§5 into the viewer, with the
A/B frames that came out of it. Measured 2026-11-14 on `colony01_l_06_river_01` 1280x720,
`--scene-time 100 --warmup 1` (ambient `south_america_caribic_01`, session clock t = 0.4375,
camera near 5.339626, far 1898.164).

## 1. What the viewer uploads now

| dword | viewer value | source |
|---|---|---|
| `+0x2c` intensity | `(1 - state+0x7f0 * 0) * (DiffuseGraph(t).a * <ScatteringIntensityVariance>)` = **1.393296** (t = 0.4375) / **1.400729** at the document's own `<Time>` 0.447917 | `0x141da34a3`; graph slot per §6.1 |
| `+0x50..0x58` falloff | `max(ScatteringStartGraph(t).a * <ScatteringFallOffVariance>, 0.01) * (1, 0.9, 0.75)` = **(0.595470, 0.535923, 0.446602)** / **(0.602122, 0.541910, 0.451592)** at 0.447917 | `0x141da34ab/b3/bb` |
| `+0x5c` start | `near + trunc(trunc(50 * (1 - clamp)) * <SlopeScatteringFactor>)` = 5.339626 + 50 = **55.33963** (clamp 0: `<Rain>`/`<Snow>` 0, weather singleton NOT FOUND → 0) | `0x141da3315..0x141da34ca` |
| `+0x60` factor | `1 / (far - start - 5)` = 1/(1898.164 - 55.33963 - 5) = **5.441218e-4** | `0x141da3361..0x141da34d3` |

Cross-check of the two graph inputs with `tools/annore/ambient_graph_eval.py` on the shipped
`global/south_america_caribic.xml` at t = 0.4375: `DiffuseGraph a = 2.322160` (× 0.6 = 1.393296),
`ScatteringStartGraph a = 0.297735` (× 2.0 = 0.595470). The viewer's numbers match the tool exactly;
the difference from §8's table is the evaluation time (the session clock 0.4375 vs the document
`<Time>` 0.447917), not the formula.

## 2. What stays INFERRED / NOT FOUND

* The **state → `<Atmosphere>` pairing** (`state+0x7f0/+0x7fc/+0x804/+0xba4/+0xbac` = the shipped
  keys) is the §6.1 `+0xa0` offset correspondence, INFERRED. Printed as `RenderOmission`.
* **`cbScattering+0x68`** (§4/§7) — no store anywhere; uploaded 0, printed. Intensity therefore
  reduces to `state+0x7fc`.
* The **weather singleton** `*(0x1462bc7c8)+0x8/+0xc` — NOT FOUND; 0 added to `<Rain>`/`<Snow>`.
* The **render-context pair** `*(0x1462d7748+0x304) bit 10 AND NOT *(0x1462d7748+0x308) bit 10`
  (`0x141da3342..0x141da335b`): not recovered. The viewer takes the COMPUTED arm; one live frame read
  in the opposite state (`ENGINE-ATMOSPHERE-IMPL.md` §8, factor 0). `ISLAND_SCATTERING_LIVE_START=1`
  selects `start = far` (factor 0) for the A/B.
* `camera+0x140/+0x144` = near/far: INFERRED in the doc, and in the viewer they are the viewer's own
  projection near/far, which is the same quantity.

## 3. Frame evidence (MD5, 1280x720, `colony01_l_06_river_01`)

Two measurement sets. Set A is a single build (`03:0x`), so its arms differ only in the uploaded
values; set B is the final tree after a concurrent `Waterfall.hlsl` edit by another agent landed.

**Set A - one build, the four arms**

| arm | MD5 |
|---|---|
| before this change (`1/far` + `graph*variance` + `start` 0.069) | `B8AEE6CD60A85129BC5D0A90CDF57F86` |
| **new, binary column (default)** | `CB91E68EF6E3D83579E32C408D2D20FB` |
| new, by-name column (`ISLAND_SCATTERING_BYNAME=1`) | `F142213B265EC58DE8E0E3940657F9D4` |
| new, `start = far` / factor 0 (`ISLAND_SCATTERING_LIVE_START=1`) | `2CABB6A0C318FE38FBFADA9FF9927111` |
| new, water `ApplyScattering` bypassed (temporary build) | `857EEF03C856D8A3FA9D1688928142C3` |

**Set B - the final tree**

| arm | MD5 |
|---|---|
| **water `ApplyScattering` active (default)** | `C2C5A8BF2FF601B598A65CEAF3423ADC` |
| water `ApplyScattering` bypassed (temporary build) | `FA10A29FC5E30920987A390259912BAA` |
| `ISLAND_NO_WATER_REFLECTION=1` | `961720C5982C94840BDDFBD691A76CD3` (set A) |

* **The water term is no longer a no-op**: set B differs in 689,656 px (74.83 %), max channel delta
  64, from row 0 to row 719 (the sea fills the frame at this camera, so there is no "shore only" band:
  the delta is +55..57 on the far sea, +43 mid-sea, +38 at the nearest water sampled). Two land
  patches (forest centre, south ridge) are byte-identical between the arms (0.0 / -0.1), so the
  difference is the water surface alone. With `factor` forced to 0 the same block is byte-identical
  to the old water (0 delta, set A), which is the §4.8 result and confirms the old values were why it
  did nothing.
* **The sky is untouched**: at `--pitch 0.20` (sky visible) the binary and by-name arms differ in
  rows 274..719 only; rows 0..269 (the sky) are bit-identical. The sky pass evaluates
  `ComputeSkyAndSunColor` with `scatteringDepth = (1,1,1)` and reads none of these four dwords.
* **Terrain does change, and the binary column changes it a lot**: island patches go from
  (63.5, 73.9, 59.7) to (66.3, 83.9, 88.7), i.e. +29 blue, because the transmission at the island's
  ~500 world units is 0.52 (48 % of the surface replaced by the horizon inscattering). The by-name
  column moves the same patches by -1..-3 only while still adding the sea haze (+25 on the far sea).
  That is the §8 open question, measured: the binary column is what the recovered stores say, the
  by-name column is the one that leaves the land looking like the shipped game. The default follows
  the stores; `ISLAND_SCATTERING_BYNAME=1` is the A/B arm. *Caveat on the before/after pair:* set A's
  first row was rendered before a concurrent `Waterfall.hlsl` edit, so that one pair is not a
  single-variable A/B; the single-variable comparisons are binary vs by-name (same build) and the
  water on/off pair of set B.
* **The sky is untouched**: at `--pitch 0.20` (sky visible) the binary and by-name arms differ in
  rows 274..719 only; rows 0..269 (the sky) are bit-identical. The sky pass evaluates
  `ComputeSkyAndSunColor` with `scatteringDepth = (1,1,1)` and reads none of these four dwords.
* **Terrain does change, and the binary column changes it a lot**: island patches go from
  (63.5, 73.9, 59.7) to (66.3, 83.9, 88.7), i.e. +29 blue, because the transmission at the island's
  ~500 world units is 0.52 (48 % of the surface replaced by the horizon inscattering). The by-name
  column moves the same patches by -1..-3 only while still adding the sea haze (+25 on the far sea).
  That is the §8 open question, measured: the binary column is what the recovered stores say, the
  by-name column is the one that leaves the land looking like the shipped game. The default follows
  the stores; `ISLAND_SCATTERING_BYNAME=1` is the A/B arm.

## 4. Stale rows elsewhere

`docs/anno1800/water/ANNO1800-WATER.md` (old DATA) (J5 row), `docs/anno1800/water/WATER-CROSS-REFERENCE.md` (J5 row) and
`docs/anno1800/water/ANNO1800-WATER.md` (old OCEAN §4.8) still say the water's `ApplyScattering` is NOT IMPLEMENTED /
reverted. It is implemented now (`Shaders/Water.hlsl`, `water_ocean.fx:702`,
`functions_scattering.fxh:60-83`/`99-128`) and measured to change the frame. Those files belong to the
water port and were not edited here.
