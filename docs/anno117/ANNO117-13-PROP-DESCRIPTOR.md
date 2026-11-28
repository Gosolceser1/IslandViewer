# Anno 117 — the `.cfg` prop descriptor, field by field against Anno 1800

Game: 117        Topic: props
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
**Question.** An Anno 117 island's prop grid names `.cfg` files where Anno 1800's names `.prp`.
Is the 117 `.cfg` the same document as the 1800 `.prp`, renamed, or a different schema?

**Answer, in one line.** It is a **different schema**, and it is not a 117 invention: the 117 prop
descriptor is Anno 1800's **`.cfg` object-model config** (`<Config><ConfigType>MAIN</ConfigType>` →
`Models` → `Config[ConfigType=MODEL]` → `Materials` → `Config[ConfigType=MATERIAL]`), with a
`.prp`-style material-key subset folded in. Against 1800's `.prp` it shares **0 of 506 element
paths**; against 1800's `.cfg` it shares **234**. §8 has the full statement, §7 the field-by-field
mapping.

Read-only survey. Nothing under either install was written. Every number below is a measurement
with the file and the element or offset it came from; anything inferred is marked `INFERRED`.
Absence claims state the scan. Scratch scripts and extractions live in
`%TEMP%\opencode\anno117\props\` (§13).

Companion data: **[prop-descriptor-elements.csv](data/prop-descriptor-elements.csv)** — every element
path of all four corpora in one table, 1,230 rows, no sample. Column meanings in §6.

---

## 1. Where the prop names actually live (a correction to the brief)

The brief says the names are in `gamedata.data`. They are not: they are in the island's
**`rd3d.data`**, under the root tag `PropGrid` → `FileNames`, exactly where
[04-ISLANDS.md](ANNO117-04-ISLANDS.md) §3.2 puts them.

| claim | measurement |
|---|---|
| `rd3d.data` documents carrying `PropGrid/FileNames` | **145 / 145** |
| `gamedata.data` documents carrying any `PropGrid` node | **0 / 35** (the 35-island sample of 04 §6.3) |

The scan for the second row: `parse_filedb.Document` over all 35 extracted `gamedata.data`, then a
path test `p == "PropGrid" or p.startswith("PropGrid/")` over every node — 0 hits. The same test
over all 145 extracted `rd3d.data` — 145 hits.

### 1.1 The whole population of prop names

| measurement | value |
|---|---|
| islands | 145 |
| islands that name at least one prop descriptor | **144 / 145** (`egypt_dlc_03_valley_deco_02` names none) |
| `PropGrid/FileNames` entries, all islands | **9,086** |
| distinct paths | **604** |
| extension census over all 9,086 entries | `.cfg` **9,086** (100 %) |
| entries per island | 2 … 161 (`egypt_dlc_03_valley_deco_11` 2, `egypt_island_quadrant_01_x1_y1` 161) |
| islands per path | 1 … 60, median 8 (a descriptor is shared between islands) |
| paths whose sibling `<stem>.bfg` ships | **603 / 604** |
| paths whose sibling `<stem>.ifo` ships | **603 / 604** |
| paths whose sibling `<stem>.rdm` ships | **0 / 604** |
| paths absent from `file_h.db` **and** from the 42 archives | **1** — `data/base/graphics/library/modular_level_kits/generic/temple_landoflions_reuse/temple_kit_big_stone_01.cfg` |

The dangling path was tested twice: absent from the 452,477-record index walk
(`%TEMP%\opencode\anno117\islands\index.tsv`), and `RdaConsole find "<117>" "*temple_landoflions*"`
returns nothing, so the directory itself does not ship. This is a shipped-data defect, not a reader
defect — it belongs in the same class as the three tombstoned 1800 `.prp`
(`docs/anno1800/ANNO1800-12-PROPS-RENDER.md` §4b).

**Sample used below: 603 of the 604 named descriptors** (all that ship), which is the whole
referenced population minus the one dangling path — not a 20-file sample.

The 604 distinct paths span 15 folders under 5 content roots (celtic, roman, egypt, library,
effects) and 3 DLCs:

| folder | distinct descriptors |
|---|---:|
| `data/base/graphics/celtic/environment/props` | 152 |
| `data/dlc03/graphics/egypt/environment/props` | 149 |
| `data/base/graphics/roman/environment/props` | 147 |
| `data/base/graphics/library/environment/props` | 54 |
| `data/dlc01/graphics/roman/environment/props` | 36 |
| `data/cdlc02/graphics/library/props/vegetation` | 22 |
| `data/base/graphics/library/effects/water` | 12 |
| `data/base/graphics/library/props/lamps` | 9 |
| `data/base/graphics/library/modular_level_kits/generic` | 7 |
| `data/base/graphics/library/props/storage` | 6 |
| `data/base/graphics/library/props/fences` | 3 |
| `data/base/graphics/celtic/environment/decals` | 3 |
| `data/base/graphics/library/props/furniture` | 2 |
| `data/base/graphics/library/props/decoration` | 1 |
| `data/base/graphics/library/props/vehicles` | 1 |
| **total** | **604** |

### 1.2 The 1800 side of the same field

`data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` → `rd3d.data`, decoded with
`RdaConsole filedb`, `PropGrid/FileNames`:

```
entries: 71     .prp 70     .brp 1
  data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_01.prp
  …
  data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp
```

71 of 71 under `data/graphics/props/`. 04 §6.4 measured 70 `.prp` + 1 `.brp` over its 35-island
sample; this is the same split on one island and is **not** re-derived here.

---

## 2. What the bytes are

Every descriptor in all four corpora is **plain text**, UTF-8 without BOM, CRLF line endings, in
the engine's tolerant pseudo-XML dialect (`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §3.3-§3.4). Not
one is FileDB or binary.

| corpus | files | root element | close-tag form | BOM | CRLF | bytes |
|---|---:|---|---|---:|---:|---|
| 117 `.cfg` (prop descriptors) | 603 | `Config` | **named**, `</ConfigType>` — 95,946 | 0 | 603 | 2,183 … 79,097 (3,863,186 total) |
| 1800 `.prp` (`data/graphics/props/`) | 626 | `Prop` | **bare**, `</>` — 27,503 | 0 | 626 | 725 … 3,369 (860,036 total) |
| 1800 `.cfg` (`data/graphics/props/`) | 312 | `Config` | **named** — 35,751 | 0 | 312 | 1,223 … 32,336 (1,352,241 total) |
| 1800 `.cfg` (220-file spread, §3.3) | 220 | `Config` | **named** — 101,863 | 0 | 220 | 664 … 112,118 (3,673,666 total) |

