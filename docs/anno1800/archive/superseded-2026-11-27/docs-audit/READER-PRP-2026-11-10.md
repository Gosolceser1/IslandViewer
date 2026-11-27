# `.prp` / `.cfg` material reader — keys the shipped files carry and the reader ignores

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

**2026-11-10.** Audit of `src/IslandEditor.Viewer/PropDescriptor.cs`,
`src/IslandEditor.Viewer/ObjectConfig.cs`, `src/IslandEditor.Viewer/PlacementGraphic.cs` and the
consumer `src/IslandEditor.Viewer/PropModels.cs` against the **whole shipped population** of `.prp`
and `.cfg` descriptors. Nothing under `src/` was modified.

Companion data: `docs/audit/READER-PRP-2026-11-10-census.tsv` — one row per element name in either
population (493 rows: 167 `.prp` names ∪ 390 `.cfg` names), with `prp_elements / prp_files /
cfg_elements / cfg_files / reader / field / evidence`.

---

## 0. Populations, method, and the self-checks that passed

| population | files | elements | distinct element names | source |
|---|---:|---:|---:|---|
| `.prp` (text prop descriptors) | **3,405** | 127,555 | **167** | `file.db` → `RdaFileSystem`, one record per path |
| `.brp` (binary prop documents) | 3,424 | — | — | not a display descriptor (no mesh); out of scope |
| `.cfg` (object configs) | **7,927** | 4,127,127 | **390** | same index; text already extracted |

Every `.prp` on disk was read — this is not a 200-file sample. Every `.cfg` was read — not a sample
either. `.prp` are 6,829 text/binary descriptor records, of which 3,405 are the text form the reader
parses; the `262`/`126` figures in `OBJECT-CONFIG.md` and `PROP-MODELS.md` are one island's or one
extraction folder's subset, not the population (see §7).

No file under `src/` was modified, so no island gate was re-run for this audit: every item in §6 is a
reader finding with its population count, not a change with a render result. Before any of them is
committed, the four all-island gates in `AGENTS.md` apply as usual.

**Three independent self-checks, all clean:**

1. **Tokeniser agreement with the checked-in `.cfg` audit.** My independent tokeniser counts
   4,127,127 element occurrences over the 7,927 `.cfg`; `CFG-AUDIT.md` §0 reports 4,135,054, and
   4,127,127 + 7,927 (the root node, which that audit counts and I do not) = 4,135,054 exactly. The
   390-vs-396 name difference is resolved: the six extra names in `cfg-tags.tsv` are the five
   **self-closing** tag spellings (`Name/`, `FileName/`, `TextureAtlas/`, `ColorGraph/`,
   `LightTexture/`) plus the empty root name; see §7.1.
2. **Grammar balance.** Every one of the 3,405 `.prp` and 7,927 `.cfg` is balanced under the engine's
   rule (a tag whose first byte is `/` closes): **0 unbalanced, 0 opens without a close**. The tree
   cannot be shifted by the shipped data.
3. **The viewer's own readers, run over both populations** (`prp-reader-probe`, §9): 3,399/3,405
   `.prp` parsed, 7,889/7,927 `.cfg` parsed (the 38 remaining are the `MAIN`-only placeholders
   `CFG-AUDIT.md` §0 already classifies). Measured field counts match the independent census
   exactly — `DOUBLE_SIDED=1` 155/155, `GLOW_ENABLED=1` 1,395/1,395, `METALLIC_TEX_ENABLED=1`
   2,011/2,011, `NORMAL_ENABLED=1` 2,241/2,241, `Colors.Count>0` 326/326.

---

## 1. How the engine binds a config key (this decides what "real key" means)

`AGENTS.md` requires a key to be proven "by an address or by the shipped shader `define`". Two
independent mechanisms were found; a key is real if either proves it.

**(a) The exe looks it up as a string literal.** `FUN_141ca9ff0` @ `0x141ca9ff0` is one such reader.
Its six literals, read out of the image with the PE section table (`.xtext`, image base
`0x140000000`):

```
0x1451eabf8  cOpacity
0x1451eac70  DIFFUSE_ENABLED
0x1451ea598  cModelDiffTex
0x1451eac58  HEIGHT_MAP_ENABLED
0x1451eac98  USE_DISPLACEMENT_MAPPING
0x1451eac80  ALPHA_BLEND_ENABLED
```

A full-image scan of `Anno1800.exe` (430,808,600 B, ASCII + UTF-16LE, word-boundary checked) finds a
bounded literal for **32** of the census names. Restricted to the prop-material vocabulary, the hits
are: `cOpacity`, `DIFFUSE_ENABLED`, `DOUBLE_SIDED`, `METALLIC_TEX_ENABLED`, `NORMAL_ENABLED`,
`cGlossinessFactor`, `HEIGHT_MAP_ENABLED`, `ALPHA_BLEND_ENABLED`, `USE_DISPLACEMENT_MAPPING`,
`SELF_SHADOWING_ENABLED`, `cNightGlowMap`, `cSeparateAOTex`, `ENABLE_ARCTIC_SHADING`,
`DISABLE_PLANT_GLOSSINESS`, `cWindRippleTex`, `cModelDiffTex`, `cModelNormalTex`,
`cModelMetallicTex`, `cPropDiffuseTex`, `cPropNormalTex`, plus the root keys `VertexFormat`,
`MeshFileName`, `AlwaysVisible`, `Indestructible`, `ForceHighResShadow`, `ForceZPrePass`,
`EnableReflection`, `DisableReviveDistance` and `ShaderID`. Everything else in the material
vocabulary — `cAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor`, `PARALLAX_MAPPING_ENABLED`,
`WIND_RIPPLES_ENABLED`, `NIGHT_GLOW_ENABLED`, `PROP_TINT_ENABLED`, `cAlignToTerrainNormal`,
`cUseTerrainTinting`, `DYE_MASK_ENABLED`, `SEPARATE_AO_TEXTURE`, `cTexScrollSpeed`, … — has **0**
bounded hits, ASCII and UTF-16.

*(The scan also hits a handful of names that are ordinary English words — `Common`, `Wind`, `Glow`,
`Environment`, `Transparency`, `Arctic`. Those are the `.prp` section-marker elements of §2.4, whose
values are their own names; the hit is the word, not a lookup, and is not treated as evidence.)*

