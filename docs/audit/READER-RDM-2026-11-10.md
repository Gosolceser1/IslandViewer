# `.rdm` reader audit — partial reads, 2026-11-10

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

Scope: `src/IslandEditor.Viewer/Assets/RdmMesh*.cs` (the reader `RdmMesh.Read` at
`RdmMesh.cs:118`). Question asked: **which fields the shipped `.rdm` files carry that the reader
drops, guesses or silently substitutes.**

Reference points used:

- engine reader `0x144287560` (root walk), `0x144286700` (per-mesh field reader), `0x144286be0`
  (writer), `0x144289e70` (vertex-descriptor container), `0x144289870` (vertex stride),
  `0x144288e80`/`0x144288f40` (object allocation), `0x144283ab0` (export-info strings);
  decompiled corpus `%TEMP%\opencode\corpus\all\chunk-18.c`, cited as `chunk-18.c:<line>`;
- the engine's swap-spec tables (they enumerate every field of every record, with its type);
- the shipped corpus: **all 23,790 `.rdm` in Anno 1800 `maindata`, extracted with 0 failures**
  (`_index.tsv`, 23,790 rows) — not the 730-file prop subset the earlier audit used, and not a
  "representative sample".

Measurement scripts and raw output live in `%TEMP%\opencode\rdm-audit\` (`scan.py`,
`report.py`, `reach2.py`, `divisor.py`, `unitlen.py`, `byteuse.py`, `w4.py`, `colour.py`,
`integrity.py`, `rdm-scan.json`, `lods.json`). Repro commands are in §10.

---

## 0. Headline counts

| quantity | count | basis |
|---|---:|---|
| shipped `.rdm` files | **23,790** | `files\_index.tsv` |
| files with a `meta` payload (a mesh) | **21,450** | `meta != 0`; `scan.py` |
| files with `meta == 0` (no mesh) | **2,340** | 2,338 are animation clips (`metaAnim != 0`, rejected at `RdmMesh.cs:180-184`); 2 have no `metaAnim` either (`weaving_machine_simple_idle_01.rdm`, `stadium_fence_lod4.rdm`, rejected at `:185-188`) |
| files whose block chain closes exactly (`size == 0x14 + Σ(8+count·stride)`) | **23,790 / 23,790** | `walk()` in `scan.py` |
| meshes the reader decodes today | **21,450** (one per file) | code: `RdmMesh.cs:190-263` |
| meshes the format actually carries | **25,361** (21,450 + 3,911 extra `meta` records) | §1.2 |
| meshes named by a shipped `.cfg`/`.prp` | 9,161 of 23,790 | 7,927 `.cfg` + 3,405 `.prp` scanned |
| meshes reachable including the 5-level LOD ladder | 20,708 (87.0 %) | §6 |
| packed-vector bytes measured for the divisor question | 3,330,327 (800 meshes) | §5 |
| meshes whose decoded positions reproduce `meta` bounds exactly | 600 / 600 (max error 0.0) | §1.3 |

The three numbers that matter: **3,911 sub-meshes never decoded** (415 files, 120 of them named by
a shipped `.cfg`/`.prp`), **2,328 skinned meshes whose bone blocks are never decoded**, and
**1,434 meshes whose second `C` channel is decoded as the wrong kind of value / dropped**.

---

## 1. Block-level coverage

### 1.1 Root record (`root+0x00 … +0x2F`)

The root record is 48 bytes (stride 48 on 12,722 files, 52 on 8,728). Its swap spec
(`0x145f2e210`) lists **7 pointer fields** (`+0x00 … +0x18`) and then **5 u32 words**
(`+0x1C … +0x2F`). `FUN_144287560` reads the count of *every* pointer field and allocates one
object per element (`chunk-18.c:138832, 138848, 138865, 138886, 138916, 138944`).

| field | off | present in | reader | engine evidence |
|---|---|---:|---|---|
| `exportInfo` payload | +0x00 | **21,450 / 21,450 (100 %)** | **not read** | swap spec `0x145f2e940` (2 pointers + 16 u32); `FUN_144283ab0` called at `chunk-18.c:138995` reads its two string blocks into two `std::string`s (`chunk-18.c:135842-135872`) |
| `meta` payload | +0x04 | 21,450 (100 %) | read, `RdmMesh.cs:177` | `chunk-18.c:139023-139050` loops the meta count calling `FUN_144286700` per element |
| `blobToMat` payload | +0x08 | **21,450 (100 %)** | **not read** | `FUN_144288f40` allocates one 0x48-byte object per element (`chunk-18.c:138848`, `:139094` reads each 0x1C record) |
| `skin` payload | +0x0C | **2,328 (10.9 %)** | counted only (`RdmMesh.cs:239-242` → `Reporting.cs:88-100`) | one 0x38-byte object per element (`chunk-18.c:138865`); element read with swap spec `0x145f2e410` (1 pointer + 6 dwords) |
| `metaAnim` payload | +0x10 | **0 / 21,450** (all clips have `meta == 0`) | read only to classify clips (`RdmMesh.cs:180-184`) | one 0x40-byte object per element (`chunk-18.c:138886`) |
| unnamed pointer | +0x14 | **0** | not read | 0x38-byte object per element (`chunk-18.c:138916`) |
| unnamed pointer | +0x18 | **0** | not read | 0x160-byte object via `FUN_144285280` per element (`chunk-18.c:138944`) |
| 5 × u32 | +0x1C…+0x2F | present, **all zero** in 21,450 | not read | swap spec `0x145f2e210` types them `u32` |
| extra word (stride 52) | +0x30 | present on 8,728, **all zero** | not read | outside the 48-byte spec; function copies `min(stride, 0x34)` (`chunk-18.c:138805-138816`) |

Consequence: two of the five populated root blocks (100 % of files) are never read, and two
pointer fields exist in the format that no shipped file populates.

### 1.2 `meta` records — the biggest partial read

`meta` is a block of *N* 92-byte records. `FUN_144287560` allocates **one mesh object per record**
(`chunk-18.c:138832`: `FUN_144288e80` in a loop bounded by the meta block count) and calls
`FUN_144286700` once per record (`chunk-18.c:139023-139050`). So **one `meta` record = one mesh**.

Measured: `meta` count is 1 on 21,035 files and **>1 on 415 files** (2 → 245, 3 → 26, 4 → 45, …
up to **261**). That is **3,911 meshes the reader never decodes** — it reads record 0 only
(`RdmMesh.cs:190-263`: `meta` is used as a bare base address; no `meta + i*metaStride` anywhere).

| file | records | record names |
|---|---:|---|
| `data/graphics/buildings/production/mining_08_slot_01/rdm/mining_08_slot_01_lod0.rdm` | 261 | `Box137`, `Box133`, … (distinct bounds, 24 verts each) |
| `data/graphics/buildings/special/harbor_14/rdm/harbor_14_lod0.rdm` | 4 | `small_tank_lod0`, `big_tank_lod0`, `medium_tank_lod0`, `harbor_14_lod0` |
| `data/graphics/campaign/buildings/courthouse/rdm/courthouse_01.rdm` | 24 | `Object343`, `Object344`, … |

`harbor_14_lod0.rdm` is the clearest proof that this is visible: the viewer draws
`small_tank_lod0` and nothing else of that building.

Reachability: of the 415 files, **120 are named exactly by a shipped `.cfg`/`.prp`**, and those 120
carry **1,139 of the 3,911** dropped meshes (`river_mine_slot_01_lod0` 22, `riverslot_waterpump_main_01_lod0`
175, `mining_07_slot_01_lod0` 258, `mining_08_structure_01_lod0` 194, `courthouse_01/02/03` 24/61/28,
`harbor_14_lod0` 6, `bridge_wood_colony02_01` 4, …).

This is not reachable-only-in-theory: the placement path (`PropModels.cs:466`) and the prop path
(`PropModels.cs:119`) both call `RdmMesh.Read` and both get one mesh.

### 1.3 Per-record field map (meta stride 92, all 21,450 files)

Swap spec `0x145f2e360` = 6 pointers, `i32`, `f32×3`, `f32×3`, `u32×10`.

| field | off | present | reader | evidence |
|---|---|---:|---|---|
| `modelName` payload | +0x00 | 21,450 (1,180 decode to an empty name) | `RdmMesh.cs:197`, `Layout.cs:71-90` | `FUN_144284850` via `chunk-18.c:138099-138134` |
| `formatIdentifiers` payload | +0x04 | 21,450 | `RdmMesh.cs:198` | `FUN_144289e70` via `chunk-18.c:138135-138169` |
| `indexFormat` payload | +0x08 | 21,450 (never null) | `RdmMesh.cs:199, 244` | `chunk-18.c:138171-138201` stores record word 0 at `meta+0x40` |
| `vertices` payload | +0x0C | 21,450 | `RdmMesh.cs:204` | count from `payload-8` (`chunk-18.c:138072-138082`) |
| `indices` payload | +0x10 | 21,450 | `RdmMesh.cs:205` | `chunk-18.c:138083-138093` |
| `meshInfo` payload | +0x14 | 21,450 | `RdmMesh.cs:206` | `chunk-18.c:138202-138254` (3 dwords per 0x1C element) |
| `skeletonIndex` (i32) | +0x18 | 21,450: `-1` on 19,122, `0` on 2,328 | **not read** (`Reporting.cs:90-91` says it used to be) | `chunk-18.c:138094` → mesh `+0x78`; default `-1` at `chunk-18.c:139882` (`FUN_144288e80`), written back `chunk-18.c:138309` |
| `boundsMin` f32×3 | +0x1C | 21,450 (7 degenerate, §8) | `RdmMesh.cs:262` | `chunk-18.c:138095-138098` → mesh `+0x7C/+0x80/+0x84` |
| `boundsMax` f32×3 | +0x28 | 21,450 | `RdmMesh.cs:263` | same, → `+0x88/+0x8C/+0x90` |
| 10 × u32 | +0x34…+0x5B | present, **all zero** in 21,450 | not read | swap spec `0x145f2e360` types them `u32`; a 68-byte record would end at `+0x43` |

Bounds are authoritative and the reader's position decode is right: on 600 fully scanned meshes
(meshes with ≤20,000 vertices, positions decoded from the descriptor) the decoded min/max equal
`boundsMin/Max` with max abs error **0.0**.

### 1.4 `formatIdentifiers` (VertId record, stride 24)

Swap spec `0x145f2e2a0` = 1 pointer + 1 dword + 4 dwords (24 bytes).

| field | off | present | reader | evidence |
|---|---|---:|---|---|
| descriptor-container payload | +0x00 | 21,450 | `RdmMesh.Descriptors.cs:44` | `FUN_144289e70` (`chunk-18.c:140663-140726`) reads it and copies `count × 0x10` |
| **shader id** | +0x04 | 21,450: `0` on 19,122, `1` on 2,175, `15` on 4, `16` on 149 | **not read** | `FUN_144289e70` stores it at mesh `+0x18` (`chunk-18.c:140677`); the writer emits it (`chunk-18.c:138354`) |
| 4 × u32 | +0x08…+0x17 | present, **all zero** | not read | swap spec `0x145f2e2a0` |

The shader id classifies skinned meshes **exactly**: id ≠ 0 on precisely the 2,328 files that carry
a skin block, id = 0 on the other 19,122 (`colour.py`). The viewer instead infers "skinned" from
`root+0x0C != 0`, which agrees on this corpus but is not the field the file uses.

### 1.5 Vertex descriptor records (16 bytes)

Swap spec `0x145f2e150` = 4 × u32. Container stride 16 on 21,450/21,450; descriptor counts 1…13.
`Σ ComponentBytes(storage)·count == vertex block stride` on **21,450/21,450** — the walk itself is
correct, and `FUN_144289870` (`chunk-18.c:140367-140375`) computes the same sum.

| word | meaning | reader |
|---|---|---|
| +0x00 semantic | see §2 | switch at `RdmMesh.Attributes.cs:44-80` |
| +0x04 storage | see §2 | `ComponentBytes`, `Descriptors.cs:146-155` |
| +0x08 **interpretation** | 0 / 2 / 4 / 6 ship | stored (`Descriptors.cs:63`) and **never used** |
| +0x0C count | components | used |

### 1.6 `indexFormat` record (20 bytes)

Swap spec `0x145f2e2e0` = 1 + 4 × u32.

| field | present | reader | evidence |
|---|---|---|---|
| word 0 = element type | 21,450: `3` on 20,267, `5` on 1,183 | `RdmMesh.cs:244-248` | `chunk-18.c:138171-138201` |
| words 1…4 | present, **all zero** | not read | swap spec `0x145f2e2e0` |

The element type is a *storage id*, not a topology: the writer sizes the index block as
`sizeTable[elementType]` (`chunk-18.c:138457-138458`), and `sizeTable` (`0x1454daf50`) is
`[1,1,2,2,4,4,2,4,8,4]` — verified by byte dump. Measured pairing: `(3, stride 2)` on 20,267,
`(5, stride 4)` on 1,183, **no other pairing**, so the viewer's mapping is right.

### 1.7 `meshInfo` records (stride 28)

Swap spec `0x145f2e310` = 3 dwords + 4 × u32.

| field | present | reader | evidence |
|---|---|---|---|
| `startIndexLocation` | 21,450 | `Instances.cs:53` | `chunk-18.c:138202-138254` copies 3 dwords per element |
| `indexCount` | 21,450 | `Instances.cs:54` | same |
| `material` | 21,450 (14 distinct values, 0…12 and one 20; 8,360 records with start ≠ 0) | `Instances.cs:55` | same |
| 4 × u32 padding | present, **all zero** | not read | swap spec `0x145f2e310` |

Counts: 1 → 16,149, 2 → 3,113, 3 → 1,610, … (24.7 % of meshes have >1 instance).

### 1.8 Blocks the format carries but the reader never touches

| block | files | what it holds (measured) |
|---|---:|---|
| `exportInfo` (root+0x00) | 21,450 (2 strings on 20,161, 1 on 115, none on 1,174) | first string = the `.max` source path (2,569 distinct), second = the exported material profile, **24 distinct**: `static_norm.rmp` 15,524, `animated_norm.rmp` 1,820, `vegetation_scale.rmp` 1,258, `static_cutout.rmp` 395, `unit_model_norm.rmp` 301, `cloth.rmp` 178, `cloth_with_damage.rmp` 177, `vegetation.rmp` 177, `Anno7_Portrait_Norm_Model.rmp` 83, … |
| `blobToMat` (root+0x08) | 21,450 (count 1→15,806 … 21→1) | material slots: count equals `max(meshInfo.material)+1`; each 0x1C record points at a 0x30 record with a name and a `.psd`/`.png` string |
| `skin` (root+0x0C) | 2,328 (count 1→2,289, 2→16, … 11→4; stride 32) | bone data; the reader only increments a counter |
| unnamed root+0x14 / +0x18 | 0 | engine allocates objects for them; nothing ships |

The 24 `.rmp` profiles are a ready-made, 100 %-populated classifier (vegetation vs cloth vs
static cutout vs animated), and nothing in the viewer reads it.

---

## 2. Vertex semantics: decoded vs skipped

Semantic ids are confirmed by the engine's own table at `0x1451fd4a0` (8 qwords, stride 8):
`SV_POSITION`, `NORMAL`, `TANGENT`, `BINORMAL`, `TEXCOORD`, `COLOR`, `BLENDWEIGHT`,
`BLENDINDICES` — index 0…7, i.e. exactly the file's semantic ids. (Data fact: I found no code
reference to that table base with a `LEA`/`imm64` scan; the code link is `FUN_1423a4330`
(`chunk-08.c:577745`) matching `record[0]` against the shader declaration, and `chunk-08.c:577790`
additionally compares `record[4]` — a *semantic index* the file record does not carry, so the index
is occurrence-derived.)

Population (21,450 meshes, 110,149 descriptor records):

| semantic | id | files | storage ids seen | decoded by reader? | where |
|---|---:|---:|---|---|---|
| P position | 0 | 21,450 | 6 (f16, count 4) 21,038; 7 (f32, count 3) 412 | **yes** (`RdmMesh.Attributes.cs:46-48`) | — |
| N normal | 1 | 19,884 (19,473 as `storage 5, interp 6`) | 5 (u32 packed) / 7 | yes (`:49-55`, `ReadNormal`) | — |
| G tangent | 2 | 19,870 | 5 / 7 | yes (`:56-58`) | — |
| B bitangent | 3 | 19,870 | 5 / 7 | yes (`:59-61`) | — |
| T uv | 4 | 21,054 files (396 have none) | 6 (f16×2, 20,655) / 7 (f32×2, 556) | yes, **last T wins** (`:62-65`) | 157 files carry 2 T → UV1 dropped |
| C colour | 5 | 3,016 files (4,465 records) | 5 only | **first C only** (`:66-79`) | second/third C dropped |
| W bone weights | 6 | 612 files (4 per vertex) | 5 only | **no** | `Attributes.cs:44-80` has no case 6 |
| I bone indices | 7 | 2,787 files (1, 3 or 4 per vertex) | 5 only | **no** | no case 7 |

Per-file semantic sequences (top): `01234` 15,698 · `012347` 2,162 · `0123455` 1,435 ·
`045` 1,170 · `0` 396 (position-only cutouts) · `012345` 265 · `0123477776666` 153 ·
`0123445` 133 · `0147` 13 · `01234455` 12 · `012344` 11 · `012344555` 1 · `014` 1.

Colour channel detail (full population):

| sequence | files | reader behaviour |
|---|---:|---|
| none | 18,434 | — |
| `(interp 4,)` | 1,568 | decoded as UNORM4 `/255` |
| `(interp 2, interp 6)` | 1,434 | first decoded as UNORM4 `/255`, second **dropped** |
| `(interp 4, interp 4)` | 13 | first only |
| `(interp 2, interp 2, interp 6)` | 1 | first only |

Byte alphabets (sampled over 800 meshes): `interp 2` uses all 256 values with `0x00` 45 % and
`0xFF` heavy → consistent with UNORM colour. `interp 6` uses **only 15…255, with the low three
bits nearly constant (`0x0F,0x17,0x1F,0x27,…`) and a 4th byte that is never zero** → it is a packed
vector field, not a colour. The reader treats it as UNORM colour when it is first, and drops it
when it is second.

**Morph/VAT data: none exists in `.rdm`.** The vertex stride equals the descriptor sum on
21,450/21,450 files, so there is no unaccounted per-vertex stream. Animation lives in the separate
`metaAnim` block (2,340 clip files, `meta == 0`). Light probes live in the `.brp`
(`PROP-MODELS.md` §5), not in `.rdm`, so nothing is lost there.

---

## 3. Index format coverage

| property | measured | reader |
|---|---|---|
| element type | `3` (20,267) / `5` (1,183) | `RdmMesh.cs:244-248` accepts both, rejects others |
| block stride | 2 with type 3, 4 with type 5, **no exceptions** | `RdmMesh.cs:211` accepts 2 or 4 |
| index count divisible by 3 | **21,450 / 21,450** | — |
| max index < vertex count | **21,450 / 21,450** | **not checked** |
| `Σ meshInfo.indexCount == index count` | **21,450 / 21,450** | **not checked** (falls back silently, `Instances.cs:73-79`) |
| element type 5 with vertex count > 65,535 | 25 files (of 1,183 u32 files — 1,158 carry u32 indices needlessly) | handled, `Reporting.cs:107-118` |
| largest shipped mesh | 320,064 vertices / 480,096 indices | u32 path required |

Strips vs lists: there is **no topology field in the file** (the `indexFormat` record's words 1…4
are always zero, and every index count is divisible by 3), so triangle-list is the only reading
the data supports; the viewer hard-codes `TriangleList` (`Dx12Viewer.Props.cs:1153`), which is
consistent. Nothing to fix, but the "no strip support" worry is closed by measurement, not by
assumption.

Silent-skip risks that ship zero instances: a position stored as `storage 5` would decode to
`Vector3.Zero` (`Attributes.cs:100`), a `T` stored as `storage 5/3` would give `(0,0)`
(`Attributes.cs:112`), and storage ids 0/1/2/4/8/9 would fail the *stride* check before
`UndecodableStorage` names them (`RdmMesh.cs:223-237` order). All latent on shipped data (storage
is only 5/6/7); they matter for modded files.

---

## 4. What the reader drops, ranked by visible consequence

| # | dropped / guessed | files affected | effect today |
|---|---|---:|---|
| 1 | `meta` records 1…N (one mesh each) | 415 files / 3,911 meshes (120 files / 1,139 meshes reachable) | draws 1 of N sub-meshes (harbor tanks, mining structures, courthouse, bridge) |
| 2 | descriptor `interpretation` | 1,434 + 1,568 files | second packed `C` dropped; `C interp 4` decoded as if interp 2 |
| 3 | packed-vector rule (and its 4th byte) | 19,473 normal records + 38,918 tangent/bitangent records | values off by ≤0.008 per component; 4th byte (a 0/1 flag on 27-36 % of vertices) discarded |
| 4 | skin block + `skeletonIndex` + `W`/`I` semantics | 2,328 files (612 with weights) | bind pose only (documented omission, but the data is not even exposed) |
| 5 | `exportInfo` (`.max` + `.rmp`) | 21,450 files | no classification signal (vegetation/cloth/cutout/animated) |
| 6 | `blobToMat` (material slots) | 21,450 files | no way to validate `meshInfo.material` |
| 7 | `VertId+0x04` shader id | 21,450 files | skinned-classification taken from `root+0x0C` instead |
| 8 | second `T` (UV1) | 157 files | UV1 lost |
| 9 | degenerate bounds | 7 files | a bounds-based cull would collapse them to a point |

---

## 5. The 255 divisor: status after this pass

**Still not proven from an address, and the one address that exists contradicts it.** New
measurements change the picture in three ways:

1. **`2·b/127 − 1` is definitively wrong** for shipped normals. Mean `|v|` over **1,071,933 packed
   vectors (267 meshes)** is **2.63670** under `2b/127-1` — impossible for a unit normal. Under
   `2b/255-1` it is **0.98644**, under `(b−128)/127` **0.98969**, under `b/127-1` **0.99099**.
   (`unitlen.py`.)
2. **The shipped byte alphabet excludes `0x00`.** Over **3,330,327** packed bytes (800 meshes,
   semantics 1/2/3): `0x00` occurs **0 times**; `0x01` 184,601; `0x80` 880,976; `0xFF` 279,850;
   distinct values used 1…255. A `2b/255−1` encoder would emit `0` for −1.0; an offset encoder
   `(b−128)/127` emits `1` for exactly −1.0 and cannot emit `0`. The data therefore points at the
   offset form. (`byteuse.py`.)
3. **The engine's packed converter is not the prop path.** `0x1423adfe0` is, instruction by
   instruction, `divss xmm0,[0x14550de04]` (=127.0, verified bytes `00 00 fe 42`) ·
   `addss xmm0,xmm0` · `subss xmm0,[0x14550d868]` (=1.0) · `ret` — i.e. `2x/127 − 1`. Its inverse
   `0x1423ae020` is `(x·0.5+0.5)·127`. These belong to the byte→byte re-quantiser selected by
   `FUN_14239c860` (`chunk-08.c:572042-572065`: cases 1/2/4/5 → `0x1423adfd0`, case 6 →
   `0x1423adfe0`), whose `+0x24` field the earlier audit *assumed* is the descriptor's `+0x08`. **That assumption is falsified by the
   data**: applying `2x/127−1` to the shipped normals gives `|n| ≈ 2.6`.

So: the file's interpretation id 6 names a packed vector, but nothing found yet ties it to a
decoder, and the only decoder in the image that is addressed (`2x/127−1`) must not be used for
prop vertices. **Consequence for the fix list: do not implement READER-AUDIT §1.2 row 1 as written
("gate the packed decode on interpretation == 6") if that means adopting `2x/127−1` — it would
multiply every prop normal by ~2.** What the data supports is a single symmetric 8-bit rule in the
family `(b−128)/127 … 2b/255−1`, which differ by at most one LSB (≤0.008 per component,
visually irrelevant). Keeping `2b/255−1` is acceptable *if it is labelled* as one of two
indistinguishable rules and the measurement is printed; `(b−128)/127` fits the alphabet better.

What would settle it: the prop vertex shader's input declaration (a `R8G8B8A8_UNORM` vs `SNORM`
input element forces the answer, because the hardware conversion happens before the shader) or the
PSO's `D3D12_INPUT_ELEMENT_DESC` format for semantic 1. Neither is extracted; the 1800 `.fxo`
cache is the remaining source. The 4th byte (`0`/`1` only, §2) may be part of that answer.

---

## 6. LOD naming `<stem>_lodN`

Naming, as shipped: **20,117 of 23,790 paths carry `_lodN`**; 3,673 do not (`airship`/`logo`/
destruction/UI meshes). Level index → files: 0 → 5,759, 1 → 3,695, 2 → 3,463, 3 → 2,687,
4 → 1,875 (reachable set); full corpus: level 0 → 6,390 stems, 1 → 4,338, 2 → 4,060, 3 → 3,116,
4 → 1,947, and **5 → 3, 7 → 1, 29 → 1**.

`PropLod.LevelPath` (`PropLod.cs:17-22`) reproduces the engine (`0x141e7ec90`, marker `_lod0.`,
format `%ls_lod%u.rdm`) and `PropModels.ReadLevelMeshes` (`PropModels.cs:1090-1121`) opens levels
1…4 only; `PropLod.NotDrawn = 5` cites `141e503b1 mov ebx,5`.

Opening the 7,927 `.cfg` + 3,405 `.prp` corpus and resolving every `.rdm` they name (9,161 of
23,790), then adding levels 0…4 of every named `…_lod0.…` path, gives **20,708 reachable (87.0 %)
and 3,082 never opened (13.0 %)**:

| reason | files |
|---|---:|
| `_lod0` sibling exists, but nothing names that stem | 1,207 |
| no `_lod0` sibling at all, file itself unnamed → ladder can never be entered | 1,155 |
| no `_lodN` and not named | 531 |
| level marker not at the end (`_lod0_cutout.rdm`, `_lod0_cloth.rdm`): `LevelPath` finds no `_lod0.` | 165 |
| level 0…4 of a stem whose `lod0` is named from another directory | 19 |
| **level ≥ 5, beyond the 5-level table** | **5** (`wall_straight_01_lod005`, `res_sail_08_lod005`, `carpet_single_01_lod029`, `hill_med_02_lod007`, `acacia_large_02_lod5`) |

Answer to the task's question 5: **5 shipped meshes sit at a level index the engine's selector
cannot produce, and all 5 are named by no `.cfg`/`.prp`** — so nothing is lost. The real LOD gaps
are not level numbers: they are the 165 `_lodN_<suffix>.rdm` files (whose stem the engine's
formatter cannot round-trip) and the 609 stems with **no `_lod0`** (1,326 files) that can never have
a ladder because the anchor itself is missing. 615 stems have a hole in `0..max`, which
`NearestShipped` handles by falling down a level.

---

## 7. Ranked fixes (file:line to change)

**F1 (P0) — decode every `meta` record, not just the first.**
`src/IslandEditor.Viewer/Assets/RdmMesh.cs:190-263`. The six field reads at `:197-202` and
everything after them assume record 0. Loop `i in 0..metaCount-1` over `meta + i*metaStride` and
return a list (or `SubMeshes` on `RdmMesh`); `PropModels.cs:119` and `:466` then create one model
per sub-mesh. Evidence: engine allocates one mesh per record (`chunk-18.c:138832`) and reads each
with the same field rules (`chunk-18.c:139023-139050`). Impact: 120 reachable files / 1,139 meshes,
including `harbor_14_lod0.rdm` (4) and `mining_07_slot_01_lod0.rdm` (258).

**F2 (P1) — use the descriptor `interpretation` word; decode every `C`, not only the first.**
`RdmMesh.Descriptors.cs:63` (stored, unused) and `RdmMesh.Attributes.cs:66-79`
(`case SemanticColor when !hasColor0`). Emit one colour/vector slot per `C` in occurrence order and
branch on `interpretation`; keep `2b/255−1`-family decode for interp 6 (see F3 — do **not** adopt
`2x/127−1`). Evidence: per-file sequences `(4,)` 1,568 · `(2,6)` 1,434 · `(4,4)` 13 · `(2,2,6)` 1;
interp-6 alphabet 15…255 with structured low bits and a never-zero 4th byte.

**F3 (P1) — name the packed-vector rule and print its residual; do not pretend it is proven.**
`RdmMesh.Attributes.cs:122-126` (`UnpackSigned`) and the doc comment `:128-149`. Replace the prose
invention ("the fourth byte is padding", `:129`, `:179`) with the measurement: 0x00 absent from
3,330,327 bytes, mean `|v|` 0.98644 (255) vs 0.98969 (128/127), `2b/127−1` excluded at 2.63670.
`(b−128)/127` is the better fit to the alphabet; the difference does not change a pixel.

**F4 (P1) — read the 4th byte of `N`/`G`/`B` instead of discarding it.**
`RdmMesh.Attributes.cs:185-195` (`ReadPackedVector` returns 3 components; byte 3 never read) and
`:150-175` (`ReadNormal`). Measured over 1,179,600 vectors: only `0` and `1` occur (N 63.8/36.2 %,
G 65.1/34.9 %, B 72.8/27.2 %). Expose it (e.g. `byte Flags`) and mark the meaning UNKNOWN.

**F5 (P1) — read the two root blocks that are populated on 100 % of meshes.**
`RdmMesh.cs:177-179` reads only `meta`/`skin`/`metaAnim`. Add `exportInfo` (root+0x00 → the `.rmp`
profile name + the `.max` source path; engine `FUN_144283ab0`,
`chunk-18.c:135842-135872`) and `blobToMat` (root+0x08 → material slot count; `FUN_144288f40`).
Use the slot count to validate `meshInfo.material` (passes 21,450/21,450 today, so it is a real
gate, not a coin flip), and the `.rmp` as the 24-way profile classifier.

**F6 (P1) — expose the skin data that is read and thrown away.**
`RdmMesh.Reporting.cs:88-100` (its own comment says the pre-split reader read `meta+0x18`, the skin
block header and a W/I descriptor summary, then dropped them). Add `SkeletonIndex` (a new constant
for `meta+0x18` beside the offsets at `RdmMesh.Layout.cs:45-52`), the skin block record
(`root+0x0C`, stride 32), and per-vertex `BoneIndices`/`BoneWeights` from semantics 7/6
(`Attributes.cs:44-80` has no cases for them). 2,328 files, 612 with weights.

**F7 (P2) — keep the `VertId+0x04` shader id.**
`RdmMesh.Descriptors.cs:44` reads `U32(data, formatPayload)` and ignores the rest of the 24-byte
record. Value is `0/1/15/16`, and `!= 0` coincides exactly with the 2,328 skinned files
(`0x144289e70` stores it at mesh `+0x18`, `chunk-18.c:140677`). Expose it; prefer it over
`root+0x0C` for the skinned classification.

**F8 (P2) — keep the second `T`.**
`RdmMesh.Attributes.cs:62-65` overwrites `uv` on every `T`. 157 files ship two; add `Uv1` indexed
by occurrence (the engine carries a semantic index — `FUN_1423a4330` compares `record[4]`).

**F9 (P3) — meta stride guard is 8 bytes too small.**
`RdmMesh.Layout.cs:44` `MetaMinStride = 0x2C` while `RdmMesh.cs:263` reads `meta+0x28…+0x33`
(needs `0x34`). Latent: every shipped `meta` stride is 92 (`21,450/21,450`).

**F10 (P3) — reject an unknown storage id by name, before the stride comparison.**
`RdmMesh.cs:223-237` compares strides before `UndecodableStorage`. `ComponentBytes` returns 0 for
an unknown id (`Descriptors.cs:152`), so such a file reports "descriptor stride 0 does not match
vertex block stride N". Move the check above the comparison (or return −1).

**F11 (P3) — no `Vector3.Zero`/`Vector2.Zero` fallbacks.**
`RdmMesh.Attributes.cs:100` and `:112` return zero for an unexpected storage id. Latent (positions
are storage 6/7 only, UVs 6/7 only) but a modded `P4h`→`P4b` change would silently collapse the
mesh.

**F12 (P3) — validate what the data already satisfies, and stop the silent whole-buffer fallback.**
`RdmMesh.Instances.cs:56-63` (`start + count > indices.Length` → keep everything) and no check on
`material < blobToMat.Count` or `index < vertexCount`. All three hold on 21,450/21,450 today, so
they are cheap and would catch a modded file instead of drawing a partial mesh.

**F13 (P4) — report degenerate bounds.**
7 files ship `boundsMin == boundsMax == (0,0,0)`: `seagull_lod0/1/2.rdm`,
`history_ornament_lod1/2/3/4.rdm`. `RdmMesh.cs:262-263` exposes them unchallenged; a bounds-based
cull would drop them. Emit a `RenderOmission` when min == max.

**F14 (P4) — 1,180 meshes decode to an empty `ModelName`.**
`RdmMesh.Layout.cs:76-84` (the one-record hop) is a heuristic (the engine's `FUN_144284850` copies
`count` bytes of stride 1, so on the shipped `(1, 28)` block it produces one garbage byte). Report
when the hop fails instead of returning `""`, and keep the comment that the hop is inferred.

---

## 8. What stays UNKNOWN, and why

1. **The exact packed-vector rule** (`255` vs `128/127`, and what the 4th byte means). No
   instruction in the `.rdm` path was found; the one address-backed packed decoder
   (`0x1423adfe0`, `2x/127−1`) is inconsistent with the shipped normals (§5), so it cannot be the
   rule. Needs the prop VS input declaration (`.fxo`) or the PSO input-element format.
2. **Whether descriptor `+0x08` is the same enum as `0x14239c860`'s `+0x24`.** The earlier audit
   assumed it; the data contradicts the consequence. Different namespaces is the leading
   hypothesis, unproven either way.
3. **What `interpretation` 2 vs 4 means for `C`.** Alphabets measured (interp 2 = all 256 values,
   `0x00` 45 %; interp 4 = 250 values, `0x00` 5 %), no consumer found in the prop path.
4. **What the second `C` (interp 6) is for.** It is a packed vector (structured bytes, never-zero
   w), not a colour; which shader input it feeds is not established.
5. **The 4th byte of `N`/`G`/`B`** is a 0/1 flag on 27–36 % of vertices. Meaning unknown.
6. **`meta+0x34…+0x5B` (10 u32) and `root+0x1C…+0x2F` (5 u32)**: present in the format (the swap
   specs type them), **all zero in 21,450 shipped meshes**, so their meaning is unobservable.
7. **`root+0x14` and `root+0x18`**: the engine allocates a 0x38-byte and a 0x160-byte object per
   element (`chunk-18.c:138916`, `:138944`), but no shipped `.rdm` populates them. Purpose unknown.
8. **The skin block's record layout** (stride 32; swap spec `0x145f2e410` covers only 28 bytes = 1
   pointer + 6 dwords) and the bone block's stride (84 B/record per earlier notes, not
   established here).
9. **Root stride 48 vs 52**: the extra 4 bytes (`+0x30`) are always zero; no field meaning.
10. **What consumes the shader id** `0/1/15/16` (which vertex shader / input layout) — not traced.
11. **Whether the 165 `_lodN_<suffix>.rdm` files are meant to have a ladder.** The engine's
    formatter (`%ls_lod%u.rdm`) cannot produce those names, so the ladder cannot be derived; whether
    something else selects them is unknown.

---

## 9. Explicitly *not* defective (so it is not re-audited)

- The block primitive (`count` at `payload-8`, `stride` at `payload-4`) and the root triple
  (`RdmMesh.Layout.cs:19-21, 57-64`) — block chain closes on 23,790/23,790 files.
- Descriptor walk, stride sum, container hop (`Descriptors.cs:33-77`) — matches
  `FUN_144289870` and holds on 21,450/21,450.
- Position/normal/tangent/bitangent/UV offsets: decoded positions reproduce `meta` bounds with max
  error 0.0 on 600 scanned meshes.
- Element type ↔ stride pairing and u32 index handling — no exceptions in 21,450 files.
- `meshInfo` slicing, merge order and per-instance material — `Instances.cs:39-91`; all shipped
  slices stay inside the buffer, `Σ counts == index count`.
- Animation-clip classification (2,338 files) — `meta == 0 && metaAnim != 0`, engine-consistent
  (`chunk-18.c:138886` allocates per `metaAnim` element); the 2 remaining `meta == 0` files are
  reported as `no-meta-payload`.
- Version guard (only version 1 ships, 21,450/21,450) — `RdmMesh.cs:135-139`.

---

## 10. Reproduction

```powershell
# 1. extract every shipped .rdm (23,790 of 23,790, 0 failures)
cd C:\Users\vadim\AppData\Local\Temp\opencode\rdm-audit
dotnet run --no-build -- "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" .\files
dotnet run --no-build -- "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" .\prps ".prp"
dotnet run --no-build -- "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" .\cfgs ".cfg"

