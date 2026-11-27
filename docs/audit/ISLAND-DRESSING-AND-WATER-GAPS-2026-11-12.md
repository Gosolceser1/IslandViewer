# Island dressing and water: what is missing, with the shipped source of each item

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Game: Anno 1800. Two questions answered here:

1. why the terrain's grass/bushes and the animals are not on an unsettled island;
2. every water effect the shipped shaders run, and which of them this viewer has.

All counts below are from `moderate_l_01` (`--dump-props`, `%TEMP%\opencode\props\dump.log`) and the
island dump (`%TEMP%\opencode\idump\moderate_l_01`).

---

## 1. The grass that comes with the terrain is a scatter, not placements

`rd3d.data` carries the prop palette and the placed props:

- `PropGrid/FileNames/None`: **71** `.prp` files (rocks, pebbles, bushes, `grass_moderate_03`,
  `grass_moderate_05`, dead trees, ...).
- `PropGrid/Instances/None`: **17,213** placed instances (Index/Position/Rotation/Scale), and the
  viewer draws all of them (`props    PropGrid 71 prop file(s), 71 descriptor(s), 71 .rdm
  mesh(es), 17,213 instance(s)`).

Of those 17,213 placements only **17 are grass**: `grass_moderate_03` 7, `grass_moderate_05` 10
(`work/veg-diagnostics/veg-inventory.csv`, island `moderate_l_01`: Plant 52 props / 16,904 instances,
Grass 2 props / 17 instances). The dense grass and bush layer the game shows is **not placed** in the
island document at all. It is generated at load by the vegetation prop set:

- `data/config/engine/prop_sets/prop_sets.xml`, set **Moderate**: 3 sections, **23 props**,
  15 `<GroundTypes>` entries (the viewer reads and reports this:
  `props    vegetation set 'Moderate' ... 3 section(s), 23 prop(s), 15 <GroundTypes> entr(ies)`);
- executed by `data/shaders/fx/prop_generate.fx` `csPropGenerateExecute:274-455`:
  - a hexagonal candidate lattice per chunk (`cHexagonOffset`, `cCircleRadius`, `cCircleCount`:289-313);
  - a density MRT built from the chunk's static prop objects, one gradient blob per object, summed
    and blurred (`vsPropDensity`/`psPropDensity`:102-139, `PropDensityBlurH/V`:497-525);
  - a `ThresholdMin`/`ThresholdMax` band test (the `VegetateThreshold` pair when
    `SampleVegetateMask > 0.7`:339-348; `cTerrainVegetateMask` = `include/functions_terrain.fxh:196-201`);
  - rejection under water (:362) and above a 35-degree slope difference over the section `Radius` (:383-390);
  - a dominant-terrain-material lookup whose `GroundType` selects the prop (:403-445).

The viewer prints this as one omission (`RO-PROPS`, see the dump log) and does not scatter, which is
exactly the missing grass/bushes. What is **not** in any island file is the CPU side that fills
`cbPropGenerate`: `cHexagonOffset`, `cCircleRadius`, `cCircleCount`, `cMatIDBlockSize`, the density
MRT's size and contents, and the `ThresholdMin/Max` scaling. Those come from `CPropManager`
(constructor `0x141e8e870`, `cbPropGenerate` bound in `FUN_141e90610` at `0x141e910f4`; that function
resolves the shader resources by name, e.g. `cRWPropVisibilityTexR` at `0x14520bbc8`). The per-instance
pick by `Probability`, the scale in `[MinScaleFactor, MaxScaleFactor]`, the rotation and the instance
colour are chosen after the pass, in code not located yet.

Status: **mechanism known, runtime inputs unrecovered**. Nothing here is guessed: either recover the
`CPropManager` fields and `cbPropGenerate` fill, or leave the scatter off and keep the omission.

## 2. Animals and birds

- `gamedata.data` contains **3 herd objects** on this island, and the viewer names them:
  ```
  1003248: asset is editor-only (Mesh/OnlyVisibleInEditor = 1, template Herd, name 'Herd Goat')
  1000938: asset is editor-only (Mesh/OnlyVisibleInEditor = 1, template Herd, name 'Herd Deer')
  1003224: asset is editor-only (Mesh/OnlyVisibleInEditor = 1, template Herd, name 'Herd Bear')
  ```
  The object nodes carry `<Herd><AnimalCount>2..4</AnimalCount></Herd>` and an empty `<Mesh>` block:
  the island ships a **marker**, not the animals. The assets also contain `AnimalBase 3` records, so
  the animal models exist, but the count/positions/radius are spawned at run time around the marker.
  The viewer skips the markers and prints why; drawing an animal at the marker would invent the
  spawn rule.