**(b) The shipped effect declares it as a parameter and the material system fills it by identifier.**
All 89 `.fx` and 67 `.fxh` shipped under `data/shaders/` are extracted and byte-identical to the
archive copies (hash-checked on `prop_plant.fx` and `prop_simple_pbr.fx`). The effects declare
parameters in the engine's own form, and the engine's comments state that the identifier *is* the
config key:

```
prop_plant.fx:202   define cAlignToTerrainNormal  // Naming of the constant for compatibility reasons with all old CFGs
prop_plant.fx:210   define cUseTerrainTinting     // Naming of the constant for compatibility reasons with all old CFGs
prop_plant.fx:218   define cBoostTerrainTinting   // Naming of the constant for compatibility reasons with all old CFGs
prop_terrain.fx:51  define cAlignToTerrainNormal  // Naming of the constant for compatibility reasons with all old CFGs
model_materials.fxh:269   define GLOW_ENABLED { type = bool, name = "Glow", default = true, };
model_materials.fxh:277   color  cEmissiveColor { default = color(2.0), ... };
```

> **Consequence for `READER-AUDIT.md` §0 row 1.** That row calls `cAlphaRef`, `GLOW_ENABLED` and
> `cEmissiveColor` "invented keys" because a full-image scan finds 0 hits. The **scan is correct**
> (I reproduce it: 0 bounded ASCII and 0 UTF-16 hits for all three) but the **conclusion is wrong**:
> all three are declared by shipped effects and are therefore real engine keys —
>
> | key | declared at | default |
> |---|---|---|
> | `cAlphaRef` | `prop_plant.fx:125`, `prop_terrain_object.fxh:91`, `prop_decal_detail.fx:85`, `cloth.fx:79`, `decal_generate_detail.fx:16`, `model_frame_cycle.fx:85` | 0.3, min 0.01, max 0.99 |
> | `GLOW_ENABLED` | `model_materials.fxh:269-275` | true |
> | `cEmissiveColor` | `model_materials.fxh:277-286` | `color(2.0)` |
>
> Row 1's *practical* statement survives — `cAlphaRef` is genuinely absent from
> `model_materials.fxh`/`model_common.fxh`/`prop_simple_pbr.fx`, so SimplePBR does clip against the
> hardcoded `#define ALPHA_REF 0.3` (`model_materials.fxh:39`) — but it must be reported as
> "SimplePBR does not declare it", never as "invented key". The `.prp` class comment
> (`PropDescriptor.cs:32-43`) already says this correctly.

`cUseTerrainTint` (named in the task list) is **not** a shipped name in any sense: 0 elements in
3,405 `.prp` + 7,927 `.cfg`, 0 image literals, 0 effect declarations. The real identifiers are
`cUseTerrainTinting` (848 `.prp` elements / 840 files, 24,736 `.cfg` elements / 6,504 files) and
`USE_TERRAIN_TINT` (92 elements / 92 files, `.prp` only). Both are read today
(`PropDescriptor.cs:118,132`).

`ALPHA_REF` is likewise not a data key: 0 elements in either population — it is the shader's
`#define` only (`model_materials.fxh:39`). `UV_*`: **no key starts with `UV`** in either population;
the only UV names are `SPEC_OCCLUSION_USE_2ND_UV` (204 `.prp` / 796 `.cfg` elements) and
`WAVE_TEXTURE_USES_2ND_UVS` (5 elements, 1 file).

---

## 2. Census — appearance keys

`elements` = occurrences; `files` = files carrying the key at least once. `reader` is per format:
`.prp` = `PropDescriptor.ReadMaterial`; `.cfg` = `ObjectConfig.ReadMaterial`. `—` = not read.

### 2.1 Keys the reader consumes, with no `.prp`-side defect (three of them are still wrong — §3)

| key | .prp elements / files | .cfg elements / files | evidence |
|---|---|---|---|
| `Type` | 3,405 / 3,405 | 49,919 / 4,902 (DECAL/LIGHT/SEQUENCE only) | EXE literal; 9-entry name table `0x1451f17f0` (§4) |
| `VertexFormat` | 3,403 / 3,403 | 27,591 / 6,850 | EXE literal `FUN_140077b40` |
| `MeshFileName` | 3,403 / 3,403 | — | EXE literal `FUN_140077c70` |
| `AlwaysVisible` | 3,403 / 3,403 | 5,732 / 1,320 | EXE literal |
| `Colors` / `Count` | 3,403 / 3,403 | 5 / 5 | EXE literal `FUN_14008c250(doc,"Colors")` — **read but unused**, §5 |
| `DIFFUSE_ENABLED` | 2,919 / 1,948 | 26,478 / 6,669 | EXE literal; `model_common.fxh:323-367` |
| `GLOW_ENABLED` | 2,427 / 1,464 | 24,916 / 6,622 | `model_materials.fxh:269` |
| `cEmissiveColor.r/.g/.b` | 2,427 / 1,464 | 24,916 / 6,622 | `model_materials.fxh:277` |
| `NORMAL_ENABLED` | 2,427 / 1,464 | 26,538 / 6,736 | EXE literal; `model_common.fxh:392-461` |
| `METALLIC_TEX_ENABLED` | 2,427 / 1,464 | 24,898 / 6,620 | EXE literal; `functions_pbr.fxh:8-21` |
| `NORMAL_MAP_ENABLED` | 522 / 514 | — | `prop_plant.fx:72` |
| `cAlphaRef` | 1,899 / 1,891 | 2,548 / 1,009 | `prop_plant.fx:125` etc. (§1) |
| `cDiffuseColor.r/.g/.b` | 4,193 / 3,222 | 26,991 / 6,843 | `color cDiffuseColor` in every prop effect |
| `DOUBLE_SIDED` | 541 / 533 | **0** | EXE literal; `prop_terrain_object.fxh:81` |
| `cOpacity` | 225 / 225 | 5,381 / 3,126 | EXE literal; `prop_decal.fx:120-130` |
| `cGlossinessFactor` | 225 / 225 — **read into nothing, §3.3** | 6,837 / 3,651 | EXE literal |
| `cShadowAlphaRef` | 494 / 486 | — | `prop_plant.fx:134` |
| `cUseTerrainTinting` | 848 / 840 | 24,736 / 6,504 | `prop_plant.fx:210` |
| `USE_TERRAIN_TINT` | 92 / 92 | — | `prop_terrain.fx:67-73` |
| `cBoostTerrainTinting` | 494 / 486 | — | `prop_plant.fx:218` |
| `cTerrainTintIntensity` | 543 / 535 | — | `prop_plant.fx:226` |
| `ENABLE_TERRAIN_MATERIAL` | 233 / 233 | — | `prop_terrain.fx:110-118` |
| `cTerrainTexRepetition` | 233 / 233 | — | `prop_terrain.fx:136-143` |
| `cNormalSkirtHeight` | 233 / 233 | — | `prop_terrain.fx:101-108` |
| `cAlignOnWater`, `cDepthBias` | 19 / 19 | — | `prop_decal.fx:120-130` |

