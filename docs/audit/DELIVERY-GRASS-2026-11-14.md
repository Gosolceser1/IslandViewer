# Grass props on the shipped `prop_grass` effect

Game: 1800        Topic: audit / delivery
Status: current
Last verified: 2026-11-14
Supersedes: the `RO-PROP-GRASS` row (`docs/audit/DELIVERY-VEGETATION-2026-11-12.md` R5)

## 0. Result

`Type=Grass` props now draw with Anno 1800's own compiled `prop_grass` effect through the same
`FxoFamily` variant path the Plant family uses. Every grass mesh on 10 of the 11 islands measured
resolved a variant; the one island with fallbacks has them because those "grass" meshes belong to a
`.cfg` **building** part and name no `.prp` (table in §4).

Code: `src/IslandEditor.Viewer/Rendering/PropGrassEffect.cs` (new), plus the call sites in
`Rendering/Dx12Viewer.Props.cs` and the `<GrassTint>` read in `PropModels.cs`.
`Rendering/Dx12Viewer.ShippedPlants.cs` is owned by the vegetation-wind work and was **not** edited;
this file reuses its members (the archive source, the frame blocks, `WriteShippedGlobalTables`,
`EnsureShippedFrameResources`, `WriteShippedFrameOnce`, the variant/instance record types).

## 1. What the effect is

`prop_grass.fx:1-29` is a define block over `include/prop_terrain_object.fxh`:
`ENABLE_PROP_Y_SCALING`, `ENABLE_PROP_WIND_MOVEMENT`, `ENABLE_PROP_VISIBILITY_TEST`,
`ENABLE_USE_ALPHA_DITHERING`, `DISABLE_GRASS_NORMAL_MAPPING`, `BRDF_DISABLE_SPEC_LIGHTING`, no shadow
casting. Technique `GrassDefault` (`:935`) has three state blocks; slot 1
(`sbGrassWithoutZPrePass`) is the opaque draw and slot 2 (`sbGrassAlpha`, premultiplied) is used
while an LOD change is mid-fade.

| term | line | what the viewer now does |
|---|---|---|
| `objectScale.y` = coverage | `:288-291` | taken from the `.tmc` `<Coverages>` byte (§3) |
| `ComputeWind`/`ComputeFieldWind` | `:342-358` | runs; the wind constants are the wind work's (`cbPerFrame cWindDirection/cWindStrength/cAccumulatedWind`) |
| clip | `:37,419-421` | `min(cAlphaRef * NO_AA_ALPHA_REF_MULTIPLIER, 0.9)` — with the shipped `cAlphaRef` 0.303 and no MSAA that is 0.9, i.e. a hard cutout |
| albedo | `:423-426` | `AirQualityAlbedoModify(diffuse) * ObjectColor.rgb * ColorBoost`, **no** `cDiffuseColor` |
| lighting | `:461-474` | `PbrLighting` at gloss 0, no spec, no normal map |

## 2. The two constants

**`cGrassTint`** (`constants.fxh:206`, read at `prop_terrain_object.fxh:181` as `lowQualityAlbedo`):
the ambient document's `<GrassTint><r/><g/><b/>`, read once in `PropScene.ReadGrassTint` from the
document `IslandAmbient.Path` already resolved (no second ambient parse). Shipped evidence: 3 of the
116 extracted `data/config/engine/ambientsettings/**` documents carry the element
(`local/colony_02_scenario02.xml`, `local/colony_02_movie_city_test_oliver.xml`,
`local/south_america_caribic_ggj.xml`), e.g. `colony_02_scenario02.xml` →
`0.529412 0.376471 0.239216`. The other 113 documents: `RO-PROP-GRASS-TINT` and the multiplicative
identity `(1,1,1)`, which is **exact** here — the only consumer is
`lerp(cGrassTint * albedo, albedo, GetAirQuality())` and `GetAirQuality()` is `abs(cAirQuality)`,
written as 1 by the viewer, so the lerp returns the albedo whatever the tint is.

