# Anno 1800 — `.cfg` object configs, `.prp` material keys, decals

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-10 (newest merged source; the live dispatch doc is 2026-11-27)
Supersedes: `anno1800/engine/ANNO1800-CFG-DECALS.md`, `anno1800/island/CFG-AUDIT.md`,        Superseded by: -
`anno1800/island/OBJECT-CONFIG.md`, `audit/READER-PRP-2026-11-10.md`
Primary elsewhere: `engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md` (live — the 31-entry ConfigType table
`0x145f047c0`, the `<Config>` list reader `0x141c98090`, the factory `0x141e5a9f0`, the 28 per-type serializers,
the 2026-11-27 per-type unread-tag check, `.rdm` skeleton/BONELINK §4, `ShaderID` → effect §5). This file does not
repeat that table; it links it. Companion data: `audit/READER-PRP-2026-11-10-census.tsv` (493 rows, stays a file).
Related: PseudoXML grammar → [`ANNO1800-02-PSEUDOXML.md`](ANNO1800-02-PSEUDOXML.md); `.rdm` meshes →
[`ANNO1800-04-RDM-MESH-SKELETON.md`](ANNO1800-04-RDM-MESH-SKELETON.md); prop pixel shading →
[`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md); terrain bake (`Terrain-Baked` decals) →
[`ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`](ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md); archive override →
[`ANNO1800-01-CONTAINERS-FILEDB.md`](ANNO1800-01-CONTAINERS-FILEDB.md); pass list →
[`ANNO1800-16-RENDERER-CORE.md`](ANNO1800-16-RENDERER-CORE.md).
Ledger rows: none yet — proposed rows in §Z

Everything here is Anno 1800. Labels: **CONFIRMED** (address + instruction, or population data counts),
**INFERRED**, **OPEN**, **NOT FOUND**. Labels are carried unchanged from the sources.

## 0. Section map

| old doc § | new § |
|---|---|
| CFG-AUDIT §0 Findings | §1.1 |
| CFG-AUDIT §1 What the reader consumes | §3.1 |
| CFG-AUDIT §2 Coverage by ConfigType | §4.1 |
| CFG-AUDIT §3.1 `MATERIAL` unread tags | §4.2 |
| CFG-AUDIT §3.2 `MAIN` bounding box | §4.3 |
| CFG-AUDIT §3.3 animation/sequence/particle/decal/light | §4.4 |
| CFG-AUDIT §4 Reachability, §4.1 asset document in 23 archives | §8 |
| CFG-AUDIT §5 "is everything read?" | §4.5 |
| CFG-AUDIT §6 Reproduce | §9 |
| OBJECT-CONFIG §1 The chain | §2 |
| OBJECT-CONFIG §2 Why the tree and not a regex | §3.2 |
| OBJECT-CONFIG §3 Cutout volumes | §3.4 |
| OBJECT-CONFIG §4 Material fields the viewer binds | §3.3 |
| OBJECT-CONFIG §5 Not applied, and reported | §3.5 |
| OBJECT-CONFIG §6 Texture resolution | §3.6 |
| READER-PRP §0 Populations and self-checks | §1.2 |
| READER-PRP §1 How the engine binds a config key | §5.1 |
| READER-PRP §2.1–§2.3 Census | §5.2–§5.4 |
| READER-PRP §2.4 Section markers | §5.5 |
| READER-PRP §3.1–§3.4 Reader defects | §5.6 |
| READER-PRP §4 `<Type>` → effect | §5.7 |
| READER-PRP §5 `<Colors>` | §5.8 |
| READER-PRP §6 Ranked fix list | §5.9 |
| READER-PRP §7 Doc corrections | §C |
| READER-PRP §8 UNKNOWN | §O |
| READER-PRP §9 Reproduce | §9 |
| CFG-DECALS Population | §6.1 |
| CFG-DECALS `Terrain` decals: `decal_pbr.fx` | §6.2 |
| CFG-DECALS `Terrain-Baked` | §6.3 |
| CFG-DECALS Engine passes | §6.4 |
| CFG-DECALS Decal mesh `FUN_141e6a490` | §6.5 |
| CFG-DECALS Not established | §O |

## 1. Populations

### 1.1 `.cfg` — every shipped object config (CONFIRMED, data counts)

**7,927 files / 156,481,998 B** from the retail `maindata`, parsed with the viewer's own reader
(`IslandViewer --cfg-audit`, `ObjectConfig.Read` over `PropNode.Parse`).

- **7,927 / 7,927 `.cfg` files parse**, 0 read failures, 0 empty files, 0 undecodable.
- 7,221 configs carry a drawable node (`MODEL`, `PROP` or `FILE`); 668 carry only a non-drawable `ConfigType`
  (`PARTICLE`, `DECAL`, `LIGHT`, `CLOTH`, …).
- **0 configs have an unknown node, 0 rejected by the parser.** The 38 without a graphic are a single `MAIN` node with
  only the bounding box (`Center/Extent/Radius/Mass/Drag`, extent 0.5) — placeholder/empty objects, e.g.
  `data/graphics/emptydummy/emptydummy.cfg` and the `irrigation_channel_empty_01.cfg` family: valid documents with
  nothing to draw, not reader failures.
- The population holds **24 distinct `ConfigType`s** (of the engine's 31 table entries, dispatch doc §1) and
  **396 distinct tag names**, **4,135,054 tag occurrences**. The 2026-11-27 engine-table load counts **261,955 config
  nodes** (dispatch doc §2a).

### 1.2 `.prp` / `.brp` / `.cfg` populations and the three self-checks (CONFIRMED, 2026-11-10)

Audit of `src/IslandEditor.Viewer/PropDescriptor.cs`, `src/IslandEditor.Viewer/ObjectConfig.cs`,
`src/IslandEditor.Viewer/PlacementGraphic.cs` and the consumer `src/IslandEditor.Viewer/PropModels.cs` against the
whole shipped population (nothing under `src/` was modified, so no island gate was re-run; every item in §5.9 is a
reader finding with its population count, not a change with a render result).

| population | files | elements | distinct element names | source |
|---|---:|---:|---:|---|
| `.prp` (text prop descriptors) | **3,405** | 127,555 | **167** | `file.db` → `RdaFileSystem`, one record per path |
| `.brp` (binary prop documents) | 3,424 | — | — | not a display descriptor (no mesh); out of scope |
| `.cfg` (object configs) | **7,927** | 4,127,127 | **390** | same index |

Every `.prp` and every `.cfg` was read (not a 200-file sample). `.prp` are 6,829 text/binary descriptor records, of
which 3,405 are the text form. Census TSV: `audit/READER-PRP-2026-11-10-census.tsv`, one row per element name
(493 rows: 167 `.prp` names ∪ 390 `.cfg` names; columns `prp_elements / prp_files / cfg_elements / cfg_files / reader /
field / evidence`).

1. **Tokeniser agreement.** An independent tokeniser counts 4,127,127 elements over the 7,927 `.cfg`; 4,127,127 + 7,927
   (the root node, which the cfg audit counts) = 4,135,054 exactly. 390 vs 396 names: the six extra names in
   `cfg-tags.tsv` are the five **self-closing** spellings (`Name/`, `FileName/`, `TextureAtlas/`, `ColorGraph/`,
   `LightTexture/`) plus the empty root name (§5.6.4).
2. **Grammar balance.** All 3,405 `.prp` and 7,927 `.cfg` balance under the engine's rule (a tag whose first byte is
   `/` closes): **0 unbalanced, 0 opens without a close**.
3. **The viewer's own readers over both populations** (`prp-reader-probe`): 3,399/3,405 `.prp` parsed, 7,889/7,927
   `.cfg` parsed (the 38 are the `MAIN`-only placeholders of §1.1). Field counts match the census exactly —
   `DOUBLE_SIDED=1` 155/155, `GLOW_ENABLED=1` 1,395/1,395, `METALLIC_TEX_ENABLED=1` 2,011/2,011, `NORMAL_ENABLED=1`
   2,241/2,241, `Colors.Count>0` 326/326.

Population `MODEL` counts: 20,824 `MODEL` nodes and 24,009 `MODEL` materials read (READER-PRP, independent
tokeniser) — the dispatch doc §2a counts 19,603 `MODEL` config nodes; see §C row 9.

## 2. The chain: placement → asset → `.cfg` → mesh/material (CONFIRMED, shipped bytes)

```
island .a7m  AreaManagerData→StaticPlacements[j]   GUID / Variation / Position / Direction
                              │
data/config/gamedata/*assets.xml  <Asset><GUID>…<Variation>…  →  data/…/<object>.cfg
                              │
<cfg> <Config><ConfigType>MAIN</ConfigType>
        ├── <Models><Config><ConfigType>MODEL</ConfigType>
        │       ├── <Materials><Config><ConfigType>MATERIAL</ConfigType>   ← the surface material
        │       └── <FileName>data\…\<mesh>_lod0.rdm</FileName>
        └── <PropContainers><Config><ConfigType>PROPCONTAINER</ConfigType>
                └── <Props><Config><ConfigType>PROP</ConfigType>
                        ├── <FileName>data\…\<prop>.prp | <prop>.cfg</FileName>
                        └── <Position.*> <Rotation.x/y/z/w> <Scale.*>
```

Example island for the per-island numbers below: the 1,198 `AreaManagerData` static placements of
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m`, 142 resolved `.cfg`/`.prp`
configs, 225 `MODEL` nodes (one island's subset, not the population — §C row 8).

`.cfg` is the engine's tolerant pseudo-XML: every element closes with `</Config>` (or `</>`); the tokeniser in
`PropDescriptor.PropNode` handles it because it only tests the first byte of a close tag (`FUN_14008c860`,
`readers/READER-FILEDB.md` §3; grammar in [`ANNO1800-02-PSEUDOXML.md`](ANNO1800-02-PSEUDOXML.md)). Viewer reader:
`IslandEditor.Viewer/ObjectConfig.cs` plus `IslandEditor.Viewer/PlacementGraphic.cs` for the `PROP` walk. The engine's
own loader (`<Config>` list reader `0x141c98090` → factory `0x141e5a9f0` → `vtable[+0x38]` serializer) is in the
dispatch doc §1–§2; the viewer's engine-table loader is `src/IslandEditor.Viewer/EngineConfig/` (dispatch doc §2a).

## 3. The viewer's `.cfg` reader (`ObjectConfig`)

### 3.1 What the reader consumes (CFG-AUDIT, 2026-11-07)

| ConfigType | fields read | reader |
|---|---|---|
| `MAIN` | `ConfigType` (classifies the file) | `ObjectConfig.Collect` |
| `MODEL` | `FileName`, `Materials`/`Material`, `Transformer` | `ObjectConfig.Collect` |
| `MATERIAL` | `cModelDiffTex`, `DIFFUSE_ENABLED`, `cModelNormalTex`, `cModelMetallicTex`, `NORMAL_ENABLED`, `METALLIC_TEX_ENABLED`, `cDiffuseColor.r/g/b`, `cAlphaRef`, `CUT_OUT_WATER`, `CUT_OUT_TERRAIN`, `ALPHA_BLEND_ENABLED`, `cGlossinessFactor`, `GLOW_ENABLED`, `cEmissiveColor.r/g/b`, `Name` | `ObjectConfig.ReadMaterial` |
| `PROP` | `FileName`, `Position.*`, `Rotation.*`, `Scale.*` | `ObjectConfig.Collect` |
| `FILE` | `FileName`, `Transformer` (orientation) | `ObjectConfig.Collect` |
| `ORIENTATION_TRANSFORM` | `Position.*`, `Rotation.*`, `Scale`/`Scale.*` | `ObjectConfig.ReadOrientation` |
| `COLOR_TRANSFORM` | `StartInvisible`, `ApplyAlways`, `State/Color.a` | `ObjectConfig.ReadStartInvisible` |
| `CLOTH` | counted only, then reported as an omission | `ObjectConfig.Collect` |
| any other type | recorded as the file's non-drawable type | `ObjectConfig.Collect` |

`ShaderID`, `VertexFormat` and `cDiffuseColor` are additionally read by the failure-marker debug mode
(`FailureMarkers.cs:133-158`); they do not take part in a normal frame. (The 2026-11-27 dispatch doc §5 adds the
ShaderID-6 decal pass `PropModel.ModelDecal`, so this statement is older than that change — §C row 6.)

### 3.2 Why the tree and not a regex (CONFIRMED, shipped files)

Reading the first `<cModelDiffTex>` in the text and applying it to every `.rdm` the file names is wrong on three facts:

| fact | shipped evidence |
|---|---|
| a `.cfg` holds **several** `MODEL` nodes with **different** materials | `data/dlc01/graphics/buildings/3rd_party/3rd_party_06/3rd_party_06_main_tower_01.cfg` — 4 `MODEL` nodes, materials `3rd_party_06_rework_diff` / `3rd_party_06_02_rework_diff` / `3rd_party_06_diff` |
| one `MODEL` node is **not a surface at all** | `…/quay_system_02/quay_system_02_element_02_var_02.cfg`, §3.4 |
| the config also names meshes it does **not** draw in one pose | `…/anim/…_walk01.rdm`, `…_idle01.rdm`, `…_cloth.rdm` — animation clips and cloth, spawned/skinned by other systems |

Measured over the 142 resolved configs of the example island: 225 `MODEL` nodes, 5 cutout `MODEL` nodes, 6 materials
with no `cModelDiffTex`, 2 with `DIFFUSE_ENABLED` ≠ 1, 167 with `NORMAL_ENABLED=1`, 135 with `METALLIC_TEX_ENABLED=1`.

### 3.3 Material fields the viewer binds

| shipped key | where | what the viewer does |
|---|---|---|
| `<DIFFUSE_ENABLED>` | `MATERIAL` | `1` (or absent): bind `cModelDiffTex`. `0`: no texture, albedo = the shader's `(0.5,0.5,0.5,1)` constant — the white 1×1 default times `cDiffuseColor * 0.5` gives the same number because `pow(1, 2.2) == 1` (`include/model_common.fxh:325,361`; `model_common.fxh:323-367` `#ifdef DIFFUSE_ENABLED` samples, `#else` returns `float4(0.5,0.5,0.5,1)`; `ObjectConfig.cs:330-339`) |
| `<cModelDiffTex>` | `MATERIAL` | authored `.psd`/`.png` → `<stem>_0.dds`, the full-resolution file of the shipped `_0`/`_1`/`_2` split-mip ladder, sampled at `t0` |
| `<NORMAL_ENABLED>` / `<cModelNormalTex>` | `MATERIAL` | bound at `t3`, decoded as `include/model_common.fxh:392-460`: `xy = 2n-1`, `z = sqrt(1-saturate(dot(xy,xy)))`, frame `(T, B, N)` with T and B negated (`prop_simple_pbr.fx:165-166`); tangents are the `.rdm` `G4b`/`B4b` semantics |
| `<cDiffuseColor.r/.g/.b>` | `MATERIAL` | multiplied into the albedo (`Albedo = Diffuse.rgb * cDiffuseColor`, `include/model_common.fxh:385`) |
| `<cAlphaRef>` | `MATERIAL` | cutout threshold; absent → the shader's hardcoded `ALPHA_REF 0.3` (`include/model_materials.fxh:39`) |
| `<CUT_OUT_WATER>` / `<CUT_OUT_TERRAIN>` | `MATERIAL` | cutout volume, §3.4 — not drawn (`ObjectConfig.cs:349`) |
| `<VertexFormat>` | `MATERIAL` | cross-checked against the `.rdm` descriptors; a format without `T` is not drawn |
| no texture key at all | `MATERIAL` | not drawn: only `cDiffuseColor`, `cGlossinessFactor`, `cMetallicLowPoly`, `cGlow` leave nothing to sample. Shipped case: the `1x1_ground_decal_01_lod0.rdm` "mining blocker" MODEL in `3rd_party_06_platform_trim_complete_01.cfg` (`<ShaderID>18</ShaderID>`), spawned at `<Scale>21.838013</Scale>` — drawn with the white default it paints a 22-unit white quad over the harbour |
| `<Transformer>/<ConfigType>ORIENTATION_TRANSFORM` (`Position`, `Rotation` quaternion, `Scale`) | `MODEL` | composed into the instance transform |
| `<Position.*>`, `<Rotation.x/y/z/w>`, `<Scale.*>` | `PROP` | composed with the placement's own position and yaw |

`cGlossinessFactor` is filled for `.cfg` at `ObjectConfig.cs:353` and for `.prp` at `PropDescriptor.ReadMaterial` (§5.6.3, fixed 2026-11-28).

### 3.4 Cutout volumes — the pure-black slabs (CONFIRMED, shipped bytes + viewer DDS reader)

`data/graphics/buildings/3rd_party/quay_system_02/quay_system_02_element_02_var_02.cfg` has two `MODEL` nodes:

```
<Config><ConfigType>MODEL</ConfigType>
<Materials><Config><ConfigType>MATERIAL</ConfigType>
<Name>quay_02_baked</Name><ShaderID>8</ShaderID>
<VertexFormat>P4h_N4b_G4b_B4b_T2h</VertexFormat>
<DIFFUSE_ENABLED>1</DIFFUSE_ENABLED>
<cModelDiffTex>…/quay_system_02/maps/quay_system_02_01_diff.psd</cModelDiffTex>
<cModelNormalTex>…/quay_system_02/maps/quay_system_02_01_norm.psd</cModelNormalTex>
<cDiffuseColor.r/g/b>1.0/1.0/1.0
<FileName>…/rdm/quay_system_02_element_02_var_02_lod0.rdm</FileName>

<Config><ConfigType>MODEL</ConfigType>
<Materials><Config><ConfigType>MATERIAL</ConfigType>
<Name>quay_02_baked</Name><ShaderID>5</ShaderID>
<VertexFormat>P4h</VertexFormat>
<CUT_OUT_TERRAIN>0</CUT_OUT_TERRAIN>
<CUT_OUT_WATER>1</CUT_OUT_WATER>
<FileName>…/rdm/quay_system_02_element_02_cutout_lod0.rdm</FileName>
```

The second node is a **cutout volume**: `CUT_OUT_WATER=1` erases water inside the quay footprint. Its `MATERIAL` has
**no texture key** (no `cModelDiffTex`, no `DIFFUSE_ENABLED`, no normal) and its mesh declares `VertexFormat P4h`,
which the `.rdm` vertex descriptors confirm is *position only* — no `N`, no `G`/`B`, **no `T` UV** (semantic table:
[`ANNO1800-04-RDM-MESH-SKELETON.md`](ANNO1800-04-RDM-MESH-SKELETON.md), from `PROP-MODELS.md` §4.4).

Why it was black, step by step:
1. A `P4h` mesh has no UV semantic, so every vertex keeps UV (0, 0) and samples **one texel** — a uniform
   parallelogram.
2. The old binder used the *first* `<cModelDiffTex>` of the file: `quay_system_02_01_diff.psd` →
   `quay_system_02_01_diff_0.dds`.
3. That texel (0, 0) is **(0, 0, 0, 255)**, measured with the viewer's DDS reader (`IslandViewer --dds-png <gameFolder>
   data/graphics/buildings/3rd_party/quay_system_02/maps/quay_system_02_01_diff_0.dds out.png`; overall mean
   (0.318, 0.256, 0.174), so the black corner is data, not a decode failure). `(0.5·0)·shade` is black at every light
   direction.

The other cutout configs on that island: `quay_system_02_element_1x1_var_04.cfg` (the small black squares),
`terrain_cutout_sphere.cfg` (`sphere.rdm`, no diffuse → sampled the white default), `small_feedback_ship_01_a.cfg` /
`_d.cfg` (texel (0,0) = (179,159,147) and (34,48,52)). **34 of 1,198 placements** draw a cutout volume — 26 × 1×1 quay
element, 2 × 2×4 quay element, 4 × cutout sphere, 2 × feedback ship.

**Viewer rule.** A `MODEL` whose chosen `MATERIAL` sets `CUT_OUT_WATER=1` or `CUT_OUT_TERRAIN=1` is not drawn; one
`RenderOmission` with the counts. A mesh with no `T` semantic is not drawn either (counted separately). Material-level
`WATER_CUTOUT_ENABLED` is a different feature (§5.3).

### 3.5 Not applied, and reported (`RenderOmission` from `PropScene.Load`)

- `<METALLIC_TEX_ENABLED>` / `<cModelMetallicTex>` — the prop pixel shader has no metallic/AO input and no specular
  BRDF (`engine/ENGINE-PROP-SHADING.md` §4.5, §6 → [`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md)).
- gloss (`normal.a * cGlossinessFactor`, `include/model_common.fxh:532`) and glow (`normal.b * cEmissiveColor`,
  `:392-460`) — need specular/emissive terms the viewer does not implement.
- `<PARALLAX_MAPPING_ENABLED>`, `<SELF_SHADOWING_ENABLED>`, `<WIND_RIPPLES_ENABLED>`, `<ALPHA_BLEND_ENABLED>`.
- `<cAlphaRef>` — on the example island only 21 of 238 `MATERIAL` nodes carry it (0.1 … 0.5) and no shipped *model*
  effect reads it, so `ALPHA_REF 0.3` is used and each material whose authored value differs is counted (prop effects
  do declare it — §5.1).
- `DIFFUSE_ENABLED=1` with no `cModelDiffTex` (resident configs): what the engine binds for a declared-but-unnamed
  texture is not recoverable; the white 1×1 default is bound and counted.
- the placement's `Direction` → yaw axis/sign is INFERRED from the single scalar the document carries.
- `anim/*.rdm` and `*_cloth.rdm` meshes: an animation clip is not a posed surface and cloth needs the simulation;
  not drawn, counted.
- a second mesh instance of one `.rdm` (the engine draws both material groups), `PROP-MODELS.md` §4.5 →
  [`ANNO1800-04-RDM-MESH-SKELETON.md`](ANNO1800-04-RDM-MESH-SKELETON.md).

### 3.6 Texture resolution

`IslandPlacementAssets.ReadGraphic` collects `<cModelDiffTex>` / `<cModelNormalTex>` / `<cModelMetallicTex>` /
`<cPropDiffuseTex>` / `<cPropNormalTex>` from every config it walks and resolves each authored `.psd`/`.png` to
`<stem>_0.dds` — the same resolution the prop renderer uses. A path the install does not carry is reported, never
substituted.

## 4. What the shipped `.cfg` carry and the viewer reader does not consume (CONFIRMED, data counts, 2026-11-07)

The engine-side view of the same question (which tags the exe's per-type serializer does *not* read) is the dispatch
doc §2a; this section is the viewer-side census of `ObjectConfig`.

### 4.1 Coverage by ConfigType

`occ` = tag occurrences in that context, `read` = consumed field, `structure` = container read only to reach children,
`other` = present and not consumed.

| ConfigType | occurrences | read | structure | other | other % |
|---|---:|---:|---:|---:|---:|
| `MATERIAL` | 1,236,631 | 377,821 | 145,410 | 713,400 | 57.7% |
| `PROP` | 731,542 | 574,783 | 104,506 | 52,253 | 7.1% |
| `SEQUENCE` | 536,846 | 0 | 55,534 | 481,312 | 89.7% |
| `ORIENTATION_TRANSFORM` | 452,419 | 370,161 | 82,258 | 0 | 0.0% |
| `MODEL` | 221,045 | 39,203 | 78,752 | 103,090 | 46.6% |
| `ANIMATION` | 186,000 | 0 | 74,400 | 111,600 | 60.0% |
| `MAIN` | 174,390 | 0 | 37,324 | 137,066 | 78.6% |
| `PARTICLE` | 129,929 | 0 | 17,538 | 112,391 | 86.5% |
| `DECAL` | 108,704 | 0 | 12,873 | 95,831 | 88.2% |
| `FILE` | 76,498 | 12,943 | 38,325 | 25,230 | 33.0% |
| `PROPCONTAINER` | 69,839 | 0 | 32,683 | 37,156 | 53.2% |
| `COLOR_TRANSFORM` | 61,818 | 15,811 | 12,425 | 33,582 | 54.3% |
| `LIGHT` | 58,164 | 0 | 5,746 | 52,418 | 90.1% |
| `VISIBILITY_TRANSFORM` | 21,545 | 0 | 8,618 | 12,927 | 60.0% |
| `ANIMATION_TRANSFORM` | 18,577 | 0 | 2,858 | 15,719 | 84.6% |
| `CLOTH` | 15,803 | 0 | 4,916 | 10,887 | 68.9% |
| `(root)` | 7,927 | 0 | 0 | 7,927 | 100.0% |
| `BONELINK_TRANSFORM` | 7,458 | 0 | 2,486 | 4,972 | 66.7% |
| `DAYNIGHT_TRANSFORM` | 7,194 | 0 | 2,398 | 4,796 | 66.7% |
| `DAMAGE_TRANSFORM` | 4,263 | 0 | 1,218 | 3,045 | 71.4% |
| `DISTANCESCALE_TRANSFORM` | 3,360 | 0 | 960 | 2,400 | 71.4% |
| `COLLISION` | 2,487 | 0 | 1,056 | 1,431 | 57.5% |
| `UNEVENTERRAIN_TRANSFORM` | 1,668 | 0 | 834 | 834 | 50.0% |
| `OBJECTLINK_TRANSFORM` | 904 | 0 | 452 | 452 | 50.0% |
| `BILLBOARD` | 43 | 0 | 18 | 25 | 58.1% |
| **total** | **4,135,054** | **1,390,722** | **723,588** | **2,020,744** | **48.9%** |

### 4.2 `MATERIAL` keys the viewer reader does not map (tag occurrences over 7,927 `.cfg`)

Engine meaning of each key, where one is proven, is in §5 (FX = shipped effect declares it, EXE = image literal).
Listed as `tag count`; unless a meaning is given, the source row said "shipped key; no reader".

- **Layout / selector:** `ShaderID` 27,591 (effect selector; failure-marker mode only), `VertexFormat` 27,591
  (failure-marker mode only), `NumBonesPerVertex` 27,591 (skinning layout).
- **Terrain adaption:** `TerrainAdaption` 27,046 (mode), `ADJUST_TO_TERRAIN_HEIGHT` 26,921 (vertex Y follows terrain),
  `VERTEX_COLORED_TERRAIN_ADAPTION` 25,762 (uses vertex colour), `ABSOLUTE_TERRAIN_ADAPTION` 24,833 (absolute, not
  relative), `cAdjustToTerrainHeight` 574, `cUseTerrainTinting` 24,736 (terrain tint multiplies), `cUseTerrainGrit` 700.
  **Implemented 2026-11-29:** the three flags are read (`ObjectConfig.ModelMaterial.TerrainAdaption`).
  `ADJUST_TO_TERRAIN_HEIGHT` is a material **constant**, not a compile define
  (`model_materials.fxh:221`, `model_common.fxh:148`); it gates the whole block, and the two variants are
  compile defines inside it: `ABSOLUTE_TERRAIN_ADAPTION` replaces the relative arm with
  `y = SampleTerrainHeightMap(xz) + 0.01` (`model_base.fxh:487-488`) and
  `VERTEX_COLORED_TERRAIN_ADAPTION` lerps the result by `1 - Color.r`
  (`model_base.fxh:493-498`). The variant also derives `VERTEX_COLOR_ENABLED` from the latter
  (`model_materials.fxh:415-418`), so the shipped model shader reproduces the combined arm exactly.
  The viewer clears the instance `NoTerrainAdapt` bit for every arm; its own Prop.hlsl evaluates the
  relative (mode 1) and absolute (mode 5) arms, and a vertex-coloured part that falls back from the
  shipped pass is reported because Prop.hlsl's vertex layout has no model vertex colour. Evidence:
  `docs/evidence/ANNO1800-TERRAIN-ADAPTION-2026-11-29.md`.
- **Environment / reflection:** `cUseLocalEnvironmentBox` 24,494 (object's local reflection box),
  `cEnvironmentBoundingBox.x` / `cEnvironmentBoundingBox.y` / `cEnvironmentBoundingBox.z` / `cEnvironmentBoundingBox.w`
  24,494 each, `cDynamicEnvironment` 1,313, `EXCLUDE_FROM_SSR_ENABLED` 1,313, `cBaseReflectivity` 212,
  `cGlassReflectivity` 85, `cGlassDistortion` 1.
- **Dye / scroll / glow / AO:** `DYE_MASK_ENABLED` 22,006 (per-instance dye mask), `cDyeMask` 313, `cClothDyeMask` 464,
  `DisableReviveDistance` 21,316 (revive-distance override), `cTexScrollSpeed` 20,748 (UV scroll speed; plus
  `cTexScrollSpeed.x`/`cTexScrollSpeed.y` 2), `NIGHT_GLOW_ENABLED` 20,736 (night-only emissive), `cNightGlowMap` 1,942,
  `SEPARATE_AO_TEXTURE` 20,734, `cSeparateAOTex` 20,646, `SCAO_ENABLED` 861, `SPEC_OCCLUSION_TEX_ENABLED` 796,
  `SPEC_OCCLUSION_USE_2ND_UV` 796, `cModelSpecOcclusionTex` 433, `cGlow` 446, `cMetallicLowPoly` 449, `cMetallic`
  1,301, `cAmbientOcclusion` 1,301, `cSpecularColor.r/.g/.b` 1,258 each.
- **Parallax / height:** `HEIGHT_MAP_ENABLED` 20,031, `cParallaxScale` 19,964, `SELF_SHADOWING_ENABLED` 19,964,
  `PARALLAX_MAPPING_ENABLED` 19,889 (these two reported in the placement-shading omission), `cHeightMap` 13,702.
- **Water cutout:** `WATER_CUTOUT_ENABLED` 20,016 (material cuts water; distinct from `CUT_OUT_WATER`).
- **Wind ripples:** `WIND_RIPPLES_ENABLED` 15,603 (in the placement-shading omission), `cWindRippleTiling`,
  `cWindRippleSpeed`, `cWindRippleNormalIntensity`, `cWindRippleMeshIntensity` 15,603 each, `cWindRippleTex` 10,254.
- **Opacity / shadow / pass flags:** `cOpacity` 5,381, `LINEAR_SHADOW_INTERPOLATION_ENABLED` 1,313 (shadow filter
  mode), `cModelShadowBias` 1,313, `LATE_PRE_DEPTH` 1,313 (late pre-depth pass).
- **Logo / rim / ripples / atlas:** `LOGO_ATLAS_ENABLED`, `RimEffect`, `cRimColor.r`/`cRimColor.g`/`cRimColor.b`,
  `cRimIntensity`, `Ripples`, `RIPPLES_ENABLED`, `cRippleTiling`, `cRippleNormalIntensity` 1,258 each; `cRippleSpeed`
  1,233; `Atlas`, `INVERSE_LOGO_COLORING` 1,206 each; `TEXTURE_ATLAS_ENABLED` 609; `ATLAS_ENABLED` 10;
  `cPerpendicularFade` 10.
- **Cloth textures:** `cClothDiffuseTex` 1,250, `cClothNormalTex` 1,186, `cClothRippleTex` 652.
- **Water family (217):** `cFlowNormalIntensity`, `cWaterTexScale`, `cWaterDistortion`, `cWaterDepthFade`,
  `cWaterDepth`, `cWaterFoam`, `VERTEX_COLOR_FOAM`, `FLOW_MAP_ENABLED`, `cFlowSpeed`, `DETAIL_MAP_ENABLED` 217 each;
  `cWaterDetailTex`, `cWaterDetailNormTex` 215; `FlowMap`, `OceanWaveTexture`, `USE_SMALL_WAVE_TEXTURE`,
  `cSmallWaveTexScale`, `DetailMap` 212; `cWaterFlowTex` 192.
- **Terrain-baked decal:** `cDiffuseOpacity` 67, `cHeightFactor` 67.
- **Arctic (43 each):** `Arctic`, `ARCTIC_SHADING_ENABLED`, `ICE_SNOW_ENABLED`, `cIcyness`, `cSnowness`.
- **Damage / clouds / general:** `Damage`, `DAMAGE_IMPACTION_EFFECT`, `CLOUDS_ENABLED` 6; `General`, `cDiffuseTex`,
  `cNormalTex` 5.
- **Planet water (5 each):** `PLANET_WATER_NORMAL_ENABLED`, `cShallowFade`, `Reflection`, `ATMOSPHERE_REFLECTION_ENABLED`,
  `cHorizonColor.r/.g/.b`, `cZenithColor.r/.g/.b`, `cPlanetCloudTex`, `cCloudTexScale`, `cCloudSpeed`,
  `cCloudReflectParallax`, `SunSpecular`, `MANUAL_SUN_SPEC_ENABLED`, `cSunSpecAzimuthAngle`, `cSunSpecPolarAngle`,
  `Foam`, `FOAM_ENABLED`, `cFoamMaskTex`, `cFoamTileTex`, `cFoamTiling`, `cFoamDistortIntensity`, `cFoamDistortSpeed`,
  `Waves`, `WAVE_NOISE_TEX_ENABLED`, `cWaveNoiseTex`, `WAVE_TEXTURE_USES_2ND_UVS`, `cWaveAngle`, `cWaveStretch`,
  `cWaveSpeed`, `WaveScales`, `cWaveTotalScale`, `cWaveScaleA`, `cWaveScaleB`, `cWaveScaleC`, `WaveHeights`,
  `cWaveTotalHeight`, `cWaveHeightA`, `cWaveHeightB`, `cWaveHeightC`.
- **Low-poly (3 each):** `cDiffuseColorLowPoly.r/.g/.b`, `cGlossinessLowPoly`, `cGlowLowPoly`.
- **Frame cycle (2 each):** `cNumFrames`, `cFrameDuration`, `FRAME_BLEND_MODE`, `cBlendDuration`.
- **Planet (1 each):** `cTintColor.r/.g/.b`, `Planet`, `PLANET_ENABLED`, `cTexCoordScale`, `cTexCoordRatio`,
  `cPlanetTintColor.r/.g/.b`, `cNightGlowIntensity`, `cPlanetDayDiffTex`, `cPlanetNightDiffTex`, `cPlanetNormalGloss`,
  `cPlanetHeight`, `PARALLAX_ENABLED`, `cPlanetDistance`, `cParallaxStrength`, `Clouds`, `cCloudsHeight`,
  `cCloudHeightTex`, `cCloudAnimationSpeed`, `cCloudTintColor.r/.g/.b`, `cCloudMovementSpeed`, `cCloudLightingDepth`,
  `cCloudLightingFalloff`, `cMaxCloudLightingPuffyness`, `cCloudLightingPuffynessFalloff`, `cCloudLightingIntensity`.

### 4.3 `MAIN` bounding box and lists

7,927 each (one per file): `RenderPropertyFlags`, `Center.x`, `Center.y`, `Center.z`, `Extent.x`, `Extent.y`,
`Extent.z`, `Radius`, `Mass`, `Drag`, `MeshCenter.x`, `MeshCenter.y`, `MeshCenter.z`, `MeshExtent.x`, `MeshExtent.y`,
`MeshExtent.z`, `MeshRadius`. Less frequent: `SimplygonFlags` 1,656, `AdditionalData` 651 (the exe MAIN serializer
`0x141cc5e30` does not read `AdditionalData` — dispatch doc §2a). `AdditionalData` has **no name-based reader**
either: the exact string does not occur in the executable (raw scan, 2026-11-28; only the unrelated
`C_AdditionalDataConsole` contains the substring). It is dead serialized data for this build or a map keyed
by an id table that was not found; no viewer action.

### 4.4 Animation, sequence, particle, decal and light content

| ConfigType | tag occurrences not consumed | reported by the viewer as |
|---|---:|---|
| `SEQUENCE` | 481,312 | no animation sequence pass |
| `ANIMATION` | 111,600 | no animation sequence pass |
| `PARTICLE` | 112,391 | non-drawable placement / particle pass absent |
| `DECAL` | 95,831 | non-drawable placement |
| `LIGHT` | 52,418 | non-drawable placement |
| `CLOTH` | 10,887 | serializer **HAVE** (dispatch doc §3, `0x141c931b0`); viewer still RO-CLOTH |
| `VISIBILITY_TRANSFORM` | 12,927 | no animation sequence pass |
| `DAYNIGHT_TRANSFORM` | 4,796 | no animation sequence pass |
| `ANIMATION_TRANSFORM` | 15,719 | no animation sequence pass |
| `BONELINK_TRANSFORM` | 4,972 | no animation sequence pass (2026-11-27: BONELINK now placed at the bone rest pose — dispatch doc §4) |
| `DAMAGE_TRANSFORM` | 3,045 | no animation sequence pass |
| `DISTANCESCALE_TRANSFORM` | 2,400 | no animation sequence pass |
| `OBJECTLINK_TRANSFORM` | 452 | no animation sequence pass |
| `UNEVENTERRAIN_TRANSFORM` | 834 | no animation sequence pass |
| `COLLISION` | 1,431 | collision is not drawn |
| `BILLBOARD` | 25 | serializer **HAVE** (dispatch doc §3, `0x141c8ea80`); billboard pass absent |
| `PROPCONTAINER` | 37,156 | variation selection not simulated |

#### 4.4a The SEQUENCE `Track` / `TrackElement` reader (CONFIRMED, 2026-11-28)

The chain is three functions:

- `FUN_141cc8330` — SEQUENCE serializer. It reads `SequenceID` `+0x18`, `Looped` `+0x20`, `Speed` `+0x24`,
  `DisableEffects` `+0x28`, `RestartEffects` `+0x29`, then calls the Track list reader
  (`0x141cc83c5 CALL 0x141cc8f30`).
- `FUN_141cc8f30` — Track list. It reads the `<Track>` child name (`0x1451ebca8`) and `<TrackID>`
  (`0x1451eb7d8`, `0x141cc8f7c`), then calls the element reader
  (`0x141cc9194` and `0x141cc9306 CALL 0x141cc93d0`).
- `FUN_141cc93d0` — TrackElement list. It reads the `<TrackElement>` child (`0x1451eb7c8`, `0x141cc9503`)
  and `<Type>` (`0x145058714`, `0x141cc941e`), then creates the element through the four-class factory
  `FUN_141e5d2a0(manager, type)` (`0x141cc967c CALL 0x141e5d2a0`) and calls that class's reader.

The factory's four classes, their getters and their field readers (the getter is vtable `+0x8`, the reader
`+0x18`; the getter bytes are the whole function):

| `<Type>` | class vtable | getter `+0x8` | reader `+0x18` | fields read |
|---:|---|---|---|---|
| 0 | `0x1451fa5e8` | `0x140068c00` `XOR EAX,EAX; RET` | `0x141dbb470` | `StartTime` `+0x8`, `EndTime` `+0xc`, `ModelID` `+0x10`, `AnimationID` child `+0x14` |
| 1 | `0x1451fa620` | `0x1400d0b60` `MOV EAX,1; RET` | `0x141dbb790` | `StartTime` `+0x8`, `EndTime` `+0xc`, `ParticleID` child `+0x10` |
| 2 | `0x1451fa658` | `0x140401a50` `MOV EAX,2; RET` | `0x141dbb5d0` | `StartTime` `+0x8`, `EndTime` `+0xc`, `Condition` `+0x10` |
| 3 | `0x1451fa5b0` | `0x140401a60` `MOV EAX,3; RET` | `0x141dbd170` | `StartTime` `+0x8`, `EndTime` `+0xc`, `GUID` `+0x10`, `Looped` `+0x14`, `ModelID` `+0x18`, `SkeletonID` `+0x1c`, `BoneID` child `+0x20` |

Data cross-check, all shipped bytes:

- Type 2: `data/graphics/buildings/production/heavy_colony01_01/heavy_colony01_module_01.cfg`,
  SEQUENCE 3000, Tracks 2/8/10 — each `Type 2` with `StartTime`/`EndTime` and `Condition 65536` (bit 16).
- Type 1: `residence_tier01_normal_m_01.cfg` (docs `ANNO1800-07` §9.2) — SEQUENCE 1053, `Type 1`,
  `ParticleID 0` (`riot_torch.rdp`), 1319–4318 ms.
- Type 3: the camera sample in `ANNO1800-18` §2.1 — `GUID`/`Looped`/`ModelID`/`SkeletonID`/`BoneID`.
- Type 0: observed in the same docs as animation (`ModelID`, `AnimationID`); the reader above matches.

Semantics (INFERRED from the field names, the data and the prior audit, not from a runtime consumer): type 2
is a timed **condition window** that sets the `Condition` bit while active (the derrick's working gate);
type 1 spawns a **particle** by `ParticleID`; types 0/3 play a **model/skeletal animation**. The consumer
that applies these to the scene at time `t` is still OPEN; the reader now supplies its input.

#### 4.4b LIGHT `Width` / `Height` / `NoFog` / `DoubleSided` — no reader found (NOT FOUND, 2026-11-28)

The LIGHT serializer `FUN_141ca2c40` reads `Type`, `Name`, `Diffuse.rgba`, `Range`, `Falloff`, `Theta`,
`Phi`, `CastShadows`, `Volume`, `GraphDuration`, `ColorGraph`, `LightTexture`, `ClusteredShading`,
`BaseOffset`, `TextureVolume`, `LensFlare` and `AdaptTerrainHeight` (`+0xf2`). Its property getter/setter
`FUN_141ca3160` / `FUN_141ca36f0` switch over property ids `0xa0..0xb1` and stop at `AdaptTerrainHeight`.
The remaining four shipped tags have no reader in this path:

- `NoFog` and `DoubleSided`: **0 occurrences** in the executable as ASCII or UTF-16 (raw scan over all
  PE sections, 2026-11-28); a name-based reader therefore does not exist.
- `Width` and `Height`: the strings exist (`0x14514a160`, `0x145106430`) but are consumed by unrelated
  readers (e.g. `0x141e23200` reads them as two ints plus a child, not a light config).
- The shipped `.cfg` that carry them (133 occurrences each; 28 files contain `NoFog`, e.g. `harbor_02.cfg`
  with `Width/Height/NoFog/DoubleSided`) therefore serialize **dead fields** for this build, or a reader
  keyed by an id table that was not found. No viewer action: the fields are not a rendering input.

#### 4.4c `DAYNIGHT_TRANSFORM` reader (CONFIRMED fields, 2026-11-28)

`FUN_14f91acf0` reads the block:
- `+0x18` `Conditions` (int, `FUN_1400903e0`);
- `+0x20` `FadeTime` (float);
- `+0x24` `ApplyRandomOffset` (bool);
- `+0x25` `TimeSlice` (`FUN_141c24310`, the bool/child reader — not a float vector).

Its table index is **20** in `0x145f04800` (§4.4i) — name order; runtime use is INFERRED. An earlier `4`
reading came from starting at the `+0x80` sub-table.

The block is a **time-window switch with a fade and an optional per-object random offset** (4,796 shipped
occurrences). The runtime application — when it flips the material/visibility and how it compares
`cTimeOfDay`/`cDayNight` — is still **not decoded**; the viewer has no animation-sequence pass, so these
blocks stay reported as `no animation sequence pass`.

**Runtime object — dead class, feature inactive (2026-11-28).** The real class vtable is
**`0x1451eeda0`** (the earlier `0x1451eed70` dump started 0x30 before it): slot 7 = serializer thunk
`0x141c9c7c0` → `FUN_14f91acf0`; slot 9 = property getter `FUN_141c9c850` (`TimeSlice` id `0x131` `+0x25`,
`FadeTime` `0x132` `+0x20`, `ApplyRandomOffset` `0x133` `+0x24`); slot 13 = deleting destructor
`0x141cff7d0`, object size `0x70`. The constructor `FUN_141c9c6d0` sets the vtable at `0x141c9c701` and
has **0 references outside `.pdata`**; the base constructor `FUN_141d010d0` is referenced only from a qword
slot. No `DAYNIGHT_TRANSFORM` object is ever instantiated in the shipped build. The 4,796 blocks are
**serialized data only**: there is no runtime apply, no material/visibility flip and no consumer. The
viewer's "no animation sequence pass" is **correct**; the feature is **data-only / inactive**, like the
prop-visibility producer. The earlier `CMP reg,0x14` apply scan is moot: the class is dead, not hard to
find.

#### 4.4d `PortraitType` reader — `Mirrored` is a portrait flag (CONFIRMED, 2026-11-28)

`FUN_142124680` reads the `PortraitType` block:
- two 0xc-byte records at `+0x00` (`Portrait`) and `+0x0c` (`Audio`); each has an int at `+0`, an int at
  `+4` and a `Mirrored` bool at `+8` (`FUN_140077d90`);
- a `Timing` type string at `+0x18` selected from the 3-entry table `0x1452c25c0` (`[NONE]` = `0xffff`);
- a `Time` int at `+0x20`.

The `Mirrored` string `0x1452bb878` therefore belongs to **portraits**, not to `BONELINK_TRANSFORM`; do not
use it as the bone-mirror lead.

#### 4.4e `DAMAGE_TRANSFORM` reader (CONFIRMED fields, 2026-11-28)

`FUN_14f918080` reads the block:
- `+0x18` `Conditions` (int, `FUN_1400903e0`);
- `+0x20` `StartDamage`, `+0x21` `EndDamage` (`FUN_141c24310`, the bool/child reader);
- `+0x24` `StartScale`, `+0x28` `EndScale` (floats).

This is the `DAMAGE_TRANSFORM` serializer (3,045 shipped blocks); the vtable slot is still in `.text1`, so
the ConfigType index is not resolved, but the field map is instruction-level. Its transform type name
index is **10** (§4.4i).

#### 4.4f `DISTANCESCALE_TRANSFORM` reader (CONFIRMED fields, 2026-11-28)

`FUN_14f91dfb0` reads the block:
- `+0x18` `Conditions`;
- `+0x20` `ScaleStart`, `+0x24` `ScaleEnd` (floats);
- `+0x28` `DistanceStart`, `+0x2c` `DistanceEnd` (floats);
- it precomputes `+0x30 = DistanceStart²` and `+0x34 = DistanceEnd²` (the runtime uses squared distances).

2,400 shipped blocks. The vtable slot is still in `.text1`, so the ConfigType index is unresolved; the
field map and the squared precompute are instruction-level. Its transform type name index is **18**
(§4.4i).

#### 4.4g `BONELINK_TRANSFORM` reader (CONFIRMED fields, 2026-11-28)

`FUN_14f914ad0` reads the block:
- `+0x18` `Conditions` (int, `FUN_1400903e0`);
- `+0x20` `ModelID`, `+0x24` `SkeletonID`, `+0x28` `BoneID` (ints, `FUN_1400903e0`).

4,972 shipped blocks. There is **no mirror/reflection field** in the block. The earlier "mirrored biped" is
the **older inverse-rest reading**, resolved by the `.rdm` pose convention (`RdmPose.cs`): rest =
`T(-R(q)t)·R(q)`, frame = `T(t)·R(x,y,z,-w)` (engine sampler `0x142399210` negates `w` and nlerps through
`0x141420b10`), palette = `pose · inverse(rest)` (order proven by the stretch test: the left product stretches
hierarchical rigs to 1.5×0.7×1.6 m, the right keeps 0.14×0.63×0.23 m inside a 0.64×0.635×0.115 m mesh at the
same rotation angle). No separate mirror field/feature. GPU palette wiring is the
separate skinned-animation row. Its transform type name index is **13** (§4.4i).

**Runtime class dead (2026-11-28).** The serializer is slot 27 of vtable `0x1451efc80` (thunk
`0x141c909d0`). The vtable and the nearby bases (`0x1451efcd0`, `0x1451efce0`, `0x1451efd00`,
`0x1451efd60`) all have **0 references outside `.pdata`**; no object is instantiated. The 4,972 `.cfg`
blocks are **data-only**: the `.cfg` `BONELINK_TRANSFORM` never applies at runtime. The `.rdm` BONELINK
placement (skeleton root skin) is a **separate live feature** (`ANNO1800-04`, `RdmSkeleton.cs`); the mirror
gap is therefore `.rdm`-only, not a `.cfg` flag.

#### 4.4h `OBJECTLINK_TRANSFORM` reader (CONFIRMED fields, 2026-11-28)

`FUN_14f920a60` reads the block:
- `+0x18` `Conditions` (int, `FUN_1400903e0`);
- `+0x20` `ModelID` (int, `FUN_1400903e0`, same field name address as BONELINK).

452 shipped blocks. The vtable slot is still in `.text1`, so the ConfigType index is unresolved; its
transform type name index is **14** (§4.4i).

#### 4.4i Transform type name table (CONFIRMED, 2026-11-28)

The full `char*` table is at **`0x145f04800`**, 23 entries (0..22); `0x145f04880` is only the
`+0x80` sub-table where an earlier pass started reading:

| index | name | index | name |
|---:|---|---:|---|
| 0 | `LIGHT` | 12 | `COLOR_TRANSFORM` |
| 1 | `COLLISION` | 13 | `BONELINK_TRANSFORM` |
| 2 | `SEQUENCE` | 14 | `OBJECTLINK_TRANSFORM` |
| 3 | `MAIN` | 15 | `ORIENTATION_TRANSFORM` |
| 4 | `MATERIAL` | 16 | `PHYSICS_TRANSFORM` |
| 5 | `ANIMATION` | 17 | `VISIBILITY_TRANSFORM` |
| 6 | `COLLISIONSHAPE` | 18 | `DISTANCESCALE_TRANSFORM` |
| 7 | `PROP` | 19 | `RENDERFLAG_TRANSFORM` |
| 8 | `LOD_TRANSFORM` | 20 | `DAYNIGHT_TRANSFORM` |
| 9 | `ANIMATION_TRANSFORM` | 21 | `UNEVENTERRAIN_TRANSFORM` |
| 10 | `DAMAGE_TRANSFORM` | 22 | `WATERWAVE_TRANSFORM` |
| 11 | `DESTRUCTION_TRANSFORM` | | |

Indices 0–7 are node/content type names; 8–22 are transform type names. The table has **no direct code
reference**, so it fixes the **name order** only; whether the runtime container uses these indices is
**INFERRED** (no consumer traced). Name order: `DAMAGE_TRANSFORM` 10,
`COLOR_TRANSFORM` 12, `BONELINK_TRANSFORM` 13, `OBJECTLINK_TRANSFORM` 14, `ORIENTATION_TRANSFORM` 15,
`DISTANCESCALE_TRANSFORM` 18, `DAYNIGHT_TRANSFORM` 20, `WATERWAVE_TRANSFORM` 22.

Indices 0–7 name **property blocks** (e.g. the `MATERIAL` serializer `0x141ca8e70` corresponds to index
4, `ANIMATION` 5, `PROP` 7). This is **not** the ConfigType factory enum in `ANNO1800-31` (there 4 =
`DECAL`, 2 = `MODEL`); the two enums must stay separate.

### 4.5 "Is everything inside a `.cfg` read?"

No — the split is §4.1–§4.4. The viewer reader reads the geometry node (`MODEL`/`PROP`/`FILE`), the transform
(`ORIENTATION_TRANSFORM`), the draw-time material keys of §3.1 and the `COLOR_TRANSFORM` start-invisible state.
Everything else is a container, runtime animation/sequence data, or a shader input the material path does not bind.
Families that change the frame and are not bound (particles, decals, light, cloth, animation) print an omission; the
CLOTH and BILLBOARD serializers are **live engine-side** — CLOTH vtable `0x1451efdf0` set by ctor `0x141c92fb0`
(pool allocator `0x141f155b0`, pool `registry+0x3a88`), BILLBOARD vtable `0x1451f0258` set by ctor `0x141c8e680`
(pool allocator `0x141f14ca0`, pool `registry+0x39a8`) — so their viewer omission is a **delivery gap**, not an
unused serializer;
material keys of §4.2 were the remaining silent gap (2026-11-07). The engine's MATERIAL serializer `0x141ca8e70` reads
only `Name`/`ShaderID`/`ShaderIndex`/`VertexFormat`/`NumBonesPerVertex`; the 209 shader-parameter tags go through
another path (dispatch doc §2a, NOT FOUND there; one key reader by string literal is `0x141ca9ff0`, §5.1).

## 5. Material keys of `.prp` and `.cfg` — which are real, and what the readers do (READER-PRP audit, 2026-11-10)

### 5.1 How the engine binds a config key (two mechanisms; a key is real if either proves it)

**(a) The exe looks it up as a string literal.** `FUN_141ca9ff0` @ `0x141ca9ff0` is one such reader. Its six literals,
read out of the image with the PE section table (`.xtext`, image base `0x140000000`) — CONFIRMED:

```
0x1451eabf8  cOpacity
0x1451eac70  DIFFUSE_ENABLED
0x1451ea598  cModelDiffTex
0x1451eac58  HEIGHT_MAP_ENABLED
0x1451eac98  USE_DISPLACEMENT_MAPPING
0x1451eac80  ALPHA_BLEND_ENABLED
```

A full-image scan of `Anno1800.exe` (430,808,600 B, ASCII + UTF-16LE, word-boundary checked) finds a bounded literal
for **32** census names. Prop-material vocabulary hits: `cOpacity`, `DIFFUSE_ENABLED`, `DOUBLE_SIDED`,
`METALLIC_TEX_ENABLED`, `NORMAL_ENABLED`, `cGlossinessFactor`, `HEIGHT_MAP_ENABLED`, `ALPHA_BLEND_ENABLED`,
`USE_DISPLACEMENT_MAPPING`, `SELF_SHADOWING_ENABLED`, `cNightGlowMap`, `cSeparateAOTex`, `ENABLE_ARCTIC_SHADING`,
`DISABLE_PLANT_GLOSSINESS`, `cWindRippleTex`, `cModelDiffTex`, `cModelNormalTex`, `cModelMetallicTex`,
`cPropDiffuseTex`, `cPropNormalTex`, plus root keys `VertexFormat`, `MeshFileName`, `AlwaysVisible`, `Indestructible`,
`ForceHighResShadow`, `ForceZPrePass`, `EnableReflection`, `DisableReviveDistance`, `ShaderID`. Everything else —
`cAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor`, `PARALLAX_MAPPING_ENABLED`, `WIND_RIPPLES_ENABLED`, `NIGHT_GLOW_ENABLED`,
`PROP_TINT_ENABLED`, `cAlignToTerrainNormal`, `cUseTerrainTinting`, `DYE_MASK_ENABLED`, `SEPARATE_AO_TEXTURE`,
`cTexScrollSpeed`, … — has **0** bounded hits, ASCII and UTF-16. (Hits on English words — `Common`, `Wind`, `Glow`,
`Environment`, `Transparency`, `Arctic` — are the section markers of §5.5; the hit is the word, not a lookup, and is
not evidence.)

**(b) The shipped effect declares it as a parameter and the material system fills it by identifier.** All 89 `.fx` and
67 `.fxh` under `data/shaders/` are extracted and byte-identical to the archive copies (hash-checked on
`prop_plant.fx` sha256 `2E27F147…F5D4` and `prop_simple_pbr.fx` sha256 `CA44000B…5220`). The engine's comments state
that the identifier *is* the config key:

```
prop_plant.fx:202   define cAlignToTerrainNormal  // Naming of the constant for compatibility reasons with all old CFGs
prop_plant.fx:210   define cUseTerrainTinting     // (same comment)
prop_plant.fx:218   define cBoostTerrainTinting   // (same comment)
prop_terrain.fx:51  define cAlignToTerrainNormal  // (same comment)
model_materials.fxh:269   define GLOW_ENABLED { type = bool, name = "Glow", default = true, };
model_materials.fxh:277   color  cEmissiveColor { default = color(2.0), ... };
```

`cAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor` have 0 image literals (reproduced: 0 ASCII, 0 UTF-16) but are declared by
shipped effects, so they are **real engine keys** (correction of READER-AUDIT §0 row 1 — §C row 1):

| key | declared at | default |
|---|---|---|
| `cAlphaRef` | `prop_plant.fx:125`, `prop_terrain_object.fxh:91`, `prop_decal_detail.fx:85`, `cloth.fx:79`, `decal_generate_detail.fx:16`, `model_frame_cycle.fx:85` | 0.3, min 0.01, max 0.99 |
| `GLOW_ENABLED` | `model_materials.fxh:269-275` | true |
| `cEmissiveColor` | `model_materials.fxh:277-286` | `color(2.0)` |

`cAlphaRef` is genuinely absent from `model_materials.fxh`/`model_common.fxh`/`prop_simple_pbr.fx`, so SimplePBR clips
against the hardcoded `#define ALPHA_REF 0.3` (`model_materials.fxh:39`) — "SimplePBR does not declare it", not
"invented key". The `.prp` class comment (`PropDescriptor.cs:32-43`) says this correctly.

Names that are **not** shipped keys: `cUseTerrainTint` (0 elements in 3,405 `.prp` + 7,927 `.cfg`, 0 literals, 0
declarations; the real identifiers are `cUseTerrainTinting` — 848 `.prp` elements / 840 files, 24,736 `.cfg` elements /
6,504 files — and `USE_TERRAIN_TINT`, 92/92 `.prp` only; both read, `PropDescriptor.cs:118,132`); `ALPHA_REF` (shader
`#define` only); `UV_*` (no key starts with `UV`; the only UV names are `SPEC_OCCLUSION_USE_2ND_UV`, 204 `.prp` / 796
`.cfg`, and `WAVE_TEXTURE_USES_2ND_UVS`, 5 elements, 1 file).

### 5.2 Census — keys the readers consume (`elements / files`; `.prp` = `PropDescriptor.ReadMaterial`, `.cfg` = `ObjectConfig.ReadMaterial`)

| key | .prp | .cfg | evidence |
|---|---|---|---|
| `Type` | 3,405 / 3,405 | 49,919 / 4,902 (DECAL/LIGHT/SEQUENCE only) | EXE literal; 9-entry name table `0x1451f17f0` (§5.7) |
| `VertexFormat` | 3,403 / 3,403 | 27,591 / 6,850 | EXE literal `FUN_140077b40` |
| `MeshFileName` | 3,403 / 3,403 | — | EXE literal `FUN_140077c70` |
| `AlwaysVisible` | 3,403 / 3,403 | 5,732 / 1,320 | EXE literal |
| `Colors` / `Count` | 3,403 / 3,403 | 5 / 5 | EXE literal `FUN_14008c250(doc,"Colors")` — **read but unused**, §5.8 |
| `DIFFUSE_ENABLED` | 2,919 / 1,948 | 26,478 / 6,669 | EXE literal; `model_common.fxh:323-367` |
| `GLOW_ENABLED` | 2,427 / 1,464 | 24,916 / 6,622 | `model_materials.fxh:269` |
| `cEmissiveColor.r/.g/.b` | 2,427 / 1,464 | 24,916 / 6,622 | `model_materials.fxh:277` |
| `NORMAL_ENABLED` | 2,427 / 1,464 | 26,538 / 6,736 | EXE literal; `model_common.fxh:392-461` |
| `METALLIC_TEX_ENABLED` | 2,427 / 1,464 | 24,898 / 6,620 | EXE literal; `functions_pbr.fxh:8-21` |
| `NORMAL_MAP_ENABLED` | 522 / 514 | — | `prop_plant.fx:72` |
| `cAlphaRef` | 1,899 / 1,891 | 2,548 / 1,009 | `prop_plant.fx:125` etc. (§5.1) |
| `cDiffuseColor.r/.g/.b` | 4,193 / 3,222 | 26,991 / 6,843 | `color cDiffuseColor` in every prop effect |
| `DOUBLE_SIDED` | 541 / 533 | **0** | EXE literal; `prop_terrain_object.fxh:81` |
| `cOpacity` | 225 / 225 | 5,381 / 3,126 | EXE literal; `prop_decal.fx:120-130` |
| `cGlossinessFactor` | 225 / 225 — **read, fixed 2026-11-28** | 6,837 / 3,651 | EXE literal |
| `cShadowAlphaRef` | 494 / 486 | — | `prop_plant.fx:134` |
| `cUseTerrainTinting` | 848 / 840 | 24,736 / 6,504 | `prop_plant.fx:210` |
| `USE_TERRAIN_TINT` | 92 / 92 | — | `prop_terrain.fx:67-73` |
| `cBoostTerrainTinting` | 494 / 486 | — | `prop_plant.fx:218` |
| `cTerrainTintIntensity` | 543 / 535 | — | `prop_plant.fx:226` |
| `ENABLE_TERRAIN_MATERIAL` | 233 / 233 | — | `prop_terrain.fx:110-118` |
| `cTerrainTexRepetition` | 233 / 233 | — | `prop_terrain.fx:136-143` |
| `cNormalSkirtHeight` | 233 / 233 | — | `prop_terrain.fx:101-108` |
| `cAlignOnWater`, `cDepthBias` | 19 / 19 | — | `prop_decal.fx:120-130` |

### 5.3 Census — keys the shipped files carry and the readers ignore (the gap)

`evidence`: **FX** = declared by a shipped effect; **EXE** = image literal; **(none)** = no consumer found (§O — not the
same as invented).

| key | .prp el. / files | .cfg el. / files | evidence | what the engine does with it |
|---|---:|---:|---|---|
| **`PARALLAX_MAPPING_ENABLED`** | 0 | 19,889 / **5,037** | FX | `model_materials.fxh:191-196` (default **true**) gates the parallax tangent-space view vector (`model_common.fxh:86`) and `ParallaxOcclusionMapping` (`functions_parallax.fxh:14-45`: 3-12 view-dependent height samples, offset `= (-viewTS.xy/viewTS.z) * scale * 0.01`) |
| **`HEIGHT_MAP_ENABLED`** | 0 | 20,031 / **5,173** | EXE | `model_materials.fxh:149-165`: switch for `cHeightMap` (declared default `data/graphics/effects/default_height.png`); default false |
| **`cParallaxScale`** | 0 | 19,964 / **5,106** | FX | `model_materials.fxh:183-189` ("Parallax/Self-Shadow Scale", 0…6, default 1) |
| **`cHeightMap`** | 0 | 13,702 / **4,011** | EXE | the texture both features sample |
| **`SELF_SHADOWING_ENABLED`** | 0 | 19,964 / **5,106** | EXE | `model_materials.fxh:199-204` (default false, "needs a height map texture"); `model_common.fxh:90-93` (`SelfShadow`, `LightTS`) |
| **`WIND_RIPPLES_ENABLED`** | 1,188 / **857** | 15,603 / 3,924 | FX | `model_materials.fxh:24`, `model_common.fxh:189`, `prop_simple_pbr.fx:156` — animated UV/normal wobble from `cWindRippleTex` |
| `cWindRippleTiling/Speed/NormalIntensity/MeshIntensity` | 1,188 each / 857 | 15,603 each / 3,924 | FX | same block; `cWindRippleMeshIntensity` displaces vertices |
| `cWindRippleTex` | 648 / 617 | 10,254 / 2,693 | EXE | the sampled texture |
| **`NIGHT_GLOW_ENABLED`** | 206 / 206 | 20,736 / **5,700** | FX | `model_materials.fxh:20`, `model_common.fxh:470-512` — extra emissive from `cNightGlowMap`, scaled by `cDayNight`/`cTimeOfDay` |
| `cNightGlowMap` | 0 | 1,942 / **1,175** | EXE | night-glow texture |
| **`PROP_TINT_ENABLED`** | 494 / **486** | 0 | FX | `prop_plant.fx:165-171` (default false) — a *second*, object-local tint, `prop_plant.fx:493-504`: `propTintTexCoord = (rigidPositionWS.xz / texSize) * cPropTintTiling`, `plantColor.rgb *= propTintSample` |
| `cPropTintTex`, `cPropTintTiling`, `cPropTintIntensity` | 38 / 38, 494 / 486, 494 / 486 | 0 | FX | `prop_plant.fx:173,180,190` |
| **`cAlignToTerrainNormal`** | 776 / **768** | 0 | FX | **not read — but `cAdaptToTerrainNormal` is.** `prop_plant.fx:202`, `prop_terrain.fx:51`, `prop_terrain_object.fxh:124-130`; used at `prop_terrain_object.fxh:200-207` to rotate vertices onto the terrain normal. Different key and feature from `cAdaptToTerrainNormal` (`prop_terrain.fx:92-98`, skirt area), §5.6.1 |
| `FARM_FIELD_WIND`, `cWindColorBoost` | 506 / 498 both | 0 | FX | `prop_plant.fx:145-153`, `prop_terrain_object.fxh:103-111`; `ComputeFieldWind` and `colorBoost` (`prop_plant.fx:459-468`) multiply the albedo — a still-frame colour change |
| `FADE_OUT_SHADOW` | 494 / 486 | 0 | FX | `prop_plant.fx:105-111` |
| `DISABLE_PLANT_GLOSSINESS` | 494 / 486 | 0 | EXE | `prop_plant.fx:97-103` |
| `cGlossiness` | 127 / 125 | 0 | FX | `prop_terrain_object.fxh:68` (Grass/Decal-Detail gloss scalar) |
| `cSpecularColor.r/.g/.b` | 19 / 19 | 1,258 / 415 | FX | used by the Decal effect |
| `cTexScrollSpeed` | 206 / 206 | 20,748 / **5,702** | FX | `model_common.fxh:168-171`: `output.TexCoord.x += cTexScrollSpeed * GetAccSequenceTime(...)` — zero at t=0 |
| `DYE_MASK_ENABLED` | 206 / 206 | 22,006 / **5,754** | FX | `model_materials.fxh:12-14`, per-instance dye mask |
| `SEPARATE_AO_TEXTURE`, `cSeparateAOTex` | 206 / 206, 187 / 187 | 20,734 / **5,700**, 20,646 / 5,625 | FX / EXE | `functions_pbr.fxh:45-53` ("The mesh needs a second UV channel") |
| `SPEC_OCCLUSION_TEX_ENABLED`, `SPEC_OCCLUSION_USE_2ND_UV`, `cModelSpecOcclusionTex` | 204 / 204, 204 / 204, 110 / 110 | 796 / 272, 796 / 272, 433 / 154 | **(none)** | unproven, §O |
| `cUseLocalEnvironmentBox`, `cEnvironmentBoundingBox.x/y/z/w` | 206 / 206 each | 24,494 / **6,524** each | FX | `model_materials.fxh` environment block + `Convert cUseLocalEnvironmentBox` (`:28-30`) |
| `cMetallic`, `cAmbientOcclusion` | 206 / 206 each | 1,301 / 619 each | **(none)** | legacy material scalars; no consumer found |
| **`WATER_CUTOUT_ENABLED`** | 0 | 20,016 / **5,254** | FX | `model_materials.fxh:209-216` ("This mesh can't be covered by ocean water", default false) → `model_footer.fxh:473-482` writes `WATER_CUTOUT_STENCIL_REF` into the stencil; distinct from the geometry volume `CUT_OUT_WATER`/`CUT_OUT_TERRAIN` (§3.4) |
| `cAdjustToTerrainHeight` | 0 | 574 / 473 | FX | `ADJUST_TO_TERRAIN_HEIGHT`/`AdaptTerrainHeight` is read by the **icon** path only, never the placement path |

**`PROP_TINT_ENABLED` is not a name-based exe parameter (2026-11-28).** A raw string scan of the
executable finds **no** `PROP_TINT_ENABLED`; the tag is a **shader define carried by the effect path**
(`prop_plant.fx:165-171`, default false) that the `.prp` loader must map to a material flag/define. There
is no string lookup to find, so the viewer should apply the second tint from the data tag, not look for an
exe binding.

**Applied 2026-11-28:** `WATER_CUTOUT_ENABLED` is now read into
`ObjectMaterial.WaterCutout` and `PropMaterial.WaterCutout`. A `MODEL` material that draws on the
`model_pbr` path selects its **colour** variant without `WATER_CUTOUT_ENABLED` (that tag is a
pre-pass state define, not a colour-shader define), then the colour PSO carries
`StencilEnable`/`Always`/`Replace` with `WATER_CUTOUT_STENCIL_REF` (1800 bit 1,
`model_footer.fxh:473-482`) and the per-draw ref is set before the ocean draw. The 1800 fishing-boat
cfg (`fishing_boat_campaign.cfg`, material `#22102_water`) is the measured case: part 2 has a
shipped colour variant (`5b3548…`), now draws with `model_pbr` instead of the Prop.hlsl fallback,
and writes stencil 1. A part whose colour variant is still missing draws through `Prop.hlsl` with
`PropPass.PipelineWaterCutout` (the same stencil state). Other ShaderID families (model_water,
model_glass, decal) are not covered by this state yet.

### 5.4 Root and material flags the readers ignore (real keys, small frame effect)

| key | .prp elements / files | evidence | note |
|---|---:|---|---|
| `Indestructible` | 3,403 / 3,403 | EXE | gameplay only |
| `ForceHighResShadow` | 3,403 / 3,403 | EXE | shadow-map resolution policy |
| `ForceZPrePass` | 3,023 / 3,023 | EXE | render-state policy |
| `EnableReflection` | 2,809 / 2,809 | EXE | reflection-probe inclusion |
| `DisableReviveDistance` | 2,424 / 2,087 | EXE | culling-distance override |
| `ShaderID` | 0 (`.cfg` 27,591 / 6,850) | EXE | the `.cfg` effect selector (§5.7, dispatch doc §5) |

### 5.5 The 14 `.prp` names that are section markers, not keys (CONFIRMED)

Writer section headers, emitted as a *single* element whose value is its own name or empty (10,086 elements total):
`Common` 2,931, `Glow` 2,427, `WindRipples` 1,188, `Wind` 504, `TerrainIntegration` 233, `Environment` 206,
`ShinySpots` 97, `TerrainAdaption` 541, `BackFace` 541, `Transparency` 504, `TiledTint` 492, `TerrainMaterial` 233,
`ShadowNoise` 97, `Arctic` 92.

`<Common>Common</>` and `<Common></>` are the **same single element** (open, value, close), not containers: the
3,405-file balance check is exact (§1.2), and on a file carrying the value form every material key is a direct child of
`<Material>` next to the marker (checked on `data_cdlc05_graphics_props_decals_dirt_01.prp`: 24 direct children,
`Common` with 0 children, `DIFFUSE_ENABLED` a sibling). The reader's flat `material.Text("…")` lookups are correct; a
reader treating markers as containers would lose every key after the first marker.

The engine's material flags are **generic name/value parameters**, not dedicated struct fields:
`0x141cd5930` builds a parameter pack by name lookup (`FUN_14004f950` on `DIFFUSE_ENABLED`,
`cGlossinessFactor`, …), then `FUN_141cd6000` reads the value from the material's parameter table
`*param_2`. A `.prp` loader that preserves the `<Material>` name/value table can therefore bind the same
flags as `.cfg`; the flat `material.Text("…")` lookups are the correct route (2026-11-28).

### 5.6 The four cases where the reader does not do what the data says (CONFIRMED, measured)

**5.6.1 `cAlignToTerrainNormal` vs `cAdaptToTerrainNormal` (768 `.prp` files).** `PropDescriptor.cs:247` parses
`cAdaptToTerrainNormal` into `PropMaterial.AdaptToTerrainNormal`. `cAdaptToTerrainNormal`: 233 files, Terrain only;
`cAlignToTerrainNormal`: 768 files (Plant 486, Terrain 233, Grass 49). Different parameters of different blocks:

```
prop_terrain.fx:51   define cAlignToTerrainNormal  { name = "Align Vertices to Terrain Normal", default = false };
prop_terrain.fx:92   define cAdaptToTerrainNormal  { name = "Adapt to Terrain Normal", desc = "Adapts to the terrain normal in the skirt area", default = false };
prop_plant.fx:202    define cAlignToTerrainNormal  { name = "Align to Terrain Normal", default = false };
```

`prop_terrain_object.fxh:200-207` applies `cAlignToTerrainNormal` as a per-vertex offset along the terrain normal
(`dyWS = positionWS.y - objectPosY; offsetWS = dyWS * n;`). The viewer applies the skirt adaptation to 233 Terrain
props and never applies vertex alignment to the 768 files that ask for it.

A raw string scan (2026-11-28) finds **neither** `cAlignToTerrainNormal` nor `cAdaptToTerrainNormal` in the
executable; both are shader defines/data tags, not name-based material parameters. The engine's material
flag path maps them to the effect's define list; the viewer should read `cAlignToTerrainNormal` from the
data and apply it (shader logic `prop_terrain_object.fxh:200-207`).

**5.6.2 `DIFFUSE_ENABLED` on the `.prp` path (22 shipped materials) — FIXED 2026-11-28.** `ObjectConfig.cs:330-339` reads it
(§3.3). `PropDescriptor.ReadMaterial` now assigns `PropMaterial.DiffuseEnabled` from the tag (absent = the effect's
declared default true), `PlacementGraphic.FromPropMaterial` uses it instead of “a texture path exists”, and
`PropModels.PrpLoad` binds no diffuse texture and multiplies `cDiffuseColor` by the model shader’s 0.5 constant when it
is 0. **22 shipped `.prp` materials set `DIFFUSE_ENABLED 0` and still name a `cModelDiffTex` / `cPropDiffuseTex`**
(plus 2 that name none), e.g.
`data_dlc03_graphics_props_storage_iron_bar_02.prp`, `data_dlc06_graphics_props_water_canal_canal_fence_01.prp`,
`data_dlc06_graphics_props_water_canal_irrigation_channel_3way_01.prp` (5 materials) — drawn with a texture the effect
says must not be sampled.

**5.6.3 `cGlossinessFactor` on the `.prp` path (225 `.prp` materials) — FIXED 2026-11-28.**
`PropMaterial.GlossinessFactor` is forwarded (`PlacementGraphic.cs:293`, `PropModels.cs:691`) and filled for `.cfg`
(`ObjectConfig.cs:353`); `PropDescriptor.ReadMaterial` now assigns it from the tag, so 225 `.prp` materials that carry
`<cGlossinessFactor>` keep the authored value while the absent case still returns null and `PropGlossEncoding` applies
the effect’s declared 1.0. (`cGlossiness`, 125 files, is
**not a shader parameter**: a raw string scan finds only `cGlossinessFactor` `0x1451ec9b0`, so the 125
`<cGlossiness>` tags are dead data — not a second parameter the viewer must read.)

Engine side (CONFIRMED, 2026-11-28): `cGlossinessFactor` is a **generic material parameter**.
`0x141cda33d` calls `FUN_141cd6220` (name hash `FUN_141ecca20`); `0x141cda351 TEST RAX,RAX` and
`0x141cda35c CMP [RAX+0x38],4` select the value:
- null, or the parameter type is not 4 → `XMM10 = XMM8`, and `XMM8` is loaded from **`0x14550d868` = 1.0**
  (`0x141cd9700 MOVSS XMM8,[0x14550d868]`, `const` 1.0);
- type 4 → `XMM10 = [RAX+0x20]`.

So the 225 `.prp` materials **without** the tag get **1.0**, not 0 (and not "unset"). A viewer must use the
1.0 default when the parameter is absent; the earlier `GlossinessFactor != null` measurement is a viewer
reader field, not the engine value.

**5.6.4 Self-closing tags silently drop every `FILE` and `MODEL` of two shipped configs (63 tags, 2 files).**
`PropNode.Parse` treats `<Name/>` as an element **named `Name/`** and pushes it (the tag does not start with `/` and the
next tag is not `</>`, `PropDescriptor.cs:527-546`); the next `</Config>` pops it instead of its own node, so the
following reference becomes its child. Measured with `ObjectConfig.Read` on
`data/graphics/buildings/public/monument_01/monument_01_05/monument_01_05.cfg` and
`data/graphics/vehicle/horse_drawn_carriage/ambulance_incident/horse_drawn_carriage_ambulance_incident_rear.cfg`:

```
cfg 2 file(s): parsed 2, MODEL 0, PROP 40, FILE 0, DECAL 0
```

The two files declare **17 `FILE` and 2 `MODEL` nodes**; the reader returns 0 and 0. Every `<FileName>` is re-parented
under `Name/`, so `node.Text("FileName")` is null and `Collect` skips the node (`ObjectConfig.cs:169-226`). Nothing is
reported: `missing` counts a chain file the data source does not hold (`PlacementGraphic.cs:107-111`), so
`monument_01_05` loses its nested assembly (`monument_01_04_ground.cfg` and the rest) with `missing = 0` and no
`RenderOmission`. Occurrences: `<Name/>` 29, `<ColorGraph/>` 13, `<LightTexture/>` 13, `<TextureAtlas/>` 7,
`<FileName/>` 1 — 63 tags, 2 files (61 in `monument_01_05.cfg`, 2 in the ambulance file), 0 in `.prp`. The engine's
tokeniser handles the form (`FUN_14008eb40` strips the trailing `/` and opens a second, empty-named element,
`READER-FILEDB.md` §3) — a reader defect, not malformed data. Fix: treat a tag ending in `/` as a completed leaf
(`PropNode.Parse`, `PropDescriptor.cs:527-546`). (State of the fix after 2026-11-10 not re-checked in this merge.)

### 5.7 `.prp` `<Type>` → effect, and `.cfg` `ShaderID`

`FUN_141f05280` stores `<Type>` as an index into a 9-entry name table, `PTR_DAT_1451f17f0` (`.prp` field map:
[`ANNO1800-04-RDM-MESH-SKELETON.md`](ANNO1800-04-RDM-MESH-SKELETON.md) / [`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md),
from `PROP-MODELS.md` §3.3). Read out of `.xtext`:

| # | name | shipped `.prp` files | effect (proven by the key set) |
|---:|---|---:|---|
| 0 | `SimplePBR` | 1,464 | `prop_simple_pbr.fx` + `model_materials.fxh` |
| 1 | `Plant` | 488 | `prop_plant.fx` — declares exactly the Plant-only keys (`cAlphaRef`, `cShadowAlphaRef`, `cWindColorBoost`, `cPropTint*`, `cUseTerrainTinting`, `cBoostTerrainTinting`, `cTerrainTintIntensity`, `cAlignToTerrainNormal`, `DOUBLE_SIDED`, `DIFFUSE_ENABLED`, `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `FARM_FIELD_WIND`, `PROP_TINT_ENABLED`, `NORMAL_MAP_ENABLED`, `cPropDiffuseTex`, `cPropNormalTex`) |
| 2 | `Grass` | 49 | `prop_grass.fx` → `prop_terrain_object.fxh` (`cPropDiffuseTex`, `NORMAL_MAP_ENABLED`, `DOUBLE_SIDED`, `cAlphaRef`, `FARM_FIELD_WIND`, `cWindColorBoost`, `cAlignToTerrainNormal`, `cUseTerrainTinting`, `cTerrainTintIntensity`, `cGlossiness`) |
| 3 | `Pebble` | **0** | `prop_pebble.fx` |
| 4 | `Arctic` | 2 | not established (no `prop_arctic.fx`; the two files carry the SimplePBR key set) |
| 5 | `Decal` | 19 | `prop_decal.fx` — `cAlignOnWater`, `cDepthBias`, `cOpacity`, `cGlossinessFactor`, `cPropDiffuseTex`, `cPropNormalTex`, `cSpecularColor`, `cUseTerrainGrit` |
| 6 | `Terrain` | 233 | `prop_terrain.fx` — `cAdaptToTerrainNormal`, `ENABLE_TERRAIN_MATERIAL`, `cTerrainTexRepetition`, `cPropTerrainDiffuseTex/NormalTex`, `cNormalSkirtHeight`, `cUseTerrainGrit`, `cArctic*`, `cSubSurface*` |
| 7 | `Decal Detail` | 1,150 | `prop_decal_detail.fx` — `cPropDiffuseTex`, `cAlphaRef`, `NORMAL_MAP_ENABLED`, `cGlossiness`: the entire Decal-Detail key set |
| 8 | `Impostor` | **0** | `prop_impostor.fx` |

The `.cfg` half has no `<Type>` (`Type` occurs only under `DECAL`/`LIGHT`/`SEQUENCE`); an object's material family is
selected by `<ShaderID>` — 13 distinct values in the population: 0,1,2,4,5,6,7,8,9,14,16,17,18. The ShaderID → effect
census (INFERRED, data match) is the dispatch doc §5 (6 → `model_decal.fx`, 8 → `model_pbr.fx`, 7 → `model_water.fx`,
…); the older audit had only `ShaderID 8` → model shader, asserted in `PropModels.cs:683` from a 156/156 check on one
folder (§C row 5).

**What the viewer does per family** (2026-11-10) — the prop pass is one shader (`Shaders/Prop.hlsl`) with feature
gates; only two families are gated:

| family | viewer path | gates applied |
|---|---|---|
| `Terrain` | union shader | `ENABLE_TERRAIN_MATERIAL` + `USE_TERRAIN_TINT` + grit + `cNormalSkirtHeight` |
| `Plant` | union shader | `cUseTerrainTinting` + `cBoostTerrainTinting` + `cTerrainTintIntensity` + `cAlphaRef` + `cShadowAlphaRef` |
| `SimplePBR`, `Grass`, `Decal`, `Decal Detail`, `Arctic`, `Pebble`, `Impostor` | **same union shader, model branch** (`PlacementGraphic.cs:273-287`: `isModelFamily = !Terrain && !Plant`) | only the model keys (diffuse/normal/metallic/glow/alphaRef 0.3) |

So `Decal Detail` (1,150 files = 33.8 % of the `.prp` population), `Grass`, `Decal` and `Arctic` are shaded as models:
`cAlignOnWater`/`cDepthBias`/`cOpacity`/`cSpecularColor` never reach the Decal props, `SCALE_BY_VERTEX_LUMINANCE`
(23 Grass files) and `DISABLE_ALPHA_TO_COVERAGE` (148 files) are dropped, and the grass distance fade
(`prop_terrain_object.fxh:221-230`) is not applied — a code policy, not reported as a `RenderOmission`. Current prop
shading state: [`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md).

### 5.8 `.prp` `<Colors>` — what the engine does with authored colours

**Shipped shape (CONFIRMED).** `<Colors><Count>n</>` + `<Color0..Color9>.r/.g/.b` — 3,403 of 3,405 `.prp` carry the
block; **326 carry a non-empty palette**. Per family `Count` distribution: `SimplePBR` 1,464 files (0:1407, 1:32, 2:1,
3:5, 4:8, 5:7, 6:1, 9:1, 10:1); `Plant` 488 (0:259, 1:38, 2:97, 3:56, 4:20, 5:16, 6:1); `Grass` 49 (0:7, 1:1, 2:13,
3:24, 4:1, 5:1, 6:2); `Decal Detail` / `Terrain` / `Decal` / `Arctic` 1,454 (0 in every file).

**Proven (shader side).** Every prop effect multiplies a **per-instance packed colour** into the albedo — `data3.x` of
the instance constants, 8-bit RGB in 0..2 and 8-bit alpha:

```
functions_prop.fxh:101-110   float4 UnpackPropColor(uint packed)   // rgb = byte/127.5, a = byte/255
prop_plant.fx:404,415        float4 plantColor = UnpackPropColor(asuint(data3.x));  plantColor.a = 1.0;
prop_plant.fx:488,504        plantColor.rgb *= tintSample.rgb;  plantColor.rgb *= propTintSample;
prop_plant.fx:525,578        output.ObjectColor = plantColor;  albedo *= foliageMask > 0.0 ? input.ObjectColor.rgb * cDiffuseColor : 1.0;
prop_terrain_object.fxh:297,423   objectColor = UnpackPropColor(asuint(data3.x));  albedo = AirQualityAlbedoModify(diffuseMap.rgb) * input.ObjectColor.rgb;
prop_simple_pbr.fx:139, prop_decal.fx:193, prop_decal_detail.fx:215, prop_terrain.fx:346, prop_impostor.fx:270   (same)
```

**Proven (data side).** `<Colors>` is a `float3` vector in the descriptor: `FUN_14008c250(doc,"Colors")`, `Count` at
`+0x260`, `Color%d.r/g/b` at `+0x258 + i*0x10` — the engine's own stores read off `FUN_141f05280`. In all 326 non-empty
palettes the keys are `Color0..Color<Count-1>` with `.r/.g/.b` and nothing else (0 mismatches).

**Proven (viewer side).** The per-instance colour the viewer binds comes from the island document's
`PropGrid/Instances/None` `Color` (4 floats per instance, `IslandPropInstance.Color` at
`src/IslandEditor.Sequence/IslandPropInstance.cs:20`, bound at `PropModels.cs:736` → `Dx12Viewer.Props.cs:766-768`,
`constants[32..34] = mesh.DiffuseColor * instance.Color`).

**Disproven.** `PropDescriptor.cs:211-214` says the palette is unused because "the .rdm vertex colours are read
separately". The `.rdm` vertex colour is the **foliage mask** (`prop_plant.fx:351` `float4 Attributes : COLOR(0);`,
consumed at `:422,578` as `foliageMask`), so the reason is wrong though the conclusion holds. The mask only gates the
multiply: for a Plant without a vertex-colour mask the instance colour is ignored by the engine too.

**Conclusion (2026-11-28).** The palette has **no engine consumer**: `FUN_14008c250(doc,"Colors")` stores it in
the descriptor and nothing reads it back; the instance colour source is `data3.x` → `UnpackPropColor` →
albedo (already proven above). `<Colors>` is **authoring data**; the viewer keeps parsing and reporting it but
must not apply it. This closes §O item 1 as **not a gap**, not as "rule unknown".

### 5.9 Ranked fix list (2026-11-10; reader-side, no new constant needed)

| # | fix | why | files |
|---:|---|---|---:|
| 1 | `PropNode.Parse`: self-closing `<Name/>` as a leaf | silent loss of 17 `FILE` + 2 `MODEL`, §5.6.4 | 2 files, 63 tags |
| 2 | read `cAlignToTerrainNormal` (keep `cAdaptToTerrainNormal` as the skirt feature) | wrong value on 768 files, 3 of 7 families | 768 |
| 3 | add `DiffuseEnabled` to `PropMaterial` from `DIFFUSE_ENABLED` | 22 materials sample a forbidden texture | 22 materials (1,948 files carry the key) |
| 4 | assign `GlossinessFactor` in `PropDescriptor.ReadMaterial` | 0/225 for `.prp` | 225 |
| 5 | read `PROP_TINT_ENABLED` / `cPropTintTex` / `cPropTintTiling` / `cPropTintIntensity` | second tint multiply on Plant foliage | 486 (+38 for the texture) |
| 6 | `<Colors>`: keep parsing, correct the report line, do not apply until the selection rule is recovered | applying one would be a guess | 326 |
| 7 | read `FARM_FIELD_WIND` / `cWindColorBoost` | `colorBoost` is a still-frame albedo multiplier | 498 |
| 8 | report `WIND_RIPPLES_ENABLED` on the `.prp` path (reported for `.cfg` only, `PropModels.cs:820`) | 857 `.prp` files silent | 857 |
| 9 | read `DYE_MASK_ENABLED`, `SEPARATE_AO_TEXTURE`/`cSeparateAOTex`, `cUseLocalEnvironmentBox`/`cEnvironmentBoundingBox.*`, `cTexScrollSpeed` | four proven model-shader inputs, none reported | 206 `.prp` / ~5,700 `.cfg` each |
| 10 | read `WATER_CUTOUT_ENABLED` | material-level water cutout — **done 2026-11-28** for the model_pbr path (compiled pre-pass or Prop.hlsl cut-out PSO); other ShaderID families pending | 5,254 |
| 11 | expand the two `RenderOmission` lines (`PropModels.cs:819-820`) with counts and the `.prp` half, or bind the values | | 5,037-5,700 |
| 12 | read or report once the root flags `ForceZPrePass` / `EnableReflection` / `ForceHighResShadow` / `Indestructible` / `DisableReviveDistance` | EXE-proven, little static-frame effect except reflection | 2,424-3,403 |
| 13 | report the family fallback (`Grass`, `Decal`, `Decal Detail`, `Arctic` on the model branch) | 1,220 `.prp` files use a family whose effect the viewer does not run | 1,220 |

Not on the list: `cUseTerrainTint`, `ALPHA_REF`, `UV_*` — no shipped file carries them (§5.1). The `.prp` lookup policy
(`ResolveDescriptor`, `PropModels.cs:973-996`: `<stem>.prp` first, then the declared path, then `<stem>.brp`; with
3,424 `.brp` and 3,405 `.prp` shipped almost every `PropGrid` entry names a `.brp` and is drawn from the same-stem
`.prp`, because the `.brp` carries no mesh — `PROP-MODELS.md` §5) is a policy, not a key-level defect, and is not
documented as a substitution at the point of use (READER-AUDIT §0 row 11, formerly cited at `PropModels.cs:145-160`).

## 6. `DECAL` nodes (trace 2026-11-08)

Sources: every shipped `.cfg`, shipped `decal_pbr.fx` and `decal_terrain.fx`, and the exe.

### 6.1 Population (CONFIRMED, all 7,927 `.cfg`)

2,570 `.cfg` contain `<Decals>`; 3,573 `DECAL` nodes (= the dispatch doc §2a DECAL count).

| `<Type>` | nodes | `ShaderID` of its material | `OnStreets=1` |
|---|---:|---|---:|
| `Terrain` | 3,497 | 1 (all) | 2,387 |
| `Terrain-Baked` | 67 | 2 (all) | 22 |
| `Vehicle` | 7 | 1 | 7 |
| `Projected` | 2 | 1 | 2 |

On `DECAL` nodes `ShaderID 2` occurs exactly with `Terrain-Baked` (67/67), so the viewer-side table `2 → Glass`
(`HARDCODE-CORE.md:71`) is not a game fact for decals (§C row 4). Other config types were not counted here. Distinct
from MODEL materials with `ShaderID 6` (`model_decal.fx`, 619 materials — dispatch doc §5).

### 6.1a The DECAL serializer `FUN_141c9f530` (CONFIRMED, 2026-11-28)

The DECAL config class vtable is `0x1451ef298`. Its `+0x8` slot (`0x1451ef2a0`) is `0x1407c6580`
(`MOV EAX,0x7; RET`, the ConfigType getter) and its `+0x38` slot (`0x1451ef2d0`) is `0x141c9f530`; the
constructor is `0x141c9f4e0` and the destructor `0x141cff860` deletes a `0x110`-byte object — the same
size the DECAL factory pool uses (`ANNO1800-31-CFG-CONFIG-DISPATCH.md` §1). This is the serializer the
dispatch document's §3a had left open: it is reached through the class vtable slot, not a direct call,
which is why the "28 direct callers of the shared base serializer" test did not list it.

Read direction (`param_2+0x91 == 0`) — the write arm looks the `Type` name up and writes it:

| offset | field | evidence / shipped name string |
|---|---|---|
| `+0x78` | `Type` index | name table `0x1451ef270`: 0 `Terrain` (`0x145075338`), 1 `Vehicle` (`0x1451ebff0`), 2 `Projected` (`0x1451ec010`), 3 `Terrain-Baked` (`0x1451ea538`); `0x141c9f59f MOV [R15+0x78],EBX`; field name `Type` `0x145058714` |
| `+0x80` | `Name` | `0x141c9f6a0 LEA R8,[R15+0x80]`; `0x145050348` |
| `+0xa0` `+0xa4` `+0xa8` | `Extents.x` `.y` `.z` | `0x141c9f6b6 LEA R8,[R15+0xa0]`; `0x1451ea108`, `0x1451ea138`, `0x1451ea128` |
| `+0xac` `+0xb0` `+0xb4` `+0xb8` | `TexCoords.x` `.y` `.z` `.w` | `0x141c9f6f8 LEA R8,[R15+0xac]`; `0x1451ea7f0`, `0x1451eafd0`, `0x1451eafc0`, `0x1451eaff0` |
| `+0xbc` | `OnStreets` bool | `0x141c9f750 LEA R8,[R15+0xbc]`; `0x1451eafe0` |
| `+0xc0` | `FadeDuration` int | `0x141c9f769 LEA R8,[R15+0xc0]`; `0x1451eb010` |
| `+0xc4` `+0xc5` | `HasDetails`, `DetailMeshEmpty` bool | `0x1451eb000`, `0x1451eb030` |
| `+0xc8` | `DetailColorKey` (child) | `0x1451eb020` |
| `+0xd4` | `DetailColorTolerance` (child) | `0x1451eb050` |
| `+0xe0` `+0xe4` | `DetailAlphaRef`, `DetailDensity` floats | `0x1451eb040`, `0x1451eb080` |
| `+0xe8` | `DetailScaleRange` (child) | `0x1451eb068` |
| `+0xf0` | `DetailTemplateFileName` file | `0x141c9f822 LEA R8,[R15+0xf0]`; `0x1451eb098` |

Cross-check over all 7,927 shipped `.cfg` (`SequenceCore --decal-census`, 2026-11-27): 3,573 DECAL
nodes = 3,497 Terrain + 67 Terrain-Baked + 7 Vehicle + 2 Projected, exactly the four table entries; every
field above has the census count (3,573 each; the detail fields 3,533). `Transformer` (2,154 nodes) is
**not** read by this serializer — the nested `ORIENTATION_TRANSFORM`/`COLOR_TRANSFORM` sample in
`data/graphics/particles/decals/bird_scat/birdscat.cfg`; its reader is still OPEN.

Worked example: `data/graphics/particles/decals/bird_scat/birdscat.cfg` is the `Projected` sample
(`<Type>Projected</Type>`, `Extents 0.5/0.5/0.5`) and carries the `Transformer` block the serializer
does not read; `data/dlc03/graphics/landscape/terrain/decals/arctic_ground/arctic_ground_01.cfg` is the
`Terrain-Baked` sample (`Extents 8/2/8`, `cDiffuseColor 1.4`, `cDiffuseOpacity 0.3`).

### 6.2 `Terrain` decals: `decal_pbr.fx` (CONFIRMED, shipped shader lines)

- Vertex input (`:83-92`): position, normal, tangent, uv, age, UV coverage, aspect — matches the material's
  `P3f_N3f_G3f_T2f_T1f_T1f_T1f`.
- Instance data (`:131-144`): row 0 = colour, alpha, clamp flag, height-map fade; rows 1-3 = world matrix.
- Placement (`:150`, `:182`): **per vertex**, `positionWS.y = SampleTerrainHeightMap(positionWS)`.
- Frame (`:166-178`): normal from three height samples 0.5 apart; only the tangent frame is rotated by the matrix.
- Sampling (`:402`): `saturate(uv)` when the clamp flag is set. Shading (`:428`): the shared `psPbrDefault`.
- State (`:532-537`): `CullMode CCW`, depth test on, **no depth write**, `PREMULT_ALPHA_BLEND_STATES`.

### 6.3 `Terrain-Baked`: drawn into the terrain bake, not as a surface

`TERRAIN-BAKE.md:37` lists `TerrainBakeDecal` (`vsBakeDecal`/`psBakeDecal`) in `RTT_TERRAIN_BAKE`
([`ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`](ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md)). `cDiffuseOpacity` 0 with a
normal map (e.g. `ice_cracks_04.cfg`) bakes only the normal into the terrain (`decal_terrain.fx:71`).
`decal_terrain.fx:181` states its own vertex shader is used only for visualization in the tool.

### 6.4 Engine passes (`ENGINE-PASS-INVENTORY.md` → [`ANNO1800-16-RENDERER-CORE.md`](ANNO1800-16-RENDERER-CORE.md))

`Decals (Z Pre-Pass)` `0x141c39340` → `0x141ccdf00`; `Decals before Streets` `0x141c39590` → `0x141ccdd80`; `Decals
after Streets` `0x141c395b0` → `0x141ccde40`. `0x141ccdf00` calls `FUN_141cf1f60(DAT_1462bc6e0, 8, flags, pass)` and,
when bit 15 of `*(DAT_1462d7748+0x310)` is clear, again with `0x10`. **INFERRED:** those arguments select decal subsets.

### 6.4a Viewer (2026-11-27, rule corrected 2026-11-28)

`Type Terrain` DECALs draw with the compiled `decal_pbr` variant chosen by the material's own defines (FxoFamily), technique
`TerrainDecal`, state block `sbDecal` by name, `cbDecal` and the material blocks/textures by RDEF name, after the terrain and
before the props (`Dx12Viewer.ShippedDecals.cs`). Decal-only configs with a `Type Terrain` DECAL are no longer dropped by
`IslandPlacementAssets` (`PL-DECAL-TERRAIN`); configs whose DECALs are all `Terrain-Baked`/`Vehicle`/`Projected` are
`PL-DECAL-BAKED`. Census and open decode jobs: `audit/DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md` (re-run 2026-11-27 with
`SequenceCore --decal-census`, same counts as §6.1).

**Corrected 2026-11-28 — two rules, both from shipped data, took the draw from 3/16 to 16/16 on `moderate_c_01`:**

1. The local define set is the material's tags **plus the shipped schema defaults** (`model_materials.fxh:191-197`
   `PARALLAX_MAPPING_ENABLED` `default = true`, `:245-254` `cUseLocalEnvironmentBox` `default = true`, `:267-273`
   `GLOW_ENABLED` `default = true`). Without them the derived set was one the game never compiled, which is what
   `no shipped variant for [...]` reported. The check is the shipped cache: all 39 of the 47 `decal_pbr` local sets that
   carry `cUseLocalEnvironmentBox` also carry `PARALLAX_MAPPING_ENABLED`, and the `.cfg` never names that pairing
   (`ANNO1800-06-SHADERS-FXO.md` §3.3 producer 3).
2. The material `<VertexFormat>` no longer gates the draw. The Terrain DECAL vertex is engine-generated
   (`FUN_141e6a490`, 14 floats, §6.5) and `DecalVariant` builds the PSO with that same `P3f_N3f_G3f_T2f_T1f_T1f_T1f`
   layout, so a material that declares the 5-element model format (`P3f_N3f_G3f_T2f_T1f`, 39 of 139 parts at 160×90
   across 200 island renders) still draws its generated grid; the declared value is reported once and ignored.

Constants follow the same declaration: a material that omits `cParallaxScale` takes the schema's `default = 1.0`
(`:182-189`), not 0. Still open: the technique choice (`TerrainDecal` vs `TerrainDecalDetailed`/`psDecalParallax` at
quality ≥ 2, §6.4b) and the `cDecalInstanceData` producer — unchanged by this fix.

### 6.4b Technique / pass selection (INFERRED, 2026-11-28)

`FUN_141cf1f60(scene, category, viewMask, ctx)` selects a scene category by `entry+8 == category` and
`entry+4 & viewMask` (`0x141cf1f60`), then calls `FUN_141cce020(ctx, list, batch, category)`. The four
call sites use category `8` (`Decals (Z Pre-Pass)`, `0x141ccdf00`), `0x10` (its second call when bit 15 is
clear), `1` (`Decals before Streets`, `0x141ccdd80`) and `2` (`Decals after Streets`, `0x141ccde40`). So
`8`/`0x10` are **pass categories**, not technique ids, and `1`/`2` are the before/after-streets split of
the same decals.

`FUN_141cce020` reads the batch flag byte at `+1` (`bVar1`):

- top two bits (`bVar1 >> 6`) select the class: `0` terrain, `1` vehicle, `3` group 0;
- terrain (`0`): group `0` for every category when `(bVar1 & 0x18) < 8` or quality
  `*(int*)(settings+0x68) < 2`; otherwise category 1/2 → `4` (TerrainDecalDetailed), category 8 → `3`
  (TerrainDecalCutoutDetailed), category `0x10` → `1` (TerrainDecalPreZ). The branch is in
  `FUN_141cce020`; the draw loop is `FUN_141cce430` (`0x141cce4f4`);
- vehicle (`1`): group `6` when `(bVar1 & 0x18) == 8` and quality >= 2, otherwise group `5`
  (`FUN_141cce170` at `0x141cce212`).

The group index is passed to `FUN_141cdd150(material, index)` and `FUN_141cdd240(..., 6, 1, 0, ...)`
(`0x141cce4f4`). The compiled `decal_pbr` technique order is fixed in every `.fxo` variant
(`SequenceCore --fxo-family`): `0 TerrainDecal`, `1 TerrainDecalPreZ`, `2 TerrainDecalDepth`,
`3 TerrainDecalCutoutDetailed` (0 passes), `4 TerrainDecalDetailed` (`psDecalParallax`),
`5 VehicleTrack`, `6 VehicleTrackDetailed` (`psDecalParallax`), `7 VehicleTrackDepth`. **INFERRED:** the
group index is the effect technique index (the group array is built per technique); the constant `6` in the
draw call is a pass/draw argument, not the technique. Cross-check: 3,497 Terrain decals reach groups
0/1/3/4 and 7 Vehicle decals reach 5/6 — the names that match those indices. **OPEN:** which of categories
1/2 is `OnStreets=1` (the shipped split is 2,387/1,110); the group-to-PSO table itself.

### 6.5 Decal mesh `FUN_141e6a490` (`DecalMeshVB`, instruction-read)

Caller `FUN_141e6bd10` passes `[RDX]` and `[RDX+8]` as X and Z size (`0x141e6c391..0x141e6c39d`). That this vector is a
decal's `Extents.x` / `Extents.z` is **INFERRED**: the reader `FUN_141c9f530` stores them at `+0xa0` / `+0xa8`, the same
x/z spacing (see §C row 7 on the DECAL serializer).

| step | rule | evidence |
|---|---|---|
| reject | size x or z <= 0 returns null | decompile |
| columns, rows | `ceil(size * 2.0 + size * 2.0)`, i.e. `ceil(4 * size)`; float at `0x14550da48` is 2.0 | `0x141e6a501..0x141e6a52d`, `const` |
| limit | either count > 255 returns null | `0x141e6a53b..0x141e6a54e` |
| cache | keyed `rows << 8 | columns` in the map at `this+0x180` | decompile |
| vertices | `(columns+1)*(rows+1)`, stride 0x38 | decompile |
| position | `(u - 0.5, 0, v - 0.5)`, `u = x/columns`, `v = y/rows` | stores at `lVar17` |
| uv | `(u, 1 - v)` | `+0x24`, `+0x28` |
| last two floats | `1 / (columns * rows * 4)`, `size.x / size.z` | `+0x30` |
| indices | 16-bit; 6 per cell for `TerrainDecal` (`iStack_a0 = cells*6`); the buffer also reserves 4 per cell (`cells*10`) | decompile |

`Extents` is a **half** size (CONFIRMED, 2026-11-28): the caller passes `nodeScale * Extents`
(`0x141c9d2f1`/`0x141c9d303`/`0x141c9d30b`) and `FUN_141e6bd10` doubles each scale component before it builds
the matrix (`0x141e6bdfa ADDSS XMM6,XMM2` x, `0x141e6bdd9 ADDSS XMM7,XMM3` y, `0x141e6be79 ADDSS XMM0,XMM14`
z), so the world matrix scales the `[-0.5, 0.5]` grid by `2 * nodeScale * Extents` (about 2 cells per world
unit, 0.5 world units per cell) and the shader snaps each vertex to the terrain: `Extents 8 x 8` → a 32 x 32
grid over 16 x 16 world units. The earlier evidence (config `Radius == |Extent|`, one mesh 3.576 across for
an `Extent` of 1.788) agrees; the instruction now proves the doubling.

Vertex fields, instruction-read (CONFIRMED, 2026-11-28): the 0x38-byte record is written as four chunks at
`+0x00`, `+0x10`, `+0x20`, `+0x30` — `0x141e6a6c8`, `0x141e6a6d0`, `0x141e6a6ed`, `0x141e6a6f8`
(`MOVUPS`/`MOVSD`). The stack constants are zeroed at `0x141e6a687`/`0x141e6a699`/`0x141e6a6a1`, and
`0x14550f3d0` is the float4 `(0,1,0,1)` that supplies the flat normal. Field by field: position `+0x00` = `(u-0.5, 0, v-0.5)`; normal
`+0x0c` = `(0,1,0)`; tangent `+0x18` = `(1,0,0)`; uv `+0x24` = `(u, 1-v)`; **Age `+0x2c` = 0.0**
(the store at `0x141e6a6ed` covers `+0x20..+0x2f`, and its fourth lane is the zeroed age); `UVCoverage
+0x30` = `1/(columns*rows*4)`; `Aspect +0x34` = `size.x/size.z`. Consequence: a generated terrain decal
has no age, so the age fade in `decal_pbr.fx:268` (`Age > 0 ? ... : 1`) is inert for it; only a mesh
whose builder writes a non-zero age can age. The flat normal/tangent are only the grid basis — the
vertex shader recomputes the terrain normal from three height samples and rotates only the tangent
(`decal_pbr.fx:166-178`).

`FUN_141cd7bd0` holds the string `(on-the-fly-generated decal mesh)`; `FUN_141cceaa0` creates a separate `DecalVB` with
the same format.

### 6.6 The `cbDecal` instance row — producer and lanes (CONFIRMED, 2026-11-28)

`constants_decal.fxh:19-23` declares `cbDecal { float4 cDecalInstanceData[1024]; }`, and `:14`
`NUM_CONSTANTS_PER_DECAL 4`; `decal_pbr.fx:127-144` reads `index = instanceID * 4`, row 0 and rows 1-3.
The CPU writer is `FUN_141cd0a70(decalObject, buffer, floatIndex)`:

- `[RCX+0x38]` = the per-decal source instance (`0x141cd0a8f MOV RBX,[RCX+0x38]`); a null source returns.
- It writes four float4 at `buffer + index*16` (`0x141cd0cf6`, `0x141cd0d1c`, `0x141cd0d45`,
  `0x141cd0d56` `MOVUPS`). Call sites: `0x141cce5ea` (instanced batch, index `uVar11*4`) and
  `0x141cce2d5` (single); the batch caps at `0x100` decals (`0x141cce4d6 MOV EBX,0x100`) and uploads
  `0x4000` bytes (`0x141cce6a1 MOV R8D,0x4000`) — 256 rows of 64 bytes.

| lane | value | rule and evidence |
|---|---|---|
| row0.r | packed instance colour | `PackColor(rgb/2)`; `rgb` = source `+0x14/+0x18/+0x1c` (`0x141cd0ab8 MOVUPS XMM9,[RBX+0x14]`), packed with `floor(c*0.5*128+0.5)` and base 129 (`0x141cd0acb..0x141cd0b55`; constants `0x14550d700` = 0.5, `0x14550de08` = 128.0, `0x14550de0c` = 129.0); shader `UnpackColor(row0.r)*2` (`functions.fxh:172-196`, `decal_pbr.fx:133`). The rgb comes from `FUN_141c9d590`: the packed ARGB word at `[RDI+0x24]` (`0x141c9d8b5 MOV ECX,[RDI+0x24]`), bits 16-23/8-15/0-7 (`0x141c9d8c0`, `0x141c9d8d3`, `0x141c9d8e1`), stored at `0x141c9d9a1 MOVUPS [RBP+0x14],XMM0`; `RDI` is the block passed as `param_2`, which also carries the node position `[0..2]`, rotation `[3..6]`, scale `[7]`, colour `[9]`, flags `[0xc]` (INFERRED block meaning from the stores; the offsets are CONFIRMED). Flags: `0x20` darkens RGB by 0.8 (`0x141c9d794` path), `0x1300` adds 0.3 x the colour at `+0x2c` (`0x141c9d8e4` path), Type 1 forces `(1,1,1)` (`0x141c9d98d CMP [RBP+8],1`, `0x141c9d993 MOVAPS XMM0,[0x14550f640]`). The DECAL config itself has no colour field (§6.1a), so this is an object/material parameter, not `<Type>` content. The parallel material-parameter path `FUN_141c98da0` unpacks a packed ARGB word into `cDiffuseColor` the same way (`0x141c98f76/0x141c98f93/0x141c98fa8`, stores `0x141c98fd7..0x141c98fe1`), which is why this lane is read as a colour; whether the decal block's word is that same `cDiffuseColor` override or a separate per-instance tint is **OPEN**. |
| row0.g | alpha | `c.a` = bits 24-31 of the same word (`0x141c9d8e1 SHR ECX,0x18`), stored by the same `MOVUPS`; for Type 0 `FUN_141cced50` then overwrites source `+0x20` with the object-view-distance fade: `1 - clamp((D² - (OV² - 10000)) / 10000, 0, 1)`, and `0` when `D² > OV²`; `OV² = settings+0x9c`, 10000 = `0x14550df94` (10,000 m² = a **100 m** band — squared units, `docs/RULES.md` rule 5). Evidence `0x141ccedf3`, `0x141ccee05`, `0x141ccee2d`, `0x141ccee40`. Below the band the value written by `FUN_141c9d590` stays. |
| row0.b | clamp flag | `1.0` when source `+0x08 == 0` (Type 0 Terrain), `0.0` for Types 1-3 (`0x141cd0b38 MOV EAX,[RBX+8]`, `0x141cd0b5c JNZ`; the mode-0 arm sets `fVar10 = 1.0`). It is a constant per Type, not a `.cfg` field; `decal_pbr.fx:402` saturates the UV only when it is non-zero. |
| row0.a | height-map fade | `clamp((60 - d) * 0.0625, 0, 1)`; `d` = decal object `+0x70` (a linear distance; producer OPEN); `1.0` for Type 1 (`0x141cd0c5d CMP EAX,1`, `0x141cd0c62 MOVAPS XMM1,XMM4`). Constants `0x14550dda4` = 60.0, `0x14550d54c` = 0.0625, `0x14550d868` = 1.0; evidence `0x141cd0b66`, `0x141cd0b6e`, `0x141cd0b86`, `0x141cd0ba7`, `0x141cd0bab`. Used only for parallax displacement (`decal_pbr.fx:486`). |
| rows 1-3 | world matrix | Rows of the world matrix with translation in `.w`: `FUN_141cd0a70` gathers the source 4x4 columns (`0x141cd0b5e`..`0x141cd0b92` load `[RBX+0x60/0x70/0x80/0x90]`) and writes `row1=(m00,m01,m02,tx)`, `row2=(m10,m11,m12,ty)`, `row3=(m20,m21,m22,tz)` (`0x141cd0cf6`..`0x141cd0d56`). For Type 0 the source 4x4 is column-major and is built by `FUN_141e6bd10` from node position `+0x48`, quaternion `+0x54` and scale `node+0x64 * Extents.xyz` (`0x141c9d325 CALL 0x141e6bd10`; scale loads `0x141c9d2f1`/`0x141c9d303`/`0x141c9d30b`); the builder doubles the scale (`0x141e6bdfa`, `0x141e6bdd9`, `0x141e6be79`) and writes the 4x4 to source `+0x60..+0x9c` (`0x141e6c357`..`0x141e6c38a`). Type 3 uses `FUN_141e6d540` with the same `nodeScale * Extents` vector and the same row layout. The static matrix at `0x145e64e90` is the identity, so there is no extra basis. The shader sets `matWorld[3]=(0,0,0,1)`, transposes and reads `Center = matWorld[3].xyz` (`decal_pbr.fx:137-148`), so `.w` is the translation. |
| Types 1 and 2 (`Vehicle`, `Projected`) | rows 1-3 = identity | `0x141cd0c09 MOVAPS XMM0,[0x145e64e90]` (identity), not the node matrix; the `CMP EAX,1` at `0x141cd0c5d` only forces the height fade to 1 for Type 1. Their meshes are therefore already world-space (INFERRED for the geometry; the row content is CONFIRMED). |

Type branches in `FUN_141c9d0f0` (all 3,573 nodes): 0 Terrain → `FUN_141e6bd10` mesh + above matrix;
1 Vehicle → `FUN_141e6c490` with width `2 * nodeScale * Extents.x` (`0x141c9d2b5`, `0x141c9d2c9`);
2 Projected → its own instance struct (`0x141c9d2a3` copies `TexCoords` to `+0x64`); 3 Terrain-Baked →
`FUN_141e6d540`. Counts per type: 3,497 / 7 / 2 / 67 (§6.1).

Answer to the DECAL-2 matrix question: for Types 0 and 3 the engine's instance matrix is `S(2 *
nodeScale * Extents.x, 2 * nodeScale * Extents.y, 2 * nodeScale * Extents.z) * R * T` on a `[-0.5,0.5]`
mesh, so the world footprint is `2 * nodeScale * Extents.x` by `2 * nodeScale * Extents.z`; Types 1 and
2 use the identity instead. The y scale for Types 0/3 is `2 * nodeScale * Extents.y`; it does not move
the vertices (mesh y = 0 and the vertex is snapped to the terrain) but it participates in the tangent
frame. The viewer's `S(2*Extents.x, ?, 2*Extents.z)` is consistent with this **only** if its mesh is the
same `[-0.5,0.5]` grid and its `?` is `2*nodeScale*Extents.y`; an `S(2*Extents)` applied to a `[-1,1]`
mesh would be twice too large.

Open in this row: the writer of decal object `+0x70` (height-fade distance); the origin of the ARGB word
at material parameters `+0x24`; the Type 2/3 geometry beyond the branch above.

### 6.7 Vehicle track and Projected geometry (Vehicle CONFIRMED, Projected OPEN; 2026-11-28)

**Vehicle (`Type 1`, 7 shipped nodes).** `FUN_141c9d0f0` computes the track width
`2 * nodeScale * Extents.x` (`0x141c9d2b5 MOVSS XMM3,[RDI+0x64]`, `0x141c9d2be MULSS XMM3,[RBX+0xa0]`,
`0x141c9d2c9 ADDSS XMM3,XMM3`) and calls `FUN_141e6c490(..., width)` at `0x141c9d2cd`. That function
creates a 0x50-byte track object, stores the width in three floats (`+0x24/+0x28/+0x2c`), and calls
`FUN_141e6c720`. `FUN_141e6c720` builds a **strip**: a ring buffer of up to 1000 track nodes (trim at
`1000 < count`), two 0x38-byte vertices per node at the centre ± the node's half-width components
(`pfVar6[10..12] * 0.5`), with the position's y adapted through `FUN_141dccb50` when the decal has a
terrain binding (`lVar5+0x18` → `+0x80`). The vertex layout is the same `DecalVertex` as §6.5. The
vertices are world-space, which is why Types 1/2 use the identity instance matrix in §6.6.

**Projected (`Type 2`, 2 shipped nodes, `birdscat.cfg`).** `FUN_141c9d0f0` creates a direct source struct
(`0x141c9d2a3` copies `TexCoords` to `+0x64..+0x70`) and `FUN_141cd0a70` uses the identity matrix; the
mesh/projection producer is still **OPEN**.

## 8. Reachability from the islands, and the archive override

`--island-refs` (population run, `%TEMP%\opencode\trace\refs-all.csv`), CONFIRMED data counts:

| reference kind | islands | references | resolved | unresolved |
|---|---:|---:|---:|---:|
| `placement.config` — `.cfg`/`.prp` `FileName`/`PROP`/`FILE` chain | 279 | 20,425 | 20,425 | 0 |
| `placement.mesh` — `.cfg` `MODEL/FileName` (`.rdm`) | 251 | 22,814 | 22,814 | 0 |
| `placement.texture` — `cModelDiffTex` / `cModelNormalTex` / `cModelMetallicTex` | 278 | 18,432 | 18,432 | 0 |
| `placement.missing` — a chain file the install does not hold | 0 | 0 | 0 | 0 |
| `gamedata.placementconfig` — the island's own `DynamicVariation/ConfigFilename` | 2 | 2 | 2 | 0 (dev/test placeholders) |
| `prop.resource` — every `data/` value a `.prp` names | 287 | 65,788 | 65,516 | 272 (3 paths) |

The only unresolved `prop.resource` values are three textures the install does not ship:
`flowers_earth/maps/flower_earth_diff.psd` (255 islands, no file anywhere), `dummy_andy/anno7_stuff/palmtree.psd` (8)
and `addon01/…/prop_atlas_2k_diff.psd|.jpg` (9; shipped copies with the same basename are in dlc03/dlc06/dlc12, so the
viewer's unique-basename relocation refuses them rather than bind a possibly different atlas). Former
`placement.missing` LOD cases are resolved by `LodSibling.Resolve`: `fortress_square_01_02_lod0.rdm` → shipped
`_lod1.rdm`, `wall_top_trim_01.rdm` → shipped `_lod0.rdm`, each printed as `RenderOmission placement LOD` with both
paths. The 302-island placement scan (`audit/PLACEMENT-SCAN-2026-11-08.csv`) reports 0 missing / 0 unresolved.

**The asset document ships in 23 archives (CONFIRMED).** `data/config/export/main/asset/assets.xml` exists in `data0` …
`data33` (90,951,631 B → 289,292,488 B, cumulative). `file.db` holds **one record per path** (442,067 records, zero
duplicate paths) and that record's `ArchiveFileIndex` points at **archive 33**. The engine builds its archive array in
`ArchiveFiles` order (`FUN_14007db50`, `0x14007ded7` reads `"ArchiveFiles"`, `0x14007e402` allocates one 0xa8-byte
object per 0x28-byte entry) and `FUN_14009eb20` reads each record's `ArchiveFileIndex` (`0x14009f377`). Reading
`data0.rda` directly sees the stale 90 MB document; `120243 fortress_platforms_02` (a1800 GU18.4 record, 8 variation
configs) is present only from `data16` onward. Full evidence: `engine/ENGINE-ARCHIVE-OVERRIDE.md` →
[`ANNO1800-01-CONTAINERS-FILEDB.md`](ANNO1800-01-CONTAINERS-FILEDB.md). Both the `.prp` and `.cfg` dumps of §1.2 come
from `file.db` (`GameFileDatabase.Open(maindata)` → `RdaFileSystem`), so the override is honoured.

## 9. Reproduce

```
IslandViewer --cfg-audit "<game>" %TEMP%\opencode\cfg-audit
```

Outputs: `cfg-files.csv` (one row per file), `cfg-tags.tsv`, `cfg-tags-by-type.tsv`, `cfg-configtypes.tsv`; since
2026-11-27 also `cfg-engine-table.txt` (dispatch doc §2a).

The READER-PRP census used scratch tools under `%TEMP%\opencode\prp-census` (not in the repository): `prp-census`
(dump every text `.prp` out of `file.db` → `prp-population\all`, `prp-files.tsv`), `census.py` (tag census of both
populations → `prp-tags.tsv`, `cfg-tags.tsv`, `prp-values.tsv`, `cfg-values.tsv`, `census.json`), `bytype.py`
(per-`<Type>`), `exescan.py` (image literal scan → `exe-scan.json`) and `evidence.py`, `literals2.py` (the literals of
`FUN_141ca9ff0`, from `corpus\all\chunk-07.c`), `typetable.py` (the 9-entry `<Type>` table), `balance.py` /
`colors.py` (grammar balance, palette shape), `prp-reader-probe` (the viewer's readers over both populations),
`build_census.py` (rebuilds `audit/READER-PRP-2026-11-10-census.tsv`). Shader line numbers refer to sources extracted
under `%TEMP%\opencode\fxsrc` and `%TEMP%\opencode\include`.

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---:|---|---|---|---|
| 1 | READER-AUDIT §0 row 1: `cAlphaRef`, `GLOW_ENABLED`, `cEmissiveColor` are "invented keys" (0 image hits) | real engine keys; scan correct, conclusion wrong; true statement: "not declared by the model effect; the hardcoded `ALPHA_REF 0.3` applies to SimplePBR only" | shipped effect declarations §5.1 (`model_materials.fxh:269`, `:277`, `prop_plant.fx:125` …) | READER-AUDIT (older) → 2026-11-10 |
| 2 | `PropDescriptor.cs:504`: "neither shipped format contains a self-closing tag (.cfg 0/2 sampled)" | 63 self-closing tags in 2 `.cfg`; they drop 17 `FILE` + 2 `MODEL` nodes | population scan §5.6.4 (a sample of 2 made 0/2 look like 0/7,927) | → 2026-11-10 |
| 3 | `PropDescriptor.cs:28`: every shipped `.prp` uses the plural form (262/262); singular = engine-only | **3,389 files use `<Materials>`, 12 use `<Material>` only**, 2 neither (stubs); reader handles both (`PropDescriptor.cs:114-136`; probe: 4,368 of 4,370 materials get a diffuse path) — comment fix only | population scan | → 2026-11-10 |
| 4 | viewer table `ShaderID 2 → Glass` (`HARDCODE-CORE.md:71`) | on `DECAL` nodes `ShaderID 2` = `Terrain-Baked` exactly (67/67); dispatch doc §5 leaves 2 "not matched" for MODEL materials | DECAL census §6.1 | → 2026-11-08 / 2026-11-27 |
| 5 | READER-PRP §8.4: `ShaderID` → effect not recovered; only `ShaderID 8` → model shader (`PropModels.cs:683`, 156/156 one folder) | INFERRED census mapping in dispatch doc §5 (6 → `model_decal.fx`, 9 → `model_frame_cycle.fx`, 7 → `model_water.fx`, 4/5 → cutout, 16/17 planet, 8 → `model_pbr.fx`, 0 → cloth); engine table still DS-owned | data match over 7,927 `.cfg` | 2026-11-10 → 2026-11-27 |
| 6 | CFG-AUDIT §1: `ShaderID` takes part only in the failure-marker mode | ShaderID 6 MODELs are drawn in the blended decal pass (`PropModel.ModelDecal`) | dispatch doc §5 | 2026-11-07 → 2026-11-27 |
| 7 | CFG-DECALS: the DECAL reader is `FUN_141c9f530` (stores `Extents` at `+0xa0`/`+0xa8`) | **RESOLVED 2026-11-28: `FUN_141c9f530` IS the DECAL serializer.** Its class vtable is `0x1451ef298`; slot `+0x38` (`0x1451ef2d0`) holds it, slot `+0x8` (`0x1451ef2a0`) is `0x1407c6580` = `MOV EAX,0x7; RET`, ctor `0x141c9f4e0`, dtor `0x141cff860` (0x110 bytes). The dispatch audit's "not among the 28 callers of the base serializer" was a direct-call test; this serializer is vtable-dispatched and does not call the shared base. | `0x1451ef2d0` → `0x141c9f530`; `0x1407c6580` bytes `B8 07 00 00 00 C3`; §6.1a, dispatch doc §2/§3a | 2026-11-08 / 2026-11-28 |
| 8 | OBJECT-CONFIG §2 / PROP-MODELS §3.2 / `PropDescriptor.cs:28,36`: `262` `.prp` "on disk", `140/126` extracted descriptors, `99/98` props, "225 `MODEL` nodes", "142 resolved configs" | island- or folder-scoped; population is **3,405** text `.prp` + **3,424** `.brp`, 7,927 `.cfg`, 20,824 `MODEL` nodes, 24,009 `MODEL` materials | population scan | 2026-11-07 → 2026-11-10 |
| 9 | READER-PRP: 20,824 `MODEL` nodes in the population | dispatch doc §2a: MODEL 19,603 config nodes | not decided — different counters (independent tokeniser vs engine-table load); OPEN, §O | 2026-11-10 / 2026-11-27 |
| 10 | `PropDescriptor.cs:211-214`: palette unused because ".rdm vertex colours are read separately" | the `.rdm` vertex colour is the foliage mask (`prop_plant.fx:351`, `:422,578`); conclusion (no viewer pass consumes the palette) stands | shader lines §5.8 | → 2026-11-10 |
| 11 | READER-AUDIT §0 row 11: `PropModels.cs:145-160` prefers `<stem>.prp` | same policy, now at `ResolveDescriptor` `PropModels.cs:973-996`; a policy, not a key defect | code read | → 2026-11-10 |

## O. Open

1. **`<Colors>` selection.** Per-instance colour proven (`data3.x` → `UnpackPropColor` → albedo) and its source in the
   island document proven (`PropGrid/Instances/None` `Color`). Not established: whether the `.prp` palette feeds it,
   and by what rule. The palette fields `+0x258`/`+0x260` occur on 1,633 decompiled corpus lines across 25 chunks; the
   descriptor type is not applied in that Ghidra project, so a field xref is impossible without applying the struct.
   Candidates: (a) a per-instance pool (matches the 1..10 entries and the `data3.x` shape), (b) a variation palette for
   the vegetation generator ([`ANNO1800-11-VEGETATION.md`](ANNO1800-11-VEGETATION.md)). Next: apply the prop-descriptor
   type (`.prp` field map) in a write-enabled project copy, then xref the two fields.
2. **Material keys with no consumer in either source** — `cMetallic`, `cAmbientOcclusion`, `SCALE_BY_VERTEX_LUMINANCE`,
   `cTrunkWindDeflection`, `cLeafWindDeflection`, `DISABLE_PLANT_SSAO`, `ENABLE_SHADOW_NOISE`+`cShadowNoise*`,
   `cTranslucency`/`cBackFaceTranslucency`/`cNormalEqualize`, `cEdgeAlphaIntensity`, `cSunLitSpot`/`cSunReflectSpot`,
   `DISABLE_ALPHA_TO_COVERAGE`, `cGritEffect`/`cGritEffectSlopeThreshold`/`cInvertGritEffect`/`cMixTerrainTexWithDiffuse`/
   `cDiffuseTerrainMixContrast`, `SPEC_OCCLUSION_*`/`cModelSpecOcclusionTex`, `cFlipBackfaceNormal`, `SCAO_ENABLED`. Not
   invented (the shipped writer emits them into every material of the family) but no image literal and no effect
   declaration references them: either a non-literal table or dead serialized fields. Do not add to the reader on this
   evidence.
3. **`Arctic` (2 files) → which effect.** No `prop_arctic.fx`; the files carry the SimplePBR key set plus `cArctic*`
   keys only `prop_terrain.fx` declares.
4. **`ShaderID` → effect** from the engine's own table (dispatch doc §5 is a data match; 1, 2, 14, 18 unmatched; 4 vs 5
   not split).
5. **Island reachability per key.** File counts are population-wide; which islands place e.g. a `Decal Detail` prop with
   `PROP_TINT_ENABLED` was not measured (the 302-island scan has no per-key histogram).
6. **The 6 `.prp` with no usable `MeshFileName`** (`<Prop><Type>SimplePBR</></>` and five empty `<MeshFileName></>`) are
   rejected as `no MeshFileName`; no island in the 302-island scan reaches one.
7. **Decals:** resolved 2026-11-28 — serializer `FUN_141c9f530` (§6.1a, §C row 7); instance-row producer
   `FUN_141cd0a70` and all four lanes (§6.6); `Extents` half-size and y scale (§6.5, §6.6). Still OPEN: exact
   winding of the 6 indices per cell and the extra 4 per cell; the `OnStreets` → category 1/2 mapping
   (the pass categories and group/technique selection are decoded in §6.4b; which category is `OnStreets=1`
   is OPEN); the writer of decal object `+0x70` (row0.a distance); the origin of the packed ARGB word at
   material parameters `+0x24` (row0.r/g); how many placed objects draw decals per island; `Projected`
   geometry (the Vehicle strip is decoded in §6.7); DECAL `Transformer` reader (2,154 nodes, not in
   `FUN_141c9f530`).
8. **MODEL node count** 20,824 vs 19,603 (§C row 9). Per dispatch doc §3a: a counting-scope difference, not a loss —
   the engine-table loader matched the old reader output on 7,927/7,927 files; which extra nodes the 20,824 count
   includes is not established (OPEN).
9. Engine serializers for MODEL / CLOTH / BILLBOARD — **resolved 2026-11-28 (HAVE)**: MODEL `0x141cb04b0` + base
   `0x141c99d40`, CLOTH `0x141c931b0`, BILLBOARD `0x141c8ea80` (dispatch doc §3; both families live). The
   `.cfg`+`.bfg` merge is bake-side (`OptimizeFileConfig 0x141df5130` / `CLowPolyData::Add 0x141cd9050`), and
   the 209 MATERIAL tags are authoring data (viewer binds by RDEF; `.cfg` serializer reads five fields).

## N. Not carried

| token(s) | reason |
|---|---|
| `$tmp\prp-population\all`, `$tmp\cfg-population\all`, `$tmp\prp-census`, `$game`, `$env:TEMP`, PowerShell commands of READER-PRP §9 | tooling path in `%TEMP%`, not in the repository; tool names summarised in §9 |
| `cCloudTintColor.g`, `cCloudTintColor.b`, `cDiffuseColorLowPoly.g`, `cDiffuseColorLowPoly.b`, `cHorizonColor.g`, `cHorizonColor.b`, `cPlanetTintColor.g`, `cPlanetTintColor.b`, `cSpecularColor.g`, `cSpecularColor.b`, `cTintColor.g`, `cTintColor.b`, `cZenithColor.g`, `cZenithColor.b` | duplicate of §4.2 (written there as `.r/.g/.b`, same counts) |
| `docs/anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md`, `docs/anno1800/engine/ENGINE-PROP-SHADING.md`, `docs/anno1800/island/PROP-MODELS.md`, `docs/anno1800/readers/READER-FILEDB.md`, `docs/audit/PLACEMENT-SCAN-2026-11-08.csv`, `docs/audit/READER-PRP-2026-11-10-census.tsv`, `AGENTS.md`, `READER-AUDIT.md` | same paths cited in the body relative to `docs/` (or by the new doc names) |
| `CUT_OUT_*` | duplicate of `CUT_OUT_WATER`/`CUT_OUT_TERRAIN`, §3.4 |
| `xrefaddr` | tool name in a next-step note; §O 1 says "xref the two fields" |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `.cfg` self-closing tags (`<Name/>`) drop FILE/MODEL nodes | missing (unless fixed after 2026-11-10) | §5.6.4, 2 files / 63 tags | VW |
| `.prp` `cAlignToTerrainNormal` vertex alignment | **NOT AN ENGINE GAP** (data tag; `prop_terrain_object.fxh:200-207`; viewer task) | §5.6.1, 768 files | VW |
| `.prp` `DIFFUSE_ENABLED` | done 2026-11-28 — `PropMaterial.DiffuseEnabled`, no texture bound and 0.5 constant applied | §5.6.2, 22 materials | VW |
| `.prp` `cGlossinessFactor` assignment | done 2026-11-28 — authored value assigned; absent stays null → declared 1.0 | §5.6.3, 225 materials | VW |
| `PROP_TINT_ENABLED` second tint | **NOT AN ENGINE GAP** (shader define `prop_plant.fx:165-171`; viewer task) | §5.3, 486 files | VW |
| `WATER_CUTOUT_ENABLED` material stencil cutout | done 2026-11-28 for the model_pbr path (compiled pre-pass `StencilRef` + Prop.hlsl cut-out PSO); model_water/model_glass/decal pending | §5.3, 5,254 files | VW |
| `<Colors>` palette → instance colour rule | **NOT A GAP (authoring data)** — no consumer; instance colour from `data3.x`/`UnpackPropColor` | §5.8 | DS |
| DECAL serializer / `FUN_141c9f530` | **HAVE** (resolved 2026-11-28) | §6.1a, §O 7 | DS |
| Decal mesh `0x141e6a490` grid rule | have (exe) / viewer use not checked | §6.5 | VW |
| `Terrain` decal pass (`decal_pbr.fx`) | **HAVE — DELIVERED** (2026-11-28, 16/16 parts on `moderate_c_01`) | §4.4, §6.2 | VW |

