# Anno 1800 — terrain materials, splat bake, surface shader, tint

Game: 1800        Topic: terrain
Status: current
Last verified: 2026-11-14 (newest source: `island/TINT-COMPOSITION.md`)
Supersedes: `anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md`, `anno1800/archive/testings/RD3D-TERRAIN-BAKE.md`,        Superseded by: -
`anno1800/audit/AUDIT-MATERIALS.md`, `anno1800/engine/ANNO1800-GPU-MIPS-DESIGN.md`,
`anno1800/engine/ANNO1800-MATERIAL-BLOCK-RULES.md`, `anno1800/engine/ANNO1800-SHIPPED-TERRAIN-EFFECT.md`,
`anno1800/engine/ENGINE-TERRAIN-BAKE-ARRAYS.md`, `anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md`,
`anno1800/engine/ENGINE-TERRAIN-PARITY-RUNTIME.md`, `anno1800/engine/ENGINE-TERRAIN-SCENE-GRAPH.md`,
`anno1800/engine/ENGINE-TERRAIN-SPLAT.md`, `anno1800/engine/ENGINE-TERRAIN-SURFACE.md`,
`anno1800/engine/MATERIAL-SET-CROSS-REFERENCE.md`, `anno1800/engine/TERRAIN-BAKE-PORT.md`,
`anno1800/engine/TERRAIN-BAKE.md`, `anno1800/island/MATERIAL-ID-SPACE.md`, `anno1800/island/TINT-COMPOSITION.md`,
`anno1800/readers/READER-CONTAINER-AND-TINT.md` (tint half; the `.a7m` container half is carried in
`ANNO1800-01-CONTAINERS-FILEDB.md` §2.8), `anno1800/reference/testings/RD3D-TERRAIN.md`,
`anno1800/reference/testings/TERRAIN-MATERIAL-SET.md`, `audit/DELIVERY-TERRAIN-2026-11-10.md`,
`audit/ENGINE-NODE-TEXTURES-2026-11-11.md`
Primary elsewhere: per-set field table `anno1800/engine/material-sets-2026-11-11.csv` (generated, linked, not pasted);
`.ctt`/`.tmc`/node tree/`cbTerrainNode` → [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md);
render opcodes / `CMessageQueue` → [`ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`](ANNO1800-08-LOAD-SEQUENCE-STREAMING.md);
`rd3d.data` sections → [`ANNO1800-07-ISLAND-DOCUMENTS.md`](ANNO1800-07-ISLAND-DOCUMENTS.md);
`.fxo` schema/defines → [`ANNO1800-06-SHADERS-FXO.md`](ANNO1800-06-SHADERS-FXO.md); DDS reader →
[`ANNO1800-05-TEXTURES-DDS-PNG.md`](ANNO1800-05-TEXTURES-DDS-PNG.md); terrain SSAO, ambient, shadows →
[`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`](ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md),
[`ANNO1800-15-SHADOWS.md`](ANNO1800-15-SHADOWS.md).
Ledger rows: none yet — proposed rows in §Z

Everything in this file is **Anno 1800** unless a line says "Anno 117" (those point to `docs/anno117/`).
Labels: **CONFIRMED** (address + instruction, or data counts; ideally two methods) / **INFERRED** / **OPEN** /
**NOT FOUND**. Labels were not upgraded while merging.

---

## 0. Section map (old doc § → new §)