No corpus contains a single `</>` where the other has a named close: 117 `.cfg` has 0 `</>`,
1800 `.prp` has 0 named closes. That is the first structural discriminator, and it is exactly why
`IslandSceneLoader.ReadPropResources` — which routes "not `.prp`" to `FileDbDocument.Read` — rejects
a 117 `.cfg` (`fin de fichier invalide`).

### 2.1 First 64 bytes

```
117  data/base/graphics/celtic/environment/props/rocks/celtic_cliff_01/celtic_cliff_01_a.cfg
     3c 43 6f 6e 66 69 67 3e 3c 43 6f 6e 66 69 67 54 79 70 65 3e 4d 41 49 4e 3c 2f 43 6f 6e 66
     69 67 54 79 70 65 3e 0d 0a 3c 52 65 6e 64 65 72 50 72 6f 70 65 72 74 79 46 6c 61 67 73 3e
     34 30 32 37
     = "<Config><ConfigType>MAIN</ConfigType>\r\n<RenderPropertyFlags>4027"

1800 data/graphics/props/terrain_props/rocks/rocks_moderate/rock_moderate_01.prp
     3c 50 72 6f 70 3e 3c 54 79 70 65 3e 54 65 72 72 61 69 6e 3c 2f 3e 0d 0a 3c 56 65 72 74 65
     78 46 6f 72 6d 61 74 3e 50 34 68 5f 4e 34 62 5f 47 34 62 5f 42 34 62 5f 54 32 68 3c 2f 3e
     0d 0a 3c 4d
     = "<Prop><Type>Terrain</>\r\n<VertexFormat>P4h_N4b_G4b_B4b_T2h</>\r\n<M"

1800 data/graphics/props/storage/wooden_box_pile_small_01.cfg
     3c 43 6f 6e 66 69 67 3e 3c 43 6f 6e 66 69 67 54 79 70 65 3e 4d 41 49 4e 3c 2f 43 6f 6e 66
     69 67 54 79 70 65 3e 0d 0a 3c 52 65 6e 64 65 72 50 72 6f 70 65 72 74 79 46 6c 61 67 73 3e
     31 33 31 34
     = "<Config><ConfigType>MAIN</ConfigType>\r\n<RenderPropertyFlags>1314"

1800 data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp
     00 00 00 00 02 00 00 00 00 00 00 00 03 00 00 00 00 00 00 00 04 00 00 00 00 00 00 00 01 00 00
     00 10 00 00 00 01 80 00 00 8f 0f 3b 3e c8 36 05 3e 7e da 0b 3e db 66 9e 3d 00 00 00 00 00 00
     00 00
     = FileDB v3: tag 2 size 0, tag 3 size 0, tag 4 size 0, attribute 0x8001, 16-byte value
```

The 117 `.cfg` and the 1800 `.cfg` are **byte-identical for the first 33 bytes**. The 1800 `.prp`
shares none of them. The `.brp` is a FileDB document (§9).

---

## 3. Anatomy of the three documents

### 3.1 117 `.cfg` — the prop descriptor

Root `<Config>`, one `ConfigType` on every node, 506 distinct element paths, **max nesting depth 7**,
40 distinct `Name [Type]` block markers. Depth histogram over all 603 files:

```
depth 1:   603   depth 4: 11,208   depth 7: 3,149
depth 2: 12,685  depth 5: 11,035
depth 3:   829   depth 6: 56,437
```

The skeleton, verbatim from `celtic_cliff_01_a.cfg` (5,189 B):

```
<Config><ConfigType>MAIN</ConfigType>
<RenderPropertyFlags>402785408</RenderPropertyFlags>
<SimplygonFlags>0</SimplygonFlags>
<Center.x>0</Center.x> … <Center.z>0</Center.z>
<Extent.x>2.4400504</Extent.x> … <Extent.z>1.4572558</Extent.z>
<Radius>4.3341923</Radius>
<Mass>1</Mass> <Density>0.95</Density> <Drag>1</Drag>
<MeshCenter.x>0</MeshCenter.x> … <MeshRadius>4.3341923</MeshRadius>
<Models><Config><ConfigType>MODEL</ConfigType>
  <VisibleFlags>0</VisibleFlags>
  <AdaptTerrainHeight>0</AdaptTerrainHeight>
  <Materials><Config><ConfigType>MATERIAL</ConfigType>
    <Name>&lt;Default Material&gt;</Name>
    <ShaderID>24</ShaderID>
    <VertexFormat>P4h_N4b_G4b_B4b_T2h</VertexFormat>
    <NumBonesPerVertex>0</NumBonesPerVertex>
    <Common [PhysicallyBasedSubstance]></Common [PhysicallyBasedSubstance]>
    <DIFFUSE_ENABLED>1</DIFFUSE_ENABLED>
    <cModelDiffTex>data/…/celtic_cliff_01_diff.psd</cModelDiffTex>
    …
```

`ConfigType` value census over the 603 files (2,796 nodes):

| value | count | where |
|---|---:|---|
| `MATERIAL` | 685 | 675 under `Models`, 10 under `Decals` |
| `MODEL` | 626 | `Models/Config` |
| `MAIN` | 603 | the root, one per file |
| `ORIENTATION_TRANSFORM` | 514 | `Transformer/Config` |
| `FILE` | 182 | `Files/Config` |
| `COLOR_TRANSFORM` | 164 | `Transformer/Config` |
| `PARTICLE` | 11 | `Particles/Config` |
| `DECAL` | 10 | `Decals/Config` |
| `DAYNIGHT_TRANSFORM` | 1 | `Transformer/Config` |

21 of the 603 descriptors carry **no** `Models` node at all: 10 are decal containers (`Config/Decals`),
6 particle containers (`Config/Particles`), 5 compose other configs (`Config/Files`). 582 have
`Models`; 626 `MODEL` nodes in total, because a few files declare more than one model.

#### 3.1.1 The `Name [Type]` block markers — 117 only

40 distinct element names carry a bracketed type suffix, 8,461 occurrences:

```
677 Common [ModelCommon]          677 Sheen [ModelCommon]        677 TerrainAdaption [ModelCommon]
666 Normal [ModelCommon]          665 TerrainTinting [ModelCommon]  469 BackFace [ModelCommon]
445 Experimental [ModelCommon]    437 PlantAO [ModelPlant]       437 RiverPlant [ModelPlant]
437 Wind [ModelPlant]             426 Transparency [ModelCommon]  426 Vegetation [ModelCommon]
240 FarmField [ModelCommon]       228 Common [PhysicallyBasedSubstance]  228 DyeMask [ModelCommon]
228 Glow [ModelCommon]            228 HeightMap [ModelCommon]    228 UVMappingTransform [ModelCommon]
222 TextureScrolling [ModelCommon]  54 WorldSpaceTiling [ModelCommon]  38 Damage [ModelCommon]
34 SplatMap [ModelCommon]         32 HighQualitySelfShadow [PhysicallyBasedSubstance]
32 MaterialBlending [ModelCommon]  32 NightGlow [ModelCommon]     32 RenderBeforeDecals [ModelCommon]
32 WaterCutout [ModelCommon]      32 WindRipples [ModelCommon]    18 GlossFactor [ModelCommon]
12 Common [Flipbook]              12 Common [ModelWater]         12 DetailMap [ModelWater]
12 FlowMap [ModelWater]           12 OceanWaveTexture [ModelWater]  6 AdjustDecalToGrid [ModelDecal]
6 GBufferBlending [ModelDecal]     6 Opacity [ModelCommon]        4 Common [CutOut]
4 Common [TerrainDecal]           4 TerrainAdaption [CutOut]
```

