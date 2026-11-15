# Props / vegetation / animation — runtime delivery audit, 2026-11-10

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

**Scope.** Every resource on the prop, vegetation and animation path traced from its shipped file to the
stage where it is finally consumed:

```
archive -> reader -> decoded struct -> GPU upload -> binding (root table / cbuffer / input layout) -> shader term
```

Nothing under `src/` was modified. Every row says **where the value stops**, not whether a file parsed.

**Measurement basis.**

| item | value |
|---|---|
| island measured (all runtime numbers) | `moderate_3rdparty06_01`, run session `c8ee3e46` (2026-11-10 19:54, 64×64, Anno 1800 `maindata`) |
| reader populations | `.prp` **3,405**, `.cfg` **7,927**, `.rdm` **23,790** (from `file.db`, `RdaFileSystem`) — `docs/audit/READER-PRP-2026-11-10.md`, `READER-RDM-2026-11-10.md` |
| key census | `docs/audit/READER-PRP-2026-11-10-census.tsv` (493 element names, per-key counts) |
| shader lines | `reference/shaders/1800/data/shaders/**` (extracted from `maindata`, byte-checked against the archive by the PRP audit §0) |
| prop totals on this island | **279** GPU meshes, **4,162** draw instances, **569** shipped LOD levels, 105/105 diffuse, 61/61 normal, 31/31 metallic (PropGrid) + 129/129 (placement), **197** prop textures at full level, **508.8 MiB** |
| shipped-shader props on this island | **43** Plant meshes through **15** `.fxo` variants |
| LSAO | **102** `.brp` ProbeGrids summed over **2,355** placements into a 128×128×7 volume |

Class column:

* **A** — data exists in the files, the reader never reads it.
* **B** — read/decoded, but not fully (a field, channel or record is dropped or mis-assigned).
* **C** — decoded correctly, but not uploaded, not bound, or bound to the wrong slot / not consumed by the shader.
* **D** — not in the files: generated at runtime, or genuinely absent.

---

## 1. Material keys — `.prp` / `.cfg`

The two readers are `PropDescriptor.ReadMaterial` (`src/IslandEditor.Viewer/PropDescriptor.cs:226-256`) and
`ObjectConfig.ReadMaterial` (`src/IslandEditor.Viewer/ObjectConfig.cs:327-358`). A key absent from both is
never decoded, so it cannot be uploaded either.