| source | → new § |
|---|---|
| `archive/MATERIAL-ID-SPACE-CURRENT.md` (Finding, Binary evidence, Consequences, FXO corroboration) | §1, §4.2–§4.3, §C 1–2 |
| `island/MATERIAL-ID-SPACE.md` §0–§10 | §1 (§0 → 1.1, §1 → 1.2–1.4, §2 → 1.4, §3 → 1.5, §4–§5 → 1.6, §6 → 1.7, §7–§9 → 1.6/1.7/§O, §10 → §N) |
| `audit/AUDIT-MATERIALS.md` Method, §1–§5, Appendix A | §2.1, §2.2 (Appendix A compacted in §2.1) |
| `reference/testings/TERRAIN-MATERIAL-SET.md` | §2.3, §1.3 |
| `engine/MATERIAL-SET-CROSS-REFERENCE.md` §0–§7 | §2.2, §2.4–§2.6, §C 18–20, §O |
| `engine/ANNO1800-MATERIAL-BLOCK-RULES.md` §1–§5 | §1.2, §3 |
| `engine/TERRAIN-BAKE.md` (targets, passes, state, outputs, coverage, triplanar, cbuffer, compression, final bake, chain, not in text) | §4.1–§4.3, §4.7 |
| `archive/testings/RD3D-TERRAIN-BAKE.md` §1–§12 | §4.1 (techniques), §4.4 (address map, cb layout, island textures, CreateBakedTextures), §O, §C 11–14 |
| `engine/ENGINE-TERRAIN-SPLAT.md` §0–§11 | §4.1–§4.6, §4.8, §C 6–7, 9 |
| `engine/ENGINE-TERRAIN-BAKE-ARRAYS.md` §1–§4, live correction | §4.2, §4.4, §4.6, §C 7–8, 25 |
| `engine/TERRAIN-BAKE-PORT.md` §1–§11 | §4.5, §4.6, §4.8, §6.2 |
| `engine/ENGINE-TERRAIN-PARITY-BAKE.md` §1–§3 | §4.8, §5.5, §C 20–21 |
| `engine/ANNO1800-GPU-MIPS-DESIGN.md` | §4.8 (GPU mips) |
| `engine/ENGINE-TERRAIN-SURFACE.md` §0–§12 | §5.1–§5.4, §C 6, 16–18 |
| `engine/ENGINE-TERRAIN-PARITY-RUNTIME.md` R1–R3, settled, height source | §5.5 |
| `engine/ENGINE-TERRAIN-SCENE-GRAPH.md` §1–§4 | §6 |
| `engine/ANNO1800-SHIPPED-TERRAIN-EFFECT.md` | §8 |
| `island/TINT-COMPOSITION.md` §1–§9 + fixes 2026-11-06 / 2026-11-14 | §7 |
| `readers/READER-CONTAINER-AND-TINT.md` §7 (tint path), §8 tint row, §10 item 1, §11 tint rows | §7.1; container §1–§6 carried in `ANNO1800-01` §2.8, DXGI table §7.4 in `ANNO1800-05` §2.4 (##### 3.6) |
| `audit/ENGINE-NODE-TEXTURES-2026-11-11.md` §1–§7 | §9 |
| `audit/DELIVERY-TERRAIN-2026-11-10.md` §0–§10 | §10 |
| `reference/testings/RD3D-TERRAIN.md` §1–§3, §5–§6, §8–§9 | §11; §4 carried in `ANNO1800-09` §4.2–§4.5, §7 water in `water/ANNO1800-WATER.md` E9 |

Order of the body follows the engine: id space (§1) → sets (§2) → blocks (§3) → bake (§4) → surface (§5) → scene/LOD (§6) → tint (§7) →
shipped-effect runs (§8) → node textures (§9) → delivery audit (§10) → class dossier (§11).

---

## 1. Material id space — what `Terrain/MaterialIDs2` / `MaterialAlphas2` store

### 1.1 Verdict (CONFIRMED, shipped shader + exe + independent byte decode)

| claim | verdict | evidence |
|---|---|---|
| 5-bit / 6-slot unpacking | correct, same as the shipped shader | `functions_terrain_internal.fxh:54-68` (ids), `:74-93` (alphas) |
| value = the set's `<ID>`, not a slot/ref index | **`<ID>`**, direct 1:1 compare | `0x141de751d` → `0x141de7544` |
| reserved / sentinel id | **none** — 0 and 31 are both real materials | `terra_01.xml` ground id 0 = `a_hill_12`, id 31 = `m_beach_03` |
| one byte per triangle? | **no** — one `u32` per 2×2 material block | `0x141dda9d0` |
| ids 27/28/29 really in the bytes (`moderate_3rdparty06_01`) | yes, 9,249 / 10,108 / 10,756 of 16,384 blocks | independent byte decode §1.5 |
| are they *painted*? | **no** — alpha 0 at every one of their spatial texels | spatial alpha join §1.6 |
| painted ids declared by the bound set | **yes** — all 23 painted ids of `moderate_3rdparty06_01` resolve to `terra_01.xml` | §1.6 |

The earlier "173/301 islands use undeclared ids" / "77-island mismatch" verdicts came from a **non-spatial** join
(each ID block paired with four *sequential* alpha words) and are withdrawn (§C).

### 1.2 Shipped shader (CONFIRMED, `data/shaders/include/functions_terrain_internal.fxh`)

```
:54  void SampleMaterialIDs(uint2 texelPos, out uint3 matIDsPart1, out uint3 matIDsPart2, uint matIDBlockSize)
:56  	texelPos /= matIDBlockSize;
:59  	uint packedMatIDs = TEXELFETCH2D(cMaterialIDTex, texelPos, 0).r; // Texture format is RF_R32_UINT
:62-68	matIDsPart1.xyz = >>0,>>5,>>10 & 31 ; matIDsPart2.xyz = >>15,>>20,>>25 & 31
:74  void SampleMaterialAlphas(uint2 texelPos, ...)
:77  	uint packedAlphas = TEXELFETCH2D(cMaterialAlphaTex, texelPos, 0).r; // RF_R32_UINT
:80-86	same 6 x 5-bit unpack, / 31.0
:147-168 GetCoverageFromInfo: equal(MatIDs, materialID) * Alphas * BilerpFactors over 4 texels x 6 slots
:155	bool3 isMatIDMask1 = equal(matCovInfo.MatIDs1[i], ToUInt3(materialID));
:159	float3 alphaMask1 = float3(isMatIDMask1) * matCovInfo.Alphas1[i] * matCovInfo.BilerpFactors[i];
```

- Width 5 bits, 6 slots per word, bits 30–31 unused. IDs fetched at `texelPos / matIDBlockSize` (per **block**),
  alphas at the unscaled texel (per **texel**): that asymmetry is the spatial join.
- `GetCoverageFromInfo(id)` = Σ over the 2×2 neighbour texels (bilinear weights) Σ over 6 slots `[slotID == id] · alpha`.
  So slot position does not matter, the same ID in two slots **adds**, an unlisted material has coverage 0 in the block.
- No id is special (`:155`, `:159`). `TerrainMaterialPackEncoding` in the viewer (`SlotCount 6`, `BitsPerSlot 5`,
  `SlotMask 31`, `IsValidPackedSix5Bit` = `value >> 30 == 0`) and `MaterialBits = 5` match.

`constants_terrain.fxh:30-32` describes the *other* array — `float4 cMaterialSetParams[32]` `[x = Repetition,
y = Alpha Sharpness, z = Grit..., w = ((SPECIAL MEANING))]`, "can be indexed with a material ref index ... w maps
to the material ID". It is commented out with `GetMaterialID` / `GetMaterialParams` (`:26-49`); the bake passes the
id explicitly (`terrain_baking.fx:287` `uint materialID = uint(round(cTrnBakeSplatData.x))`, `:293`
`GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize)`). The `cMaterialSetParams[matRefIndex].w` ref
index is a separate path and does not change the bake's direct compare.

### 1.3 Exe: the id is the XML `<ID>` (CONFIRMED)

```
0x141de751d  MOV  EAX,dword ptr [RBP + 0x80]     ; descriptor +0x80 = <ID>
0x141de7523  CVTSI2SS XMM3,RAX                   ; x = (float)ID
0x141de74e6  MOVSS XMM0,dword ptr [RBP + 0xa8]   ; y = Repetition
0x141de74f1  MOVSS XMM1,dword ptr [RBP + 0xac]   ; z = AlphaSharpness
0x141de7544  MOVUPS xmmword ptr [RBX + 0x98],XMM3 ; cTrnBakeSplatData
```

`FUN_141d0a770` reads `<Material>` with key `0x14506f2d8` = `"ID"` (bytes `49 44 00 00`) into `entry+0x00` and
`0x145058714` = `"Type"` (bytes `54 79 70 65`) into `entry+0x04`. `FUN_141ddb400` copies the 0x80-byte entry to
`descriptor+0x80` (`FUN_141d75a30(lVar10 + 0x80, &uStack_2a8)`; `renderer.c` corpus lines 305451-305496) and pushes
the 0x120-byte descriptor (`0x141ddb81d ADD qword ptr [R14 + 0x2e0],0x120`).

The id is a 5-bit index into a 32-bit mask (`FUN_141de6d00`):

```
0x141de6f50  CMP  dword ptr [RBX + 0x84],R12D    ; <Type> == 0 (ground only)
0x141de6f59  CMP  byte ptr  [RBX + 0xf0],R12B    ; GritEnabled == 0 (first loop)
0x141de6f69  MOV  EDX,dword ptr [RBX + 0x80]     ; <ID>
0x141de6f73  MOV  EAX,dword ptr [RCX + 0x40]     ; 32-bit material-enabled mask
0x141de6f76  BT   EAX,EDX
0x141de6f89  CALL 0x141de7470                    ; splat one material
0x141de6f8e  ADD  RBX,0x120
second loop: 0x141de70be CMP byte ptr [RBX+0xf0],0x1 ; 0x141de70ce MOV EDX,[RBX+0x80] ; 0x141de70db BT EAX,EDX
```

Only `Type 0` (ground) materials are kept (`0x141ddb7aa CMP dword ptr [RBX + -0x1c],0x0` = `entry+0x04`;
`0x141ddb7b8 CALL 0x141d0a860` loads the material's 4 textures). `Type 1` (vegetation `.prp`) ids are unreachable
twice over: in `terra_01.xml` they are 32..39, 41 (outside 5 bits); in `south_america_01.xml` 15, 22, 27, 32..36
(inside 5 bits but never splatted).

| set | materials | `Type 0` ids | `Type 1` ids |
|---|---:|---|---|
| `terra_01.xml` | 37 | 28 values: 0–21, 23–26, 30, 31 | 32–39, 41 |
| `south_america_01.xml` | 37 | 29 values: 0–14, 16–21, 23–26, 28–31 | 15, 22, 27, 32–36 |

### 1.4 Raster shape (CONFIRMED)

`0x141dda9d0` creates `"TerrainIsland MaterialIDTex"` at `(MapH/Block) << 0x10 | (MapW/Block)`
(`*(uint *)(param_1 + 0xb8) / *(uint *)(param_1 + 0xbc)`, `+0xb4`), format arg `0x15`, flags `0x10001`, from the
buffer at `+0x1c8` (`MaterialIDs2`, filled by `FUN_1400978b0(param_2,"MaterialIDs2",param_1 + 0x1c8)`,
`named.c:317606`, in `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`; `0x141dd7040 CALL FUN_1400978b0`;
`MaterialAlphas2` into `+0x1e0` at `0x141dd7056`, `readers/READER-RD3D-HEADER.md:264-265`). Shipped islands:
`MaterialMapWidth = MaterialMapHeight = 256`, `MaterialIDBlockSize = 2` → 128 × 128 = 16,384 words = 65,536 B =
98,304 slots; alphas 256 × 256 = 65,536 words (262,144 B). The engine cross-checks the sizes
(`MaterialIDs2 = (MaterialMapWidth/BlockSize)²`, `MaterialAlphas2 = MaterialMapWidth²`, `0x141c72aaa…0x141c72b3b`).
Disproofs of "one id per byte": `RF_R32_UINT` + 6 fields (`:59-68`); the size division at `0x141dda9d0`; the
65,536 raw bytes hold 233 distinct values 0..255. `min`/`max` in the corpus report are packed words, not ids.

```
id space        0 .. 31 (5 bits, none reserved)
carrier         one u32 per 2x2 block, 6 ids, bits 30-31 unused (MaterialIDs2, 128x128)
meaning         the set's <Material><ID>, Type 0 only; any <ID> >= 32 and every Type 1 entry unreachable
companion       MaterialAlphas2, one u32 per texel (256x256), 6 x 5-bit alphas; slot s painted only where alpha s > 0
```

### 1.5 Independent byte verification — `moderate_3rdparty06_01` (CONFIRMED, no project parser)

Source member `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data`
(1,334,376 B), via `SequenceCore --extract` / `--dump-island`:

```
MaterialIDs2    at 0x16970 : 16,384 words, = reference\decoded\...\rd3d\Terrain.xml 16384/16384
                prefix at 0x16968: 00 00 01 00 1c 80 00 00   (byte length 0x00010000)
MaterialAlphas2 at 0x26978 : 65,536 words, = Terrain.xml 65536/65536
                prefix at 0x26970: 00 00 04 00 1d 80 00 00   (byte length 0x00040000)
```

(An attempt at `ids+0x10000` matched only 36,659/65,536 — the 8-byte FileDB prefix sits between the rasters.)

```
words 16,384   slots 98,304   distinct ids 29 (0..31)   raw bytes: 233 distinct values
 id  slots   share     id  slots   share     id  slots    share
  0  4,831  4.9143%    13    429  0.4364%    24    314  0.3194%
  1 16,344 16.6260%    14     10  0.0102%    25    418  0.4252%
  2    517  0.5259%    15    743  0.7558%    26  1,218  1.2390%
  3     63  0.0641%    17  2,619  2.6642%    27  9,249  9.4086%
  4     24  0.0244%    18  3,063  3.1158%    28 10,108 10.2824%
  5      7  0.0071%    19  1,531  1.5574%    29 10,756 10.9416%
  6     10  0.0102%    20  2,968  3.0192%    30 15,695 15.9658%
  7    270  0.2747%    21  1,715  1.7446%    31 12,108 12.3169%
  8     63  0.0641%    23  1,699  1.7283%
  9    278  0.2828%    10  1,249  1.2705%    12      5  0.0051%
used but not declared: [27, 28, 29]   declared but not used: [11, 16, 32..39, 41]
```

### 1.6 Spatial alpha join (CONFIRMED)

Weight of block/slot = Σ of that slot's 5-bit alpha over the block's 4 texels (0..124). Weight 0 cannot contribute
(`:147-168`) and the splat clips it (`terrain_baking.fx:298 clip(coverage - 0.02)`).

| id | block-slots | weight 0 | Σ weight | note |
|---:|---:|---:|---:|---|
| 1 | 16,344 | 0 | 2,018,073 | dominant |
| 30 | 15,695 | 9,227 | 552,518 | dominant |
| 20 | 2,968 | 235 | 228,868 | |
| 0 | 4,831 | 200 | 226,161 | |
| 27 / 28 / 29 | 9,249 / 10,108 / 10,756 | all | **0** | not declared — dead slots |
| 17 / 2 / 3 | 2,619 / 517 / 63 | all | 0 | *declared*, also dead |

Alpha-live ids: 23 → `[0,1,4,5,6,7,8,9,10,12,13,14,15,18,19,20,21,23,24,25,26,30,31]`, none undeclared.
Cross-check `moderate_3rdparty08_01` (passing island, same `terra_01.xml` fallback; 1,284,816 B, same offsets):
29 vs 23 distinct ids all-slots, 23 vs 20 alpha-live, dead ids `27,28,29`+`17,2,3` vs `3,4,5` (declared). The
pass/fail difference is the identity of dead data, not structure. Five islands with the spatial join resolve every
alpha-positive id: `colony01_d_06` (11 active), `colony01_m_06` (28), `colony03_a01_01` (28 of 28, `arctic_01.xml`),
`colony03_d_02` (1), `moderate_3rdparty06_01` (23 of 23).

Correct join (viewer `TerrainMaterialColors.GetCell` + `CountDominantMaterials`): for block `(bx,by)` and slot `s`,
weight = Σ over `(2bx+dx, 2by+dy)` of `(alphas[(2by+dy)*256 + 2bx+dx] >> 5s) & 31`; `live` = weight > 0 somewhere;
fail list = `live − declaredGround`. **Not run over all 301 islands** (OPEN, §O). `declared` must mean `Type == 0`
(a live ground id 27 would otherwise be "declared" by a `south_america_01.xml` prop entry the bake skips at
`0x141de6f50`). `TerrainMaterialColors` keys diffuse by `IslandMaterial.Id` and emits `RenderOmission` for an
alpha-positive id without a decoded diffuse; it never substitutes another material's colour.

### 1.7 Default set (CONFIRMED)

```
0x141dd6ffb  LEA  RDX,[0x1451f5710]      ; "data/config/engine/material_sets/terra_01.xml"
0x141dd7006  CALL 0x140051850            ; default the 96-byte field
0x141dd700c  LEA  R8,[RDI + 0x2b8]       ; Terrain/MaterialSetFileName
0x141dd7016  LEA  RDX,[0x1452013d8]      ; "MaterialSetFileName"
```

C view: `FUN_140051850(&uStack_d0, L"data/config/engine/material_sets/terra_01.xml"); FileDb_ReadStringField(param_2,
"MaterialSetFileName", param_1 + 0x2b8);`. An island without the attribute renders in-game with `terra_01.xml`, so
every painted id must be in it — which the spatial join shows.

What would overturn §1: an island whose alpha-live set exceeds every set's ground ids; a set with > 32 `Type 0`
materials (breaks the mask at `0x141de6f73`); a `Type 0` `<ID>` ≥ 32 — none in `terra_01.xml` /
`south_america_01.xml`, **UNKNOWN** for the other 18 sets at file level (but see §2.4: 527 materials parsed).

---

## 2. Material sets — selection, contents, viewer cross-reference

### 2.1 Selection (CONFIRMED, data counts over 301 islands)

Install identity (`RdaConsole gameindex`): `file.db v3 live=442,067 deleted=606,849 resident=5,278 buffers=4
archives=38 parse=3335 ms`, `md5(file.db) 4e72cc883480ea26b719089537dd6981`, `checksum.db Verified
salt=5443083368c9be33b50e3fdb3a8fa287 expected=computed=5c95022cd1c0dc28055f03187bc14774`. 301 `*.a7m` (unique
stems), all audited (`SequenceCore --island-audit`); 301 `rd3d.data` + 301 `gamedata.data` extracted
(`gameindex "<path>.a7m|rd3d.data" "--out=<stem>.rd3d"`).

- **203/301** `rd3d.data` carry `Terrain/MaterialSetFileName` (UTF-16, 96 bytes, full game path; schema
  `Anno1800Island.Rd3d.xml:52` `<Field Path="Terrain/MaterialSetFileName" Type="Utf16" />`). **98** omit it entirely
  (`--doc-attrs` → `0 attribute(s) at 'Terrain/MaterialSetFileName'`), not empty. `--doc-tree` of `colony02_d_01`:
  `Terrain [Version, GridWidth, GridHeight, NodeSize, UnitScale, MaterialMapWidth, MaterialMapHeight,
  MaterialIDBlockSize, TintMapWidth, TintMapHeight, GritMapWidth, GritMapHeight, PageSize, MinMeshLevel, TintPageSize,
  NodesPerMeshCluster, UsingSplitImageHeightMaps(1), HeightPageBorderTexels, NodeSizeWS, MaterialSetFileName(96),
  MaterialIDs2(65536), MaterialAlphas2(262144)]` → `data/config/engine/material_sets/colony02_01.xml`.
- No other source names a set: `gamedata.data` only has `GameSessionManager/SessionSettings [GlobalAmbientName(48),
  PlayableArea(16), VegetationPropSetName(6)]` (0 of 301 contain `MaterialSet`/`terra_`/`material_sets`; 123
  `south_america` hits are ambient names such as `south_america_caribic_01`); 93 `.a7t` maps (22.4–74.2 MB each,
  3.8 GB, ASCII+UTF-16 scan) → 0 (30 ambient hits); 154 entries under `data/config/engine/` (1,039,041 B) → 0.
  `find "*material*"` → the 20 set XMLs plus unrelated `material_temple.*`, `model_materials.fxh`,
  `icon_pruning_material_*`.
- Viewer: `IslandSceneLoader.ReadMaterialSet` resolves the named set, else the profile default `terra_01.xml`,
  printing the source. `GamePathTable.MaterialSetFile` keeps a full path and prefixes only a bare name
  (`src/IslandEditor.Core/Games/GamePathTable.cs:108-112`; `SequenceVerification.cs:49`, `:74-101`). Step lines:
  `PASS 5. rd3d header typed by schema GridWidth=4096, GridHeight=4096, UnitScale=0.03125, MaterialMapWidth=256,
  MaterialMapHeight=256, MaterialIDBlockSize=2, MaterialSetFileName=...colony02_01.xml` / `PASS 8. material set
  resolves to its file`.

| `Terrain/MaterialSetFileName` | islands | families | all-slot ids not in that set (information only, not alpha-joined) |
|---|---:|---|---|
| `data/config/engine/material_sets/south_america_01.xml` | 126 | `colony01` 77, `scenario03` 37, `campaign` 6, `hub` 3, `trader` 2, `ggj` 1 | none |
| `data/dlc03/config/engine/material_sets/arctic_01.xml` | 33 | `colony03` 33 | `17,18,30,31` (29), `30,31` (4) |
| `data/config/engine/material_sets/colony02_01.xml` | 26 | `colony02` 26 | `19,20,28,29,30,31` |
| `data/config/engine/material_sets/colony_02_dlc10_scenario02.xml` | 14 | `scenario02` 14 | `20,26,28,29,30,31` (12), `26,28,29,30,31` (1), `20,28,29,30,31` (1) |
| `data/config/engine/material_sets/terra_01_campaign_uncle.xml` | 2 | `benchmark` 1, `campaign` 1 | `27,28,29` |
| `data/config/engine/material_sets/colony02_01_storyisland_03.xml` | 1 | `colony02` | `20,28,29,30,31` |
| `data/config/engine/material_sets/terra_01_st.xml` | 1 | `moderate_c_01` | `27,28,29` |
| *(absent → `terra_01.xml`)* | 98 | `moderate` 94, `campaign` 2, `community` 2 | n/a |

All-slot coverage counts (superseded as a validity test by the spatial join of §1.6; kept as information):
grouping by ids not declared by `terra_01.xml`: `[27,28,29]` 244 (`moderate_3rdparty06_01`), `[28,29]` 29
(`colony01_c_01`), `[22,27,28,29]` 24 (`benchmark_island`), `[28]` 2, `[]` 2 (`campaign_moderate_player01_01`,
`moderate_3rdparty08_01`). Versus the declared set: 126 covered alone; 33 (`colony03`) covered by declared ∪
`terra_01.xml`; 44 by declared ∪ `south_america_01.xml`; 98 undeclared; 0 uncovered. `south_america_01.xml`
(ids 0–36) and `terra_01_old.xml` (ids 0–32) each cover all 301; `a_test_01_bjoern.xml` 103;
`terra_01_grit_test_01.xml` 6; `terra_01.xml`, `terra_01_st.xml`, `terra_01_campaign_uncle.xml` 2 each.

Per-island list (from `AUDIT-MATERIALS.md` Appendix A, carried compactly; all-slot unknown-vs-`terra_01` in
brackets where not `27,28,29`):
- **south_america_01.xml (126):** campaign_colony01_atoll_01, campaign_colony01_burnt_island_01,
  campaign_colony01_la_isla_01, campaign_colony01_prologue, campaign_colony01_prologue_deco,
  campaign_colony01_prosperity_01, colony01_3rdparty04_01, colony01_3rdparty05_01 [28,29], colony01_c_01 [28,29],
  colony01_d_01…colony01_d_20, colony01_dggj_01…colony01_dggj_11, colony01_l_01…colony01_l_08 and each
  `_river_01` (colony01_l_01_river_01, colony01_l_02_river_01, colony01_l_03_river_01, colony01_l_04_river_01,
  colony01_l_05_river_01, colony01_l_06_river_01, colony01_l_07_river_01, colony01_l_08_river_01; l_04…l_08 [28,29]),
  colony01_m_01…colony01_m_10 and each `_river_01` (colony01_m_01_river_01 … colony01_m_10_river_01; m_03, m_05,
  m_07…m_10 [28,29], colony01_m_05_river_01 [27,28,29]), colony01_s_01…colony01_s_07 (s_05, s_06 [28,29],
  colony01_s_07 [28]), ggj_l_01 [28,29], hub_island_01, hub_island_02, hub_island_03 [28,29], scenario03_3rdparty04_01,
  scenario03_d_01, scenario03_d_01_aa, scenario03_d_02, scenario03_d_02_aa, scenario03_d_03, scenario03_d_04,
  scenario03_d_04_aa, scenario03_d_05, scenario03_d_07, scenario03_d_09…scenario03_d_20 (scenario03_d_10,
  scenario03_d_11, scenario03_d_12, scenario03_d_12_aa, scenario03_d_13, scenario03_d_14, scenario03_d_15,
  scenario03_d_16, scenario03_d_17, scenario03_d_17_aa, scenario03_d_18, scenario03_d_19, scenario03_d_20,
  scenario03_d_20_aa), scenario03_l_04 [28,29], scenario03_m_01, scenario03_m_01_river_01, scenario03_s_01…s_04
  (scenario03_s_01, scenario03_s_02, scenario03_s_03, scenario03_s_04), scenario03_storyisland_01…05
  (scenario03_storyisland_01, scenario03_storyisland_02, scenario03_storyisland_03, scenario03_storyisland_04,
  scenario03_storyisland_05), trader_island_01 [28,29], trader_island_02 [28].
  Full names of the colony01 runs: colony01_d_01 colony01_d_02 colony01_d_03 colony01_d_04 colony01_d_05
  colony01_d_06 colony01_d_07 colony01_d_08 colony01_d_09 colony01_d_10 colony01_d_11 colony01_d_12 colony01_d_13
  colony01_d_14 colony01_d_15 colony01_d_16 colony01_d_17 colony01_d_18 colony01_d_19 colony01_d_20;
  colony01_dggj_01 colony01_dggj_02 colony01_dggj_03 colony01_dggj_04 colony01_dggj_05 colony01_dggj_06
  colony01_dggj_07 colony01_dggj_08 colony01_dggj_09 colony01_dggj_10 colony01_dggj_11; colony01_l_01 colony01_l_02
  colony01_l_03 colony01_l_04 colony01_l_05 colony01_l_06 colony01_l_07 colony01_l_08; colony01_m_01 colony01_m_02
  colony01_m_03 colony01_m_04 colony01_m_05 colony01_m_06 colony01_m_07 colony01_m_08 colony01_m_09 colony01_m_10;
  colony01_m_01_river_01 colony01_m_02_river_01 colony01_m_03_river_01 colony01_m_04_river_01 colony01_m_05_river_01
  colony01_m_06_river_01 colony01_m_07_river_01 colony01_m_08_river_01 colony01_m_09_river_01 colony01_m_10_river_01;
  colony01_s_01 colony01_s_02 colony01_s_03 colony01_s_04 colony01_s_05 colony01_s_06 colony01_s_07; scenario03_d_09.
- **arctic_01.xml (33):** colony03_3rdparty09_01, colony03_a01_01, colony03_a01_02, colony03_a01_02_mp,
  colony03_a01_03, colony03_a01_04 [27,28,29], colony03_a01_05, colony03_a01_06, colony03_a01_07, colony03_a01_08,
  colony03_a02_01, colony03_a02_02, colony03_a02_03, colony03_a02_04, colony03_a03_01, colony03_d_01, colony03_d_02,
  colony03_d_03, colony03_d_04, colony03_d_05, colony03_d_06, colony03_d_07, colony03_d_08, colony03_d_09,
  colony03_d_10, colony03_d_11, colony03_d_12, colony03_d_13, colony03_d_14, colony03_d_15, colony03_d_16,
  colony03_d_17, colony03_d_18 (vs `terra_01`: [22,27,28,29] except a01_04, d_02, d_05–d_09, d_11–d_14 = [27,28,29];
  vs declared: `30,31` on d_02, d_08, d_09, d_11, else `17,18,30,31`).
- **colony02_01.xml (26):** colony02_3rdparty10_01, colony02_d_01…colony02_d_10 (colony02_d_02 colony02_d_03
  colony02_d_04 colony02_d_05 colony02_d_06 colony02_d_07 colony02_d_08 colony02_d_09 colony02_d_10), colony02_l_01,
  colony02_l_03, colony02_l_05, colony02_l_06, colony02_m_02, colony02_m_04, colony02_m_05, colony02_m_09,
  colony02_s_01, colony02_s_02, colony02_s_03, colony02_s_05, colony02_settlement_01, colony02_storyisland_01,
  colony02_storyisland_02. **colony02_01_storyisland_03.xml:** colony02_storyisland_03.
- **colony_02_dlc10_scenario02.xml (14):** scenario02_blocker_01 [declared-miss 26,28,29,30,31], scenario02_d_01,
  scenario02_d_02, scenario02_d_03, scenario02_d_05, scenario02_d_06, scenario02_d_07, scenario02_d_08,
  scenario02_d_09, scenario02_d_10, scenario02_d_11 [declared-miss 20,28,29,30,31], scenario02_l_01, scenario02_s_01,
  scenario02_s_02.
- **terra_01_campaign_uncle.xml:** benchmark_island [22,27,28,29], campaign_moderate_enemy01_01 [22,27,28,29].
  **terra_01_st.xml:** moderate_c_01.
- **absent (98):** campaign_moderate_player01_01 [—], campaign_moderate_pyrphorians01, community_island,
  community_island_river_01, moderate_3rdparty02_01, moderate_3rdparty03_01, moderate_3rdparty06_01,
  moderate_3rdparty07_01, moderate_3rdparty08_01 [—], moderate_battlesite_01, moderate_battlesite_02,
  moderate_battlesite_03, moderate_d_01…moderate_d_15 (moderate_d_02 moderate_d_03 moderate_d_04 moderate_d_05
  moderate_d_06 moderate_d_07 moderate_d_08 moderate_d_09 moderate_d_10 moderate_d_11 moderate_d_12 moderate_d_13
  moderate_d_14 moderate_d_15), moderate_dst_01…moderate_dst_11 (moderate_dst_02 moderate_dst_03 moderate_dst_04
  moderate_dst_05 moderate_dst_06 moderate_dst_07 moderate_dst_08 moderate_dst_09 moderate_dst_10 moderate_dst_11),
  moderate_encounter_01, moderate_l_01…moderate_l_14 and each `_river_01` (moderate_l_02 moderate_l_03 moderate_l_04
  moderate_l_05 moderate_l_06 moderate_l_07 moderate_l_08 moderate_l_09 moderate_l_10 moderate_l_11 moderate_l_12
  moderate_l_13 moderate_l_14; moderate_l_01_river_01 moderate_l_02_river_01 moderate_l_03_river_01
  moderate_l_04_river_01 moderate_l_05_river_01 moderate_l_06_river_01 moderate_l_07_river_01 moderate_l_08_river_01
  moderate_l_09_river_01 moderate_l_10_river_01 moderate_l_11_river_01 moderate_l_12_river_01 moderate_l_13_river_01
  moderate_l_14_river_01), moderate_m_01…moderate_m_09 and each `_river_01` (moderate_m_02 moderate_m_03
  moderate_m_04 moderate_m_05 moderate_m_06 moderate_m_07 moderate_m_08 moderate_m_09; moderate_m_01_river_01
  moderate_m_02_river_01 moderate_m_03_river_01 moderate_m_04_river_01 moderate_m_05_river_01 moderate_m_06_river_01
  moderate_m_07_river_01 moderate_m_08_river_01 moderate_m_09_river_01), moderate_s_01…moderate_s_12 (moderate_s_02
  moderate_s_03 moderate_s_04 moderate_s_05 moderate_s_06 moderate_s_07 moderate_s_08 moderate_s_09 moderate_s_10
  moderate_s_11 moderate_s_12), moderate_strandedsailor_01.

Open question carried from the audit: no shipped file says whether `arctic_01.xml` etc. are layered over a base set;
with the spatial join (§1.6) the question only matters if an alpha-live id is undeclared, which was not observed.

### 2.2 The 20 shipped sets (CONFIRMED, data)

`find` + `extract "data/config/engine/material_sets/"` and `"data/dlc03/config/engine/material_sets/"`: 20 files
(19 + 1), 156,527 + 9,193 bytes, **527 materials**; per-set field table checked in as
[`engine/material-sets-2026-11-11.csv`](engine/material-sets-2026-11-11.csv). The extracted `.fc` is already FileDB
text (`<MaterialSet><ShaderType>`); `--doc-text`/`--doc-tree` reject it (`FileDbFormatException: fin de fichier
invalide`).

| set | materials | ids |
|---|---:|---|
| `terra_01.xml` (default) | 37 | 0–21, 23–26, 30–39, 41 (omits 22, 27, 28, 29, 40) |
| `terra_01_st.xml` | 37 | same as `terra_01` |
| `terra_01_campaign_uncle.xml` | 38 | 0–26, 30–39, 41 |
| `terra_01_reu_michael.xml` | 38 | 0–22, 24–27, 29–30, 32–39, 41 |
| `south_america_01.xml` | 37 | 0–36 |
| `terra_01_old.xml` | 33 | 0–32 |
| `a_test_01_bjoern.xml` | 36 | 0–11, 13–36 |
| `arctic_01.xml` (`data/dlc03/…`) | 29 | 0–16, 19–29, 32 |
| `arctic_01_test.xml` | 21 | 0–20 |
| `colony02_01.xml` | 21 | 0–18, 26–27 |
| `colony02_01_storyisland_03.xml` | 22 | 0–19, 26–27 |
| `colony_02_dlc10_scenario02.xml` | 22 | 0–19, 21, 27 |
| `terra_01_grit_test_01.xml` | 31 | 0–16, 18–31 |
| `southamerica_test.xml` | 31 | 0–20, 22–23, 26–27, 30–35 |
| `p_test_01.xml` | 32 | 0–29, 32–33 |
| `terra_01_rolf_test.xml` | 16 | 0–13, 21, 27 |
| `a_test_rolf.xml` | 14 | 0–11, 32–33 |
| `splatting_test_01.xml` | 17 | 0–15, 32 |
| `andre_wip.xml` | 12 | 1–12 |
| `terra_01_johannes_test.xml` | 3 | 1, 10, 26 |

### 2.3 `terra_01.xml` (CONFIRMED, shipped file, 11,606 B)

Header: `ShaderType 0`; `GritDiffuseTexture data\graphics\landscape\terrain\moderate\m_gras_02_diff.psd`,
`GritTiling 4.0`, `GritAlphaSharpness 8.0`, `GritSlope 0.20`; `CliffDiffuseTexture …\moderate\m_underwater_01_diff.psd`,
`CliffNormalTexture …\terra\t_mountain_01_norm.png`, `CliffTiling 4.0`, `CliffAlphaSharpness 5.0`, `CliffSlope 0.15`;
`SlushDiffuseTexture …\terra\t_stones_03_diff.png` / `SlushNormalTexture …t_stones_03_norm.png` /
`SlushHeightTexture …t_stones_03_height.png`, `SlushTiling 8.0`, `SlushAlphaSharpness 5.0`, `SlushSlope 0.20`;
`SubSurfaceTexture` empty, `SubSurfaceTiling 16.0`, `SubSurfaceDistortion 1.0`, `SubSurfaceDepth 0.30`. Bound by
`CTerrainBakeNode::BindMaterial` `0x141de6020` (`cGritBakedNormalTexture`, `cDiffuseTexture`/`cNormalTexture`/
`cSpecTexture`, `cMaterialIDTex`/`cMaterialAlphaTex`).

37 materials, order `#: ID Type Repetition GroundType file` (`moderate/` = `data/graphics/landscape/terrain/moderate/`):
0: 1 0 4 None `moderate/m_beach_01.xml` · 1: 20 0 8 None `terra/s_beach_02.xml` · 2: 23 0 4 `moderate/m_beach_02.xml` ·
3: 31 0 3 `moderate/m_beach_03.xml` · 4: 9 0 2 `texture_pool/c_gravle_01.xml` · 5: 30 0 6 `moderate/m_mountain_01.xml` ·
6: 17 0 4 `moderate/m_mountain_05.xml` · 7: 26 0 4 `texture_pool/a_hill_01.xml` · 8: 2 0 4 — `moderate/m_mountain_03.xml` ·
9: 7 0 4 `moderate/m_mud_01.xml` · 10: 19 0 6 `moderate/m_gras_05.xml` · 11: 13 0 4 — `moderate/m_mud_01b.xml` ·
12: 25 0 4 `texture_pool/b_mud_03.xml` · 13: 10 0 4 Bushes `moderate/m_gras_02.xml` · 14: 16 0 4 Bigbushes
`texture_pool/d_grass_03.xml` · 15: 11 0 4 Grass `texture_pool/d_grass_04.xml` · 16: 8 0 3 `texture_pool/s_beach_11.xml` ·
17: 18 0 2 `texture_pool/c_gravle_01.xml` · 18: 0 0 10 `texture_pool/a_hill_12.xml` · 19: 15 0 3
`texture_pool/a_hill_08.xml` · 20: 24 0 4 `moderate/m_stone_03.xml` · 21: 21 0 4 `texture_pool/a_hill_02.xml` ·
22: 5 0 2 `texture_pool/m_roots_01.xml` · 23: 6 0 2 `texture_pool/m_roots_02.xml` · 24: 12 0 4 `moderate/m_beach_01.xml` ·
25: 3 0 4 `moderate/m_underwater_01.xml` · 26: 4 0 4 `texture_pool/e_coral_02.xml` · 27: 14 0 4 — `moderate/m_mountain_03.xml` ·
28–36: ids 32, 33, 34, 35, 36, 37, 38, 39, 41, Type 1, Repetition 1, `props/terrain_props/vegetation/grass/`
`grass_moderate_02.prp`, `grass_moderate_01.prp`, `grass_moderate_04.prp`, `grass_reed_moderate_01.prp`,
`flowers_moderate_01.prp` … `flowers_moderate_05.prp` (`flowers_moderate_02.prp`, `flowers_moderate_03.prp`,
`flowers_moderate_04.prp`). (GroundType `None` unless shown; `—` = absent.) Type 1 entries are reached through the
vegetation mask / prop grid, not `MaterialIDs2` (→ [`ANNO1800-11-VEGETATION.md`](ANNO1800-11-VEGETATION.md)).
`GroundType` strings (`None`, `Grass`, `Bushes`, `Bigbushes`): consumer not located (OPEN). `ShaderType 0` recorded.

### 2.4 Shipped data vs viewer, field by field (CONFIRMED against 20 sets / 527 materials + one run)

Viewer readers read in full: `src/IslandEditor.Sequence/IslandSceneLoader.cs:560-630`,
`src/IslandEditor.Viewer/Terrain/TerrainMaterialColors.MaterialSetParser.cs:15-45`,
`TerrainMaterialColors.SlopeLayers.cs:118-156` (Grit/Cliff) and `:22-66` (`CliffNormalTexture`),
`TerrainMaterialColors.cs:296-317`, `src/IslandEditor.Rendering/Shaders/Terrain.hlsl`. Bottom line: the reader layer is
faithful on all 527 materials; three formula deviations were found (two fixed 2026-11-11, §2.6).

Set header:

| field | shipped | viewer | status |
|---|---|---|---|
| `ShaderType` | `0` in 16 sets, `1` in `arctic_01`, `2` in the 3 `colony02` sets | `TerrainMaterialColors.cs:315-317` → `Terrain/TerrainVariant.cs` | MATCH |
| `GritDiffuseTexture` | non-empty 19/20 | `SlopeLayers.cs:120` → `Terrain.hlsl:780` `gritTex` | MATCH |
| `GritTiling` (e.g. `8.0`) / `GritAlphaSharpness` (`10.0`) / `GritSlope` (`0.1`) | | `SlopeLayers.cs:121-123`; `Dx12Viewer.Terrain.cs:680` `_gritTilingRec = 1/Tiling`, `:692`; `Terrain.hlsl:781`, `:783` (`+ cGritSlope`) | MATCH |
| `CliffDiffuseTexture` (19/20) / `CliffTiling` (`4.0`) / `CliffAlphaSharpness` (`5.0`) / `CliffSlope` (`0.2`) | | `SlopeLayers.cs:120-123`, `:25`; `Dx12Viewer.Terrain.cs:1055` `_cliffTilingRec`; `Terrain.hlsl:738-741`, `:765`, `:766` | MATCH |
| `CliffNormalTexture` | non-empty 17/20 | `SlopeLayers.cs:24` → `Terrain.hlsl:742-743` `cliffNormalMap` | MATCH |
| `Slush*Texture` | non-empty 8/20 (`terra_01`, `terra_01_st`, `terra_01_old`, `terra_01_campaign_uncle`, `terra_01_reu_michael`, `terra_01_rolf_test`, `terra_01_johannes_test`, `a_test_rolf`) | none | NOT IMPLEMENTED, correctly: `BlendTerrainSlush` (`functions_terrain.fxh:488-539`) has **no call site** in the 1800 shader tree; constants `cSlushTilingRec`/`cSlushAlphaSharpness`/`cSlushSlope` (`constants.fxh:158-160`), `cTerrainSlushTex` (`:280`), textures (`:284-285`) declared only |
| `SubSurfaceTexture` | non-empty 3/20 (`arctic_01`, `arctic_01_test`, `p_test_01`) | `LoadSubSurfaceLayer` (2026-11-11) | loads, not blended. `prop_terrain.fx:548-559` / `terrain.fxh:1318` `AddArcticTerrainIceEffect`: on `colony03_a01_01` (51,904,512 spec texels) ice `spec.r` mean 0.008, snow `spec.g` mean 0.664 — dead end. The live gap `GetArcticTerrainSubSurfaceScattering` (`functions_terrain.fxh:719-757`) is **blocked** by `GetShadowDelta` → `SampleCascadedShadowmapDelta` over `SHADOW_MAP_CASCADE_COUNT = 4` (`functions_shadow.fxh:9,350-374`), needs per-partition `SplitDistance` (open in `ENGINE-SHADOW-CPU-PARTITIONS.md` §7 → [`ANNO1800-15-SHADOWS.md`](ANNO1800-15-SHADOWS.md)); `sssThickness` would be invented |
| `SubSurfaceTiling`/`Distortion`/`Depth` | all sets | none | NOT IMPLEMENTED (same feature) |
| `VegetateDiffuseTexture` | non-empty 3/20 (`colony02` sets) | `Dx12Viewer.ShippedTerrainDraw.cs:138-140` (shipped-effect path only) | NOT IMPLEMENTED in the default path |
| `CliffDisplacementEnabled` | 1/20 (`terra_01_johannes_test`) = `0` | none | N/A = 0 |
| `Constraint` | 2/20 test sets, all `0` | none | N/A = 0 |

Per material:

| field | shipped | viewer | status |
|---|---|---|---|
| `ID` | 527/527 | `IslandSceneLoader.cs:578`; `MaterialSetParser.cs:23` → `MaterialIDs2` lookup, `t19` table | MATCH |
| `FileName` | 449 set, 78 empty | `IslandSceneLoader.cs:583` | MATCH |
| `ObjectFileName` | 72 set, 455 empty | `IslandSceneLoader.cs:584` → `ReportObjectFiles` (prints; `.prp`) | MATCH (reported, not drawn) |
| `Repetition` | 527/527, 0 zero, 0 missing | `MaterialSetParser.cs:28` → `Terrain.hlsl:582` `positionWS / params.x` | MATCH |
| `AlphaSharpness` | 527/527 | `MaterialSetParser.cs:29` → `Terrain.hlsl:598`, `:701` | MATCH |
| `GritEnabled` | `1` in 26 materials / 10 sets | `MaterialSetParser.cs:33-36` → `Terrain.hlsl:599-602`, `:706-708` | MATCH |
| `GritDirection` / `GritSlopeThreshold` | 515/527; absent in all 12 of `andre_wip` | `MaterialSetParser.cs:41-42` → `Terrain.hlsl:537` | MATCH (absence printed NOT FOUND) |
| `GroundType` | empty everywhere it occurs | `IslandSceneLoader.cs:585` | READ, UNUSED |
| `Type` | `0` × 449, `1` × 78 | not read | EQUIVALENT: `Type=0`+`FileName` 449; `Type=1`+`ObjectFileName` 72; `Type=1` both empty 6; mismatches **0**. `TerrainMaterialColors.cs:382` (`material.TerrainFile == null` → skip) ≡ `<Type> != 0` |

Run check (`colony01_dggj_11` → `south_america_01.xml`, 11,407 B): `ShaderType 0 -> terrain`; `37 material(s)`;
`29 terrain layer(s); 8 object entr(y/ies) ... skipped`; `GritSlope 0.100000 CliffSlope 0.200000`; `GritEnabled=1` on
ids 12 and 25 (`grit per-material: 2/37 ... ids 12, 25`; id 12 `GritDirection 1 GritSlopeThreshold 0.2`); Cliff
`t_mountain_01_diff_0.dds 512x512 tiling 4 sharpness 5 slope 0.2`; CliffN `t_mountain_01_norm_0.dds 512x512 BC1`;
`albedo 29/29 material diffuse(s) decoded; 29 have Repetition/AlphaSharpness` — 9/9 agree. The `<stem>_0.dds` rule
(`SlopeLayers.cs:128-129`, `IslandSceneLoader.cs:621-626`) turns `..._diff.png` into `..._diff_0.dds`.

### 2.5 Formula cross-reference (shipped source `reference/shaders/1800/data/shaders/` vs `Terrain.hlsl`)

| # | quantity | shipped | viewer | verdict |
|---|---|---|---|---|
| 1 | alpha unpack | `functions_terrain_internal.fxh:80-86` `/31.0` | `Terrain.hlsl:435-440` | MATCH |
| 2 | id unpack | `:62-68` | `Terrain.hlsl:428-434` | MATCH |
| 3 | 2×2 coverage | `:147-168` | `Terrain.hlsl:445-465` | MATCH |
| 4 | splat alpha | `functions_terrain.fxh:25-32` `saturate(sharpness*(saturate(a)-1) + (sharpness+1)*coverage)` | `Terrain.hlsl:342-345` | MATCH |
| 5 | UV scale | `terrain_baking.fx:302,317` `PositionWS / repetition`, `.y` negated | `Terrain.hlsl:582-583` | MATCH |
| 6 | per-material grit mask | `functions_terrain_internal.fxh:183-190` `pow(saturate(1 - saturate(abs(gritDirection - N.y)) + slopeThreshold), 16)` | `Terrain.hlsl:537` | MATCH |
| 7 | draw order | `0x141de6f59` then `0x141de70be` | `TerrainMaterialColors.cs:479-483,539` `_orderNoGrit.Concat(_orderGrit)` | MATCH |
| 8 | triplanar weights | `functions_terrain.fxh:37-51` `w = abs(N)`, `AbsPow(w, 16*alphas)`, `w /= sum` | `Terrain.hlsl:358-364` + zero-sum guard (cannot fire on shipped data) | MATCH |
| 9 | grit projection | `#else` branch of `functions_terrain.fxh:410-439` → XZ only; `TRI_PLANAR_TERRAIN_GRIT` defined only by `prop_terrain.fx:9` | `Terrain.hlsl:780` `world.xz` | MATCH |
| 10 | detail texture | `terrain.fxh:33` `// #define DETAIL_TEXTURE_ENABLED` | absent | MATCH |
| 11 | cliff albedo | `terrain.fxh:1264` `sampleCliff = false`; `:1161` lerp commented | `Terrain.hlsl:772` normal only | MATCH |
| 12 | cliff tilt factor | `terrain.fxh:1125-1127` `saturate(lerp(0.5, abs(normalize(vN.xz).y), 4))` ≡ `saturate(4c-1.5)` | `Terrain.hlsl:744-748` | MATCH |
| 13 | cliff UVs | `terrain.fxh:1104-1107` `(-PositionWS.y, PositionWS.z) * cCliffTilingRec` | `Terrain.hlsl:738-739` | MATCH |
| 14 | cliff slope gate | `terrain.fxh:1151-1156` `input.NormalWS.y` | `Terrain.hlsl:766` `geometryNormal.y` | MATCH |
| 15 | grit slope gate | `functions_terrain.fxh:452,467` `normalWS.y` = perturbed normal (`terrain.fxh:1228`) | was `geometryNormal.y` | DEVIATED → fixed §2.6 |
| 16 | cliff weight normalisation | `terrain.fxh:1133-1135` `w /= (w.x + w.y)` | was `w /= length(w)` (`Terrain.hlsl:751-756`) | DEVIATED → fixed §2.6 |
| 17 | arctic spec-on-grit | `terrain.fxh:1268` `AdjustArcticTerrainSpecOnGrit`; `functions_terrain.fxh:662-667` | `Terrain.hlsl:786-795`, gloss pair `0.75/0.8` | MATCH |
| 18 | tundra cliff inversion | `terrain.fxh:1259-1262` `invertCliff = true` under `ENABLE_TUNDRA_SHADING` | none | MATCH as far as source shows — no shipped terrain source defines it (`terrain_arctic.fx` defines only `ENABLE_ARCTIC_SHADING:3`); absent from `TERRAIN-DEFINES-RE.md`, `SHADER-DEFINE-TABLE.md`. OPEN for the compiled effect |

### 2.6 Deviations and fixes (2026-11-11)

1. **Grit gate normal (REAL, fixed).** `terrain.fxh:1228 normalWS = normalize(MUL(normalTS, tangentMtx))`;
   `:1264 BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, ...)`; `functions_terrain.fxh:467
   pow(saturate(normalY + cGritSlope), 16)`. The viewer used `geometryNormal` (`ComposeTerrainMaterials` parameter,
   `Terrain.hlsl:624`, passed at `:1004`, `:1186`). Now `materialNormal.y`. On `colony01_dggj_11`, 1280×720,
   `--distance 30 --pitch 25 --yaw 20 --target 72,2,60 --scene-time 1000 --no-props`: 7,746 / 230,400 sampled pixels
   change (3.36 %), max 354/765, mean 1.18, all in the terrain band (y 90–532).
2. **Cliff dual-planar normalisation (REAL, small, fixed).** Shipped convex `w /= w.x + w.y`; viewer was L2
   (coverage up to 1.41× on a 45° border; the normal is unaffected inside `normalize`). Now `Terrain.hlsl:751-761`
   divides by `weightX + weightZ`: 1 / 230,400 pixels change, max 7/765.
3. **Mirrored patches (documented).** `Dx12Viewer.ShippedTerrainDraw.cs:390-392` fills `cTrnChunkOffsetFlip` with
   `(0,0,1,1)`; `ApplyIslandMirroring` (`terrain.fxh:158-180`) returns the position unchanged for non-mirrored chunks.
   Chunks with non-zero mirror bytes at chunk `+0x08/+0x09` would be placed unmirrored; opt-in path
   (`ISLAND_SHIPPED_TERRAIN=1`) only; population not counted (OPEN).

Doc correction recorded by the cross-reference: the `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` gate is **on** in every
permutation — `terrain.fx:49` includes `../include/terrain.fxh`, which defines it unconditionally at `terrain.fxh:63`
(§C).

---

## 3. Material blocks — compositing rules and port impact

- Format and coverage: §1.2. A texel mixes at most the six materials its block names. IDs are categories — never
  averaged or filtered (CONFIRMED by §1).
- **Compositing order (CONFIRMED: viewer port of `terrain_baking.fx:361-364`, order from the exe):** materials are
  composited sequentially "over" (`value = lerp(value, material, BlendSplat(alpha, coverage, AlphaSharpness))`, a
  material under coverage 0.02 skipped, `terrain_baking.fx:107`) in the material set's splat order:
  `GritEnabled = 0` first, then `GritEnabled = 1` (`0x141de6f50` / `0x141de70be`; `TerrainMaterialColors.SplatOrder`).
  The **set**, not slot or ID number, decides which paints over which, so a port must carry the set and an
  ID-remap table.
- Saturation (deepseek, one island each, not a population claim): 6 distinct IDs in 70.5 % of blocks
  (`moderate_3rdparty06_01`) and 93.8 % (`moderate_dst_02`), never fewer than 5; Anno 117
  `celtic_island_3rdparty_pirate_01` 2.5 %.
- Raster density, from array counts (never from Anno 117's `MaterialMapWidth`, which ships 2,560 against a 320²
  array — `docs/anno117/14-PORT-SCHEMA.md` §8):

| island | extent | `MaterialIDs2` | ID blocks/WS/axis | `MaterialAlphas2` | alpha texels/WS/axis |
|---|---|---:|---:|---:|---:|
| 1800 `moderate_3rdparty06_01` | 4096 × 0.03125 = 128 WS | 16,384 | 1.00 | 65,536 (256²) | 2.00 |
| 1800 `moderate_dst_02` | 128 WS | 16,384 | 1.00 | 65,536 | 2.00 |
| Anno 117 `celtic_island_3rdparty_pirate_01` | 10,240 × 0.03125 = 320 WS | 25,600 | 0.50 | 102,400 (320²) | 1.00 |

  Anno 117 is 2× coarser per axis on both rasters (an earlier "117 alphas finer" compared `MaterialMapWidth` — §C).
  117 → 1800: 1 block → 2×2, no overflow; 1800 → 117: 2×2 near-full blocks → 1, up to 24 materials for 6 slots.
- **Port rule (INFERRED, ours, never the engine's):** keep the 6 materials with the largest summed coverage, alphas
  averaged per material (coverage is linear), renormalised, discarded coverage reported per island; 1800 → 117
  nearest/bilinear per material. The engine/editor's > 6 drop rule is **NOT FOUND**: the only exe write side is
  the serializer (`FileDb_WriteTag`, `0x141dd6ba5`); no builder found (no exhaustive scan). `0x141dd6890` reaches both
  read and write primitives — "direction not established" (AGENTS.md), so "this path reads" stays INFERRED.
- Anno 117 material map (from 117's own shaders via `file_h.db`/`checksum_h.db`, archive 27:
  `functions_terrain_internal.fxh` 11,490 B sha256 `78098e8c…`, `terrain_baking.fx` 74,643 B sha256 `19dc84c1…`;
  exe strings `MaterialIDs2` `0x1455ea718`, `MaterialAlphas2` `0x1455ea6c8` in `inventory-117\strings.tsv`):
  identical 6 × 5-bit bits, stored `R16G16_UINT` recombined `(g << 16) | r` ("works for old R32_UINT textures, too");
  `GetMaterialCoverageBicubic` (C1 continuity for displacement); cut `< 0.001` vs 1800 `< 0.02`; `BlendSplatSmooth`;
  CPU-uploaded `cSplatsBuffer` order (117 rule NOT TRACED); extra `DisplacementFloor/Ceil`, `TSF_DISPLACEMENT_ADD`,
  `TSF_USE_BICUBIC_ALPHA_AND_HEIGHT_SAMPLING`. Data is binary-compatible; density, set, order and displacement are
  not. Details belong in `docs/anno117/` and [`ANNO1800-24-PORT-1800-117.md`](ANNO1800-24-PORT-1800-117.md)
  (`docs/anno117/14-PORT-SCHEMA.md`, `docs/anno1800/engine/ANNO1800-PORT-VALIDATOR-DESIGN.md` rule 7).

---

## 4. The splat bake — `terrain_baking.fx`, the 4-target bake, the driver

### 4.1 Where the bake lives (CONFIRMED, shipped file)

Not in `data\script`, `data\config` or `data\infotips`: `data/shaders/fx/terrain_baking.fx` (42,828 B, archive 1, offset
9,203,522,875, sha256 `732fb197e8c2ec31`), with `include/constants_terrain.fxh` and `include/functions_terrain_internal.fxh`,
read from `<game>\maindata` (extracted to `%TEMP%\opencode\shaders-src\data\shaders\`; 156 extracted `.fx`/`.fxh`, method in
`SHADER-SOURCE-MAP.md` §0 → [`ANNO1800-06-SHADERS-FXO.md`](ANNO1800-06-SHADERS-FXO.md)). The repository holds no extracted
`data` tree (`workspace\` holds only `diagnostics`). The 2026-11-03 dossier named the bake effect `L"l_terrain.fx"`
(`0x145201b40`, UTF-16) — the effect-file literal the bake node loads; the technique list below is `terrain_baking.fx`'s.

Techniques in file order (`terrain_baking.fx:1081-1199`; 13 shaders / 10 techniques in `baking_dump\effect.txt`):

| # | technique | target | topology | layout | shaders |
|---:|---|---|---|---|---|
| 0 | `TerrainBakeSplat` | `RTT_TERRAIN_BAKE` | TriList | `NuggetsVertex` | `vsBaking` → `psBakeSplat` |
| 1 | `TerrainBakeSplatDetailed` | `RTT_TERRAIN_BAKE` | Patch4 | `NuggetsVertex` | `vsBaking` → `hsBaking` → `dsBaking` → `psBakeSplat` |
| 2 | `TerrainBakeGritSplat` | `RTT_TERRAIN_GRIT_BAKE` | TriList | `NuggetsVertex` | `vsBaking` → `psBakeGritSplat` |
| 3 | `TerrainBakeGritSplatDetailed` | `RTT_TERRAIN_GRIT_BAKE` | Patch4 | `NuggetsVertex` | + `hsBaking`/`dsBaking` |
| 4 | `TerrainBakeDecal` | `RTT_TERRAIN_BAKE` | TriStrip | none (no VB) | `vsBakeDecal` → `psBakeDecal` |
| 5 | `TerrainGenerateMip` | `RTT_TERRAIN_BAKE` | TriList | `PostEffectVertex` | `vsGenerateMip` → `psGenerateMip` |
| 6 | `TerrainCompressDiffuse` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=false, convertToYCCpow2=true)` |
| 7 | `TerrainCompressNormal` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=true, convertToYCCpow2=false)` |
| 8 | `TerrainCompressHeight` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC4(float3(1,0,0))` (R only) |
| 9 | `TerrainCompressSpec` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=true, convertToYCCpow2=false)` |

There is **no `psBakeNormal`**: the normal is the fourth target of `psBakeSplat` under `BAKE_NORMAL_MAP`. Techniques 0/1 share
the pixel shader; `hsBaking`/`dsBaking` pass through with all edge factors 1 (`terrain_baking.fx:228-270`). Technique names
are not exe strings (`"TerrainBakeSplat"`: 0 byte hits in `Anno1800.exe`); the exe selects techniques by index.

Exe-side technique indices (2026-11-03 dossier; `FUN_141cdd150` = `CEffectFile::BeginTechnique(idx)` → pass count, stores in
`device+0x128`; `0x141cdd240` `BeginPass(idx, a,b,c,d)` → `device+0x130`): `0x141de7470` issues `*(u8*)(this+0x1c1) != 0`
(0 or 1), `0x141de76a0` issues `(flag != 0) + 2`, `0x141de6d00` issues 4 then `dev->vtbl[0x98](dev,4)`, `RunTechniqueFullscreen`
`0x141d9ef70` issues 5 with `dev->vtbl[0x98](dev,6)`, `0x141de78f0` issues the per-array table `0x14550e9c0 = {6,8,9,7}`
(adjacent `DAT_14550e9b0 = {4,5,6,7}` unused). Read as file order (INFERRED; the exe indexes the technique vector at effect
`+0x58`): 4 = `TerrainBakeDecal` (4-vertex strip), 5 = `TerrainGenerateMip` (6-vertex), `{6,8,9,7}` for Diffuse/Height/Spec/Normal
= `TerrainCompressDiffuse/Height/Spec/Normal` (16×16-thread dispatch = `[numthreads(16,16,1)]`). The flag
`this+0x1c1 = *(*(desc+0x20) + 0x48)` selects Splat vs SplatDetailed; the dossier called it "arctic" — **OPEN** (§C).

### 4.2 Targets and state (CONFIRMED)

Engine strings `RTT_TERRAIN_BAKE`, `RTT_TERRAIN_BAKE_COMPRESS`, `RTT_TERRAIN_GRIT_BAKE` (RTT slots 17/18/19 of the 29-entry
table `0x145f04be0`). `CreateTerrainBakingTargetGroups` `0x141de8af0` (body `141de8af0..141de9a4f`) builds a template at
`[RSP+0x40]`, copies it per target (name `+0x00..0x1f`, descriptor at `+0x20`), registers through `RegisterTextureGroup`
`0x141ebe620` (`param_1[(longlong)param_4 + 0x54]` for `param_4 < 0x1c`; `FUN_141ebe730` clears `param_1 + 0x2a0 + i*8` for
`i < 0x1d` — 29 slots, 0x2a0 = 0x54*8):

```
141de8bd8 MOV dword ptr [RSP + 0x40],0x200 ; width 512    141de8be0 MOV dword ptr [RSP + 0x44],0x200 ; height 512
141de902b CALL 0x141ebe620 ; R9D = 0x11 RTT_TERRAIN_BAKE: "TerrainBakingDiff0" (145201f28) "TerrainBakingHeight0" (145201f10)
                           ;   "TerrainBakingGloss0" (145201fe0) "TerrainBakingNormal0" (145201fc8)
141de936b CALL 0x141ebe620 ; R9D = 0x12 RTT_TERRAIN_GRIT_BAKE: Diff0 / Height0 / Gloss0 (psBakeGritSplat has 3 outputs)
141de99ad MOV  R9D,0x13    ; RTT_TERRAIN_BAKE_COMPRESS: "TerrainBakingCompress" (145202000)
141de93bf MOV qword ptr [RBP + 0x200],RAX ; TerrainBakingDiff1/Height1/Gloss1/Normal1 (145201fb0, 145201f98, 145202030, 145202018)
          via (**(code **)(*DAT_1462bc750 + 0xb0))(...), (*(code *)(*obj)[3])(obj, &names, 0); stored at param_1 + 0x1a8 (private, not RTT_*)
```

**Bake target formats (archived RTT table §5, cross-read through `0x1451f5920`).**
`RTT_TERRAIN_BAKE` (17): s0 `R8G8B8A8_UNORM` (28), s1 `R8_UNORM` (61), s2 `R8G8_UNORM` (49),
s3 `R8G8B8A8_UNORM` (28); 512×512, kind 2 — slice order matches the code's `Diff0`/`Height0`/`Gloss0`/
`Normal0` names (INFERRED from that order). `RTT_TERRAIN_GRIT_BAKE` (18): s0 28, s1 61, s2 49 (three
outputs, no normal). `RTT_TERRAIN_BAKE_COMPRESS` (19): `R16G16B16A16_UINT` (12), 128×128.

`0/1` as double buffer is **INFERRED** (flip code not located). Template: desc `+0x00/+0x04` 512/512, `+0x08/+0x0c/+0x10` 1/1/1
(`141de8b5a`, `141de8b62`, `141de8b6a`), `+0x14` 2 (`141de8b72`), `+0x18` format 6 (`141de8bf5`), `+0x1c` 0 (`141de8b7b`), `+0x20`
flags 0, `+0x24`/`+0x28` 1.0f (`141de8b80`, `141de8b88`), `+0x2c..` zeros (`141de8b35` block); written `0x141de8b35..0x141de8bf5`,
copied `0x141de8e4e..0x141de8eb7`. Reading `{depth=1, arraySize=1, mipLevels=1, dimension=2, format}` is INFERRED (consumer `vt+0x18`
of the `DAT_1462bc750` object is unreachable statically, BSS zero; on false the caller destroys via `vt+0x20` / `vt+0x10(1)`).

| target | `+0x18` | instruction | engine id → DXGI (`0x1451f5920`) |
|---|---|---|---|
| `TerrainBakingDiff0` | 6 (`uStack_2e4 = 0x600000002`) | template | 28 `R8G8B8A8_UNORM` |
| `TerrainBakingHeight0` | `0xb` | `141de8e02 MOV dword ptr [RBP+0xa8],0xb` | 61 `R8_UNORM` |
| `TerrainBakingGloss0` | `0xc` | `141de8ee6 MOV dword ptr [RBP+0x38],0xc` | 49 `R8G8_UNORM` |
| `TerrainBakingNormal0` | 6 | `141de8fae MOV dword ptr [RBP-0x38],0x6` | 28 `R8G8B8A8_UNORM` |
| `TerrainBakingCompress` | `0x1c` | `141de996f MOV dword ptr [RBP-0x38],0x1c`; `141de9967 SHR dword ptr [RBP + -0x50],0x2`, `141de996b SHR dword ptr [RBP + -0x4c],0x2` (128²); `141de9976 OR dword ptr [RBP + -0x30],0x200` (UAV, INFERRED) | 12 `R16G16B16A16_UINT` |

Formats are high-confidence inference (`READER-DDS.md` §3.4 closure `28→0x06→28`, `12→0x1c→12`; `rd3d::CFrameBuffer12::Create
@141d60be0` reads `(&DAT_1451f5920)[*(int *)(lVar3 + 0x14)]` at `141d60dc9`, `141d60fd0`, `141d6119e`): blendable targets required by
`STANDARD_ALPHA_BLEND_STATES`; RGBA8/R8/RG8/RGBA8 match the written channels (gloss `.rg` on the arctic path, `terrain.fxh:1296-1302`);
`functions_terrain.fxh:365-366` "the baked texture format is LDR, not HDR"; staging takes `uint4` (`terrain_baking.fx:953`
`cCompressDstTex[dtID.xy] = uint4(maxInt, minInt, indices[0], indices[1]);`) — 128×128 × 16 B = 262,144 B for one 512² BC target
(payload 131,072 B), reused by all four compress passes. The instruction reading `+0x18` was not located (U2); descriptor `+0x14`
(= 2) and `+0x1c`/`+0x20` meanings OPEN (U6). Grit target same 512² descriptor, grit driver resolution U7 (§4.4).

State (`terrain_baking.fx:1068-1076`, `defines.fxh:258-263`): `sbTerrainSplatBaking` = `CullMode NONE`, `ZEnable FALSE`,
`ZWriteEnable FALSE`, `ColorWriteEnable = 0x7`, `STANDARD_ALPHA_BLEND_STATES` = `AlphaBlendEnable TRUE`, `SrcBlend SRC_ALPHA`,
`DstBlend INV_SRC_ALPHA`, `SrcBlendAlpha INV_DST_ALPHA`, `DstBlendAlpha ONE`. `sbTerrainBaking` (mip/compress) = `CullMode NONE;
ZEnable FALSE` only. **CONFIRMED consequence:** coverage survives only as the RGB blend weight; `cBakedDiffTexArray.a` is never
read; any "read `.a` as coverage" path invents data (including the viewer's former `baked.a > 0.5f` test, `Dx12Viewer.cs:242`).

### 4.3 `psBakeSplat` (CONFIRMED, `terrain_baking.fx:285-369`)

```hlsl
287: uint   materialID  = uint(round(cTrnBakeSplatData.x));
288: float2 matTexCoord = input.PositionWS.xz / cTrnBakeMatTexelSizeWS;
291: matTexCoord = min(matTexCoord, (cTrnIslandSize / cTrnBakeMatTexelSizeWS) - float2(1, 1)); // map is 2^n, should be 2^n+1
293: float coverage = GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize);
295-296: // coverage = AbsPow(coverage, 0.8);  (commented boost)
298: clip(coverage - 0.02);
300: const float bias = -0.5;  302: repetition = cTrnBakeSplatData.y;  303: alphaSharpness = cTrnBakeSplatData.z;
305: float3 normalWS = normalize(input.NormalWS.xyz);
308: if (cTrnBakeDisplacementEnabled) GetHiResPositionNormal(input.PositionWS, normalWS);   // :142-160
315: float3 texCoord = input.PositionWS / repetition;  318: texCoord.y = -texCoord.y;
325: SampleTextures(diff, height, gloss, norm, texCoord, normalWS, bias, normalize(input.NormalWS));
361: float finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness);
363-368: Color0 = (diff.rgb, a); Color1 = (height.rrr, a); Color2 = (gloss.rgb, a); #ifdef BAKE_NORMAL_MAP Color3 = (norm, a)
```

`PSOutBaking` (`terrain_baking.fx:182-191`): `SV_Target(0)` Albedo, `(1)` Height, `(2)` Gloss, `(3)` Normal under `BAKE_NORMAL_MAP`.
The dumped permutation had three outputs (`01_psBakeSplat.asm:188-190` `dcl_output o0..o2`; `mad o2.xyz` gloss at `:401`) —
`BAKE_NORMAL_MAP` off; the four-output form is quoted from source only. `psBakeGritSplat` writes 0–2 and reads the baked normal back
(`cGritBakedNormalTexture`, `terrain_baking.fx:435`); grit alpha = `BlendSplat(diff.a, coverage, alphaSharpness) * gritAlpha`
(`terrain_baking.fx:455`), `GetGritCoverage(normalWS, gritDirection, slopeThreshold)` = `pow(saturate(1.0 -
saturate(abs(gritDirection - normalWS.y)) + slopeThreshold), 16)` (`functions_terrain_internal.fxh:183-190`; per material, e.g.
`GritEnabled 0, GritDirection 1.0, GritSlopeThreshold 0.2` for material 1). Not the runtime set-header gate (§5).

`BlendSplat` (`functions_terrain.fxh:25-32`): `return saturate(sharpness * (saturate(diffuseAlpha) - 1) + (sharpness + 1) *
coverage);` — 1 where coverage = 1, 0 where coverage = 0 and `a < 1`.

`vsBaking` (`terrain_baking.fx:196-216`): `output.PositionPS = float4(texCoord * 2.0 - 1.0, 0.5, 1.0)` (`:206`), `texCoord` from the
packed vertex (`:203-204`, `UNPACK_TEXCOORD_U/V` = `functions_terrain_internal.fxh:9-10`) — a **draw** of the nugget VB in texture
space, not compute (only the BC compressors are compute, `[numthreads(16,16,1)]` at `:723-724` and `:958-959`).

Coverage (`functions_terrain_internal.fxh:107-141`, `:147-168`, `:173-178`): `GetMaterialCoverageInfo` builds bilinear factors from
`fuv = frac(texCoord)` over offsets (0,0),(1,0),(0,1),(1,1), calls `SampleMaterialIDs(uint2(texCoord) + texelOffsets[i], …)` /
`SampleMaterialAlphas` (`:136-137`); `GetCoverageFromInfo` sums `alpha/31 × bilerp` over 6 slots × 4 neighbours — no normalisation,
can exceed 1. Bytecode: `01_psBakeSplat.asm:206-220` (`and 31`, `ubfe 5,5/10/15/20`, `*0.032258` = 1/31); clip `01_psBakeSplat.asm:346-348`.

Triplanar `SampleTextures` (`terrain_baking.fx:77-137`): `texCoordZY = texCoord.zy`, `texCoordXZ = texCoord.xz * float2(1, -1)`,
`texCoordXY = texCoord.xy` (`:81-83`); `SAMPLETEXTURE2D_BIAS(cDiffuseTexture, cAnisoWrapSampler, …, bias)` (`:85-87`);
`TransformTriPlanarNormalMapsToWS(normX, normY, normZ, vertexNormalWS)` (`functions_terrain.fxh:56-91`; `terrain_baking.fx:103-108`,
`:104-136`, `:329-357`); `w = GetTriPlanarWeights(normalWS.xyz, diffX.a, diffY.a, diffZ.a)` (`:131`); blend `:133-136`.
`GetTriPlanarWeights` (`functions_terrain.fxh:37-51`): `w = abs(N)`; `w = AbsPow(w, 16 * float3(diffAlphaX, diffAlphaY, diffAlphaZ))`
("45° border fix"); `w /= (w.x + w.y + w.z)`. `AbsPow(f, e) = pow(abs(f), e)` (`functions.fxh:27-30`). Bytecode
`01_psBakeSplat.asm:388-394` (`:389` `log|N|`, `:391-394` normalise). Repetition is world units (viewer `<Repetition>`,
`TerrainMaterialColors.cs:645`, used `:340`/`:472`). `GetHiResPositionNormal`: `lo = SampleTerrainHeightMap(positionWS)`
(`cTerrainHeightTex`), `hi = UnpackTerrainNodeHeightMap(cHeightPageTex)` (0..1 → `±TERRAIN_COMPACTED_HEIGHT_MAP_RANGE`), `h = lo + hi`,
`normalWS = UnpackTerrainNodeNormalMap(cNormalPageTex)`; page UV `GetNodePageTexCoord(positionOS, cTrnGritNormalParams.xy,
cTrnGritNormalParams.z)` with `cTrnHeightPageUVFactor` / `cTrnHeightPageUVOffset`.

`psGenerateMip` point-samples LOD 0 of `cMipGenDiffuseTexture`, `cMipGenHeightTexture`, `cMipGenGlossTexture`, `cMipGenNormalTexture`
(`terrain_baking.fx:677-691`, `:679-684`) with the shipped `// TODO: Fetch 4 pixels and average them, weighted by diff alpha` — a copy
(the editor's `PSBakeMip` box-filters). Compression (`terrain_baking.fx:765-789`, `:953`, `:1155-1205`, `:1179-1205`): `csCompressBC1`
4×4 block via `TEXELFETCH2D_OFFSET`, min/max, optional least squares, optional YCC (`RGBtoYCC`, luminance in green `ycc.yxz`,
`sqrt(abs(x))*sign(x)`), writes `uint4(maxInt, minInt, indices0, indices1)`; `csCompressBC4` on `dot(channelMask, sample)` writes
`uint4(minInt<<8|maxInt, i0, i1|i2, i3)`. Diffuse YCC BC1, normal/spec HQ BC1, height BC4.

`cbTerrainBaking` (shipped comments): `cTrnBakeSplatData` (x ID, y repetition, z alpha sharpness), `cTrnBakeGritData` (x grit direction,
y slope threshold), `cTrnIslandSize`, `cTrnCompressTexelSize`, `cTrnUnitScale`, `cTrnBakeMatTexelSizeWS`, `cTrnIslandMatrix0/1`,
`cTrnIslandMatrixInv0/1`, `cTrnGritNormalParams`, `cTrnBakeDisplacementEnabled`, `cTrnHeightPageUVFactor`/`Offset`, `cTrnMatIDBlockSize`,
`cTrnDecal*` (node size, world matrix, flags, colour, opacity, gloss, height, icyness, snowness). Decal flags = `TerrainDecalBakeFlags`
(`TerrainTypes.h`): `TDB_BAKE_NORMAL 0x1`, `TDB_BAKE_HEIGHT 0x2`, `TDB_BAKE_ICE_SNOW 0x4`, `TDB_ARCTIC_SHADING_ENABLED 0x8`.

### 4.3a `TerrainBakeDecal` — material fields, flags and bake order (CONFIRMED, 2026-11-28)

`FUN_141de8470` (`CTerrainGroundMaterial::Bind`) is the `TerrainBakeDecal` material binder: it fills one
decal material block from the DECAL's MATERIAL. Field stores (all in `FUN_141de8470`, `stores`):

| block offset | value | `.cfg` field / evidence |
|---|---|---|
| `+0x08` `+0x10` `+0x18` | texture handles | `cModelDiffTex`, `cModelNormalTex`, `cHeightMap` (`FUN_141de8880`; stores `0x141de8728`/`0x141de873b`/`0x141de874e`) |
| `+0x20` `+0x24` `+0x28` | colour rgb | `cDiffuseColor.r/g/b`; the code builds the name `cDiffuseColor` on the stack and looks it up (material param kind 8), else `(1,1,1)`; stores `0x141de86aa`/`0x141de86b2` |
| `+0x2c` | opacity | `cDiffuseOpacity` (`0x145201ba8`; store `0x141de86c4`) |
| `+0x30` | gloss | `cGlossinessFactor` (`0x1451ec9b0`; store `0x141de86d8`) |
| `+0x34` | height | `cHeightFactor` (`0x145201b98`; store `0x141de86ec`) |
| `+0x38` | ice | `cIcyness` (`0x145201b88`; store `0x141de8700`) |
| `+0x3c` | snow | `cSnowness` (`0x145201bf0`; store `0x141de8714`) |
| `+0x40` | flag byte | bit0 `NORMAL_ENABLED` (store `0x141de851a`), bit1 `HEIGHT_MAP_ENABLED` (`0x141de8531`), bit2 `ICE_SNOW_ENABLED` (`0x141de8548`), bit3 `ARCTIC_SHADING_ENABLED` (`0x141de855f`) — exactly `TDB_BAKE_NORMAL 0x1`, `TDB_BAKE_HEIGHT 0x2`, `TDB_BAKE_ICE_SNOW 0x4`, `TDB_ARCTIC_SHADING_ENABLED 0x8` |
| `+0x44` | recognised bit0 | set when the block is filled (`0x141de84f9`) |

The block is the binder's `param_2`; the map entry base is `param_2 - 0x40` (`FUN_141de7e60` calls
`FUN_141de8470(..., puVar12 + 8, ...)`, `0x141de80a1`).