These are **not XML attributes**: the engine tokeniser (`FUN_14008eb40`) runs a tag to the first `>`
and takes the whole token as the name, so `<Common [ModelCommon]>` is an element *named*
`Common [ModelCommon]`. Across the 603 files there are **0** tag tokens containing `=` — the
dialect has no attribute syntax at all. The marker set is the shader's feature-block selector and
correlates with `ShaderID`:

| `ShaderID` | occurrences | block set (abridged) |
|---:|---:|---|
| 24 | 190 | `Common [PhysicallyBasedSubstance]`, `DyeMask`, `Glow`, `HeightMap`, `SplatMap`, `TextureScrolling`, `UVMappingTransform` |
| 23 | 197 | `PlantAO [ModelPlant]`, `RiverPlant [ModelPlant]`, `Vegetation`, `Transparency`, `Wind [ModelPlant]` |
| 22 | 229 | `PlantAO [ModelPlant]`, `RiverPlant [ModelPlant]`, `FarmField`, `Wind [ModelPlant]` |
| 8 | 32 | the full PBR set incl. `HighQualitySelfShadow`, `MaterialBlending`, `NightGlow`, `WaterCutout`, `WindRipples` |
| 7 | 12 | `Common [ModelWater]`, `FlowMap`, `OceanWaveTexture`, `DetailMap [ModelWater]`, `Common [Flipbook]` |
| 21 | 11 | `PlantAO [ModelPlant]`, `RiverPlant [ModelPlant]`, `FarmField`, `Wind [ModelPlant]` |
| 5 | 4 | `Common [CutOut]`, `TerrainAdaption [CutOut]` |

`ShaderID` census: **22 ×229, 23 ×197, 24 ×190, 8 ×32, 7 ×12, 21 ×11, 5 ×4** (675 material nodes).
Values 21-24 do not occur in any of the 532 sampled 1800 `.cfg` (which use 5, 6, 7, 8, 18), so
these are 117 shader ids. **INFERRED**: the block set is selected by `ShaderID`, because every
observed `ShaderID` maps to one consistent block set and no file mixes two; the mechanism is not
proven from the exe here.

#### 3.1.2 Two shipped-data defects unique to 117

* **XML entity escapes.** 53 of 603 files contain `&lt;` / `&gt;` / `&amp;`; 0 of 626 `.prp` and
  0 of 312 1800 `.cfg` do. First instance:
  `celtic_cliff_01_a.cfg` → `<Name>&lt;Default Material&gt;</Name>`.
* **Stray `;` inside element names.** 88 occurrences in 11 files, all the same four keys:
  `<DistanceScaleStartDistance;>10</DistanceScaleStartDistance;>` (and `StartScale;`, `EndDistance;`,
  `EndScale;`), first seen in
  `data/base/graphics/library/effects/water/waterfall_01_bttm.cfg`.
  The engine's tokeniser accepts it (the name is whatever sits before `>`), so a name-keyed reader
  simply never matches the intended key. INFERRED: a serializer bug in the 117 export tool.

### 3.2 1800 `.prp` — the prop descriptor

Root `<Prop>`, 222 element paths, **max nesting depth 4**, every element closed with `</>`:

```
depth 1:   626   depth 2: 5,501   depth 3: 2,610   depth 4: 18,766
```

```
<Prop><Type>Terrain</>
<VertexFormat>P4h_N4b_G4b_B4b_T2h</>
<MeshFileName>data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate_01.rdm</>
<AlwaysVisible>0</> <Indestructible>0</> <ForceHighResShadow>0</>
<Materials><Material>
  <DIFFUSE_ENABLED>1</> <cModelDiffTex>…prop_atlas_4k_diff.psd</>
  <NORMAL_ENABLED>1</> <cModelNormalTex>…prop_atlas_4k_norm.psd</>
  <METALLIC_TEX_ENABLED>0</> <cModelMetallicTex>…</>
  <cDiffuseColor.r>1.000000</> … <cOpacity>1.000000</>
  …
```

`Prop/Type` values over the 626: `SimplePBR` 284, `Plant` 220, `Terrain` 91, `Grass` 26, `Decal` 5.
`Prop/MeshFileName` → `.rdm` in **624 / 624** non-empty values, forward slashes in 624/624.

**One correction to `READER-FILEDB.md` §3.6.** That document records "No shipped `.prp` uses the
singular form (0/262)". Over the 626 `.prp` under `data/graphics/props/`, **5 use the singular
`<Material>` with no `<Materials>` wrapper**:

```
data/graphics/props/decoration/railway_buffer_01.prp
data/graphics/props/fences/white_wall_curved.prp
data/graphics/props/fences/white_wall_half.prp
data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_high_02.prp
data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_high_02_var2.prp
```

`white_wall_half.prp` verbatim: `<Prop><Type>SimplePBR</><VertexFormat>…</><MeshFileName>…</>` then
a single `<Material>` … `</>`. The viewer already accepts both forms
(`PropDescriptor.Read`), so this is a doc correction, not a defect.

### 3.3 1800 `.cfg` — the object-model config

Root `<Config>`, 486 element paths in the prop subtree (`data/graphics/props/`, 312 files), **max
nesting depth 7** — the same depth as 117. Over the wider 220-file spread it reaches depth 9.

```
<Config><ConfigType>MAIN</ConfigType>
<RenderPropertyFlags>1314</RenderPropertyFlags>
<SimplygonFlags>0</SimplygonFlags>
<Center.x>0</Center.x> … <MeshRadius>…</MeshRadius>
<Models><Config><ConfigType>MODEL</ConfigType>
  <FileName>data\graphics\props\…\x.rdm</FileName>
  <Materials><Config><ConfigType>MATERIAL</ConfigType>
    <ShaderID>8</ShaderID>
    <DIFFUSE_ENABLED>1</DIFFUSE_ENABLED>
    <cModelDiffTex>data/graphics/…/x_diff.psd</cModelDiffTex>
    …
```