### 2.2 Keys the shipped files carry and the reader ignores — the gap

`evidence` column: **FX** = declared by a shipped effect; **EXE** = image literal (engine reads it by
name); **(none)** = no consumer found in either source (see §8 — not the same as invented).

| key | .prp elements / files | .cfg elements / files | reader | evidence | what the engine does with it |
|---|---:|---:|---|---|---|
| **`PARALLAX_MAPPING_ENABLED`** | 0 | 19,889 / **5,037** | no | FX | `model_materials.fxh:191-196` (default **true**) gates the parallax tangent-space view vector (`model_common.fxh:86`) and `ParallaxOcclusionMapping` (`functions_parallax.fxh:14-45`: 3-12 view-dependent height samples, offset `= (-viewTS.xy/viewTS.z) * scale * 0.01`) |
| **`HEIGHT_MAP_ENABLED`** | 0 | 20,031 / **5,173** | no | EXE | `model_materials.fxh:149-165`: the switch for `cHeightMap`, whose declared default is `data/graphics/effects/default_height.png`; declared default false |
| **`cParallaxScale`** | 0 | 19,964 / **5,106** | no | FX | `model_materials.fxh:183-189` ("Parallax/Self-Shadow Scale", 0…6, default 1) |
| **`cHeightMap`** | 0 | 13,702 / **4,011** | no | EXE | the texture both features sample |
| **`SELF_SHADOWING_ENABLED`** | 0 | 19,964 / **5,106** | no | EXE | `model_materials.fxh:199-204` (default false, "needs a height map texture"); `model_common.fxh:90-93` (`SelfShadow`, `LightTS`) |
| **`WIND_RIPPLES_ENABLED`** | 1,188 / **857** | 15,603 / 3,924 | no | FX | `model_materials.fxh:24`, `model_common.fxh:189`, `prop_simple_pbr.fx:156` — animated UV/normal wobble from `cWindRippleTex` |
| `cWindRippleTiling/Speed/NormalIntensity/MeshIntensity` | 1,188 each / 857 | 15,603 each / 3,924 | no | FX | same block; `cWindRippleMeshIntensity` displaces vertices |
| `cWindRippleTex` | 648 / 617 | 10,254 / 2,693 | no | EXE | the sampled texture |
| **`NIGHT_GLOW_ENABLED`** | 206 / 206 | 20,736 / **5,700** | no | FX | `model_materials.fxh:20`, `model_common.fxh:470-512` — extra emissive sampled from `cNightGlowMap`, scaled by `cDayNight`/`cTimeOfDay` |
| `cNightGlowMap` | 0 | 1,942 / **1,175** | no | EXE | the night-glow texture |
| **`PROP_TINT_ENABLED`** | 494 / **486** | 0 | no | FX | `prop_plant.fx:165-171` (default false) — a *second*, object-local tint independent of the terrain tint, `prop_plant.fx:493-504`: `propTintTexCoord = (rigidPositionWS.xz / texSize) * cPropTintTiling`, `plantColor.rgb *= propTintSample` |
| `cPropTintTex`, `cPropTintTiling`, `cPropTintIntensity` | 38 / 38, 494 / 486, 494 / 486 | 0 | no | FX | `prop_plant.fx:173,180,190` |
| **`cAlignToTerrainNormal`** | 776 / **768** | 0 | **no — but `cAdaptToTerrainNormal` is read** | FX | `prop_plant.fx:202`, `prop_terrain.fx:51`, `prop_terrain_object.fxh:124-130`; used at `prop_terrain_object.fxh:200-207` to rotate the vertices onto the terrain normal. **Different key and different feature from `cAdaptToTerrainNormal`** (`prop_terrain.fx:92-98`, "Adapts to the terrain normal in the *skirt* area"), which is the one the reader parses. §3.1 |
| `FARM_FIELD_WIND`, `cWindColorBoost` | 506 / 498 both | 0 | no | FX | `prop_plant.fx:145-153`, `prop_terrain_object.fxh:103-111`; drives `ComputeFieldWind` and `colorBoost` (`prop_plant.fx:459-468`) which multiplies the albedo — a *still-frame* colour change, not just motion |
| `FADE_OUT_SHADOW` | 494 / 486 | 0 | no | FX | `prop_plant.fx:105-111` |
| `DISABLE_PLANT_GLOSSINESS` | 494 / 486 | 0 | no | EXE | `prop_plant.fx:97-103` |
| `cGlossiness` | 127 / 125 | 0 | no | FX | `prop_terrain_object.fxh:68` (the Grass/Decal-Detail gloss scalar) |
| `cSpecularColor.r/.g/.b` | 19 / 19 | 1,258 / 415 | no | FX | used by the Decal effect |
| `cTexScrollSpeed` | 206 / 206 | 20,748 / **5,702** | no | FX | `model_common.fxh:168-171`: `output.TexCoord.x += cTexScrollSpeed * GetAccSequenceTime(...)` — zero at t=0 |
| `DYE_MASK_ENABLED` | 206 / 206 | 22,006 / **5,754** | no | FX | `model_materials.fxh:12-14`, per-instance dye mask |
| `SEPARATE_AO_TEXTURE`, `cSeparateAOTex` | 206 / 206, 187 / 187 | 20,734 / **5,700**, 20,646 / 5,625 | no | FX / EXE | `functions_pbr.fxh:45-53` ("NOTE: The mesh needs a second UV channel") |
| `SPEC_OCCLUSION_TEX_ENABLED`, `SPEC_OCCLUSION_USE_2ND_UV`, `cModelSpecOcclusionTex` | 204 / 204, 204 / 204, 110 / 110 | 796 / 272, 796 / 272, 433 / 154 | no | **(none)** | unproven, §8 |
| `cUseLocalEnvironmentBox`, `cEnvironmentBoundingBox.x/y/z/w` | 206 / 206 each | 24,494 / **6,524** each | no | FX | `model_materials.fxh` environment block + `Convert cUseLocalEnvironmentBox` (`:28-30`) |
| `cMetallic`, `cAmbientOcclusion` | 206 / 206 each | 1,301 / 619 each | no | **(none)** | legacy material scalars; no consumer found |
| **`WATER_CUTOUT_ENABLED`** | 0 | 20,016 / **5,254** | no | FX | `model_materials.fxh:209-216` ("This mesh can't be covered by ocean water", default false) → `model_footer.fxh:473-482` writes `WATER_CUTOUT_STENCIL_REF` into the stencil; a material-level cutout, distinct from the geometry volume `CUT_OUT_WATER`/`CUT_OUT_TERRAIN` the reader does handle (`ObjectConfig.cs:349`) |
| `cAdjustToTerrainHeight` | 0 | 574 / 473 | no | FX | `ADJUST_TO_TERRAIN_HEIGHT`/`AdaptTerrainHeight` is read by the **icon** path only, never the placement path |