# 2. field census (block walk closes on all 23,790)
python scan.py files rdm-scan.json
python report.py

# 3. per-question measurements
python reach2.py      # LOD reachability: 20,708 reachable / 3,082 never opened
python divisor.py files 500    # mean dot(vertexN, faceN): 0.9451 vs 0.7365
python unitlen.py files 300    # mean |v|: 0.98644 / 0.98969 / 2.63670
python byteuse.py files 800    # 0x00 occurs 0 times in 3,330,327 packed bytes
python w4.py                   # 4th byte is 0/1 only
python colour.py               # per-file C interpretation sequences, byte alphabets
python integrity.py            # index/material/slice validation: 21,450/21,450
python multi.py files\data_graphics_buildings_special_harbor_14_rdm_harbor_14_lod0.rdm
```

Engine checks used above (all re-verified in this pass, not carried over):

```
0x1454daf50   size table [1,1,2,2,4,4,2,4,8,4]            (byte dump)
0x14550de04   127.0f  (bytes 00 00 FE 42)                 (byte dump; divss operand of 0x1423adfd0/0x1423adfe0)
0x14550d868   1.0f                                        (byte dump; subss operand of 0x1423adfe0)
0x1423adfe0   divss 127.0 ; addss xmm0,xmm0 ; subss 1.0 ; ret      = 2x/127-1
0x1423ae020   mulss 0.5 ; addss 0.5 ; mulss 127 ; minss             = (x*0.5+0.5)*127
0x1451fd4a0..d8  SV_POSITION, NORMAL, TANGENT, BINORMAL, TEXCOORD, COLOR, BLENDWEIGHT, BLENDINDICES
0x145f2e210/2e2a0/2e2e0/2e310/2e360/2e410/2e940/2e980   swap specs: field types of root, VertId, indexFormat,
                 meshInfo, meta, skin, exportInfo, modelName
```