**Collection (`FUN_141de7e60`).** It queries the spatial index `FUN_141d121e0` with the node box at
`+0x208/+0x210/+0x214/+0x21c` and mask `8`, keeps objects whose `+0x30` object type is `3`, dedups by the
`u64` key at object `+0x50`, binds each through `FUN_141de8470`, and appends the recognised entries to the
node list. The caller `FUN_141de6d00` collects twice, `param_2 = 1` then `0` (`0x141de718e`/`0x141de7198`);
the two sets select `manager+0x68` vs `+0x70` (two spatial groups — exact meaning OPEN).

**Bake order (`FUN_141de6d00`).** The 0x120-byte material layers are split by `GritEnabled` at `+0xf0`:

1. `GritEnabled == 0` layers: `0x141de6f59 CMP [RBX+0xf0],R12B` → `FUN_141de7470` per layer.
2. Decals: `FUN_141de7e60(node,1)`, `FUN_141de7e60(node,0)` (`0x141de718e`/`0x141de7198`).
3. `GritEnabled == 1` layers: `0x141de70be CMP [RBX+0xf0],0x1` → `FUN_141de76a0` per layer.
4. `Bake` `FUN_141de8100` (`0x141de739b`) uploads the decal state: `+0x124` node size, `+0x128..+0x164`
   the 16-float world matrix, `+0x168..+0x190` the scalars/flags, and the three textures
   (`param_2[4..6]`) are bound before the technique call.

So the `TerrainBakeDecal` bake runs **after the base (non-grit) material layers and before the grit
layers**, not interleaved with them.

Cross-check, shipped bytes: `data/dlc03/graphics/landscape/terrain/decals/ice_cracks/ice_cracks_04.cfg`
has `NORMAL_ENABLED 1`, `HEIGHT_MAP_ENABLED 1`, `ARCTIC_SHADING_ENABLED 1`, `ICE_SNOW_ENABLED 1`,
`cDiffuseOpacity 0.0`, `cHeightFactor 0.0`, `cIcyness 0.0`, `cSnowness 0.7`; the binder therefore stores
flags `0xf` and opacity `0`, and `decal_terrain.fx:71` uses opacity 0 for the normal-only bake described in
[`ANNO1800-03-CFG-OBJECT-CONFIG.md`](ANNO1800-03-CFG-OBJECT-CONFIG.md) §6.3.

### 4.4 The exe driver

`DAT_1462bc758` = `gpTerrainScene`, set by `TerrainMaterialSingletonCtor` `0x141eb7040` (vtable `0x145206ce0`). `vt[3]` =
`CreateTerrainMaterialGlobalBindings` `0x141eb7590`: pass owner `HeapAllocate(0x228)`, vtable `0x1451fa2b8`, at `owner+0xc8`
(`0x141eb7965 MOV [RSI+0xc8],RDI`; ctor `0x141eb724c MOV [RDI+0xc8],RSI`); then `InitTerrainBakingPass`,
`CreateTerrainBakingTargetGroups`, `CreateTerrainCompressJob(owner+0xd0)`, `FUN_141eba720` (§4.6). `vt[0x11]` = `FUN_141eb8a00`
re-runs `InitTerrainBakingPass` / `FUN_141de9a60` / `CreateTerrainBakingTargetGroups` / `func_0x141eb9e90` / `FUN_141ebab10` /
`FUN_141eba720` on device reset. One global bake node (`*(DAT_1462bc758 + 0xc8)`), size ≥ `0x1B8`; `0x141de6000` =
`memset(this+0x10, 0, 0x188)`.

| address | role (current name; 2026-11-03 name) |
|---|---|
| `0x141da5590` | `CTerrainBakeQueue::RunPending` — pending jobs `queue+0xd0 .. queue+0xd8`, calls `0x141de5840` at `0x141da56e1`; caller unresolved; terrain job queue, no pass id |
| `0x141de5840` | `TerrainBakeNodeChunk` (was `CTerrainBakeNode::BakeAll`) — gates `j->+0x2c & 0x04000000`, `j->+0x10/+0x18/+0x20 != 0`, `IsReady` `0x141de5fc0` (`0x141de58ab`), `DAT_1462bc5e0->vtbl[0x80](0)`, `CheckMaterialsLoaded` `0x141dd67d0`; flag `(j->+0x2c & 0x3c00000) > 0x1bfffff`; sets bit `0x20000000` |
| `0x141de6d00` | `BakeMaterials` (`0x141de5dcc`): `CJob::Wait` `0x141db3080` (`node+0x198`, 7), `dev->vtbl[0x50](dev,0)` ×2, `cMaterialIDTex = island+0x498`, `cMaterialAlphaTex = island+0x4A0`, `ChunkLevels::FindPageTexture` `0x141dcfe00` (`island+0x4C0`), loops of §1.3, `CollectGroundMaterials` `0x141de7e60` (`CTerrainGroundMaterial::Bind` `0x141de8470`), `CJob::Wait(node+0x1A0, 0)`, technique 4 + `BeginPass(p, 0xff, 1, 0, 0)` + `Bake` `0x141de8100` (`0x141de739b`, not virtual; `pass->vtbl[0x38](pass, 1)` per sub-node, `6` before the loop — NOT FOUND) |
| `0x141de7470` | splat one material (`BakeMaterialDiffuse`), indexed draw `dev->vtbl[0xa8](dev, idxCount, 0, baseVertex, 0)` |
| `0x141de76a0` | grit splat (`BakeMaterialGrit`): `cGritBakedNormalTexture = *(*(node+0x198)+0x20)`; cb `+0x10 = m+0xf4`, `+0x14 = m+0xf8` |
| `0x141de6020` | `CTerrainBakeNode::BindMaterial` — 15 textures + `cbTerrainBaking` (`0x145201b62`); one pointer at `0x1451fa2c0`; CPU struct at `param_1+0x18` |
| `0x141e0f100` | `UploadConstants` — **not a dispatch**: 0xFC = 252 B from `node+0x98` (`src+0x88`) into a ring slot (`cb+0x48 + 8*i`, `i` from `*(TLS+0x1560)+0x28` `+0x8`; `thunk_FUN_14f987b60`; `vt+0x48/0x38/0x40/0x50`); twin `0x141e0e8a0` 0xBC B |
| `0x141de7b60` | `CopyTerrainBakeSliceIntoArray` (was `BakeMipLevels`) — per array skip by `DAT_1462bc5e8+0x174/0x175/0x176/0x177`; `BakeMipOne`; `dst = *(DAT_1462bc758 + 0x50 + i*8)`; `slice = *(*(*(node+0x1b8)+0x20) + 0x2c)`; `sub = (dst->+0xb8 & 0x3ff) * slice + level`; barriers `vtbl[0x180]` (`0xc`, `0x15`), `vtbl[0x178]` (`0xd`), flush `vtbl[0x210]`, copy `vtbl[0x150]`; bound `0x141de7cb8 MOVZX EAX,word ptr [RBP+0xb2]` / `0x141de7cbf CMP R15D,EAX` / `0x141de7cc2 JGE` |
| `0x141de78f0` | `BakeMipOne` — `cCompressSrcTex` (`+0x78`) / `cCompressDstTex` (`+0x80`), cb `+0x20 = 1.0f / src->+0x50`, `+0x24` (`DAT_14550d868` = 1.0f), dispatch `vtbl[0xc8](dev, src->+0x20 >> 4, src->+0x24 >> 4)` |
| `0x141d9ef70` | `RunTechniqueFullscreen(obj, effect, 5)` on `DAT_1462bc690`, tail loop `k = 1, 2` after `CJob::Wait(node+0x1A8, 7)` |
| `0x141dd4c40` / `0x141dd3ae0` / `0x141dd53d0` | `CTerrainCompressNode` BindMaterial / `Compress` (from `CHeightPage::Materialize` `0x141dd1b30`) / `DispatchTechnique` — `.ctt` path, → [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md) |
| `0x141de4140` / `0x141def730` | dtors, sizes **0x110** (vptr `0x1451fa2e8`) / **0x2068** (vptr `0x1451fa240`), then `PTR_FUN_1451fbef8` |

Device slots (`dev = *(*(TLS+0x1560)+0x28)`; `+0xd8/+0xe0`, `+0xf0..+0x108` ring): `+0x50` begin, `+0x98` draw n, `+0xa8` indexed,
`+0xc8` dispatch, `+0x150` copy, `+0x178`/`+0x180` barriers, `+0x210` flush; `pass+0x28/+0x30/+0x38`. No per-frame node budget
(`node+0x1E0..+0x1E8`; `for (n = desc[0]; n != desc[1] && (m = n->+0x38) != 0; ++n)`); fence throttling plus `node texel size <= 64.0f`
(`DAT_14550ddac`). Bake-node ctor/vptr NOT FOUND: table `0x1451fa200` mixes code with `"SandDiffuse"` (`0x1452028e0`), `"SandNormal"`,
`"RockDiffuse"`, `"RockNormal"`, `"WeedDiffuse"` (`0x145202930`), `"WeedNormal"` (`…8d0`, `…8c0`, `…8b0`, `…920`), `"Diffuse"`
(`0x145201ff8`, slot 18); slots 26/27 `0x0001000100010000` / `1`; slot 0 `14004ee00`, `[7]` `14566f9a0`, `[14]` `14566f520`, `[15]`
`141def0f0`, `[16]` `141def130`, `[17]` `140068c00`, `[19..21]` `145106430` `145202074` `1450c5780`, `[22]` `14566f6a8`, `[28]`
`14566f680`, `[35]` `145670468`, `[36]` `141ded000`, `[37]` `141d372f0`. `"TerrainBakingComplex"` (`0x145201ff8+8`); `DAT_14550d700` 0.5f.

`cbTerrainBaking` CPU layout (2026-11-03, `bakeNode+0x98`, 0xFC B; shipped names INFERRED except §1.3): `0x00` ← mat+0x80 id;
`0x04`/`0x08` ← mat+0xa8/+0xac = Repetition/AlphaSharpness (CONFIRMED §1.3); `0x10`/`0x14` ← mat+0xf4/+0xf8 grit scalars (INFERRED
`cTrnBakeGritData`); `0x18`/`0x1C` island size X/Z WS truncated (`island+0xa4/+0xa8 * unitScale`); `0x20`/`0x24` 1/srcW,H; `0x28`
unitScale `island+0xb0`; `0x2C` `(island+0xa4*unitScale)/island+0xb4`; `0x30..0x6C` island matrix rows `island+0x44,0x48,0x4c` /
`0x50,0x54,0x58` / `0x5c,0x60,0x64` / `0x68,0x6c,0x70`; `0x70..0x7C` page W/H, scale `(island+0x48 / (levelScale*pageW)) * pageW`, valid
(`FUN_141eb74d0()`); `0x80`/`0x84` `island+0x51c / (2*island+0x528 + island+0x51c)` / `island+0x528 / (…) + 0.5 / (…)` (NOT FOUND);
`0x88` ← `island+0xbc`; `0x8C` ← `+0x220` texel size; `0x90..0xCC` node 4×4 matrix (16 `movss`, `nodeDesc->+0x38` → `+0x60 .. +0x9c`);
`0xD0` `desc[0x0b]`, `0xD4` `desc->qword[7]`, `0xDC` `desc->dword[8]`, `0xE0` world rect `+0x1F8`; `0xE8..0xF8` ← `desc+0x44,0x48,0x4c,
0x50,0x54`. Node: `+0x1B8` job, `+0x1C0` flag, `+0x1C1` technique flag, `+0x1C8` island, `+0x1D0` map, `+0x1E0..0x1E8` descriptors,
`+0x1F8..+0x204` world rect, `+0x208..+0x21C` screen rect, `+0x220` texel size; `cHeightTexture` only if `DAT_1462bc5e8+0x174|+0x176|+0x177`,
`cNormalTexture` only if `+0x175` (flags spec/normal/height/grit INFERRED); `+0x198/+0x1A0` mip-gen descriptors, `+0x1A8` fence, `+0x1B0`.
Island fields `+0xa4`/`+0xa8` cells, `+0xac` cell size, `+0xb0` unit scale, `+0xb4` divisor, `+0x44..0x58` matrix, `+0xbc`;
`+0x51c/+0x520/+0x528/+0x468..0x470` not reached. **Producer HAVE (2026-11-28):** `CTerrainIsland::Init`
`0x141dd5f60` copies the descriptor's first three qwords into the island: `0x141dd5f8d` stores `param_2[0]`
at `+0xa4`, `0x141dd5f98` stores `param_2[1]` at `+0xac` (cell size + unit scale) and `param_2[2]` at
`+0xb4` (divisor). `CTerrainIslandSerializeBinary` (`0x141dd6890`, 1,247 instructions) has 56 stores, none
at those offsets, so the values are the runtime descriptor, not `.a7minfo` fields. The earlier
candidates (`FUN_141da57b0`, `FUN_141de1aa0`, `ProcessSessionCreateTerrain`) are superseded.

Per-island textures in `CTerrainIsland::Init` `0x141dd5f60` (from `0x141c63c20`): `cMaterialIDTex` `island+0x498`
`L"TerrainIsland MaterialIDTex"` (`0x141dda9d0`, `0x145201c40`, fmt `0x15`, `(island+0xb4 / island+0xbc) × (island+0xb8 / island+0xbc)`,
1 mip `desc+0x18 = (… & 0xFFFFFC01) | 1`); `cMaterialAlphaTex` `island+0x4A0` `L"TerrainIsland MaterialAlphaTex"` (`0x141ddab00`,
`0x145201c00`, `(u16)island+0xb4 × island+0xb8`); tint `island+0x4A8` `L"TerrainIsland TintTex"` (`0x145201d08`, `0x21`,
`island+0xc0 × island+0xc4`); grit/slush `island+0x4B0`/`+0x4B8` `L"TerrainIsland GritTex"`/`L"TerrainIsland SlushTex"` (`0x27`);
base `L"IslandBaseTexture"` (`CStreamedTexture::UpdateBaseTextureData` `0x141dd0dc0`, `0x1452017f8`, `0x21`, 8 B/texel,
`desc+0x0c = (island+0x94 << 0x12) | ((island+0x90*4) & 0xffff)`); `L"TerrainVegetateMask"` `session+0x78` (`0x145201668`).
`ByteMap::Resize` `0x141f7a980` (`ceil(w/32)`); 8-byte map `island+0x1F8` (`vector<u64>` `+0x208`, `w = island+0xc0 >> 2`,
`h = island+0xc4 >> 2`). Enum table conflict (`RD3D-DEVICE12.md` §3.7 `0x21`→BC1, `0x27/0x28`→BC4/BC5 vs 8 raw bytes) OPEN. Wrappers
`FUN_141ebca50(mgr, &name, &desc, flags)` vs `FUN_141ebdc40(mgr, &desc, &name, flags)`; `PageTexture::CreateOrReuse` `0x141dd5580`
(`… ^ (… ^ mips) & 0x3FF`).

`CTerrainIsland::CreateBakedTextures` `0x141ddba60` (from `0x141dd5f60`, `0x141c646c0`, `0x141dd7c70`): seven name-resolved arrays
`island+0x680 … +0x6B0` from `island+0x2F8`, `+0x368`, `+0x388`, `+0x3D8`, `+0x3F8`, `+0x448`, `+0x478` (lengths `+0x308`, `+0x378`,
`+0x398`, `+0x3E8`, `+0x408`, `+0x458`, `+0x488`), fallback descriptor (format 0, 2×2, full chain), default `FUN_141ebe0c0`
(`0x80808080`). INFERRED: the set's named layer textures, **not** the `cBaked*TexArray` (§C). Per material (`material+0x84 == 0` =
`Type 0`): arrays `mat+0x100 … +0x118` from `mat+0x00/+0x20/+0x40/+0x60`, 4 mips (`0x18 = (old & 0xFFFFFC04) | 4`), defaults
`PTR_DAT_145f04e58`: `"data/graphics/effects/default_diffuse.png"` (`0x1451f5b20`), `default_height.png` (`0x1451f5c00`),
`default_terrain_spec.png` (`0x1451f5c60`), `default_normal.png` (`0x1451f5ba0`). CTextureDesc (0x20 B): `+0x00` dim `2`; `+0x04`;
`+0x08` format; `+0x0C` `(height<<16) | width`; `+0x10` `0x0001_0000`/`0x0001_0001`; `+0x14` `|= 0x00FFFF00`; `+0x18` bits 0..9 mips
(`&= ~0x3FF`); `+0x1C` bit 0 (`&= 0xF0`; `desc[7] & 1` → `tex+0x9c`).

### 4.5 Order, draws, per-node dispatch

- One draw per material present; for `terra_01.xml` (28 with a `FileName`) ≤ 28 draws per slice. Order = material vector order
  inside each `GritEnabled` loop (`0x141de6f50` / `0x141de70be`); order-dependent by construction (U4 answered: `0x141de7470`).