`ConfigType` census over the 220-file spread: `ORIENTATION_TRANSFORM` 1,368, `MATERIAL` 626,
`ANIMATION` 593, `PARTICLE` 543, `PROP` 534, `SEQUENCE` 523, `VISIBILITY_TRANSFORM` 467, `MODEL` 403,
`MAIN` 220, `FILE` 214, `COLOR_TRANSFORM` 190, `CLOTH` 146, `PROPCONTAINER` 120,
`DISTANCESCALE_TRANSFORM` 110, `DAMAGE_TRANSFORM` 75, `ANIMATION_TRANSFORM` 54,
`BONELINK_TRANSFORM` 48, `COLLISION` 45, `LIGHT` 42, `DAYNIGHT_TRANSFORM` 34, `DECAL` 12,
`OBJECTLINK_TRANSFORM` 7.

Every `ConfigType` 117 uses is in this list; 117's prop descriptors use only the geometry/materials
subset (`MAIN`, `MODEL`, `MATERIAL`, `FILE`, `PARTICLE`, `DECAL`, `ORIENTATION_TRANSFORM`,
`COLOR_TRANSFORM`, `DAYNIGHT_TRANSFORM`).

**The 220-file spread is a sample, not a census.** It is 2 files from every `data/graphics/<a>/<b>/`
group (218 files) plus `airship.cfg`, `clipper.cfg` and `data/graphics/vehicle/clipper/clipper.cfg`.
The 1800 `.cfg` population is 8,011 files; 532 of them were read (312 prop + 220 spread), 6.6 %.

---

## 4. Element census — method

For each corpus, every file is parsed with the engine's own grammar (`<` → first `>`, close iff the
token starts with `/`, text to the next `<`; `<?…?>` and `<!--…-->` skipped) and every node is
recorded as its **full ancestor path**. Leaf values are classified by shape:

| shape | rule |
|---|---|
| `path` | ends in `.dds/.rdm/.fbx/.cfg/.prp/.brp/.ifo/.bfg/.tmc/.xml/.lua/.psd/.png`, or starts `data/`, `data\`, `shared/`, `shared\` |
| `guid` | `8-4-4-4-12` hex, or 32 bare hex digits |
| `bool` | `true` / `false` / `True` / `False` |
| `int` | `^[-+]?\d+$` |
| `float` | decimal or exponent form |
| `enum` | `^[A-Z][A-Z0-9_]{2,}$` |
| `empty` | element present with no text |
| `text` | anything else |

`int` vs `float` is a *lexical* split only: `1` and `1.000000` are the same shipped number. In the
tables below `int:9,float:1` therefore means "ten numeric values, nine written without a point".

---

## 5. Element census — the numbers

| corpus | files | distinct element paths | distinct leaf names | max depth |
|---|---:|---:|---:|---:|
| 117 `.cfg` prop descriptors | 603 | **506** | 350 | 7 |
| 1800 `.prp` (`data/graphics/props/`) | 626 | **222** | 155 | 4 |
| 1800 `.cfg` (`data/graphics/props/`) | 312 | **486** | 263 | 7 |
| 1800 `.cfg` (220-file spread) | 220 | 717 | 274 | 9 |

### 5.1 The decisive comparison: full element paths

| pair | shared element paths |
|---|---:|
| **117 `.cfg` ∩ 1800 `.prp`** | **0** |
| 117 `.cfg` ∩ 1800 `.cfg` (both 1800 corpora) | **234** |
| 1800 `.prp` ∩ 1800 `.cfg` (both corpora) | **0** |

**Not one element path is shared between the 117 prop descriptor and the 1800 `.prp`.** The 234
shared with 1800 `.cfg` include the whole container spine:

```
Config                                   Config/Models/Config
Config/ConfigType                        Config/Models/Config/ConfigType
Config/RenderPropertyFlags               Config/Models/Config/FileName
Config/SimplygonFlags                    Config/Models/Config/Name
Config/Center.x|y|z                      Config/Models/Config/Materials
Config/Extent.x|y|z                      Config/Models/Config/Materials/Config
Config/Radius                            Config/Models/Config/Transformer
Config/Mass                              Config/Models/Config/Transformer/Config
Config/Density  (117 only, see §5.2)     Config/Models/Config/MaterialLODInfos/i
Config/MeshCenter.x|y|z                  Config/Files/Config/…
Config/MeshExtent.x|y|z                  Config/Decals/Config/…
Config/MeshRadius                        Config/Particles/Config/…
```

### 5.2 Element names — 117 vs 1800 `.prp`

| set | count |
|---|---:|
| names in 117 `.cfg` | 350 |
| names in 1800 `.prp` | 155 |
| **shared** | **62** |
| only in 117 `.cfg` (of the four corpora examined) | 175 |
| only in 1800 `.prp` (of the four corpora examined) | 65 |
| in both, but in neither 1800 `.cfg` corpus | 32 |

The 62 shared names are mostly **material leaf keys** — `DIFFUSE_ENABLED`, `NORMAL_ENABLED`,
`cModelDiffTex`, `cModelNormalTex`, `cModelMetallicTex`, `cDiffuseColor.r|g|b`, `cEmissiveColor.r|g|b`,
`cOpacity`, `cGlossinessFactor`, `GLOW_ENABLED`, `METALLIC_TEX_ENABLED`, `DYE_MASK_ENABLED`,
`NIGHT_GLOW_ENABLED`, `WIND_RIPPLES_ENABLED`, `cUseTerrainGrit`, `cUseTerrainTinting`,
`cWindRipple*`, `VertexFormat`, `Materials`, `AlwaysVisible`, `Type`. That is the whole of the
overlap: the same *keys* in a different *tree*.

The 32 names present in both prop descriptors but in **neither** 1800 `.cfg` corpus are the `.prp`
fields 117 kept that 1800's object config dropped:

```
Colors, Count, Color0.r|g|b … Color5.r|g|b          the authored colour block
DOUBLE_SIDED, FARM_FIELD_WIND, PROP_TINT_ENABLED
cAlignToTerrainNormal, cBoostTerrainTinting, cPropTintIntensity, cPropTintTex, cPropTintTiling
cShadowAlphaRef, cSunLitSpot, cTerrainTintIntensity, cWindColorBoost
```

The 65 names only in 1800 `.prp` are the effect-selection and terrain-material machinery 117 does
not use:

```
Prop, MeshFileName, Material, Type            the .prp container and its type enum
EnableReflection, ForceHighResShadow, ForceZPrePass, Indestructible
ENABLE_TERRAIN_MATERIAL, TerrainMaterial, TerrainIntegration, USE_TERRAIN_TINT
cPropDiffuseTex, cPropNormalTex, cPropTerrainDiffuseTex, cPropTerrainNormalTex
cTerrainTexRepetition                          ← the "Repetition" the brief asks about
cPropArcticSpecTex, cPropTerrainArcticSpecTex, ENABLE_ARCTIC_SHADING, Arctic
cGritEffect, cGritEffectSlopeThreshold, cGritSkirtHeight, cInvertGritEffect, cNormalSkirtHeight
cSubSurface*, cTranslucency, cTrunkWindDeflection, cLeafWindDeflection, cShadowNoise* …
```

**`Repetition` and `AlphaSharpness` are not prop-descriptor fields in either game.** The literal
elements `Repetition` / `AlphaSharpness` occur **0 times** in all four corpora (603 + 626 + 312 +
220 files). They are per-material keys of the **terrain material set**
(`data/base/config/engine/material_sets/*.xml`), on both sides — 1800 `terra_01.xml`
(`docs/anno1800/audit/RDA-DATA-00-11.md`:253 lists the `<Material>` entries with
`Repetition`/`AlphaSharpness`; `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`:20-27 the
header grit/cliff/slush values) and 117 `roman_materialset_01.xml`
(`<Repetition>4.000000</><AlphaSharpness>2.500000</>`, [05-CONFIG.md](ANNO117-05-CONFIG.md):559). The only
`Repetition`-named field in a prop descriptor is 1800 `.prp`'s `cTerrainTexRepetition` (91 of 626,
terrain-material props only) — and 117 has **no** equivalent (§7).

### 5.3 Element names — 117 vs 1800 `.cfg`

| set | count |
|---|---:|
| names in 117 `.cfg` | 350 |
| names in 1800 `.cfg` (both corpora, union) | 282 |
| **shared** | **143** |
| 117 ∩ 1800 `.cfg` prop corpus, absent from `.prp` | 98 |
| absent from all three 1800 corpora examined | 175 |

The 98 names 117 shares with the 1800 `.cfg` prop corpus but not with `.prp` are the container
vocabulary:
`Config`, `ConfigType`, `Models`, `Files`, `Particles`, `Transformer`, `Conditions`, `State`,
`Position.x|y|z`, `Rotation.x|y|z|w`, `Scale`, `Name`, `FileName`, `ShaderID`, `Center.*`,
`Extent.*`, `Mass`, `Drag`, `Radius`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius`,
`RenderPropertyFlags`, `SimplygonFlags`, `MaterialLODInfos`, `Indices`, `AdaptTerrainHeight`,
`ADJUST_TO_TERRAIN_HEIGHT`, `ABSOLUTE_TERRAIN_ADAPTION`, `VERTEX_COLORED_TERRAIN_ADAPTION`,
`CUT_OUT_WATER`, `CUT_OUT_TERRAIN`, `HEIGHT_MAP_ENABLED`, `PARALLAX_MAPPING_ENABLED`,
`SELF_SHADOWING_ENABLED`, `cHeightMap`, `cParallaxScale`, `cWater*`, …

The 175 names absent from all three 1800 corpora are a **sample limit, not a finding**: they are
`[Type]`-marked block names (40), 117 material keys (`cSheenColor.*`, `cSplatTiling.*`,
`cModelSplat*`, `cWindowInterior*`, `cTexFlipU|V`, `cTexTiling.x|y`, `cGlobalWind*`,
`cLeafRipples*`, `MULTI_DYE*`, `SHEEN_ENABLED`, `SPLAT_*`, …) and a handful of root fields
(`Density`, `PresetName`, `AABBMin`, `AABBMax`, `VisibleFlags`, `EntitiesFileName`,
`ExcludeFromMerging`, `IsBoneLinkAnchor`, `DeformToTerrainHeight`, `UseAltWaterHeight`,
`SubImageSize`, `EmissiveIntensity`, `BypassExposure`). Only 532 of 8,011 1800 `.cfg` were read;
whether 1800 ships `cTexFlipU` in a building config is **not established here**.

---

## 6. The companion CSV

`prop-descriptor-elements.csv`, 1,230 rows — the union of all four corpora, one row per element
path, sorted by depth then name.

| column | meaning |
|---|---|
| `element_path` | the full ancestor chain, `/`-separated, root first |
| `depth` | number of segments |
| `leaf_name` | the last segment |
| `bracket_suffix` | `yes` when the leaf carries a `[Type]` marker (117 only) |
| `files_<corpus>` | how many files of that corpus contain the path; **0 = absent** |
| `occ_<corpus>` | total occurrences of the path in that corpus |
| `shapes_<corpus>` | leaf-value shape histogram, `shape:count,…`; empty for container nodes |
| `absent_from` | the corpora where `files_*` is 0 |

Corpora: `117_cfg` (603), `1800_prp` (626), `1800_cfg_props` (312), `1800_cfg_sample` (220).

---

## 7. The fields the viewer needs, field by field

Structural path of each field, in each of the three documents. "117 `n/N`" = present in n of the 603
files, N occurrences. The 1800 `.cfg` column is the **312-file `data/graphics/props/` corpus** (the
same-kind population); the 220-file spread has the same paths with different counts.

| concept | 117 `.cfg` | 1800 `.prp` | 1800 `.cfg` (312) |
|---|---|---|---|
| **mesh name** | `Config/Models/Config/FileName` — 582/603, 626 occ, **path** | `Prop/MeshFileName` — 626/626, 626 occ, path | `Config/Models/Config/FileName` — 164/312, 216 occ, path |
| mesh value extension | `.fbx` **481**, `.rdm` **145** | `.rdm` **624** | `.rdm` **216** |
| **effect type** | **absent** at the model level; `Config/Decals/Config/Type` (10/603) is a decal kind | `Prop/Type` — 626/626, `text` enum (`SimplePBR`/`Plant`/`Terrain`/`Grass`/`Decal`) | absent |
| **shader id** | `Config/Models/Config/Materials/Config/ShaderID` — 582/603, 675 occ, int | **absent** (0/626) | same path — 164/312, 241 occ, int |
| **vertex format** | `Config/Models/Config/Materials/Config/VertexFormat` — 582/603, 675 occ | `Prop/VertexFormat` — 626/626 | `…/Materials/Config/VertexFormat` — 164/312, 241 occ |
| **Colors** | `Config/Models/Config/Colors` — 582/603; `Colors/Count` 582/603, `Colors/Color0.r\|g\|b` … `Color6.*` | `Prop/Colors` — 626/626; same `Count` + `Color0..Color5.*` | **absent** (0/532) |
| **material container** | `Config/Models/Config/Materials` → `Config[ConfigType=MATERIAL]` — 582/603, 675 materials | `Prop/Materials` → `Material` — 621/626 (5 use singular `Prop/Material`) | same path — 164/312, 216 materials |
| **normal texture** | `…/Materials/Config/cModelNormalTex` — 570/603, 658 occ, path | `Prop/Materials/Material/cModelNormalTex` — 280/626, 281 occ, path | `…/Materials/Config/cModelNormalTex` — 162/312, 230 occ, path |
| **diffuse texture** | `…/cModelDiffTex` — 582/603, 671 occ | `Prop/Materials/Material/cModelDiffTex` — 280/626, 281 occ | `…/cModelDiffTex` — 162/312, 230 occ |
| **metallic texture** | `…/cModelMetallicTex` — 220/603, 222 occ | `…/cModelMetallicTex` — 280/626, 281 occ | `…/cModelMetallicTex` — 162/312, 225 occ |
| **diffuse enable** | `…/DIFFUSE_ENABLED` — 582/603, 671 occ | `…/DIFFUSE_ENABLED` — 499/626 | `…/DIFFUSE_ENABLED` — 164/312, 232 occ |
| **normal enable** | `…/NORMAL_ENABLED` — 571/603, 660 occ | `…/NORMAL_ENABLED` — 455/626 | `…/NORMAL_ENABLED` — 164/312, 232 occ |
| **metallic enable** | `…/METALLIC_TEX_ENABLED` — 220/603, 222 occ | `…/METALLIC_TEX_ENABLED` — 453/626 | `…/METALLIC_TEX_ENABLED` — 164/312, 227 occ |
| **alpha ref** | **absent** (0/603) | `Prop/Materials/Material/cAlphaRef` — 383/626, float | `…/cAlphaRef` — 72/312, 98 occ |
| **double sided** | `…/DOUBLE_SIDED` — 386/603, 469 occ | `…/DOUBLE_SIDED` — 244/626 | **absent** (0/532) |
| **alpha blend** | **absent** (0/603) | **absent** (0/626) | `…/ALPHA_BLEND_ENABLED` — 60/312, 78 occ |
| **cutout** | `…/CUT_OUT_WATER` 4/603, `…/CUT_OUT_TERRAIN` 4/603 | absent | `…/CUT_OUT_WATER` 8/312, `…/CUT_OUT_TERRAIN` 8/312 |
| **glossiness** | `…/cGlossinessFactor` — 6/603, 12 occ | `…/cGlossinessFactor` — 144/626 | `…/cGlossinessFactor` — 78/312, 104 occ |
| **glow** | `…/GLOW_ENABLED` 220/603, 222 occ; `…/cEmissiveColor.r\|g\|b` 220/603, 222 occ | `…/GLOW_ENABLED` 281/626, 282 occ; `…/cEmissiveColor.*` 281/626 | `…/GLOW_ENABLED` 164/312, 227 occ; `…/cEmissiveColor.*` 164/312, 227 occ |
| **terrain adaption** | `…/ADJUST_TO_TERRAIN_HEIGHT` 582/603, 671 occ; `…/ABSOLUTE_TERRAIN_ADAPTION` 582/603, 675 occ; `…/VERTEX_COLORED_TERRAIN_ADAPTION` 582/603, 675 occ; `…/cUseTerrainTinting` 576/603, 659 occ; `…/cTerrainTintIntensity` 576/603, 659 occ; `…/cBoostTerrainTinting` 576/603, 659 occ | `…/ENABLE_TERRAIN_MATERIAL` 91/626, `…/cPropTerrainDiffuseTex`, `…/cPropTerrainNormalTex`, `…/cTerrainTexRepetition` 91/626, `…/USE_TERRAIN_TINT` | `…/ADJUST_TO_TERRAIN_HEIGHT` 164/312, 233 occ; `…/cUseTerrainTinting` 164/312, 227 occ; `…/cUseTerrainGrit` 70/312, 96 occ |
| **Repetition / AlphaSharpness** | **absent** — material-set XML only | `cTerrainTexRepetition` only (91/626) | **absent** — material-set XML only |
| **per-model transform** | `Config/Models/Config/Transformer` → `Config[ORIENTATION_TRANSFORM]` with `Position.x\|y\|z`, `Rotation.x\|y\|z\|w`, `Scale` — 293/603 | absent (a `.prp` is one mesh) | `Config/Models/Config/Transformer/Config` — 72/312, 112 occ |

Three consequences that matter more than the table:

1. **The 117 descriptor is multi-model.** 626 `MODEL` nodes over 582 files: a single 117 prop can
   draw several meshes, each with its own `FileName`, its own transform and its own material list.
   A 1800 `.prp` is exactly one `MeshFileName` and one flat material list. The viewer's
   `PropDescriptor` model (one mesh, one `Materials` list) cannot represent a 117 descriptor; its
   `ObjectConfig` model (`Models[]`, each with `Materials[]` and a transform) can.
2. **The mesh value is usually an `.fbx`.** 481 of 626 `Config/Models/Config/FileName` values end
   in `.fbx`; only 145 end in `.rdm`. The 117 index ships **3** `.fbx` files in total, and
   **479 of the 481** `.fbx` paths have a same-stem `.rdm` shipped beside them. **INFERRED**: the
   `.fbx` is the artist's source reference and the shipped mesh is `<stem>.rdm`, which is the file
   the engine actually loads. Not proven from the exe — a reader must either apply that
   substitution (and report the 2 exceptions) or resolve through the sibling `.bfg`/`.ifo`.
   The 2 exceptions are the two `waterfall_thin_03.fbx` model entries.
3. **`Repetition`/`AlphaSharpness` are not in the descriptor at all**, in either game. If the viewer
   needs them per prop, the shipped source is the material-set XML, not this document.

---

## 8. Answer

### 8.1 Same schema renamed, or different?

**Different.** The 117 `.cfg` is not a renamed 1800 `.prp`:

| test | result |
|---|---|
| root element | `Config` vs `Prop` — **different** |
| close-tag form | named `</X>` vs bare `</>` — **different, 100 % on both sides** |
| max nesting depth | 7 vs 4 |
| element paths shared | **0 of 506 / 222** |
| leaf names shared | 62 of 350 / 155 — and they are leaf *keys*, not structure |
| mesh element | `Config/Models/Config/FileName` vs `Prop/MeshFileName` |
| mesh cardinality | 626 models over 582 files vs 1 per file |
| effect selector | `ShaderID` int (7 distinct) vs `Prop/Type` text enum (5 distinct) |
| `Colors` | under `Models/Config/Colors` vs `Prop/Colors` |
| `cModelNormalTex` | 6 segments deep, under `MATERIAL` vs 4 segments, under `Material` |

The 117 `.cfg` **is** Anno 1800's `.cfg` object-model config:

| test | result |
|---|---|
| root element | `Config` = `Config` |
| close-tag form | named = named |
| max nesting depth | 7 = 7 |
| element paths shared | **234** |
| container spine | `Config → Models → Config[MODEL] → Materials → Config[MATERIAL]` on both |
| first 33 bytes | byte-identical |
| `ShaderID` | present on both, same path |
| `ConfigType` vocabulary | 117's 9 values are a subset of 1800's 22 |

### 8.2 Superset or subset?

Against **1800 `.cfg`**: neither. It is the same schema with a **different payload**:

* **subset** in container vocabulary — 9 of 22 `ConfigType` values, no `PROP`/`PROPCONTAINER`/
  `CLOTH`/`LIGHT`/`SEQUENCE`/`ANIMATION`/`VISIBILITY_TRANSFORM`/… in the prop descriptors;
* **superset** in material keys — it carries the 32 keys that 1800's `.prp` has and 1800's `.cfg`
  (both corpora) does not (`Colors`, `DOUBLE_SIDED`, `cShadowAlphaRef`, `cPropTint*`,
  `PROP_TINT_ENABLED`, `FARM_FIELD_WIND`, `cSunLitSpot`, `cTerrainTintIntensity`, `cWindColorBoost`,
  `cAlignToTerrainNormal`);
* **different** in syntax — 40 `[Type]` block markers, XML entity escapes, `Name;` typos;
* **different** in shader ids — 21-24, which no sampled 1800 `.cfg` uses.

Against **1800 `.prp`**: neither superset nor subset. It shares 62 leaf keys and 0 paths; it drops
the entire terrain-material and effect-selection vocabulary (`ENABLE_TERRAIN_MATERIAL`,
`cPropTerrain*Tex`, `cTerrainTexRepetition`, `Prop/Type`) and adds the whole `.cfg` container and
`ShaderID`.

### 8.3 What this means for the "117 renamed `.prp`" hypothesis

04-ISLANDS §7 and GAPS #43 left this open. It is now closed: **no**. The 117 export tool moved prop
descriptors from the `.prp` document to the `.cfg` object-config document — the same document 1800
already uses for buildings, units and vehicles. `03-FORMATS.md` §4.2's observation that `.prp` is
absent from 117 while `.cfg` (19,439) and `.bfg` (19,464) are near 1:1 is consistent with this: the
prop descriptor became a `.cfg`, and its mesh bundle a `.bfg` beside it (603 of 604 named
descriptors have a sibling `.bfg` and `.ifo`; 0 have a sibling `.rdm`).

---

## 9. The `.brp` case

**Does 117 ship any `.brp`? No.**

Scan: `python -I tools\FileDbDiff\filedb_path_lookup.py --profile 117 --grep ".brp"` walks all
452,477 live records of `maindata\file_h.db` and prints 0 lines; the same grep for `.prp` prints 0.
Independently, a case-insensitive extension census over the same 452,477 rows of
`%TEMP%\opencode\anno117\islands\index.tsv` gives `.brp` **0**, `.prp` **0**, `.cfg` 19,439,
`.bfg` 19,464, `.rdm` 52,495. For contrast, 1800 ships 3,454 `.brp` and 3,435 `.prp`.

**What a 1800 `.brp` is.** It is *not* a text variant of `.prp` — it is a **FileDB v3 binary
document**:

```
data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp  (3,680 B)
00 00 00 00 02 00 00 00 …    tag 2 size 0 (Prop), tag 3 size 0, tag 4 size 0, attribute 0x8001
footer: 16-byte shape (-2), nodeCount 0, 6 tags, 17 attributes
tags:   Prop, LowPolyData, Materials, ProbeGrid, TextureSets
attrs:  Vertices, Indices, DiffTexFileName, DiffAlphaData, GlossMetalData, BoxMin, BoxMax,
        Dimensions, GridOriginRS, VoxelSizeRS, Occlusion, Color, Type, Flags, GlossFactor,
        MaxUV, TexSetIdx
roots:  Prop
```

So `.brp` is a *baked* prop — the mesh, a probe grid and the material data in one FileDB blob, with
no `<Prop>` text at all. **INFERRED** from the tag/attribute names; the payload of `Vertices`/
`Indices` was not decoded. `RdaConsole filedb` refuses it (`no FileDB interpreter for .brp`) because
the editor's FileDB schema set has no `.brp` entry; a plain FileDB v3 walk (16-byte footer shape,
6 tags, 17 attributes) parses it without complaint.

That is why the viewer's "`.prp` = text, everything else = FileDB" split is *correct for 1800* and
*wrong for 117*: in 1800 the only non-`.prp` prop descriptor is a FileDB document, while in 117 the
only prop descriptor is text. The dispatch has to be by content (or by extension), not by
"not `.prp`".

---

## 10. What the viewer's `.prp` reader would have to learn

`IslandSceneLoader.ReadPropResources` hands a 117 `.cfg` to `FileDbDocument.Read`, which rejects it.
The fix is **not** to teach `PropDescriptor` a second dialect — the document is a different shape
with different cardinality. What the code needs:

| # | need | where it comes from | already in the viewer? |
|---|---|---|---|
| 1 | dispatch on the document, not on "not `.prp`" — `<Config>` text → the `.cfg` path | 117 `PropGrid/FileNames` is 100 % `.cfg`, 100 % text (§1.1, §2) | no — `ReadPropResources` sends non-`.prp` to FileDB |
| 2 | multi-model descriptors (`Models[]`, each with `FileName` + `Materials[]` + transform) | 626 `MODEL` nodes / 582 files (§7) | **yes** — `ObjectConfig.Read` |
| 3 | mesh `FileName` → mesh, incl. the `.fbx` → `.rdm` substitution | 481 `.fbx` / 145 `.rdm`; 479 of 481 have a same-stem `.rdm` (§7) | no — `ObjectConfig` passes the string through; the mesh loader wants `.rdm` |
| 4 | `ShaderID` as the effect selector | 7 values, 21-24 new (§3.1.1) | no — `ObjectConfig` does not read `ShaderID` |
| 5 | the 40 `[Type]` block markers, if the shader choice is to follow the engine | §3.1.1 | no — `PropNode` keeps them as opaque names, nothing consumes them |
| 6 | `Colors`/`Count`/`ColorN.rgb` under a `MODEL` | `Config/Models/Config/Colors` (§7) | no — `ObjectConfig` has no colours; `PropDescriptor` reads them from `Prop/Colors` |
| 7 | the `.cfg` material keys `cGlossinessFactor`, `GLOW_ENABLED`, `cEmissiveColor`, `DOUBLE_SIDED`, `cShadowAlphaRef`, `CUT_OUT_*` | §7 | mostly yes (`ObjectConfig.ReadMaterial`); `DOUBLE_SIDED` and `cShadowAlphaRef` are **not** read |
| 8 | XML entity unescaping | 53/603 files, `<Name>&lt;Default Material&gt;</Name>` (§3.1.2) | no — `PropNode.Parse` does not unescape |
| 9 | terrain tint per prop | 117 has `cUseTerrainTinting`/`cTerrainTintIntensity`/`cBoostTerrainTinting`, **not** `ENABLE_TERRAIN_MATERIAL`/`cTerrainTexRepetition` | partly — `ObjectConfig` has no tint fields |

**The important part is #2 and #3.** `ObjectConfig` already parses the 117 tree
(`Config/Models/Config` with `ConfigType == MODEL`, `Materials` → `ConfigType == MATERIAL`,
`cModelDiffTex`/`cModelNormalTex`/`cModelMetallicTex`/`cDiffuseColor`/`DIFFUSE_ENABLED`/
`NORMAL_ENABLED`/`METALLIC_TEX_ENABLED`/`cGlossinessFactor`/`GLOW_ENABLED`/`cEmissiveColor`/
`CUT_OUT_WATER`/`CUT_OUT_TERRAIN`) — those are all keys 117 ships. What it does not do is
(a) pick the `.rdm` for an `.fbx` `FileName`, (b) select an effect, (c) read `Colors`, (d) unescape
entities. So the work is a **`.cfg`-path completion**, not a new parser.

**Nothing in the renderer can be decided from this document alone**: `Repetition`/`AlphaSharpness`
come from the material set (§5.2), and the mesh from `FileName`/`.bfg`. That is the same split 1800
has, just with `.cfg` in the middle instead of `.prp`.

---

## 11. Corrections to earlier documents

| document | claim | corrected |
|---|---|---|
| this brief | the prop names are in `gamedata.data` | they are in `rd3d.data` `PropGrid/FileNames`: 145/145 `rd3d.data` have it, 0/35 `gamedata.data` do (§1) |
| `READER-FILEDB.md` §3.6 | "No shipped `.prp` uses the singular form (0/262)" | **5 of 626** `.prp` under `data/graphics/props/` use `<Material>` with no `<Materials>` (§3.2) — the viewer already handles it |
| `04-ISLANDS.md` §7, GAPS #43 | "what `.cfg` is as a prop descriptor … not compared field by field" | compared: it is the 1800 `.cfg` schema, 234 shared paths, 0 with `.prp` (§5, §8) |
| `03-FORMATS.md` §4.2 | "whether `.bfg` absorbed the `.prp` role is INFERRED" | still INFERRED for `.bfg`, but the descriptor role is now measured: `.prp` → `.cfg`, and 603/604 descriptors have a sibling `.bfg` and `.ifo`, 0 a sibling `.rdm` (§1.1) |
| the brief's field list | "material/`Repetition`/`AlphaSharpness`" | `Repetition`/`AlphaSharpness` are material-set XML fields, 0 occurrences in all four descriptor corpora (§5.2) |

---

## 12. What is not established

| question | status |
|---|---|
| is the `.fbx` → `<stem>.rdm` substitution what the 117 engine does? | **INFERRED** from 479/481 siblings; needs the 117 `.rdm`/`.bfg` loader decompiled |
| what do the 40 `[Type]` block markers select — is it `ShaderID`, or a separate bitfield? | **INFERRED** (perfect correlation, §3.1.1); no exe evidence in this pass |
| what are `ShaderID` 21-24 in 117? | UNKNOWN — the ids are measured, the shader each names is not |
| does 1800 ship `cTexFlipU`/`cSplatTiling`/`cSheenColor` in a building `.cfg`? | not established: 532 of 8,011 1800 `.cfg` read (6.6 %) |
| why 117 uses `.cfg` for props at all | UNKNOWN — no 117 reader decompiled (see [10-GHIDRA.md](ANNO117-10-GHIDRA.md)) |
| what `.bfg` contains and whether it, not `FileName`, is the runtime mesh | UNKNOWN — 19,464 `.bfg` ship, none decoded here |
| `Config/Models/Config/EntitiesFileName` — 173 occurrences, always empty | UNKNOWN; kept as `empty` in the census |
| the 1 dangling descriptor (`temple_kit_big_stone_01.cfg`) | a shipped-data gap; which island loses which prop is not enumerated |
| 117 `.cfg` outside the prop grid (18,835 files) | not read; the 603 named descriptors are the whole of this document's subject |

---

## 13. Evidence index

Scratch, `%TEMP%\opencode\anno117\props\`:

| artifact | what it holds |
|---|---|
| `list_propfiles.py`, `propfile-paths-117.tsv` | `PropGrid/FileNames` of all 145 `rd3d.data` → 9,086 rows (island, path) |
| `extract117.ps1`, `extract-117.log`, `cfg117\` | the 603 named `.cfg`, extracted with `RdaConsole read` |
| `extract1800.ps1`, `extract_list.ps1`, `extract-1800*.log` | the 1800 corpora |
| `prp1800-paths.lst`, `prp1800\` | all 626 `.prp` under `data/graphics/props/` |
| `cfg1800props-paths.lst`, `cfg1800props\` | all 312 `.cfg` under `data/graphics/props/` |
| `cfg1800-paths.lst`, `cfg1800\` | the 221-file 1800 `.cfg` spread |
| `brp.lst`, `brp1800\` | the one `.brp` named by `moderate_l_01` |
| `referenced-117.lst` | the 603 paths that shipped, as absolute paths |
| `propcensus.py` | the engine-grammar parser + element/shape census |
| `census117-elements.tsv`, `census1800prp-elements.tsv`, `census1800propscfg-elements.tsv`, `census1800cfg-elements.tsv` | the four per-corpus censuses |
| `stats.py`, `compare.py`, `overlap.py`, `sep.py`, `details.py` | the measurements quoted above |
| `write_csv.py` | builds `docs/anno117/prop-descriptor-elements.csv` |
| `brackets-117.txt` | the 40 `[Type]` markers with counts |
| `rd3d1800xml\` | `moderate_l_01` `rd3d.data`/`gamedata.data` decoded by `RdaConsole filedb` |

Commands, exactly as run:

```
python -I tools\FileDbDiff\filedb_path_lookup.py --profile 117 --grep ".cfg"     # 19,439 lines
python -I tools\FileDbDiff\filedb_path_lookup.py --profile 117 --grep ".brp"     # 0 lines
python -I tools\FileDbDiff\filedb_path_lookup.py --profile 1800 --grep ".prp"    # 3,435 lines
RdaConsole.exe read   "<game>" "<path>" "<out>"          # one descriptor
RdaConsole.exe filedb "<game>" "<a7m>" "<outDir>"        # island rd3d.data -> XML
```

`README.md`'s document table does not list this file yet; it was left untouched under the
read-only rule for docs outside the deliverable.