- **Birds are not in the island document at all** (no `Bird`/`Seagull`/`flock` record in
  `gamedata.data`, `rd3d.data`, or the 71 PropGrid props). They are ambient (sound + particles):
  the island's `AmbientMoodProvider`/`AudioSpots` records and the effect system. The viewer has no
  audio path (`RO-AUDIO`), and the bird flocks are class 9 (engine-generated), not shipped meshes.

Status: animals = runtime spawn from `Herd` + `AnimalBase` (rule not recovered); birds = class 9.

---

## 3. Water: every effect in the shipped shaders and its state in the viewer

`data/shaders/fx/water_ocean.fx` (ocean, `vsWaterFFT`/`psWaterFFT`):

| # | effect | shipped source | viewer |
|---|---|---|---|
| 1 | large-wave FFT displacement + height | `functions_water.fxh:67-82`, `water_ocean.fx:147-160` | run: shipped compute chain; `WaterInfo` depth was 0 outside the island footprint and is now 1 (deep), so `wavesLarge` is no longer multiplied by 0 |
| 2 | small-wave volumes (2 DDS) | `:870-877` | run |
| 3 | perlin far field | `:139-143`, `:260-268` | run (`cUVBase` 0, printed) |
| 4 | gradient normals, auto-mip | `:248-251` | run |
| 5 | detail normals at 6x, fade 96 m | `:286-309` | run |
| 6 | physical waves + normals + foam masks | `water_physical_waves.fx`, `:317-331` | **run 2026-11-12** (`cPhysicalWavesMap0/1` are a second simulation) |
| 7 | turbulence/roughness | `:271-281` | **run 2026-11-12** (from the surf height; the flow map is still missing) |
| 8 | sky reflection | `:365` `cSkyRenderTarget` | run (analytic scattering; sun disc omitted) |
| 9 | fake cloud reflection | `:368-400` (`cNoiseTex2`) | **run 2026-11-12** (noise01_0.dds at t52) |
| 10 | planar reflection map | `:413-429` (`RT_REFLECTION_MAP_COLOR`) | **missing** (terrain only, not bound) |
| 11 | refraction | `:476-521` | **run 2026-11-12** (`cColorBufferCopy` at t57, the shipped shifted UV and its fallback) |
| 12 | caustics | `:511-513` | **run 2026-11-12** (`WaterCaustics.hlsl`, region `<CausticsIntensity>`); magnitude measured, see the water spec §8 |
| 13 | absorption / LightDepth / shallow colour | `:515-521` | run |
| 14 | double-refracted light at crests | `:532-581` | **run 2026-11-12** |
| 15 | painted foam (WaterInfos.a + foam + noise + flow) | `:586-660` | run |
| 16 | dynamic wave/whitecap/physical foam | `:640-660` | **run 2026-11-12** (1 and 6 are both live) |
| 17 | sun/moon spot, pow 350/4000 | `:663-673` | run (re-enabled) |
| 18 | water shadow `psShadow2Obj(8,10)` | `:432-437` | run (10 taps) |
| 19 | underwater height adjustment | `:115-126` | identity in every capture (null SRV) |
| 20 | blurred prop visibility | `:107-113` | **found 2026-11-13**: a real pass — `RTT_PROP_VISIBILITY_MAP_BLURRED` (RTT 20, `R8G8B8A8`, island WorldSize × WorldSize, one texel per terrain cell), `prop_visibility.fx` `psPropVisibilityBlur` (3×3 Gaussian, weights 0.05/0.11/0.22), channels R hide / G remove / B delete / A blocking, water samples `.a` (`docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATER-MISSING-PRODUCERS §1)) — **not yet ported** |
| 21 | shore transparency / blend | `:680-689` | run |

`water_inland_water.fx` (rivers/lakes): colour `:904/919`, small-wave normal `:659`, shore blend `:1033`
run; flow field / directional waves / slow water `:606-720` **missing**; refraction/absorption
`:904-965` **missing**; duckweed/algae `:550-579` **missing**.

`water_effects.fx` (rain ripples, splashes), `model_water.fx` (pond/waterfall models),
`water_cluster_flow.fx`, `water_reflection.fx` (the 3-mip reflection pass), the waterfall particle sets
(`effects/water/waterfall_*.cfg`, `.rdp`), and the water decals (`prop_water_decal`) are **not
implemented**.

### Why the sea still looks flat and calm

The surface is **one flat quad**. The engine's water is a cascade of tessellated patches whose
**vertices** are displaced (`vsWaterFFT:83-226`, 14 patches, 4 LODs), so a wave changes the silhouette
and the reflection angle. In the viewer the displacement only moves the *shaded point along the eye
ray*; with no tessellation there is no geometric swell, and the normals come from the gradient maps
(currently the large-wave set was disabled by the `WaterInfo` 0, now fixed).

The next three items that would visibly change that, in shipped order: (6) physical waves,
(9)+(10) fake-cloud and planar reflection, (14) crest scatter; plus the tessellated patch grid for 1.