- **One bake slice = one mesh chunk node** (CONFIRMED by data, `--probe` uvspan, `Probe.cs`): `.tmc` UV spans 0..1 over one node.
  `benchmark_island` WS per UV: L0 1 (512 texel/WS), L1 2 (256), L2 4 (128; `moderate_s_01`'s finest), L3 8 (64), L4 16 (32),
  L5…L7 32…128 (16…4). Quadtree texture cache; a fixed slice per 32 WS would be 16 texel/WS everywhere. Shader agrees
  (`terrain.fxh:910-916`, `chunkSizeFactor = 1 / GetChunkLevelSizeFactor()` `:907`). `NuggetVertexCodec` V fix: `UNPACK_TEXCOORD_V`
  takes `GetColor(..).a`.
- `TERRAIN_BAKED_TEX_SIZE = 512`: engine-injected define, from the effect's `GlobalDefines` (registered at `0x141e09d10`; `effect.txt`);
  `terrain.fxh:916` `texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256.0` = 2. Viewer `GameEngineConstants.TerrainBakedTexSize` declared, unused.

### 4.6 Baked arrays and the slice pool (CONFIRMED, `ghproj_bake`)

`ghproj_bake` (clone of `ghproj_quick`, sha256 `c323fd6b…`, 213,155 functions). The four `cBaked*TexArray` are **`Texture2DArray`**
from `CreateBakedTerrainTexArrays` `0x141eba720` (not `group->vt[0x18]`):

```
FUN_141e0ec20(param_1 + 0x50); *(param_1+0x78) = *(param_1+0x70); lVar13 = 4; iVar6 = FUN_141ebc8b0(&desc); uVar14 += iVar6
0x141eba86e LEA RDX,[desc_i] / 0x141eba875 CALL 0x141ebc8b0 / 0x141eba87a ADD R14D,EAX
0x141eba88c MOV RCX,[0x1462bc5e8] / 0x141eba893 MOV EAX,[RCX+0x164] / 0x141eba89c CVTSI2SS / 0x141eba8a1 MULSS XMM0,[RCX+0xb0] / 0x141eba8a9 CVTTSS2SI RAX,XMM0
0x141eba8ae XOR EDX,EDX / 0x141eba8b0 DIV R14D / 0x141eba8b3 MOV R13D,EAX ; 0x141eba8d0 MOV word ptr [R14 + 0x12],R13W
0x141eba8d8 LEA RDX,[0x14520d8b8] → FUN_141ebdc40(DAT_1462bc750, &desc, name, 0) ; 0x141eba974 MOV [R12+RSI+0x50],RDI (param_1 + -0x1451fa240 + puVar11)
0x141eba749 LEA R12,[R15+0x70] / 0x141eba74d MOV [RBP+0x7f],R12 / 0x141eba751 / 0x141eba755 MOV [R12+0x8],RAX
0x141eba9a0 MOV RDX,[RAX+0x78] / 0x141eba9a4 CMP RDX,[RAX+0x80] / 0x141eba9ad MOV dword ptr [RDX],EBX / 0x141eba9af ADD qword [R12+0x8],0x4
0x141eba9b7..9be FUN_140090df0 (0x141eba9be CALL) / 0x141eba9ca INC EBX / 0x141eba9cf CMP EBX,R13D
0x141eba807 JZ → 0x141eba84f MOV [RSP+0x38],0x21 (i = 0, 3); 0x141eba82c MOV [RSP+0x38],0x27 (i = 1); 0x141eba822 MOV [RSP+0x38],0x21 (i = 2)
```

`FUN_141ebdc40` = `obj = mgr->vt[0xa0]()`, name at `obj+0x60`, `obj->vt[0x78](obj, desc, flags)`. Descriptor `+0x00` 3 (`switch (*param_2)`),
`+0x04` 0 (`if (*(int*)(desc+4) == 2)`), `+0x08` `0x21`/`0x27`, `+0x0c` `width | height<<16`, `+0x10` `0x00010001`, `+0x12` array size,
`+0x14` `0x00ffff00`, `+0x18` mips (`param_2[6] & 0x3ff`), `+0x1c` `| 1`; cost × `(&UNK_1451ebe70)[desc[2]]` × `(u16*)(desc+0x12)`.
Texture2DArray proofs: u16 size in the cost; `slice < *(u16*)(array+0xb2)`; `iVar6 = (*(uint*)(lVar2 + 0xb8) & 0x3ff) * iVar1 + param_3`;
the page destructor bound.

| array | fmt | edge | mips | ratio | bytes/slice |
|---|---|---|---|---|---|
| Diffuse | `0x21` | 512² | 3 | 0.5 (`0x1451ebef4`) | 172,032 |
| Height | `0x27` | 256² | 2 | 0.5 (`0x1451ebf0c`) | 40,960 |
| Spec | `0x21` | 256² | 2 | 0.5 | 40,960 |
| Normal | `0x21` | 512² | 3 | 0.5 | 172,032 |
| | | | | Σ | **425,984** |

(Size per array consistent across sources, no single size-branch instruction; a stale row said Diffuse/Spec 512², Height/Normal 256² — §C.)

`N = trunc(settings+0x164 × settings+0xb0) / Σ`. Constructor defaults (`CEngineSettingsCtor` `0x141c34cd0`, `0x141c34fa2 MOV
[0x1462bc5e8],RDI`): `0x141c34f17 MOV dword [RDI+0x164],0x13600000` = 325,058,560 B (310 MiB; 155 `disp 0x164` stores in `.text`, only
this one on `CEngineSettings`; `0x141c302b9/0x141c30579/0x141c30839` texture object `+0x15c/+0x160`, `0x141c47a95` stack);
`0x141c7210e MOV dword [RCX+0x20],0x3fb33333`, `RCX = RDI+0x90` (`0x141c34deb LEA RCX,[RDI+0x90]`, `0x141c34df2 CALL 0x141c720f0`) =
1.4f (no other writer in 146 functions — INFERRED). 455,081,984 / 425,984 = 1068.3 → **1068**; `454,950,912 B` = 433.9 MiB (175.2 /
41.7 / 41.7 / 175.2). **Live** (`tools/annore/live_state.py`, `audit/LIVE-READ-2026-11-07.md`; RTX 4090, 3840x2160): **N = 763**;
`+0x164` = 209,715,200 (no `0x0C800000` literal: `searchbytes` 0 hits; not in `enginesettings/default.xml` / `extended.xml`; writer NOT
FOUND, `.text1` unscanned); `+0xb0` = 1.55 = tier `TerrainCacheSizeFactor` (1.05 / 1.15 / 1.25 / 1.40 / 1.55); 763.08 → 763.
(`CEngineSettings+0xb0` ≠ `gpTerrainScene+0xb0`.)

`gpTerrainScene`: `+0x50..+0x68` `BakedTerrainTexArrayDiffuse/Height/Spec/Normal` (`L"BakedTerrainTexArray"` `0x14520d8b8` + suffixes
via `0x1451fa290` → `0x145201ff8`, `0x145106430`, `0x145202074`, `0x1450c5780`); `+0x70/+0x78/+0x80` `vector<int>` (ctor
`0x141eb707b XOR ESI,ESI`, `0x141eb7095/99/9d MOV [RDI+0x70/+0x78/+0x80],RSI`); `+0x88`, `+0x98`, `+0x1e0`, `+0x1f0`, `+0x200`, `+0x210`
0x30-byte sentinels (`0x141eb70a4 LEA RBX,[RDI+0x88]`, `0x141eb70d2 LEA RBX,[RDI+0x98]`, `HeapAllocate(0x30)` `{self,self,self,0x101}`);
`+0xa8`/`+0xb0` page-node list (`0x141eb7101 LEA RAX,[RDI+0xa8]`); `+0xc8` owner. Pool `{0 … N-1}` (4,272 B); no other writer
(sweep `0x141eb0000..0x141ee0000`). Pop in `0x141de5840`:

```
141de5c30 MOV RAX,qword ptr [RBX + 0x78] ; 141de5c34 ADD RAX,-0x4 ; 141de5c38 MOV ECX,dword ptr [RAX]
141de5c3a MOV qword ptr [RBX + 0x78],RAX ; 141de5c3e CMP ECX,-0x1 ; 141de5c41 JZ 0x141de5f8e ; 141de5c47 MOV dword ptr [R14 + 0x2c],ECX
```

`R14 = *(node+0x20)` (`READER-CBTERRAINNODE.md` §5); guard `*(int *)(pageset + 0x2c) < 0`; empty pool → `EvictTerrainBakeNode`
`0x141eb9dc0` (`param_1+0xa8`, `[param_1+0xb0] == sentinel`). Return: `FUN_141ddfdd0` (`141ddfdd8 MOV lVar16,[0x1462bc758]`, bound
`(u16)*(diffuseArray + 0xb2)`, `page+0x2c = -1`). Consumer `DrawTerrainNode` `0x141de4da0`: `0x141de53c4 MOV EAX,[RSI+0x2c]` /
`0x141de53c7 MOV [RDI+0x108],EAX` (`cbTerrainNode+0x38`; CB at `pass+0xd0..0x10b`, `0x141de5374`, `0x141de55f5`; 0x3c B upload
`0x141de55ef MOV R8D,0x3c`, `0x141de55fb CALL [RAX+0x48]`, `0x141de5609 MOV EDX,0x3c`, `0x141de5611 CALL [RAX+0x38]`; array at `pass+0x90`).
Global streamed cache shared across islands; page counts 775/2637/2933 (144/775) bound the working set, not N. Group members bound singly
`group+0x08`, `+0x10`, `+0x18`, `+0x20` (last only when `DAT_1462bc5e8+0x175`). Residual INFERRED: `singleton+0x50` = what
`BindTerrainPassResources` `0x141de41e0` finds under `"cBakedDiffTexArray"` (`0x141de4490 LEA RDX,[0x145201eb0]` → `pass+0x90`; order
`pass+0x90/0x98/0xa0/0xa8` vs `scene+0x50/0x58/0x60/0x68`) — one live pointer compare missing; `RESOURCE_DESC` offset INFERRED.

Memory: uncompressed ≈ 4.7 MiB per slice-set × 1068 ≈ 5.0 GiB — not viable. Transient bake set per slice 512² 2.75 MiB, 1024² 11.0 MiB,
2048² 44.0 MiB (albedo 1.00/4.00/16.00, height 0.25/1.00/4.00, gloss 0.50/2.00/8.00, normal 1.00/4.00/16.00); staging 0.25 MiB. Stream
slice → mip → compress → free (2048² × 64 slices = 2.75 GiB transient / 512 MiB resident). The older "resident 0.50 MiB per slice,
full chain 512 → 1" is superseded (§C).

### 4.7 Bake inputs on disk (CONFIRMED, `moderate_3rdparty06_01`)

Baked arrays are **not shipped**. `data/…/<island>/_gamedata/<island>/`: `normalmaps/<level>/<x>x<y>.ctt` 63 (`_CTT` + size + zlib +
FileDB); `meshes/<level>/<x>x<y>.tmc` 26; `tintmaps/<level>/<x>x<y>.dds` 80; `mapimage.{png,dds×3}`, `activemapimage.{png,dds×3}`,
`gamemapimage.{png,dds×3}` 4 each; `<island>.a7m\|rd3d.data`, `<island>.a7m\|gamedata.data`. 89 `.dds` = 80 tint + 9 map mips.
Recipe: `<Material><ID>1</><FileName>…/moderate/m_beach_01.xml</>` → `<DiffuseFileName>…/m_beach_01_diff.psd</>`,
`<HeightFileName>…/m_beach_01_height.psd</>`, `<SpecFileName>…/m_default_spec.psd</>`, `<NormalFileName>…/m_beach_01_norm.psd</>`;
tint applied at draw (`albedo.rgb = saturate(albedo.rgb * tint.rgb)`). 210× `CSession::ProcessResource: Serializing island file...` =
`rd3d::CTerrainIsland::SerializeBinary` (`TerrainIsland.cpp`), not the bake. Leads: `rd3d::CSessionTerrain::CreateVegetateMask`
(`SessionTerrain.cpp`), `rd3d::CRenderInterface::ProcessSessionCreateTerrain` / `ProcessSessionCreateEmptyIsland`.
Chain: B1 grid 4096², material 256² block 2, tint 512², page 512, node 32, cluster 32, unit 0.03125; B2 `Moderate_01` →
`config/engine/ambientsettings/local/Moderate_01.xml`; B3 `terra_01.xml` (profile value, `PROFILE default (no shipped document names it)`);
B4 37; B5 112 slots → `<stem>_0.dds` of the `_0/_1/_2` ladder, 0 missing; B6 withdrawn `27, 28, 29 not declared`; B7 63/63; B8 80/80;
B9 26/26; B10 dds 512×512; B11 99 prop files, 1,848 instances. `Terrain/AllNormalMapLevels/Levels/None/Flags/map` 44+14+4+1 = 63;
`Terrain/TintMapLevels/Levels/None/Flags/map` 59+16+4+1 = 80; `Terrain/Levels/None/HasMeshArray/bits` (LSB-first, row-major) by
`NodesPerMeshCluster` 16+4+1+1+1+1+1+1 = 26. Gates: `audit/ALL-ISLAND-TESTS.md`.

### 4.8 Viewer bake status, port design, GPU mips (design only, 2026-11-07)

`gputime` on `benchmark_island` (Release, RTX 4090): terrain 66–69 ms/frame, 0.43 ms with a constant PS; shadow 23, props 9, rest < 0.5;
same at 320x180 and 1920x1080 (splat 6×6×5 loops + four `CompositeHeightAt` per pixel). Design: bake per node slice on selection (pool,
evict), PS = existing splat moved out of `PSMain`, blend exactly as `sbTerrainSplatBaking` (`RenderTargetWriteMask = RGB`), clear incl.
alpha, record order; surface samples the arrays with the chunk slice/UV, bump from four baked heights (`terrain.fxh:1180-1185`); BC1/BC4
via shipped compressors or a smaller printed N; point-copy mips; per-node LOD (§6.2); no triplanar on the surface; tint after albedo
(`terrain.fxh:1403`, `Dx12Viewer.cs:265`). Acceptance: `gputime` measured under 66 ms, size-class compare (64…768 WS), all-island gate.

Viewer today: `TerrainMaterialMap` / `TerrainMaterialCell.MaterialIds` / `AlphaWeights` (`src/IslandEditor.Core/Data/TerrainMaterialMap.cs`,
`TerrainMaterialCell.cs`); `Dx12Viewer.PSMain` `GetCoverageFromInfo`, `BlendSplat` (CPU `TerrainGroundBlend.BlendSplat`,
`src/IslandEditor.Core/Data/TerrainGroundBlend.cs`; `TerrainMaterialColors.Sample`, `TerrainMaterialColors.cs:435`);
`ParseMaterialParameters` (`TerrainMaterialColors.cs:210`); `materialDiffuseTex.Sample(anisoWrapSampler, …)` (`terrain_baking.fx:82,317-320`;
CPU `SampleImage(surface.Image, MaterialUv(worldXZ, surface.Repetition))`, `TerrainMaterialColors.cs:514`, `:585`, `:601`);
`materialParams.w` splat order; `TerrainGritMap`; `TintColorSettings` (`TintColorSettings.cs`). The former CPU path `w·colour / Σw`
(`TerrainMaterialColors.cs:349` and `:313`) was a normalised average (§C). Printed omissions: no slice/BC/baked height+normal; world-space
normal (material `NormalFileName` triplanar via `TransformTriPlanarNormalMapsToWS` + cliff) vs engine tangent array + TBN + bump
(`terrain.fxh:1093-1228`, `NORMAL_MAP_INTENSITY` not recovered); 2×2 box mips; vertex-colour fallback; `TerrainMaterialColors.Average`
(`MaxSamplesPerTexture` 2^16 viewer budget; engine samples, never averages, `terrain_baking.fx:317-320`); per-node sampling
(`constants_terrain.fxh:48,58-61`); `cliff albedo not composited (psTerrain passes sampleCliff = false, terrain.fxh:1264 - the cliff
layer on terrain is normal-only)`.

GPU mips (viewer speed only): `UploadRgbaArray` (`src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs`) builds mips on CPU
(`BuildAlbedoMipChain` / `BuildNormalMipChain`, `:494-593`). `colony01_l_04_river_01`: normal (descriptor 17) 382/442/202 ms
(mips/writes/copy), height (26) 150/219/96, spec (18) 34/38/44, diffuse (16) 4/3/2. Albedo `(Σ of 4 bytes + 2) / 4` is bit-exact on GPU
with `R8G8B8A8_UINT` views of `R8G8B8A8_TYPELESS` + `ALLOW_UNORDERED_ACCESS` (8×8, `Texture2DArray<uint4>` → `RWTexture2DArray<uint4>`);
normals (`b/255·2−1`, `Vector3.Normalize`, `UnitY` below 1e-12, `EncodeUnit`, `(Σ/4 + 0.5)`) may differ 1 LSB. Phase 1 albedo
(byte-identical on 4 islands, then frames, then 300-island gate, ~0.4 s); phase 2 normals = user decision (~0.8 s). Shipped
`psGenerateMip` point-samples (`terrain_baking.fx:679-684`); the box is the viewer rule.

---

## 5. The surface shader `psTerrain` — per-pixel formula (CONFIRMED against shipped source and compiled bytecode)

Evidence: compiled `%TEMP%\opencode\annore\terrain.fxo` (16 shaders, 247,312 B bytecode) → `terrain_dump\effect.txt`;
`terrain_dump\shaders\06_psTerrain.asm` (41,184 B, full permutation; `01_psTerrain.asm` byte-identical), `02/13/15_psTerrain.asm`
(19,324 B lean: baked diffuse + gloss only, grit only, no cliff/parallax/height/normal arrays, no `cCliffDiffuseTex`),
`12_psTerrainNormalsDepth.asm`; `baking_dump\shaders\01_psBakeSplat.asm`, `05_psBakeGritSplat.asm`; shipped HLSL under
`%TEMP%\opencode\anno-shaders\data\shaders\…` (`fx\terrain.fx`, `fx\terrain_baking.fx`, `fx\terrain_compress.fx`, `include\terrain.fxh`,
`include\functions_terrain.fxh`, `include\functions_terrain_internal.fxh`, `include\constants_terrain.fxh`,
`include\functions_pbr_lighting.fxh`, `include\functions_lighting_base.fxh`, `include\functions_scattering.fxh`); `terra_01.xml` copy
`%TEMP%\opencode\annore\terra_01.xml`; `corpus\named.c`, `renderer.c`. Full-build defines: `DIFFUSE_ENABLED BUMP_ENABLED NORMAL_ENABLED
PARALLAX_ENABLED SELF_SHADOWING_ENABLED TINT_MAP_ENABLED GRIT_ENABLED CAVITY_MAP_ENBLED`, `USE_COMPLEX_LIGHTING`,
`TERRAIN_BAKED_TEX_SIZE = 512` (`## defines`).

### 5.1 Inputs

Vertex outputs (`terrain.fxh:489-518`, producer `:538-623`; `06_psTerrain.asm:382-393`): `v1.xyz` `PositionWS`; `v2.xy`
`NonMirroredPosWS` and `v2.zw` `TexCoord` (same register — swapping them swaps world for texture space); `v3.xz` `PositionOS`; `v4.xyz`
`NormalWS` (vertex normal, overwritten by the page); `v5.xyz` `TangentWS` (shortened on cliffs, `terrain.fxh:568-572`); `v6.xyz`
`BitangentWS` (`terrain.fxh:563`); `v7.xyz` `Extinction`; `v8.xyz` `Inscattering`; `v9.xz` `VtxToCamTS` (`terrain.fxh:589-595`); `v10.xyz`
`VtxToLgtTS` (`terrain.fxh:599`). Per-vertex normal: `terrain.fxh:549-565` (`y` sign = skirt flag).

Constant buffers (`constants_terrain.fxh:22-49`; DXBC `06_psTerrain.asm:12-40`): `cbTerrainRenderParams` (b0 space3, CB8): 0
`cTrnRenderParams` (x normal intensity, y parallax, z self-shadow intensity, w self-shadow length), 16 `cTrnUnitScale`, 32/48
`cTrnIslandMatrix0/1`, 64 `cTrnIslandSize`, 72/76 `cTrnHeightPageUVFactor/Offset`. `cbTerrainNode` (b1 space3, CB9): 0
`cTrnChunkOffsetFlip`, 16 `cTrnNormalPageParams`, 28 `cTrnChunkLevelParams` (bits 0-3 LOD), 32 `cTrnTintPageParams` (w enabled), 48
`cTrnFading`, 56 `cTrnBakedTexArrayIndex` (field layout → [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md)).
`cbPerFrame` (`06_psTerrain.asm:118-129`): `cTerrainSize` @432 (`zw` reciprocal, `functions_terrain.fxh:147`), `cGritTilingRec` @452,
`cGritAlphaSharpness` @456, `cGritSlope` @460, `cCliffTilingRec` @464, `cCliffAlphaSharpness` @468, `cCliffSlope` @472,
`cSlushTilingRec` @476, `cSlushAlphaSharpness` @480, `cSlushSlope` @484, `cTintUVScale` @488. `…TilingRec = 1/…Tiling` is **INFERRED**
(naming + `functions_terrain.fxh:333`, `:497` multiply; writer in the exe not read).

Textures (`06_psTerrain.asm:263-290`): `t0` `cNodeNormalMap`, `t1` `cNodeTintMap`, `t2` `cBakedDiffTexArray`, `t3`
`cBakedHeightTexArray`, `t4` `cBakedNormalTexArray`, `t5` `cBakedSpecTexArray` (`.r` gloss), `t6` `cCliffDiffuseTex`, `t7`
`cCliffNormalTex`, `t12,t13` space1 `cTerrainTintTex`, `cTerrainGritTex` (grit `.r`, cliff `.g`), `t14` `cGritDiffuseTex`, `t18`
`cTerrainHeightTex`, `t15` `cUndiscoveredMask`, `t11,t16,t17,t22` shadow/clouds/SSAO/probe. `cTerrainSlushTex`/`cSlushDiffuseTex` absent.

### 5.2 Formula in execution order (`psTerrain`, `terrain.fxh:839-1732`; asm = `06_psTerrain.asm`)

1. **LOD dither** (`terrain.fxh:841-849`, asm `:396-404`): `frac(v0.x*0.4 - v0.y*0.9)` vs `cTrnFading.x`, sign of `cTrnFading.y`, discard.
2. **Node normal page** (`terrain.fxh:857-886`, asm `:412-425`): `pageUV = (PositionOS.xz / cTrnIslandSize.xy) * cTrnNormalPageParams.z -
   cTrnNormalPageParams.xy`; `UnpackTerrainNodeNormalMap(s) = normalize(s.xzy*2 - 1)` (`functions_terrain.fxh:589-592`); `n.xz *=
   cTrnChunkOffsetFlip.zw`; `IslandDirectionToWS`; `t = saturate(0.2 - dot(nWS, V))`, `lerp(nWS, vertexNormalWS, t)` (FIX_BACKWARD_NORMALS).
3. **TBN** (`terrain.fxh:888-891`, asm `:432-434`, MUL asm `:584-589`).
4. **Parallax** 3 steps (`terrain.fxh:918-936`, asm `:452-464`): `intensity = cTrnRenderParams.y * (1/512) * (1/2^chunkLevel)`,
   `offset += (2h - 1) * VtxToCamTS.xz * intensity`. `texCoordDXY = max(min(ddx,ddy…), 1/512)` (`terrain.fxh:902-912`).
5. **Self-shadow** 6 steps (`terrain.fxh:943-978`, asm `:471-490`): `ray = (u, h0*0.5 + 0.05, v)`, `length = cTrnRenderParams.w *
   texSizeFactor * (1/2^level)`, step `size *= 1.5`, `occ = max(occ, h*0.5 - c.y)`, `selfShadow = 1 - saturate(occ * cTrnRenderParams.z)`.
6. **Albedo** (`terrain.fxh:1056-1083`, asm `:491-505`; `BAKE_YCC_COMPRESSED`/`BAKE_POW2`, `functions_terrain.fxh:8-9`):
   `SAMPLETEXTURE2DARRAY_UPSCALED(cBakedDiffTexArray, cAnisoMirrorSampler, texCoord, cTrnBakedTexArrayIndex)` (`terrain.fxh:1060`,
   `/1078`; `defines.fxh:215`); `ycc.xz = Pow2(2x-1)*sign` (`:1062-1066`), `ycc = ycc.yxz` (`:1068`), `YCCtoRGB`, `max(rgb,0)`,
   `GammaToLinear` = `AbsPow(x,2.2)` (`functions.fxh:107`); asm `r12 = max(r8.y + 0.701*sx, r8.y - 0.172*sr - 0.357*sb, r8.y + 0.886*sr, 0)`.
   One 2D UV (`input.TexCoord.xy`, `:899-900`, from `:582-583`), **no triplanar** (`TRI_PLANAR_MAPPING_IN_FRAME_SHADER` commented,
   `:1191-1195`).
7. **Baked normal + bump** (`terrain.fxh:1090-1187`, asm `:506-507`, `:562-583`): `n_baked = t4*2-1`; four heights at ±`texCoordDXY`
   (`:1172-1187`, `:1180-1183`); `n_bump = normalize(hu1-hu0, hv1-hv0, 1/normalIntensity)`, `normalIntensity = 0.5 * cTrnRenderParams.x *
   texSizeFactor * (1/2^level)` (`= 0.5 * NORMAL_MAP_INTENSITY * texSizeFactor * chunkSizeFactor`); `n_ts = normalize(n_bump.xy +
   n_baked.xy, n_baked.z * n_bump.z)` (asm `:573-583`). Height also used for DS displacement (`:767`); spec `:1246`
   (`float gloss = specSample.r;`). About 7 array samples per pixel.
8. **Cliff normal, dual-planar** (`terrain.fxh:1098-1167`, asm `:511-561`; gate `#if defined(GRIT_ENABLED) &&
   defined(ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP)` `terrain.fxh:1098`, define unconditional at `terrain.fxh:63`): coverage `gritMap.g`
   (asm `:509-511`); `uvX = (-PositionWS.y, PositionWS.z) * cCliffTilingRec`, `uvZ = (PositionWS.x, PositionWS.y) * cCliffTilingRec`
   (`:1104-1107`, `:1104-1139`); `c = |Nz| / sqrt(Nx² + Nz²)`, `l = saturate(4c - 1.5)` (asm `:525-529`); `w = AbsPow(float2(1-l, l), 16 *
   (aX, aZ))`, shipped **convex** `w /= w.x + w.y` (`terrain.fxh:1131-1135`; this source summary once wrote `normalize(...)`, asm
   `:531-537` — the cross-reference §2.6 settled it as convex, §C); `cliffN = normalize(w.x*NX + w.y*NZ)` (asm `:538-542`), `cliffN.z *=
   0.5` (asm `:543-546`); coverage `BlendSplat(aX*w.x + aZ*w.y, cov, cCliffAlphaSharpness)` (asm `:546-549`) × `1 - pow(saturate(N.y +
   cCliffSlope), 16)` (asm `:550-555`, `:1151-1156` vertex normal); `n_baked = normalize(lerp(n_baked, cliffN, cov))` (asm `:556-560`).
   `06_psTerrain.asm:511-561` is cited by the parity source for the same block.
9. **Grit** — `BlendTerrainGrit` (`terrain.fxh:1264`, 9 arguments, `sampleCliff = false`; body `functions_terrain.fxh:316-479`, asm
   `:591-619`, grit pair asm `:607-609`, `:610`): `texCoord = nonMirroredPosWS.xyz * cGritTilingRec` (+ parallax); **XZ only** (`#else`
   branch of `functions_terrain.fxh:410-439`, `:438`); `gritCoverage.x = BlendSplat(gritAlbedo.a, gritMap.r, cGritAlphaSharpness)
   (:450)` × `pow(saturate(N.y + cGritSlope), 16)` (`:452`, `:467`; N = the perturbed normal from `terrain.fxh:1228`); `albedo =
   lerp(albedo, gritAlbedo.rgb, cov)`, `gloss = lerp(gloss, 0, cov)`. The cliff-albedo block of the same function
   (`functions_terrain.fxh:353-402`, XZ at `:359`, tiled with `cGritTilingRec` `:333`, `BlendSplat` `:369`, exponent 16 at `:387`) is
   **not compiled into terrain** (`sampleCliff = false`; albedo lerp `terrain.fxh:1161` commented) — the earlier surface write-up
   listed it as active (§C). Grit is the **flat** layer, cliff the **slope** layer (`terrain.fxh:1260-1262`). Order: cliff then grit
   (`:353` then `:406`; `functions_terrain.fxh:406-475`), both before the tint (`:1264` then `:1393`).
10. **Slush** (`functions_terrain.fxh:488-539`, XZ `:497`, `:514`, `BlendSplat` `:524`, gloss → 0.4, slope term commented): **no call
    site** in any shipped source (only its definition); no tundra effect (`data/shaders/fx/` has `terrain.fx`, `terrain_africa.fx`,
    `terrain_arctic.fx`), `ENABLE_TUNDRA_SHADING` (`terrain.fxh:1259`) never defined; `terrain.fxo` has no `SLUSH_ENABLED`, no
    `cTerrainSlushTex`; `cSlushTilingRec`/`cSlushAlphaSharpness`/`cSlushSlope` `[unused]` (`06_psTerrain.asm:126-128`). The C++
    parses the slush fields (`renderer.c:165770-165775`) and resolves `cSlushDiffuseTex`/`cSlushNormalTex` (`renderer.c:451784-451790`);
    `cSlushNormalTex`/`cSlushHeightTexture` have no consumer. Whether the engine has a slush renderer elsewhere: OPEN.
11. **Tint** (`terrain.fxh:1393-1419`, `:1403`, asm `:591-592`, `:620-646`): `cTrnTintPageParams.w != 0` → `UncompressTintColor(t1)`
    (`ss(2x-1)` on R/B, Y in G) else `t12` at `nonMirroredPosWS.xz * cTerrainSize.zw * cTintUVScale`; `albedo = saturate(albedo * tint)` (§7).
12. **Wetness** (`terrain.fxh:1421-1460`, asm `:647-686`): `lerp(albedo, albedo*0.35, coastMask1)`, `lerp(gloss, 0.65, coastMask2)`,
    `coastMask1 = maskLow1*maskHigh1*beachWaveFac` (`:1441-1450`).
13. **Cavity** (`terrain.fxh:1462-1491`, asm `:687-703`): `sat(4*(nX1.x - nX0.x) + 1) * sat(4*(nZ1.z - nZ0.z) + 1)`, `albedo *=
    lerp(1, cavity, 0.35)`.
14. **Lighting** (`terrain.fxh:1527-1562`, `:1586`, `:1712`, `:1731`): `PbrLighting`, `ApplyUndiscovered`, `Color*Extinction +
    Inscattering` (`functions_scattering.fxh:124-127`, asm `:1208` one `mad`), `CompressLDR` (no-op here, `mov o0.w, 1`). The 0.25 is
    the **specular** normalisation `(PI/4)·INVPI` (`functions_pbr_lighting.fxh:292-333`, `:324`, `:328`, `D_GGX` `:413`;
    `06_psTerrain.asm:1047` `mul r0.x, r0.x, l(0.250000)` → `:1048`, `:1053`; diffuse `:1050-1053`), not a global ×0.25 (§C). Ambient
    `GetAmbientLighting` (`functions_pbr_lighting.fxh:40-77`, `EnvIrradiance` mip 100 `:356-375`); sun `ComputeDirectionalLighting`
    (`functions_lighting_base.fxh:1003-1021`, asm `:1004`, `:1005-1010` light-leak lerp × 0.7); clustered lights asm `:1128-1197`
    (`cLightClusterBuffer`, `cbPointLights`, `cbSpotLights`, `cLightIndexTex`). Lighting detail is owned by
    [`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`](ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md).

`terra_01.xml` evaluated: tilingRec 0.25 (grit, cliff), 0.125 (slush); `sat(N.y+0.20)^16` grit / `1 - sat(N.y+0.15)^16` cliff:
N.y 1.00 → 1.000/0.000; 0.90 (0.48 rad) → 1.000/0.000; 0.85 (0.62) → 1.000/0.000; 0.80 (0.75) → 1.000/0.560; 0.70 (1.02) →
0.185/0.926; 0.60 (1.33) → 0.028/0.990; 0.50 (1.73) → 0.003/0.999; 0.00 → ≈0/1.000. Thresholds at `N.y = 1 - slope`: 0.80 grit (~37°),
0.85 cliff (~32°); in the band grit wins (applied last).

### 5.3 Coverage maps and other normals

`SampleGritMap` / `SampleSlushMap` / `SampleVegetateMask` (`functions_terrain.fxh:174-202`, `:176-179`) read `nonMirroredPosWS.xz *
cTerrainSize.zw`, `cLinearMirrorSampler`. Built from island data: `named.c:317611` `FileDb_WriteTag(param_2,"GritMap2")` →
`FUN_141e27820(param_1 + 0x220, …)`; `named.c:317625` `thunk_FUN_14f9a0f50(param_2,"SlushMap", param_1 + 0x248)`; session textures
`SessionTerrain m_pGritMapTexture` / `m_pSlushMapTexture` (`renderer.c:296910`, `renderer.c:296951`); bound as `cTerrainGritTex` /
`cTerrainSlushTex` (`renderer.c:451760`, `renderer.c:451764`). Shipped on `moderate_3rdparty06_01` (`reference/decoded/…/bundle/rd3d.xml`):
`GritMap2` 64 × 64 blocks × 16 B = 65,536 B → 256 × 256, **BC5_UNORM** (`.r` grit, `.g` cliff; CONFIRMED by coherent decode, island
`Terrain/GritMapWidth/Height` = 256); `SlushMap` 64 × 64 × 8 = 32,768 B (`.r`, unused). `GameProfiles.cs`
`Rd3dBlockMapFormat("GritMap2", 8)`, `("SlushMap", 4)`. Viewer `TerrainGritMap` (`TerrainGritMap.Sample`).

Other normals: session height map `normalize(cross((0,hz-h,0.25),(0.25,hx-h,0)))` (`functions_terrain.fxh:240-249`); pre-Z
`psTerrainNormalsDepth` writes a **face** normal (`terrain.fxh:1760-1763`) — not a shading normal. Node normal page from `.ctt`:
`terrain_compress.fx:290-308` `ComputeNormalMap` (`:734-740`), BC5 `BlockCompressNormalMap` (`:758`), `cNormalScale` (`cbTerrainCompress
+0xA0`, `terrain_compress.fx:14-31`, `:26`) = `256.0f / ((1 << mip) * UnitScale)` (`DAT_14550de70` `0x43800000`, `0x141dd4867 MOVSS
XMM0,[0x14550de70]`, `0x141dd4727/29 MOV EAX,1 / SHL EAX,CL`, `0x141dda52b MOVSS XMM3,[R14+0xb0]`, `0x141dd487a DIVSS`, `0x141dd488e
MOVSS [RSI+0x100]`; 8192 at mip 0) — owned by [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md)
(`readers/READER-CTTPAGE.md`, `island/HEIGHT-PAGE.md`; `CHeightPage::DeserializeCTT 0x141dd11e0`; `HeightMap` FileDB, Downsampled + three
`Deltas`, `ScaleFactor` 2048/1024/512, `QuantBits`; `IslandGeometryAudit`). `IslandSize.xy`: `terrain.fxh:160` `realIslandSize =
cTrnIslandSize.xy - UnitScale`; viewer `GridWidth * UnitScale`. `cTerrainSize` actual values: run-time CB, OPEN.

### 5.4 What the viewer does (`Dx12Viewer.PSMain`)

Coverage `GetMaterialCoverageInfo`/`GetCoverageFromInfo` (`functions_terrain_internal.fxh:54-87,107-141,147-170`) with clip per id;
`BlendSplat`; two splat loops; triplanar (`terrain_baking.fx:77-137,317-320`); grit over the composite gated by `GritMap2.r` and
`pow(saturate(n.y + cGritSlope), 16)` on the material normal (fixed §2.6); cliff **normal only**; tint last. Still missing (printed
`RenderOmission`): baked height array (`terrain.fxh:920-978`, `:1172-1187`), tangent-space baked normal (`terrain_baking.fx:366-368`),
self-shadow / parallax / cavity (`terrain.fxh:943-978`, `:920-936`, `:1462-1491`), slush (`functions_terrain.fxh:488`), node normal page
(`terrain_compress.fx:290-308`; the viewer uses the `.ctt` gradient per vertex). Colour space: engine blends in linear
(`GammaToLinear`, `functions.fxh:107`, `terrain.fxh:1141`, `functions_terrain.fxh:359/438/514`); the viewer works in sRGB end-to-end and
reports it.

```
psTerrain = PbrLighting( albedo = bakedDiffuse(YCC→linear) ← cliff (not in terrain) ← grit ← wetness, cavity, × tint;
  gloss = bakedSpec.r → 0 by grit, 0.65 shoreline; normal = TBN(bakedNormal + height gradient) + dual-planar cliff normal;
  N = node normal page backward-fixed; AO = 1; SelfShadow = 1 - saturate(occ · cTrnRenderParams.z) ) → ×Extinction + Inscattering
```

---

### 5.5 Runtime-side parity recipes (R1–R3, 2026-11-04; match on expressions, not line numbers — `SHADER-SOURCE-MAP.md` §0)

- **R1 (applied): cliff albedo removed.** `BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, parallaxOffset, 0.0, false,
  false/*true*/, invertCliff)` (`include/terrain.fxh:1264`); 8th argument = `sampleCliff` (`include/functions_terrain.fxh:316-327`), so
  `functions_terrain.fxh:353-402` (sample `:359`, lerp `:399`) is not compiled; `terrain.fxh:1161`
  `//albedo.rgb = lerp(albedo.rgb, cliffAlbedo.rgb, cliffCoverage);`. All five `BlendTerrainGrit` call sites in the 156-file corpus pass
  `false` (`SHADER-SOURCE-MAP.md` §1.4/§11.0). Removed: `cliffTex.Sample(tintSampler, input.world.xz * cliffTilingRec)` lerp in
  `PSMain` (~:245-254), `Texture2D cliffTex : register(t2);` (~:106; SRV range ~:1549 6 → 5 optional), the `cliffTilingRec` /
  `cliffSlope` / `cliffSharpness` slots (`SHADER-SOURCE-MAP.md` §8), `Terrain.cs:712` `mesh.Cliff = materials?.Cliff;` (grep first);
  `TerrainMaterialColors.Cliff` stays (bake reads `CliffDiffuseTexture.a` for the dual-planar weights, `terrain.fxh:1120-1131,1149`, and
  `CliffAlphaSharpness`/`CliffSlope`, `terrain.fxh:1149,1154-1158`; `terrain.fxh:1104-1105` cliff normal tiling).
- **R2 (applied): sampler parity.** `SAMPLETEXTURE2DARRAY_UPSCALED` → `SampleBias(cAnisoMirrorSampler, float3(uv, slice), cUpscaleMipBias)`
  (`defines.fxh:215`); `cAnisoMirrorSampler` = `Filter=ANISOTROPIC, Address=MIRROR, MaxAnisotropy=MAX_ANISOTROPY` (`constants.fxh:359`,
  `defines.fxh:236-243`), `MAX_ANISOTROPY 8` (`defines.fxh:38`); `cUpscaleMipBias` (`constants.fxh:146`) **not recovered** → 0 +
  `RenderOmission`. Viewer: no whole-island baked albedo; `Dx12Viewer.CreateAlbedoTexture` builds material arrays sampled with
  `anisoWrapSampler` (s4, `cAnisoWrapSampler`, the bake's sampler; mip bias −0.5: `terrain_baking.fx:300,85-87,397`, `constants.fxh:358`,
  `defines.fxh:38,151,236-243`); `anisoMirrorSampler` (s2) only for `GritMap2`; full mip chains (`ilog2(edge)+1`). The
  `coverageAlpha > 0.0f ? materialAlbedo : input.color` fallback is a viewer marker (`terrain_baking.fx:1073`).
- **R3: A1 applied, A2 open.** A1 = material normal per pixel: `TerrainMaterialColors.Load` (`NormalSlot`, `DecodedNormals`; D3D12 fallback
  for BC7), shipped `TransformTriPlanarNormalMapsToWS` (= `terrain_baking.fx:104-136` + `functions_terrain.fxh:37-91`, `xzy*2-1`), alpha-over
  with the albedo weight (`terrain_baking.fx:329-368`), cliff on top (`terrain.fxh:1162`); run line `normal  n/m material NormalFileName
  map(s) decoded and sampled per pixel`. A2 = tangent-space array + mesh TBN + bump. Shipped order: TBN `terrain.fxh:888-891`
  (`tangentMtx[0..2] = normalize(TangentWS), normalize(BitangentWS), normalize(NormalWS)`); baked normal `:1093`
  (`normalSampleTS.xyz = SAMPLETEXTURE2DARRAY_UPSCALED(cBakedNormalTexArray, cAnisoMirrorSampler, texCoord, slice).rgb * 2 - 1`); cliff in
  tangent space `:1098-1167` (`:1104-1123`, weights `:1125-1136`, `cliffNormal.z *= 0.5` `:1144`, lerp `:1162`); bump `:1172-1187`
  (`cLinearMirrorSampler` taps `:1180-1183`, `bumpSampleTS` `:1185`, `normOffset = texCoordDXY` `:1178`, `:905-912`, `:1175`); combine
  `:1201`; world `:1228`. Baked content = `psBakeSplat` Color3 (`terrain_baking.fx:366-368`, `:349-357`, `SAMPLETEXTURE2D_BIAS(cNormalTexture,
  cAnisoWrapSampler, …, -0.5)`, `terrain_baking.fx:104-108,130-136`, `:364`, `:367`).
  Normal supply chain: the tangent is shipped (`VSInputTerrain` `terrain.fxh:482-487`, `COLOR(2)`), bitangent derived (`terrain.fxh:563`,
  `*= 1 - |B.y|²`, `*= |N.y|` at `:568-572`); `NuggetVertexCodec` decodes it (`NuggetVertex.Tangent`, `:47-49,83,92`), `Terrain.cs:523-528`
  drops it. **No shipped normal page**: 68 `.ctt` under `…/_gamedata/moderate_3rdparty06_01/normalmaps/{0,1,2,3}/`, 63 decoded, root
  `HeightMap` 63/63, 0 `NormalMap` tokens (`normalmaps/0/0x3.ctt` → `Downsampled 66x66` + 3 deltas); the engine generates it with
  `csComputeNormalMap` (`terrain_compress.fx:290-308`, `:297-304`, `:47,306`; `TerrainCompress.NormalTexBC5`; `FUN_141dd4610` writes
  `cNormalScale` at `300968-300972` (`fVar11 = DAT_14550de70 / ((float)(1 << …) * param_4)` → `in_RCX+0x100` = CB `0xa0`), `@300949`;
  `param_4 = driver[+0x58]` stored by `FUN_141dd3e00 @300699` into `in_RCX+0x118` = `cPageSizeIS`) — the formula is unit-free, so
  `Terrain.cs:1014`'s gradient is structurally right (source resolution differs). `FIX_BACKWARD_NORMALS` (`terrain.fxh:867-880`,
  `-dot(globalNormalWS, toCamWS) + 0.2`, `terrain.fxh:860`) needs the mesh normal kept separate. Patch plan: `TerrainMaterialColors.cs`
  bakes TS normal RGBA8 + height R8 (`TerrainAlbedoBake`; bump stays runtime), `TerrainVertex` keeps the tangent (`TANGENT` element; props'
  `RdmMesh.cs` unaffected), `Dx12Viewer.cs` binds t6/t7 and replaces the `input.normal` / `cliffNormalTex.Sample(tintSampler, input.uv *
  materialUvScale)` block with the shipped order (`texCoordDXY = max(min(…), 1.0f / bakedSize)`, `normalIntensity = 0.5f *
  cNormalMapIntensity * (bakedSize / 256.0f)`, `float3 n = normalize(mul(normalTS, tangentMtx))`); t5 is re-pointed, not removed.
  **OPEN prerequisite:** `COLOR` channel order in `NuggetVertexCodec.Unpack` (`:99-106` returns `(byte0, byte1, byte2)`) vs `GetColor` =
  `color.bgra` (`functions.fxh:153-160`, `terrain.fxh:549-550`) depends on the vertex declaration format (not recovered);
  `TerrainVertexAttributeCodec.cs:63-64,99-102` is not corroboration (32-byte `MeshVertex`); masked because `Terrain.cs:1071-1074` replaces
  the normal. Decisive test: decoded vs geometric normal `cross(p1-p0, p2-p0)` mean dot. Viewer `RdmVertex` does not decode TBN.
  **`NORMAL_MAP_INTENSITY` = `cTrnRenderParams.x` (`terrain.fxh:894`) resolved statically:** `DrawTerrainNode` `0x141de4da0` fills the 0x50-byte
  `cbTerrainRenderParams` at `pass+0x30..0x7f`, uploads through `pass+0x18` (`0x141de50bd MOV R8D,0x50`, `0x141de50c6 CALL [RAX+0x48]`,
  `0x141de50d0 MOV EDX,0x50`, `0x141de50d8 CALL [RAX+0x38]`); defaults from `CreateTerrainSettings` `0x141da4cb0` (global `0x1462bc670`):
  `0x141da4d04 [RCX+0x38]=0x41a00000` (20.0), `0x141da4d0b +0x3c=0x40600000` (3.5), `0x141da4d12 +0x40=0x40400000` (3.0), `0x141da4d19
  +0x44=0x3fc00000` (1.5) → `cTrnRenderParams = (global+0x38, 2*global+0x3c, global+0x40, global+0x44)` = **(20.0, 7.0, 3.0, 1.5)**
  (one struct of 14 field stores; earlier four-store scans missed it). Binder `pass+0x18` (`BindTerrainPassResources` `0x141de41e0`);
  `pass+0x28` = `cTerrainVegetateDiffTex`; `RebindTerrainPasses` `0x141da6450`; `.pdata` `0x159b3b178` is a `RUNTIME_FUNCTION` triple, not
  a vtable. (Source statements that it was "not recovered" in §2/§4 of the bake parity note are superseded — §C.)
  `cbTerrainNode` fill (`pass+0xd0..0x10b`): `+0x00..0x0c` `(float)(int8)chunk+0x08`, `chunk+0x09`, flipX `chunk+0x0a & 1`, flipZ `& 2`
  (not `+0x5c/+0x64`); `+0x10..0x18` page offX/offY/size `chunk+0x60/+0x64/+0x5c` (`0x141de5531/5536/553b`); `+0x1c`
  `((chunkData+0x2c >> 22) & 0xf) | (island+0xe4 ? 0x10 : 0)` (`0x141de5339..5355`); `+0x20..0x2c` tint page `chunk+0x8c/+0x90/+0x88` and
  `chunk+0xa0` `vtable[0x10]()` (`0x141de540e..5467`), zero when `island+0xd4 < 2` (`0x141de53f2..5479`); `+0x30/+0x34` fading from
  `ctx+0x80+(3*cellX+cellY)*4`, `ctx+0x98+(3*cellX+cellY)` (`0x141de5305..5336`); `+0x38` slice (`0x141de53c4..53c7`). Viewer constants:
  `TERRAIN_BAKED_TEX_SIZE` (`terrain.fxh:910,916`) — 1024 labelled as viewer density if the viewer bakes 1024²; `chunkSizeFactor`
  (`terrain.fxh:907,1175`) = 1 by construction of the island-wide deviation, stated.