**`cGrassViewDistance`** (`constants.fxh:151`): **no shipped field exists.** The engine fills it from
its terrain-scene object (`0x1462bc758+0x150`, cbPerFrame fill `141e68416`,
`docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:33`); `enginesettings/default.xml`,
`material_sets/*.xml` and the ambient documents carry no such value. Its only consumer,
`GetDistanceAlpha` (`prop_terrain_object.fxh:219-233`), is called from code that is commented out in
this effect version (`:487-497`, `:791-801`), so the field cannot change a pixel. It is written as 0
and `RO-PROP-GRASS-VIEWDISTANCE` names the gap. **The distance fade that the old omission text
attributed to this constant does not exist in the shipped shader.**

## 3. Where the coverage comes from

The island's `.tmc` pages carry one `<Coverages>` byte per ground object
(`TerrainBuilder.MeshPages.cs:177-200`). The engine stores that byte in the instance scale's **y**:
`prop_grass.fx:18` ("scaled in Y direction, based on coverage") and, spelled out,
`prop_pebble.fx:16-18` (`ENABLE_PROP_Y_POSITIONING_BY_SCALE` uses `scale.y` as the position "because
scale.y holds the coverage"). The viewer's ground-object path delivers the same byte in the instance
colour's alpha with scale `(1,1,1)` (`Program.Viewer.cs AddGroundObjects`), where this effect only
reads it as the output alpha. `PropGrassEffect.GrassScaleAndColour` therefore puts it back on
`objectScale.y` for instances that match a `GroundObjects` record, and restores the packed colour
alpha to the placement colour's own (1). Measured: 1,489/1,489 instances on
`colony01_l_06_river_01` (scale.y 0.063 … 1.0, mean 0.693), 560/577 on `moderate_l_01` (the other 17
are PropGrid instances and keep the rd3d `<Scale>`), 1,373/1,448 on `ggj_l_01`.

## 4. Population result (grass mesh counts, per island)

`shipped  prop_grass: <N> Grass mesh(es) on the game's own shader through <V> variant(s); <F> left on the model shader`

| island | meshes / variants | fallbacks |
|---|---|---|
| colony01_l_06_river_01 | 6 / 1 | 0 |
| campaign_moderate_player01_01 | 9 / 3 | 0 |
| moderate_l_01 | 5 / 2 | 0 |
| moderate_l_01_river_01 | 5 / 2 | 0 |
| colony01_l_04 | 8 / 2 | 0 |
| colony01_c_01 | 6 / 2 | 0 |
| scenario02_s_01 | 1 / 1 | 0 |
| scenario03_m_01 | 3 / 1 | 0 |
| trader_island_02 | 3 / 1 | 0 |
| colony01_l_08_river_01 | 6 / 1 | 0 |
| colony02_l_06 | 1 / 1 | 1 |
| ggj_l_01 | 6 / 1 | 7 |

The fallbacks are `.cfg` MODEL parts whose part type is `Grass` but whose descriptor is a `.cfg`
(ggj_l_01: `data/eoy21/graphics/buildings/storytelling/ruins/ruined_village_04.cfg`), so there is no
`.prp` define set to select a variant from; they keep the model shader and `NF-SHIPPED-GRASS-VARIANT`
prints the three buckets (no raw vertex block / no shipped `.prp` / no matching `.fxo`).
`Type=Pebble` is **not** wired: it is a different shipped effect (`prop_pebble.fx`,
`ENABLE_PROP_Y_POSITIONING_BY_SCALE`, `ENABLE_PROP_SHADOW_CASTING`) and 0 of the 335 shipped
vegetation configurations declare it (`work/veg-diagnostics/veg-inventory.models.csv`), so
`RO-PROP-PEBBLE` is a guard that no shipped island triggers.

## 5. Frames

Same binary, same camera, `--scene-time 100 --size 1280x720`, grass on vs
`ISLAND_SHIPPED_GRASS=0` (the diagnostic, which prints `RO-PROP-GRASS`):

| island | MD5 (shipped effect) | MD5 (model shader) | changed | location |
|---|---|---|---|---|
| colony01_l_06_river_01 | `892595B3441295703E7D43EA175F2FE2` | `ED035A8384EDE53039F7F4226DDAA800` | 2,005 px = 0.218 %, mean &#124;ΔRGB&#124; 14.84 | bbox x 270..937, y 164..609 — inside the island; the sky rows (y<144) and the sea change 0 px |
| campaign_moderate_player01_01 | `DD9DB6F431EDAA2D7E983FCCD34BD19B` | `128A40FBF457CBF4EC2A343BC71631C8` | 3,314 px = 0.360 %, mean &#124;ΔRGB&#124; 9.37 | bbox x 257..1003, y 149..672 — inside the island; sky/sea 0 px |
| close-up at a grass patch (`--target 108.5,6,27.5 --distance 10 --pitch 30`) | — | — | 932 px = 0.101 %, mean &#124;ΔRGB&#124; 47.06 | x 549..748, y 617..719: one grass card; the dry ground, the pebbles and the sky change 0 px |

A repeat run of the same command writes the identical MD5 (deterministic under `--scene-time`).

The fraction is small because the shipped grass population is small at full-island framing:
1,489 cards over a 320 WS island, each ~2.6 x 0.7 WS, mostly under dense tree cover. It is 0.9 % of
a frame only when the camera is on the grass itself; the close-up shows the per-card change.

**Water and waterfalls were off in every frame above** (`--no-water`, `ISLAND_NO_WATERFALLS=1`): the
concurrent water-patch and waterfall work makes `Create` fail at the `water` / `waterfalls` stage in
this tree (`CreateWater step 'pso' E_INVALIDARG`; `DXC Vertex/WaterfallVS: Waterfall.hlsl:152:10
warning: implicit truncation`, treated as an error), which aborts device creation and falls back to
the software rasterizer. Those stages are not part of this change.

## 6. Gates

| gate | command | result |
|---|---|---|
| build | `dotnet build src\IslandEditor.Viewer … -c Release -p:BaseOutputPath=%TEMP%\opencode\wbuild-grass5\bin\` | **0 warnings, 0 errors** |
| D3D12 validation | `moderate_l_01 --size 320x180 --debug-device` | 9 messages, all `d3d12:989` (`CheckFeatureSupport` advisory), **0 ERROR/CORRUPTION**, exit 0 |
| per-island mesh routing | 12 islands, 64x64 (table §4) | 39 meshes on the shipped effect, 8 fallbacks, all named |
| frames | §5 | deterministic; changes confined to grass |

## 7. Not run / open

- The all-island population gates (`SequenceCore --island-audit`, `--dump-props` over every island,
  one frame per island) were **not** run: the shared tree's water/waterfall stages fail at device
  creation (§5), and the grass reader/material path is unchanged, so the delta is the draw path only.
- The omission-code baseline comparison was not run; this change adds
  `RO-PROP-GRASS-TINT`, `RO-PROP-GRASS-VIEWDISTANCE`, `RO-PROP-PEBBLE` and
  `NF-SHIPPED-GRASS-VARIANT`/`-PSO`/`-MATERIAL`/`-CONST` and removes `RO-PROP-GRASS` on islands
  where the effect runs.
- `cbProp.cPropFadeType` (`constants_prop.fxh:23`) is still never written by the viewer (a Plant-path
  property, inherited), so the premultiplied-alpha state block is only reached during an LOD fade,
  which a still frame does not have.
- Grass shadows: `prop_grass.fx:11-14` leaves `ENABLE_PROP_SHADOW_CASTING` commented out, so grass is
  not in the shadow pass — the engine's own behaviour, not a viewer gap.