| # | class | resource (key → effect) | archive | reader (file:line) | last stage reached | engine evidence | concrete change |
|---|---|---|---|---|---|---|---|
| M1 | **A** | `PARALLAX_MAPPING_ENABLED`, `HEIGHT_MAP_ENABLED`, `cHeightMap`, `cParallaxScale` → parallax occlusion on every model surface | `.cfg` **5,037 / 5,173 / 4,011 / 5,106** files (`READER-PRP…census.tsv:173-177`) | `ObjectConfig.cs:327-358` — no key read | — (no field, no texture, no constant) | `model_materials.fxh:191-197` (default **true**), `model_materials.fxh:149-165` (`cHeightMap`, default `default_height.png`, default false), `model_common.fxh:86` (parallax TS view vector), `functions_parallax.fxh:14-45` (3-12 samples, offset `(-viewTS.xy/viewTS.z)*scale*0.01`) | add 3 fields to `ObjectMaterial`, resolve `cHeightMap` through `ResolveTexture`, upload to a new t-slot, write `cParallaxScale` into the prop constant block (root is **64/64** dwords today — see §8), add the tangent-space loop to `Shaders/Prop.hlsl` |
| M2 | **A** | `SELF_SHADOWING_ENABLED` → surface self-shadow | `.cfg` **5,106** files | `ObjectConfig.cs:327-358` | — | `model_materials.fxh:199-204` ("needs a height map texture"), `model_common.fxh:90-93` (`SelfShadow`, `LightTS`), same `cHeightMap` | same upload as M1; the shadow ray reuses `cParallaxScale` (the effect's name is "Parallax/Self-Shadow Scale") |
| M3 | **A** | `WIND_RIPPLES_ENABLED`, `cWindRippleTex`, `cWindRippleTiling/Speed/NormalIntensity/MeshIntensity` → UV + normal wobble, vertex displacement | `.prp` **857** files, `.cfg` **3,924** files (1,188 / 648 / 1,188 elements in `.prp`) | both readers | — | `prop_simple_pbr.fx:13` (`ENABLE_MODEL_WIND_RIPPLES`), `:156`, `:294`; `model_materials.fxh:24-26,309-365`; `functions_environment.fxh:29-76` (`cAccumulatedWind`, `cWindRippleMeshIntensity * min(cWindStrength,1.5)`) | read the define + 5 floats, resolve `cWindRippleTex`, add 4 dwords + one texture binding. Needs §2-wind constants first (M3 and W1 are the same feature) |
| M4 | **A** | `NIGHT_GLOW_ENABLED`, `cNightGlowMap` → night emissive from a second mask | `.prp` **206**, `.cfg` **5,700 / 1,175** files | both readers | — | `model_materials.fxh:288-302`, `model_common.fxh:474-512`. **Correction to `RO-PLACEMENT`:** the block's dependency is *not* "cDayNight/cTimeOfDay not recovered" — the viewer uploads both (`Dx12Viewer.Props.cs:910-911`, `ShippedPlants.cs:497-498`; values: neutral day identity + session time 0.484375). The real blockers are (a) this define + texture, (b) `cNightGlowBrightness` (`constants.fxh:129`) which **no viewer code writes**, (c) the per-instance `GetElectrifiedValue` / `GetRandomValue` (`model_common.fxh:263-264`) which ride in the instance's `modelConstant` and have no slot in `PropConstantLayout` | read define + `cNightGlowMap`; add 1 dword to cbPerFrame; carry 2 bits of per-instance state in `IslandPropInstance` |
| M5 | **A + C** | `PROP_TINT_ENABLED`, `cPropTintTex`, `cPropTintTiling`, `cPropTintIntensity` → object-local tint (independent of the terrain tint) | `.prp` **486** files carry it, **36** set it to 1 (measured over the 3,405-file dump); both `bush_moderate_01_large/medium.prp` used by this island are among them | both readers | **null SRV** at `Dx12Viewer.ShippedPlants.cs:189` (`WriteNullTexture2DSrv(…materialSlot + 3)`) — the slot *is* `cPropTintTex` (`prop_plant.fx:255-257`) | `prop_plant.fx:165-198` (define + tex + tiling + intensity), `:492-505`: `propTintSample = lerp(1, sample, cPropTintIntensity); plantColor.rgb *= propTintSample` | resolve `<cPropTintTex>` and bind it at `materialSlot + 3`. **Today the null descriptor samples 0**, so `lerp(1,0,intensity)` scales the albedo down: measured `bush_moderate_01_large.prp` has `<cPropTintIntensity>0.500000</>` → **the two bush meshes (302 instances on this island) draw at 50 % albedo** |
| M6 | **A** | `cAlignToTerrainNormal` → rotate vertices onto the terrain normal | `.prp` **768** files (Plant 486, Terrain 233, Grass 49) | `PropDescriptor.cs:247` parses the *different* key `cAdaptToTerrainNormal` | Plant: **delivered** (it is a define, honoured by the shipped `.fxo` path). Terrain/Grass: not implemented | `prop_plant.fx:202`, `:440-447` (`AdaptPropToTerrainHeight(…, normalAlign)`); `prop_terrain.fx:51`; `prop_terrain_object.fxh:124-130,200-207` | add the field to `PropMaterial`/`ObjectMaterial` and the `dyWS * terrainNormal` offset to `Prop.hlsl`'s vertex stage (Terrain/Grass only) |
| M7 | **B** | `DIFFUSE_ENABLED` on the `.prp` path | `.prp` **24 materials in 17 files** author 0 (22 still name a diffuse — the READER-PRP §3.2 "22+2" reconciles exactly) | `PropDescriptor.ReadMaterial` has no such field; `PropModels.cs:157` binds whenever a path exists; `PlacementGraphic.cs:285` derives `DiffusePath != null` | bound + sampled | `model_common.fxh:323-367` (`#else` returns `(0.5,0.5,0.5,1)`) | add `DiffuseEnabled` to `PropMaterial`, gate `ResolveTexture`, multiply the colour by 0.5 when off (the `.cfg` path already does, `PropModels.cs:676`) |
| M8 | **B** | `cGlossinessFactor` on the `.prp` path | `.prp` **225** files carry it, **82** author ≠ 1.0 | property exists (`PropDescriptor.cs:431`) but `ReadMaterial` (`:226-256`) never assigns it | `PropModels.cs:318` → `?? 1f` → `ToneMapX` → `Prop.hlsl:369` | `model_materials.fxh:89-96` (default 1.0), `model_common.fxh:530-538` (`gloss = saturate(normal.a * factor)`) | one line in `ReadMaterial`: `GlossinessFactor = Float(material, "cGlossinessFactor")` |
| M9 | **A** | `FARM_FIELD_WIND`, `cWindColorBoost`, `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `DOUBLE_SIDED`, `cUseTerrainTinting`, `cBoostTerrainTinting` | `.prp` 486-506 files each | not read by `PropDescriptor` | **delivered anyway** for Plant props: `Dx12Viewer.ShippedPlants.cs:221-234` (`ShippedLocals`) matches the document's defines against the shipped `.fxo` family, so these compile in; `WriteShippedMaterial` (`:236-262`) writes every 4-byte float by name | `prop_plant.fx:97-111,145-153,218-235` | nothing — listed so these are not re-audited as gaps. They *are* gaps for SimplePBR/Terrain/Grass props, which run `Prop.hlsl` (see M3/M6) |

**On the material-table slot order (M5).** `prop_plant.fx:255-257` declares `cPropDiffuseTex`,
`cPropNormalTex`, `cPropTintTex` in that order with no explicit registers, so the table is
`+0 cbuffer, +1 diffuse, +2 normal, +3 tint` — the same order the code already relies on for diffuse and
normal (confirmed by 105/105 diffuse and 61/61 normal props rendering with their own texture). The third
SRV is therefore the tint slot, and it is the one filled with a null descriptor.

---

## 2. Meshes — `.rdm`

Reader: `src/IslandEditor.Viewer/Assets/RdmMesh*.cs` (6 files). Upload: `Dx12Viewer.Props.cs:341-371`
(56 B stride) and `ShippedPlants.cs:190-198` (raw stride, for the shipped path).

| # | class | resource | archive | reader (file:line) | last stage reached | engine evidence | concrete change |
|---|---|---|---|---|---|---|---|
| R1 | **delivered** | LOD ladder `<stem>_lod0..4.rdm` | 20,117 of 23,790 `.rdm` paths carry `_lodN` | `PropLod.cs:17-22`; `PropModels.cs:1090-1121` | uploaded `Dx12Viewer.Props.cs:1123-1139`, selected `PropLod.cs:28-57`, drawn `:1142-1157`; **569 levels** on this island | `0x141e7ec90` (naming), `0x141e50380` (selection), `141d82e80..96` (nearest shipped), `141e503b1` (`mov ebx,5`) | two residual defects, not missing data: the shadow pass still draws level 0 only (`RO-PROP` LOD line), and `LevelPath` needs `_lod0.` so a `.cfg` that names `_lod1.rdm` directly gets no ladder (165 `_lodN_<suffix>` files + 615 stems with a hole, `READER-RDM §6`) |
| R2 | **B** | skin: `W`/`I` semantics, `root+0x0C` skin block, `meta+0x18` skeletonIndex | 612 `.rdm` carry `W`, 2,787 carry `I` (population); **63 meshes** on this island | `RdmMesh.Descriptors.cs:23-26` names them; `RdmMesh.Attributes.cs:44-80` has **no case 6/7**; `RdmMesh.cs:239-242` only records that a skin exists | bind pose; reported once (`RdmMesh.Reporting.cs:70-100`) | `W`=BLENDWEIGHT / `I`=BLENDINDICES, engine table `0x1451fd4a0` (`READER-RDM §2`); skinning itself at `model_common.fxh:140-141` (`GetWorldMatrix`) | decode `W`/`I` into the vertex struct and upload them (a second vertex buffer is enough for the bind pose to be *correct*); the skeleton evaluation is the separate step, blocked on the `.rdm` skin block layout being unestablished |
| R3 | **B (and mis-assigned)** | second UV set (`T` ×2) | **157** `.rdm` (e.g. `0123445` 133 files, `01234455` 12) | `RdmMesh.Attributes.cs:62-65`: `uv = ReadVector2(…)` on **every** `T` descriptor, so the **second** `T` overwrites the first | uploaded as `uv` → sampled at t0 | `model_common.fxh:163` `output.TexCoord2 = input.TexCoord2`; needed by `functions_pbr.fxh:45-53` ("the mesh needs a second UV channel") and by VAT | keep `Uv0`/`Uv1`. This is a correctness bug today: those 157 meshes sample the diffuse with **UV1**, and the AO/VAT features that need UV1 cannot be added until both survive the reader |
| R4 | **B** | `meta` records 1…N (a `.rdm` can hold N sub-meshes) | 415 files / 3,911 meshes, of which **120 files / 1,139 meshes reachable** | `RdmMesh.cs:190-263` reads record 0 only | only record 0 drawn | engine allocates one mesh per record (`READER-RDM §7 F1`, `chunk-18.c:138832`, `:139023-139050`) | loop the record, return sub-meshes, `PropModels.cs:119` makes one model each |
| R5 | **D** | VAT (Houdini vertex-animation textures) | — | `RdmMesh.cs:180-184` rejects `metaAnim` clips **by name** (2,340 clip files, correctly classified) | — | `model_vertex_anim.fx:190-270` (`cVtxAnimPosTex`, `PosTex2`, `ColorTex`, `NormalTex`, `RotTex`); `model_common.fxh:124-132` | **nothing to deliver in Anno 1800.** The vertex stride equals the descriptor sum on 21,450/21,450 files (no hidden per-vertex stream, `READER-RDM §2`), and **no** shipped `.prp`/`.cfg` carries any `cVtxAnim*` key (census: 0 rows). Re-open only if a pack adds the keys |
| R6 | **D** | light probes in `.rdm` | — | — | — | probes live in `.brp` (`PROP-MODELS.md §5`), see P1 | nothing |
| R7 | **B** | `meshInfo.material` sanity, index range | 21,450 files | `RdmMesh.Instances.cs` merges instances; `max index < vertex count` is **not** checked (`READER-RDM §3`) | — | — | add the two assertions; they hold on 21,450/21,450 shipped files, so they only fire on modded data |

---

## 3. Vegetation scatter, clusters, ground objects

| # | class | resource | archive | reader (file:line) | last stage reached | engine evidence | concrete change |
|---|---|---|---|---|---|---|---|
| V1 | **B + not consumed** | `prop_sets.xml` — the procedural ground scatter | `data/config/engine/prop_sets/prop_sets.xml`, **2,089 lines**: 20 `GroundType`s, **12** `PropSet`s, **227** `Prop` specs (Radius, ThresholdMin/Max, GroundType, Probability, Min/MaxScaleFactor, AdaptTerrainHeight) | `GameBootSequence.cs:115` reads the bytes into `GameBootData.PropSets`; `GameBootData.PropSets` has **no other consumer**; `IslandSceneLoader.cs:644-659` reads the text only to test that the set name appears (`PropSetLists`) | one `RO-PROP-SET` line per island (`PropModels.cs:886-893`) | `CPropSet::Load 0x141e03c50` (not decompiled) — the *data* is fully specified in the XML, so a faithful scatter is possible from the file alone | parse sets → per size class, for each covered ground texel, pick a `Prop` by `Probability`, scale by `Min/MaxScaleFactor`, emit an instance. This island selects set **"Moderate"** |
| V2 | **D** | `_fusedprop` cluster meshes | **0** files in `maindata` match `fused` (`RdaConsole list <game> fused --all` → "0 shown"; the 37 `_cluster` hits are unrelated ornaments) | — | — | distance clusters are **built at runtime**: `distance_cluster_atlas_packer.fx:30-33` writes `RWTexture2D` BC3/BC1 atlases, consumed by `distance_cluster.fx` (`cbDistanceCluster`, `DClusterMaterial`) | the `RenderOmission` wording ("the merged cluster meshes (`_fusedprop`) … are not built") is right about the gap but the name suggests shipped files that do not exist. Renaming it to "distance-cluster atlas not built" would stop the next reader looking for `_fusedprop.rdm` |
| V3 | **delivered** | ground objects from the `.tmc` pages | — | `IslandSceneLoader` ground-object path | drawn: **502** instances over 4 grass/reed files on this island | — | nothing — listed so the working half of the vegetation path is not mistaken for the gap. The gap is the *procedural* scatter on top (V1) |

---

## 4. Probes and particles

| # | class | resource | archive | reader (file:line) | last stage reached | engine evidence | concrete change |
|---|---|---|---|---|---|---|---|
| P1 | **C (partial)** | `.brp` `Prop/ProbeGrid` → `cOcclusionProbeTex` (LSAO) | 102 grids resolved on this island | `OcclusionProbeVolume.cs:12-59` (Dimensions, GridOriginRS, VoxelSizeRS, per-voxel `Occlusion` float4) | encoded `:90-102`, summed `:79-87`, uploaded `Dx12Viewer.OcclusionVolume.cs:101-137` as R8G8B8A8_SNorm 128×128×7, bound at **t22** `ShippedPlants.cs:394-395`, constants `:156-160` | `constants.fxh:331` (t22), `functions_lighting_base.fxh:382-385,743-788,826` (`if (cLSAOFactor > 0) lsao = SampleLSAO(…)`) | **delivered for the shipped paths** (plants + terrain) and **absent from the viewer's own `Prop.hlsl`**: that root signature is at 64/64 dwords and `Prop.hlsl` has no t22. Fix = merge the two tables, then add the sample. Open sub-gaps: the column-height producer `[r15+0x28]` is NOT FOUND (CoarseHeightMap stands in, printed), the directional turn uses the placement rotation (INFERRED) |
| P2 | **A** | `.rdp` particle / effect documents (incl. every waterfall) | `data/graphics/effects/**/*.rdp` | **no reader exists** — `IslandFileAudit.cs:148` states it; `IslandReferenceAudit.cs:288` classifies `.rdp` as "not needed" | — | `particle.fx`, `constants_particle.fxh`, `functions_particle.fxh` (all shipped) | write the `.rdp` reader (the header is pseudo-XML per `IslandFileAudit.cs:148`), then a particle pass. Waterfalls are the visible case (`RO-WATER` "waterfalls") |
| P3 | **delivered, wrong by line** | `.brp` also carries `LowPolyData` (distance clusters) | — | `PropModels.cs:94-101` classifies a `.brp`-only prop as not drawable and says so | — | — | correct today: a `.brp` names no display mesh |

---

## 5. Textures

| # | class | resource | archive | reader (file:line) | last stage reached | engine evidence | concrete change |
|---|---|---|---|---|---|---|---|
| T1 | **delivered** | diffuse `<stem>_0.dds`, normal, `cModelMetallicTex` (R metallic, A AO), shipped BC mip chains | `data/graphics/**/<stem>_N.dds`, `N` = texture-quality level | `PropModels.ResolveTexture:1124-1152`, `TextureQuality.Resolve:47-60`; `Dx12Viewer.PropTextureBudget.cs:21-56` | uploaded as the **shipped BC blocks with the file's own mips** (`UploadRawDds:87-121`), bound at t0 / t3-4 / t2-3 | `0x141ec1750`/`0x141ec1830` (level step), `03_psProp.asm:361-386` (metallic) | nothing. 105/105 + 61/61 + 31/31 + 129/129 resolved; 197 full-level textures, 508.8 MiB |
| T2 | **A** | `cHeightMap`, `cNightGlowMap`, `cWindRippleTex`, `cPropTintTex`, `cSeparateAOTex`, `cSpecularColor` | in the same `.prp`/`.cfg` materials as M1-M8 | not read | — | see M1-M8 | read the key, resolve `_0.dds`, upload, bind. `cHeightMap` (4,011 `.cfg` files) is the highest-value one |
| T3 | **C** | TMMU budget / residency | — | `TextureMemoryBudget.cs:33-60` (`0x141dec590` budget, `0x141dece80` accept rule) | `Accept` consulted per texture (`Dx12Viewer.PropTextureBudget.cs:32-48`) | `TextureManager_ResolveDowngradedPath 0x141ec1830` (coarsest level ≤2) | **no eviction and no idle downgrade**: `_propTextureResources` (`Dx12Viewer.cs:474`) is append-only and nothing is ever released, so the engine's 150-frame downgrade never happens (`RO-TMMU-ORDER`, printed). The engine's list sort key `0x141ceeaa0` and size fn `0x141dba420` are still undecompiled — that is the blocker, not the budget |

---

## 6. Where the chain actually breaks — one line per stage

| stage | what is lost there |
|---|---|
| **archive → reader** | 10 material keys never looked up (M1-M6, M9 on the non-Plant path); `.rdp` has no reader (P2); `prop_sets.xml` contents never parsed (V1) |
| **reader → decoded** | `W`/`I` (R2), the second `T` (R3, and it *replaces* UV0), `meta` records 1…N (R4), `cGlossinessFactor` on `.prp` (M8), `DIFFUSE_ENABLED` on `.prp` (M7) |
| **decoded → uploaded** | nothing lost on the prop path: every decoded vertex, index, instance and texture reached the GPU in this run (279 meshes, 4,162 instances, 197 textures) |
| **uploaded → bound** | `cPropTintTex` bound to a **null SRV** (M5); LSAO not bound in `Prop.hlsl` (P1); wind constants (`cWindDirection`, `cWindStrength`, `cAccumulatedWind`) and `cNoiseTex2` never written/bound (W1 below) |
| **bound → shader term** | parallax, self-shadow, wind ripples, night glow, prop tint (Plant only), terrain-normal alignment for Terrain/Grass, skinning, VAT, particles — each is a term the viewer's own shader does not have |

### W1 — the wind constants (new finding, not previously isolated)

The `RO-SHIPPED-PLANT` line says "wind constants are not read yet (no sway)". Measured, the shipped
inputs exist:

| constant | shipped source | viewer |
|---|---|---|
| `cWindStrength` | `<WindStrength>` — **89 of 116** extracted ambient documents, values 0.6 … 4; this island's `Moderate_01.xml` = **1.111** | parsed into the *water* settings (`AmbientSettings.cs:60-61,194-195`) and **never written to cbPerFrame** |
| `cWindDirection` | `<WindDirection><x/><y/></>` — **7 of 116** documents, always immediately above `<WindStrength>` (e.g. `moderate_session_2.xml` = (1, 0)); **absent from `Moderate_01.xml`** | never parsed |
| `cAccumulatedWind` | not stored anywhere; `constants.fxh:29-30` states it equals `cTimer.x * -cWindDirection.xy * cWindStrength` | never written |
| `cNoiseTex2` (t7) | `constants.fxh:312`; the texture path is not in any `.prp`/`.cfg` key | never bound |

Consequence on this island: `ComputeFieldWind` (`functions_prop.fxh:230-301`) multiplies its displacement by
`cWindDirection * cWindStrength` = **0**, so the 2 `bush_moderate` meshes (302 instances) and the 486 farm
props do not sway, and `colorBoost = 1 + 0*cWindColorBoost` leaves the albedo untouched. The shipped
`ComputeWind` is commented out in the shipped header (`functions_prop.fxh:221-228`), so **field wind is the
only wind path** in 1800 plants.

---

## 7. Not defects (recorded so they are not re-audited)

| item | why |
|---|---|
| `cAdaptToTerrainNormal` | read (`PropDescriptor.cs:247`), uploaded as `ToneMapW` bit 2, consumed (`Prop.hlsl:392,408,461`) |
| `cTerrainTexRepetition`, `cNormalSkirtHeight`, `cUseTerrainGrit`, `ENABLE_TERRAIN_MATERIAL` | read, uploaded, consumed (`Prop.hlsl:416-466`) |
| `DOUBLE_SIDED`, `cShadowAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor` | read, delivered (`Dx12Viewer.Props.cs:238-247`, `Prop.hlsl:543-560`) |
| prop normal map divisor 255 vs 127 | `RO-PROP`; both candidate rules differ by ≤0.008/component (`READER-RDM §5`); the data rejects `2b/127-1` outright (mean `|v|` 2.63) |
| `.brp`-only props not drawn | a `.brp` names no display mesh |
| 0 `_fusedprop` files | see V2 — clusters are runtime-built |
| no VAT reachable | see R5 |

---

## 8. Ranked fix list

Ordered by (visible effect) / (effort). "Root cost" refers to the prop root signature, which is at the
**64/64 DWORD limit** — the constraint that decides whether a new float can be added at all.

| rank | fix | class closed | measured population | effort | why here |
|---:|---|---|---|---|---|
| **1** | Bind `cPropTintTex` at `ShippedPlants.cs:189` (resolve the `<cPropTintTex>` key, `ShippedSrv(...)` instead of `WriteNullTexture2DSrv`) | M5 | 36 `.prp`; **302 instances** on this island | **S** (3 lines, no root cost — the slot already exists) | today every affected plant draws at `1 - cPropTintIntensity` of its albedo (0.5 measured). It is also sampling a null descriptor, which the debug layer flags |
| **2** | Stop `RdmMesh.Attributes.cs:62-65` overwriting `Uv` with the second `T`; keep `Uv0`/`Uv1` | R3 | **157** meshes | **S** | a correctness bug: those meshes are textured with UV1 today, and UV1 cannot be plumbed while it is clobbering UV0 |
| **3** | `cGlossinessFactor` in `PropDescriptor.ReadMaterial` | M8 | **82** files author ≠ 1.0 | **S** (one line) | authored gloss is ignored on `.prp` props; the effect default (1.0) is a defensible neutral, so this is cheap accuracy |
| **4** | `DIFFUSE_ENABLED` field on `PropMaterial` + gate `ResolveTexture` + the ×0.5 constant | M7 | **24** materials / 17 files | **S** | same shape as the `.cfg` path, which already does it |
| **5** | Parallax + self-shadow: read `PARALLAX_MAPPING_ENABLED`, `HEIGHT_MAP_ENABLED`, `cHeightMap`, `cParallaxScale`, `SELF_SHADOWING_ENABLED`; upload the height map; port `functions_parallax.fxh:14-45` | M1, M2, T2 | **5,037 / 5,173 / 4,011 / 5,106** `.cfg` files | **L** (needs cbuffer room: move `ShadowBlock` to a CBV descriptor range to free 4 dwords, or drop the unused `post.w`) | the single largest population on this list and it changes how every wall, rock and hull reads |
| **6** | Wind: write `cWindStrength` (shipped, already parsed), derive `cAccumulatedWind` per `constants.fxh:29-30`, bind `cNoiseTex2` | W1, M3 | 2 bush meshes / 302 instances here; 486 farm props + 857 ripple `.prp` population-wide | **M** (2 dwords + 1 texture; `cNoiseTex2`'s path is the only unknown) | unlocks both the field wind and `WIND_RIPPLES_ENABLED`; no new root dword needed if `cAccumulatedWind` packs into an existing `float2` pad |
| **7** | Decode `W`/`I` and upload them (bind pose correctness), then evaluate the skeleton | R2 | 612 / 2,787 files; **63** meshes here | **M / L** | 63 warped-in-bind-pose meshes on one island (towers, quays, boats); the decode half is mechanical, the skeleton half needs the `.rdm` skin block |
| **8** | `meta` records 1…N | R4 | 120 reachable files / **1,139 meshes** | **M** | whole sub-meshes are missing (harbour tanks, 258-part mining structures) |
| **9** | `prop_sets.xml` scatter | V1 | 12 sets / 227 specs; set "Moderate" here | **L** | the procedural vegetation layer; the data is complete, only the dispatcher is missing |
| **10** | `.rdp` reader + particle pass; LSAO in `Prop.hlsl` (after the table merge from #5) | P2, P1 | waterfalls; every non-Plant prop | **L** | lowest ratio, but it is the last item that makes *all* props use one shading path |

---

## 9. What stays UNKNOWN, and what was tried

| question | status | tried |
|---|---|---|
| `_fusedprop` meshes | **not in files** | `RdaConsole list <game> fused --all` → 0; `_cluster` → 37 unrelated ornaments; shader `distance_cluster_atlas_packer.fx` shows runtime BC atlas construction |
| VAT payloads | **not in files** | `.rdm` vertex stride == descriptor sum on 21,450/21,450 (`READER-RDM §2`); census has **0** `cVtxAnim*` rows over 3,405 `.prp` + 7,927 `.cfg` |
| light probes in `.rdm` | **not there** | `.brp ProbeGrid` is the carrier (`OcclusionProbeVolume.cs:8-9` cites `0x141efc0e0`, `0x141f36607`) |
| `cNoiseTex2` texture path | **UNKNOWN** | not a `.prp`/`.cfg` key in the census; not in the ambient documents; `constants.fxh:312` names it but not its file |
| `cWindDirection` for this island | **NOT FOUND in `Moderate_01.xml`** | full 111-line dump of the document; all 116 ambient documents extracted and grepped — the field ships in 7, all session/FPP documents |
| `cNightGlowBrightness` producer | **UNKNOWN** | `constants.fxh:129` declares it; no store recovered; viewer never writes it |
| skin block layout (`root+0x0C`) | **UNKNOWN** | `RdmMesh.Reporting.cs:80-87` records the shape (1 record × 32 B → 15 × 84 B) without a field map |
| per-key island reachability | **not measured** beyond the two bushes | file counts are population-wide; the 301-island placement scan would have to be joined per key (`READER-PRP §8` item 5 lists this as open) |
| LSAO column height `[r15+0x28]` | **UNKNOWN** | `OcclusionProbeVolume.cs:98` records it; CoarseHeightMap stands in and is printed |
| TMMU sort key / size fn | **UNKNOWN** | `0x141ceeaa0`, `0x141dba420` undecompiled (`RO-TMMU-ORDER`) |

---

## 10. Reproduce

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"

# the runtime numbers in §0 (props, textures, LSAO, variants)
IslandViewer $game moderate_3rdparty06_01 --size 64x64 --screenshot frame.png
%LOCALAPPDATA%\IslandEditor\log\runs\<session>\events.jsonl   # 'props    ', 'placement ', 'shipped  ', 'texture  ' lines

# the key populations (this document re-measured two of them)
$prp = "$env:TEMP\opencode\prp-population\all"        # 3,405 flat .prp, from file.db
$ps  = "$env:TEMP\opencode\propsets.txt"              # RdaConsole read … /prop_sets/prop_sets.xml
$amb = "$env:TEMP\opencode\windprobe"                 # 116 ambient documents

# _fusedprop / _cluster / distance_cluster
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe list $game fused --all
```