- **Settled (not recipes):** grit split — single composite; the grit RTT feeds the same per-node compress chain and arrays
  (`FUN_141de6d00 @141de7037/141de705c/141de70be/141de70ee`, `FUN_141de76a0 @141de7795/141de779d/141de781d`, `FUN_141de7e60
  @141de7eed/141de7ef3`, `FUN_141de8100 @141de739b`, `terrain_baking.fx:1111-1139,1169-1205`); normals `terrain.fxh:1093,1162,1201,1228,888-891`.
- **Viewer height source (2026-11-06):** near grid and normals from `Terrain/CoarseHeightMap` (`CTerrainIsland::GetHeight` `0x141dd8730`, 2
  texels/WS), not the `.ctt` sum (`HeightPageTerrain.Reconstruct`: not engine behaviour; bands decoded on GPU, `CHeightPage::UploadPages`
  `0x141dd41c0`, `CompressPages` `0x141dd3ae0`; finest step `ScaleFactor / 2^QuantBits` = 0.125 WS on a 0.03125 WS texel → staircase blotches,
  isolated on `moderate_l_01` at 115,20,300). Props and terrain now share heights (up-to-4.7 WS disagreement gone); pages remain for the
  agreement report and islands without `CoarseHeightMap`; printed `RenderOmission  terrain height pages`. `BuildNearGrid` steps `span /
  cells` (old step overshot: 1,545 vertices outside). Height pages → [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md).

---

## 6. Terrain scene groups, chunk LOD and dispatch (CONFIRMED, instruction level; node tree data itself → `ANNO1800-09`)

### 6.1 Insertion and the seven groups

`AddIslandToSceneGroup` `0x141da6940` → `AddTerrainChunkToSceneGroups` `0x141da6b00` (key `*(longlong*)(*(chunk) + 0x10)` = island
terrain object; `TreeMapFindOrInsert` `0x141e04be0` = `std::map::operator[]`; `VectorPushBack` `0x1400831e0`). Map by three tests on
`chunk+0xc`; `lod = node[0x2c] & 0x3c00000`, `bVar12 = lod < 0x1000001 && FUN_141eb74d0() && island[0xe4]`:

| group | map | gate | drawn by |
|---|---|---|---|
| 0 | `gTerrainScene+0x118` | `0x4000`, lod ≤ 6, !bVar12 | TerrainOpaque (technique 0) + TerrainZPre (5) |
| 1 | `+0x128` | `0x4000`, lod ≥ 7 | manual loops (1 / 5) |
| 2 | `+0x138` | `0x4000`, lod ≤ 6, bVar12 | TerrainOpaque (2) + TerrainZPre (6) |
| 3 | `+0x148` | `0x1000`, !(lod < island[0xd8] && bVar12) | TerrainReflection `Submit(3, 7)` |
| 4 | `+0x158` | `0x1000`, lod < island[0xd8] && bVar12 | TerrainReflection manual (8) |
| 5 | `+0x168` | `0x2070`, !bVar12 | TerrainShadow manual (3), per cascade |
| 6 | `+0x178` | `0x2070`, bVar12 | TerrainShadow `Submit(6, 4)` |

Pass registry `FUN_141c389b0`: class 2 "Terrain", 0xb "Terrain (Z Pre-Pass)", 4–7 "Terrain Shadow", 8 "Terrain Reflection"; callback
args `(group, technique index)`; `BeginTerrainTechnique` indexes `techSet+0x58+id*8`; bits `0x10/0x20/0x40/0x2000` = cascade membership.
Writer of `node+0xc`: `CreateTerrainQuadNode` `0x141de21d0` at `0x141de318f` (accept) and `0x141de33c5` (split parent), only caller
`RefreshTerrainQuadTree` `0x141de1e90` (from `RebuildTerrainMeshes` `0x141da5949`); value `EBX` built `0x141de2cef..0x141de2cff`
(`0x141de2cfa MOV EAX,0x4000`, `0x141de2cf6 CMP dword [RSP+0x38],EBX`, `0x141de2cff CMOVNZ EBX,EAX`) — only `0`/`0x4000`. Consumers also
test `0x1000` (`0x141da6737 TEST [R12+0xc],0x5000`, `0x141da6b74 TEST [RBX+0xc],0x5000`) and `0x2070`: **writer OPEN** (an earlier revision
claimed all four masks were written here — §C).

### 6.2 LOD and fade

`AssignTerrainInstanceLodLevels` `0x141da6d90` (groups 2 and 0, from `RebuildTerrainMeshes` `0x141da57b0` at `0x141da5961/0x141da596b`):
`R² = min(Radius², CEngineSettings[0x9c]/[0xbc])`; `R = (view[0x100] << 5) / (FUN_141de3b60() * 2*tan(camera[0x13c]/2))`, 32.0 fallback
(`GetTerrainLodRadius` `0x141eba140`); fade `clamp((R² − d²) / (0.3 R²))` → `inst+0x74`; `SelectTerrainLodByDistance` `0x141e50380`
5-entry ladder `settings+0xd4..0xe4`, clamp `+0x80`, override `+0x84`, 5 = culled, `inst+0x10` bits 3–5 — the **per-cell instance**
level, not the chunk mesh level. 9-slot tables (`+0x50` int, `+0x74` float, `+0x98` byte) indexed `((int8)chunk[8]+1)*3 + chunk[9]`;
deferred `QueueTerrainMeshUpdateJob` `0x141da0e70`.

Chunk mesh level 0..9 = quadtree split in `CreateTerrainQuadNode` (iterative; LIFO of 0x28-byte records at `[tree]+0x30`, count `+0x48`,
loop head `0x141de25c0`: `0x141de25c4 MOV RCX,[R9+0x40] / DEC RCX`, `0x141de25cf`, `0x141de25d5 AND RCX,RAX`, `0x141de25dc MOV RDX,[RAX+RCX*8]`,
`0x141de25e4 MOVUPS`, `0x141de25f9 MOV [R9+0x48],RAX`). Priority P (`0x141de2c80..0x141de2cab`, stored `node+0x10` at `0x141de3195` /
`0x141de33cb`):

```
0x141de2c80 MOVSS XMM1,[0x14550d460] ; 0.001 (0x3a83126f)   0x141de2c88 ADDSS XMM10,XMM10 ; 2 tan(fov/2)
0x141de2c8d MAXSS ; 0x141de2c91 MULSS ; 0x141de2c96 DIVSS ; 0x141de2c9a MOVSS [RSP+0x30],XMM2
0x141de2ca0 CALL 0x141de3b60 ; 0x141de2ca5 ; 0x141de2cab DIVSS XMM6,XMM0 ; P = (error / (2 tan d)) / K
0x141de2caf MOVSS XMM0,[0x14550d868] ; 1.0f  0x141de2cb7 COMISS XMM0,XMM6 ; 0x141de2cba SETNC R15B ; P <= 1.0
```

Error term `((1-w)·cellExtent + w·storedError)` (`0x141de2bdc..0x141de2c56`, `w = 0.5 + 0.5·(1−near)^4`, `0x14550dbec` = 4.0f). Full form
(terrain corpus `terrain_block.c` lines 270-292, 542-560): `S = tree[1] << level`; box `[x-1, x+S+1] × [hMin-1, hMax+1] × [z-1, z+S+1]`
(x,z from chunk index `& 0x7ff` / `>>11`, island-mirrored; hMin/hMax = `(short)` chunk+0x28 / +0x2a); `d` floored at 0.001;
`w = 0.5 + 0.5 * (1 - (1 - |cam+0x3c|)^4)`; `P = ((1 - w) * (hMax - hMin + 2) + w * S) / (d * 2 tan(fov/2)) / K`. `cam+0x3c` was documented as
the near plane; live values -0.707, -0.144, -0.085 make it the view-pitch term (INFERRED, §C).

`K` (`GetTerrainLodPixelScale` `0x141de3b60`): `0x141de3b7f MOV EAX,[gfx+0x18]` (h, `gfx = [0x1462bc5e0]`), `0x141de3b97` `[gfx+0x1c]` (w),
`0x141de3b82 MOVSS XMM1,[settings+0xb0] / MULSS [0x14550e010]` (s × 2304000.0f — `TerrainCacheSizeFactor`, the same field that scales the slice
count at `0x141eba8a1`), `0x141de3ba6 COMISS` / `0x141de3bab DIVSS / SQRTSS` (h *= sqrt(budget/area)), `0x141de3bcc MOVSS XMM0,[0x14550df24]`
1200.0f, `0x141de3bd4` h = max(h, 1200), `0x141de3bdc` `pow(2.0f, settings+0x16c)` (`0x14550da48`), `0x141de3bf1 MOVSS XMM1,[0x14550ded0]`
512.0f, `0x141de3bf9 DIVSS`, `0x141de3c02 MULSS` → `K = 2^bias * 512/h`.

Gates (`node` = 0xb8 record: `+0x00` chunk, `+0x0a` flags, `+0x0c` visibility, `+0x10` P, `+0x58` children; `chunk` = 0x120 record:
`+0x10` island, `+0x18` mesh, `+0x2c` packed cell): `0x141de2fbc`, `0x141de2fce MOV EDX,[RBP-0x78]` floor, `0x141de2fd1 MOVZX ECX,[RSP+0x35]`
bake-eligible, `0x141de2fd6`/`0x141de2fda` drop if own mesh not ready, `0x141de2fe3` level `[R14+0x2c] >> 0x16 & 0xf`, `0x141de2fed` (also
`0x141de2fdd`, `0x141de2fef`) accept at floor, `0x141de2ff1`/`0x141de2ff4` accept P ≤ 1, `0x141de2ff6`/`0x141de2ff9` split if all four children
ready, `0x141de2fff`/`0x141de3001` split if not bake-eligible, `0x141de3007`/`0x141de3009` discard if not main-camera visible. Accept
`0x141de300f..0x141de3215` (`MOV [RDX],R14`, `0x141de3126 AND byte [RDX+0xa],0xf8`, `0x141de3144`, `0x141de318f`, `0x141de3195`). Split
`0x141de322f CMP EAX,EDX` / `0x141de3231 JBE`, `0x141de3237`, parent `0x141de3390..0x141de3401`, pushes four children `0x141de3430..`
(`0x141de2e9f DEC R8D` level−1, `0x141de2e88 LEA R11D,[RBX+RAX*2]`, `0x141de2ea2 LEA R10D,[R14+RAX*2]`, `0x141de2eca LEA RCX,[R8+R8*4]`,
`0x141de2ece [R9+RCX*8+0x18]` row `tree+0x148+level*0x28`, `0x141de2ef0 LEA RDX,[RAX+RAX*2] / SHL RDX,4` stride 0x30); `0x141de370f` = continue.
Flags: `R15B` (`0x141de2cba`); `EBX`; `CL` (`0x141de2cbe CMP ESI,[RBP-0x4]`, `0x141de2cc1 JA`, `0x141de2cc8 BT EDI,0x1a`, `0x141de2cc3`,
`0x141de2cce`: `level <= ceiling` and `chunk+0x2c` bit 26 `0x4000000`); `SIL` (`0x141de2e39 MOV SIL,1`, `0x141de2f37 AND SIL,AL`: children'
`chunk+0x18` → `+0x8` != 0, `byte[+0x8] == 0`); `R12B` (`0x141de2cd3..0x141de2cef`). Bake population = visible bit-26 chunks passing the gates.
Floor `island+0xd8` (`0x141de2237 CALL 0x141eb74d0` `RENDERENGINE_FORCE_LOD_THIS_FRAME`, `0x141de223e`, `0x141de2240 CMP byte [RBX+0xe4],0`,
`0x141de2247`, `0x141de2249 XOR ECX,ECX` forced 0, `0x141de224d MOV ECX,[RBX+0xd8]`, `0x141de2253 MOV EAX,[RBX+0xdc]` ceiling, `0x141de2260`,
`0x141de226a MOV [RBP-0x78],ECX`); `+0xd8/+0xdc/+0xe4` = `MinMeshLevel`, `MaxMeshLevel`, `UsingSplitImageHeightMaps` read by
`CTerrainIsland_ReadRd3dHeader` `0x141c72510` (`READER-RD3D-HEADER.md`). Runtime inputs: camera `[0x1462bc808]+0x10/0x14/0x18`, FOV `+0x13c`,
`+0x3c`, viewport `[0x1462bc5e0]+0x18/+0x1c`, `settings+0xb0`, `settings+0x16c`. `SelectVisibleTerrainChunks` `0x141da64b0` only collects
(budget `settings+0x170`, `scene+0x1d8` bypass). Viewer port inputs: S = level `NodeSizeWS` (rd3d `Terrain/Levels`), hMin/hMax from shipped
heights (chunk shorts not read: `RenderOmission`), camera, FOV, view direction, K from the tier bias and viewport. The 5-entry ladder and
`GetTerrainLodRadius` do not select the chunk level.

### 6.3 Render-message dispatch and technique pass

`ProcessRenderMessage` `0x141c46150` = 310-case switch (`CMP EDX,0x152` / `JMP [0x1451f0d10 + EDX*4]`); opcode-name table `0x1451f0d10`
(case 0x8d `TERRAIN_SET_SHADING_PARAMS`); only direct `gTerrainScene` touch = 0x9b `TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` →
`gTerrainScene+0x1d8 = 1`. Opcode 6 `RENDERENGINE_END_FRAME` → `CRenderInterface_ProcessEndFrame` `0x141c54c40` → `RebuildTerrainMeshes`;
0x81/0x82 `SESSION_CREATE_TERRAIN`/`SESSION_DELETE_TERRAIN` → `FUN_141c63620` / `FUN_141c63880` → `ClearTerrainSceneGroups` `0x141eb9230`; no
create/update-group command. `DrainRenderMessageQueue` `0x141c45f30` calls `ProcessEndFrame` twice. Queue/opcode detail →
[`ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`](ANNO1800-08-LOAD-SEQUENCE-STREAMING.md). Technique pass: `ctx = *(*(GS:[0x58]+0x1560)+0x28)`,
`ctx+0x128` technique group, `ctx+0x130` pass set by `BeginTerrainTechniquePass` `0x141cdd240` (element of `tech+0x30`); `vtbl[0x30]` End
(`EndTerrainTechniquePass`); `vtbl[0x38](0xff)` per-chunk submit at 12 sites (`mov edx,0xff; call [rax+0x38]`), `0xff` meaning **UNKNOWN**.

---

## 7. The tint atlas — encoding, decode, viewer composition (CONFIRMED, bytecode + data)

**Verdict.** A tint page is not an RGB colour map: it is a half-scale, signed-chroma, gamma-encoded gain. Raw RGB multiply produced the
magenta patches. The claim "some tiles are normal-map data" is wrong: every tint page is 512×512 `DXT1`, one mip, 131,200 B (69,658 pages,
`DdsAudit`, `audit/DDS-INVENTORY.md`), R and B pinned at 0.48–0.52 (neutral chroma), G 0.02–0.94.

**Sampling** (`psTerrain` `[01]` of `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo`,
23,212 B, source hash `b5626bfb16d6957d`, `fxc /dumpbin` via `ShaderAudit --dump`): `:212` `cNodeTintMap` t1, `:222` `cTerrainTintTex` t11
(variant `[02]`/13/15: t7); `:350 ne r3.w, cb1[2].w, l(0.000000)` (`cTrnTintPageParams.w != 0`); `:382 mad r3.xy, r3.xyxx, cb1[2].zzzz,
-cb1[2].xyxx` (page UV); `:383 sample_b … t1, s9, cb3[26].z`; `:395 mul r3.xy, r5.xyxx, cb3[30].zwzz` (`uv * cTerrainSize.zw * cTintUVScale.xy`);
`:396 sample_l r5.xyz, r3.xyxx, t11, s5, l(0)`; `:408 movc` selects. `cb1` = `cbTerrainNode` (`cTrnTintPageParams` @32, `.asm:159`), `cb3` =
`cbPerFrame` (`cTerrainSize` @432, `cTintUVScale` @488, `.asm:82`/`:93`). UV source `v2.xy` = island-local XZ in WS from `vsTerrain`
(`00_vsTerrain.asm:256` `dp2 r0.w, r1.xzxx, cb0[2].xyxx`, `:257` `add o2.x`, `:258`, `:260` `add o2.y`), no chunk/page offset.

**Decode** (`:383-394` node, `:396-407` island; identical in all variants: `[02]` 17,104 B hash `6b0f134de431be5c` at `02_psTerrain.asm:341-352`
/ `354-365`, `[13]`/`[15]` differ by the alpha output, `[06]` = `[01]`):

```
:384 mad r9.xyzw, r8.zxzx, 2, -1   :385 mul r9.xyzw, |r9.zwzw|, r9.xyzw     ; signed squares of R and B
:386 mad r3.x, -r9.y, l(0.172000), r8.y   :387 mad r10.y, -r9.z, l(0.357000), r3.x
:388 mad r10.xz, r9.xxwx, l(0.701000, 0.000000, 0.886000, 0.000000), r8.yyyy   :389 max … 0
:390 add r8.xyz, r8.xyzx, r8.xyzx  (×2)   :391-393 log / mul 2.2 / exp   :394 mul_sat r8.xyz, r6.xyzx, r8.xyzx
c.r = max(Y + 0.701*Cb, 0); c.g = max(Y - 0.172*Cr - 0.357*Cb, 0); c.b = max(Y + 0.886*Cr, 0); tint = pow(2c, 2.2); albedo = saturate(baked * tint)
```

Channels: R chroma (feeds output R and G), G **luma** at half scale (0.5 → 1.0), B chroma (feeds B and G), A unused. The coefficients are half the
BT.601 inverse (`1.402 / 1.772 / 0.344136 / 0.714136`) — identification INFERRED, arithmetic CONFIRMED. `(0.5,0.5,0.5)` is the multiplicative
identity. Shader-source form: `UncompressTintColor` (`functions_terrain.fxh:125`, `GammaToLinear(result * 2)`), `terrain.fxh:1393-1419`.

**Data (24-page random sample, seed 7, 6,291,456 texels from `reference/decoded/native-islands/*__interpreted_*.zip`):** mean stored RGB
0.506 / 0.501 / 0.508 → decoded 1.002 → 1.000 (neutral); 9.2 % of texels G < 0.35 = the "magenta" ones; darkest `4\0x1.dds` R=0.484 G=0.032
B=0.484 → raw magenta, decoded 0.063. `|chroma| ≤ 0.03` everywhere: for shipped islands the tint is effectively a greyscale gain in G. The
viewer's old mean `0.506 / 0.457 / 0.506` (`reference/testings/RENDER-IMPROVEMENTS.md:273`, mesh-used tiles) is the same signature; raw multiply
≈ 50 % darkening with a magenta cast.

**In the lighting** (`01_psTerrain.asm:394` / `:407`; `:575` `albedo * cLgtAmbient` (cb3[23], offset 368); `:592` `× (0.3, 0.37, 0.4)` + grit/BRDF;
`:638` `albedo * lightDiffuse` (cb3[24], offset 384)): saturating, darken-only, before lighting. The baked diffuse `cBakedDiffTexArray` (`t14`
in this variant) is decoded with the same YCbCr + `pow(2.2)` block (`01_psTerrain.asm:331-345`) — lead, see §5.2 step 6. The 16 PS SRVs
(`01_psTerrain.asm:204-226`) include no grading LUT; `LUTTexturePath = data/graphics/effects/color_grading/moderate_mr.png` is a later pass.

**Engine side** (`corpus\renderer.c`): `0x141dd5f60` creates `TerrainIsland TintTex` → island `+0x4a8` (`renderer.c:302166`);
`CreateTerrainMaterialGlobalBindings` `0x141eb7590` resolves `cTerrainTintTex` → singleton `+0xf0` once (LEA `0x141eb75d5`, store
`0x141eb75ef`) plus nine other `cTerrain*`/`c*DiffuseTex` globals → `+0xe8..+0x130`, and 1×1 fallbacks; `0x141de41e0` resolves `cNodeTintMap`
→ `+0xb8` (`renderer.c:311636`) and `cbTerrainNode` → `+0x88` (`renderer.c:311714`); node draw falls back to the island texture
(`renderer.c:452676`, `lVar3 = *(long long *)(lVar4 + 0x4a8)`); `0x141dbeeb0` builds `<page folder>/tintmaps/` (`renderer.c:287362`; per §C it
is a **page serializer**, not a loader); `CStreamedTexture::BakeLevels` `0x141dd00d0` (`renderer.c:287364`; per AGENTS.md it is a **writer**
calling `rdsdk__WriteBC1ImageToDDS`); `0x141dce6b0` `SessionTerrain m_pTintTexture` (`renderer.c:296862`). No `psBake*Tint*` found in the effects
examined (not an absence claim; `ShaderAudit --catalog` over 56,832 `.fxo` would settle it).

**Page placement (CONFIRMED, 301/301).** `Terrain/TintMapLevels/Levels/None/Flags` declares `GridWidth / (PageSize · 2^level)` cells per axis on
all 301 islands (`SequenceCore --island-audit`, `tintGridOk` 301/301); a mesh page (`NodesPerMeshCluster · NodeSizeWS(level)`) is exactly 2× a
tint page (`meshPageSpan / pageSpan` = 2). The old `TintAtlas.cs` placed tint page `(level, x, y)` at `x · meshPageSpan(level)` — one tint page
stretched over four, the other three never read (`moderate_3rdparty06_01` atlas mean `(0.506, 0.457, 0.506)` = mean of `tintmaps/2/0x0.dds`
alone). Now each page sits at its own world rectangle (`TerrainMesh.TintSpanByLevel`, `PageSize · 2^level · UnitScale`).

**Viewer atlas.** One whole-island texture at the finest shipped level whose edge fits the D3D12 16384 max 2D edge: level-0 edge = `32 × world
WS` (2048 at 64 WS, 4096 at 128, 6144 at 192, 8192 at 256, 10240 at 320, 12288 at 384); 768 WS uses level 1 (12288×12288; its level 0 would be
24576²). The engine streams per node instead. Decode constants are **read** from shipped `data/shaders/include/functions.fxh`
(`TintColorSettings.Load`: `YCCtoRGB` 1.402/0.344/0.714/1.772, the 0.5 chroma offset, `GammaToLinear` exponent) and the `* 2` scale from
`functions_terrain.fxh:125` (identity + report if absent). `Dx12Viewer.PSMain`: `tintTexture.Sample(tintSampler, input.uv)`, `tintYcc.xz = xz*2-1;
xz *= abs(xz); xz = xz*0.5+0.5`, `YCCtoRGB(tintYcc.yxz)`, `GammaToLinear(result * scale)`, `albedo = saturate(albedo * tint)` (`terrain.fxh:1403`);
skipped (identity) when the atlas did not resolve (presence bit 0). Rules: sample at `input.uv` (island XZ / atlas world, `Terrain.cs:840`), not
`input.uv * materialUvScale`; bilinear-then-decode (engine `s5`, `01_psTerrain.asm:396`), so `TintAtlas` stores encoded texels; the identity is
not 8-bit-representable (`(128,128,128)` → `pow(2 · 128/255, 2.2) = 1.00867`, `127` → `0.99131`), so coverage is carried in alpha (0 = no page →
exactly 1, 255 = drawn; RGB filled with 128); coverage lattice = `atlasWorld / finestShippedSpan`, a page marks exactly its cells, a coarse page is
clipped per cell; run line `tint coverage N/M cell(s) of <span> WS ... (100%)`; `SoftwareRasterizer` applies the same decode and coverage rule.
The viewer saturates in sRGB after lighting order `albedo * tint * shade` — clamp-only difference, not reproduced.

**Fix 2026-11-06:** the `* 2` was parsed from `functions.fxh` only; the regex failed silently, scale fell back to 1 — tint at `(1/2)^2.2 = 0.22`
strength (`moderate_l_01` id 1 diffuse mean `(0.508, 0.491, 0.461)` came out dark olive, eye adaptation pinned at its 2.1 clamp). Now read from
`functions_terrain.fxh` (NOT FOUND printed if missing), log `scale 2`, exposure 1.927; renders of `moderate_l_01` and the seven
`reference/decoded/native-islands` islands match the shipped `gamemapimage`. Test `tests/IslandEditor.Tests/TintColorSettingsTests.cs`.

**Fix 2026-11-14:** coverage was claimed on the atlas's page grid (`atlasPagesX` from `finestTintSpan`; `blocksPerPage = max(1, round(16/32)) = 1`
let one level-0 page claim a whole 32 WS cell; pages past the 24-cell grid dropped). `moderate_c_01` (768 WS, `--no-tint` A/B 1280x720, scene 100):
before L0 found 2189 drawn 576, L1 554/0, L2 140/0, L3 36/0, L4 9/0, L5 4/0, L6 1/0 (576 of 2933 drawn; a column step 0.20 → 2.72, 13.6×); after
L0 2189/2189, L1 13, L2 4, L3 2, `tint coverage 2,304/2,304 cell(s) of 16 WS ... (100%)`, no step above 3.5. `colony03_a03_01` 1875/1875,
`colony01_c_01` 2152/2152. 64..384 WS islands byte-identical (`campaign_moderate_player01_01` `DD769363…`). Placement verified on Anno 117
`celtic_island_medium_01` (L0 143/143, L1 43/43, L2 15/15, L3 4/4; levels are mips of each other, mean |diff| 0.003–0.005 vs 0.024–0.047).
Test `tests/IslandEditor.Tests/TintAtlasCoverageTests.cs` (4x4 DXT1 page, 64 WS island at level 1: old 4 drawn of 16, new 16).

OPEN: which tint texture retail binds (`cTrnTintPageParams.w`, `01_psTerrain.asm:350`; needs a live read, debugger forbidden) — composition is the
same either way, only the source file differs; values of `cTintUVScale` / `cTrnTintPageParams` (no string names; whole-corpus grep empty; the
`cbTerrainNode` fill of §5.5 gives the tint-page fields from `chunk+0x8c/+0x90/+0x88`); why half scale. Reproduce: `RdaConsole.exe read $game $fxo
"$env:TEMP\tint.fxo"`, `ShaderAudit.exe --file … --dump …`, `Select-String … -Pattern "t11|t1\.xyzw|0.701000"` (`reference/testings/RD3D-TEXTURES.md`,
`tools\RdaConsole\README.md`, `tools/SHADER-DECODE.md`).

---

### 7.1 Tint page files on disk and the page path (CONFIRMED, `ghproj_rdr2`)

`FUN_141dd7c70` `0x141dd7c70` (island setup): `page+0x530 = "<path>/normalmaps/"` (`0x141dd7d0d LEA RDX,[0x145201480] "/normalmaps/"`),
`page+0x610 = "<path>/tintmaps/"` (`0x141dd7d71 LEA RDX,[0x145201468] "/tintmaps/"`), `FUN_141ddcd00(page+0x148, path)` mesh pages. Containers
`0x4c0` (normal) / `0x5a0` (tint), `0xe0` apart; base wstring at `+0x70` (size `+0x80`, capacity `+0x88`); `+0x65` format flag (0 → DDS/BC1,
non-zero → `.ctt`: `0x141dd0206 CMP byte ptr [R13+0x65],0x0` in `FUN_141dd00d0`, same byte in `FUN_141dcfb40`); `+0xb8`/`+0xc0` vector of
`0x50`-byte page records (`lVar3 = [+0xc0] - [+0xb8]; /0x50`); `+0xd8` load-throttle tick. Writer `0x141dd00d0` (`0x141dd027a CMP qword ptr
[RBX+0x38],0x0`, `0x141dd02d0 CALL 0x141dd1de0`, `0x141dd0309 CALL 0x141fccaf0` `rdsdk__WriteBC1ImageToDDS`; `0x141dd020d CMP qword ptr
[RBX+0x50],0x0`, `0x141dd0265 CALL 0x141dd2540` `.ctt` writer); reader-side accessor `0x141dcfb40`: DDS → `FUN_141dd1d50(path, ...)`,
`FUN_141ebca50(loader, path, &desc, 0, ...) -> element+0x38`; `.ctt` → `"...x%d.ctt"`, `FUN_141f78490(...) -> element+0x40`. Shipped split
over every package: `**\normalmaps\**` 0 `.dds` / 584 `.ctt`; `**\tintmaps\**` 741 `.dds` / 0 `.ctt`. `FUN_141dbeeb0` and `FUN_141dd00d0` are
**writers** (`rdsdk__CInOutBinary__WriteToFile` / `rdsdk__WriteBC1ImageToDDS`); calling `FUN_141dbeeb0` a "loader" is wrong (§C).