### 2.3 Root and material flags the reader ignores (real keys, small frame effect)

| key | .prp elements / files | evidence | note |
|---|---:|---|---|
| `Indestructible` | 3,403 / 3,403 | EXE | gameplay only |
| `ForceHighResShadow` | 3,403 / 3,403 | EXE | shadow-map resolution policy |
| `ForceZPrePass` | 3,023 / 3,023 | EXE | render-state policy |
| `EnableReflection` | 2,809 / 2,809 | EXE | reflection-probe inclusion |
| `DisableReviveDistance` | 2,424 / 2,087 | EXE | culling-distance override |
| `ShaderID` | 0 | 27,591 / 6,850 | EXE | the `.cfg` effect selector; the viewer never uses it (only `FailureMarkers.cs:133-158`) |

### 2.4 The 14 names that are section markers, not keys (nothing to read)

14 element names in the `.prp` population carry no data at all — they are the writer's section
headers, emitted as a *single* element whose value is its own name or empty (10,086 elements in
total):

| marker | elements | marker | elements |
|---|---:|---|---:|
| `Common` | 2,931 | `TerrainAdaption` | 541 |
| `Glow` | 2,427 | `BackFace` | 541 |
| `WindRipples` | 1,188 | `Transparency` | 504 |
| `Wind` | 504 | `TiledTint` | 492 |
| `TerrainIntegration` | 233 | `TerrainMaterial` | 233 |
| `Environment` | 206 | `ShadowNoise` | 97 |
| `ShinySpots` | 97 | `Arctic` | 92 |

Both shipped spellings — `<Common>Common</>` and `<Common></>` — are the **same single element**
(open, value, close). They are not containers: the 3,405-file balance check is exact (§0.2), and on a
file carrying the value form every material key is a direct child of `<Material>` next to the marker
(checked on `data_cdlc05_graphics_props_decals_dirt_01.prp`: 24 direct children, `Common` with 0
children, `DIFFUSE_ENABLED` a sibling). The reader's flat `material.Text("…")` lookups are therefore
correct, and these markers are correctly ignored. A reader that treated them as containers would lose
every key after the first marker.

---

## 3. The four cases where the reader does not do what the data says

These are worse than an omission: the reader believes it has the value.

### 3.1 `cAlignToTerrainNormal` vs `cAdaptToTerrainNormal` (768 `.prp` files)

`PropDescriptor.cs:247` parses `cAdaptToTerrainNormal` into `PropMaterial.AdaptToTerrainNormal`.
Census:

| key | .prp files | families |
|---|---:|---|
| `cAdaptToTerrainNormal` | 233 | **Terrain only** |
| `cAlignToTerrainNormal` | 768 | Plant 486, Terrain 233, Grass 49 |

Both are real, and they are different parameters of different blocks:

```
prop_terrain.fx:51   define cAlignToTerrainNormal  { name = "Align Vertices to Terrain Normal", default = false };
prop_terrain.fx:92   define cAdaptToTerrainNormal  { name = "Adapt to Terrain Normal", desc = "Adapts to the terrain normal in the skirt area", default = false };
prop_plant.fx:202    define cAlignToTerrainNormal  { name = "Align to Terrain Normal", default = false };
```

`prop_terrain_object.fxh:200-207` applies `cAlignToTerrainNormal` as a per-vertex offset along the
terrain normal (`dyWS = positionWS.y - objectPosY; offsetWS = dyWS * n;`). So today the viewer applies
the skirt adaptation to the 233 Terrain props that author it and never applies vertex alignment to
the 768 files that ask for it — including every Plant and Grass prop.

### 3.2 `DIFFUSE_ENABLED` is not read on the `.prp` path (22 shipped materials)

`ObjectConfig.cs:330-339` reads `DIFFUSE_ENABLED` and substitutes `0.5` for the albedo when it is 0
(`model_common.fxh:323-367`: `#ifdef DIFFUSE_ENABLED` samples the texture, `#else` returns
`float4(0.5,0.5,0.5,1)`). `PropDescriptor.ReadMaterial` has **no `DiffuseEnabled` field at all**;
`PlacementGraphic.FromPropMaterial` derives it as `DiffuseEnabled: material.DiffusePath != null`
(`PlacementGraphic.cs:285`).

Measured: **22 shipped `.prp` materials set `DIFFUSE_ENABLED 0` and still name a `cModelDiffTex` /
`cPropDiffuseTex`** (plus 2 that name none). Examples:
`data_dlc03_graphics_props_storage_iron_bar_02.prp`,
`data_dlc06_graphics_props_water_canal_canal_fence_01.prp`,
`data_dlc06_graphics_props_water_canal_irrigation_channel_3way_01.prp` (5 materials). Those 22 are
drawn with a texture the effect says must not be sampled.

