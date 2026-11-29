# Anno 1800 — `.rdm` mesh and skeleton, `LowPolyData`, animation / skinning / cloth, prop model loading

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-15 (newest merged source; the BONELINK data read in the dispatch doc is 2026-11-27)
Supersedes: `anno1800/archive/testings/RD3D-ANIMATION.md`, `anno1800/island/PROP-MODELS.md`,        Superseded by: -
`anno1800/readers/READER-LOWPOLYDATA.md`, `anno1800/readers/READER-RDM.md`, `audit/READER-RDM-2026-11-10.md`
Primary elsewhere: `engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md` §4 (live — `.rdm` skeleton joints, inverse
bind pose, BONELINK placement). Prop pixel shading / prop draw → [`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md);
`.prp`/`.cfg` material keys → [`ANNO1800-03-CFG-OBJECT-CONFIG.md`](ANNO1800-03-CFG-OBJECT-CONFIG.md); DDS →
[`ANNO1800-05-TEXTURES-DDS-PNG.md`](ANNO1800-05-TEXTURES-DDS-PNG.md); FileDB (`.brp`) →
[`ANNO1800-01-CONTAINERS-FILEDB.md`](ANNO1800-01-CONTAINERS-FILEDB.md); renderer ids/passes →
[`ANNO1800-16-RENDERER-CORE.md`](ANNO1800-16-RENDERER-CORE.md); island `PropGrid` document →
[`ANNO1800-07-ISLAND-DOCUMENTS.md`](ANNO1800-07-ISLAND-DOCUMENTS.md).
Ledger rows: none yet — proposed rows in §Z

Everything here is Anno 1800 (`Anno1800.exe` `sha256 c323fd6b…50da1e7`, image base `0x140000000`). Labels:
**CONFIRMED** / **INFERRED** / **OPEN** / **NOT FOUND** / **UNKNOWN**, carried unchanged from the sources.

## 0. Section map

| old doc § | new § |
|---|---|
| READER-RDM §1 What the format carries | §1 |
| READER-RDM §2 Address map, §3 Direction | §2 |
| READER-RDM §4 Header, §5 Block framing; PROP-MODELS §4.1 Framing | §3 |
| READER-RDM §6 Root record; READER-RDM-2026 §1.1, §1.8; PROP-MODELS §4.2 | §4.1 |
| READER-RDM §7 `meta`; READER-RDM-2026 §1.2–§1.3; PROP-MODELS §4.3 | §4.2 |
| READER-RDM §8; READER-RDM-2026 §1.4–§1.5, §2; PROP-MODELS §4.4 | §4.3 |
| READER-RDM-2026 §1.6–§1.7, §3; PROP-MODELS §4.5 | §4.4 |
| READER-RDM-2026 §5 (255 divisor) | §4.5 |
| PROP-MODELS §4.6 uniform prop meshes | §4.6 |
| READER-RDM-2026 §6 LOD naming | §5 |
| READER-RDM §9, READER-RDM-2026 §4, §7, §9 viewer reader | §6 |
| READER-RDM-2026 §0 headline counts | §1 |
| RD3D-ANIMATION §0 How the pieces connect | §7.0 |
| RD3D-ANIMATION §2 Skeletal animation; dispatch doc §4 | §7.1–§7.8 |
| RD3D-ANIMATION §3 instancing | §7.9 |
| RD3D-ANIMATION §1, §4 cloth | §8 |
| RD3D-ANIMATION §5 time source | §7.10 |
| READER-LOWPOLYDATA §1–§5; PROP-MODELS §5 | §9 |
| PROP-MODELS §1–§3, §6–§8, §10 (prop load chain, `.prp`, textures, instances, recipe) | §10 (draw/shading → doc 12) |
| PROP-MODELS §9, READER-RDM §11, READER-RDM-2026 §8, RD3D-ANIMATION NOT FOUND | §O |
| reproduction blocks | §11 |

## 1. What the format carries (CONFIRMED, population 2026-11-10)

| quantity | count | basis |
|---|---:|---|
| shipped `.rdm` files | **23,790**, **1,349,965,932** bytes, 1.68 % of `maindata` bytes (`FORMAT-INVENTORY.md:16`) | `files\_index.tsv`, extracted with 0 failures |
| files with a `meta` payload (a mesh) | **21,450** | `meta != 0` |
| files with `meta == 0` (no mesh) | **2,340** | 2,338 animation clips (`metaAnim != 0`, rejected at `RdmMesh.cs:180-184`); 2 have no `metaAnim` either (`weaving_machine_simple_idle_01.rdm`, `stadium_fence_lod4.rdm`, rejected at `:185-188`, reported `no-meta-payload`) |
| block chain closes exactly (`size == 0x14 + Σ(8+count·stride)`) | **23,790 / 23,790** | `walk()` in `scan.py` |
| meshes the viewer reader decodes | **21,450** (one per file) | `RdmMesh.cs:190-263` |
| meshes the format carries | **25,361** (21,450 + 3,911 extra `meta` records) | §4.2 |
| meshes named by a shipped `.cfg`/`.prp` | 9,161 of 23,790 | 7,927 `.cfg` + 3,405 `.prp` scanned |
| reachable including the 5-level LOD ladder | 20,708 (87.0 %) | §5 |
| packed-vector bytes measured | 3,330,327 (800 meshes) | §4.5 |
| decoded positions reproduce `meta` bounds | 600 / 600 (max error 0.0) | §4.2 |

Headline gaps: **3,911 sub-meshes never decoded** (415 files, 120 named by a shipped `.cfg`/`.prp`), **2,328 skinned
meshes whose bone blocks are never decoded**, **1,434 meshes whose second `C` channel is decoded as the wrong kind of
value / dropped**. One `.rdm` serves static props, skinned props **and animation clips**.

Magic `RDM` + version byte + `u32 0x14` header size — `52 44 4d 01 14 00 00 00`. Version `1` (730/730 in the older
sample, `READER-AUDIT.md:69`; 21,450/21,450 in the population, `RdmMesh.cs:135-139`). Element type `3`/`5`; descriptor
storage `{5,6,7}`; interpretations `{0,2,4,6}`. Older 730-file sample figures: root stride 48 (508 files) / 52 (222);
`meta` stride 92 (`0x5c`) 730/730; element type 3 730/730; `meshInfo` `(1,28)` in 708 files and `(2,28)` in 22
(`READER-AUDIT.md:70-71`) — superseded by population counts (§C row 3).

## 2. Engine address map, with a direction verdict (CONFIRMED call tree)

Sizes/degrees from `engine-functions.tsv` (`body_bytes`, `fan_in`, `fan_out`, direct calls only).

| role | address | body | fan-in | fan-out | proof |
|---|---|---:|---:|---:|---|
| allocator / factory | `0x1442872F0` | 199 | 8 | 0 | called before the parse at `0x141edac80` (`READER-UNREAD-FORMATS.md:307`) |
| **parse entry** | `0x144287460` | 212 | 7 | 3 | copies the caller's bytes into a local vector (`FUN_14428a6e0(&vec, 0, bytes, bytes+size)`), calls `0x144287560`, frees (`ENGINE-STREAMING.md:467-469`) |
| **reader** | `0x144287560` | 3,162 | 1 | 16 | `ParseRdm(obj, buffer, size, name)`; byte-wise `'R'`/`'D'`/`'M'` compares (`ENGINE-STREAMING.md:408-425`) |
| per-`meta` handler / mesh object | `0x144288E80` | | | | one per element of `root+0x04`; allocates one mesh object per record (`ENGINE-STREAMING.md:457`, `chunk-18.c:138832`) |
| blob→material handler | `0x144288F40` | | | | per element of `root+0x08`, one 0x48-byte object (`ENGINE-STREAMING.md:458`, `chunk-18.c:138848`) |
| block framing helper | `0x144284610` | | | | count at `payload-8`, stride at `payload-4` (`READER-AUDIT.md:60`) |
| `meta` decoder | `0x144286700` | 1,246 | 1 | 9 | reads `param_3[0..5]` into `meta+0x44/+0x48/+0x40/+0x60` (`READER-AUDIT.md:59`) |
| descriptor-list reader | `0x144289E70` | | | | copies `count × 0x10` into `meta+0x20` (`READER-AUDIT.md:61`, `chunk-18.c:140663-140726`) |
| vertex stride | `0x144289870` | | | | `Σ` component bytes (`chunk-18.c:140367-140375`) |
| model-name strings | `0x144284850` | | | | copies `count` bytes stride 1 (`chunk-18.c:138099-138134`) |
| export-info strings | `0x144283ab0` | | | | two string blocks → two `std::string`s (`chunk-18.c:135842-135872`, called `:138995`) |
| 0x160-byte object for `root+0x18` | `0x144285280` | | | | `chunk-18.c:138944` |
| descriptor size/count | `0x1423A4200`, `0x1423A4140` | | | | `sizeTable[rec+4] * rec+0xC` (`READER-AUDIT.md:61`) |
| semantic matcher | `0x1423A4330` | | | | matches `param_5[0]` against the shader declaration (`READER-AUDIT.md:62`, `chunk-08.c:577745`) |
| bounds builder | `0x14239BD60` | | | | mins/maxes of `meta+0x7C…+0x90` (`READER-AUDIT.md:66`) |
| vertex size table | `.xtext 0x1454DAF50` | 10 × u32 | | | `[1,1,2,2,4,4,2,4,8,4]` for ids 0…9, byte dump |
| **root writer** | `0x144288360` | 2,004 | 1 | 9 | writes the container; first stores are the header, `*puVar2 = 0x14d4452` (`ENGINE-STREAMING.md:50, 380, 586`) |
| **`meta` writer** | `0x144286BE0` | 1,183 | 1 | 6 | writes the same six fields in the same order (`READER-AUDIT.md:59`; stores at `:5141, :5164, :5182`; emits shader id `chunk-18.c:138354`) |

Direction: no `doc+0x40` predicate is recorded for this chain (unlike `.tmc`, `READER-TMC-DIRECTION.md`); direction is
decided from the call tree: `0x144287460` is called by the prop mesh loader `0x141cd8a30` **immediately after**
`FUN_14009deb0` returns the file's bytes (`ENGINE-STREAMING.md:473-477`). **Reader: `0x144287460` → `0x144287560`.
Writers: `0x144288360`, `0x144286BE0`** — each with one caller; a one-caller write path producing the same field set
is the independent check on the field order. Not an absence proof: a polymorphic function found here must be settled
with the opposite-effects predicate. Citation defect: `READER-AUDIT.md:57` cites `ENGINE-STREAMING.md:344-358` for the
root writer — those lines are now `.tmc` vtable material (§C row 1).

Format is selected by content, not extension: at `0x141edac80` the first three bytes are tested for `RDM`; anything
else goes down the XML/`.rdp` path (`READER-UNREAD-FORMATS.md:307, 330-333`). No extension test recorded there.

## 3. Header (20 bytes) and block framing (CONFIRMED)

```c
if ((uint)((int)param_2[1] - (int)*param_2) < 0x14) return 0;   // needs >= 20 bytes
uStack_f8 = *puVar4;                    // +0x00 magic + +0x04
uStack_f0 = puVar4[1];                  // +0x08, +0x0C
uStack_e8 = (uint)puVar4[2];            // first payload offset
FUN_144283da0(&uStack_f8, &DAT_145f2e1a0, uStack_f8 >> 0x18, 1);   // swap by the version byte
if ((char)uStack_f8 != 'R') return 0;
if (uStack_f8._1_1_ != 'D') return 0;
if (uStack_f8._2_1_ != 'M') return 0;
if (uStack_f8._4_4_ != 0x14) return 0;  // header size
if ((int)uStack_f0 != 0) return 0;      // +0x08 must be 0
if (uStack_f0._4_4_ != 4) return 0;     // +0x0C must be 4
if (uStack_e8 < 9) return 0;            // first payload offset
```

(`ENGINE-STREAMING.md:410-425`, from `0x144287560`.) The byte-order swap is decided by the version byte
(`uStack_f8 >> 0x18`): `RDM` + `0x01` little-endian | `0x00` big-endian; both are legal. File layout:

```
0x00  char[4]  "RDM" + 0x01 | 0x00      0x04 u32 0x14      0x08 u32 0      0x0C u32 4
0x10  u32 root payload offset (0x1C)    0x14 u32 root count (1)            0x18 u32 root stride (48 or 52)
0x1C  root record
```

Every block is `u32 count; u32 stride; payload[count*stride]`; a 32-bit field is a **file offset to a payload** whose
header sits at `offset - 8`; `0` = null; blocks are packed, so `fileSize = 0x14 + Σ(8 + count*stride)`:

```c
uVar9 = *(uint *)((ulonglong)(uStack_130._4_4_ - 8) + *param_2);   // count at offset-8
uVar9 = *(uint *)((ulonglong)((uint)uStack_130 - 4) + lVar11);    // stride at offset-4
uVar17 = 0x34;  if ((int)uVar9 < 0x34) uVar17 = uVar9;            // root record, cap 52
uVar17 = 0x48;  if ((int)uVar9 < 0x48) uVar17 = uVar9;            // root+0x00 block, cap 72
```

(`ENGINE-STREAMING.md:427-445`.) Every read is bounds-checked, so a truncated file yields an **empty block, not a
crash** (`ENGINE-STREAMING.md:447-449`); a strict reader should report the truncation. The `0x34` cap explains strides
48 **or** 52. Early hand checks (PROP-MODELS): `tree_city_cypress_01_lod0.rdm` 17 blocks → ends at 0x2167 = 8,551 B
EXACT; `tree_moderate_var05_02_lod0.rdm` 16 blocks → 0x6787 = 26,503 B EXACT; `barrel_01_lod0.rdm` 17 blocks →
0x0CBB = 3,259 B EXACT. Walk of `tree_city_cypress_01_lod0.rdm`:

```
root@0x1C: exportInfo=0x54  meta=0x147  blobToMat=0x209C  skin=0  metaAnim=0
header at 0x13F: count=1 stride=92 → meta payload 0x147          ✔ = root+4
meta+0x00 = 0x1AB (ModelName)  → 0x1CF string block count=25 stride=1 → "tree_city_cypress_01_lod0"
meta+0x0C = 0x2C8 (vertex)     block header 0x2C0: count=204 stride=32;  0x2C8 + 204*32 = 0x1C48 ✔
meta+0x10 = 0x1C50 (indices)   block header 0x1C48: count=546 stride=2;  0x1C50 + 546*2 = 0x2094 ✔
                                (blobToMat payload 0x209C, header 0x2094)
meta+0x14 = 0x2A4 (meshInfo)   block header 0x29C: count=1 stride=28
```

## 4. Records

Swap specs (field types of each record, byte-dumped): `0x145f2e210` root, `0x145f2e2a0` VertId, `0x145f2e2e0`
indexFormat, `0x145f2e310` meshInfo, `0x145f2e360` meta, `0x145f2e410` skin, `0x145f2e940` exportInfo,
`0x145f2e980` modelName. Swap-spec table base `DAT_145f2e1a0`.

### 4.1 Root record (48 B; 12,722 files stride 48, 8,728 stride 52)

`0x145f2e210` lists 7 pointer fields (`+0x00 … +0x18`) then 5 u32 (`+0x1C … +0x2F`). `FUN_144287560` reads the count of
every pointer field and allocates one object per element (`chunk-18.c:138832, 138848, 138865, 138886, 138916, 138944`).
The root record is copied to `obj` with the `0x34` cap.

| field | off | present | viewer reader | engine evidence / destination |
|---|---|---:|---|---|
| `exportInfo` | +0x00 | **21,450 / 21,450** | **not read** | swap spec `0x145f2e940` (2 pointers + 16 u32); one record, `0x48` cap, `FUN_144283ab0(obj + 0x20, …)` (`chunk-18.c:138995`) |
| `meta` | +0x04 | 21,450 | read, `RdmMesh.cs:177` | loop calling `FUN_144286700` per element (`chunk-18.c:139023-139050`) — the mesh list |
| `blobToMat` | +0x08 | **21,450** | **not read** | `FUN_144288f40`, 0x48-byte object per element (`:139094` reads each 0x1C record) |
| `skin` | +0x0C | **2,328 (10.9 %)** | counted and its block header read into `SkinRecordCount`/`SkinRecordStride` (2026-11-29); the records are not evaluated (`RdmMesh.cs` → `Reporting.cs:88-100`) | 0x38-byte object per element (`chunk-18.c:138865`), swap spec `0x145f2e410` (1 pointer + 6 dwords); vector at `obj + 0x90` |
| `metaAnim` | +0x10 | **0 / 21,450** (all clips have `meta == 0`) | read only to classify clips | 0x40-byte object per element (`chunk-18.c:138886`); vector at `obj + 0xa8` |
| unnamed | +0x14 | **0** | not read | 0x38-byte object (`chunk-18.c:138916`); vector at `obj + 0xc0` |
| unnamed | +0x18 | **0** | not read | 0x160-byte object via `FUN_144285280` (`chunk-18.c:138944`); vector at `obj + 0xd8` |
| 5 × u32 | +0x1C…+0x2F | **all zero** | not read | typed `u32` |
| extra word | +0x30 | 8,728 files, **all zero** | not read | outside the 48-byte spec; `min(stride, 0x34)` copy (`chunk-18.c:138805-138816`) |

(`ENGINE-STREAMING.md:454-462` gives the per-element destinations.) Empty block = zero iterations, so a zero-length
skeleton parses. Blocks the viewer never touches, measured:

| block | files | content |
|---|---:|---|
| `exportInfo` | 21,450 (2 strings on 20,161, 1 on 115, none on 1,174) | first = the `.max` source path (2,569 distinct); second = exported material profile, **24 distinct**: `static_norm.rmp` 15,524, `animated_norm.rmp` 1,820, `vegetation_scale.rmp` 1,258, `static_cutout.rmp` 395, `unit_model_norm.rmp` 301, `cloth.rmp` 178, `cloth_with_damage.rmp` 177, `vegetation.rmp` 177, `Anno7_Portrait_Norm_Model.rmp` 83, … — a 100 %-populated classifier nothing reads |
| `blobToMat` | 21,450 (count 1→15,806 … 21→1) | material slots; count = `max(meshInfo.material)+1`; each 0x1C record points at a 0x30 record with a name and a `.psd`/`.png` string |
| `skin` | 2,328 (count 1→2,289, 2→16, … 11→4; stride 32) | bone data; viewer reads the block count/stride only (2026-11-29) and does not evaluate the records. File joints: dispatch doc §4 (`+0x0C` → 32-byte record per skeleton → 84-byte joints) |
| unnamed +0x14 / +0x18 | 0 | engine allocates objects; nothing ships |

`blobToMat` materials are **exporter leftovers**: stride 28 `u32 mat payload, 24 pad` → `mat` stride 48 `u32 nameString,
u32 pngString, 40 pad`; `tree_city_cypress_01_lod0` gives `name="23 - Default"`, `png="…/tree_city_cypress_diff.psd"`
(a 3ds Max path); `tree_moderate_var05_02_lod0` gives `name="_soap_factorymaterial57"`, no png. Do not drive shading
from `.rdm` materials — use the `.prp`/`.cfg` material.

### 4.2 `meta` — one record per mesh (stride 92 on 21,450/21,450)

`FUN_144287560` allocates **one mesh object per `meta` record** and calls `FUN_144286700` per record, so one record =
one mesh. Swap spec `0x145f2e360` = 6 pointers, `i32`, `f32×3`, `f32×3`, `u32×10`.

| field | off | present | lands at / reader | evidence |
|---|---|---:|---|---|
| `modelName` | +0x00 | 21,450 (1,180 decode to empty) | `RdmMesh.cs:197`, `Layout.cs:71-90` | `param_3[0]` (corpus `:4904`); `FUN_144284850` |
| `formatIdentifiers` | +0x04 | 21,450 | `meta+0x20` via `0x144289E70`; `RdmMesh.cs:198` | `param_3[1]` (`:4940`), `chunk-18.c:138135-138169` |
| `indexFormat` | +0x08 | 21,450 (never null) | `meta+0x40` (word 0 of a 20-byte record); `RdmMesh.cs:199, 244` | `param_3[2]` (`:4976`), `chunk-18.c:138171-138201` |
| `vertices` | +0x0C | 21,450 | `meta+0x44` vertexCount; `RdmMesh.cs:204` | `param_3[3]` (`:4877-4887`), count from `payload-8` (`chunk-18.c:138072-138082`) |
| `indices` | +0x10 | 21,450 | `meta+0x48` indexCount; `RdmMesh.cs:205` | `param_3[4]` (`:4888-4898`), `chunk-18.c:138083-138093` |
| `meshInfo` | +0x14 | 21,450 | `meta+0x60` (three dwords per element); `RdmMesh.cs:206` | `param_3[5]` (`:5007`), `chunk-18.c:138202-138254` |
| `skeletonIndex` i32 | +0x18 | `-1` on 19,122, `0` on 2,328 | **HAVE** (2026-11-29): read into `RdmMesh.SkeletonIndex` (`MetaSkeletonIndex`, first record's value); no skeleton evaluation consumes it yet | `chunk-18.c:138094` → mesh `+0x78`; default `-1` at `chunk-18.c:139882` (`FUN_144288e80`), written back `chunk-18.c:138309` |
| `boundsMin` f32×3 | +0x1C | 21,450 (7 degenerate) | `RdmMesh.cs:262` | `chunk-18.c:138095-138098` → mesh `+0x7C/+0x80/+0x84` |
| `boundsMax` f32×3 | +0x28 | 21,450 | `RdmMesh.cs:263` | → `+0x88/+0x8C/+0x90` |
| 10 × u32 | +0x34…+0x5B | **all zero** | not read | a 68-byte record would end at `+0x43` |

Bounds are authoritative (600 scanned meshes ≤20,000 vertices: decoded min/max = bounds, max abs error 0.0; PROP-MODELS:
98/98 prop meshes to 4 dp). Example `tree_city_cypress_01_lod0`: min `(-0.207764, -0.051514, -0.204834)`, max
`(0.207764, 1.027344, 0.204834)` — 0.42 wide, 1.08 tall, origin at the base; across 98 meshes `boundsMin.y` is within
±0.05 of 0 for 59, so the mesh origin is the placement point.

**Multi-mesh files (the biggest partial read).** `meta` count is 1 on 21,035 files and **>1 on 415** (2 → 245, 3 → 26,
4 → 45, … up to **261**): **3,911 meshes never decoded** — the viewer reads record 0 only (`RdmMesh.cs:190-263`, no
`meta + i*metaStride`).

| file | records | names |
|---|---:|---|
| `data/graphics/buildings/production/mining_08_slot_01/rdm/mining_08_slot_01_lod0.rdm` | 261 | `Box137`, `Box133`, … (24 verts each) |
| `data/graphics/buildings/special/harbor_14/rdm/harbor_14_lod0.rdm` | 4 | `small_tank_lod0`, `big_tank_lod0`, `medium_tank_lod0`, `harbor_14_lod0` (viewer draws only `small_tank_lod0`) |
| `data/graphics/campaign/buildings/courthouse/rdm/courthouse_01.rdm` | 24 | `Object343`, `Object344`, … |

120 of the 415 are named exactly by a shipped `.cfg`/`.prp`, carrying **1,139 of the 3,911** (`river_mine_slot_01_lod0`
22, `riverslot_waterpump_main_01_lod0` 175, `mining_07_slot_01_lod0` 258, `mining_08_structure_01_lod0` 194,
`courthouse_01/02/03` 24/61/28, `harbor_14_lod0` 6, `bridge_wood_colony02_01` 4, …). Both the placement path
(`PropModels.cs:466`) and the prop path (`PropModels.cs:119`) call `RdmMesh.Read` and get one mesh.

### 4.3 Vertex format

`formatIdentifiers` → `VertId` record, stride 24, swap spec `0x145f2e2a0` = 1 pointer + 1 dword + 4 dwords:

| field | off | present | reader | evidence |
|---|---|---:|---|---|
| descriptor container | +0x00 | 21,450 | `RdmMesh.Descriptors.cs:44` | `FUN_144289e70` copies `count × 0x10` |
| **shader id** | +0x04 | `0` on 19,122, `1` on 2,175, `15` on 4, `16` on 149 | **not read** | stored at mesh `+0x18` (`chunk-18.c:140677`); writer emits it |
| 4 × u32 | +0x08…+0x17 | all zero | not read | |

Shader id ≠ 0 on precisely the 2,328 skin-block files (`colour.py`); the viewer infers "skinned" from `root+0x0C != 0`,
which agrees on this corpus but is not the file's field. (PROP-MODELS read `+4` as "u8 shaderId, 19 bytes pad".)

Descriptor (swap spec `0x145f2e150` = 4 × u32; container stride 16 on 21,450/21,450; counts 1…13):

```
+0x00 u32 semantic      +0x04 u32 storage/type      +0x08 u32 interpretation      +0x0C u32 count
```

Stride = `Σ sizeTable[type] × count` with `0x1454DAF50 = [1, 1, 2, 2, 4, 4, 2, 4, 8, 4]` (ids 0…9): type `3` → 2 B
(u16), `5` → 4 B (u32 / packed 4×8-bit), `6` → 2 B (f16), `7` → 4 B (f32) (`READER-AUDIT.md:61-63`). The sum equals the
vertex block stride on **21,450/21,450** (`FUN_144289870` computes the same). `interpretation` is stored
(`Descriptors.cs:63`) and **never used** by the viewer; `0x1423A4200` selects the per-component converter from it
(`READER-AUDIT.md:76`; only `6` proven, `1/2/4/5` share `LAB_1423adfd0`). Interpretation names per PROP-MODELS: 0 float,
2 weights/colour, 4 colour, 6 packed normal.

Semantic ids are confirmed by the engine table at `0x1451fd4a0` (8 qwords, `0x1451fd4a0..d8`): `SV_POSITION`, `NORMAL`,
`TANGENT`, `BINORMAL`, `TEXCOORD`, `COLOR`, `BLENDWEIGHT`, `BLENDINDICES` = 0…7. No `LEA`/`imm64` reference to that base
was found; the code link is `FUN_1423a4330` (`chunk-08.c:577745`) matching `record[0]` against the shader declaration,
and `chunk-08.c:577790` also compares `record[4]` — a semantic index the file does not carry (occurrence-derived). The
same semantic list sits at `0x1451ec520..0x1451ec668` for the input-layout generator (§7.8).

Population (21,450 meshes, 110,149 descriptor records):

| semantic | id | files | storage seen | viewer decodes? |
|---|---:|---:|---|---|
| P position | 0 | 21,450 | 6 (f16×4) 21,038; 7 (f32×3) 412 | yes (`RdmMesh.Attributes.cs:46-48`) |
| N normal | 1 | 19,884 (19,473 as `storage 5, interp 6`) | 5 / 7 | yes (`:49-55`, `ReadNormal`) |
| G tangent | 2 | 19,870 | 5 / 7 | yes (`:56-58`) |
| B bitangent | 3 | 19,870 | 5 / 7 | yes (`:59-61`) |
| T uv | 4 | 21,054 (396 have none) | 6 (f16×2, 20,655) / 7 (f32×2, 556) | yes, **last T wins** (`:62-65`); 157 files carry 2 T → UV1 dropped |
| C colour | 5 | 3,016 files (4,465 records) | 5 only | **first C only** (`:66-79`) |
| W bone weights | 6 | 612 files (4 per vertex) | 5 only | **no** (`Attributes.cs:44-80` has no case 6) |
| I bone indices | 7 | 2,787 files (1, 3 or 4 per vertex) | 5 only | **no** |

Per-file sequences: `01234` 15,698 · `012347` 2,162 · `0123455` 1,435 · `045` 1,170 · `0` 396 (position-only cutouts,
e.g. `P4h` cutout volumes — doc 03 §3.4) · `012345` 265 · `0123477776666` 153 · `0123445` 133 · `0147` 13 · `01234455`
12 · `012344` 11 · `012344555` 1 · `014` 1.

Colour channels: none 18,434; `(interp 4,)` 1,568 (UNORM4 `/255`); `(interp 2, interp 6)` 1,434 (first UNORM4, second
**dropped**); `(interp 4, interp 4)` 13; `(interp 2, interp 2, interp 6)` 1. Byte alphabets (800 meshes): interp 2 uses
all 256 values, `0x00` 45 % — UNORM colour; interp 4 250 values, `0x00` 5 %; interp 6 uses **only 15…255**, low three
bits nearly constant (`0x0F,0x17,0x1F,0x27,…`), 4th byte never zero → a packed vector, not a colour. (Older figure: 129
meshes carry `type 5, interp 2` for the `C4b` channels; 717 meshes `type 5, interp 6`, 4 `type 7, interp 0` in the
sample.)

**No morph/VAT data in `.rdm`**: stride = descriptor sum on 21,450/21,450, so no unaccounted stream. Light probes live in
the `.brp` (§9), not `.rdm`.

Prop formats on the example island (PROP-MODELS): `P4h_N4b_G4b_B4b_T2h` stride **24**, 56 props (P f16×4 8 + N 4 + G 4 +
B 4 + T f16×2 4); `P4h_N4b_G4b_B4b_T2h_C4b_C4b` stride **32**, 42 props (+ C4b interp 2 + C4b interp 6). First vertex of
`tree_moderate_var05_02_lod0.rdm` (32 B at 0x2BC):

```
00..07  CE 9D 56 A1 F3 A8 00 00   P4h  (x,y,z,w as f16; w unused)
08..0B  80 FF 80 00               N4b  packed normal
0C..0F  80 80 FF 00               G4b  packed tangent
10..13  FF 80 80 00               B4b  packed bitangent
14..17  D4 3B 05 3A               T2h  uv as f16×2
18..1B  00 00 00 00               C4b  interpretation 2
1C..1F  6E 79 83 98               C4b  interpretation 6
```

Independent check: `rdm4-bin.exe` (`lukts30/rdm4`, the open-source `.rdm` ⇄ glTF converter) reports `Read 692 vertices
of type P4h_N4b_G4b_B4b_T2h_C4b_C4b (32 bytes)`, `mesh_count: 1`, `meshes: [MeshInstance { start_index_location: 0,
index_count: 1764, material: 0 }]`.

### 4.4 Indices and `meshInfo`

`indexFormat` (20 B, swap spec `0x145f2e2e0` = 1 + 4 × u32): word 0 = element type, `3` on 20,267, `5` on 1,183; words
1…4 all zero. The element type is a **storage id**, not a topology: the writer sizes the index block as
`sizeTable[elementType]` (`chunk-18.c:138457-138458`). Pairing `(3, stride 2)` 20,267, `(5, stride 4)` 1,183, no other
(`RdmMesh.cs:244-248`, `:211`). Index count divisible by 3: 21,450/21,450 → triangle lists only (no topology field; the
viewer hard-codes `TriangleList`, `Dx12Viewer.Props.cs:1153`). Max index < vertex count: 21,450/21,450 (not checked by the
viewer). Type 5 with > 65,535 vertices: 25 of 1,183 u32 files (1,158 carry u32 needlessly; `Reporting.cs:107-118`).
Largest mesh 320,064 vertices / 480,096 indices.

`meshInfo` (stride 28, swap spec `0x145f2e310` = 3 dwords + 4 × u32): `startIndexLocation`, `indexCount`, `material`
(`Instances.cs:53-55`; 14 distinct values, 0…12 and one 20; 8,360 records with start ≠ 0) + 16 B padding. Counts 1 →
16,149, 2 → 3,113, 3 → 1,610, … (24.7 % of meshes have >1 instance). `Σ meshInfo.indexCount == index count` on
21,450/21,450 (viewer falls back silently, `Instances.cs:73-79`). (`READER-AUDIT.md:65`: `{start@+0, count@+4,
material@+8}`; older text said "three dwords per `0xC`".)

### 4.5 The packed-vector rule (the 255 divisor) — UNKNOWN

1. **`2·b/127 − 1` is wrong for shipped normals**: mean `|v|` over **1,071,933** vectors (267 meshes) = **2.63670**;
   `2b/255-1` **0.98644**, `(b−128)/127` **0.98969**, `b/127-1` **0.99099** (`unitlen.py`). `divisor.py` mean
   `dot(vertexN, faceN)`: 0.9451 vs 0.7365.
2. **The byte alphabet excludes `0x00`** over 3,330,327 packed bytes (semantics 1/2/3): `0x00` 0 times; `0x01` 184,601;
   `0x80` 880,976; `0xFF` 279,850; values 1…255. An offset encoder `(b−128)/127` emits `1` for −1.0 and cannot emit `0`
   → the data points at the offset form.
3. **The engine's addressed packed converter is not the prop path**: `0x1423adfe0` = `divss xmm0,[0x14550de04]` (127.0,
   bytes `00 00 fe 42`) · `addss xmm0,xmm0` · `subss xmm0,[0x14550d868]` (1.0) · `ret` = `2x/127 − 1`; inverse
   `0x1423ae020` = `(x·0.5+0.5)·127` (`mulss 0.5 ; addss 0.5 ; mulss 127 ; minss`). They belong to the byte→byte
   re-quantiser selected by `FUN_14239c860` (`chunk-08.c:572042-572065`: cases 1/2/4/5 → `0x1423adfd0`, case 6 →
   `0x1423adfe0`); the older assumption that its `+0x24` is the descriptor `+0x08` is falsified by the data. The same
   `2x/127 - 1` divisor is used by the `LowPolyData` converter.

Rule: a single symmetric 8-bit rule in the family `(b−128)/127 … 2b/255−1` (≤ one LSB, ≤0.008 per component). Keeping
`2b/255−1` is acceptable if labelled and the measurement printed; `(b−128)/127` fits the alphabet better. **Do not**
"gate the packed decode on interpretation == 6" by adopting `2x/127−1` (READER-AUDIT §1.2 row 1) — it doubles every
normal. Settles it: the prop VS input declaration (`R8G8B8A8_UNORM` vs `SNORM`) or the PSO's `D3D12_INPUT_ELEMENT_DESC`
for semantic 1 — from the 1800 `.fxo` cache ([`ANNO1800-06-SHADERS-FXO.md`](ANNO1800-06-SHADERS-FXO.md)). The 4th byte
of N/G/B is **not padding**: over 1,179,600 vectors only `0`/`1` occur (N 63.8/36.2 %, G 65.1/34.9 %, B 72.8/27.2 %) —
meaning UNKNOWN. The old PROP-MODELS reading (`0x80 → 0.004`, `0xFF → 1.0`, `0x00 → -1.0`, example N
`(0.004, 1.0, 0.004, -1.0)`, "4th byte padding") is §C row 2.

### 4.6 What is uniform across `PropGrid` prop meshes (example island, 98 meshes)

`rootStride 48`, `metaStride 92`, `skeletonIndex -1`, `elementType 3` (u16), `meshInfo count 1` (start 0, whole
buffer, material 0), `blobToMat count 1`. Outside that set (skinned, u32 indices, multi-mesh) belongs to characters /
buildings and must raise a `RenderOmission`, not be mis-parsed. (PROP-MODELS also listed a "68-byte meta" variant
"carrying only 4" unknown words — not found in the population, §C row 3.)

## 5. LOD naming `<stem>_lodN` (CONFIRMED, population)

**20,117 of 23,790 paths carry `_lodN`**; 3,673 do not (`airship`/`logo`/destruction/UI). Reachable set: level 0 → 5,759,
1 → 3,695, 2 → 3,463, 3 → 2,687, 4 → 1,875; full corpus stems: 0 → 6,390, 1 → 4,338, 2 → 4,060, 3 → 3,116, 4 → 1,947,
**5 → 3, 7 → 1, 29 → 1**. `PropLod.LevelPath` (`PropLod.cs:17-22`) reproduces the engine (`0x141e7ec90`, marker
`_lod0.`, format `%ls_lod%u.rdm`); `PropModels.ReadLevelMeshes` (`PropModels.cs:1090-1121`) opens levels 1…4;
`PropLod.NotDrawn = 5` cites `141e503b1 mov ebx,5`.

Resolving every `.rdm` the `.cfg`/`.prp` corpus names (9,161) plus levels 0…4 → **20,708 reachable (87.0 %), 3,082
never opened (13.0 %)**: `_lod0` sibling exists but stem unnamed 1,207; no `_lod0` and unnamed 1,155; no `_lodN` and not
named 531; marker not at the end (`_lod0_cutout.rdm`, `_lod0_cloth.rdm`) 165; stem named from another directory 19;
**level ≥ 5: 5** (`wall_straight_01_lod005`, `res_sail_08_lod005`, `carpet_single_01_lod029`, `hill_med_02_lod007`,
`acacia_large_02_lod5`, none named — nothing lost). Real gaps: the 165 `_lodN_<suffix>.rdm` files and 609 stems with no
`_lod0` (1,326 files). 615 stems have a hole in `0..max`, handled by `NearestShipped`. Viewer rule (not an engine
finding): `LodSibling.Resolve` for `.cfg` MODELs naming a missing level (`fortress_square_01_02_lod0.rdm` →
`data/dlc06/…/fortress/rdm/fortress_square_01_02_lod{1..4}.rdm`; `wall_top_trim_01.rdm` →
`temple/rdm/wall_top_trim_01_lod{0..2}.rdm`), printed `RenderOmission placement LOD` — doc 03 §8.

## 6. The viewer reader (`src/IslandEditor.Viewer/Assets/RdmMesh*.cs`, `RdmMesh.Read` at `RdmMesh.cs:118`)

Six partial files (`process/REFACTOR-SPLIT.md`). **Not defective** (do not re-audit): block primitive and root triple
(`RdmMesh.Layout.cs:19-21, 57-64`; closes on 23,790/23,790); descriptor walk/stride/container hop (`Descriptors.cs:33-77`);
P/N/G/B/UV offsets (bounds error 0.0 on 600); element-type pairing and u32 indices; `meshInfo` slicing, merge order,
per-instance material (`Instances.cs:39-91`); clip classification (2,338, `meta == 0 && metaAnim != 0`); version guard.

What it drops, ranked: (1) `meta` records 1…N — 415 files / 3,911 meshes; (2) descriptor `interpretation` — 1,434 +
1,568 files; (3) packed rule and its 4th byte — 19,473 normal + 38,918 tangent/bitangent records, ≤0.008 per
component, flag on 27-36 % of vertices discarded; (4) skin block + `skeletonIndex` + `W`/`I` — 2,328 files (612 with
weights), bind pose only; (5) `exportInfo` — no classification signal; (6) `blobToMat` — no `meshInfo.material`
validation; (7) `VertId+0x04` shader id; (8) second `T` — 157 files; (9) degenerate bounds — 7 files.

Ranked fixes (2026-11-10, state after that not re-checked here):

| # | fix | file:line | evidence |
|---|---|---|---|
| F1 P0 | decode every `meta` record (`meta + i*metaStride`), one model per sub-mesh in `PropModels.cs:119` and `:466` | `RdmMesh.cs:190-263`, reads at `:197-202` | `chunk-18.c:138832`, `:139023-139050`; 120 files / 1,139 meshes incl. `harbor_14_lod0.rdm` (4), `mining_07_slot_01_lod0.rdm` (258) |
| F2 P1 | **PARTIAL** (2026-11-29): a second `C` is stored as `RdmVertex.Color1`/`HasColor1` instead of being dropped; the descriptor's `interpretation` field is still ignored, so the 2b/255−1 family is not applied per interpretation | `RdmMesh.Descriptors.cs:63`, `RdmMesh.Attributes.cs:66-79` | sequences above; keep the `2b/255−1` family for interp 6 |
| F3 P1 | name the packed rule and print its residual | `RdmMesh.Attributes.cs:122-126` (`UnpackSigned`), comment `:128-149`, prose at `:129`, `:179` | §4.5 |
| F4 P1 | **PARTIAL** (2026-11-29): the 4th byte of N/G/B is preserved in `RdmVertex.PackedFlags` (raw, OR of the three); its meaning is UNKNOWN and no consumer reads it yet | `RdmMesh.Attributes.cs:185-195` (`ReadPackedVector`), `:150-175` (`ReadNormal`) | 1,179,600 vectors |
| F5 P1 | **PARTIAL** (2026-11-29): `blobToMat` slot count is read into `RdmMesh.MaterialSlotCount` and an instance material at/above it prints `RO-RDM-MATERIAL`; `exportInfo` (`.rmp` + `.max`) is still not read | `RdmMesh.cs:177-179` | `FUN_144283ab0`, `FUN_144288f40` |
| F6 P1 | **PARTIAL** (2026-11-29): `skeletonIndex` (`RdmMesh.SkeletonIndex`) and the skin block header (`SkinRecordCount`/`SkinRecordStride`) are exposed and reported; `BoneIndices`/`BoneWeights` (semantic 6/7, storage 5) are still not vertex fields | `RdmMesh.Reporting.cs:88-100`, `Attributes.cs:44-80` | 2,328 files, 612 with weights |
| F7 P2 | keep `VertId+0x04` shader id; prefer it to `root+0x0C` | `RdmMesh.Descriptors.cs:44` (`U32(data, formatPayload)`) | `chunk-18.c:140677` |
| F8 P2 | **HAVE** (2026-11-29): the second `T` fills `RdmVertex.Uv1`/`HasUv1`; no shader consumes it yet | `RdmMesh.Attributes.cs:62-70` | 157 files; `FUN_1423a4330` compares `record[4]` |
| F9 P3 | **FIXED** (2026-11-29): `MetaMinStride = 0x34` (bounds end at `+0x33`); shipped `metaStride` 92 is unaffected | `RdmMesh.Layout.cs:44`, `RdmMesh.cs:263` | latent |
| F10 P3 | **FIXED** (2026-11-29): `UndecodableStorage` is tested before `DeclaredStride`, so an unknown storage reports `unsupported-storage` instead of a misleading stride mismatch | `RdmMesh.cs:223-237` | latent ("descriptor stride 0 does not match …") |
| F11 P3 | **HAVE** — `ReadVector3`/`ReadVector2` already return `Vector3.Zero`/`Vector2.Zero` in the default arm (`Attributes.cs:105`, `:117`); the row was stale (re-checked 2026-11-29) | `RdmMesh.Attributes.cs:100`, `:112` | latent (modded `P4h`→`P4b`) |
| F12 P3 | stop the silent whole-buffer fallback; check `material < blobToMat.Count`, `index < vertexCount` | `RdmMesh.Instances.cs:56-63` | all hold 21,450/21,450 |
| F13 P4 | **FIXED** (2026-11-29): min == max bounds print `RO-RDM-BOUNDS` instead of being used silently | `RdmMesh.cs:262-263` | `seagull_lod0/1/2.rdm`, `history_ornament_lod1/2/3/4.rdm` |
| F14 P4 | **FIXED** (2026-11-29): `ReadString` reports whether the hop resolved; the per-process summary prints `RO-RDM-NAME` with the count of empty model names | `RdmMesh.Layout.cs:76-84` | `FUN_144284850` on `(1, 28)` yields one garbage byte |

Older viewer notes (READER-RDM 2026-11-08): material instance record treated as `Materials[0]` when count/stride do not
fit (`audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md:240`); clips reported "RDM not decoded: animation clip, not a
mesh" — 17 of 200 sampled (`audit/file-survey-2026-11-07/file-survey.md:265`). Silent-skip risks on shipped data are
latent (storage only 5/6/7) but matter for modded files.

## 7. Skeletal animation, skinning and instancing (RD3D-ANIMATION, 2026-11-03, historical; `ghproj_anim`)

No usable RTTI: names are logged literals or vtable/ctor facts; the rest is marked inferred. Verbatim decompilations:
`RD3D-ANIMATION-DECOMPILED.txt` (55 `===== FUNCTION AT <addr> =====` blocks). Source tree literal
`D:\Projects\Anno7\Source\Components\RenderEngine\...`.

### 7.0 How the pieces connect

```
CRenderEngine renderer factory  FUN_141c3e920  (switch on renderer id)
   case 0x00 -> FUN_141d93480  CMiscRenderer  (vtable 0x1451fcbe0, object 0x8e8)   <-- models + bone palette + instancing
   case 0x02 -> vtable 0x1451fc0f0 (props renderer, object 0xe8)                    <-- props
   case 0x05 -> cloth renderer (vtable 0x1451fd108)                                 <-- cloth (corrected, §8)
   case 0x0f -> FUN_141d887f0  debug renderer (vtable 0x1451fcd60, object 0x150)
   case 0x10 -> FUN_141d8bdc0  ghost pass class (vtable 0x1451fce28, object 0x1c0)  <-- placement preview
CRDMeshManager   ctor FUN_142397940  (vtable 0x1452fa0b0)  -> .rdm meshes, animation instances, skeleton links
CClothManager    ctor FUN_141e504a0  (vtable 0x145208b38, global DAT_1462bc7f0)    -> CPU cloth solver
CMiscRenderer    global DAT_1462bc6b0 ; renderer-0x0f object global DAT_1462bc6e8
device DAT_1462bc810 ; effect/technique manager DAT_1462bc728 ; render graph DAT_1462bc210
frame/time state DAT_1462bc7d0 + 0x4d60   (+0x34 = frame index, +0x3c = time)
```

### 7.1 Animation descriptor — 0x28 bytes (`FUN_141dbd170`)

Name-keyed reader (`FUN_1400903e0` value by name, `FUN_140077d90` bool by name): `+0x08` `StartTime` (`DAT_1450df3b0`)
float, `+0x0c` `EndTime` (`DAT_14510ba68`) float, `+0x10` `GUID` (`DAT_1450580ec`), `+0x14` `Looped` bool, `+0x18`
`ModelID`, `+0x1c` `SkeletonID`, `+0x20` `BoneID`. (Source titled it the "`.rdm` animation descriptor"; the reader is
name-keyed, i.e. a config/document reader, not the binary `.rdm` walk — INFERRED.) `CRDMeshManager` (ctor
`0x142397940`, vtable `0x1452fa0b0`) owns the instances: critical-section literal
`CRDMeshManager::m_AnimationInstanceCriticalSection` (`0x1452fa030`), name `SkeletonLinks` (`0x1452fa068`) at `+0xc8`.

### 7.2 Animation instance and tracks

Per-instance object (also at renderer-instance `+0x60`), updated per frame by `FUN_141cab980` and `FUN_142399c10`:
`+0x18 / +0x20` vector of **0x20-byte pose accumulators** per sub-object (`FUN_142399c10`, `FUN_142399ea0`); `+0x30`
`std::map` of tracks (`FUN_142399ab0`); `+0x10` model/mesh, `+0x10->+0x90` per-sub-object bone-link arrays; `+0x60`
animation container. Accumulator: `+0x00` pointer to `count × 0x1c` per-bone values, `+0x08` end, `+0x18` accumulated
weight; per-bone value = 0x1c B = `float3 translation; float4 quaternion;` (`pfVar9 += 7`; translation `pfVar9[-5..-3]`,
quaternion `pfVar9[-2..+1]`).

Track payload: `+0x10` clip pointer (0x28 descriptor), `+0x18` start frame, `+0x1c` end frame (expired when `<` current
frame), `+0x24` speed, `+0x28` weight scale, `+0x30` current time, `+0x34` last frame, `+0x38` blend start / `+0x3c`
blend length, `+0x40`/`+0x44` blend-from/-to weight, `+0x48` resulting weight. Advance:
`t += (frame - lastFrame) * speed; f = clamp((frame - blendStart)/blendLen, 0,1); weight = ((1-f)*w0 + f*w1) * weightScale;`
accumulated into `acc+0x18`, channel sampled by `FUN_142398f80`.

### 7.3 Skeleton links — 0x58 bytes (runtime)

Pool `FUN_1423aab60`: blocks of `0x800 × 0x58` (`0x2c008`). Fields (`FUN_142399ea0`, `FUN_14239c340`, `FUN_142399c10`):
`+0x00` float3 local translation (scaled by `1/weight`), `+0x0c` float4 quaternion (re-normalized), `+0x3c` int32 parent,
**-1 = root**, `+0x40` float3 link/bounds centre, `+0x4c` float3 extent; `+0x1c..+0x3c` NOT RESOLVED. The authored
joint block is read by `FUN_141c15fc0` / `FUN_141c272f0` / `FUN_141c2d860`: `ParentJointOffset`, `ChildJointOffsetOS`,
`Stiffness` (float `+0x00`, vec3s `+0x04`, `+0x0c`) — Anno's "stiffness" joints / cloth constraints.

### 7.4 `.rdm` skeleton joints in the file (dispatch doc §4, 2026-11-27 — primary there)

Root `+0x0C` → one 32-byte record per skeleton → block of **84-byte joints** (name, float3 translation, float4 quaternion,
int32 parent, two float3); a joint is its **inverse bind pose**; BONELINK places parts at `ModelID` frame ∘ bone rest
pose (`src/IslandEditor.Viewer/Assets/RdmSkeleton.cs`). Not repeated here — see the dispatch doc §4. (READER-RDM-2026

**Root-skin record (2026-11-28).** The 32-byte record's first int (`+0x00`) is the joints-block offset
(the viewer uses it: `RdmSkeleton.Read` → `Block`). The other 28 bytes are byte-swapped according to the
spec at `0x145f2e410` (pairs `(9,1)`, `(4,6)`, …; refs `0x144287c2c`, `0x1442886a1`). The semantic fields
(name/ID/mirror) are **not decoded**; no mirror field is in this record or the quaternion so far.
§8.8 had the 84 B joint stride as "per earlier notes, not established" and the skin swap spec `0x145f2e410` covering
only 28 of 32 bytes; §C row 6.)

### 7.4a `.rdm` animation clip file (2026-11-28, CONFIRMED on the shipped bytes and on the engine's reader)

The clips a `.cfg` lists under `<Animations>` are RDM files with `meta=0` and a `metaAnim` payload; the
mesh reader rejects them as non-geometry. `src/IslandEditor.Viewer/Assets/RdmAnimation.cs` reads the
shape, and both halves are established two ways:

| field | offset | meaning | engine evidence |
|---|---|---|---|
| metaAnim record | `+0x00` | model-name block | `FUN_144283150` first `string` read (`0x144283150`, reached from `ParseRdm 0x144287560` root `+0x10`, cap `0x40`) |
| | `+0x04` | track block | the vector at record `+0x20`, read by `FUN_1442837a0` (cap `0x18`) |
| | `+0x08` | **duration in milliseconds** | stored at runtime `+0x38`; the sampler `0x142398f80` reads `(float)*(int*)(+0x38)` as the wrap period and passes `time * 0.001` to `0x142399210` |
| | `+0x0C` | **authoring frame rate** (15 on every measured clip) | stored at runtime `+0x3C`; key times are multiples of 1/15 s |
| track record | `+0x00` | bone name block | `FUN_1442837a0` |
| | `+0x04` | key block | same |
| key record | `+0x00` | quaternion `xyzw` | `0x142399210` reads it, negates `w`, and nlerps with hemisphere correction (`0x141420b10`) |
| | `+0x10` | translation `xyz` | `0x142399210` lerps it |
| | `+0x1C` | time in seconds | `0x142399210` binary-searches it, so a block must be sorted |

Measured over five shipped clips: `fishing_boat_walk_01.rdm` (2,380 B) 15 tracks / duration 12,000 /
15 fps / last key 12.0 s; `heavy_10_module_work01.rdm` 2 / 10,000 / 15 / 10.0; `railway_01_walk01.rdm`
8 / 1,000 / 15 / 1.0; `airships_walk01.rdm` 5 / 3,333 / 15 / 3.333; `stand_normal_01.rdm` (resident
biped) **32 tracks** with 15 at `+0x0C`. The track count therefore comes from the track block, never
from `+0x0C`; a reader that trusts `+0x0C` as a count rejects the biped clip.

**Population (2026-11-28, all 23,790 `.rdm`, `IslandViewer --animation-audit`): 2,338 clips read,
2,476 object records (42 clips carry more than one), 59,853 tracks, 10,110,186 keys, 0 rejects.** The
last key time equals the `+0x08` duration within two authored frames on **2,476/2,476** records, which
settles that field. The frame rate is **not** a constant: 15 fps on 2,029 records, 30 on 408, and a tail
of 1/4/5/8/10/18/20/25/40/45/60/78/100. A **null model-name pointer is legal**
(`workshop_01_work_01.rdm` names only its tracks; the engine's readers skip a pointer below 9), and 34
object records repeat a track name — the reader keeps both, and which one the sampler uses is open.
Evidence: `docs/evidence/ANNO1800-ANIMATION-CLIPS-2026-11-28.md`.

The reader validates every block and never invents a pose; the tests build a synthetic clip, read 32
tracks at 15 fps, read three objects, read a null model name, and reject a mesh clip, a bad version and
unsorted keys. **The pose composition is not settled** — see §7.4b. Wiring the sampled pose into
`cModelMatrixBuffer` is still open (ledger row `skinned animation`).

**The config side (2026-11-28).** `ObjectConfig` now carries a MODEL's `<Animations>` list
(`ObjectModel.Animations`, fields `FileName`/`LoopCount`/`Scale`, serializer `0x141c8ba80`), which it
previously dropped. The population census (`IslandViewer --animation-audit`): **1,818 of 7,889 configs
carry animations; 5,998 MODELs name 37,042 clip entries, 37,038 resolve and 4 do not** (all four under
`test_data/graphics/dummy/carsten/…`, dev assets absent from retail); **37,032 of the 37,038 are on a
mesh with a skin block**, 6 on a rigid mesh. So playback is a skeletal problem for 99.98 % of the
authored clips, not a rigid-transform one. Evidence:
`docs/evidence/ANNO1800-ANIMATION-CFG-CENSUS-2026-11-28.md`.

### 7.4b The pose convention — **RESOLVED 2026-11-28**, from an independent decoder

`lukts30/rdm4` (MIT, a working `.rdm` ⇄ glTF converter with animation support) states the convention in
code: `add_skin` computes the joint's runtime translation as **−R(q)·t** with the rotation **as stored**,
`put_joint_nodes` treats the stored joint as a **global** bind (`bind = T(−R(q)t)·R(q)`, inverse = its
inverse, local = `inv(parent_bind)·child_bind`), and `put_rdm_anim` writes each frame as the joint's
**local** transform with the quaternion's **w negated**. Implemented in
`src/IslandEditor.Viewer/Assets/RdmPose.cs` and checked with `IslandViewer --pose-audit`:

| mesh + clip | joints | first frame palette | verdict |
|---|---|---:|---|
| `fishing_boat_lod0` + `fishing_boat_walk_01` | 15/15 | mean **0.00°**, max 0.03° | exact |
| `heavy_10_module_drill_lod0` + `heavy_10_module_work01` | 2/2 | **0.00°** | exact |
| resident biped + `stand_normal_01` (shared clip) | 31/31 | mean 99.92° | the clip's root frame is identity, the mesh's is ±90° |

The earlier reading here (`rest = inverse(T(t)·R(q))`, i.e. `q⁻¹`, `−(q⁻¹·t)`) agrees with the new one on
Y-only rigs — that is why the y chain matched in §4 — and differs on X/Z, which produced the "mirrored
joints" conclusion (now understood as the wrong rotation direction, not a reflection). The biped row is a
**clip/mesh pairing** issue (the shared clip's root frame), not a pose-math one; it needs the engine's
animation binding (`GUID`/`SkeletonID`/`BoneID` on the ANIMATION record), not a correction to the pose.
Evidence: `docs/evidence/ANNO1800-RDM-POSE-CONVENTION-2026-11-28.md`.

Still open: `RdmSkeleton.RestPose` (BONELINK placement) **migrated to this convention** (rotation as stored,
translation `−R(q)·t`; the class doc and §4 corrected). No resolved BONELINK placement was found on the
sampled islands to A/B the visual (every BONELINK line there is "ModelID 0 names no MODEL"), so the
migration is justified by the pose-audit evidence, not by its own frame diff — that A/B is the follow-up.
`RdmPose` also drives the playback palettes (§7.4d), which is frame-diff proven.

**Engine-side composition (2026-11-28, CONFIRMED, `FUN_142399ea0`).** The engine does **not** drop the clip
root, replace it with the bind, or apply a fixed correction. For each joint it builds the local 3×4 from the
sampled quaternion/translation and multiplies by the parent's composed matrix; when the joint's parent
(`link+0x3c`) is `-1` the parent is `param_4`, the caller's matrix (`142399ea0` lines 155–181, the
`CMP ... -1` arm); otherwise it is the parent joint's already-composed matrix (the other arm, lines 183–208).
With accumulated weight 0 every joint receives `param_4` unchanged (lines 61–87). So the clip root is the
root joint's local, exactly like any other bone. Two callers differ only in `param_4`: `FUN_14239c340`
passes the **identity** `0x145e64e90` (`14239c57c LEA R9,[0x145e64e90]`) and then measures the posed bounds;
the render path `FUN_141cac500` passes its own `param_2` (prologue `141cac50a MOV [RSP+0x10],RDX`, saved
argument homes; read back at `141cac6a7 MOV R9,[RSP+0x88]`), and its caller `FUN_141cabde0` sets that
argument with `141cac31d LEA RDX,[RSP+0x50]` before `141cac325 CALL 0x141cac500` — a matrix it builds in
its own frame. What that matrix is (object world, or object × root bind) is the next step. The ±90° biped
offset therefore cannot be a root "correction" in this function: it must come from the post-multiply (the
stored inverse bind) or from that caller matrix.

### 7.4d Playback in the viewer (2026-11-28, frame diff)

`ShippedModelAnimation` resolves a placed MODEL part's first playable clip from the config that authored
it, keeps only a pairing whose first frame reproduces the bind (≤ 2°, the §7.4b check), and
`Dx12Viewer.ShippedModelPbr` writes `palette[bone] · world` per bone instead of the instance matrix.
`ISLAND_MODEL_ANIM=0` is the A/B arm (rest pose). On `moderate_3rdparty06_01`, 5 of 14 skinned parts play:
the kontor's 0.3 s idle, a fishing rod (8.4 s), the harbour crane's 23.3 s work cycle and two fishing
boats (12 s); the nine biped parts are refused because every resident clip is 126–180° from the bind at
its first frame (the shared clip's root frame). Frame diff at a fixed scene time, animation on vs off:
**112 of 921,600 pixels differ (0.012 %), max delta 153, one small object's bbox** — the rest of the frame
is pixel-identical. Not applied: `LoopCount`/`Scale`, clip blending, root motion. Evidence:
`docs/evidence/ANNO1800-ANIMATION-PLAYBACK-2026-11-28.md`.

Across six islands, one per world-size class, playback runs wherever a skinned part is placed, with 0–5
animated parts each (`moderate_3rdparty06_01` 5/14, `colony03_3rdparty09_01` 1/5, `moderate_c_01` 1/4, the
other three place none). The authored population is dominated by the biped family, which stays refused: a
root-frame correction (`R(root_bind)·frame`) cuts its palette deviation from 99.9° to 34.7° but leaves the
mesh stretched in depth, because the shared clips were authored on a rig (`pionier03_LOD2`) that does not
ship. The source skeleton the retarget needs is not in the installation; the engine resolves it at bind
time (`0x141dbd170`). Evidence: `docs/evidence/ANNO1800-ANIMATION-PLAYBACK-SAMPLE-2026-11-28.md`.

The sampler is fully decoded: `0x142399210` returns the local TRS of one bone, and `FUN_142399ea0`
composes those locals down the parent chain from the file's skeleton (`skin` block, §7.4) into a 3×4
row-vector matrix, with the object matrix as the root's parent. The **space** the clip's locals are in
is what remains open. Measured:

- For a flat rig, the clip's local equals the mesh's rest pose exactly: `heavy_10_module_drill_lod0`
  (`SKN_drill` `+0x0C` inverse-bind translation −1.3596 → rest +1.3596; clip key 0 translation
  +1.3593). Anchoring the clip's root to the skeleton's root (`T = clipRoot⁻¹ · bindRoot`) and using
  `palette = invBind · pose` reproduces the bind pose **bit-exactly** (mean vertex displacement 0.0,
  all 104 vertices) at t = 0.
- For a hierarchical rig the same rule is close but not right: `residence_colony_02_tier_01_normal_m_01`
  + `stand_normal_01` gives height 0.656 (mesh 0.635) and width 0.632 (mesh 0.641), but depth 0.947
  (mesh 0.115): the arms swing in the wrong plane. The biped's bind-local and clip-local rotations agree
  within 0–7° on the spine and legs, 20–28° on neck/clavicle, 55° on the upper arms (an idle pose, not
  the bind), so the locals are the right *values* and the composition/frame is what differs.
- The fishing boat (`fishing_boat_lod0` + `fishing_boat_walk_01`) keeps x and y bounds exactly and
  moves only z (mast sway), consistent with the flat-rig rule.

So the drill/airship/railway class animates correctly today (validated in §7.4b), and the resident
biped's remaining error is its clip's root frame, not the pose math: the shared clip's root rotation is
identity where the mesh's root is ±90°, and the config names that shared clip. Resolving which root frame
the engine binds it with needs the ANIMATION record's `GUID`/`SkeletonID`/`BoneID` (the reader
`0x141dbd170`), not another pose convention.

**Falsified pose conventions (2026-11-28, measured on `biped_lod2` + `stand_normal_01`).** Every variant
below was scored by the palette's rotation angle on the spine chain at t = 0, which must be ≈ 0 for a
pose whose spine is at its bind:

| variant | spine / pelvis palette rotation | verdict |
|---|---|---|
| clip locals conjugated, composed `L·parent`, root anchored to the bind root, `palette = invBind·pose` | 176° / 180° | close on height and width (0.656 vs 0.635; 0.632 vs 0.641), wrong in depth (0.947 vs 0.115) |
| the same without the conjugate (`q` instead of `q̄`) | 176° / 180° | the angle is unchanged: the residue is a frame, not a sign |
| clip local treated as a delta on the bind local (`pose = bindLocal·clipLocal`) | 120° | worse |
| rotations taken as absolute model-space, positions parent-relative | 173–180° | worse |
| the same four in standard column-vector math (`bind_local = inv(bind_parent)·bind_child`) | identical angles | not a transposed-convention artefact |

**What the residue was (superseded by §7.4b).** With the wrong rest convention the per-bone comparison
needed a different subset of negated quaternion components on each bone, and it looked like a per-bone
axis frame. It was not: the rest transform's rotation direction was inverted (q⁻¹ where the file means
q), which turns every X/Z component around while leaving Y-only rigs intact. Once the rest is
`T(−R(q)t)·R(q)`, the two validated pairs give an identity palette at the first frame with no per-bone
sign at all — so the "axis frame the file does not state" reading is withdrawn.

The conversion that resolved it is not in the engine code at all: it is stated by the independent
`lukts30/rdm4` converter, and §7.4b records it with the two shipped-pair checks. The engine-side search
(`ParseRdm 0x144287560`'s skin arm, `FUN_144284320`, the 0x58-byte links, the two corpus dumps) is kept
only as a record of what was tried before that source was found; none of it is needed any more for the
pose convention.


### 7.4c Pose-composition evidence (2026-11-28, SUPERSEDED by §7.4b)

The table below is the measurement that made the old convention look impossible; it is kept as history
because it is the evidence the resolved rule had to explain. With `rest = T(−R(q)t)·R(q)` every row is
consistent — the "1.436 m" deltas were the inverted rest, and the boat's first frame now reproduces the
mesh exactly (mean vertex displacement 0.0000).

`RdmSkeleton.RestPose` cannot produce a local rest transform for every boat joint. The 84-byte
joint record carries `translation`, `quaternion`, `parent`, and two float3 points near the bind
position; it has **no full inverse-bind matrix and no reflection basis**. Measured on
`fishing_boat_lod0.rdm` against `fishing_boat_walk_01.rdm` key 0:

| joint | rest-local from inverse bind | clip key 0 | delta |
|---|---|---|---|
| `skn_mast` | t `(-0.845, 0.157, -0.017)` | same | 0 |
| `skn_mast_pivot` | t `(1.220, 0.153, -0.756)` | t `(0, 0.153, 0)` | **1.436 m** |
| `skn_mast_angle` | q `(0.131, 0, 0.081, 0.988)` | q `(0, 0, -0.154, -0.988)` | 0.133 m |
| `net_bone00` | t `(-0.059, -0.064, 1.238)` | t `(0.663, -0.116, 0)` | **1.435 m** |

The shipped shader confirms the palette is full bone-to-world matrices
(`model_base.fxh:243-257,306-396`); `FUN_142399ea0` fills every matrix with `param_4` when the
animation weight is 0, which is why the viewer's rest pose (`w` for every bone) is correct. The
animated accumulator path needs the engine's full inverse-bind/skin-matrix producer, which is not in
the 84-byte record; a quaternion-only delta would put the pivot/net bones on the wrong side.

### 7.4e The ANIMATION binding record (2026-11-28, CONFIRMED fields)

The record the earlier notes called a runtime descriptor is a **document record**, read field-by-field by
`FUN_141dbd170`: `StartTime` int at `+0x08` (`0x1450df3b0`), `EndTime` int at `+0x0c` (`0x14510ba68`),
`GUID` int at `+0x10` (`0x1450580ec`), `Looped` bool at `+0x14` (`0x1451127e8`), `ModelID` int at `+0x18`
(`0x1451e9fb8`), `SkeletonID` int at `+0x1c` (`0x1451e9fd8`) and a child element `BillboardVB`
(`0x1451e9fcc`); a further `BoneID` string sits at `0x1451e9fd4` but is not read by this function. This is
the `SEQUENCE` track element that schedules a clip on a model (the `ANIMATION` ConfigType itself carries
only `FileName`/`LoopCount`/`Scale`).

Implication for the biped impasse: the clip→model binding is **explicit in the data** (`ModelID`), so the
shared resident clip is declared compatible with that mesh by the shipped document itself. The 90° residual
is therefore in *this viewer's pose reconstruction for hierarchical rigs*, not a wrong clip/mesh pairing —
and since the same reconstruction reproduces flat rigs exactly (boat, drill), the difference is in the
parent-chain handling that flat rigs do not exercise. What would settle it is the engine's own palette for
a hierarchical rig: `FUN_142399ea0` composes `M3 * parent` from the sampled locals with **no inverse bind
in the loop**, which no reconstructed convention has yet reproduced together with §7.4b's flat-rig result.

### 7.4f The resident bipeds play (2026-11-28) — the gate, not the pose

The palette order was never the problem: `pose · inverse(rest)` (the shipped order, already what the
viewer's `Matrix4x4` path computes) puts the resident biped at **0.14 × 0.63 × 0.23 m** inside its
0.64 × 0.635 × 0.115 m mesh, while `inverse(rest) · pose` stretches it to 1.5 × 0.7 × 1.6 m. Both give
the **same rotation angle**, so the old "≤ 2° from the bind" gate was measuring the pose — an idle is
legitimately ~100° from the T-pose bind — and refused every biped. `ShippedModelAnimation` now compares
the largest joint displacement with the mesh's own stored bounding-box diagonal (viewer rule, printed);
on `moderate_3rdparty06_01` **13 of 14 skinned parts play** (residents idle, workers working, a bag
carrier, a child's balloon, the crane, the boats), and the animation on/off frame diff grows from 1,632
to **1,940 px** over the settlement. The flat pairs are unchanged (0.0°). Evidence:
`docs/evidence/ANNO1800-PALETTE-ORDER-BIPED-2026-11-28.md`.

### 7.4g `ANIMATION_TRANSFORM` fields are transferred as a property block (2026-11-28)

`FUN_141e0d200` is the transfer that makes the transform's fields available as properties, not the
applier: it tests `(**(code **)(*param_1 + 0x48))(param_1, param_2 + 0x10, 100)` and, when the object has
property id **100**, fetches the target with slot `+0x38` and copies the source block `param_2 + 0x18 …
+0x44` into it — the same `+0x20 … +0x44` fields the reader `0x14f9141c0` parses (`Rotation` `+0x20`,
`RotationSpeed` `+0x2c`, `Oscillation` `+0x30`, `SpringEnabled` `+0x34`, `Spring*` `+0x38/+0x3c/+0x40`,
`Alignment` `+0x44`). The copy's offset shift (`+0x30 → +0x2c` in the destination) says the receiving
block has a different layout from the config record. The consumer that turns those properties into a
rotating matrix is still unlocated; the property id (100) and the two slots (`+0x38`, `+0x48`) are the
handles for the next search — vtable slot `+0x48` callers with a constant 100.

Call sites of the transfer (byte scan, `callers 0x141e0d200`): `FUN_141da2e10`, `FUN_141da2ef0`,
`FUN_141d57320` and `FUN_141e670d0`. `FUN_141d57320` is a per-object scene update — it gates on global
flags (`0x1462bc5e8+0x4c`, `0x1462d7748+0x310`), calls `FUN_141e678a0`, `FUN_141da2ef0`,
`FUN_141eb8a70`, then walks the object vector at `param_1+0x378 … +0x380` calling slot `+0x10` per
element. The transfer is inside one of those three calls; the article that reads a `+0x2c` property and
integrate it is the remaining step.

Checked 2026-11-28 and **ruled out as the integrator**: `FUN_141eb8a70` (263 lines) and `FUN_141da2ef0`
(178 lines) contain no read of `+0x2c`/`+0x30`/`+0x38` on any object — their `+0x38` hits are list-node
loads and a global flag. So the transfer's `param_2` in those paths is another object type, and the
transform's consumer is not in the scene-update vector walk; the next search must start from the class's
own vtable slots (`0x141c88430`, `0x141c8e4e0`) or from the property block `+0x2c` readers in `0x141e*`.

### 7.4h `ANIMATION_TRANSFORM` is submitted to the GPU (2026-11-28) — no CPU integrator exists

Slot 18 of the class vtable (`0x1451f0498` → `FUN_141c889c0`) is the consumer. It builds a 32-byte
per-instance block and submits a draw:

```
uStack_48 = *(u64*)(param_1+0x10)      uStack_38 = *(u64*)(param_1+0x20)   // Rotation.x, .y
uStack_40 = *(u64*)(param_1+0x18)      uStack_30 = *(u32*)(param_1+0x28)   // Rotation.z
uStack_2c = *(u32*)(param_1+0x2c)      uStack_28 = uStack_24 = uStack_2c  // RotationSpeed, twice
uStack_20 = 4 packed bytes from (*(param_1+8)+0x38) & 0xe:
            2 -> (0.3, 0.3), 4 -> 1.0, 8 -> 1.0, else 0
FUN_141d89360(uVar2, &uStackX_8, &uStack_48)
```

So the transform's fields travel to a **draw** and the rotation over time is the shader's; the CPU never
integrates `RotationSpeed`. This is why the four corpus ranges and eight candidate functions contained no
integrator — they could not. The remaining step is to identify the technique `FUN_141d89360` binds and
read its vertex shader's use of the speed slot, then reproduce it in the viewer's own shader path (the viewer owns shader code; the values stay data). The submission copies the block into the engine object and resolves the draw's technique from `puVar5+0x34 & 0x1ff` through `FUN_141e68d40(id, mask, 0, 0)`, then submits with `FUN_141dfbd70(param_2, puVar5+8)` — so the pipelinedraw is `FUN_141dfbd70` and the technique is a 9-bit index, the next lookup to resolve. `FUN_141c889c0` has no direct callers — slot 18 is vtable-dispatched, and its submission `FUN_141d89360` is also called by the frame-thread message-queue drain `FUN_141c45f30` (141c46070 / 141c460da), so the transform is posted as a render message like the rest of the `rd3d::CMessageQueue` traffic (ANNO1800-08). Until then the viewer's `RenderOmission` for rotating
parts is the correct state.

### 7.5 Bone matrix evaluation (`FUN_142399ea0`)

```
in: param_1 = animation instance, param_2 = out matrix array, param_3 = sub-object index, param_4 = object-to-world
acc  = *(param_1+0x18) + param_3*0x20 ;  bones = *(*(param_1+0x10)+0x90) + param_3*8   // 0x58-byte links
if (acc->weight == 0)  fill all matrices with param_4 (0x30 B each)
else for each bone b: normalize quat; t /= acc->weight; M3 = quat -> 3x3
    M = (parent == -1) ? M3 * param_4 : M3 * out[parent];  out[b] = M     // 12 floats at out + b*0x30
```

### 7.6 GPU palette `cModelMatrixBuffer` (CONFIRMED layout)

Producer: `CMiscRenderer` (id 0). CPU vector of 0x30-byte matrices at `+0xc0 .. +0xc8`; `FUN_141cab980` grows it with
`FUN_141ced200(+0xc0, count)`, `count = *(int*)(model + 0xc8 + lod*0xa0) + currentCount` (bones per LOD; `model =
instance+0xb0 ?: instance+0x10->+0xd0`; LOD stride **0xa0**). `FUN_141d94110` (slot 8): `count = (*(+0xc8) -
*(+0xc0)) / 0x30`, capacity `(count + 0xfff) & 0xfffff000` (multiple of 4096 matrices), `CreateBuffer({size = cap*0x30,
stride = 0x30, 1})` named **`ModelMatrixBuffer`** (`0x1451fe1b8`), cached by capacity at `+0xd8`, buffer at `+0xe8`.
`FUN_141d944d0` (slot 11) uploads: `state-transition(+0xe8, 0xc)` (COPY_DEST), `Map`, `memcpy(p, +0xc0, …)`, `Unmap`,
`BindSRV(+0xb0, +0xe8, slot=3, 0, 0xff, 0)` (`+0xf0` once-flag) — **re-uploaded every frame, no UAV, no compute
skinning**.

| property | value |
|---|---|
| element | 0x30 B = 3 rows × float4 (`float3x4`), translation in column 3 (`+0x0c,+0x1c,+0x2c`) |
| capacity | `(bones + 4095) & ~4095`, min 1 page |
| indexing | global palette; instance base matrix index in bits 0..19 of `instance+0x50`, LOD bits 20..31 |
| bone count | `*(int*)(mesh + 0xc8 + lod*0xa0)` |
| consumer | SRV `cModelMatrixBuffer` (`CMiscRenderer+0x48`), `palette[base + BoneID]` |
| influences | `NumBonesPerVertex`, clamped to **16**, define `NUM_BONES_PER_VERTEX` (`FUN_141ca86b0`) |
| convention | row-vector `mul(float4(pos,1), M)`; `FUN_14239c340` transposes to 4x4 for CPU bounds |

Skinned bounds (`FUN_14239c340`): evaluates the skeleton at frames `0, 100, 200, ...` and transforms each sub-object's
centre (`link+0x40`) to an animated AABB.

### 7.7 Vertex skinning data in the descriptor

`FUN_141ca8e70` reads `+0x20` `Name` (`DAT_145050348`), `+0x40` `ShaderID` / `ShaderIndex`, `+0x48` `VertexFormat`,
`+0x68` `NumBonesPerVertex`, `+0x70` material/technique (`FUN_141ec99b0`). Per the dispatch doc this function is the
**MATERIAL** ConfigType serializer (`0x141ca8e70`, vtable slot `0x1451ee568`), not a mesh descriptor (§C row 5).

### 7.8 Input layout (`FUN_141ce2090`)

Maps the **compiled shader's** semantics to DXGI formats; semantic table `.xtext 0x1451ec520..0x1451ec668` (`SV_POSITION`
… `BLENDWEIGHT` 6, `BLENDINDICES` 7) and type literals `float` (`0x14509637c`), `sint` (`0x1451ea76c`), `uint`
(`0x1451ec64c`): `float` → FLOAT `(n-1)`, `sint` → `+10`, `uint` → `+14`. So the bone index/weight format is **not
hard-coded in the binary** — it comes from the shader variant selected by `VertexFormat` + `NUM_BONES_PER_VERTEX`. The
binary proves semantics, order and the ≤16 limit, not vertex offsets (the file descriptors give those, §4.3).

### 7.9 Model / prop instancing (`CMiscRenderer`, id 0, global `DAT_1462bc6b0`)

Instance (array `renderer+0x70 .. +0x78`): `+0x10` mesh, `+0x48` material vtable, `+0x50` palette base / LOD bits,
`+0x5c` flags (bits 1..3 LOD group, `(b>>1)&7`, stride 0xa0), `+0x60` animation instance, `+0xb0` mesh override.

| buffer | where | layout |
|---|---|---|
| `cModelMatrixBuffer` (`0x1451fe138`) | SRV `+0x48` | §7.6 |
| `cModelInstanceDataBuffer` (`0x1451fe1f0`) | SRV `+0x50` only with `FAST_DX12_MODEL_RENDER_PATH` (`FUN_141d956d0`) | NOT RESOLVED |
| `cModelGPUCulledInstanceData` (`0x1451fe1d0`) | `+0x878` | NOT RESOLVED |
| `ModelBatchDataBuffer\|%u` (`0x1451fe1a0`) | `+0x210`, mapped `+0x218`, SRV `+0xb8` | 16-byte records, capacity `next_pow2(total)`, min **0x800**, `CreateBuffer({size=cap*0x10, stride=0x10,1})`, state `(0,1)` = UAV |
| `cPropGPUCulledInstanceData` (`0x1451ffb50`) | `FUN_141da1800` (prop renderer) | NOT RESOLVED |

Batching (`FUN_141d95d60` → `FUN_141d959f0`): 11 groups × 19 buckets at `renderer+0x220` (0x344 B, cleared per frame),
each accumulating triangles (`(indexCount/4)*2`), prefix-summed into the batch records; `FUN_141d94110` draws in ≤12
chunks of about `count/50`. GPU culling: `FUN_141d93740` compiles **`data/shaders/fx/model_culler.fx`** with
`MODEL_CULLER_THREAD_GROUPS_X` (default 0x200), stored at `+0x8b8` — culling is compute, skinning is not. Prop renderer:
id 2, vtable `0x1451fc0f0`, object 0xe8, global `DAT_1462bc688`, per-pass slots `0x141da04c0..0x141da9d00`; whether
props are skinned is NOT FOUND. `rd3d::OptimizeProps` @ `0x141df4470` groups props whose `+0x38` mesh pointer and
`+0x78` int match, then merges them.

### 7.10 Animation time source

`*(longlong*)(DAT_1462bc7d0 + 0x4d60)`: `+0x34` frame index (monotonic), `+0x3c` time (× `DAT_14550d460` → seconds in the
wind code), `+0x30` also read as time (`FUN_141d86930`). Tracks advance by frame deltas, expiry by `EndTime` against the
frame index. Authored per-object parameters: `FUN_141ccb370` (`Conditions` `+0x18`, `AnimationTime` `+0x20`,
`AnimationMode` `+0x24`) — the VISIBILITY_TRANSFORM serializer in the dispatch doc. No time constant buffer found; time
reaches the GPU via wind → `cbCloth` and matrices → `ModelMatrixBuffer`; cloth sim `dt` = `*(uint*)(pass+0xa0) *
DAT_14550d460`.

## 8. Cloth — CPU simulation (RD3D-ANIMATION)

**Renderer identity (CORRECTED, both vtables dumped):** vtable `0x1451fd108` — slot 2 `141d860b0` → `constants_cloth.fxh`,
slot 8 `141d863b0` (`UpdateLOD`), slot 9 `141d866a0` (sim thunk → `0x14f97a4b0`) = **cloth renderer, id 0x05**. Vtable
`0x1451fcd60` — slot 2 `141d88a70` → `constants_debug.fxh` = **debug renderer, id 0x0f**. The cloth bodies below
(`InitEffect 141d860b0`, `UpdateLOD 141d863b0`, `UpdateClothSimVertexSB 141d87840`, `BindClothResources 141d872a0`,
`ResizeClothSimVertexSB 141d87cc0`, `UpdateWind 141d86930`) belong to renderer **0x05** (§C row 4).

### 8.1 The id-0x0f object at vtable `0x1451fcd60` (originally labelled `CClothRenderer`)

Secondary vtable `0x1451fcd40` (sub-object at `+0x20`, 4 slots); ctor `0x141d887f0`, dtor `0x141d889d0` (`operator
delete(., 0x150)`); global `DAT_1462bc6e8`; created at `0x141c3f1c5` in `FUN_141c3e920`; source literal
`...\RenderEngine\Common\Renderer\ClothRenderer.cpp`; passes (pass id 7 twice): `Cloth Shadow`, `Cloth Reflection`,
`Cloth`, `Transparent Cloth`. Vtable (25 slots, runs into `0x1451fce28`): 0 `0x141d889d0` dtor; 1/4 `0x14006b010`
`return 1`; 2 `0x141d88a70` Init (`constants_debug.fxh` → `+0x28`); 3 `0x141d88ae0` Release (`+0x28`, `+0x30`, `+0xe0`;
`FUN_141c431f0(+0x110)`); 5–10 `0x14004ee00` CFG `_guard_check_icall` stubs; 11 `0x141da1a20` / 12 `0x141d89c30`
release loops over `[+8,+0x10)`; 13 `0x141d88c00` DestroyResources (deferred-delete lists `[+0x58,+0x60)` allocator
`+0x38`, `[+0x90,+0x98)` allocator `+0x70`, clears `+0xa8/+0xb0`, `+0xc0/+0xc8`); 14,15,23 `0x140068c00` `return 0`; 16
`0x141da1a60` create via `vtbl+0x90`; 17 `0x141da1ac0` erase + `vtbl+0x98`; 18 `0x141d89530` factory `new(0x1a08)`,
vtable `0x1451ec580`; 19 `0x141d84760` release COM object; 20 `0x145670d50` and 24 `0x145670c60` **not code**
(`halt_baddata`); 21 `0x141d8c330` thunk → `0x14f97a4b0`; 22 `0x141d8c390` binds `cGhostDiffuseTex` + `cbGhost`
(method of an embedded pass sub-object, `this-0x18`/`this+0x198`). Ctor defaults `+0x124 = +0x128 = +0x12c = 0.5f`
(`DAT_14550d700`), `+0x144 = +0x148 = 1.0f`.

### 8.2 Cloth renderer functions (id 0x05)

| address | method | notes |
|---|---|---|
| `0x141d860b0` | InitEffect | render-graph pass id 7 twice (`+0x60`, `+0xc4`), effect config `{4,1,8,4,0x100,8,0x10,2}`, compiles `data/shaders/include/constants_cloth.fxh` into `+0x70` |
| `0x141d863b0` | UpdateLOD | clamps frame stat `+0x3c` to **0x42** (66) → `this+0xc0`; calls `0x141d88020` (1012 B) and `0x141d88420` (789 B, bodies not analysed); per-object triangle budget **320000** → decrement LOD `+0xc8`; submits with mask `0x70000000000000` |
| `0x141d86930` | UpdateWind | §8.5 |
| `0x141d87060` | pass-range executor | `param_2` = `{count:16, start:16, pass:>>52}`; cloth calls `FUN_141c850e0(obj, *(uint*)(pass+0xa0)*DAT_14550d460)` |
| `0x141d872a0` | BindClothResources | no direct caller; binds `cClothSimVertices` (`0x1451e9ee0`) and `cbCloth` (`0x1451e9ed8`); SRV `+0x20`, CB `+0x18`, ready byte `+0x10` |
| `0x141d87840` | UpdateClothSimVertexSB | via thunk `0x141d866a0` (`JMP 0x141d87840`) |
| `0x141d87cc0` | ResizeClothSimVertexSB | from `0x141d87840` |
| `0x141d896f0` / `0x141d89c70` | pass binders | `cbOverdraw`, `psOverdraw` |
| `0x141d8bdc0` | ghost class ctor | factory case 0x10, `constants_ghost.fxh` |

The only cloth `.fx` is `data\shaders\fx\cloth.fx` (literal `0x1451e37e0`, referenced from `0x141c37150`).

### 8.3 `CClothManager` and the cloth object

Ctor `0x141e504a0`, vtable `0x145208b38`, global `DAT_1462bc7f0`. Wind zones `+0x130`: 0x14-byte `{ float3 position;
float radius; float strength; }`; global wind `DAT_1462bc7c8 + 0x28/+0x2c/+0x30`. `FUN_141e50a00` Update/Flush: runs
each ready sim (`*(+0xa0) != 0 && *(+0xa0+8) != 0`), then the rebuild list `+0x118..+0x120` (`flag & 1`, `flag & 2`, step
`+0x38`, callback `FUN_141c7f4f0`).

Cloth object: `+0x40 .. +0x78` 4x4 bind matrix; `+0xa0` sim data (`+0x38` LOD count, `+0x40` LOD pointers); `+0xa8`
flags (bit 0x80000, `FUN_141c84b10`); `+0xaa` flags (`0x10` settling, `0x18/0x20/0x40/0x80` dirty/upload); `+0xab` pin
threshold; `+0xc0` LOD cap (66); `+0xc4` current / `+0xc8` target LOD; `+0xcc` re-bind test; `+0xd4` base vertex in
`m_pClothSimVertexSB`; `+0xd8..+0xe0` force providers (vtable `+8` enabled, `+0x20` apply); `+0xf0`/`+0xfc` two float3
wind; `+0x108` pin weights 4 B; `+0x110` previous positions 12 B; `+0x118` current 12 B; `+0x120` force 12 B; `+0x138`
render/sim vertex array **24 B**; `+0x150` constraints (`(end-begin)>>5`, 0x20 B). Per-LOD record: `+0x00` vertex
count; `[6]` rest positions; `[0xe]` flags (bit 0 pinned); `[0x16]` partner index; `[0x1e]` rest length; `+0x80..+0x88`
pinned indices; `+0x180` cost multiplier; `+0x1e0`/`+0x1e8` refinement triples `(i,j,k)`; `[0x86]` force/wind scale.

### 8.4 Simulation step `FUN_141c850e0(cloth, dt)`

1. LOD propagation: `pin[k] = (pin[i]+pin[j])*0.5`, `prev[k] = (prev[i]+prev[j])*0.5`, `pos[k] = prev[k]`
   (`DAT_14550d700` = 0.5f). 2. Bind: rest positions × `+0x40..+0x78` → `prev`, copied to `pos`. 3. Zero forces, passes
   `FUN_141c83640`, `FUN_141c83830`. 4. Pin relaxation (`< +0xab` → 0, else `min(1, pin*k + k2)`, flag `0x10` while
   `< 1`). 5. `FUN_141c830a0` gravity + wind. 6. Distance constraint: `corr = |d| - restLen[i]*k`, move if `> 0`.
7. Iterations: `n = (int)(pow(DAT_14550da28, lodIndex) * DAT_14550da60 - DAT_14550d9f8)`; `(n-2)` × `FUN_141cf07f0` +
   `FUN_141c83590` (Verlet), then `FUN_141cf0d80` + `FUN_141c83590`. 8. `pos = lerp(pos, M*restPos, pinWeight)`.
9. Providers: `vtbl+0x20(+0x80, prevPos, 12, pos, 12, vertexCount, dt * strength)`. 10. Final passes `FUN_141c83640`,
   `FUN_141c83830`, `FUN_141c83ac0`, `FUN_141c83f50`, `FUN_141c848a0` (normals); clear `0x40`; `+0xc4 = +0xc8`.
11. `FUN_141c84da0` reset from rest data, flags `0x18`, `FUN_141c84b10`, `FUN_141c850e0(cloth, 0)`. `FUN_141c84b10`
   recomputes the AABB (`+0xac..+0xc4`); `FUN_141c7f4f0` pushes `+0x60/+0x68/+0x70` buffers (`FUN_140929de0`).
   `rd3d::CClothEdgeTessellator::TessellateEdges` `0x141c7c330` (`Common\Cloth\ClothEdgeTessellator.cpp`) builds cloth
   geometry on the CPU.

### 8.5 Wind (`FUN_141d86930`)

Inside a zone (distance < `radius * k`): `dir * (1 - d/(radius*k)) * strength`, clamped by global strength; else the
global wind modulated by sin/cos of time (`FUN_14499aa00`/`FUN_1443fe4c0`). Written to `obj+0xf0` / `obj+0xfc`, scaled by
`(frameTime - k) / k2` and `*(float*)(obj+0xc0)`.

### 8.6 GPU buffers and dispatch

`m_pClothSimVertexSB` (`0x1451fdd00`): structured buffer, **stride 0x18**, capacity `next_pow2(needed)`, min **0x1000**,
old buffer released via `device->vtbl+0xf8`. Per frame `UpdateClothSimVertexSB`: resize; `Map(+0xd0, 0,0,0,1)` (log
`pMapped\n` on failure); per cloth: clear `+0xaa & 0x7f`, `lod = min(lod, 10, lodCount)`, `memcpy(p + base*0x18,
obj->+0x138, count*0x18)` if it fits `+0xd8`; `Unmap(+0xd0, 1)`. 24 B per vertex = position/normal pair (split
*inferred*, stride verified). **No compute dispatch for cloth**: only `cloth.fx` + `constants_cloth.fxh` (UTF-16 `cloth`
scan), `CCloth` ASCII hits only renderer/tessellator/manager, the only compute effect nearby is `model_culler.fx`, the
solver is scalar CPU code.

## 9. `LowPolyData` — distance-cluster geometry in `.brp` / `.bfg` (READER-LOWPOLYDATA, 2026-11-15)

Not a render LOD: the geometry the distance-cluster pass merges. Reader `src/IslandEditor.Viewer/Assets/LowPolyData.cs`;
consumer `Rendering/Clusters/*`. Replaces the "20-byte stride, 8 bytes not decoded" state of
`audit/READER-UNREAD-2026-11-10.md` §2.5/§3.4 and of PROP-MODELS §5 (§C row 7).

### 9.1 Exe readers (CONFIRMED)

- `FUN_141cd6b50` — block reader; builds `"Vertices"` as an MSVC SSO string (`0x7365636974726556`, size 8 at
  `uStack_a8`, capacity 15 at `uStack_a0`), looked up by FNV-1a-64 (`0xcbf29ce484222325`, `*0x100000001b3`) — same form
  `ProbeGrid.Read` uses for `Occlusion`.
- `FUN_141cc6140` — `0x141cc697f lea rdx,[0x1451ebc88]` → `FUN_140098f20(doc,"LowPolyData")`.
- `FUN_141cd51d0` — texture set: `0x1451ec808`→`+0x00` `DiffTexFileName`, `0x1451ec868`→`+0x20` `GlossTexFileName`,
  `0x1451ec850`→`+0x40` `MetalTexFileName`, `0x1451ec884`→`+0x60` `MinUV`, `0x1451ec87c`→`+0x68` `MaxUV`, then
  `DiffAlphaData` / `GlossMetalData` by hash.
- `rd3d::CLowPolyData::Add` `0x141cd9050` — writes the same 20-byte record into `*((RCX + 0x20))`, stride `0x14`.
- Module: `0x141cd2240`, `0x141cd3010`, `0x141cd3a30`, `0x141cd6b50`, `0x141cd9050`, `0x141cdb240` sit in
  `RenderEngine/Common/DistanceCluster` (`…\Common\DistanceCluster\LowPolyData.cpp` at `0x1451ec2d0`).

### 9.2 Block and vertex

```
Prop/LowPolyData | Config/LowPolyData
  Vertices 20·n ; Indices 2·m (u16, m % 3 == 0) ; BoxMin 12, BoxMax 12 (f32×3, exact union of positions) ; Flags 4 (u32)
  TextureSets/None × k  DiffTexFileName (UTF-16LE), [GlossTexFileName, MetalTexFileName], [MinUV (8)], MaxUV (8), DiffAlphaData, GlossMetalData
  Materials/None  × k   Type (1), [GlossFactor (4)], Color (16 = f32×4), TexSetIdx (4)
```

`GlossFactor` and `MinUV` are optional (`cypress_tree_02.brp` material `[Type, Color, TexSetIdx]`; neither it nor
`baobab_tree_large_01.brp` ships `MinUV`); missing gloss → `null`, missing `MinUV` → `(0,0)`. `DiffAlphaData` **1,360 B**
and `GlossMetalData` **680 B** on every block = the 4-level chains of a 32×32 tile (BC3 1,024 + 256 + 64 + 16; BC1 512 +
128 + 32 + 8) — confirms `ClusterAtlasMips = 4` and the packer targets `cDstTexDiffAlpha` (BC3) / `cDstTexGlossMetal`
(BC1); the port still re-derives tiles from the prop texture (`RO-CLUSTER-ATLAS`).

| offset | type | field | evidence |
|---:|---|---|---|
| `+0x00/+0x04/+0x08` | f32 | x, y, z | box == exact union of positions |
| `+0x0c` | u16 | u | `0x141cd989e` `TRUNC(clamp(uv, 0.015625f, 0.984375f) * 65535f)` |
| `+0x0e` | u16 | v | `0x141cd98ab` |
| `+0x10` | u16 | **not established** | `0x141cd98af` stores `0xffff`; `0x141cda4dd` stores `bitIndex >> 5` |
| `+0x12` | u16 | not written by either path | — |

Positions are model-local metres, the `.rdm` frame: `baobab_tree_large_01.brp` box `(-6.672,-0.993,-3.473)..(4.684,
8.227,6.961)` vs its `.rdm` `(-6.57,-0.993,-3.48)..(4.684,8.508,6.734)`; **534 of 1,902 vertices** bit-exact at `.rdm`
positions. UV: `uv = MinUv + (stored / 65535) * (MaxUv - MinUv)`; on those matches (`MaxUV = (1, 0.625)`): stored u
43839 → 0.66894 vs `.rdm` 0.66895; v 29515 → 0.45037 vs 0.28149 (`0.45037 * 0.625 = 0.28148`), ratio 0.625 ± 0.0002 on
11 more. The `MinUV ≠ 0` arm is INFERRED (none shipped).

Not established: `+0x10` (0 on tree impostors, 1/2 on solid meshes; non-zero on 53,558 of 67,689 `.brp` vertices in
416 files; rejected as a normal: mean dot −0.03 for `2b/255-1`, −0.03 `(b−128)/127`, −0.13 R10G10B10A2, −0.02
octahedral; kept as `Vertex.Unread`). `Flags` = `2` everywhere examined; `CLowPolyData::Add` ORs its own `+0x98` bits
(`0x8` at `0x141cd913c`, `0x20` at `0x141cd9f47`, `&UNK_1451ebf80[param_6]` at `0x141cda691`) on a different object. The
**0xa8-byte runtime material record** (not the 25 B `Materials/None`): stride `0x141cda23e` `+= 0xa8`, consumed by
`FUN_141e71830(uVar16, record, 0)` at `0x141cda26a`, keyed by `FUN_141cd5070`; `+0x20` compared to 1 and `+0x38` to 0 at
`0x141cd9f47`'s guard; fill site not found (`stores` of `0x141cd9050`, `0x141cd51d0`, `FUN_141e71830`/`FUN_141e72ba0`/
`FUN_141e725d0`).

### 9.3 Population (whole install, 2026-11-15) and viewer use

11,309 `.brp` + `.bfg` scanned; 8,429 carry a block; **4,358** non-empty (606 `.brp`, 67,689 vertices); 595 `.brp`
whose `.prp` names an `.rdm`, 472 with ≥1 bit-exact match. Trees are mostly **impostor crosses** (`cypress_tree_02.brp`
12 v / 36 i, `tree_fir_01_var0.brp` 20 v / 30 i, `tree_moderate_0x_varN.brp` 12–13 v / 18–36 i; three crossed quads,
doubled `0 1 2 / 1 0 3` + reversed for double-siding); some are real meshes (`tree_moderate_05_var1.brp` 692 v / 1,764
i = its `_lod0.rdm`, 20,368 B file; `baobab_tree_large_01.brp` 1,902 v / 2,259 i). Empty examples: `data/dlc03/…/icebergs/iceberg_01.bfg`
368 B (`Vertices(0) Indices(0)`), `data/cdlc05/…/canal/irrigation_channel_3way_01.bfg` 10,728 B (empty),
`data/dlc03/…/icebergs/iceberg_01.brp` 38,632 B (no LowPolyData, ProbeGrid only).

Viewer: `LowPolyData.Read` → `ClusterGeometry.FromLowPoly` → `ClusterBuilder`; absent/empty → the prop's coarsest
`_lodN`, both counts printed. `campaign_moderate_player01_01`: **110 of 286** models on the shipped block (46,276
vertices / 30,395 triangles, 76 documents), 176 on a render LOD (120 `_lodN`, 56 base; 116 empty blocks, 60 siblings
with none). 16 m octree cells, 8-byte packed vertex, two atlases, budget, material/tint/gloss terms unchanged.

### 9.4 The `.brp` container (PROP-MODELS §5)

`.brp` is a **FileDB v2 document** (same container as `.a7m` / `.data` / `rd3d.data`;
`dotnet run --project src\IslandEditor.Sequence -- --doc-tree <file.brp>`):

```
Prop/ProbeGrid                    [Dimensions(12), GridOriginRS(12), VoxelSizeRS(4)]
Prop/ProbeGrid/Data/None × N      [Occlusion(16)]
Prop/LowPolyData                  [Vertices, Indices, BoxMin(12), BoxMax(12), Flags(4)]
Prop/LowPolyData/TextureSets/None [DiffTexFileName(192), MaxUV(8), DiffAlphaData(1360), GlossMetalData(680)]
Prop/LowPolyData/Materials/None   [Type(1), GlossFactor(4), Color(16), TexSetIdx(4)]
```

`tree_moderate_06_var1.brp` (3,680 B): 12 probe voxels; Vertices 240 B (max index 11 → 12 vertices), Indices 36 B, BoxMin (-0.7749,-0.0002,-0.7749),
BoxMax (0.7749, 2.3418, 0.7749), Flags `02 00 00 00`; DiffTexFileName `…/tree_moderate_var01_01_diff.psd`, MaxUV
(0.5, 0.5); Material Type 1, GlossFactor 0.0, Color (1.6, 1.594, 1.506, 1.0), TexSetIdx 0; 12 vertices = three crossing
quads (v0..v3 y = 1.697, x/z ±0.72; v4..v7 x ≈ 0, y 2.3418/0, z ±0.7749; v8..v11 z ≈ 0, x ±0.7749). Writer:
`FUN_141e919c0` @ `0x141e919c0` appends `L".brp"` (corpus `renderer.c` line 429315), caller `FUN_141f04df0` brackets with
`FileDb_WriteTag` / `FileDb_WriteEnd`; `CLowPolyData::Add` (corpus `renderer.c` line 132783); `CSessionProbeGrid` in
`FUN_141dbd4b0` @ `0x141dbd4b0` (line 286358). The 26 `.brp` that ship alone carry only `Prop/ProbeGrid` SH probes.

## 10. Prop model loading — `PropGrid` → `.prp` → `.rdm` → textures (PROP-MODELS, 2026-11-07)

Example island `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data`: 1,848
`PropGrid/Instances`, 99 `PropGrid/FileNames` (island-scoped counts; population in doc 03 §1.2). **Draw and shading:
[`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md)** — carried here only so the old doc's facts survive.

```
rd3d.data  PropGrid/FileNames[i]  →  <prop>.prp   (pseudo-XML descriptor)
                                      ├── MeshFileName  →  <mesh>_lod0.rdm
                                      └── Materials/Material → <tex>.psd → <tex>_0.dds (BC7)
                    PropGrid/Instances[j] → Index/Position/Rotation/Scale/Color
```

### 10.1 What one prop needs (99 props)

98 declared `.prp`, 1 declared `.brp` (with a same-stem `.prp`); all 99 resolved, 0 missing. 98/98 `.prp` carry one
`MeshFileName`, each `.rdm` one mesh instance, 98/98 `prp <Material> entries=1`, `MeshInfo.material = 0`; 79 unique
texture references, 79/79 resolve to a `_0.dds`. `MeshFileName` always names `…_lod0.rdm` (`tree_moderate_var05_02` →
1 file; `tree_moderate_var05_01` → 3 files elsewhere); nothing in `.prp` selects LOD siblings. Budget: 98 meshes 92,150
vertices / 88,137 triangles (37 … 3,585 vertices, 34 … 3,854 triangles per mesh); 1,842 instances → 1,487,474 vertices,
1,164,692 triangles; 1.49 M vertices as 1,848 draw calls is fine for a viewer (instancing per prop index, 99 buckets, is the obvious optimisation). The same-stem `tree_moderate_06_var1.prp` is 1,355 B; the 6 instances of the `.brp` prop draw `…/tree_moderate_var01_02_lod0.rdm` (outside the 1,842).

### 10.2 `.prp` grammar and fields

`<Prop><Type>Plant</><VertexFormat>P4h_N4b_G4b_B4b_T2h_C4b_C4b</><MeshFileName>data/…/x_lod0.rdm</>…` — every element
closed by `</>`, no attributes, no XML declaration (`XDocument.Parse` fails: `Name cannot begin with the '>' character`);
`<Materials><Material>…</></>` and `<Colors><Count>N</><Color0.r>…` are lists; empty leaf `<BackFace></>`; UTF-8, CRLF.
Grammar: [`ANNO1800-02-PSEUDOXML.md`](ANNO1800-02-PSEUDOXML.md).

Root over the 98 `.prp`: `Prop/Type` 98 (`Plant` 42, `SimplePBR` 31, `Terrain` 25; stored as an index at `+0x18`),
`VertexFormat` 98 (agrees with the `.rdm` 98/98), `MeshFileName`, `AlwaysVisible`, `Indestructible`,
`ForceHighResShadow` 98, `ForceZPrePass` 35, `EnableReflection` 11, `Materials/Material` 98, `Colors/Count` +
`Color<i>.r/.g/.b` 98 (0 for all `SimplePBR`/`Terrain`; `Plant` 14×0, 7×1, 14×2, 5×3, 2×5).

Material common group: `Common` 73, `DIFFUSE_ENABLED` 73, `cModelDiffTex` 31 (atlas), `cPropDiffuseTex` 67,
`NORMAL_ENABLED` / `NORMAL_MAP_ENABLED` 31 / 42, `cModelNormalTex` / `cPropNormalTex` 31 / 52, `METALLIC_TEX_ENABLED` /
`cModelMetallicTex` 31, `cMetallic`, `cAmbientOcclusion`, `cOpacity`, `cGlossinessFactor`, `cTexScrollSpeed` 24 each,
`cGlossiness` 18, `cDiffuseColor.r/.g/.b` 98, `cAlphaRef` 66, `DOUBLE_SIDED` 42 (11 `1`), `SEPARATE_AO_TEXTURE` /
`cSeparateAOTex` 24 / 23, `SPEC_OCCLUSION_TEX_ENABLED` / `cModelSpecOcclusionTex` / `SPEC_OCCLUSION_USE_2ND_UV` 24 / 6 /
24, `DYE_MASK_ENABLED`, `NIGHT_GLOW_ENABLED`, `EXCLUDE_FROM_SSR_ENABLED`, `LATE_PRE_DEPTH`, `cModelShadowBias` 24,
`Environment` / `cDynamicEnvironment` / `cUseLocalEnvironmentBox` / `cEnvironmentBoundingBox.x/y/z/w` 24, `Glow` /
`GLOW_ENABLED` / `cEmissiveColor.r/.g/.b` / `FORCE_ALPHA_BLEND` 31 (25 on), `LINEAR_SHADOW_INTERPOLATION_ENABLED` 49.
`Plant` group (42): `DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`, `BackFace`, `Transparency`, `Wind`, `FARM_FIELD_WIND`,
`cWindColorBoost`, `TiledTint`, `PROP_TINT_ENABLED`, `cPropTintTiling`, `cPropTintIntensity`, `TerrainAdaption`,
`cAlignToTerrainNormal`, `cUseTerrainTinting`, `cBoostTerrainTinting`, `cTerrainTintIntensity`, `cAlphaRef`,
`cShadowAlphaRef`; 18 each: `ShadowNoise`, `ENABLE_SHADOW_NOISE`, `cShadowNoise`, `cShadowNoiseNear`,
`cShadowNoiseNearDistance`, `cShadowNoiseSize`, `cShadowDensity`, `ShinySpots`, `cSunLitSpot`, `cSunLitSpotSize`,
`cSunReflectSpot`, `cSunReflectSpotSize`, `cFlipBackfaceNormal`, `cBackFaceTranslucency`, `cTranslucency`,
`cNormalEqualize`, `cEdgeAlphaIntensity`, `DISABLE_ALPHA_TO_COVERAGE`, `DISABLE_PLANT_SSAO`, `cTrunkWindDeflection`,
`cLeafWindDeflection`; `cPropTintTex` 2. `Terrain` group (25 each): `TerrainIntegration`, `cUseTerrainGrit`,
`cGritSkirtHeight`, `cAdaptToTerrainNormal`, `cNormalSkirtHeight`, `cGritEffect`, `cGritEffectSlopeThreshold`,
`cInvertGritEffect`, `TerrainMaterial`, `ENABLE_TERRAIN_MATERIAL`, `cPropTerrainDiffuseTex`, `cPropTerrainNormalTex`,
`cTerrainTexRepetition`, `cMixTerrainTexWithDiffuse`, `cDiffuseTerrainMixContrast`. Engine meaning and population
counts of every key: doc 03 §5.

### 10.3 The engine's `.prp` field map (`FUN_141f05280` @ `0x141f05280`, corpus `renderer.c` line 502696)

INFERRED that it is a bidirectional (de)serializer with `param_2 + 0x91` as direction (predicate branch not shown);
what is shown is each element and its field:

```
FUN_140077b40(param_2, "VertexFormat", param_1 + 0x238);     // std::string
FUN_140077c70(param_2, "MeshFileName", param_1 + 0x48);      // std::string
FUN_140077d90(param_2, "AlwaysVisible",  …);                 // bit 0 of *(param_1+0x21)
FUN_140077d90(param_2, "Indestructible", …);                 // bit 1 of *(param_1+0x21)
FUN_14008c250(param_2, "Colors", 0);  FUN_1400903e0(param_2, "Count", &param_1+0x260);
  "Color%d.r/g/b" → *(param_1 + 0x258) + i*0x10 + 0/4/8     // 16-byte stride, float3 + pad
FUN_141ec99b0(material, param_2)  // per entry of vector at param_1+0x68 .. +0x70
Type: *(int *)(param_1 + 0x18), name table PTR_DAT_1451f17f0, 9 entries
```

Materials by name: `FUN_141ca9ff0` @ `0x141ca9ff0` (corpus `renderer.c` line 101851) — `FUN_141ecca20(materialXmlNode,
"DIFFUSE_ENABLED")`, `"cOpacity"`, `"HEIGHT_MAP_ENABLED"`, `"USE_DISPLACEMENT_MAPPING"`, `"ALPHA_BLEND_ENABLED"`, …: the
`.prp` element names are the engine's keys (doc 03 §5.1).

### 10.4 Textures

Material fields hold authoring `.psd`/`.png` paths: `cModelDiffTex` / `cPropDiffuseTex` diffuse, `cModelNormalTex` /
`cPropNormalTex` normal, `cModelMetallicTex` metallic/gloss, `cSeparateAOTex` AO, `cModelSpecOcclusionTex` spec
occlusion, `cPropTintTex` tint mask, `cPropTerrainDiffuseTex` / `cPropTerrainNormalTex` terrain blend. Rule
(`PropModels.ResolveTexture`): strip the extension, append `_0.dds` (e.g. `data/graphics/props/shared_textures/
prop_atlas_4k_diff.psd` → `prop_atlas_4k_diff_0.dds`); never looks past level 0, unlike the terrain chain
(`IslandTextureMipChain`, B5). `.png` sources (`data/graphics/effects/default_model_diffuse.png`, `…_normal.png`,
`…_mask.png`) ship only `_0.dds`. Absent exact stem: one shipped `.dds` with that basename is used and the substitution
printed (viewer rule), else NOT FOUND. Cache by stem (`prop_atlas_4k_diff/norm/metal` across all 31 `SimplePBR` props).
Format: `tree_moderate_var05_01_diff_0.dds` (1,398,276 B): `magic "DDS ", headerSize 124, flags 0x000A1007, 1024×1024,
dwMipMapCount 11, pixelFormat.flags 0x4, fourCC "DX10", dxgiFormat = 0x62` (98 = `DXGI_FORMAT_BC7_UNORM`); 128-byte
header + 1,398,128 B = the full 11-level chain (1,048,576 + 262,144 + 65,536 + 16,384 + 4,096 + 1,024 + 256 + 64 + 16 +
16 + 16) + 20 trailing bytes; `_1.dds` (349,700 B) = chain from mip 1 (1,398,128 − 1,048,576 + 128 + 20). Reader
`src/IslandEditor.Dds` (`readers/DDS-READER.md`, 160,374 shipped `.dds` decoded) →
[`ANNO1800-05-TEXTURES-DDS-PNG.md`](ANNO1800-05-TEXTURES-DDS-PNG.md).

### 10.5 How an instance places the model

`PropGrid/Instances/None` (all 1,848: `Index, Position, Rotation, Scale, Color`; 268 also `AdaptTerrainHeight`): `Index`
i32 into `FileNames` (`95`); `Position` f32×3, Y up, world units (`54.10934 -3.9571218 7.3895063`); `Rotation` quaternion
**x, y, z, w** (`0 -0.47596958 -0 0.87946177`; pure Y rotation, `y² + w² = 1.0001`); `Scale` f32×3 (`1.1189967 …`);
`Color` f32×4 RGBA multiplier (`1 1 1 1` for all 1,848; multiplies `cDiffuseColor`); `AdaptTerrainHeight` `True` on 268
records, only the 7 bush props, with real `Position.y` (−7.9 … 19.8) — rule INFERRED (use `Position.y` as shipped).
World = terrain world space (`Terrain/GridWidth = 4096`, `UnitScale = 0.03125` → 128 world units; instances X 23.25 …
105.17, Z 4.59 … 113.32, Y −7.93 … 20.53, inside `Terrain/Levels` −8 … 20); no extra origin offset. `world = T(Position) ·
R(Rotation) · S(Scale) · v`. `IslandSceneLoader.ReadPropGrid` builds the quaternion correctly (`System.Numerics`
order); `IslandPropInstance` carries `Color` and `AdaptTerrainHeight`, both consumed. 0 of 2,181,668 instances across 301
islands have a non-finite scale (`audit/SCALE-CROSSREF-2026-11-07.md`); keep the guard.

### 10.6 Loader recipe (summary; draw details in doc 12)

Inputs `IslandScene.PropFiles` (99), `IslandScene.PropInstances` (1,848 `IslandPropInstance`), `IslandScene.PropResources`.
Step 1: `<stem>.prp` if it exists (covers the `.brp`-declared prop), else the declared path, else `<stem>.brp`
(classified, not drawn), else NOT FOUND props; `.prp` → tolerant tokeniser → `PropDescriptor` (`Type`, `VertexFormat`,
`MeshFileName`, `List<PropMaterial>`, `List<Color3> Colors`, flags); `.brp` not decoded, `RenderOmission`
(`PropModels.ResolveDescriptor`; a viewer choice, not a claim about the engine; the island document saved one entry in
binary form — INFERRED). Step 2: `.rdm` via §4 (do not hard-code stride 24/32; keep both `C4b`). Step 3: one draw per
mesh instance, `.prp` material. Minimum honest shading (doc 12 has the current form): `albedo = sample(diffuse,
uv).rgb * cDiffuseColor * instanceColor`; discard if alpha < `cAlphaRef` (0.01 … 0.74 per prop); cull none if
`DOUBLE_SIDED == 1`; glow `FixBC7GlowArtifacts(sample(normalMap, uv).b)`, emissive `albedo * cEmissiveColor * glow`,
`albedo *= 1 - saturate(glow)` (`functions_lighting_base.fxh:178`); everything else (`cUseTerrainTinting`,
`cWindColorBoost`, `ENABLE_TERRAIN_MATERIAL`, `cGritSkirtHeight`, wind deflection, shadow noise, …) a `RenderOmission`.
Step 4: `model = Scale · Rotate · Translate`, finite scale only. Step 5: textures §10.4. Evidence:
`IslandViewer --dump-props` (totals, `0 unresolved reference(s)`); instance fields in `rd3d.xml`.

## 11. Reproduce

```
RdaConsole list "<game>"            # 23,790 .rdm, 1,349,965,932 bytes
dotnet run --project src\IslandEditor.Sequence --no-build -- --dump-island "<game>" moderate_3rdparty06_01 <out>
dotnet run --project src\IslandEditor.Sequence --no-build -- --extract "<game>" data/graphics/props/storage/rdm/barrel_01_lod0.rdm <out>.rdm
dotnet run --project src\IslandEditor.Sequence --no-build -- --doc-tree <prop>.brp
```

The 2026-11-10 population audit used scratch tools in `%TEMP%\opencode\rdm-audit\` (not in the repository): an extractor
(every `.rdm`, `.prp`, `.cfg`), `scan.py` → `rdm-scan.json`, `report.py`, `reach2.py` (LOD reachability), `divisor.py`,
`unitlen.py`, `byteuse.py`, `w4.py`, `colour.py`, `integrity.py`, `multi.py`, `lods.json`; corpus
`%TEMP%\opencode\corpus\all\chunk-18.c`. The older 730-file sample (READER-AUDIT) came from an extractor not in the
repository.

## C. Corrections

| # | older claim | newer claim | evidence | dates |
|---:|---|---|---|---|
| 1 | PROP-MODELS §9.1: the engine `.rdm` reader is not found (corpus grep for `RDM`, `.rdm`, `lod0`, `MeshInfo`, `TriangleList`, `0x4d4452` → 0 hits in `corpus\named.c` 45.6 MB, only the 5,121 named functions / `corpus\renderer.c` 21.5 MB); format evidenced by bytes + `rdm4` only | reader `0x144287460` → `0x144287560`, writers `0x144288360` / `0x144286BE0` (§2). Also: `READER-AUDIT.md:57` cites `ENGINE-STREAMING.md:344-358` for the writer; correct lines `ENGINE-STREAMING.md:50`, `:380` | call tree + `ENGINE-STREAMING.md:408-425` | 2026-11-07 → 2026-11-08 |
| 2 | PROP-MODELS §4.4: packed vectors = `2·byte/255 − 1`, fourth byte padding; READER-RDM §9: `2f/255f - 1f` has no instruction, the recovered `2x/127 - 1` is the `LowPolyData` converter | `2x/127−1` excluded for `.rdm` normals (mean `|v|` 2.63670); `0x00` never occurs → `(b−128)/127` fits better; 4th byte is a 0/1 flag. Rule still UNKNOWN | §4.5 population measurements | 2026-11-07 / 2026-11-08 → 2026-11-10 |
| 3 | PROP-MODELS §4.3: `meta` stride 68 or 92; READER-RDM §1: sample of 730 (root 48 on 508 / 52 on 222) | `meta` stride 92 on 21,450/21,450; root 48 on 12,722 / 52 on 8,728 | population scan | 2026-11-07/08 → 2026-11-10 |
| 4 | RD3D-ANIMATION body: `CClothRenderer` = vtable `0x1451fcd60`, id `0x0f` | cloth renderer = vtable `0x1451fd108`, id **0x05**; `0x1451fcd60` = debug renderer id 0x0f | both vtables dumped (file's own correction) | 2026-11-03 |
| 5 | RD3D-ANIMATION §2.8: `FUN_141ca8e70` = mesh/sub-mesh descriptor | MATERIAL ConfigType serializer (slot `0x1451ee568`, getter `0x140842c20 MOV EAX,0xc`) | dispatch doc §2 | 2026-11-03 → 2026-11-27 |
| 6 | READER-RDM-2026 §8.8: bone record 84 B "per earlier notes, not established" | 84-byte joints read from shipped bytes, inverse bind pose | dispatch doc §4 (two checks) | 2026-11-10 → 2026-11-27 |
| 7 | PROP-MODELS §5 / §9.3: `LowPolyData` vertex = f32 xyz + 4 varying bytes + 4 zero bytes, **no UV** | `+0x0c/+0x0e` u16 UV (unorm16 × `MaxUV`), `+0x10` u16 unknown, `+0x12` unwritten | `0x141cd989e`, `0x141cd98ab`; 534 bit-exact matches | 2026-11-07 → 2026-11-15 |
| 8 | READER-RDM §6/§9/§11: `root+0x14` vs `root+0x18` = skin vs metaAnim not established | skin = `+0x0C`, metaAnim = `+0x10`; `+0x14`/`+0x18` unnamed, populated in 0 files | swap spec + population | 2026-11-08 → 2026-11-10 |
| 9 | READER-RDM §9: 17 of 200 sampled files are clips | 2,338 clips in 23,790 (+2 with neither payload) | population | 2026-11-08 → 2026-11-10 |
| 10 | PROP-MODELS §1: `.prp` has no self-closing tags | still true for `.prp` (0 in 3,405); `.cfg` has 63 in 2 files (doc 03 §5.6.4) | population | 2026-11-10 |
| 11 | READER-RDM §1: `meshInfo` "three dwords per `0xC`" (`READER-AUDIT.md:65`) | element stride 28 (3 dwords + 16 B padding) | swap spec `0x145f2e310`, block headers | → 2026-11-10 |

## O. Open

1. Packed-vector rule (255 vs 128/127) and the 0/1 4th byte of N/G/B — needs the prop VS input declaration (`.fxo`) or
   PSO input format (§4.5).
2. Whether descriptor `+0x08` is the same enum as `0x14239c860`'s `+0x24` (different namespaces is the leading
   hypothesis); the interpretation→converter table beyond `6`.
3. `interpretation` 2 vs 4 for `C`; what the second `C` (interp 6, packed vector) feeds; on PROP-MODELS' Plant meshes
   the two `C4b` (AO / wind mask / tint?) — note the `.rdm` vertex colour feeds the Plant foliage mask (doc 03 §5.8).
4. `meta+0x34…+0x5B` (10 u32), `root+0x1C…+0x2F` (5 u32), `root+0x30` — all zero in 21,450 meshes; meaning unobservable.
5. `root+0x14` / `root+0x18` (0x38 / 0x160-byte objects) — no shipped file populates them.
6. Skin block record layout (stride 32; swap spec `0x145f2e410` covers 28 B); see dispatch doc §4 for joints.
7. What consumes the `VertId` shader id `0/1/15/16`.
8. Whether the 165 `_lodN_<suffix>.rdm` files have a ladder; the engine's LOD sibling selection rule (PROP-MODELS §9.7).
9. `.prp` vs `.brp` `LowPolyData` display choice when both exist (`tree_moderate_06_var1`; judgement call, §10.6).
10. `LowPolyData` `+0x10`, `Flags`, the 0xa8 runtime material record fill site (§9.2).
11. `ProbeGrid` semantics (`Dimensions`, `GridOriginRS`, `VoxelSizeRS`, `Occlusion`) — no consumer identified.
12. `AdaptTerrainHeight` exact rule; how `Colors` is chosen per instance (doc 03 §O 1).
13. The 20 trailing bytes after the BC7 chain (1,398,148 = 1,398,128 + 20, one texture) → doc 05.
14. RD3D NOT FOUND: owner of the frame-time singleton `DAT_1462bc7d0+0x4d60` (writer of `+0x3c` not located); exact
    `.rdm` byte layout of `BLENDINDICES`/`BLENDWEIGHT` from the binary (derived from shader reflection; the `VertexFormat`
    id decoder not found — the file descriptors do carry it, §4.3); `cModelInstanceDataBuffer`,
    `cModelGPUCulledInstanceData`, `cPropGPUCulledInstanceData` layouts; `ModelBatchDataBuffer` record fields (GPU
    produced/consumed by `model_culler.fx`); whether props are skinned; `cModelMatrixBuffer` descriptor-table index
    (depends on `constants_model.fxh`); skeleton-link `+0x1c..+0x3c`; direct callers of `UpdateClothSimVertexSB` /
    `BindClothResources` (`CallScan` finds only the `JMP` thunk at `0x141d866a0`; real call via a function-pointer
    table).

## N. Not carried

| token(s) | reason |
|---|---|
| `C:\Users\vadim\AppData\Local\Temp\opencode\rdm-audit`, `.\files`, `.\prps`, `.\cfgs`, `dotnet run --no-build` extractor lines, `files\data_graphics_buildings_special_harbor_14_rdm_harbor_14_lod0.rdm` | tooling path in `%TEMP%`, not in the repository; summarised in §11 |
| `+0x108/+0x110/+0x118/+0x120`, `+0x28/+0x30`, `+0x30/+0x34/+0x3c`, `+0xb0..+0x148`, `->+0x10`, `[+0xa8,+0xb0)`, `count*12`, `DAT_1462bc7c8+0x28..+0x30`, `obj+0xd4`, `track+0x1c`, `vtbl+0x10`, `vtbl+0x18`, `vtbl+8`, `vtbl+8()`, `puVar3`, `Map/memcpy/Unmap`, `+0x1C…+0x30`, `meta+0x1C`, `{start,count,material}`, `meta.bounds`, `meta.boundsMin/Max`, `boundsMin/Max`, `Colors.Count`, `count/3`, `cEmissiveColor.*`, `NORMAL_MAP_ENABLED=1`, `RdmHeader1`, `_lod0/_lod1/_lod2.rdm`, `_lod2`, `…_lod0.…`, `<Name>`, `chunk-18.c:<line>`, `2b/127-1`, `2b/127−1`, `127.0f`, `SubMeshes`, `UndecodableStorage`, `DdsReader`, `System.Numerics.Quaternion`, `PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color,AdaptTerrainHeight}`, `tree_moderate_06_var1.prp`, `…/rdm/tree_moderate_var01_02_lod0.rdm`, `…\DistanceCluster\LowPolyData.cpp`, `0x141f04df0`, `0x141d93480`, `FUN_141cd9050` | alternate spellings of offsets/fields/addresses carried in §4–§10 (same values, written there in a different notation) |
| `CClothRenderer::CClothRenderer`, `~CClothRenderer`, `CClothRenderer::Init`, `CClothRenderer::Release`, `CClothRenderer::DestroyResources`, `CClothRenderer::CreateSimObject`, `CClothRenderer::InitEffect`, `CClothRenderer::UpdateLOD`, `CClothRenderer::UpdateWind`, `CClothRenderer::BindClothResources`, `CClothRenderer::UpdateClothSimVertexSB`, `CClothRenderer::ResizeClothSimVertexSB`, `data/shaders/include/constants_debug.fxh` | guessed class::method labels of the old table; the methods are listed by address in §8.1/§8.2 under the corrected renderer ids (§C row 4) |
| `...\annore\ghproj_anim`, `-noanalysis`, `AnnoEngine`, `AsciiFind`, `StrCtx`, `RefTo`, `--find`, `Select-String` | tool / project names of the old sessions (project `ghproj_anim`, engine project AnnoEngine, game project Anno7) — not facts about the game |
| `docs/anno1800/audit/ANNO1800-VIEWER-STANDIN-AUDIT-2026-11-07.md:240`, `docs/evidence/1800/file-survey-2026-11-07/file-survey.md:265`, `docs/anno1800/audit/READER-AUDIT.md`, `docs/anno1800/engine/ENGINE-STREAMING.md`, `docs/anno1800/readers/FORMAT-INVENTORY.md`, `docs/anno1800/readers/READER-UNREAD-FORMATS.md`, `docs/process/REFACTOR-SPLIT.md`, `docs/anno1800/island/PROP-MODELS.md`, `docs/audit/READER-UNREAD-2026-11-10.md`, `docs/anno1800/audit/SCALE-CROSSREF-2026-11-07.md`, `docs/anno1800/readers/DDS-READER.md`, `src/IslandEditor.Viewer/Assets/RdmMesh.cs`, `src/IslandEditor.Viewer/Assets/RdmMesh.cs:190-263` | same paths cited in the body relative to `docs/` / `src/` |
| `ENGINE-STREAMING.md:464-465`, `READER-AUDIT.md:63`, `READER-AUDIT.md:69-71`, `Attributes.cs:112`, `Instances.cs:54`, `Instances.cs:55`, `RdmMesh.Attributes.cs:44-80`, `RdmMesh.cs:211` | line cites whose facts are carried in §1, §4.3, §4.4, §6 (written there as ranges `:62-65`, `Instances.cs:53-55`, `Attributes.cs:44-80`, `:211`) |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `.rdm` multi-`meta` sub-meshes (3,911 meshes, 120 reachable files) | missing (as of 2026-11-10) | §4.2, F1 | VW |
| `.rdm` descriptor `interpretation` / second `C` | missing | §4.3, F2 | VW |
| packed-vector rule from the prop VS input declaration | OPEN | §4.5 | DS |
| `.rdm` skin / `W` / `I` / `skeletonIndex` | **PARTIAL** (2026-11-29) — `skeletonIndex`, the skin block count/stride and the bind-pose omission are read/reported; **model_pbr parts whose config names a clip are animated** (`ShippedModelAnimation`/`RdmPose`, `ISLAND_MODEL_ANIM`), the remaining skinned meshes draw in bind pose; `W`/`I` are not exposed as vertex fields | §4.1, §7.4 | VW |
| `exportInfo` `.rmp` profile classifier | missing | §4.1 | VW |
| skinned animation (palette `cModelMatrixBuffer`, CPU-evaluated) | **DELIVERED** (2026-11-28) — `RdmAnimation.cs` 2,338/2,338 clips, `RdmPose` palettes; engine path `0x142399210` | §7.5–§7.6 | VW |
| cloth CPU simulation | missing (RO-CLOTH) | §8 | VW |
| `LowPolyData` shipped atlas tiles uploaded directly | missing (`RO-CLUSTER-ATLAS`) | §9.2 | VW |