Header written by `rdsdk__WriteBC1ImageToDDS` `0x141fccaf0` (`RBP+0x30`, one 128-byte write `0x141fcceb8 MOV R8D,0x80`, `0x141fccebe`):
`0x141fcce2b` `"DDS "` (`0x20534444`), `0x141fcce32` dwSize `0x7c`, `0x141fcce39` dwFlags `0x83007`, `0x141fcce40`/`0x141fcce43`/`0x141fcce46`
dwHeight = hBlocks·4, `0x141fcce49`/`0x141fcce4b`/`0x141fcce52` dwWidth, `0x141fcce55`/`0x141fcce58`/`0x141fcce60`/`0x141fcce65`/`0x141fcce6c`
dwPitchOrLinearSize = `wBlocks*8` (row pitch 1024, not surface size, though `DDSD_LINEARSIZE` is set), `0x141fcce6f` dwDepth 0, `0x141fcce73`
dwMipMapCount = `param_3` (`0x141fccb0b MOV EDI,R8D`), `0x141fcce76` ddspf.dwSize `0x20`, `0x141fcce7d` `DDPF_FOURCC`, `0x141fcce87` `"DXT1"`
(`0x31545844`), `0x141fcce91` `dwCaps=0x04001000` (`DDSCAPS_TEXTURE` `0x1000` + engine bit `0x04000000`). dwFlags `0x00083007` includes the
undocumented `0x2000`. Payload: per descriptor (`0x28` B: `+0x00` wBlocks, `+0x04` hBlocks, `+0x08` sizeBytes/8, `+0x10` data) back-to-back; mip
count = `(end - begin) / 0x28` (`0x141dd02df..0x141dd02fa`, `0x141dd02e2 MOV RAX,0x6666666666666667` / `IMUL RCX` / `SAR RDX,0x4`, passed at
`0x141dd02ff`). Shipped: **741** tint `.dds` under `packages\**\tintmaps\`, 1 distinct header, every file 131 200 bytes (= 128 + 512·512/2;
payload 131 072). No conversion anywhere (`FUN_141dd00d0` / `rdsdk__WriteBC1ImageToDDS` / `FUN_141db9090`): raw BC1 in, `"DXT1"` → enum `0x21`.
Viewer rules: plain BC1 DDS, no DX10 header, no per-mip padding, do not trust `dwPitchOrLinearSize` or derive from `dwCaps`.

DDS parser `FUN_141db9090` `0x141db9090` (vtable `0x1451fa970` slot `+0x70`, `0x1451fa9e0 -> 0x141db9090`; tail call slot `+0x80`,
`0x1451fa9f0 -> 0x141db9af0`; 0 direct callers, data refs `0x1451f2098`, `0x1451f4468`, `0x1451fa9e0`, `0x159b39aec`): `"DXT1"` `0x31545844` →
`0x21`, `"DXT3"` `0x33545844` → `0x23`, `"DXT5"` `0x35545844` → `0x25`, `"BC4U"` `0x55344342` → `0x27`, `"BC5U"` `0x55354342` → `0x28`, `"DX10"`
`0x30315844` → `dxgiFormat` sub-switch; uncompressed `0x41`/32 → 6, `0x40`/32 → 5, `0x40`/24 → `0xd`, 8-bit → `0xb`; kind table `0x1451ec120`;
`+0x24` mip bits `uVar9 ^ ((mip ^ uVar9) & 0x3ff)`, `+0x28` = `*(uint*)(param_2+5) = *(uint*)(param_1+0x9c)`. Full format tables, jump table
`0x141db93c8..` and the second reader set `rdsdk::CImageInfos::GetInfo` `0x141fcdc60` / `0x141fcd480` (`RDSdk\PictureLoader\ImageFunctions.cpp`,
UNVERIFIED) → [`ANNO1800-05-TEXTURES-DDS-PNG.md`](ANNO1800-05-TEXTURES-DDS-PNG.md) (`readers/READER-DDS.md`). Texture creation:
`0x141dcfb40` → `0x141dd1d50` (`L"%ls%d/%d%s%d%s"`, `.dds`/`.ctt`) → `0x141ebca50` (callees incl. `VFS_Exists`, `0x141ec11f0`, `0x141e37a40`);
D3D12 via `rd3d::CCommandContext12::CreateTexture` `0x141d3f8c0` (`RSP+0x80` `{1, 0, 1, 1}`, `(**(code **)(**(longlong **)(DAT_1462bc600 + 0x1f8)
+ 0xd8))(...)` at `0x141d3f9xx`). The hop `0x141ebca50 → 0x141db9090` is INFERRED (tried `callers --depth 2/3`, `xref`, `callees --depth 2`,
`ptrstr 0x1451fa970`). Normal path for contrast: `.ctt` `"_CTT"` (`0x5454435f`), `FUN_141dcf910` `0x141dcf910` (`FUN_140166520` inflate,
`FUN_141dd11e0` decode). Population: 3 942 shipped `.dds` — `DX10`×2 255 (all `dxgiFormat` 98), `DXT1`×1 310, `BC4U`×367, `DXT5`×5,
uncompressed×5. Absence scan: `"DDS "` 8 hits, `"DXT1"` 3, `"DXT5"` 2, `"DX10"` 6, `".dds"` 1, `".ctt"` 0, `"Resource File V2.2"` 1 over 272 536
functions.

The `.a7m` container half of `READER-CONTAINER-AND-TINT.md` (§0–§6, §8 rows 1–5, §9 bullets 1–4, §10 items 2–4, §11 rows 1, 5) is the RDA
reader; it is carried in [`ANNO1800-01-CONTAINERS-FILEDB.md`](ANNO1800-01-CONTAINERS-FILEDB.md) §2.8 (DXGI table in `ANNO1800-05` §2.4); its tokens are listed in §N, not restated.

---

## 8. Running the shipped terrain effects (`ISLAND_SHIPPED_TERRAIN=1`, opt-in, 2026-11-09)

**Effect by `ShaderType` (CONFIRMED, two methods).** `FUN_141da4f80` → `FUN_141da5990(this, i)` (`AGENT-MATSHADER.md`) builds three effects
from `0x1451f56f0`: `0x1451f56f0 → 0x1451f5d18 "data/shaders/fx/terrain.fx"`, `0x1451f56f8 → 0x1451f5d50 "data/shaders/fx/terrain_arctic.fx"`,
`0x1451f5700 → 0x1451f5cc0 "data/shaders/fx/terrain_africa.fx"`; `FUN_141de4da0` draws `*(DAT_1462bc670 + 0x188 + 8 * *(int*)(island + 0x2f0))`,
`island+0x2f0` = `ShaderType`. Data: `arctic_01.xml` `ShaderType 1`, `colony02_01.xml` (Enbesa) `ShaderType 2`, temperate 0 — so the hand
`Terrain.hlsl` draws Arctic **and** Enbesa with the wrong effect. `terrain_arctic.fx` (`#define ENABLE_ARCTIC_SHADING`) gives spec R/G ice/snow
meaning (`terrain.fxh:1296-1301`), `GetArcticTerrainGloss` (`functions_terrain.fxh:671`: snow 0.75, ice 0.8), parallax ice sub-surface (`:1304`),
SSS (`:1565`), no wet shore (`:1421`); `terrain_africa.fx` adds `cTerrainVegetateDiffTex`. Arctic data: `SubSurfaceTexture
data\dlc03\graphics\landscape\terrain\arctic\p_refraction_01.psd`, `SubSurfaceTiling 6`, `SubSurfaceDistortion 0.8`, `SubSurfaceDepth 0.2` →
`cSubSurfaceTiling@20 / cSubSurfaceDistortion@24 / cSubSurfaceDepth@28` of `cbTerrainRenderParams`, texture `cTerrainSubSurfaceTex` (t8); names
are exe strings `0x1451f61b8..0x1451f6238`.

**Pipelines:** `ISLAND_SHIPPED_PSO="terrain_arctic;TerrainDefault;0;C4u_C4c_C4c"` (16-byte nugget vertex, `terrain.fxh:482-487`): 144/144 DX12
variants create (288 files); `TerrainDefaultSimple` 0/144 — `d3d12:690`, PS reads `b0 space0` `cbPerContext` (`cViewport`, `cRenderPassHints`)
outside the `.fxo` root parameters (OPEN; also its layer-1 selection rule is not traced). Axes: `{DIFFUSE TINT GRIT}` ⊂ `{+NORMAL CAVITY}` ⊂
`{+BUMP PARALLAX SELF_SHADOWING}` × `AA_SAMPLES 2/4/8` × GI / `DISABLE_GLOBAL_ILLUMINATION` / `+DISABLE_CLUSTERED_SHADING +DISABLE_LSAO_SAMPLING`;
live = `…_1ab380a7c326740119d9ac349a6adaf1.fxo`. RDEF (`ISLAND_SHIPPED_PSO_DUMP`): VS reads only CBs (`cbPerFrame`, `cbCamera`, `cbScattering`,
`cbTerrainRenderParams`, `cbTerrainNode`); PS t0/t1 node maps, t2..t5 baked arrays, t6/t7 cliff, t8 sub-surface, space1 t0..t25 + b0..b5 scene
set, space3 t0 `cLightClusterBuffer`, b0/b1 space3 `cbTerrainRenderParams` (80 B), `cbTerrainNode` (64 B).