### 3.3 `cGlossinessFactor` is parsed into a field that is never filled (225 `.prp` materials)

`PropMaterial.GlossinessFactor` exists and is forwarded (`PlacementGraphic.cs:293`,
`PropModels.cs:691`), and `ObjectConfig.cs:353` fills it for `.cfg` — but
`PropDescriptor.ReadMaterial` (`PropDescriptor.cs:226-256`) **never assigns it**. Measured over the
population: 225 `.prp` materials carry `<cGlossinessFactor>`, and the reader produces
`GlossinessFactor != null` for **0** of them. (`cGlossiness`, the prop-family scalar, is not read at
all — 125 files.)

### 3.4 Self-closing tags silently drop every `FILE` and `MODEL` of two shipped configs (63 tags, 2 files)

`PropNode.Parse` treats `<Name/>` as an element **named `Name/`** and pushes it, because the tag does
not start with `/` and the following tag is not `</>` (`PropDescriptor.cs:527-546`). The element is
then popped by the *next* `</Config>` instead of its own close, so the reference that follows it
becomes its child.

Measured with the viewer's own `ObjectConfig.Read` on
`data/graphics/buildings/public/monument_01/monument_01_05/monument_01_05.cfg` and
`data/graphics/vehicle/horse_drawn_carriage/ambulance_incident/horse_drawn_carriage_ambulance_incident_rear.cfg`:

```
cfg 2 file(s): parsed 2, MODEL 0, PROP 40, FILE 0, DECAL 0
```

The two files declare **17 `FILE` nodes and 2 `MODEL` nodes**; the reader returns **0 and 0**. Every
`<FileName>` in those nodes is re-parented under `Name/`, so `node.Text("FileName")` is null and
`Collect` skips the node (`ObjectConfig.cs:169-226`). Nothing is reported: `missing` counts a chain
file the *data source* does not hold (`PlacementGraphic.cs:107-111`), not a node the reader failed to
see, so `monument_01_05` loses its whole nested assembly (`monument_01_04_ground.cfg` and the rest)
with `missing = 0` and no `RenderOmission`.

Occurrences in the population: `<Name/>` 29, `<ColorGraph/>` 13, `<LightTexture/>` 13,
`<TextureAtlas/>` 7, `<FileName/>` 1 — 63 tags, 2 files, 0 in `.prp`. The engine's own tokeniser
handles the form (`FUN_14008eb40` strips the trailing `/` and opens a second, empty-named element,
`READER-FILEDB.md` §3), so this is a reader defect, not malformed data.


## 4. `<Type>` → effect, and which families are left on a default path

`FUN_141f05280` stores `<Type>` as an index into a 9-entry name table, `PTR_DAT_1451f17f0`
(`PROP-MODELS.md` §3.3). Read out of `.xtext`:

| # | name | shipped `.prp` files | effect (proven by the key set) |
|---:|---|---:|---|
| 0 | `SimplePBR` | 1,464 | `prop_simple_pbr.fx` + `model_materials.fxh` |
| 1 | `Plant` | 488 | `prop_plant.fx` — declares exactly the Plant-only keys (`cAlphaRef`, `cShadowAlphaRef`, `cWindColorBoost`, `cPropTint*`, `cUseTerrainTinting`, `cBoostTerrainTinting`, `cTerrainTintIntensity`, `cAlignToTerrainNormal`, `DOUBLE_SIDED`, `DIFFUSE_ENABLED`, `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `FARM_FIELD_WIND`, `PROP_TINT_ENABLED`, `NORMAL_MAP_ENABLED`, `cPropDiffuseTex`, `cPropNormalTex`) |
| 2 | `Grass` | 49 | `prop_grass.fx` → `prop_terrain_object.fxh` (declares `cPropDiffuseTex`, `NORMAL_MAP_ENABLED`, `DOUBLE_SIDED`, `cAlphaRef`, `FARM_FIELD_WIND`, `cWindColorBoost`, `cAlignToTerrainNormal`, `cUseTerrainTinting`, `cTerrainTintIntensity`, `cGlossiness`) |
| 3 | `Pebble` | **0** | `prop_pebble.fx` |
| 4 | `Arctic` | 2 | not established (no `prop_arctic.fx`; the two files carry the SimplePBR key set) |
| 5 | `Decal` | 19 | `prop_decal.fx` — declares `cAlignOnWater`, `cDepthBias`, `cOpacity`, `cGlossinessFactor`, `cPropDiffuseTex`, `cPropNormalTex`, `cSpecularColor`, `cUseTerrainGrit` |
| 6 | `Terrain` | 233 | `prop_terrain.fx` — declares `cAdaptToTerrainNormal`, `ENABLE_TERRAIN_MATERIAL`, `cTerrainTexRepetition`, `cPropTerrainDiffuseTex/NormalTex`, `cNormalSkirtHeight`, `cUseTerrainGrit`, `cArctic*`, `cSubSurface*` |
| 7 | `Decal Detail` | 1,150 | `prop_decal_detail.fx` — declares `cPropDiffuseTex`, `cAlphaRef`, `NORMAL_MAP_ENABLED`, `cGlossiness`: the entire Decal-Detail key set |
| 8 | `Impostor` | **0** | `prop_impostor.fx` |

The `.cfg` half has no `<Type>` at all (`Type` occurs only under `DECAL`/`LIGHT`/`SEQUENCE`), so an
object's material family is selected by `<ShaderID>` (13 distinct values in the population: 0,1,2,4,5,
6,7,8,9,14,16,17,18) — which the viewer does not read outside the failure-marker mode.

**What the viewer does per family** — the prop pass is one shader (`Shaders/Prop.hlsl`) with feature
gates, and only two families are actually gated:

| family | viewer path | gates applied |
|---|---|---|
| `Terrain` | union shader | `ENABLE_TERRAIN_MATERIAL` + `USE_TERRAIN_TINT` + grit + `cNormalSkirtHeight` |
| `Plant` | union shader | `cUseTerrainTinting` + `cBoostTerrainTinting` + `cTerrainTintIntensity` + `cAlphaRef` + `cShadowAlphaRef` |
| `SimplePBR`, `Grass`, `Decal`, `Decal Detail`, `Arctic`, `Pebble`, `Impostor` | **same union shader, model branch** (`PlacementGraphic.cs:273-287`: `isModelFamily = !Terrain && !Plant`) | only the model keys (diffuse/normal/metallic/glow/alphaRef 0.3) |

So `Decal Detail` (1,150 files = 33.8 % of the `.prp` population), `Grass`, `Decal` and `Arctic` are
shaded as models: `cAlignOnWater`/`cDepthBias`/`cOpacity`/`cSpecularColor` never reach the Decal
props, `SCALE_BY_VERTEX_LUMINANCE` (23 Grass files) and `DISABLE_ALPHA_TO_COVERAGE` (148 files) are
dropped, and the grass distance fade (`prop_terrain_object.fxh:221-230`) is not applied. That is a
policy choice the code makes explicitly, but it is not reported as a `RenderOmission` anywhere.

---

## 5. `<Colors>` — what the engine does with the authored colours

**Shipped shape.** `<Colors><Count>n</>` + `<Color0..Color9>.r/.g/.b` — 3,403 of 3,405 `.prp` carry
the block; **326 carry a non-empty palette** (`Count>0`). Per family:

| family | files | `Count` distribution |
|---|---:|---|
| `SimplePBR` | 1,464 | 0:1407, 1:32, 2:1, 3:5, 4:8, 5:7, 6:1, 9:1, 10:1 |
| `Plant` | 488 | 0:259, 1:38, 2:97, 3:56, 4:20, 5:16, 6:1 |
| `Grass` | 49 | 0:7, 1:1, 2:13, 3:24, 4:1, 5:1, 6:2 |
| `Decal Detail` / `Terrain` / `Decal` / `Arctic` | 1,454 | 0 in every file |

**What the engine does with the authored colours — split into what is proven and what is not.**

*Proven (shader side).* Every prop effect multiplies a **per-instance packed colour** into the
albedo. That colour is `data3.x` of the instance constant block, unpacked as 8-bit RGB in 0..2 and
8-bit alpha:

```
functions_prop.fxh:101-110   float4 UnpackPropColor(uint packed)   // rgb = byte/127.5, a = byte/255
prop_plant.fx:404,415        float4 plantColor = UnpackPropColor(asuint(data3.x));  plantColor.a = 1.0;
prop_plant.fx:488,504        plantColor.rgb *= tintSample.rgb;  plantColor.rgb *= propTintSample;
prop_plant.fx:525,578        output.ObjectColor = plantColor;  albedo *= foliageMask > 0.0 ? input.ObjectColor.rgb * cDiffuseColor : 1.0;
prop_terrain_object.fxh:297,423   objectColor = UnpackPropColor(asuint(data3.x));  albedo = AirQualityAlbedoModify(diffuseMap.rgb) * input.ObjectColor.rgb;
prop_simple_pbr.fx:139, prop_decal.fx:193, prop_decal_detail.fx:215, prop_terrain.fx:346, prop_impostor.fx:270   (same)
```

*Proven (data side).* `<Colors>` is a `float3` vector in the descriptor: `FUN_14008c250(doc,"Colors")`,
`Count` at `+0x260`, `Color%d.r/g/b` at `+0x258 + i*0x10` — the engine's own stores, `PROP-MODELS.md`
§3.3, read off `FUN_141f05280`. The shipped files match that shape exactly: in all **326** non-empty
palettes the keys are `Color0..Color<Count-1>` with `.r/.g/.b` and nothing else (measured; 0
mismatches).

*Proven (viewer side, and this corrects the current comment).* The per-instance colour the viewer
binds is **not** absent — it comes from the island document's `PropGrid/Instances/None` `Color`
(4 floats per instance, `IslandPropInstance.Color` at `src/IslandEditor.Sequence/IslandPropInstance.cs:20`,
bound at `PropModels.cs:736` → `Dx12Viewer.Props.cs:766-768`, `constants[32..34] = mesh.DiffuseColor *
instance.Color`). So the instance colour has a real source in the data and the shader multiplies it.

*Not established.* That the instance colour is chosen **from the `<Colors>` palette**, and by what
rule. The reader stores the palette (`+0x258`, count `+0x260`) but no consumer of those two fields was
located: they appear on 1,633 decompiled corpus lines across 25 chunks, and the descriptor type is not
applied in that Ghidra project, so a field xref is not possible without first applying the struct
(§8). Two candidate meanings remain open — (a) a pool the engine selects one colour from per instance
(matching the 1..10 entries and the `data3.x` shape), (b) a variation palette used by the vegetation
generator when it spawns plants procedurally rather than by the placement path.

*What is disproven.* The comment at `PropDescriptor.cs:211-214` says the palette is unused because
"the .rdm vertex colours are read separately". The `.rdm` vertex colour is the **foliage mask**
(`prop_plant.fx:351` `float4 Attributes : COLOR(0); // Plant attributes`, consumed at `:422,578` as
`foliageMask`), not the colour — so that reason is wrong even though the conclusion ("no viewer pass
consumes them") is right. Also note the mask only gates the multiply: `albedo *= foliageMask > 0 ?
ObjectColor.rgb * cDiffuseColor : 1`, i.e. for a Plant without a vertex-colour mask the instance
colour is ignored by the engine too.

---

## 6. Ranked fix list

Rank = (proven consumer) × (changes a still frame) × (files carrying it). Every item is reader-side;
no item requires a new constant.

| # | fix | why it ranks here | files |
|---:|---|---|---:|
| 1 | Make `PropNode.Parse` handle **self-closing `<Name/>`** as a leaf (do not push it) | silent data loss: 2 shipped configs lose all 17 `FILE` and 2 `MODEL` nodes, `missing = 0`, no omission — measured, §3.4 | 2 files, 63 tags |
| 2 | Read **`cAlignToTerrainNormal`** (and keep `cAdaptToTerrainNormal` as the separate skirt feature it is) | measured wrong value on 768 files; 3 of 7 families affected | 768 |
| 3 | Add **`DiffuseEnabled`** to `PropMaterial` and set it from `DIFFUSE_ENABLED` | 22 materials sample a texture the effect forbids; the `.cfg` path already does this correctly | 22 materials (1,948 files carry the key) |
| 4 | Assign **`GlossinessFactor`** in `PropDescriptor.ReadMaterial` | the field exists, is forwarded, and is filled for `.cfg`; measured 0/225 for `.prp` | 225 |
| 5 | Read and apply **`PROP_TINT_ENABLED` / `cPropTintTex` / `cPropTintTiling` / `cPropTintIntensity`** | a second tint multiply on Plant foliage, independent of the terrain tint; entirely absent today | 486 (+38 for the texture) |
| 6 | **`<Colors>`**: keep parsing it, correct the report line (§5), and do not apply it until the selection rule is recovered | 326 files carry a palette; the auditor cannot yet say which colour an instance gets, so applying one would be a guess (AGENTS: no invented value) | 326 |
| 7 | Read **`FARM_FIELD_WIND` / `cWindColorBoost`** | `colorBoost` is a still-frame albedo multiplier, not only motion | 498 |
| 8 | Report **`WIND_RIPPLES_ENABLED`** on the `.prp` path (it is reported for `.cfg` only, `PropModels.cs:820`) | 857 `.prp` files silent; the `.cfg` wording does not cover them | 857 |
| 9 | Read **`DYE_MASK_ENABLED`**, **`SEPARATE_AO_TEXTURE`/`cSeparateAOTex`**, **`cUseLocalEnvironmentBox`/`cEnvironmentBoundingBox.*`**, **`cTexScrollSpeed`** | four proven model-shader inputs, none reported anywhere | 206 `.prp` / ~5,700 `.cfg` each |
| 10 | Read **`WATER_CUTOUT_ENABLED`** | a material-level water cutout; only the geometry `CUT_OUT_*` is handled | 5,254 |
| 11 | Expand the two existing `RenderOmission` lines (`PropModels.cs:819-820`) so they name the affected material counts and cover the `.prp` path, or bind the values | the `.cfg` side is already labelled; what is missing is the count and the `.prp` half | 5,037-5,700 |
| 12 | Read the root flags **`ForceZPrePass` / `EnableReflection` / `ForceHighResShadow` / `Indestructible` / `DisableReviveDistance`** or report them once | EXE-proven keys, no frame effect for a static viewer except reflection | 2,424-3,403 |
| 13 | Report the **family fallback** (`Grass`, `Decal`, `Decal Detail`, `Arctic` on the model branch) | 1,220 `.prp` files use a family whose effect is not the one the viewer runs | 1,220 |

Not on the list, deliberately: `cUseTerrainTint`, `ALPHA_REF`, `UV_*` — no shipped file carries them
and no code reads them (§1).

---

## 7. Doc corrections this audit turns up

### 7.1 `PropDescriptor.cs:504` — "Neither shipped format contains [a self-closing tag] (.cfg 0/2 sampled)"

**False for `.cfg`.** The population carries 63 self-closing tags in 2 files:
`<Name/>` 29, `<ColorGraph/>` 13, `<LightTexture/>` 13, `<TextureAtlas/>` 7, `<FileName/>` 1 — 61 in
`data/graphics/buildings/public/monument_01/monument_01_05/monument_01_05.cfg` and 2 in
`data/graphics/vehicle/horse_drawn_carriage/ambulance_incident/horse_drawn_carriage_ambulance_incident_rear.cfg`.
A sample of 2 files is what made 0/2 look like 0/7,927.

The comment is also wrong about the consequence: `PropNode.Parse` pushes the element as `Name/`, the
next `</Config>` pops it instead of its own node, and the following `<FileName>` becomes its child —
so the `FILE`/`MODEL` node has no `FileName` and is dropped. Measured (§3.4): 17 `FILE` and 2 `MODEL`
nodes in those two files, **0** collected by `ObjectConfig.Read`. The fix is to treat a tag ending in
`/` as a completed leaf (`PropNode.Parse`, `PropDescriptor.cs:527-546`); the engine's own tokeniser
already does the equivalent (`FUN_14008eb40` strips the `/` and opens a second empty-named element,
`READER-FILEDB.md` §3).

### 7.2 `READER-AUDIT.md` §0 row 1 — "invented key"

Refuted as a *classification* (§1). The three keys are real effect parameters; what is true is that
SimplePBR does not declare `cAlphaRef`. Rewrite the row as "not declared by the model effect; the
hardcoded `ALPHA_REF 0.3` applies to SimplePBR only".

### 7.3 `READER-AUDIT.md` §0 row 11 — "`PropModels.cs:145-160` prefers `<stem>.prp` over the declared file"

Still true in substance, at a different line: `ResolveDescriptor` (`PropModels.cs:973-996`) tries
`<stem>.prp` first, then the declared path, then `<stem>.brp`. With 3,424 `.brp` and 3,405 `.prp`
shipped, almost every `PropGrid` entry names a `.brp` and is drawn from the same-stem `.prp`. That is
a policy (the `.brp` document carries no mesh — `PROP-MODELS.md` §5), not a parse, and it is not
documented as a substitution at the point of use. It is **not** a key-level defect; keep it in the
policy bucket.

### 7.4 Population counts in `OBJECT-CONFIG.md` / `PROP-MODELS.md` / `PropDescriptor.cs:28,36`

`262` `.prp` "on disk", `140/126` extracted descriptors and `99/98` props are island- or
folder-scoped. The shipped population is **3,405** text `.prp` + **3,424** `.brp`.

Two of the population claims do not survive the larger set, and both matter to a reader comment:

* `PropDescriptor.cs:28` — "Every shipped `.prp` on disk uses the plural form (262/262) … the singular
  form is the engine's one-material case." Measured: **3,389 files use `<Materials>`, 12 use
  `<Material>` and no `<Materials>`**, 2 use neither (the stub descriptors). So the singular form is
  shipped data, not engine-only. The reader already handles both (`PropDescriptor.cs:114-136`) and the
  probe confirms it (4,368 of 4,370 materials get a diffuse path), so this is a comment fix only.
* `OBJECT-CONFIG.md` §2 / `PROP-MODELS.md` §3.2 — "225 `MODEL` nodes", "99/98 props", "142 resolved
  configs" are one island's counts; the population is 3,405 `.prp` / 7,927 `.cfg` with 20,824 `MODEL`
  nodes and 24,009 `MODEL` materials read (`§0`).

---

## 8. UNKNOWN — stated, not filled in

1. **`<Colors>` selection.** The per-instance colour is proven (`data3.x` →
   `UnpackPropColor` → multiplied into the albedo) and its source in the shipped island document is
   proven (`PropGrid/Instances/None` `Color`, `IslandPropInstance.cs:20`). What is **not** established
   is whether the `.prp` palette feeds it at all, and if so by what rule: the reader stores the
   palette at `+0x258`/`+0x260` but no consumer of those two fields was located — they occur on 1,633
   decompiled corpus lines and the descriptor type is not applied in that Ghidra project, so a field
   xref is impossible without first applying the struct. Next step: apply the prop-descriptor type
   (PROP-MODELS.md §3.3 field map) in a write-enabled project copy, then `xrefaddr` the two fields.
2. **Nine material keys with no consumer found in either source** — `cMetallic`,
   `cAmbientOcclusion`, `SCALE_BY_VERTEX_LUMINANCE`, `cTrunkWindDeflection`, `cLeafWindDeflection`,
   `DISABLE_PLANT_SSAO`, `ENABLE_SHADOW_NOISE`+`cShadowNoise*`, `cTranslucency`/`cBackFaceTranslucency`/
   `cNormalEqualize`, `cEdgeAlphaIntensity`, `cSunLitSpot`/`cSunReflectSpot`, `DISABLE_ALPHA_TO_COVERAGE`,
   `cGritEffect`/`cGritEffectSlopeThreshold`/`cInvertGritEffect`/`cMixTerrainTexWithDiffuse`/
   `cDiffuseTerrainMixContrast`, `SPEC_OCCLUSION_*`/`cModelSpecOcclusionTex`, `cFlipBackfaceNormal`,
   `SCAO_ENABLED`. They are **not** invented — the shipped writer emits them into every material of
   the relevant family — but no image literal and no effect declaration references them. Either the
   engine consumes them from a table that is not a string literal, or they are dead fields of the
   serialized material struct. Not established; do not add them to the reader on this evidence.
3. **`Arctic` (2 files) → which effect.** No `prop_arctic.fx` ships; the two files carry the
   SimplePBR key set and `cArctic*` keys that only `prop_terrain.fx` declares. The mapping is not
   established.
4. **`ShaderID` → effect for `.cfg` MATERIALs.** The population has 13 distinct ids and the engine
   selects on it; the mapping to effect files is not recovered here (only `ShaderID 8` → the model
   shader is asserted in `PropModels.cs:683` from a 156/156 check on one folder).
5. **Island reachability per key.** File counts are population-wide. Which islands actually place a
   `Decal Detail` prop with `PROP_TINT_ENABLED` was not measured; the 302-island placement scan
   (`docs/audit/PLACEMENT-SCAN-2026-11-08.csv`) reports 0 missing / 0 unresolved but no per-key
   histogram.
6. **The 6 `.prp` with no usable `MeshFileName`** (`<Prop><Type>SimplePBR</></>` and five empty
   `<MeshFileName></>`) are rejected by the reader as `no MeshFileName` and reported as a missing
   reference. No island in the 302-island scan reaches one of them (missing 0), but they are the only
   `.prp` in the population the reader refuses.

---

## 9. Reproduce

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$tmp  = "$env:TEMP\opencode"

# 1. dump every text .prp out of file.db (3,405 files)
dotnet run -c Release --project "$tmp\prp-census" -- $game
#    -> $tmp\prp-population\all, prp-files.tsv

# 2. tag census of both populations (independent tokeniser, validated against the CFG-AUDIT totals)
python "$tmp\prp-census\census.py" "$tmp\audit-prp"
#    -> prp-tags.tsv, cfg-tags.tsv, prp-values.tsv, cfg-values.tsv, census.json

# 3. per-<Type> census
python "$tmp\prp-census\bytype.py" "$tmp\prp-population\all"

# 4. image literal scan (430,808,600 B, ASCII + UTF-16LE, boundary-checked) + effect parameters
python "$tmp\prp-census\exescan.py" "$game\Bin\Win64\Anno1800.exe" "$tmp\prp-census\exe-scan.json"
python "$tmp\prp-census\evidence.py" $tmp

# 5. the material-key reader's own literals (FUN_141ca9ff0)
python "$tmp\prp-census\literals2.py" "$game\Bin\Win64\Anno1800.exe" "$tmp\corpus\all\chunk-07.c" 141ca9ff0

# 6. the 9-entry <Type> name table
python "$tmp\prp-census\typetable.py"

# 7. grammar balance, palette shape, per-family key sets
python "$tmp\prp-census\balance.py" "$tmp\prp-population\all" "$tmp\cfg-population\all"
python "$tmp\prp-census\colors.py" "$tmp\prp-population\all"
python "$tmp\prp-census\bytype.py" "$tmp\prp-population\all"

# 8. the viewer's own readers over both populations
dotnet run -c Release --project "$tmp\prp-reader-probe" -- `
    "$tmp\prp-population\all" "$tmp\cfg-population\all"

# 9. rebuild the census TSV + this report's numbers
python "$tmp\prp-census\build_census.py" $tmp "C:\Users\vadim\Desktop\IslandEditor-Old\docs\audit"
```

The `.prp` dump and the `.cfg` text dump both come from `file.db` (`GameFileDatabase.Open(maindata)`
→ `RdaFileSystem`), so the 23-archive override of `CFG-AUDIT.md` §4.1 is honoured: one record per
path, pointing at the archive that actually wins.

Shader line numbers refer to the shipped sources extracted under `%TEMP%\opencode\fxsrc` and
`%TEMP%\opencode\include`; the two files spot-checked against the archive are byte-identical
(`prop_plant.fx` sha256 `2E27F147…F5D4`, `prop_simple_pbr.fx` sha256 `CA44000B…5220`).
