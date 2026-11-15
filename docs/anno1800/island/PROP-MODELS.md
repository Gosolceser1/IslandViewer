# Prop models — how Anno 1800 loads and draws the props an island places

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the 1,848 `PropGrid/Instances` entries of a shipped island (example island
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data`,
99 distinct `PropGrid/FileNames` entries). This document records the decoded format, the
exact field list, a loader recipe, and everything that is still UNKNOWN.

Everything below was decoded from shipped bytes. Nothing is quoted from memory.

---

## 1. The chain, in one line

```
rd3d.data  PropGrid/FileNames[i]  →  <prop>.prp   (pseudo-XML descriptor)
                                      ├── MeshFileName  →  <mesh>_lod0.rdm   (geometry)
                                      └── Materials/Material → <tex>.psd → <tex>_0.dds (BC7)
                    PropGrid/Instances[j] → Index/Position/Rotation/Scale/Color
```

`.brp` is never decoded by the loader (§5). Some `.brp` carry a `LowPolyData` distance-cluster
mesh, the 26 that ship alone carry only `Prop/ProbeGrid` SH probes, and whether the engine draws
one is inferred.

Two things must be understood before writing code:

1. **`.prp` is not XML.** Every element is closed by a bare `</>`; there are no attributes,
   no self-closing tags, and no XML declaration. `XDocument.Parse` rejects it
   (`Name cannot begin with the '>' character`). A 20-line tolerant tokeniser is enough (§3.1).
2. **`.rdm` is a pointer-linked block file, not a chunked mesh.** Records hold 32-bit
   absolute file offsets to other *payloads*; a target's `count`/`stride` live 8 bytes
   before the offset it points at (§4).

---

## 2. What one prop needs

Measured over the 99 props of the example island:

| item | count | evidence |
|---|---:|---|
| prop descriptor | 1 file per prop — 98 declared `.prp`, 1 declared `.brp` (that one also has a same-stem `.prp`) | all 99 resolved; 0 missing |
| mesh | 1 `.rdm` | 98/98 `.prp` carry exactly one `MeshFileName`; each `.rdm` has exactly 1 mesh instance |
| material | 1 `<Material>` | 98/98 have `prp <Material> entries=1`; each `.rdm` has exactly 1 `MeshInfo.material = 0` |
| textures | 1 diffuse (+1 normal when `NORMAL_MAP_ENABLED=1`, +1 metallic for `SimplePBR`) | 79 unique texture references across the 99 props |
| resolved mip file per texture | 1 (`_0.dds`) | 79/79 references resolve to a `_0.dds`; the loader tries no other level and not every source ships `_1` … `_4`; see §6 |

No prop in this island has LOD siblings in its descriptor: `MeshFileName` always names
`…_lod0.rdm`, and `--find` on a mesh stem returns only that one `.rdm` for props of this
island (e.g. `tree_moderate_var05_02` → 1 file). Other props in the archive do ship
`_lod0/_lod1/_lod2.rdm` (`tree_moderate_var05_01` → 3 files), but nothing in `.prp` selects
between them, so **the descriptor names one mesh only**. Where the engine picks the LOD
siblings is UNKNOWN (§9).

Geometry budget, full detail, no LOD:

| measure | value |
|---|---:|
| 98 unique meshes | 92,150 vertices, 88,137 triangles |
| per mesh | 37 … 3,585 vertices, 34 … 3,854 triangles |
| 1,842 instances of those meshes (instance-weighted) | 1,487,474 vertices, 1,164,692 triangles |
| 6 instances of the one prop declared `.brp` | draw the same-stem `.prp` mesh (`…/tree_moderate_var01_02_lod0.rdm`), not the 12-vertex `.brp` impostor; these 6 are outside the 1,842 above and the impostor is not in the budget |

1.49 M vertices as 1,848 draw calls is fine for a viewer; instancing per prop index
(99 buckets) is the obvious optimisation, and the engine does the same kind of merge in
`rd3d::OptimizeProps` @ `0x141df4470` (it groups props whose `+0x38` mesh pointer and
`+0x78` int match, then merges them).

---

## 3. `.prp` — the prop descriptor

### 3.1 Grammar

```
<Prop><Type>Plant</><VertexFormat>P4h_N4b_G4b_B4b_T2h_C4b_C4b</><MeshFileName>data/…/x_lod0.rdm</>…
```

* A tag is `<Name>`, its value is the text up to the next `<`, and **every** element —
  leaf or container — is closed by `</>`. Nesting is therefore recoverable from a stack:
  `</>` closes the innermost open element.
* `<Materials><Material>…</></>` = a list; `<Colors><Count>N</><Color0.r>…` = a list.
* Empty leaf = `<BackFace></>`.
* Encoding is UTF-8, CRLF line endings between elements.

### 3.2 Elements seen across the 99 props

Grouped exactly as the shipped files group them. Counts are how many of the 98 `.prp`
files carry the element (absent = default).

**Root**

| element | count | value / meaning |
|---|---:|---|
| `Prop/Type` | 98 | `Plant` (42), `SimplePBR` (31), `Terrain` (25). Engine stores it as an index at struct `+0x18` |
| `VertexFormat` | 98 | redundant with the RDM's own identifier list; they agreed 98/98 |
| `MeshFileName` | 98 | the `.rdm` |
| `AlwaysVisible` | 98 | 0/1 |
| `Indestructible` | 98 | 0/1 |
| `ForceHighResShadow` | 98 | 0/1 |
| `ForceZPrePass` | 35 | 0/1 |
| `EnableReflection` | 11 | 0/1 |
| `Materials/Material` | 98 | see below |
| `Colors/Count` + `Color<i>.r/.g/.b` | 98 | per-prop tint palette. Count = 0 for all 31 `SimplePBR` and all 25 `Terrain`; the 42 `Plant` props split 14×0, 7×1, 14×2, 5×3, 2×5 |

**`Material` — common group**

| element | count |
|---|---:|
| `Common` (group marker, value `Common`) | 73 |
| `DIFFUSE_ENABLED` | 73 |
| `cModelDiffTex` (atlas props) | 31 |
| `cPropDiffuseTex` (dedicated maps) | 67 |
| `NORMAL_ENABLED` / `NORMAL_MAP_ENABLED` | 31 / 42 |
| `cModelNormalTex` / `cPropNormalTex` | 31 / 52 |
| `METALLIC_TEX_ENABLED` / `cModelMetallicTex` | 31 / 31 |
| `cMetallic`, `cAmbientOcclusion`, `cOpacity`, `cGlossinessFactor`, `cTexScrollSpeed` | 24 each |
| `cGlossiness` | 18 |
| `cDiffuseColor.r/.g/.b` | 98 |
| `cAlphaRef` | 66 |
| `DOUBLE_SIDED` | 42 (11 are `1`) |
| `SEPARATE_AO_TEXTURE` / `cSeparateAOTex` | 24 / 23 |
| `SPEC_OCCLUSION_TEX_ENABLED` / `cModelSpecOcclusionTex` / `SPEC_OCCLUSION_USE_2ND_UV` | 24 / 6 / 24 |
| `DYE_MASK_ENABLED`, `NIGHT_GLOW_ENABLED`, `EXCLUDE_FROM_SSR_ENABLED`, `LATE_PRE_DEPTH`, `cModelShadowBias` | 24 each |
| `Environment` / `cDynamicEnvironment` / `cUseLocalEnvironmentBox` / `cEnvironmentBoundingBox.x/y/z/w` | 24 each |
| `Glow` / `GLOW_ENABLED` / `cEmissiveColor.r/.g/.b` / `FORCE_ALPHA_BLEND` | 31 (25 have glow on) |
| `LINEAR_SHADOW_INTERPOLATION_ENABLED` | 49 |

**`Material` — `Plant`-only group** (`Plant` = 42 props)

| element | count |
|---|---:|
| `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `BackFace`, `Transparency`, `Wind`, `FARM_FIELD_WIND`, `cWindColorBoost`, `TiledTint`, `PROP_TINT_ENABLED`, `cPropTintTiling`, `cPropTintIntensity`, `TerrainAdaption`, `cAlignToTerrainNormal`, `cUseTerrainTinting`, `cBoostTerrainTinting`, `cTerrainTintIntensity` | 42 each |
| `cAlphaRef`, `cShadowAlphaRef` | 42 each |
| `ShadowNoise`, `ENABLE_SHADOW_NOISE`, `cShadowNoise`, `cShadowNoiseNear`, `cShadowNoiseNearDistance`, `cShadowNoiseSize`, `cShadowDensity` | 18 each |
| `ShinySpots`, `cSunLitSpot`, `cSunLitSpotSize`, `cSunReflectSpot`, `cSunReflectSpotSize` | 18 each |
| `cFlipBackfaceNormal`, `cBackFaceTranslucency`, `cTranslucency`, `cNormalEqualize`, `cEdgeAlphaIntensity`, `DISABLE_ALPHA_TO_COVERAGE`, `DISABLE_PLANT_SSAO`, `cTrunkWindDeflection`, `cLeafWindDeflection` | 18 each |
| `cPropTintTex` | 2 |

**`Material` — `Terrain`-only group** (`Terrain` = 25 props)

| element | count |
|---|---:|
| `TerrainIntegration`, `cUseTerrainGrit`, `cGritSkirtHeight`, `cAdaptToTerrainNormal`, `cNormalSkirtHeight`, `cGritEffect`, `cGritEffectSlopeThreshold`, `cInvertGritEffect` | 25 each |
| `TerrainMaterial`, `ENABLE_TERRAIN_MATERIAL`, `cPropTerrainDiffuseTex`, `cPropTerrainNormalTex`, `cTerrainTexRepetition`, `cMixTerrainTexWithDiffuse`, `cDiffuseTerrainMixContrast` | 25 each |

For a first pass the viewer needs only: `DIFFUSE_ENABLED`, `cModelDiffTex`/`cPropDiffuseTex`,
`NORMAL_ENABLED`/`NORMAL_MAP_ENABLED`, `cModelNormalTex`/`cPropNormalTex`,
`cModelMetallicTex`, `cDiffuseColor.*`, `cAlphaRef`, `DOUBLE_SIDED`, `GLOW_ENABLED`,
`cEmissiveColor.*`. Everything else is shading detail and must be reported as a
`RenderOmission` if dropped (AGENTS.md).

### 3.3 The engine's own reading of the same fields

`FUN_141f05280` @ `0x141f05280` (corpus `renderer.c` line 502696) names the `.prp` elements
as string literals and fixes the in-memory struct. *(INFERRED: that it is a bidirectional
(de)serializer whose `param_2 + 0x91` selects the direction is not established — the predicate
branch with opposite effects on the two arms was not shown. What the dump below shows is each
element name and the descriptor field it is loaded into.)*

```
FUN_140077b40(param_2, "VertexFormat", param_1 + 0x238);     // std::string
FUN_140077c70(param_2, "MeshFileName", param_1 + 0x48);      // std::string
FUN_140077d90(param_2, "AlwaysVisible",  …);                 // bit 0 of *(param_1+0x21)
FUN_140077d90(param_2, "Indestructible", …);                 // bit 1 of *(param_1+0x21)
FUN_14008c250(param_2, "Colors", 0);
  FUN_1400903e0(param_2, "Count", &param_1+0x260);
  … "Color%d.r" → *(param_1 + 0x258) + i*0x10 + 0
  … "Color%d.g" → + 4      "Color%d.b" → + 8      // 16-byte stride, float3 + pad
FUN_141ec99b0(material, param_2)  // per entry of vector at param_1+0x68 .. +0x70
Type: *(int *)(param_1 + 0x18), name table PTR_DAT_1451f17f0, 9 entries
```

So `Colors` is a vector of 16-byte entries (`float3` + 4 bytes padding), and the `Type` enum
has 9 members (only `Plant`, `SimplePBR`, `Terrain` occur in this island).

The material side is read by name too — `FUN_141ca9ff0` @ `0x141ca9ff0` (corpus
`renderer.c` line 101851) does `FUN_141ecca20(materialXmlNode, "DIFFUSE_ENABLED")`,
`"cOpacity"`, `"HEIGHT_MAP_ENABLED"`, `"USE_DISPLACEMENT_MAPPING"`,
`"ALPHA_BLEND_ENABLED"`, … and stores each result at a fixed struct offset. The `.prp`
element names **are** the engine's keys; they are not a modding convention.

---

## 4. `.rdm` — the mesh

### 4.1 Framing

```
0x00  char[4]  "RDM" + 0x01 (little-endian) | 0x00 (big-endian)
0x04  u32      0x14
0x08  u32      0
0x0C  u32      4
0x10  u32      root payload offset (0x1C)
0x14  u32      root count      (1 in every mesh seen)
0x18  u32      root stride     (48 or 52)
0x1C  …        root record
```

Every block is `u32 count; u32 stride; payload[count*stride]`. A 32-bit field is a
**file offset to a payload**; the block header of that payload sits at `offset - 8`.
`0` means null. Blocks are packed with no padding, so a walk that only reads
`count`/`stride` from 0x14 consumes the file exactly — verified on three shipped meshes:

```
tree_city_cypress_01_lod0.rdm  17 blocks → ends at 0x2167 = 8,551 B   EXACT
tree_moderate_var05_02_lod0.rdm 16 blocks → ends at 0x6787 = 26,503 B EXACT
barrel_01_lod0.rdm             17 blocks → ends at 0x0CBB = 3,259 B    EXACT
```

So `fileSize = 0x14 + Σ(8 + count*stride)`, and a reader can enumerate every block
without knowing a single record layout.

Verified end to end on `tree_city_cypress_01_lod0.rdm` (8,551 B):

```
root@0x1C: exportInfo=0x54  meta=0x147  blobToMat=0x209C  skin=0  metaAnim=0
header at 0x13F: count=1 stride=92 → meta payload 0x147          ✔ = root+4
meta+0x00 = 0x1AB (ModelName)  → 0x1CF string block count=25 stride=1 → "tree_city_cypress_01_lod0"
meta+0x0C = 0x2C8 (vertex)     block header 0x2C0: count=204 stride=32
                                 0x2C8 + 204*32 = 0x1C48        ✔ = next block header
meta+0x10 = 0x1C50 (indices)   block header 0x1C48: count=546 stride=2
                                 0x1C50 + 546*2 = 0x2094         ✔ = next block header
                                (blobToMat payload 0x209C, header 0x2094)
meta+0x14 = 0x2A4 (meshInfo)   block header 0x29C: count=1 stride=28
```

Every offset and every block boundary closes exactly, which is what makes the layout
usable without a decompiled reader.

### 4.2 Root record (`RdmHeader1`, stride 48 or 52)

| off | type | field |
|---:|---|---|
| 0x00 | u32 | exportInfo payload (export name strings from the 3ds Max file) |
| 0x04 | u32 | **meta payload** |
| 0x08 | u32 | blobToMat payload |
| 0x0C | u32 | skin payload (0 = no skeleton) |
| 0x10 | u32 | metaAnim payload (0 = not an animation) |

### 4.3 `meta` (stride 68 or 92)

| off | type | field |
|---:|---|---|
| 0x00 | u32 | modelName payload → string block (`count` chars, stride 1, no terminator) |
| 0x04 | u32 | formatIdentifiers payload |
| 0x08 | u32 | indexFormat payload |
| 0x0C | u32 | **vertex payload** |
| 0x10 | u32 | **triangleList payload** |
| 0x14 | u32 | **meshInfo payload** |
| 0x18 | i32 | skeletonIndex, `-1` = none (all 98 props meshes: `-1`) |
| 0x1C | f32[3] | boundsMin |
| 0x28 | f32[3] | boundsMax |
| 0x34 | u32[10] | unknown words (68-byte variant carries only 4) |

`meta.boundsMin/Max` are authoritative: for all 98 prop meshes of the example island the
decoded vertex positions reproduce these bounds to 4 decimal places.

Example (`tree_city_cypress_01_lod0`): min `(-0.207764, -0.051514, -0.204834)`,
max `(0.207764, 1.027344, 0.204834)` → a 0.42-wide, 1.08-tall tree in world units, with its
origin at the base. Across the 98 meshes `boundsMin.y` is within ±0.05 of 0 for 59 of them,
so **the mesh origin is the placement point**.

### 4.4 Vertex format

`formatIdentifiers` → `u32` pointing at a `VertId` record (stride 24: `+0` container
offset, `+4` u8 shaderId, 19 bytes pad). The container is `count` × 16-byte descriptors:

| off | type | field |
|---:|---|---|
| 0x00 | u32 | semantic: 0 P, 1 N, 2 G(tangent), 3 B(bitangent), 4 T, 5 C, 6 W, 7 I |
| 0x04 | u32 | storage: 3 = u16, 5 = u32, 6 = f16, 7 = f32 |
| 0x08 | u32 | interpretation (0 float, 2 weights/colour, 4 colour, 6 packed normal) |
| 0x0C | u32 | component count |

Component bytes = `byteSize(storage) * count`. The vertex block's `stride` must equal the
sum. Two formats occur in this island, and both strides were confirmed by the block
header:

| format name | stride | props | layout |
|---|---:|---:|---|
| `P4h_N4b_G4b_B4b_T2h` | **24** | 56 | P f16×4 (8) + N u32-packed (4) + G (4) + B (4) + T f16×2 (4) |
| `P4h_N4b_G4b_B4b_T2h_C4b_C4b` | **32** | 42 | the above + C4b interp=2 (4) + C4b interp=6 (4) |

Byte-exact check, first vertex of `tree_moderate_var05_02_lod0.rdm` (32 B at 0x2BC):

```
00..07  CE 9D 56 A1 F3 A8 00 00   P4h  (x,y,z,w as f16; w unused)
08..0B  80 FF 80 00               N4b  packed normal
0C..0F  80 80 FF 00               G4b  packed tangent
10..13  FF 80 80 00               B4b  packed bitangent
14..17  D4 3B 05 3A               T2h  uv as f16×2
18..1B  00 00 00 00               C4b  interpretation 2
1C..1F  6E 79 83 98               C4b  interpretation 6
```

Packed 4-byte vectors decode as `2.0 * byte / 255.0 - 1.0` (so `0x80 → 0.004`,
`0xFF → 1.0`, `0x00 → -1.0`); the fourth byte is padding. With that rule the example
vertex's N is `(0.004, 1.0, 0.004, -1.0)` — unit length, +Y.

Independent cross-check: `rdm4-bin.exe` (the open-source Anno `.rdm` ⇄ glTF converter,
`lukts30/rdm4`, shipped with the Anno modding-tools extension) reports for the same file
`Read 692 vertices of type P4h_N4b_G4b_B4b_T2h_C4b_C4b (32 bytes)`, `mesh_count: 1`,
`meshes: [MeshInstance { start_index_location: 0, index_count: 1764, material: 0 }]` —
identical to the byte decode above.

### 4.5 Indices, mesh instances, materials

* `indexFormat` payload: `u32 elementType` (3 = u16, 5 = u32) + 16 bytes padding → stride 20.
* `triangleList`: `count` = index count, `stride` = 2 or 4. `count/3` triangles.
  All 98 prop meshes use u16.
* `meshInfo`: stride 28 — `u32 startIndexLocation, u32 indexCount, u32 material, 16 pad`.
  Every prop mesh has **exactly one** instance with `startIndexLocation = 0`,
  `indexCount` = the whole buffer, `material = 0`.
* `blobToMat`: stride 28 — `u32 mat payload, 24 pad`. `mat` block: stride 48 —
  `u32 nameString, u32 pngString, 40 pad`.

The material records are **exporter leftovers**, not the shipping material:
`tree_city_cypress_01_lod0` gives `name="23 - Default"` and
`png="…/tree_city_cypress_diff.psd"` (a 3ds Max path). `tree_moderate_var05_02_lod0`
gives `name="_soap_factorymaterial57"` and no png. **Do not drive shading from `.rdm`
materials** — use `<Materials>` from the `.prp`. The useful part of `blobToMat` is only
that its count equals `max(MeshInfo.material) + 1`, i.e. the material slot count.

### 4.6 What is uniform across the 98 prop meshes

Every one of the 98 meshes of the example island reports the same values, so a prop-only
loader can take these as constants and still stay descriptor-driven:

```
rootStride     48      (never 52)
metaStride     92      (never 68)
skeletonIndex  -1      (no skin, no joints)
elementType    3       (u16 indices)
meshInfo count 1       (startIndexLocation 0, indexCount = whole buffer, material 0)
blobToMat      count 1
```

Anything outside that set (skinned meshes, 68-byte meta, u32 indices) belongs to
characters/buildings, not to `PropGrid` props, and should raise a `RenderOmission` rather
than be silently mis-parsed.

---

## 5. `.brp` — the binary prop (probe grid + distance cluster)

`.brp` is a **FileDB v2 document**, the same container as `.a7m` / `.data` / `rd3d.data`.
The project already parses it: `dotnet run --project src\IslandEditor.Sequence -- --doc-tree <file.brp>`.

```
Prop
Prop/ProbeGrid                    [Dimensions(12), GridOriginRS(12), VoxelSizeRS(4)]
Prop/ProbeGrid/Data/None × N      [Occlusion(16)]          // one record per probe voxel
Prop/LowPolyData                  [Vertices, Indices, BoxMin(12), BoxMax(12), Flags(4)]
Prop/LowPolyData/TextureSets/None [DiffTexFileName(192), MaxUV(8), DiffAlphaData(1360), GlossMetalData(680)]
Prop/LowPolyData/Materials/None   [Type(1), GlossFactor(4), Color(16), TexSetIdx(4)]
```

Decoded example `tree_moderate_06_var1.brp` (3,680 B):

```
ProbeGrid: 12 voxels, Occlusion = 16 bytes each
LowPolyData: Vertices 240 B, Indices 36 B, BoxMin (-0.7749,-0.0002,-0.7749),
             BoxMax (0.7749, 2.3418, 0.7749), Flags = 02 00 00 00
TextureSets/None: DiffTexFileName = UTF-16LE "…/tree_moderate_var01_01_diff.psd"
                  MaxUV = (0.5, 0.5), DiffAlphaData 1360 B, GlossMetalData 680 B
Materials/None:  Type = 1, GlossFactor = 0.0, Color = (1.6, 1.594, 1.506, 1.0), TexSetIdx = 0
```

`LowPolyData` vertex stride is **20 bytes** and is proven by the index range
(max index 11 over 240 bytes → 12 vertices): `f32 position x,y,z` (12 B) + 4 bytes that
vary per vertex + 4 bytes that are `00 00 00 00` in every vertex observed. There is no
UV. Decoded positions of that 12-vertex mesh form three crossing quads — an impostor
cross, not a tree:

```
v0..v3  y = 1.697 constant, x/z = ±0.72  → quad in XZ
v4..v7  x ≈ 0, y = 2.3418 / 0, z = ±0.7749 → quad in YZ
v8..v11 z ≈ 0, y = 2.3418 / 0, x = ±0.7749 → quad in XY
```

Whereas `tree_moderate_05_var1.brp` (20,368 B) holds 692 vertices × 20 B and 1,764 u16
indices — the same vertex/triangle count as its own `_lod0.rdm`. So `LowPolyData` is a
**distance-cluster derivative whose fidelity varies per prop**, and for at least one prop
it is not usable as a display mesh at all.

Binary confirmation of what it is for: the string
`D:\Projects\Anno7\Source\Components\RenderEngine\Common\DistanceCluster\LowPolyData.cpp`
appears in `rd3d::CLowPolyData::Add` @ `0x141cd9050` (corpus `renderer.c` line 132783),
and `CSessionProbeGrid` is constructed in `FUN_141dbd4b0` @ `0x141dbd4b0`
(corpus `renderer.c` line 286358). `.brp` is written by the same FileDB writer used for
`rd3d`: `FUN_141e919c0` @ `0x141e919c0` appends the literal `L".brp"`, and its caller
`FUN_141f04df0` @ `0x141f04df0` brackets the write with `FileDb_WriteTag` /
`FileDb_WriteEnd`.

**Recommendation:** do not render `.brp` for this island. Of the 99 prop files exactly one
is declared as `.brp` (`tree_moderate_06_var1.brp`) and a same-stem
`tree_moderate_06_var1.prp` (1,355 B) exists in the archive, naming
`…/rdm/tree_moderate_var01_02_lod0.rdm`. Preferring the `.prp` gives the real tree instead
of a 6-triangle impostor. *(Inferred: the island document was saved by the editor with one
entry in its binary form; nothing observed says the engine prefers either.)*

`PropModels.ResolveDescriptor` applies that preference: it uses the same-stem `.prp` when the PropGrid
names a `.brp` and the installed source has the descriptor. The example island therefore resolves 99/99
display descriptors instead of falling back to the distance-only `.brp`; this is a viewer choice, not a
claim about which representation the running engine selects.

---

## 6. Textures

### 6.1 How they are referenced

`.prp` material fields hold **authoring `.psd`/`.png` paths**, never ids:

| field | role |
|---|---|
| `cModelDiffTex` / `cPropDiffuseTex` | diffuse (albedo) |
| `cModelNormalTex` / `cPropNormalTex` | normal |
| `cModelMetallicTex` | metallic/gloss |
| `cSeparateAOTex` | separate AO mask |
| `cModelSpecOcclusionTex` | specular occlusion |
| `cPropTintTex` | tint mask |
| `cPropTerrainDiffuseTex` / `cPropTerrainNormalTex` | terrain blend source (rock/terrain props) |

Resolution rule for prop material paths (`PropModels.ResolveTexture`): **strip the extension,
append `_0.dds`**. Unlike the terrain-material chain (`IslandTextureMipChain`, B5), which
enumerates the shipped `_0.dds`, `_1.dds`, … until the first missing level, the prop loader
never looks past level 0.

```
data/graphics/props/shared_textures/prop_atlas_4k_diff.psd
  → data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds   (the only level tried)
```

Exhaustive check over this island: **79 unique texture references, 79/79 resolve** to a
`_0.dds`. Zero misses. `PropModels.ResolveTexture` tries `_0.dds` only; it never looks for
`_1` … `_4`, and not every source ships them — the only `.png` sources
(`data/graphics/effects/default_model_diffuse.png`, `…_normal.png`, `…_mask.png`) follow
the same rule and ship only `_0.dds`.

### 6.2 Format

Measured header of `tree_moderate_var05_01_diff_0.dds` (1,398,276 B):

```
magic "DDS ", headerSize 124, flags 0x000A1007, 1024×1024, dwMipMapCount 11,
pixelFormat.flags 0x4 (FOURCC), fourCC "DX10", DDS_HEADER_DXT10.dxgiFormat = 0x62
```

`0x62` = 98 = `DXGI_FORMAT_BC7_UNORM`. Payload = 128-byte header + 1,398,128 bytes of BC7
surface data — that is exactly the full 11-level chain for 1024² BC7
(1,048,576 + 262,144 + 65,536 + 16,384 + 4,096 + 1,024 + 256 + 64 + 16 + 16 + 16), plus 20
trailing bytes. `_1.dds` (349,700 B) is the same chain starting at mip 1
(1,398,128 − 1,048,576 + 128 + 20 = 349,700). **A viewer needs only `_0.dds`.**

Read them with the shipped reader — `src/IslandEditor.Dds`, documented in
`docs/anno1800/readers/DDS-READER.md` (160,374 shipped `.dds` decoded; BC7 is the dominant format).

---

## 7. How an instance places the model

`PropGrid/Instances/None` is an array of records. All 1,848 records of the example island
carry `Index, Position, Rotation, Scale, Color`; 268 also carry `AdaptTerrainHeight`.

| element | arity | content | example |
|---|---|---:|---|
| `Index` | i32 | index into `PropGrid/FileNames` | `95` |
| `Position` | f32 × 3 | world position, **Y up**, world units | `54.10934 -3.9571218 7.3895063` |
| `Rotation` | f32 × 4 | quaternion **x, y, z, w** (w last) | `0 -0.47596958 -0 0.87946177` |
| `Scale` | f32 × 3 | per-axis | `1.1189967 1.1189967 1.1189967` |
| `Color` | f32 × 4 | per-instance RGBA multiplier | `1 1 1 1` for all 1,848 |
| `AdaptTerrainHeight` | bool | literal `True` on 268 records | only on the 7 bush props |

World space is the terrain's world space: `Terrain/GridWidth = 4096`, `UnitScale =
0.03125` → the island spans 128 world units, and the instance X span is 23.25 … 105.17,
Z 4.59 … 113.32, Y −7.93 … 20.53 — inside that box and matching `Terrain/Levels` (−8 … 20).
No extra origin offset is applied.

`Rotation` in the example is a pure Y rotation (`x = z = 0`, `y² + w² = 1.0001`). The
quaternion is (x, y, z, w) in `System.Numerics.Quaternion` order, so
`IslandSceneLoader.ReadPropGrid` already builds it correctly.

Transform to apply to mesh vertices (right-handed, Y up, column-vector convention):

```
world = T(Position) · R(Rotation) · S(Scale) · v
```

`Color` multiplies the material's `cDiffuseColor.*`. All 1,848 values here are `1 1 1 1`,
so it is a no-op on this island but must not be dropped silently.

`AdaptTerrainHeight = True` records still carry a real `Position.y` (−7.9 … 19.8, same
range as the others), so it is **not** "ignore Position.y". It occurs only on the seven
bush props, which is consistent with "re-sample the terrain surface while the terrain
changes" — for a static viewer, use `Position.y` as shipped. *(Inferred; §9.)*

Zero shipped islands contain a non-finite prop scale in this install (0 of 2,181,668
instances across 301 islands, `docs/anno1800/audit/SCALE-CROSSREF-2026-11-07.md`); keep the guard,
not the old claim.

`IslandPropInstance` carries `Color` and `AdaptTerrainHeight` and the prop path consumes both
(`PropModels.cs` instance colour multiply and the shader terrain snap).

---

## 8. Loader recipe

### Step 0 — inputs already available

`IslandScene.PropFiles` (99 strings), `IslandScene.PropInstances` (1,848
`IslandPropInstance`), `IslandScene.PropResources` (resolved file list).

### Step 1 — resolve each `PropGrid/FileNames` entry to a descriptor

```
stem = p without its extension
if   <stem>.prp exists → use <stem>.prp     // also covers the 1 prop declared as .brp (§5)
elif p exists          → use p              // .brp: classified, not drawn
elif <stem>.brp exists → use <stem>.brp     // same-stem fallback, also classified, not drawn
else                   → unresolved, printed as NOT FOUND props (not a RenderOmission)
```

Then parse:

* `.prp` → tolerant `</>` tokeniser (§3.1) → one `PropDescriptor`:
  `Type`, `VertexFormat`, `MeshFileName`, `List<PropMaterial>`, `List<Color3> Colors`,
  and the boolean flags.
* `.brp` → **not decoded.** A descriptor that is not a `.prp` is classified and printed as a
  `RenderOmission` (`PropModels.cs`), because the shipped `.brp` documents carry no display mesh:
  the 26 that ship alone hold only `Prop/ProbeGrid` SH probes, and the rest are the binary form of a
  sibling `.prp` that the loader already prefers.

### Step 2 — parse the `.rdm`

Read the preamble, follow `root+4 → meta`, then:

```
vertex descriptors  ← meta+0x04 (semantic/storage/interpretation/count)
vertex buffer       ← meta+0x0C (count, stride)
index buffer        ← meta+0x10 (count, stride) + indexFormat elementType
mesh instances      ← meta+0x14 (stride 28: start, count, material)
bounds              ← meta+0x1C / meta+0x28
```

Convert to one interleaved GPU vertex per descriptor list — do **not** hard-code stride
24/32. Emit position (f32×3), normal (f32×3, unpacked), uv (f32×2), and keep the two
`C4b` channels if present.

### Step 3 — build the draw

One draw call per mesh instance. All 98 prop meshes have exactly one, so one call per
prop index. Bind the `.prp` material, not the `.rdm` material.

Shading minimum that is honest:

```
albedo  = sample(diffuse, uv).rgb * cDiffuseColor * instanceColor
alpha   = sample(diffuse, uv).a
if (cAlphaRef > 0) discard if alpha < cAlphaRef      // 0.01 … 0.74, per prop
cull    = DOUBLE_SIDED == 1 ? none : back
glow    = GLOW_ENABLED ? FixBC7GlowArtifacts(sample(normalMap, uv).b) : 0
emissive= GLOW_ENABLED ? albedo * cEmissiveColor * glow : 0
albedo *= 1 - saturate(glow)                         // functions_lighting_base.fxh:178
normal  = NORMAL_ENABLED ? sample(normalMap, uv) : N
```

Anything else (`cUseTerrainTinting`, `cWindColorBoost`, `ENABLE_TERRAIN_MATERIAL`,
`cGritSkirtHeight`, wind deflection, shadow noise, …) must print a `RenderOmission` until
it is implemented.

### Step 4 — instance

```
for each PropInstance with finite Scale:
    model = Scale(Scale) · Rotate(Rotation) · Translate(Position)
    if Color != (1,1,1,1): upload as a per-instance multiplier
```

### Step 5 — textures

```
for each material texture path p:
    stem = p without extension
    try stem + "_0.dds"          // only level 0; _1 … _4 are never tried
    // absent exact stem: exactly one shipped .dds with that basename is used and the
    // substitution is printed (viewer resolution rule); otherwise the texture is NOT FOUND
```

Cache by stem: the example island reuses `prop_atlas_4k_diff/norm/metal` across all 31
`SimplePBR` props, so 79 references collapse to far fewer uploads.

---

## 9. UNKNOWN — not established, do not invent

| # | question | what was tried |
|---|---|---|
| 1 | Where the engine's `.rdm` reader lives | PowerShell `Select-String` over `corpus\named.c` (45.6 MB) and `corpus\renderer.c` (21.5 MB) for `RDM`, `.rdm`, `lod0`, `MeshInfo`, `TriangleList`, `0x4d4452` → zero hits. Those dumps contain only the 5,121 named functions plus the renderer subset, so an unnamed reader would not appear. Next step would be a byte-pattern scan for the `cmp …,0x014D4452` / preamble check across `.text` — not done. The format is therefore evidenced by the bytes + the independent `rdm4` reader, not by a decompiled function |
| 2 | Whether the engine draws the `.prp` mesh or the `.brp` LowPolyData when both exist | one such prop exists (`tree_moderate_06_var1`); the `.brp` holds a 6-triangle impostor cross, so it cannot be the display mesh. Recommendation in §5 is a judgement call |
| 3 | Meaning of `LowPolyData` bytes 12..15 and 16..19 | 12 vertices of one `.brp` decoded; bytes 12..15 vary per vertex (candidate packed normal, but not unit under the `.rdm` packing rule), bytes 16..19 are zero in every vertex. No reader function found |
| 4 | Semantics of `ProbeGrid` (`Dimensions`, `GridOriginRS`, `VoxelSizeRS`, `Occlusion`) | field names and sizes are decoded from the FileDB tree; the values were not interpreted and no consumer function was identified. Not needed to draw |
| 5 | `AdaptTerrainHeight` exact rule | 268 records, all `True`, all on bush props, all with real `Position.y` in the same range as other instances. Rule inferred, not proven |
| 6 | How `Colors` (per-prop palette) is chosen per instance | `Colors.Count` is 0…5 per prop and no instance field selects an entry. Whether the engine picks at random, by instance `Color`, or by terrain tint is UNKNOWN. The instance `Color` is `1 1 1 1` everywhere here |
| 7 | Which LOD sibling (`_lod1`, `_lod2`) the engine selects, and when | `.prp` names `_lod0` only; siblings exist in the archive for other props but nothing in the island data references them. **Implemented viewer rule (not an engine finding):** when a `.cfg` MODEL names a level the install does not ship (`fortress_square_01_02_lod0.rdm`) or names the base mesh (`wall_top_trim_01.rdm`), `LodSibling.Resolve` uses the next shipped `_lodN` sibling and the render log prints `RenderOmission placement LOD` with both paths. Evidence that this is the right level: `data/dlc06/…/fortress/rdm/fortress_square_01_02_lod{1..4}.rdm` ship while `lod0` does not, and `temple/rdm/wall_top_trim_01_lod{0..2}.rdm` ship while the base name does not. The engine's own selection rule remains UNKNOWN |
| 8 | The two `C4b` channels on `Plant` meshes | offsets and interpretation codes are known (interp 2 and 6); what they carry (AO / wind mask / tint) is UNKNOWN |
| 9 | `meta+0x34` unknown words (10 × u32) | zero in the two meshes dumped byte-by-byte; not interpreted |
| 10 | The 20 trailing bytes after the BC7 chain in `_0.dds`/`_1.dds` | measured on one texture (1,398,148 = 1,398,128 + 20); not explained. The shipped `DdsReader` already consumes these files |

---

## 10. Evidence index

| claim | evidence |
|---|---|
| 99 prop files, 1,848 instances, all resolve | `IslandViewer --dump-props` of the example island prints the model/instance totals; the placement line reports `0 unresolved reference(s)` |
| 98 × 1 mesh, 1 material, stride 24/32 | byte decode of all 98 `.rdm` (§4.4); block headers agree with descriptor sums |
| 98/98 uniform rootStride 48, metaStride 92, skeletonIndex −1, u16 indices, 1 mesh instance | the same decode, tallied (§4.6) |
| `meta.bounds` == decoded positions | 98/98 agree to 4 dp |
| 692 verts / 1764 indices / 32 B for `tree_moderate_var05_02_lod0` | own decode **and** `rdm4-bin.exe` log line for the same file |
| 79/79 texture references resolve to `_0.dds` | exhaustive archive lookup over the 79 unique paths |
| BC7_UNORM 1024², 11 mips | DDS header of `tree_moderate_var05_01_diff_0.dds` |
| `.prp` field names and struct offsets | `FUN_141f05280` @ `0x141f05280`, corpus `renderer.c` line 502696 |
| `.prp` materials read by name | `FUN_141ca9ff0` @ `0x141ca9ff0`, corpus `renderer.c` line 101851 |
| `.brp` is a FileDB doc, `.brp` literal | `FUN_141e919c0` @ `0x141e919c0`, corpus `renderer.c` line 429315; caller `FUN_141f04df0` @ `0x141f04df0` |
| LowPolyData = distance cluster | `rd3d::CLowPolyData::Add` @ `0x141cd9050`, `…\DistanceCluster\LowPolyData.cpp` |
| Probe grid class | `CSessionProbeGrid` in `FUN_141dbd4b0` @ `0x141dbd4b0`, corpus `renderer.c` line 286358 |
| prop merging on mesh+material | `rd3d::OptimizeProps` @ `0x141df4470` |
| instance transform fields | `PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color,AdaptTerrainHeight}` in `rd3d.xml`; `IslandSceneLoader.ReadPropGrid` |

Reproduce with:

```
dotnet run --project src\IslandEditor.Sequence --no-build -- --dump-island "<game>" moderate_3rdparty06_01 <out>
dotnet run --project src\IslandEditor.Sequence --no-build -- --extract "<game>" data/graphics/props/storage/rdm/barrel_01_lod0.rdm <out>.rdm
dotnet run --project src\IslandEditor.Sequence --no-build -- --doc-tree <prop>.brp
```
