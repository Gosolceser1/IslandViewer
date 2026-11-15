# Vegetation shading — root cause, fix, and inventory (Anno 1800, 2026-11-12)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Scope: why the viewer's vegetation (trees, bushes, grass) renders over-bright yellow-green / near-white
while terrain, rock and sky look plausible, for **all** vegetation the shipped islands place — not one
tree. Anno 1800 only (the 117 renderer is deferred and shares no conclusion).

Everything below was re-established from the shipped files and the shipped shaders in this session; the
older audit rows were treated as unverified and two of them were wrong (see §7).

## 1. Answer in one paragraph

The vegetation was not over-exposed, and nothing in the texture or colour-space chain was wrong. Every
prop drawn with a **shipped effect** (`prop_plant.fx`, the trees and bushes) had its **sun term
multiplied by exactly 3**, because the viewer never wrote `cbShadow::cCloudShadows` /
`cInvertCloudShadows` and the shipped cloud-shadow formula returns `1 + 1·(1−0)·(2+0) = 3` when that
block is zero (`functions_shadow.fxh:174-184`, applied at `functions_lighting_base.fxh:251` and `:283`).
The viewer's own prop shader (`Shaders/Prop.hlsl`, used by rocks, buildings, and the 12 Plant meshes per
island that have no matching `.fxo`) has no cloud term, so it was never tripled — which is why the same
island showed pale trees next to plausible rock. Two further defects made the colour look worse and the
frames unreproducible: the vegetation vertex wind was driven by the **process wall clock** instead of the
scene clock, and `cEmissiveColor`'s model-effect default (`2,2,2`) was **stored in the material record**
so the Object Info panel showed a value no shipped file carried.

## 2. Root causes, with the line that proves each