**Step 1 (diagnostic `ISLAND_SHIPPED_DIAG=bake`, `Rendering/Dx12Viewer.ShippedTerrainBake.cs`):** shipped `TerrainBakeSplat`
(`…_f0721d3b72a7a15b039482d556f23f9f.fxo`, `BAKE_HEIGHT_MAP BAKE_NORMAL_MAP`) into the four targets, PNG to `%TEMP%\IslandEditor\shipped-bake\`.
Reader fixes: `FxoEffect` lost exactly-8-character `0x8001` names (`vsBaking`, `hsBaking`, `dsBaking`) — record is `{u32 length, 0x8001, text}`
(369/369), 0 → 144/144 pipelines; `ShippedPipelines.Pipeline` now applies `ColorWriteEnable` and blend ops. Inputs: raw `.tmc` chunk bytes
(`TerrainMesh.RawChunks`), one draw per material, `cbTerrainBaking` from the island, R32_UINT id/alpha textures, material maps with 4 mips, engine
defaults `PTR_DAT_145f04e58`. `colony03_3rdparty09_01` (28 materials), 4 L2 nodes, 112 draws, debug layer clean: targets 85–100 % written; alpha
0 (mask 0x7); normal mean (0.49..0.50, 0.49..0.50, 0.98..1.0) = tangent space; gloss R (ice) 0..0.18, G (snow) 0.80..0.86. Material draw order
used = ascending ID (not traced to the engine's vector order — OPEN).

**Step 1b (live pass `terrain-bake-shipped`, `Rendering/Dx12Viewer.ShippedTerrainBakeLive.cs`):** `TerrainNodeSelection` (the
`CreateTerrainQuadNode` rule) + `TerrainBakePool`; `ISLAND_SHIPPED_DIAG=livedump`. Uncompressed slices: trunc(209,715,200 × 1.55) / 2,883,584 =
**112** (`RO-SHIPPED-BAKE-LIVE`). Coarse levels: `TerrainBuilder.RecordCoarseRawChunks` keeps coarser chunks (+542 `colony03_3rdparty09_01`, +56
`moderate_d_01`, +1,941 `colony01_l_01`; `RO-SHIPPED-BAKE-COARSE`). 31 / 37 / 25 nodes baked in frame 1; 6 / 21 / 0 without chunk = sea; L2–L6
slices 78–100 % written; pass on vs off 0 of 921,600 pixels differ (1280×720); 3 / 4 / 10 chunks collide on a node key (printed).

**Steps 2–4 (`Rendering/Dx12Viewer.ShippedTerrainDraw.cs`):** `terrain` (`moderate_d_01`), `terrain_arctic` (`colony03_3rdparty09_01`),
`terrain_africa` (`colony02_d_01`) draw, debug layer clean (only `d3d12:679`). Two passes: `TerrainNormalsDepth` then `TerrainDefault` with depth
EQUAL (`sbTerrain`, `terrain.fxh:1984-1990`). Compression (`Dx12Viewer.ShippedTerrainCompress.cs`): shipped compress kernels into
`RF_R16G16B16A16_UINT` then BC1/BC4 slices — required because `BAKE_YCC_COMPRESSED`/`BAKE_POW2` (`functions_terrain.fxh:8-9`) make psTerrain
decode YCC (`terrain.fxh:1058-1075`; uncompressed RGB rendered purple/green). First 620 slices (`/ 524,288 B`); then `TerrainGenerateMip` (point
copy, `terrain_baking.fx:677-692`) filled levels 1–2 and the arrays got the engine layout → **425,984 B / 763 slices** (checked on `moderate_d_01`,
`colony03_3rdparty09_01`, `colony02_d_01`; `RO-SHIPPED-BAKE-MIPTARGET` where the engine keeps levels before compression). `FxoDocument` exposes
`SourceHash`; `FxoDocument.ByteCode(pass, stage)` resolves two same-named `csCompressBC1` blobs. Bugs fixed: `cbTerrainNode` written through the plant
layout; `cSSAOOffset` 0 → 1 (`functions_lighting_base.fxh:834`, the engine's off switch); `cProjDesc` unset. Data: `cTrnRenderParams` (20, 7, 3,
1.5); `VegetateDiffuseTexture` for africa; node normal map = one island texture at page density from the height pages (6144² for 192 WS); format ids
(`ANNO1800-RENDER-FORMAT-IDS.md`). Result: moderate and Enbesa match the game's look; Arctic too bright in both renderers (ambient `dlc03_02` in game
vs `dlc03_01` in viewer — lighting input, INFERRED); one flat grey rectangle unexplained (OPEN). Still `RenderOmission`: no stencil, global tint
instead of `cNodeTintMap`, no LOD cross-fade, zero `cbOceanFFT`/`cbWater`, null wave/water-info/vegetate maps, shadow/reflection still viewer
terrain, grit splat and decal bake not run, `TerrainDefaultSimple` not built. The original plan's "one slice per ground material
(`cTrnBakedTexArrayIndex = groundMaterial+0x2c`)" is wrong (one slice per node, §4.6 — §C).

---

## 9. Engine node textures vs the viewer (2026-11-11, RenderDoc capture `anno1800_frame100367.rdc`)

Source: capture `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\anno1800_frame100367.rdc` (2.48 GB; `...\anno1800_frame100367.rdc.draws.jsonl`),
388 `.dds` dumped by `named_dump.py` into `...\work\captures\node-dump-388\` (54.8 MB; `dump.log`; inventory `node-textures-388.csv`
`rid,name,w,h,array,mips,format,bytes,dds,stages`; `node-map.csv` `rid,name,events,distinct_node_sigs,node`; scripts `join.py`, `inventory388.py`,
`nodemap.py`, `nodecheck.py` / `nodecheck2.py`, `nodestats.py` / `hstats.py`; original `%TEMP%\claude\e48cb0228cc931aa\...\scratchpad\node\` temporary).
`renderdoccmd replay ... named_dump.py` (`RD_CAPTURE=<.rdc> RD_OUT=<dir>`); join against `draws.jsonl` (`stages.<stage>.resources`): 388/388 attributed
twice independently.

| node texture | engine (measured) | shipped? | class |
|---|---|---|---|
| `cNodeHeightMap` | 58 × 528² `R8_UNORM`, 4 mips | `.ctt` pages exist, but the content is **not** those grids | undetermined — producer not identified |
| `cNodeNormalMap` | 123 × 512² `BC1_UNORM`, 1 mip | derived (`csComputeNormalMap` from the height page) | diff not run |
| `cNodeTintMap` | 149 × 512² `BC1_UNORM`, 1 mip | partly (tint pages) | diff not run; 14 nodes carry 2–4 tint pages |
| `cNodeGranularityMap` | 58 × 66² `R8_UNORM`, 1 mip | **no** | **class 9, engine-generated** |

Absence proof (CONFIRMED, byte scan of `moderate_l_01` `rd3d.data`, 11,044,512 B, Latin-1): `Granular` 0, `NodeHeightMap` 0, controls `GritMap2` 1,
`SlushMap` 1, `TintsMap` 1, `CoarseHeightMap` 1. No reader to write; the texture bound at `CTerrainNodeMaterial +0xc8`
(`reference/testings/RD3D-TERRAIN.md:671`) is generated at run time; consumer `USE_GRANULARITY_MAP` in `terrain.fxh`; generator NOT FOUND (do not
fabricate). 66×66 = the `.ctt` height grid (584/584 pages), one value per height-grid point — does not identify the formula. Granularity: 33 distinct
bytes `0, 3, 5, 9, 13, 18, 23, 29, 35, 41, 48, 55, 62, 69, 77, 85, 94, 102, 111, 121, 130, 140, 149, 159, 170, 180, 191, 202, 213, 224, 236, 248, 255`;
page means 5.85 … 174.0; 37.4 % zeros. Height mip 0: per-page mean 0.483 … 0.490 of 255 (median 0.485), min 0 on all, max 138 … 255, union 0…255 with
3.0 % zeros.

Height diff (viewer `IslandViewer <game> <island> --dump-height-pages <dir>`, `src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Dump.cs`: `<level>_<x>x<y>.r8`
528² `round(clamp01(csSynthesize height) · 255)`, `.band<n>` (528², 264², 132²), `.base.u16` (66² × u16), `pages.csv`; six islands with 58 pages each,
exit 0, 0 out-of-range; dumps in `node-dump-388\viewer-pages\`): bytes equal 0 of 58 on every level; 66² cosine mip0↔band0 +0.44, mip1↔band1 +0.33,
mip2↔band2 +0.16, mip3↔base.hi +0.84; cos(mip3, box₈(mip0)) mean +0.22 (0.11…0.30) — the engine mips are four different levels (528/264/132/66), not a
`GenerateMips` chain; viewer absolute 8-bit 1…16 distinct values per page (median 4, span 0…15, median 3) vs engine 25…256 (median 84). So
`cNodeHeightMap` is **not** absolute height in `R8_UNORM` nor the band bytes (CONFIRMED falsification by dynamic range). The five 128-WS islands
(`scenario03_d_02`, `scenario03_d_02_aa`, `scenario03_storyisland_02`, `colony01_dggj_08`, `colony01_d_02`) ship byte-identical height pages (`.r8`,
`.band0`, `.base` MD5s equal; `.ctt` 10,211 vs 10,132 B differ; `band0` found verbatim inside the decompressed `.ctt`), `hub_island_03` (192 WS)
differs; the capture is a loaded session (pages may be session state). Next step: find the event writing `cNodeHeightMap` (`GetUsage`, `DebugThread`;
`tools/RENDERDOC-PLAYBOOK.md` §6, §4 — tessellation shaders not debuggable).

Page identity: `cbTerrainNode` in `blocks.jsonl` is a ring, so a value set is keyed `(key, event)` (key alone gives 159 "several-node" pages); then each
of the 388 pages binds exactly one `cTrnNormalPageParams` `(x, y, size)`: height 58/58 distinct, granularity 58/58, normal 123/123, tint 149 pages /
123 triples (14 shared by 2–4 pages). `cTrnChunkLevelParams` flips between passes (17/18/19/20) — not used. `(x, y, size)` → world units OPEN (`size` 6 →
x 0…5, y 2…4; 12 → x 1…8, y 7…11; 24 → x 6…11, y 16…23; 48 → x 17…23, y 29…39); match to `TerrainHeader.HeightPageTexelWorld` keys. The diagnostic
does not touch rendering: `dotnet build` 0 warnings, `dotnet test` 408/408, `moderate_l_01` `--size 320x180 --scene-time 100 --no-props` frame
byte-identical (MD5 `04ED8A9A81A5B897A0455A0EAEFC61F6`). Carried (not re-verified): gate 3 2026-11-11 `TOTAL=301 FAILED=0 SLUSH_READ=301`
(`%TEMP%\opencode\grass\gate\result.txt`, `--no-props`), BC4 reader fixed, pale-foliage factor 3.0× not fixed.

---

## 10. Terrain runtime delivery audit (2026-11-10, Anno 1800 build 916440; master `audit/RUNTIME-DELIVERY.md` → gap ledger)

Classes: **A** not read · **B** read, not fully decoded · **C** decoded, not delivered · **D** engine-generated / absent · **—** delivered (pass
binds + shader reads). Evidence: PROVEN / MEASURED / INFERRED / UNKNOWN. Runs: `c8ee3e46` (`IslandViewer <game> moderate_3rdparty06_01 --size
64x64`, `src/.../bin/Release/net10.0-windows` @ 19:54), `cae61de2` (`moderate_c_01`, 768 WS, @ 20:29), `all-island-logs` (2026-11-08, 302 logs
`%TEMP%\opencode\all-island-logs\*.out.txt`). Line numbers were current 2026-11-10; files are edited concurrently — match expressions.

Summary: geometry and the material map are delivered (52,547 `.ctt`, 26,339 `.tmc`; `PositionWS.y = SampleTerrainHeightMap + UnpackTerrainNodeHeightMap`;
ids/alphas as two `R32_UINT`; `GritMap2`; set maps; the viewer's 2-array bake). Lost: the low-res tint/normal base rasters (`TintsMap`,
`TintMapLevels/BaseTextureData`, `AllNormalMapLevels/BaseTextureData`, 3 × 149,127,168 B = 447 MB of the 1,462 MB island header, read by nothing;
engine fills from a 4 px/WS block texture `CStreamedTexture::GetBaseLevel` `0x141dcf890`); most node normal pages on large islands (34,816
finest cells over 301 islands, 80 RGBA8 slices (80 MiB / 1,048,576 B) per island; **132/301** exceed it: 30,448 cells, 10,560 resident, 19,888
(65 %) never; `moderate_c_01` 80 of 1,206); the 768 WS tint (fixed 2026-11-14, §7). Smaller: 2 RGBA8 bake arrays vs 4 BC (118 vs 763 nodes in
~310 MiB); `ShaderType` only partly honoured (33 arctic, 41 Enbesa).

| row | resource → path | class | key evidence / measured | change |
|---|---|---|---|---|
| T1 | `.ctt` height pages (`Downsampled` 66² u16 + 3 `Deltas` 528²/264²/132² u8, `ScaleFactor`, `QuantBits`) `…/_gamedata/<island>/normalmaps/<L>/<x>x<y>.ctt` 52,547 L0-L6 | — | reader `src/IslandEditor.Sequence/IslandPages.cs:54-80` (`HeightPageReader`, `_CTT`/zlib `:310-341`) → `src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:112-262`; decode `HeightPageSynthesis.cs:13-91` = `terrain_compress.fx:110-128, 214-222` `csSynthesize`, `TerrainHeightPages.Page.cs:51-76` (`h·256−128`); `TerrainBuilder.NearPath.cs:40-96`, `Dx12Viewer.Terrain.cs:283-303`, drawn `:1346-1356`; engine `terrain.fxh:733-745`. `moderate_3rdparty06_01` 63 pages (L0 44, L1 14, L2 4, L3 1), 17,563,392 texels, 32 texel/WS; `moderate_c_01` 1,787 pages, 1,822,348/1,822,348 vertices from pages; page vs coarse mean 0.009 WS, max 1.51 (4,225 samples). (Superseded for the viewer by the 2026-11-06 coarse-height choice, §5.5 — conflict noted §C) | CPU port 2-4 s/768 WS; compute pass optional |
| T2 | GPU 16-bit height texture | D | built at load by `CHeightPage::UploadPages` `0x141dd41c0` (`READER-CTTPAGE.md` §3.3); `cLinearMirrorSampler` (`functions_terrain.fxh:216-224`) | record as engine-runtime |
| T3 | per-node normal pages (engine BC5 `TerrainCompress.NormalTexBC5` `0x1c`; viewer RGBA8) | B + C | `TerrainHeightPages.Sampling.cs:17-49` (`BuildNormalPage`, `terrain_compress.fx:297-304`), `TerrainHeightPages.cs:126-134`; `Dx12Viewer.Terrain.cs:25-79` `Texture2DArray` `R8G8B8A8_UNorm`, indirection `R16_UInt`, residency `:87-197`; slots 24/25 → t23/t24 (`Dx12Viewer.Pipelines.cs:60`, `Terrain.hlsl:143-144`); shader `Terrain.hlsl:794-832`, `:1150-1158`, `:819-829`; engine `terrain.fxh:857-886`. (a) RGBA8 4 B vs BC5 1 B; (b) only `FinestLevel` (`Sampling.cs:19-22` returns null) — 44 of 64 L0 cells (20 L0 + 2 L1 declared without file); (c) `_pageSlices = min(shipped, 80 MiB / 1,048,576 B) = 80` (`Dx12Viewer.Terrain.cs:58`); (d) slice 0 = no per-pixel normal. `moderate_c_01` 1,126 (93 %) on the vertex normal | base fallback R2; coarser pages (`Sampling.cs:19`); BC5 (`Dx12Viewer.Terrain.cs:64,68`) |
| T4 | `.tmc` chunks (1,024 clusters/page, 16-byte vertex, u16 indices, ground objects) 26,339 L0-L10; 3,501 with geometry, 22,838 empty (86.7 %) | — | `IslandPages.cs:103-186` (`MeshPageReader`) → `TerrainBuilder.MeshPages.cs:121-278` (`DecodePage`, `AppendChunk` `:247`, `ReadGroundObjects` `:180-244`); `src/IslandEditor.Core/Data/NuggetVertexCodec.cs:81-89` (stride `0x141ddf2dd..0x141ddf2fb`); `TerrainBuilder.Partition.cs` → `StaticBufferUploader`, `Dx12Viewer.Frame.cs`; engine `0x141ddecd0`. `moderate_c_01` 775 pages, 36 at L2, 1,865,602 triangles, 77,498,192 B (budget 83,886,080 B) | none |
| T5 | LOD levels | C | `TerrainBuilder.MeshPages.cs:20-67` (`break` at `level > finestLevel`), `:75-118` (`RecordCoarseRawChunks`), `:113`; consumed only by `Dx12Viewer.ShippedTerrainBake.cs:395-396`, `Dx12Viewer.ShippedTerrainBakeLive.cs:140-160`. `moderate_c_01` 11,630 coarse chunks from 19 pages not drawn; "lod levels emitted 1: 2" | draw per node from `RawChunks` (`TerrainNodeSelection.Select`, `Dx12Viewer.Terrain.cs:1279`) or drop them; heights walk all levels (`TerrainHeightPages.Sampling.cs:108-128`) |
| T6 | `AllNormalMapLevels`/`TintMapLevels` `Levels/None/Flags` | — | `IslandSceneLoader.cs:671-695` (`FlagPages`, `TerrainPageKey`), `:47-52`, `:209`; `IslandGeometryAudit.cs:280-320` | none |
| R1 | `MaterialIDs2` (74.6 MB) + `MaterialAlphas2` (298.3 MB) | — (+B) | `IslandSceneLoader.cs:202-203` → `Core/Data/TerrainMaterialMap.cs`; `Dx12Viewer.Terrain.cs:751-752` → `UploadUIntTexture` (`:910-942`) t14/t15 (`Terrain.hlsl:134-135`, table `Dx12Viewer.Pipelines.cs:53-65`); shader `Terrain.hlsl:410, 530, 614-625`; engine `island+0x498/+0x4A0`. B: dims not cross-checked (`IslandSceneLoader.cs:160-164`; `READER-RD3D-HEADER.md` finding 5; `TerrainMaterialMap` throws `:218,229,286`). `moderate_c_01` 1536² map, ids 589,824/589,824, alphas 2,359,296/2,359,296, `ids 768x768 R32_UINT`, `alphas 1536x1536 R32_UINT` | assert sizes, `RenderOmission` |
| R2 | `AllNormalMapLevels/BaseTextureData` (`width`/`height` = WS, `w·h·8` B = one BC1 block per WS cell ⇒ 4 px/WS; 149,127,168 B, 301/301) | A | engine base level (`GetBaseLevel` `0x141dcf890`, `RD3D-TEXTURES.md` §3.1/§3.2: `IslandBaseTexture` BC1 `4·w × 4·h`, 1 mip); BC1 INFERRED | upload as BC1 (`DdsTexture`/`RawDds`), sample where indirection 0 (`Terrain.hlsl:802-809`) |
| R3 | `TintMapLevels/BaseTextureData` (same shape, 149,127,168 B) | A | base of `cNodeTintMap` (`terrain.fxh:1398-1401` `SAMPLETEXTURE2D_UPSCALED`) | fill missing tint cells |
| R4 | `TintsMap` (8 B per 4×4 block, `READER-CODE-DEFAULTS.md` §4.1 `0x141e277d1 and r8d,0xfffffff8`, consumer `0x141dd724d mov rdx,[rax+rcx*8]`, grid `(TintMapWidth>>2)²` `0x141dd7187..0x141dd71a2`; 149,127,168 B) | A | only `GameProfiles.cs:23,61-63` names it; engine → `TerrainIsland TintTex` (`0x141dd5f60`, `island+0x4a8`, `0x21`, 4 px/WS), `cTerrainTintTex` (`0x141eb7590`), `terrain.fxh:1414-1417`, `:1415-1417` `SampleTintMap(nonMirroredPosWS)`; same size/leading values as R3, different content (`READER-BUNDLE-2026-11-10.md` §3.2/§3.4) — UNKNOWN whether both needed | read, upload as BC1 |
| R5 | `SlushMap` (8 B stride, 37,281,792 B) | D | `functions_terrain.fxh:184-190, 488-537`, no caller in 156 sources; `terrain.fxh:1259`; `RENDER-GAPS-2026-11-10.md` §0 | one `RenderOmission` line |
| R6 | `GritMap2` (16 B/block BC5) | — (+B) | `TerrainGritMap.cs:185-272` (BC5U DDS wrap, `:281-301`); `Dx12Viewer.Terrain.cs:1076-1087` RGBA8 t21; prop slots 11/12 (`Dx12Viewer.Props.cs:1058`); `Terrain.hlsl:710`, `:684-760`; props `Prop.hlsl:54`; engine `island+0x4b0` `0x27`. B: prop path uses wrap instead of `cLinearMirrorSampler`. `moderate_c_01` 384×384 blocks → 1536² (2 px/WS), grit 12.6 %, cliff 5.8 % | none |
| R7 | `CoarseHeightMap` (`(2·WS+1)²` int16, 149.7 MB) | — | `Core/Data/CoarseHeightMap.cs`, `CoarseHeightSampler.cs`, `Terrain/PropTerrainHeight.cs:90-141`, `TerrainBuilder.HeightSources.cs:19-46`; `Dx12Viewer.Props.cs:1159-1189` `R32_Float` (`prop_simple_pbr.fx:285-289`); `Dx12Viewer.ShippedTerrainBake.cs:285`; fallback `TerrainBuilder.NearPath.cs:65-69`, `TerrainBuilder.Colors.cs:75`; engine `0x141dd8730` `ix = (int)(2x+0.5f)`. `moderate_c_01` 1537², 0 of 1,822,348 vertices, 9,531 `prop/instance/adapt` ops (`trace.tsv`) | none |
| R8 | `ActiveMap` (`x`,`y`,`bits`, 54,048 B) | A | `Core/Data/ActiveMapGridMaskCodec.cs` has no caller; serializer `0x141dd7101`; consumer UNKNOWN (`this+0x298`); codec infers 8 WS/cell | read + print |
| R9 | `CoarseDisplacementMap` | D (1800) | 0 of 15 documents (`docs/anno117/19-PORT-PROTOTYPE.md` §2, `14-PORT-SCHEMA.md:219`); Anno 117 145/145, unread (`docs/anno117/16-PORT-ENGINE.md:685`) | — |

Tint (§4 of the audit; the mask defect is fixed 2026-11-14, §7): 69,658 `.dds` L0-L6; `Terrain/TintAtlas.cs:318` (`DdsTexture.Decode` mip 0,
`READER-DDS-2026-11-10.md` §1.1); `Dx12Viewer.Terrain.cs:448-507` RGBA8 whole-island t0 (`Terrain.hlsl:99`, `Dx12Viewer.Pipelines.cs:53`,
`Dx12Viewer.Props.cs`); shader `Terrain.hlsl:1043-1062`, props `prop_plant.fx:473-490` / `prop_terrain.fx:564-568`; engine `terrain.fxh:1395-1401`
or `:1414-1417`; class C. Level selection `TintAtlas.cs:159-179`: 299 islands L0, 3 L1 (`005-moderate_c_01-ws768`, `033-colony03_a03_01-ws768`,
`135-colony01_c_01-ws768`) at 12,288². The defect: `TintAtlas.cs:245` `blocksPerPage = max(1, round(span / finestTintSpan))`, `:246-304`, `:298-304`,
`Draw` `:405-431`, fill `:200-216`; run line `tint per level: L0 found 2189 drawn 576 missing 115 L1 found 554 drawn 0 missing 22 L2 found 140 drawn 0 …`,
`tint atlas 12288x12288 2933 page(s) at tint LOD 0/1/2/3/4/5/6 141 page(s) missing`; 576 = 24 × 24; mean `0.503, 0.507, 0.503` (`128/255 = 0.502`);
other 299 draw 100 % of L0 (L1 13,983 / 3,138, L2 4,221 / 1,406). Missing pages: 16,717 declared cells without file (141 on `moderate_c_01`, 5 on
`moderate_3rdparty06_01`; `TintAtlas.cs:264`, `:348-356` `NF-TINT`) stay neutral where the engine has R3/R4. Cost: 4096² RGBA8 67 MB / 131 ms;
12288² 604 MB / 1798 ms; BC1 would be 76 MB / 8.4 MB; L0 for 768 WS is 24,576² (302 MB BC1) — needs 2×2 split or streaming. Changes: mask grid
(`TintAtlas.cs:186-187, 245-246`; done), fill from `TintsMap`, BC1 atlas (`:461`, `TextureMemoryBudget`), 2×2 atlases.

Material set (`<region>_01.xml`; 2026-11-08 logs: `south_america_01` 126, `terra_01` 99, `arctic_01` 33, `colony02_01` 26 +
`colony_02_dlc10_scenario02` 14 + 1 = 41, `terra_01_campaign_uncle` 2, `terra_01_st` 1): `<DiffuseFileName>` (`_0.._4.dds` ladder,
`TerrainMaterialColors.cs:308-350`, `IslandTextureMipChain`, `TextureQuality`; `Dx12Viewer.Terrain.cs:780-811`, `Terrain.hlsl:207`; 112 maps BC1/BC4/BC7
109.8 MiB uploaded unchanged; 28/28) —; `<NormalFileName>` (`:357-373`, `Terrain.hlsl:120-206`) —; `<SpecFileName>` (`:380-390`; `.r` gloss in the
baked spec array, `GroundBake.hlsl:260`) B; `<HeightFileName>` (`:393-403`, `CompositeHeightAt` `Terrain.hlsl:890-975`; viewer writes it into `normal.a`
at 512², `Dx12Viewer.Terrain.cs:1141-1175`) B; `<Repetition>` (`MaterialSetParser.cs:28`, `t19` `.x` `Dx12Viewer.Terrain.cs:989`) —; `<AlphaSharpness>`
(`:29`) —; grit fields (`:33-43`, `:969-975`, order `:976-988`) —; cliff header (`SlopeLayers.cs:118-143`, `Terrain.hlsl:716-717`) —;
`<CliffNormalTexture>` (`SlopeLayers.cs:22-65`, t20 `Dx12Viewer.Terrain.cs:864-871`; engine blends into the baked TS normal `terrain.fxh:1090-1187`)
C (`RO-CLIFF`); grit header (`gritTex t22`, `:880-887`) —; slush D; `<ShaderType>` B/C (§10.1); `<SubSurfaceTexture>` C (only
`Dx12Viewer.ShippedTerrainDraw.cs:114-116,132-134`; `terrain.fxh:1304-1318`; blocked on the spec array, not on a descriptor — heap slot 26 / `t25`
free); `<VegetateDiffuseTexture>` (exe string `0x1451f6208`; `ShippedTerrainDraw.cs:137-139`; `ENABLE_AFRICA_SHADING` `terrain.fxh:1323-1331`) A, its
mask `cTerrainVegetateMask` (`session+0x78`) D / UNKNOWN source; `<ObjectFileName>` D; `DETAIL_TEXTURE_ENABLED` block (`terrain.fxh:1272-1294`) C
(but commented out in `terrain.fxh:33`, §2.5 row 10 — conflict §C).

### 10.1 Surface-model selector and tangent frame (2026-11-11)

`TerrainMaterialColors.Load` reads `<ShaderType>`; `Terrain/TerrainVariant.cs:For` maps `0 -> terrain`, `1 -> terrain_arctic`, `2 -> terrain_africa`
(table `0x1451f56f0`, `island+0x2f0`); run line `variant  data/dlc03/config/engine/material_sets/arctic_01.xml  ShaderType 1 -> terrain_arctic
(ENABLE_ARCTIC_SHADING: ...)`; missing → `NOT FOUND  variant: <ShaderType> is not in …`. `Dx12Viewer.TerrainShaderSource` prefixes defines;
`CompileTerrainShader` for `VSMain`, `PSMain`, `PSReflect`, `PSBake` (water `water_ocean.fx` untouched). `ShaderType 1` turns on
`GetArcticTerrainGloss` (`functions_terrain.fxh:671-679`) and `AdjustArcticTerrainSpecOnGrit` (`:662-667`). A/B (`--scene-time 1000 --no-props`,
>6/765): `colony01_dggj_11` 0 of 230,400; `colony03_3rdparty09_01` 7,264 (3.15 %), max 56. `--debug-device` clean (only informational `d3d12:989`).
Still not drawn: `terrain.arcticIce` (`AddArcticTerrainIceEffect`, needs `cBakedSpecTexArray` ice at surface time, `glintFactor`), `terrain.arcticSss`
(`GetShadowDelta`), `terrain.africa` (mask has no island source). Arctic overexposure: island `gamedata.data` names `DLC03_01.xml`, game uses
`dlc03_02` (`ANNO1800-SHIPPED-TERRAIN-EFFECT.md:137`; ambient → `ANNO1800-14`). Tangent frame: `.tmc` `COLOR(2)` tangent (`terrain.fxh:486`) now in the
GPU vertex (`TerrainVertex.Tangent`, stride 44 → 56, `TANGENT` at offset 44); frame per `terrain.fxh:561-572`; bump (`:1172-1185`), self-shadow
(`:943-978`) and parallax (`:918-936`, now ON, `PARALLAX_ENABLED`) use it; the inferred `T = -X` frame remains only in the cliff normal inside
`ComposeTerrainMaterials` and in `FIX_BACKWARD_NORMALS`.

### 10.2 Bake delivery and ranked fixes

Viewer bake: `PSBake` (`Shaders/Terrain.hlsl:1141-1175`), one ortho rect per selected node over the resident merged mesh
(`Dx12Viewer.Terrain.cs:1288-1302, 1333-1359`); 2 arrays RGBA8 512² × 3 mips (`TerrainBakeTargets.cs:59, 257-266`) B; grit splat not run
(`DX12Viewer.ShippedTerrainBake.cs:349` `RO-SHIPPED-BAKE-STAGES`) C; decal C; mips `MipSource` point copy (`TerrainBakeTargets.cs:38-56, 145-197`);
pool `_bakeSlices = trunc(209,715,200 × 1.55) / 2,752,512 = 118` (`Dx12Viewer.Terrain.cs:1217-1222`) = 309.7 MiB vs engine 763 in 309.9 MiB (6.5×);
bound slots 27/28/29 → t26/t27/t28 (`Dx12Viewer.Pipelines.cs:61`, `Terrain.hlsl:154-156`, sampled `:885-886`, indirection `:169-198`); unbaked →
`BakedLookup` false → per-pixel splat (`Terrain.hlsl:1025-1033`). Runs: `bake slice pool 118 slice(s) … 512^2, indirection 192x192 cells of 4 WS`,
`9 node(s) selected by level {8:9}`; `28 node(s) selected by level {4:16 5:12}`, pool 28/118. Engine per node: `terrain_baking.fx:445-459` (grit),
`:679-684, 1155-1167` (mips), `:1169-1205` (compress); surface reads `terrain.fxh:1060,1078`, `:1180-1185`, `:927,949`, `:1246`, `:1093`. Shipped
alternative `ISLAND_SHIPPED_TERRAIN=1` (`Dx12Viewer.ShippedTerrainBakeLive.cs:21`, `ShippedTerrainCompress.cs:26-32`, `ShippedTerrainDraw.cs:72-213`,
`_liveBakeArrays` `:173-190`) is diagnostic only.

Ranked fixes (delivery first): 1 tint mask (done 2026-11-14); 2 read `TintsMap` (+ `TintMapLevels/BaseTextureData`) for 16,717 cells / 298 MB;
3 `AllNormalMapLevels/BaseTextureData` as slice-0 normal fallback (`Dx12Viewer.Terrain.cs:54-58`); 4 coarser normal pages
(`TerrainHeightPages.cs:127-134`); 5 BC5 pages or the live 200 MiB budget (80 → 320 slices); 6 4-array BC1/BC4 bake with TS normal + spec; 7 grit
splat + decal bake; 8 `ShaderType` (done for 1); 9 `ActiveMap`; 10 per-node LOD from `RawChunks` (`TerrainBuilder.MeshPages.cs:20-38, 75-118`);
11 material-map dims; 12 Anno 117 profile (`src/IslandEditor.Core/Games/GameProfiles.cs:44` `All = new ReadOnlySingleElementList<GameProfile>(Anno1800)`).
Not to fix: `SlushMap`, 1800 `CoarseDisplacementMap`, `ObjectFileName`, `Meshes.width/height` and `UsedMaterialBits` (2 + 24 attributes per 26,339
pages). Conflict recorded: `island+0x1F8` = `TintsMap` (`READER-RD3D-HEADER.md:266`) vs the 2026-11-03 dossier's "ids/alphas land in the 8-byte map
`island+0x1F8`" — the dossier sentence is stale (§C). UNKNOWN: retail tint binding; `ActiveMap` consumer; `ENABLE_TUNDRA_SHADING` in compiled
variants; visual weight of non-resident normal cells (`Terrain.hlsl:802-809` `slice > 0`); BC1 of `BaseTextureData` (INFERRED).

Anno 117 (no profile; facts from `docs/anno117/04-ISLANDS.md`, 145 islands; detail belongs in `docs/anno117/`): `GridWidth = 32·MapSize`
(2,048…30,720), `UnitScale 0.03125`, `PageSize 512`, `NodesPerMeshCluster 32`, `MinMeshLevel 2`, `MaxMeshLevel 12`, `TintPageSize 512`,
`HeightPageBorderTexels 8`, `MaterialMapWidth = GridWidth/4`, `GritMapWidth = GridWidth/16`, `CoarseHeightMap` `GridWidth/16+1`,
`UsingSplitImageHeightMaps True`; 117-only `CoarseDisplacementMap`, `NumMaterialCoverageLevels` (4 on 144), `NumUsedMatBitsMips`, `UsedMaterialBits`,
`Fog` (8,192 B); 1800-only `TintsMap`, `SlushMap`, `TintMapWidth/Height`, `AllNormalMapLevels/BaseTextureData`; deferred `psTerrainDeferred`,
`gbuffer.fxh`, `ocean_simulation.fx`. Reproduce: `IslandViewer.exe "<game>" moderate_3rdparty06_01 --size 64x64 --screenshot 128.png`, `moderate_c_01
… 768.png`, `$env:ISLAND_SHIPPED_DIAG = "bake"`, run artefacts `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`.

---

## 11. RD3D terrain renderer dossier — classes, layouts, binders (2026-11-07, `ghproj_terrain`, Ghidra 12.2)

Raw decompiles: `RD3D-TERRAIN-DECOMPILED.txt` (117 functions) and the bake companion `RD3D-TERRAIN-BAKE-DECOMPILED.txt`. Names from log literals
(`"rd3d::CTerrainIsland::SerializeBinary"`, `"rd3d::CSessionTerrain::CreateVegetateMask"`, `"rd3d::CStreamedTexture::UpdateBaseTextureData"`) and
`__FILE__` paths `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Terrain\TerrainIsland.cpp` (`0x1452016xx`), `…\SessionTerrain.cpp`
(`0x1452015xx`), `...\Common\Terrain\StreamedTexture.cpp`; 28 122 `.?AV` RTTI names are obfuscated. Names below are INFERRED from evidence unless an
instruction is cited elsewhere in this file. The `.ctt` height-page decode, the height samplers (§4 of the dossier: `0x141dd8730` int16 map at
`this+0x270`, 2 texels/WS, ×1/256, `0x141dd87c0`, `0x141dccee0`, `0x141dcd420`, ray-cast `0x141dd8a00`, "no CPU sampler over the page pyramid") and
the node collector belong to [`ANNO1800-09-TERRAIN-PAGES-MESH.md`](ANNO1800-09-TERRAIN-PAGES-MESH.md); `WaterInfos`/`WaterFlow` (only in
`0x141dbeeb0`, never read by the terrain range) to `water/ANNO1800-WATER.md`.

`CTerrainIsland` (0x6b8 B, vtable `0x1451fa460` at `+0x148`; ctor `0x141dd5980` from `0x141dbeb20`, `0x141c63c20`; dtor `0x141dd5d20` from
`0x141dcc720`, `0x141dbf970`): `Init` `0x141dd5f60`; `SerializeBinary` `0x141dd6890` (from `0x141dbeeb0`, `0x141dbdec0`; tags `Terrain`, `Version`,
`MaterialSetFileName`, `MaterialIDs2`, `MaterialAlphas2`, `TintsMap`, `GritMap2`, `SlushMap`, `ActiveMap`, `Tints`, `GritMap`, `AllNormalMapLevels`,
`TintMapLevels`, `CoarseHeightMap`); `LoadMaterialSet` `0x141ddb400`; `CreateBakedTextures` `0x141ddba60`; `GetHeight` `0x141dd8730`, `GetHeightEx`
`0x141dd87c0` (from `0x141dccf90`, `0x141dd8b50`), `GetHeightWithRaycast` `0x141dd8a00`, `GetNormal` `0x141dd8b50` (from `0x141dcd040`), `RayCast`
`0x141dd7df0`, `RayCastNode` `0x141dd7fd0` (ray/tri `0x1411a5640`), `SetHeightmapBlock` `0x141dd9320`, `AddGroundObject` `0x141dd9e30` (from
`0x141c650b0`; 0x70-byte records; `PositionsXZ`/`RotationsY`/`Coverages`), `ResolvePath` `0x141dd96a0` (`/_gamedata/` → `/_a6mdata/`; from
`0x141ddcf40`, `0x141dd7c70`, `0x141ddcd00`), `ChunkLoadCTT` `0x141dcf910`, `ChunkSaveCTT` `0x141dd00d0`, `CHeightPage::Materialize` `0x141dd1b30`
(from `0x141dcfa00`), `UploadPages` `0x141dd41c0`, `CompressPages` `0x141dd3ae0`, `CopyLevelWithBorder` `0x141dd4610`, `FindCachedTexture`
`0x141dd4a00`, `ChunkLevels::~ChunkLevels` `0x141dcf6f0`, `DeserializeCTT` `0x141dd11e0`, `SerializeCTT` `0x141dd2540`, `CHeightPage::Serialize`
`0x141debb60`, `SerializeDelta` `0x141deb370` (from `0x141e17970`, `0x141e20ab0`), `ByteMap::Serialize` `0x141e26e40`, `SerializeTintOrGrit`
`0x141dd0700`, `CTerrainMeshClusterTree::Setup` `0x141de1aa0`, `CollectNodes` `0x141de21d0` (5 633 B; = `CreateTerrainQuadNode`, §6.2), `Cull`
`0x141de1e90` (= `RefreshTerrainQuadTree`; `+0xf0` 4-bit plane mask), `Serialize` `0x141de37e0` (`NodeSizeWS`, `Levels`), frustum helper
`0x141de3c10`. `CSessionTerrain`: `CreateVegetateMask` `0x141dcd7b0` (from `0x14f415100`, `0x141c658d0`), `DestroyVegetateMask` `0x141dcd9d0`,
`GetHeight` `0x141dccee0`, `GetHeightEx` `0x141dccf90`, `GetNormal` `0x141dcd040`, `BuildHeightTexture` `0x141dcd420`, `GetTintTexture` `0x141dcd2e0`
(returns island `+0x4a8` with one island, else `+0x88`), `CheckMaterialsLoaded` `0x141dcd350` (calls `vtbl[2]` on the 4 textures at
`material+0x100`, caches in `material+0x84` / `island+0x04`), `RayCast` `0x141dccb50`, `Release` `0x141dcc720` (from `0x141dcc8d0`), `FindIsland`
`0x141dccad0`; ctor NOT FOUND.

`CTerrainIsland` layout (selected): `+0x000` id, `+0x004` materials valid, `+0x044..+0x070` placement matrices, `+0x0a4/+0x0a8` size X/Z (cells),
`+0x0b0` unit scale, `+0x0b8`/`+0x0bc` node size, `+0x0c0/+0x0c4` tex size, `+0x0d4` bounds, `+0x0e4`, `+0x0ec` has grit/slush, `+0x0f0` cull mask,
`+0x0f8` cluster tree (`+0x108..+0x110` levels), `+0x150` `"CTerrainMeshClusterTree"`, `+0x1c8` / `+0x1e0` vectors (ids / alphas, §1.4),
`+0x1f8/+0x1fc/+0x200/+0x208` 8-byte map (= `TintsMap` per `READER-RD3D-HEADER.md:266`, §C), `+0x220…+0x230` 0x10-byte map, `+0x248…+0x258` 8-byte
map, `+0x270…+0x280` int16 heightmap, `+0x298…+0x2b0`, `+0x2b8` set file name, `+0x2d8` `vector<Material>` (0x120), `+0x2f0` `ShaderType` (per §8;
the dossier read it as ground-texture count — §C), `+0x2f8` / `+0x318` 3 × 0x70 ground texture descriptors, `+0x448`, `+0x468/+0x46c/+0x470`,
`+0x478`, `+0x4a8/+0x4b0/+0x4b8` tint/grit/slush textures, `+0x4c0`/`+0x5a0` `ChunkLevels` (`/normalmaps/`, `/tintmaps/`), `+0x680` arrays.
`Material` (0x120): `+0x080` materialId, `+0x084` (= `<Type>`, §1.3; dossier "bLoaded"), `+0x0d0` name, `+0x0e0` length, `+0x100` 4 textures.
`ChunkLevels` (0xe0): `+0x00` enabled, `+0x04` budget, `+0x08` used, `+0x10` job list, `+0x20` freelist, `+0x48/0x30` arena, `+0x50` count; `Level`
(0x50): `+0x00` w, `+0x04` h, `+0x10` cells, `+0x28` flag stride, `+0x38` flags; `Cell` (0x90): `+0x00` owner, `+0x08/+0x0c` x/y, `+0x10` level,
`+0x14` lod, `+0x18` visible, `+0x38/+0x40/+0x48` textures, `+0x50` `.ctt` blob, `+0x58` pages, `+0x88` queued; `cell = level->cells[ x + y * level->w ]`,
`flags = level->flags[ x + y * level->flagStride ]` (`0x141dcfa70` / `0x141dcfae0`; also `0x141de9ac0`). `CSessionTerrain`: `+0x008/+0x00c` size,
`+0x010` islands, `+0x050/+0x054/+0x058` height texture (2 texels/WS), `+0x060` data, `+0x078` vegetate mask, `+0x080` height texture, `+0x088`
tint, `+0x090` grit, `+0x098` slush (`m_pHeightTexture`, `m_pTintTexture`, `m_pGritMapTexture`, `m_pSlushMapTexture`), `+0x0a0..+0x0ac` analytic plane.

`LoadMaterialSet` `0x141ddb400`: after `FUN_14004e6a0(this+0x2b8, "…terra_01.xml")`, if `*(longlong *)(this + 0x2c8) != 0`: `FUN_141d0a6d0(&parsed)`,
`FUN_141d0b460(this + 0x2b8, &entries)` (XML → `vector<Entry 0x80>`), `*(int *)(this + 0x2f0) = (int)parsed`, copies header descriptors to `this+0x318`,
`+0x448`, `+0x468/0x46c/0x470`, `+0x478`; per entry `FUN_1443d648c(dst, entry, 0x20, 4, ...)`, `FUN_141d75a30(dst + 0x80, &tmp)`, 4 texture pointers at
`+0x100..0x118`, push to `this+0x2d8`.

Binders (pattern: search grouped params `+0x108..+0x110`, then flat `+0x138..+0x140` by `FUN_14004e920((*p) + 8, name) == 0`, default
`FUN_141e676e0()`; constant buffers `+0xd8..+0xe0`, third list `+0xf0..+0xf8`, `+0x150` compiled flag):
- `CTerrainNode::BindMaterial` `0x141de41e0` (= `BindTerrainPassResources`): `+0x18` `cbTerrainRenderParams`, `+0x20` `cTerrainSubSurfaceTex`, `+0x28`
  `cTerrainVegetateDiffTex`, `+0x88` `cbTerrainNode`, `+0x90/+0x98/+0xa0/+0xa8` `cBakedDiff/Height/Spec/NormalTexArray`, `+0xb0` `cNodeNormalMap`,
  `+0xb8` `cNodeTintMap`, `+0xc0` `cNodeHeightMap`, `+0xc8` `cNodeGranularityMap`; `+0x10` valid (`+0x20/+0x28/+0x18`), `+0x80` textures valid.
- `CTerrainBakeNode::BindMaterial` `0x141de6020`: `+0x18` `cbTerrainBaking` (`FUN_141cdd430`), `+0x20…+0x90` `cDiffuseTexture`, `cHeightTexture`,
  `cSpecTexture`, `cNormalTexture`, `cGritBakedNormalTexture`, `cNormalPageTex`, `cHeightPageTex`, `cMipGenDiffuseTexture`, `cMipGenHeightTexture`,
  `cMipGenGlossTexture`, `cMipGenNormalTexture`, `cCompressSrcTex`, `cCompressDstTex`, `cMaterialIDTex`, `cMaterialAlphaTex`; `+0x10` all 16 non-null.
- `CTerrainCompressNode::BindMaterial` `0x141dd4c40`: `cSrc1`, `cSrc2`, `cSrc3`, `cSessionTerrainHeightTex` (= session `+0x80`, the compression source),
  `cDstFloat`, `cDstUnorm`, `cDstNormal`, `cDstCompressedNormal`, `cbTerrainCompress`.
- `CTerrainGroundMaterial::Bind` `0x141de8470` (decal/ground set; **CONFIRMED** 2026-11-28 as the
  `TerrainBakeDecal` material binder, §4.3a): `NORMAL_ENABLED`, `HEIGHT_MAP_ENABLED`, `ICE_SNOW_ENABLED`,
  `ARCTIC_SHADING_ENABLED`, `cDiffuseColor`, `Color`, `cDiffuseOpacity`, `cGlossinessFactor`,
  `cHeightFactor`, `cIcyness`, `cSnowness`, `cModelDiffTex`, `cModelNormalTex`, `cHeightMap`.
- `Bake` `0x141de8100`: if `desc->flags & 1`: `+0x168 = desc->byte[0xb]`, `+0x16c`, `+0x174`, `+0x180..0x190`, `+0x124 = +0x220`, `+0x178 = +0x1f8`,
  `(*this->+0x20)->vtbl[2](tex, desc->qword[4], 0,0,0xff,0)` (diffuse), `+0x38` `desc->qword[5]` (normal), `+0x28` `desc->qword[6]` (spec); per node
  the 16-float matrix and `FUN_141e0f100(this->+0x18, this->+0x10)`.

Vegetate mask: `CreateVegetateMask` `0x141dcd7b0` = `FUN_141dcd9d0()`, `FUN_1443d5968(0x10f0)` (4336-byte `CTexture`, ctor `FUN_141daf9a0`),
`this + 0x78`, `L"TerrainVegetateMask"`, `CTexture::Create(desc)` `0x141dafaf0`; failure log `SessionTerrain.cpp` line `0x2c2` (706), severity 3,
`FUN_14006c490`, `FUN_140159d10`, `DAT_145201560` = `"Failed creating vegetate mask!"`. No CPU mask generation; content producer NOT FOUND
(→ [`ANNO1800-11-VEGETATION.md`](ANNO1800-11-VEGETATION.md)). Tint/grit/slush textures are created only when `this+0xec` is set (else `Init` fails if
null); consumed on the GPU only.

Constants (dossier §8): `DAT_14550d480` 1/256 (`0.00390625f`), `DAT_14550d700` 0.5f, `DAT_14550d868` 1.0f, `DAT_14550de08` 128.0f (`UNPACK_POSITION`
Y bias), `DAT_14550de70` 256.0f (ray start; also the `cNormalScale` numerator), `DAT_14550e1b0` -1.0f, `DAT_14550e26c` -12.0f (no-terrain height),
`DAT_14550e03c` `FLT_MAX`, `DAT_14550d580` 0.1f, `DAT_14550d604` 0.2f, `DAT_14550d694` 0.4f, `DAT_14550e264` -9.81f, `DAT_14550e268` -10.0f. Compression
config keys read by `0x141dd3290`: `TERRAIN_COMPRESS_THREAD_GROUPS_X`, `TERRAIN_COMPRESS_THREAD_GROUPS_Y`, `HEIGHT_COMPRESS_DELTA_COUNT`. Headline
correction carried from the bake dossier: `0x141e0f100` is not a dispatch (it is the CB upload) — the 2026-11-07 dossier's §5.6 "dispatches
`0x141e0f100`" is superseded (§C).

---

## C. Corrections (older claim | newer claim | evidence that decided | dates)

| # | older claim | newer claim (body) | deciding evidence | dates |
|---:|---|---|---|---|
| 1 | `MaterialIDs2` values are material-set list indexes (`materials[id]`) | they are the XML `<ID>`, compared 1:1 | `0x141de751d`–`0x141de7544`; `terrain_baking.fx:287,293` | ≤2026-11-04 → 2026-11-04 |
| 2 | 173/301 (or 77) islands paint undeclared ids 27/28/29 (moderate), 17/18/30/31 (arctic) | every alpha-positive id resolves; 27/28/29 are dead slots | spatial alpha join, 23/23 and 28/28; 5 islands | 2026-11-04 / 2026-11-07 |
| 3 | `MaterialIDs2` is one byte per triangle | one `u32` per 2×2 block, 6 × 5 bits | `0x141dda9d0`; 233 distinct byte values | 2026-11-07 |
| 4 | each texel carries "three material IDs in two blocks" (`TERRAIN-BAKE.md`) | six 5-bit slots in one word per block (`MatIDs1`/`MatIDs2` are uint3 halves) | `functions_terrain_internal.fxh:62-68` | 2026-11-07 |
| 5 | Anno 117 alphas are finer than 1800 | 117 is 2× coarser per axis on both rasters | array counts, not `MaterialMapWidth` | 2026-11-07 |
| 6 | the per-material bake writes "a texture array" per material; baked `.a` = coverage (`ENGINE-TERRAIN-SURFACE` §1/§2.3) | a 512² 4-target MRT per node; alpha is masked (`ColorWriteEnable 0x7`), coverage only weights RGB | `terrain_baking.fx:1068-1076`, `FUN_141de8af0`; live bake: alpha 0 | 2026-11-07 / 2026-11-09 |
| 7 | baked arrays: one slice per material / unknown count (U1); "full mip chain 512 → 1", resident 0.50 MiB per slice | budget-sized `Texture2DArray`, N = 1068 (defaults) / 763 (live); Diffuse/Normal 512² 3 mips, Height/Spec 256² 2 mips, 425,984 B | `0x141eba720`, `0x141eba8d0`, live read | 2026-11-07 |
| 8 | `ENGINE-TERRAIN-BAKE-ARRAYS` §1.2 row: Diffuse/Spec 512², Height/Normal 256² | Diffuse/Normal 512², Height/Spec 256² (all other statements + shipped live bake) | consistency of §1.3/§1.4/port §5; shipped run | 2026-11-07 |
| 9 | the 512² target covers the whole island or a node (U5 inferred) | one slice = one chunk node at its LOD | `--probe` uvspan, 0..1 per node at every level | 2026-11-07 |
| 10 | shipped-effect plan: one slice per ground material (`groundMaterial+0x2c`) | slice per node (`pageset+0x2c`) | `0x141de5c47` | 2026-11-09 vs 2026-11-07 |
| 11 | `0x141e0f100` is the bake dispatch (`RD3D-TERRAIN.md` §5.6) | constant-buffer upload; the draw is `dev->vtbl[0x98](dev,4)` | decompile of `0x141e0f100` | 2026-11-03 |
| 12 | 2026-11-03: material loops split temperate/arctic (`m+0xf0`), technique 0/1 = temperate/arctic, `m+0x84` = "not loaded", `mat+0xa8/0xac/0xf4/0xf8` unresolved | `+0xf0` = `GritEnabled` (loop 1 = 0, loop 2 = 1), `+0x84` = `<Type>`, `+0xa8/+0xac` = Repetition/AlphaSharpness; technique 0/1 = Splat/SplatDetailed (flag meaning OPEN); `+0xf4/+0xf8` grit scalars INFERRED | `0x141de6f50`/`0x141de6f59`/`0x141de70be`; `0x141de74e6`/`0x141de74f1`; set data (26 `GritEnabled` materials) | 2026-11-03 → 2026-11-07 |
| 13 | 2026-11-03: `BakeMipOne` techniques {6,8,9,7} = mip generation; technique 4 = per-node bake | by file order (INFERRED) {6,8,9,7} = the four BC compress passes, 4 = `TerrainBakeDecal`, 5 = `TerrainGenerateMip` | technique list `terrain_baking.fx:1081-1199`; 16×16 dispatch = `[numthreads(16,16,1)]` | 2026-11-03 vs 2026-11-07 |
| 14 | 2026-11-03: `CreateBakedTextures` 7 arrays at `island+0x680` are "the baked arrays"; ids/alphas land in the 8-byte map `island+0x1F8` | the shader-visible arrays are `gpTerrainScene+0x50..+0x68`; `+0x680` arrays INFERRED to be set layer textures; `+0x1f8` = `TintsMap`, ids/alphas at `+0x1c8`/`+0x1e0` | `0x141eba974`; `READER-RD3D-HEADER.md:264-266` | 2026-11-03 → 2026-11-10 |
| 15 | `island+0x2f0` = ground-texture count (2026-11-07 dossier) | `island+0x2f0` = material set `ShaderType` (effect index) | `FUN_141de4da0` `*(DAT_1462bc670 + 0x188 + 8 * *(int*)(island + 0x2f0))`; set data | 2026-11-07 → 2026-11-09 |
| 16 | `psTerrain` ends in a global ×0.25 | 0.25 = specular normalisation `(PI/4)·INVPI` | `06_psTerrain.asm:1047-1053` | 2026-11-07 |
| 17 | surface: cliff albedo is lerped in by `BlendTerrainGrit` (XZ, `cGritTilingRec`) | not compiled for terrain (`sampleCliff = false`, 9 args, 5/5 call sites); cliff on terrain is normal-only | `terrain.fxh:1264`, `:1161` | 2026-11-07 → 2026-11-04 recipe R1 (applied) |
| 18 | surface write-up: cliff dual-planar `w = normalize(...)` (L2); viewer used L2 | shipped convex `w /= w.x + w.y` | `terrain.fxh:1131-1135`; frame diff 1/230,400 | 2026-11-07 → 2026-11-11 |
| 19 | viewer grit gate on `geometryNormal.y` | perturbed normal `materialNormal.y` | `terrain.fxh:1228`, `:1264`; 3.36 % pixels | 2026-11-11 |
| 20 | `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` "not defined by `terrain.fx`" as the reason for gating | defined unconditionally at `terrain.fxh:63`, included at `terrain.fx:49` | shipped source | 2026-11-11 |
| 21 | `cTrnRenderParams` / `NORMAL_MAP_INTENSITY` not recovered (parity-bake §2, shipped-effect plan step 3, "live measurement, writer not recovered") | (20, 7, 3, 1.5) from `CreateTerrainSettings` `0x141da4cb0`, filled by `DrawTerrainNode` | `0x141da4d04..0x141da4d19`, `0x141de50bd..0x141de50d8` | 2026-11-07/09 |
| 22 | `cNormalScale` literal not recovered | `256.0f / ((1 << mip) * UnitScale)` | `0x141dd4867`, `0x141dd487a`, `0x141dd488e` | 2026-11-07 |
| 23 | `CreateTerrainQuadNode` writes all four `node+0xc` masks | only `0`/`0x4000`; `0x1000`/`0x2070` writer OPEN | stores at `0x141de318f`, `0x141de33c5` | 2026-11-07 |
| 24 | `cam+0x3c` = near plane | view-pitch term (INFERRED from live values) | live -0.707, -0.144, -0.085 | 2026-11-07 |
| 25 | `ENGINE-TERRAIN-BAKE-ARRAYS` first revision: `+0xb0`/`+0x164` read 0 in the image | the singleton pointer is 0; the fields have constructor defaults | `0x141c34fa2`, `0x141c34f17`, `0x141c7210e` | 2026-11-07 |
| 26 | `ghproj_anim` usable | it was empty then (`~index.dat` 63 bytes) — operational note only | `info` failure | 2026-11-07 |
| 27 | `FUN_141dbeeb0` is the tint "loader"; `CStreamedTexture::BakeLevels` `0x141dd00d0` decodes tint | both are writers (`WriteToFile` / `rdsdk__WriteBC1ImageToDDS`); reader-side accessor `0x141dcfb40` | `0x141dd0309`; AGENTS.md table | 2026-11-07 |
| 28 | tint page = RGB colour; some tiles normal-map data | half-scale signed-chroma gain, greyscale in G | `01_psTerrain.asm:383-394`; 69,658 DXT1 pages | 2026-11-07 |
| 29 | `TintAtlas` placed a tint page per mesh page | per its own world rectangle (mesh page = 2× tint page, 301/301) | `tintGridOk` 301/301 | 2026-11-07 |
| 30 | viewer tint scale (fell back to 1) | `* 2` read from `functions_terrain.fxh:125` | regression test, `gamemapimage` match | 2026-11-06 |
| 31 | delivery audit: 768 WS tint draws 576/2,189 L0, 0 L1 (OPEN defect) | fixed: 2189/2189, 100 % coverage; identity in alpha | 2026-11-14 measurement | 2026-11-10 → 2026-11-14 |
| 32 | delivery T1: viewer vertex Y from `.ctt` pages (1,822,348/1,822,348) | viewer heights from `CoarseHeightMap` since 2026-11-06 (pages staircase); the 2026-11-10 run count contradicts that note — which build state is current is OPEN, both kept | `ENGINE-TERRAIN-PARITY-RUNTIME` "Viewer height source" vs run `cae61de2` | 2026-11-06 vs 2026-11-10 |
| 33 | delivery §5: `DETAIL_TEXTURE_ENABLED` block is a port item (C) | the define is commented out in shipped `terrain.fxh:33` — correctly absent | cross-reference §4 row 10 | 2026-11-10 vs 2026-11-11 |
| 34 | `MaterialIDs2` packed into `IslandBaseTexture` (`RD3D-TERRAIN.md` §5.7) | the bake binds the separate R32 `cMaterialIDTex`/`cMaterialAlphaTex`; the 8-byte base texture is the normal/tint base raster (BC1, INFERRED) | `0x141dda9d0`, `0x141ddab00`; delivery R2 | 2026-11-07 → 2026-11-10 |
| 35 | splat composite in the viewer = normalised `Σ w·colour / Σ w` | sequential RGB "over" in descriptor order | `TerrainMaterialColors.cs:349`, `:313` (old) vs `Dx12Viewer.PSMain` | 2026-11-04 → 2026-11-07 |

## O. Open

- Per-island alpha-live vs declared over all 301 islands (procedure §1.6); the 18 other sets' `Type 0` ids ≤ 31 at file level (527 materials parsed,
  none violates, but not re-checked against `Type`).
- > 6 materials drop rule / `MaterialIDs2` writer (NOT FOUND; editor-side). Anno 117 splat order rule (NOT TRACED).
- `GroundType` consumer; `ShaderType` 0/1/2 meaning beyond effect index; `ENABLE_TUNDRA_SHADING` in compiled variants; slush renderer.
- Bake: `this+0x1c1` technique flag; `pass->vtbl[0x38]` / `vtbl[0x38](0xff)` semantic; bake-node ctor/vptr; `island+0x51c/+0x528` (atlas split);
  `cbTerrainCompress+0x80..0xBB`; island field producers (`FUN_141da57b0`, `FUN_141de1aa0`); descriptor `+0x18` reader (U2), `+0x14`/`+0x1c`/`+0x20`
  (U6); `DAT_1462bc750` factory/vtable; double-buffer flip; `settings+0x164` live writer (`.text1` unscanned); live pointer link `singleton+0x50` ↔
  `"cBakedDiffTexArray"`; where the engine keeps generated mip levels before compression; engine material draw order inside a loop (viewer used ascending
  ID); `TerrainDefaultSimple` root gap and layer rule; Arctic grey rectangle; enum→DXGI conflict for `IslandBaseTexture`.
- Scene: writers of `node+0xc` `0x1000`/`0x2070`; mirror-byte population at chunk `+0x08/+0x09`.
- Surface: `cUpscaleMipBias`; `CompressLDR` non-identity form; `cTerrainSize` values; vertex `COLOR` channel order (decisive test listed §5.5);
  `…TilingRec` writer.
- Tint: retail binding of `cNodeTintMap` vs `cTerrainTintTex`; `cTintUVScale`; `TintsMap` vs `TintMapLevels/BaseTextureData`; why half scale; any tint bake shader.
- Node textures: `cNodeHeightMap` producer; `cNodeGranularityMap` generator (class 9); `(x, y, size)` → world units.
- Delivery: rows R2/R3/R4/R8, T3–T5 changes; `ActiveMap` consumer; Anno 117 profile.

## N. Not carried (tokens the coverage gate flags, dropped on purpose)

- **docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md** (5) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `terrain_baking.fx:360-367` 68147 `fun_141de7470` `functions_terrain_internal.fxh:54-68,147-168` `terrain_baking.fx:360-367`
- **docs/anno1800/archive/testings/RD3D-TERRAIN-BAKE.md** (154) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: 0x140000000 0x145201fe0 0x145f04e58 0xffffffff 145202920 `"cbterrainbaking"` `"cbterraincompress"` `"data/graphics/effects/default_height.png"` `"data/graphics/effects/default_normal.png"` `"data/graphics/effects/default_terrain_spec.png"` `(dev)` `(n+7)>>3` `(pass)` `(slot)` `*(dat_1462bc758+0x50+8*i)` `*(dat_1462bc758+0xc8)` `+0x10c` `+0x114` `+0x11c` `+0x120` `+0x174/+0x175/+0x176/+0x177` `+0x184` `+0x188` `+0x18c` `+0x190` `+0x20/+0x30/+0x40` `+0x50..0x68` `+0x50/+0x60/+0x70` `+0x7c` `+0x80/0x90/0xa0` `+0xb0/0xc0/0xd0` `+0xe0..+0x11b` `-readonly` `0x108..0x124` `0x124..0x190` `0x140000000` `0x141cdd150` `0x145201fe0` `0x14550d700` `0x14550ddac` `0x14550e9b0` `0x145f04e58` `0x1462bc690` `0x98..0xac` `0xb0..0x120` `_dat_14550e9c0` `a/(2b+a)` `begintechnique(4)` `begintechnique(n)` `bytemap::resize(w,h,alloc)` `called-from` `callers.java` `cb+0x04/+0x08` `cb+0x10/+0x14` `cb+0x80/+0x84` `cbterrainbaking+0x90` `cell+0x70` `chunklevels::findpagetexture(...)` `cmipgen*` `cmipgendiffuse/height/gloss/normal` `compressnode+0x60` `crenderengine` `cstreamedtexture::updatebasetexturedata(rect,src)` `cterrainbakenode::bake(desc)` `cterrainbakenode::bakematerialdiffuse(mat)` `cterrainbakenode::bakematerialgrit(mat)` `cterrainbakenode::bakematerials` `cterrainbakenode::bakematerials()` `cterrainbakenode::bindmaterial(mat)` `cterrainbakenode::collectgroundmaterials(flag)` `cterrainbakenode::isready()` `cterrainbakenode::uploadconstants` `cterrainbakenode::uploadconstants()` `cterraincompressnode+0x8` `cterraincompressnode::bindmaterial(mat)` `cterraincompressnode::compress` `cterrainisland::checkmaterialsloaded()` `cterrainisland::createbakedtextures()` `cterrainisland::creatematerialalphatexture(flag)` `cterrainisland::creatematerialidtexture(flag)` `cterrainisland::init(desc)` `desc+0x10` `desc+0x48` `desc+0x4c` `desc+0x50` `desc+0x54` `desc[0]..desc[1]` `dev+0x128` `dev+0x130` `dev+0x150` `dev+0x178` `dev+0x180` `dev+0x210` `dev+0x50` `dev+0x98` `dev+0xa8` `dev+0xc8` `dev+0xd8/+0xe0` `dev+0xf0..+0x108` `device->vtbl[0x98](device,4)` `draw(6)` `endpass` `fun_141cdd150(effect,4)` `fun_141cdd430()` `fun_141dd3ae0` `fun_141dd4c40` `fun_141ddba60` `fun_141de5840` `fun_141de6020` `fun_141e0e8a0` `island+0x368` `island+0x388` `island+0x3d8` `island+0x3f8` `island+0x44,0x48,0x4c,0` `island+0x448` `island+0x478` `island+0x4b8` `island+0x50,0x54,0x58,0` `island+0x5c,0x60,0x64,0` `island+0x68,0x6c,0x70,0` `island+0x680…` `island+0x680…0x6b0` `island+0x688` `island+0x690` `island+0x698` `island+0x6a0` `island+0x6a8` `island+0x6b0` `mat+0x108` `mat+0x110` `mat+0x118` `mat+0x20` `mat+0x40` `mat+0x60` `mat+0xac` `mat+0xd8..0xe0` `mat+0xf8` `node+0x60` `node+0x90..0xa8` `node+0x90/0x98/0xa0/0xa8` `pagetexture::createorreuse(...)` `pass+0x38` `quantbits[0]` `quantbits[1]` `quantbits[2]` `r32_*` `refto` `scalefactor[0]` `scalefactor[1]` `scalefactor[2]` `scalequant` `w*8` `…76a0`
- **docs/anno1800/audit/AUDIT-MATERIALS.md** (10) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `sequenceverification.cs:74-101` `--doc-save` `_benchmark` `campaign_moderate_*` `community_*` `docs/anno1800/archive/material-id-space-current.md` `materialsetfilename=data/config/engine/material_sets/colony02_01.xml` `moderate_*` `sequenceverification.cs:74-101` `terra_01_*`
- **docs/anno1800/engine/ANNO1800-MATERIAL-BLOCK-RULES.md** (2) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `cterrainisland+0x1c8` `docs/anno1800/readers/reader-rd3d-header.md`
- **docs/anno1800/engine/ANNO1800-SHIPPED-TERRAIN-EFFECT.md** (4) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `cbakeddiff/height/normal/spectexarray` `param_1+0x30` `shippedbake` `table[shadertype]`
- **docs/anno1800/engine/ENGINE-TERRAIN-BAKE-ARRAYS.md** (25) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: 0x140000000 0x141de5c34 0x141de5c3a 0x141ebe7 1067 `(u16)uvar4` `+0x28/+0x2c/+0x30` `+0x54` `+0x6c..` `.rdata` `0x100_0100` `0x140000000` `0x200_0200` `bakedterraintexarrayheight` `bakedterraintexarraynormal` `bakedterraintexarrayspec` `capstone` `depthorarraysize` `docs/anno1800/audit/live-read-2026-11-07.md` `fun_141de5840` `fun_141de7b60` `fun_141eb9dc0` `fun_141ebc8b0(desc)` `ghproj_anim.rep\idata\~index.dat` `gpterrainscene+0x70`
- **docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md** (2) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `src/islandeditor.viewer/rendering/dx12viewer.cs` `terrain/gritmap2`
- **docs/anno1800/engine/ENGINE-TERRAIN-PARITY-RUNTIME.md** (32) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `terrain.fxh:1172-1187` `terrain.fxh:1178` `terrain.fxh:1178-1185` `terrain.fxh:1201` `terrain_baking.fx:349-357` `terrain_baking.fx:364` `terrain_baking.fx:367` `terrain_compress.fx:26` `terrain_compress.fx:47` 357366 `(b0,b1,b2)` `(b2,b1,b0)` `(float)(int8)chunk+0x09` `b8g8r8a8_unorm` `ctx+0x2c` `docs/anno1800/engine/engine-terrain-parity-bake.md` `docs/anno1800/engine/engine-terrain-splat.md` `docs/anno1800/engine/shader-source-map.md` `in_rcx+0x60` `samplebias(cupscalemipbias)` `terrain.fxh:1172-1187` `terrain.fxh:1178` `terrain.fxh:1201` `terrain.fxh:1264,1161` `terrain.fxh:888-891,1228` `terrain_baking.fx:349-357,366-368` `terrain_baking.fx:364` `terrain_baking.fx:367` `terrain_compress.fx:26` `terrain_compress.fx:47,306` `terrainmesh.cliff` `vsoutput`
- **docs/anno1800/engine/ENGINE-TERRAIN-SCENE-GRAPH.md** (5) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: 0x140000000 `!cl` `.rdata` `0x140000000` `[rsp+0x34]`
- **docs/anno1800/engine/ENGINE-TERRAIN-SPLAT.md** (83) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: 0x140000000 `constants_terrain.fxh:41-49` `constants_terrain.fxh:58-61` `functions_terrain_internal.fxh:54-69` `prop_generate.fx:403` `terrain-bake.md:16` `terrain-bake.md:25` `terrain-bake.md:268` `terrain.fxh:1056-1079` `terrain.fxh:1058-1076` `terrain_baking.fx:1081-1109` `terrain_baking.fx:1155-1205` `terrain_baking.fx:203` `terrain_baking.fx:285-298` `terrain_baking.fx:293` `terrain_baking.fx:315-318` 1057 1059 1061 1063 1065 1067 1069 1070 1079 1082 1084 1085 1086 1088 1089 1092 1094 1095 1096 1097 1099 1100 1101 1102 1103 1106 1108 1109 272536 293390 `*(node_context+0x2c)` `0x140000000` `allow_render_target` `anno_lock_wait=180` `constants_terrain.fxh:41-49` `constants_terrain.fxh:58-61` `d3d12_resource_desc` `depthorarraysize` `docs/anno1800/audit/all-island-tests.md` `docs/anno1800/engine/terrain-bake.md` `docs/anno1800/engine/terrain-bake.md:16` `docs/anno1800/engine/terrain-bake.md:25` `docs/anno1800/engine/terrain-bake.md:268` `docs/anno1800/island/material-id-space.md` `docs/anno1800/readers/reader-dds.md` `fun_141ebe620` `functions_terrain_internal.fxh:54-69` `ghproj_splat` `lockexception` `meshes/*.tmc` `pass+0x108` `pass+0x88` `prop_generate.fx:403` `src/islandeditor.core/data/terrainvertexattributecodec.cs` `src_alpha/inv_src_alpha` `sv_target(0..3)` `terrain.fxh:1056-1079` `terrain.fxh:1058-1076` `terrain_baking.fx:1081-1109` `terrain_baking.fx:1155-1205` `terrain_baking.fx:203` `terrain_baking.fx:285-298` `terrain_baking.fx:293,390` `terrain_baking.fx:315-318` `terrainmaterialcell.alphaweights` `texcoord-u/v` `vtable[0x18]`
- **docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md** (92) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: 3.10 3.12 3.13 3.14 `functions_pbr_lighting.fxh:356-375` `functions_pbr_lighting.fxh:413` `functions_terrain.fxh:176-179` `functions_terrain.fxh:314` `functions_terrain.fxh:369` `functions_terrain.fxh:387` `functions_terrain.fxh:410-436` `functions_terrain.fxh:438` `functions_terrain.fxh:450` `functions_terrain.fxh:497` `functions_terrain.fxh:524` `functions_terrain_internal.fxh:107-168` `terrain.fxh:1104-1139` `terrain.fxh:1441-1450` `terrain.fxh:1731` `terrain.fxh:538-623` `terrain_compress.fx:26` `terrain_compress.fx:734-740` `terrain_compress.fx:758` `%temp%\opencode\annore\corpus\named.c` `(rota,rotb,transx)` `(rotc,rotd,transz)` `(t,n,b)` `06_psterrain.asm:1050-1053` `16*(ax,ay,az)` `applyscattering` `asm:1004` `asm:1005-1010` `asm:1048` `asm:1053` `asm:1128-1197` `asm:1208` `asm:396-404` `asm:412-425` `asm:432-434` `asm:452-464` `asm:471-490` `asm:491-505` `asm:506-507` `asm:546-549` `asm:591-592` `asm:591-619` `asm:607-609` `asm:647-686` `asm:687-703` `asm:line` `dcl_input_ps` `docs/anno1800/engine/engine-terrain-parity-runtime.md` `docs/anno1800/island/height-page.md` `docs/anno1800/island/material-id-space.md` `docs/anno1800/readers/reader-cttpage.md` `file:line` `functions_pbr_lighting.fxh:356-375` `functions_terrain.fxh:176-179` `functions_terrain.fxh:314` `functions_terrain.fxh:369` `functions_terrain.fxh:387` `functions_terrain.fxh:410-436` `functions_terrain.fxh:438` `functions_terrain.fxh:450` `functions_terrain.fxh:497` `functions_terrain.fxh:524` `functions_terrain_internal.fxh:107-168` `getanalyticallighting` `gritmap().g` `gritmap().r` `pages/normalmaps/<level>/<x>x<y>.ctt` `pi·albedo·radiance·max(n·l,ε)·ao` `pi·albedo·radiance·n·l·ao` `pow(·,2.2)` `pow(…,16)` `sat(n.y+slope)^16` `slushmap().r` `sv_position` `terrain.fxh:1104-1139` `terrain.fxh:1441-1450` `terrain.fxh:1731` `terrain.fxh:538-623` `terrain/gritmap2` `terrain_compress.fx:26` `terrain_compress.fx:734-740` `terrain_compress.fx:758` `v0.xy` `volumetric_scattering` `×albedo` `×ao` `×ndotl` `×pi`
- **docs/anno1800/engine/MATERIAL-SET-CROSS-REFERENCE.md** (26) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `dx12viewer.terrain.cs:692` `engine-terrain-parity-bake.md:40` `functions_terrain_internal.fxh:147-168` `materialsetparser.cs:42` `slopelayers.cs:122` `slopelayers.cs:123` `terrain.hlsl:740-741` `terrain.hlsl:749-756` `terrain.hlsl:765` `terrain.hlsl:783` `/31.0f` `data/config/engine/material_sets/*.xml` `docs/anno1800/engine/engine-terrain-parity-bake.md:40` `docs/anno1800/engine/material-sets-2026-11-11.csv` `dx12viewer.terrain.cs:692` `functions_terrain_internal.fxh:147-168` `gritenabled==0` `materialsetparser.cs:42` `slopelayers.cs:122` `slopelayers.cs:123` `src/islandeditor.viewer/terrain/terrainmaterialcolors.cs:296-317` `src/islandeditor.viewer/terrain/terrainmaterialcolors.slopelayers.cs:118-156` `terrain.hlsl:740-741` `terrain.hlsl:765` `terrain.hlsl:783` `type≠0`
- **docs/anno1800/engine/TERRAIN-BAKE-PORT.md** (17) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `constants_terrain.fxh:58-61` `terrain.fxh:582-583` `0x141ddfdd0` `constants_terrain.fxh:58-61` `docs/anno1800/audit/live-read-2026-11-07.md` `docs/anno1800/engine/terrain-bake.md` `island+0xdc` `loddistances` `mips*slice+mip` `scene+0x70..+0x78` `sv_target0` `terrain.fxh:1060/1078` `terrain.fxh:582-583` `terrainbakingdiff/height/normal/gloss0/1` `tree+0x30` `unpack_texcoord_u(positionos.w)` `unpack_texcoord_v(...)`
- **docs/anno1800/engine/TERRAIN-BAKE.md** (9) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `docs/anno1800/archive/material-id-space-current.md` `docs/anno1800/audit/all-island-tests.md` `sv_target(1)` `sv_target(2)` `sv_target(3)` `terrainbakingdiff0/1` `terrainbakinggloss0/1` `terrainbakingheight0/1` `terrainbakingnormal0/1`
- **docs/anno1800/island/MATERIAL-ID-SPACE.md** (13) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `functions_terrain_internal.fxh:147-168` `terrain_baking.fx:293` `0x141d0a770` `anno_lock_wait=180` `blocksize²` `corpus\range_141dd8000_141de4000.c` `docs/anno1800/archive/material-id-space-current.md` `docs/anno1800/audit/audit-materials.md` `fun_141dd6890` `functions_terrain_internal.fxh:147-168` `ghproj_targets` `lockexception` `terrain/materialalphas2`
- **docs/anno1800/island/TINT-COMPOSITION.md** (17) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: -1.000000 0.40 0.87 2.000000 2.200000 `"cbterrainnode"` `"cnodetintmap"` `_gamedata/*/tintmaps/*/*.dds` `albedo*tint` `c:\users\vadim\appdata\local\temp\opencode\annore\corpus\renderer.c` `docs/anno1800/audit/dds-inventory.md` `docs\anno1800\reference\testings\render-improvements.md:273` `texcoord2` `tint/2` `tintatlas.build` `tintcolorsettings.gamma` `tinttexture.sample(...)`
- **docs/anno1800/readers/READER-CONTAINER-AND-TINT.md** (321) — reason: the `.a7m` RDA container half (§1–§6, §8–§11 container rows) is carried in `ANNO1800-01-CONTAINERS-FILEDB.md` §2.8 (with §2.1–§2.5, §3.4) and the DXGI sub-table of the DDS parser in `ANNO1800-05-TEXTURES-DDS-PNG.md` §2.4 (##### 3.1–3.6); gate 2026-11-27: 307+135 of those tokens present in 01/05/09/water without doc 10. Tokens: 0x140000000 0x14004e8b0 0x14006ba80 0x140074c90 0x140075550 0x140075690 0x140075720 0x140075b10 0x140076290 0x1400762ab 0x140076391 0x140076620 0x140076650 0x140076680 0x1400766a0 0x1400766c0 0x140076d80 0x140076d95 0x140076d9c 0x140076da5 0x140076da8 0x140076dae 0x140076df8 0x140076e04 0x140076e5b 0x140076e62 0x140076e7c 0x140076ea0 0x140076eb6 0x140076ebd 0x140076ec0 0x140076ec3 0x140076edb 0x140076ee2 0x140076eeb 0x140076eee 0x140076efe 0x140076f0a 0x140076f13 0x140076f1a 0x140076f1c 0x140076f26 0x140076f33 0x140076f3c 0x140076f57 0x140076f67 0x140076f80 0x140076f94 0x140076fb0 0x140076fe4 0x140076fe7 0x140076fea 0x140076ff4 0x140076ffb 0x140077001 0x140077008 0x14007700c 0x140077016 0x140077029 0x14007702c 0x140077032 0x14007704b 0x14007705f 0x14007706b 0x140077075 0x14007707a 0x140077086 0x140077099 0x14007709c 0x1400770a3 0x1400770c4 0x140077110 0x140077148 0x140077152 0x140077195 0x140077198 0x1400771bb 0x1400771c6 0x1400771ce 0x140077212 0x140077239 0x140077248 0x14007725c 0x14007e480 0x14007e6bf 0x14007e6e2 0x14007e771 0x14007e7c7 0x14007e7d5 0x14007e7de 0x14007e7e5 0x14007e7e8 0x14007e7ef 0x14007e7fa 0x14007e809 0x14007e80d 0x14007e811 0x14007e815 0x14007e819 0x14007e856 0x14007e862 0x14007eb2e 0x14007f290 0x14007f2f8 0x14007f5f0 0x14007f870 0x140080500 0x140080740 0x140080910 0x140080e20 0x140080f30 0x140091830 0x140093560 0x1400935e0 0x140093856 0x140093859 0x14009385d 0x14009385f 0x140093863 0x140093865 0x140093870 0x14009389a 0x1400938b4 0x14009f700 0x14009f7bd 0x14009f7da 0x14009f998 0x14009f9dc 0x14009fa13 0x14009fb60 0x1400a03b0 0x1400a0db0 0x1400a0f20 0x1401667d0 0x1443d6124 0x1443d82b0 0x1443f7b00 0x144ec9518 0x145050360 0x145050388 0x14684dbd0 0x22662 0x322e 0x325620656c694620 0x4668d 0x635e8 0x656372756f736552 0x80000 0x989680 0xffffffff 11388 270947 58286 7777 `"gamedata.data"` `"rd3d.data"` `(ushort)dwwidth` `*(u64*)(node+0x20)` `+0x208/0x210/0x218/0x220/0x228` `+0x218` `+0x228` `+0x310` `+0x3a8` `+0x3b8` `+0x3c0` `+0x3e0` `+0x3f0` `+0x400` `+0x410` `+0x420` `+0x428` `-0x10` `0x00..0x11` `0x0000322e` `0x02` `0x03` `0x104` `0x140000000` `0x14006ba80(buf,size)` `0x140074c90` `0x140076290` `0x140076620` `0x140076650` `0x140076680` `0x1400766a0` `0x1400766c0` `0x140076d80` `0x140076d95` `0x140076d9c` `0x140076e5b` `0x140076ea0` `0x140076ee2` `0x140076f80` `0x140076ff4` `0x14007705f` `0x140077099` `0x140077110` `0x1400771ce` `0x14007e480` `0x14007e6e2` `0x14007e771` `0x14007e7de` `0x14007e7fa..0x14007e862` `0x14007f290` `0x14007f5f0` `0x14007f870` `0x140080500` `0x140080740` `0x140080910` `0x140080e20` `0x140093560` `0x1400935e0` `0x140093859` `0x14009385f` `0x14009f700` `0x14009f7bd` `0x14009fb60` `0x140166520` `0x141fcce39..0x141fcce91` `0x145050360` `0x145050388` `0x20..0x4b` `0x208/0x210/0x218` `0x21a3` `0x21c3` `0x22662` `0x310` `0x325620656c694620` `0x3c2b` `0x4668d` `0x4d` `0x4e` `0x54..0x57` `0x57` `0x58..0x6b` `0x5f` `0x62` `0x63` `0x635e8` `0x656372756f736552` `0x70..0x7f` `0x989680` `[dat_144ec9518]` `[this+0x428]` `[this+0x50]` `archive+0x3c0` `archive+0x3e0` `archive+0x410` `archive+0x420` `carchive+0x28` `carchive+0x50` `carchive+0xb0` `carchive_mount` `carchive_mountex` `carchive_readdirectory` `cfileio_open` `close()` `colony01_d_06.a7m` `colony01_m_06.a7m` `colony03_a01_01.a7m` `colony03_d_02.a7m` `d3d12.h` `ddpf_alphapixels` `ddpf_rgb` `dds_header_dxt10` `dds_header_dxt10.dxgiformat` `ddspf.dwflags` `desc[i].dataptr` `desc[i].sizebytes` `docs\anno1800\readers\reader-dds.md` `dwcaps2` `dwrgbbitcount` `dxt1/dxt3/dxt5/bc4u/bc5u/dx10(+dxgiformat)` `entry+0x220` `entry+0x228` `flags&1` `flags&2` `flags&4` `fun_140074c90` `fun_140075550` `fun_140075720()` `fun_140075b10` `fun_140077110` `fun_14007f290` `fun_140093560` `fun_1400935e0` `fun_140166520(dst,&dstlen,src,&srclen)` `fun_141fccaf0` `header+0x310` `jnz` `node+0x40` `open(path)` `origin==0` `page+0x65` `pathtrie_find` `pathtrie_insert` `rda_loadblock` `rda_nextblock` `rda_readheader` `rdsdk__cziputils__logerror` `read(0x10)` `read(compsize)` `readfile` `resourcedimension` `seek_set` `size()` `table[kind]` `tell` `tell()` `thunk_fun_14684dbd0` `trie+8` `uncompressedsize` `uncompsize` `ustack_3c` `vfs_open` `vfs_size` `vfs_stat` `wbits=15` `wchar_t[260]` `writefile` `−0x10`
- **docs/anno1800/reference/testings/RD3D-TERRAIN.md** (132) — reason: height sampler / `.ctt` pyramid / ray-cast (§4) are carried in `ANNO1800-09-TERRAIN-PAGES-MESH.md` §4.2–§4.5 (with §3.4–§3.6) and the water tags (§7) in `water/ANNO1800-WATER.md` §E9; the remaining tokens are cite-form variants of facts carried in §11. Tokens: 0x140000000 0x14004ee50 0x14009d580 0x141dbefac 0x141dc0000 0x141dce140 0x141dd43f0 0x141dd56b0 0x141dd87ba 0x141dea710 0x141e069c0 0x141e07770 0x141e07880 0x141e3dc80 0x141e40000 0x141e5fc20 0x141eaceb0 0x141ee3200 0x141ee6030 0x141ee7980 0x144c0af48 0x14509636c 0x14512aaac 0x145202ba4 0x3b800000 0x43000000 0xffffffffffffff00 `(2·w·scale+1)²` `(float)fun_141dd87c0(...)` `(virtual)` `(x,y,level)` `+0x278` `+0x44..+0x70` `+0x54` `+0x90..+0xc8` `...\common\session\session.cpp` `..\..\archive\testings\rd3d-classes.md` `0x140000000` `0x141dbefac` `0x141dc0000..0x141e40000` `0x141dd87c0..0x141dd87ba` `0x141e3dc80` `0x141e5fc20` `0x141eaceb0` `0x141ee3200` `0x141ee6030` `0x141ee7980` `0x144c0af48` `0x14550d480` `0x14550d580` `0x14550d604` `0x14550d694` `0x14550d700` `0x14550de08` `0x14550e03c` `0x14550e1b0` `0x14550e264` `0x14550e268` `0x14550e26c` `2·border` `[reg+0x70]` `[reg+0x7c]` `alphas/31.0` `called-from` `callers.java` `cell+0x38` `cell+0x58` `cheightpage::compresspages` `cheightpage::copylevelwithborder` `cheightpage::findcachedtexture(x,y,lvl)` `cheightpage::serializectt` `cheightpage::serializedelta` `cheightpage::serializetintorgrit` `chunklevels::m_benabled` `csessionterrain+0x78` `csessionterrain::buildheighttexture` `csessionterrain::buildheighttexture(rect)` `csessionterrain::checkmaterialsloaded` `csessionterrain::destroyvegetatemask` `csessionterrain::findisland(x,z)` `csessionterrain::getheight` `csessionterrain::getheight(x,z)` `csessionterrain::getheightex(x,z)` `csessionterrain::getnormal(x,z)` `csessionterrain::gettinttexture` `csessionterrain::m_pheighttexture` `csessionterrain::raycast` `csessionterrain::release` `cstreamedtexture::updatebasetexturedata(rect,src)` `cterrainisland*` `cterrainisland+0x4c0` `cterrainisland::addgroundobject` `cterrainisland::addgroundobject(x,y,lvl,matid,verts,n)` `cterrainisland::chunkloadctt` `cterrainisland::chunksavectt` `cterrainisland::cterrainisland` `cterrainisland::getheight(x,y)` `cterrainisland::getheightex(x,y)` `cterrainisland::getheightwithraycast(x,z)` `cterrainisland::getnormal(x,z)` `cterrainisland::init(desc)` `cterrainisland::loadmaterialset` `cterrainisland::raycast(o,d,hit,nrm,dist)` `cterrainisland::raycastnode` `cterrainisland::resolvepath(out,in)` `cterrainisland::setheightmapblock(x0,y0,w,h,int16*)` `cterrainisland::~cterrainisland` `cterrainmeshclustertree::collectnodes` `cterrainmeshclustertree::cull` `cterrainmeshclustertree::serialize` `data{w,h,map}` `fun_<addr>` `m_bhasgritslush` `m_btexturesvalid` `m_bvalid` `m_islands` `m_pvegetatemask` `memcpy` `pagea` `pagea::data` `param_5` `param_5*2` `quantbits[3]` `rd3d::csession::processresource` `scalefactor[3]` `str:` `this+0x2f0` `this+0x65` `uint16` `uvar6` `uvar6+1` `x>=0`
- **docs/anno1800/reference/testings/TERRAIN-MATERIAL-SET.md** (12) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `functions_terrain_internal.fxh:54-83` `include/functions_terrain_internal.fxh:54-83` `m_*.xml` `props/terrain_props/vegetation/grass/grass_moderate_02.prp` `…/flowers_moderate_01.prp` `…/flowers_moderate_02.prp` `…/flowers_moderate_03.prp` `…/flowers_moderate_04.prp` `…/flowers_moderate_05.prp` `…/grass_moderate_01.prp` `…/grass_moderate_04.prp` `…/grass_reed_moderate_01.prp`
- **docs/audit/DELIVERY-TERRAIN-2026-11-10.md** (89) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `anno1800-shipped-terrain-effect.md:22-24` `dx12viewer.terrain.cs:1346-1356` `dx12viewer.terrain.cs:461` `functions_terrain.fxh:95-126` `functions_terrain_internal.fxh:54-83` `islandsceneloader.cs:47-52` `meshpages.cs:113` `terrain.fxh:1172-1185` `terrain.fxh:1415-1417` `terrain.hlsl:885-886` `terrainheightpages.sampling.cs:19-22` `tintatlas.cs:200-216` `tintatlas.cs:246-304` `tintatlas.cs:405-431` `.../meshes/<l>/<x>x<y>.tmc` `.../tintmaps/<l>/<x>x<y>.dds` `<cliffdiffusetexture>` `<gritdiffusetexture>` `<gritdirection>` `<gritenabled>` `<gritslopethreshold>` `<island>.a7m|rd3d.data` `_pageinterior` `albedo.rgb+gloss` `allcovered` `anno1800-shipped-terrain-effect.md:22-24` `atlaspagesx/z` `clifftiling/alphasharpness/slope` `cscompressbc1/bc4` `data/config/engine/material_sets/<region>_01.xml` `data/dlc03/config/...` `decodemeshlevels` `detailtexture` `docs/audit/runtime-delivery.md` `dx12viewer.*.cs` `dx12viewer.pipelines.cs:compileterrainshader` `dx12viewer.terrain.cs:1346-1356` `dx12viewer.terrain.cs:461` `finestpagecells` `finestpageinterior` `functions_terrain.fxh:95-126` `functions_terrain_internal.fxh:54-83` `gamefiledbformat` `gameid` `gameprofiles.all` `gritmaptex.sample(anisomirrorsampler…)` `grittiling/alphasharpness/slope` `id3d12resource` `island-data-audit.md` `islandeditor.viewer/terrain/heightpagesynthesis.cs:13-91` `islandeditor.viewer/terrain/terraingritmap.cs:185-272` `islandsceneloader.cs:47-52` `load()` `m+0x100` `m+0x108` `m+0x110` `m+0x118` `m+0x84==0` `materialmapwidth/height` `materialmapwidth/height/blocksize` `meshpages.cs:113` `pagesize·2^l·unitscale` `reference/shaders/117` `sampletexture2d_upscaled(cnodetintmap…)` `saturate(albedo*tint)` `setpath` `shippedpipelines.cs` `slushdiffuse/normal/heighttexture` `slushtiling/alphasharpness/slope` `src/islandeditor.sequence/islandpages.cs:103-186` `subsurfacetiling/distortion/depth` `terrain.fxh:1172-1185` `terrain.hlsl:885-886` `terrain/*.cs` `terrain/activemap` `terrain/allnormalmaplevels/basetexturedata` `terrain/coarsedisplacementmap` `terrain/gritmap2` `terrain/materialalphas2` `terrain/slushmap` `terrain/tintmaplevels/basetexturedata` `terrain/tintsmap` `terrainheightpages.sampling.cs:19-22` `terrainmaterialcolors.shadertype` `this->texture` `tintatlas.cs:200-216` `tintatlas.cs:246-304` `tintatlas.cs:405-431` `width/height/map`
- **docs/audit/ENGINE-NODE-TEXTURES-2026-11-11.md** (6) — reason: cite-form variants (a narrower/wider line range or `asm:` prefix of a cite whose fact is carried in the body), shipped-file line numbers inside quoted code listings, self-paths of the superseded docs, Ghidra project/tool names and lock notes, and viewer `src` line refs carried in substance. Tokens: `<level>_<x>x<y>.band<n>` `<level>_<x>x<y>.base.u16` `docs/anno1800/reference/testings/rd3d-terrain.md:671` `docs/anno1800/tools/renderdoc-playbook.md` `node-dump-388\node-map.csv` `node-dump-388\node-textures-388.csv`

## Z. Proposed ledger rows (item | state | evidence | owner)

| item | state | evidence | owner |
|---|---|---|---|
| Material id space (`<ID>`, 5-bit, spatial join) | have | §1 | DS |
| All-301 alpha-live/declared audit | missing | §1.6 procedure | DS |
| Material-set selection by `Terrain/MaterialSetFileName` | have | §2.1, 203/98 | VW |
| Grit gate / cliff weights parity | have (fixed 2026-11-11) | §2.6 | VW |
| Slush layer | not needed (engine-dead) | §5.2 step 10 | — |
| Arctic ice effect / SSS | missing (spec array, cascades) | §2.4, §10.1 | VW |
| Enbesa vegetate overlay | missing (session mask source unknown) | §10 | DS |
| 4-array BC1/BC4 bake, slice pool 763 | have (opt-in shipped path) / missing (default path) | §4.6, §8, §10.2 | VW |
| Grit-splat + decal bake | missing | §4.4, §10.2 | VW |
| Tangent-space baked normal + bump (`NORMAL_MAP_INTENSITY` = 20) | missing in default path | §5.5 | VW |
| Per-node LOD draw (`RawChunks`) | missing | §6.2, §10 T5 | VW |
| Tint decode + page placement + coverage | have | §7 | VW |
| `TintsMap` / tint base raster fill | missing (A) | §10 R3/R4 | DS |
| `AllNormalMapLevels/BaseTextureData` normal fallback | missing (A) | §10 R2 | DS |
| Coarser-level normal pages / BC5 storage | missing (B) | §10 T3 | VW |
| `ActiveMap` read + print | missing (A) | §10 R8 | DS |
| Material-map dimension assert | missing (B) | §10 R1 | DS |
| `cNodeGranularityMap` | not shipped (class 9) | §9 | — |
| `cNodeHeightMap` producer | open | §9 | DS |

