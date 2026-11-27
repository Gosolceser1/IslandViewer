# `.cfg` object configs — how a static placement's material and geometry are read

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the 1,198 `AreaManagerData` static placements of the example island
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m`, 142 resolved
`.cfg`/`.prp` configs, 225 `MODEL` nodes. Companion to `docs/anno1800/island/PROP-MODELS.md`, which covers the
`.prp` half of the same material vocabulary.

Everything below was read from shipped bytes. Nothing is quoted from memory.

---

## 1. The chain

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

`.cfg` is the engine's tolerant pseudo-XML: every element closes with `</Config>` (or `</>`), which
the tokeniser in `PropDescriptor.PropNode` handles because it only tests the first byte of a close
tag (`FUN_14008c860`, `docs/anno1800/readers/READER-FILEDB.md` §3). The reader is `IslandEditor.Viewer/ObjectConfig.cs`
plus `IslandEditor.Viewer/PlacementGraphic.cs` for the `PROP` walk.

## 2. Why the tree and not a regex

Reading the first `<cModelDiffTex>` in the text and applying it to every `.rdm` the file mentions is
wrong on three shipped facts:

| fact | shipped evidence |
|---|---|
| a `.cfg` holds **several** `MODEL` nodes with **different** materials | `data/dlc01/graphics/buildings/3rd_party/3rd_party_06/3rd_party_06_main_tower_01.cfg` — 4 `MODEL` nodes, materials `3rd_party_06_rework_diff` / `3rd_party_06_02_rework_diff` / `3rd_party_06_diff` |
| one `MODEL` node is **not a surface at all** | `…/quay_system_02/quay_system_02_element_02_var_02.cfg`, §3 |
| the config also names meshes it does **not** draw in one pose | the same files carry `…/anim/…_walk01.rdm`, `…_idle01.rdm`, `…_cloth.rdm`; those are animation clips and cloth, spawned/skinned by other systems |

Measured over the 142 resolved configs of the example island: 225 `MODEL` nodes, 5 cutout `MODEL`
nodes, 6 materials with no `cModelDiffTex`, 2 materials with `DIFFUSE_ENABLED` ≠ 1, 167 materials
with `NORMAL_ENABLED=1`, 135 with `METALLIC_TEX_ENABLED=1`.

## 3. Cutout volumes — the pure-black slabs

`data/graphics/buildings/3rd_party/quay_system_02/quay_system_02_element_02_var_02.cfg` (extracted
verbatim) has two `MODEL` nodes:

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

The second node is a **cutout volume**: `CUT_OUT_WATER=1` erases water inside the quay footprint.
It is not a surface — its `MATERIAL` carries **no texture key at all** (no `cModelDiffTex`, no
`DIFFUSE_ENABLED`, no normal) and its mesh declares `VertexFormat P4h`, which the `.rdm`'s own
vertex descriptors confirm is *position only*: no `N` normal, no `G`/`B` tangent frame and **no `T`
UV** (`docs/anno1800/island/PROP-MODELS.md` §4.4 gives the semantic table).

### The black, step by step

1. A `P4h` mesh has no UV semantic, so every vertex keeps UV (0, 0) and the surface samples **one
   texel** — the whole quad is one flat colour, which is exactly what the viewport showed: a
   uniform parallelogram with no texture structure.
2. The old binder used the *first* `<cModelDiffTex>` of the file, i.e.
   `quay_system_02/maps/quay_system_02_01_diff.psd` → `quay_system_02_01_diff_0.dds`.
3. That texture's texel (0, 0) is **(0, 0, 0, 255)**, measured with the viewer's own DDS reader
   (`IslandViewer --dds-png <gameFolder> data/graphics/buildings/3rd_party/quay_system_02/maps/quay_system_02_01_diff_0.dds out.png`;
   its overall mean is (0.318, 0.256, 0.174), so the black corner is real data, not a decode
   failure).

`(0.5·0)·shade` is black at every pixel and every light direction, which is why the slabs were
**pure** black rather than "dark". The other four cutout configs on this island are
`quay_system_02_element_1x1_var_04.cfg` (the 1×1 quay elements — the small black squares),
`terrain_cutout_sphere.cfg` (`sphere.rdm`, whose config names no diffuse, so it sampled the white
default) and `small_feedback_ship_01_a.cfg` / `_d.cfg` (their texel (0,0) is (179,159,147) and
(34,48,52)).

**Count on the example island: 34 of 1,198 placements** draw a cutout volume — 26 × 1×1 quay
element, 2 × 2×4 quay element, 4 × cutout sphere, 2 × feedback ship.

**Fix.** A `MODEL` whose chosen `MATERIAL` sets `CUT_OUT_WATER=1` or `CUT_OUT_TERRAIN=1` is not
drawn; the run prints one `RenderOmission` with the counts. A mesh with no `T` semantic is likewise
not drawn (it cannot be textured) and is counted separately.

## 4. The material fields the viewer binds

| shipped key | where | what the viewer does |
|---|---|---|
| `<DIFFUSE_ENABLED>` | `MATERIAL` | `1` (or absent): bind `cModelDiffTex`. `0`: no texture, albedo = the shader's `(0.5,0.5,0.5,1)` constant — the white 1×1 default times `cDiffuseColor * 0.5`, which is the same number because `pow(1, 2.2) == 1` (`include/model_common.fxh:325,361`) |
| `<cModelDiffTex>` | `MATERIAL` | authored `.psd`/`.png` → `<stem>_0.dds`, the full-resolution file of the shipped `_0`/`_1`/`_2` split-mip ladder, sampled at `t0` |
| `<NORMAL_ENABLED>` / `<cModelNormalTex>` | `MATERIAL` | bound at `t3` and decoded as `include/model_common.fxh:392-460`: `xy = 2n-1`, `z = sqrt(1-saturate(dot(xy,xy)))`, frame `(T, B, N)` with T and B negated (`prop_simple_pbr.fx:165-166`). Tangents are the `.rdm` `G4b`/`B4b` semantics |
| `<cDiffuseColor.r/.g/.b>` | `MATERIAL` | multiplied into the albedo (`Albedo = Diffuse.rgb * cDiffuseColor`, `include/model_common.fxh:385`) |
| `<cAlphaRef>` | `MATERIAL` | the cutout threshold; absent → the shader's hardcoded `ALPHA_REF 0.3` (`include/model_materials.fxh:39`) |
| `<CUT_OUT_WATER>` / `<CUT_OUT_TERRAIN>` | `MATERIAL` | a cutout volume, §3 — not drawn |
| `<VertexFormat>` | `MATERIAL` | cross-checked against the `.rdm`'s own descriptors; a format without `T` is not drawn |
| no texture key at all | `MATERIAL` | not drawn: a material that declares neither `cModelDiffTex` nor a normal/metallic key (only `cDiffuseColor`, `cGlossinessFactor`, `cMetallicLowPoly`, `cGlow`) leaves nothing to sample. The shipped case is the `1x1_ground_decal_01_lod0.rdm` "mining blocker" MODEL in `3rd_party_06_platform_trim_complete_01.cfg` (`<ShaderID>18</ShaderID>`), which the engine spawns at `<Scale>21.838013</Scale>` — drawing it with the white default paints a 22-unit white quad over the harbour |
| `<Transformer>/<ConfigType>ORIENTATION_TRANSFORM` (`Position`, `Rotation` quaternion, `Scale`) | `MODEL` | composed into the instance transform, so a model that sits offset/scaled/rotated inside its object draws where the file says |
| `<Position.*>`, `<Rotation.x/y/z/w>`, `<Scale.*>` | `PROP` | composed with the placement's own position and yaw, so a container prop draws where the engine spawns it |

## 5. Not applied, and reported

Each of these is printed as a `RenderOmission` by `PropScene.Load`:

* `<METALLIC_TEX_ENABLED>` / `<cModelMetallicTex>` — the prop pixel shader has no metallic/AO input
  and no specular BRDF (`docs/anno1800/engine/ENGINE-PROP-SHADING.md` §4.5, §6).
* gloss (`normal.a * cGlossinessFactor`, `include/model_common.fxh:532`) and glow
  (`normal.b * cEmissiveColor`, `:392-460`) — both need the specular/emissive terms the viewer does
  not implement.
* `<PARALLAX_MAPPING_ENABLED>`, `<SELF_SHADOWING_ENABLED>`, `<WIND_RIPPLES_ENABLED>`,
  `<ALPHA_BLEND_ENABLED>`.
* `<cAlphaRef>` — only 21 of the 238 `MATERIAL` nodes on this island carry it (0.1 … 0.5) and no
  shipped model effect reads it, so the shader's hardcoded `ALPHA_REF 0.3` is used and each material
  whose authored value differs is counted.
* a material that sets `DIFFUSE_ENABLED=1` but names no `cModelDiffTex` (the resident configs):
  what the engine binds for a declared-but-unnamed texture is not recoverable, so the white 1×1
  default is bound and the case is counted.
* the placement's `Direction` → yaw axis/sign is inferred from the single scalar the document
  carries.
* `anim/*.rdm` and `*_cloth.rdm` meshes a config names: an animation clip is not a posed surface and
  cloth needs the simulation, so neither is drawn; the count is printed.
* a second mesh instance of one `.rdm` (the engine draws both material groups), see
  `docs/anno1800/island/PROP-MODELS.md` §4.5.

## 6. Texture resolution

`IslandPlacementAssets.ReadGraphic` collects, from every config it walks,
`<cModelDiffTex>` / `<cModelNormalTex>` / `<cModelMetallicTex>` / `<cPropDiffuseTex>` /
`<cPropNormalTex>` and resolves each authored `.psd`/`.png` to its `<stem>_0.dds`. That is the same
resolution the prop renderer uses, so a placement's material textures are found from the shipped
documents alone; a path the install does not carry is reported, never substituted.