| # | finding | evidence (shipped) | where the viewer did it | fix |
|---|---|---|---|---|
| **R1** | **Sun ×3 on every shipped-effect prop.** `cCloudShadows`/`cInvertCloudShadows` came from `cbShadow` and were never written, so the block was zero. `CalculateCloudShadow(0,0) = saturate(AbsPow(0 − saturate(lerp(1,0,0)), (2+0)·0)) = 1`, and `CalculateInverseCloudShadowFac = 1 + 1·(1−0)·(2+0) = 3`. | `functions_shadow.fxh:157-184`; `constants_shadow.fxh:26-30`; used at `functions_lighting_base.fxh:251` (`PerVertexSunIntensity * cLgtDiffuse * diffuseColor * sunAOFactor * shadow`) and `:283` (`directionalResult * invCloudShadowFac`). Data: `data/config/engine/ambientsettings/local/Moderate_01.xml` → `<CloudShadowParams>` x 2, y 1, z 1.025, w 0.2 and `<InvertCloudShadows>0</>`, both present in all 89 ambient documents. | `Dx12Viewer.ShippedPlants.cs::WriteShippedFrame` wrote the whole `cbShadow` block but not these three fields (`cCloudShadows`, `cCloudShadowsDeltas`, `cInvertCloudShadows`), leaving the cleared zeros. | Read `<CloudShadowParams>`/`<InvertCloudShadows>` in `AmbientSettings` (`Environment/AmbientSettings.cs`, `ParseCloudShadows`), carry them on `TerrainMesh.CloudShadowParams/.InvertCloudShadows`, and write them into `cbShadow`. With the shipped values and the unbound cloud texture (noise 0) the factor is **1.0** — the term's own neutral state. Verified: `ISLAND_CLOUD_SHADOW_OFF=1` reproduces the old zeroed block and the pixel diff collapses to exactly the pre-fix frame (§6). |
| **R2** | **Vegetation swayed with the process clock**, so two runs of the same `--scene-time` frame differed (up to 1.4 % of the island's pixels, mean &#124;ΔRGB&#124; 29). `windStrength = cWindStrength + …` is non-zero even with `cWindStrength = 0`, and `trunkDeflection = TRUNK_WIND_DEFLECTION · plantScale.y` is never zero. | `functions.fxh:728-768` (`ComputeWind`), `prop_plant.fx:464-468` (`TRUNK_WIND_DEFLECTION 0.25`, `:37`); `cTimer` is the wind phase. | `Dx12Viewer.ShippedPlants.cs` wrote `cTimer` from `_overlayClock.Elapsed` (wall clock) while the frame is frozen to `--scene-time`. | `cTimer = SceneSeconds` (`_frozenSceneSeconds ?? _sceneClock`). Two runs of `--scene-time 1` now produce the identical frame hash. |
| **R3** | **A viewer default was reported as game data.** `tree_fir_03_var1.prp` declares no `<cEmissiveColor>`; the viewer stored `2,2,2` in `PropMaterial.Emissive`, so Object Info showed `Emissive 2,2,2`. | `model_materials.fxh:277-286` (`cEmissiveColor` default 2.0) — a **model-effect** default; `prop_plant.fx:607` sets `Glow = (0,0,0,0)` and the Plant effect has no glow term at all. | `PropDescriptor.ReadMaterial` did `Color3(...) ?? new Vector3(EmissiveDefault)`; the `.cfg` path did the same. | `PropMaterial.Emissive` is now `Vector3?` (absent stays absent, the panel prints `(none)`); the declared default 2.0 is applied **once**, in `Dx12Viewer.PropEmissiveLinear`, only for a `GLOW_ENABLED` model-family draw, and printed as `RO-PROP`. |
| **R4** | **12 Plant meshes per island are not on the shipped effect** (`NOT FOUND shipped plant variant`), so they shade with the viewer's port. They were the *only* vegetation that looked right before R1 was fixed and are the residual difference after it: 15.0 % of pixels, mean &#124;ΔRGB&#124; 48.7 at 480×270 (the shipped path also moves vertices with wind and runs `PbrLightingPerVertex`, `prop_plant.fx:26-29,540-542`). | `prop_plant.fx` whole file; the variant is selected from the `.cfg`/`.prp` define set (`FxoFamily.Find`). | `Dx12Viewer.ShippedPlants.cs` falls back when no `.fxo` variant matches. | Not a defect of this fix: reported (`NF-SHIPPED-VARIANT`) and quantified. The paths now agree on the sun term, which they did not before. |
| **R5** | **The Grass family is drawn as a model**, not with `prop_grass.fx`: no coverage Y scaling, no `ENABLE_PROP_WIND_MOVEMENT`, no alpha dithering, and `prop_terrain_object.fxh:423` multiplies the albedo by `ObjectColor` **only** (no `cDiffuseColor`), which the model path does apply. 22 of the 335 vegetation material configurations are `Type=Grass`. **Two constants are also never written**, and they are what makes distant grass read as a continuous carpet: `constants.fxh:151 cGrassViewDistance` ("View distance for terrain ground objects (grass/pebbles) in WS units", used at `prop_terrain_object.fxh:229` as `fadeEndDistance = f * cGrassViewDistance`) and `constants.fxh:206 cGrassTint`, used at `prop_terrain_object.fxh:181` as `lowQualityAlbedo` — beyond the fade the grass is drawn as the flat tint, not as textured cards. | `prop_grass.fx:1-29` (defines) → `prop_terrain_object.fxh:411-474`; `constants.fxh:151`, `:206`; `prop_terrain_object.fxh:181`, `:229` | `PropModels.cs` special-cases `Terrain` and `Plant`; every other type takes the model/SimplePBR branch. Nothing in `src\` writes `cGrassTint`/`cGrassViewDistance`. | **Not fixed** — it needs the `prop_grass` effect wired like the plant one, plus the two constants. Reported as `RO-PROP-GRASS`. |
| **R6** | **Minified cut-out foliage trends pale** (the cream speckles on distant trees at 480×270). The tree atlas is `BC7_UNorm 512×512, 10 mips`; its mip-0 mean is sRGB (0.274, 0.293, 0.261) including the flat background, so a 1–3 px tree samples a mip whose RGB is dominated by the background/alpha average. | the shipped DDS chain is used unchanged (no viewer mip rebuild: `docs/audit/READER-DDS-2026-11-10.md` §6). | not a viewer transform — it is the shipped chain. | **Unresolved / observed only**: whether the game shows the same at that size is not established (its LOD and distance-cluster path is not recovered). Left as an observation, not claimed as a defect. |

## 3. What was checked and is *not* the cause (with the line)

| hypothesis | verdict | evidence |
|---|---|---|
| Diffuse colour space double-decoded or skipped | **not a cause** | The prop diffuse uploads as `R8G8B8A8_UNORM` (`Dx12Viewer.Props.cs::UploadPropTexture`), i.e. **no** hardware sRGB decode, and the shaders apply `GammaToLinear` themselves exactly once: `prop_plant.fx:563` (shipped) and `Prop.hlsl:391` (`pow(texel.rgb, 2.2)`), which is `functions.fxh:107-108`. The atlas is `BC7_UNorm` (header read by `--veg-inventory`), not `_SRGB`. |
| `Emissive 2,2,2` adding light | **not a cause for trees** | `PropGlowEnabled` requires `Glow` **and** a model-family type; a `Plant` draw never glows (`prop_plant.fx:607`). The 335 vegetation configurations include only 5 with `GLOW_ENABLED`, and all 5 are `Type=SimplePBR` (the dlc03 snow trees) which *do* author `<cEmissiveColor>2,2,2</>`. R3 was a reporting defect, not a light. |
| `FixBC7GlowArtifacts(normal.b)` adding light to leaves | **not reached** | `toneMap.x` is 0 for a Plant material without `NORMAL_MAP_ENABLED` (`Dx12Viewer.Props.cs::WriteInstanceConstants`), so `normalTex` is never sampled and `glowFactor` stays 0 (`Prop.hlsl:359-390`). The foliage mask is `COLOR0.x` from the `.rdm`, not `normal.b`. |
| `AlphaRef 0.5` / cutout removing too little | **not a cause** | Every Plant configuration authors `<cAlphaRef>` (range 0.085…0.99 across 235 configurations; 0 occurrences of an absent value), and both paths apply the shipped `AlphaTest(diffuse.a · cameraAlpha, cAlphaRef · 0.25)` (`prop_plant.fx:569-573`, `Prop.hlsl:330-347`). |
| Terrain tint missing / white | **not a cause, and the values are shipped** | `UseTerrainTint` = `<cUseTerrainTinting>1</>`, `TerrainTintIntensity` = `<cTerrainTintIntensity>0.5</>`, `BoostTerrainTint` = `<cBoostTerrainTinting>0</>` in `tree_fir_03_var1.prp:31-33`; 175 of 335 configurations are terrain-tinted, intensities 0.4…1.0. The tint sample is `UncompressTintColor` = `GammaToLinear(YCCtoRGB(x) · 2)` (`functions_terrain.fxh:95-126`), whose `k = 2` and `GammaToLinear` exponent are parsed from the shipped text by `TintColorSettings`; the UV is `positionWS.xz · cTerrainSize.zw · cTintUVScale` (`functions_terrain.fxh:145-153`), and the prop pass writes both factors from the island's own atlas. A missing atlas is reported (`propTintParams.w = 0` → the multiply is skipped, `Prop.hlsl:499`). |
| Global exposure / tone map / bloom | **not touched** | `post exposure 0.63, tone map 1, max linear 0.8, white 1.3` from `Moderate_01.xml` are unchanged in the diff, and the terrain-only frame hash is bit-identical before/after (§6). |

## 4. Inventory — the whole population, from the game's own files

`IslandViewer --veg-inventory "<game>" work/veg-diagnostics/veg-inventory.csv` opens `maindata` once and
walks **every** `.a7m` in the index through `IslandSceneLoader` (the renderer's reader), then resolves
each PropGrid prop with `PropScene.ResolveDescriptor`/`ResolveTexture` and `PropDescriptor.Read` — the
same code the render uses, so the inventory describes what is drawn.

| | |
|---|---:|
| islands walked / decoded / failed | **301 / 301 / 0** |
| distinct vegetation material configurations | **335** over **334** descriptors |
| vegetation placements (instances) | **2,082,706** |
| `.prp` rows written (island × prop × material) | 10,749 |
| mesh `NOT FOUND` | **0** |
| diffuse texture `NOT FOUND` | **0** |
| with `<cUseTerrainTinting>` on | 175 |
| with `<GLOW_ENABLED>1</>` | 5 (all `SimplePBR`, all with `<cEmissiveColor>` authored) |
| with a `<cEmissiveColor>` authored | 5 |
| `<cNormalMapEnabled>` / `NORMAL_ENABLED` (Plant) | 2 configurations |

By family: `Plant` 235, `Terrain` 73, `Grass` 22, `SimplePBR` 5.
By region (rows / region): `data` 6,321; `dlc12` 1,357; `scenario03` 1,004; `dlc06` 589; `dlc03` 554;
`dlc01` 370; `eoy21` 219; `scenario02` 217; `scenario04` 118.

Files: `work/veg-diagnostics/veg-inventory.csv` (per island), `work/veg-diagnostics/veg-inventory.models.csv`
(distinct configurations with instances, islands, distinct placement colours, `AdaptTerrainHeight` count).
Per-placement colour: **every** vegetation instance in the corpus carries `Color = (1,1,1,1)`
(`distinctColours = 1` on every row); the `<Colors>` palette a `.prp` authors (2–3 entries on the tree
descriptors) is still not consumed by any pass — `RO-PROP prop-colors`.

## 5. Diagnostics added (kept, documented, printed)

`--debug-veg <mode>` isolates one stage of the chain in the viewer's prop shader (`propAO.w`, which no
shipped term reads). Because a compiled `.fxo` has no diagnostic branch, Plant draws are routed onto
`Shaders/Prop.hlsl` for the run and the log says so. Modes:

| mode | isolates | shipped line it maps to |
|---|---|---|
| `unlit` | the final albedo, no lighting | `prop_plant.fx:563,578,486,611` (albedo chain) |
| `diffuse` | `GammaToLinear(cPropDiffuseTex)` only | `:563` |
| `material` | texture × `<cDiffuseColor>` × placement colour | `:578` |
| `no-tint` | the tint multiply removed | `:473-490` |
| `no-emissive` | the glow term removed | `model_common.fxh:428-430,466,516-528` |
| `ambient` | `EnvIrradiance · cLgtAmbient · ao` only | `functions_pbr_lighting.fxh:74` |
| `direct` | `PI · cLgtDiffuse · N·L · shadow · sunAO` only | `:336`, `functions_lighting_base.fxh:251` |

`ISLAND_CLOUD_SHADOW_OFF=1` reproduces the pre-fix zeroed `cbShadow` block (root cause isolation, printed).

Gallery (after the fix): `work/veg-diagnostics/region-<region>.png` — one 480×270 frame per region
(`data, dlc01, dlc03, dlc06, dlc12, eoy21, scenario02, scenario03, scenario04`), framed on the vegetation
prop that region places most often (camera rule: target = first placement + 8 WS, distance 55 WS, pitch
38° — a viewer diagnostic rule, not game data; the log prints it). `work/veg-diagnostics/stage-fir-<mode>.png`
is the stage series for `tree_fir_03_var1`. Material values per model are in the two CSVs.

## 6. Frame evidence

Island `moderate_l_01_river_01`, 480×270, `--scene-time 1`. Frame hash = MD5 of the decoded RGB bytes,
first 12 hex digits (`tools/framehash.ps1`); pixel diff by `tools/frame-diff.ps1`.

| run | hash | note |
|---|---|---|
| `--no-props`, before and after the change | `93041F9B0132` | **identical**: terrain, water, sky and shadows are untouched |
| with props, **before** | `C4CD05432D42` | one run only: the frame was not reproducible (R2) |
| with props, **after** (two runs) | `4CD7EDA603B7`, `4CD7EDA603B7` | reproducible |
| A/A spread **before** (two runs of the old build) | 1,830 of 129,600 px (1.41 %), mean &#124;ΔRGB&#124; 29.2, max 210 | the vegetation wind (R2) |
| **before → after** | 17,026 of 129,600 px (13.14 %), mean &#124;ΔRGB&#124; 115.9, max 391, bbox x 84…393, y 51…263 | the vegetation lighting (R1) |
| control: `ISLAND_SHIPPED_PLANTS=0`, before and after | `2C085474B7AE` both | the change touches only the shipped-effect path |

Per region, "before" = same binary with `ISLAND_CLOUD_SHADOW_OFF=1`, "after" = shipped data (320×180,
same camera), written to `work/veg-diagnostics/cloud-<region>-before.png` / `-after.png`; the hashes are in
`work/veg-diagnostics/cloud-hashes.txt`. All nine regions change (9/9). Measured diffs (same tool):

| region | differing pixels | mean &#124;ΔRGB&#124; |
|---|---:|---:|
| `data` (moderate fir) | 5,941 of 57,600 (10.31 %) | 105.1 |
| `dlc12` (jungle bush) | 6,437 of 57,600 (11.18 %) | 68.3 |
| `eoy21` | 6,836 of 57,600 (11.87 %) | 101.6 |

The camera rule frames the prop, not the whole island, so these are the vegetation pixels; the terrain,
water and sky inside the same frame are bit-identical between the two runs (the `--no-props` hash above
proves the non-prop passes do not read this constant).

## 7. Corrections to the existing audit docs

- `docs/audit/DELIVERY-LIGHTING-2026-11-10.md` §24 and §48 said the zeroed cloud-shadow block means
  "the term is exactly 1, i.e. no cloud shadow anywhere". **That is wrong about the factor**:
  `CalculateCloudShadow` is 1, and `CalculateInverseCloudShadowFac` is then
  `1 + 1·(1−0)·(2+0) = 3`, i.e. the sun is **tripled**, not neutral. The row is corrected in place.
- `docs/anno1800/engine/ENGINE-SHADOWS.md` §562 quotes the *default* `{0,0,1e-4,0}` as "cloud shadows
  off"; with `w = 0` the exponent is 0, so the factor is 3 there too. The shipped documents never use
  that default (89/89 carry real `<CloudShadowParams>`), which is why reading them is the fix.

## 8. Remaining omissions and unresolved assets

1. `RO-PROP-GRASS` — the 22 `Type=Grass` configurations are drawn with the model shader, not
   `prop_grass.fx` (R5). Roots: `prop_terrain_object.fxh:411-474`.
2. `NF-SHIPPED-VARIANT` — 12 Plant meshes per island (placement PROPs from `.cfg` documents) have no
   matching `.fxo` variant and keep the viewer's shader (R4). Quantified, not fixed.
3. The `Type=Terrain` vegetation props (73 configurations: rocks, ice, dead wood surfaces) use the
   tri-planar terrain-material path and were not part of this diagnosis beyond the family grouping.
4. Cloud shadows still cannot darken anything: `cCloudTex` (t9, `constants_shadow.fxh:314`) has no
   recovered producer, so the noise is 0 and the term stays neutral. Documented, not guessed.
5. Wind is still not the shipped wind: `cWindDirection`/`cWindStrength` are not written, so the sway is
   the shipped formula with a zero strength field, now at least a deterministic phase.
6. Minified cut-out foliage trends pale (R6) — observed, not established against the game.
7. The arctic (`dlc03`) terrain frame is heavily clipped white at the same camera; that is the snow
   material/terrain path, not vegetation, and is out of scope here.

## 9. What was not verified

- The `ISLAND_CLOUD_SHADOW_OFF` comparison for every region uses the same camera rule per region; a
  region whose chosen prop is off-screen (e.g. `dlc03` at that framing) shows the terrain only, and its
  diff is then ~0 by construction — the per-region table says which ones actually moved the vegetation.
- The exact engine treatment of the cloud-shadow *texture* (its bind site) is not recovered, so the
  factor is verified to be 1 with the shipped data, not verified to be what the game shows where clouds
  would darken the ground.
- The 301-island render gate and the omission-baseline comparison are **not** part of this change's
  evidence: they run on `src/IslandEditor.Viewer/bin/Debug`, which this session must not build into.
  Only the single-island gates in §6 plus the whole-population inventory were run here.
