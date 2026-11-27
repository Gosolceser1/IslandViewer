# Terrain material id space — what `Terrain/MaterialIDs2` actually stores

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Answer to: *do shipped islands paint material ids their material set does not declare?* No. The 5-bit
values are the material `<ID>` field, and every alpha-positive id on the islands measured resolves to a
declared material. The earlier "173/301 islands use undeclared ids" verdict came from a join that was
not spatial and is withdrawn.

Method: corpus grep first (`corpus\named.c`, `corpus\renderer.c`,
`corpus\range_141dd8000_141de4000.c`), then PyGhidra on the disposable copy `ghproj_targets`
(`ghproj_anim` was locked by another agent for the whole session — `ANNO_LOCK_WAIT=180` expired
once with `LockException`), then a byte-level decode of the shipped `rd3d.data` that uses none of
our parser code.

---

## 0. Verdict

| claim | verdict | confidence |
|---|---|---|
| the 5-bit / 6-slot unpacking is correct | **correct** — same unpacking as the shipped shader | certain (shipped source + bytes) |
| the values are the set's `<ID>` field, not a slot/ref index | **`<ID>`**, direct 1:1 compare | certain (binary: `0x141de751d` → `0x141de7544`) |
| a reserved / sentinel id exists | **no** — 0 and 31 are both real materials | high |
| the buffer is one byte per triangle | **no** — it is one `u32` per 2×2 material block | certain (`0x141dda9d0`) |
| ids 27/28/29 really appear in the bytes | **yes**, in 9,249 / 10,108 / 10,756 of 16,384 blocks | certain (independent byte decode) |
| those ids are *painted* (alpha-positive at their own texels) | **no** — every one of their slots carries alpha 0 at the block's spatial position, so the engine never splats them | certain (spatial alpha join) |
| the alpha-positive ids are declared by the set the island binds | **yes** — all 23 painted ids of `moderate_3rdparty06_01` resolve by XML `<ID>` to `terra_01.xml` | certain |

**The bit decode is right, the island bytes are right, and every painted id resolves.** The earlier
"used but not declared" reading came from pairing each ID block with four **sequential** alpha words
instead of the four alpha texels at that block's own spatial position.

`SampleMaterialIDs` (`functions_terrain_internal.fxh:54-68`) divides by `matIDBlockSize`;
`SampleMaterialAlphas` (`:77-93`) fetches at the *undivided* texel; both unpack **6 × 5 bits**. Joining
the two rasters that way is what the shipped shader does, and it is the join the audit uses. Pairing
`block*4 + sub` linearly is wrong because the four texels of a 2×2 ID block are not contiguous in the
full-width alpha raster (`docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md`).

Two independent corroborations that the alpha-0 slots are irrelevant:

1. The engine's own fallback for an island with no `MaterialSetFileName` **is** `terra_01.xml`
   (`0x141dd6ffb`, §6) — the same set the audit tests against — and the island renders in-game, so
   every *painted* id has to be in it. That is exactly what the spatial join reports.
2. The same alpha-0 pattern hits **declared** ids too: in the same island id 17 appears in 2,619
   block-slots and id 2 in 517, both with alpha 0 everywhere (§4). Dead slots are the normal case,
   not something specific to the undeclared ids.

---

## 1. The id space, from the engine's own shipped source

`data/shaders/include/functions_terrain_internal.fxh` ships in the install and is the exact code
the GPU runs. It settles the width without any decompilation:

```
:54  void SampleMaterialIDs(uint2 texelPos, out uint3 matIDsPart1, out uint3 matIDsPart2, uint matIDBlockSize)
:56  	texelPos /= matIDBlockSize;
:59  	uint packedMatIDs = TEXELFETCH2D(cMaterialIDTex, texelPos, 0).r; // Texture format is RF_R32_UINT
:61  	// Unpack (5 bit per material ID)
:62  	matIDsPart1.x = (packedMatIDs      ) & uint(31);
:63  	matIDsPart1.y = (packedMatIDs >>  5) & uint(31);
:64  	matIDsPart1.z = (packedMatIDs >> 10) & uint(31);
:66  	matIDsPart2.x = (packedMatIDs >> 15) & uint(31);
:67  	matIDsPart2.y = (packedMatIDs >> 20) & uint(31);
:68  	matIDsPart2.z = (packedMatIDs >> 25) & uint(31);
```

```
:74  void SampleMaterialAlphas(uint2 texelPos, out float3 alphasPart1, out float3 alphasPart2)
:77  	uint packedAlphas = TEXELFETCH2D(cMaterialAlphaTex, texelPos, 0).r; // RF_R32_UINT
:80-86	same 6 × 5-bit unpack, / 31.0
```

Consequences, all forced by those 13 lines:

* **width is 5 bits, 6 slots per word, bits 30–31 unused.** Not 8 bits, not 4 slots.
* the alphas are fetched at the **unscaled** texel position (`:77`) while the ids are fetched at
  `texelPos / matIDBlockSize` (`:56`). The id raster is per **block**, the alpha raster per
  **texel**. That asymmetry is what makes the alpha join in §6 possible and necessary.

### 1.1 There is no reserved value

Nothing in the shader treats any id specially: `GetCoverageFromInfo` only does

```
:155	bool3 isMatIDMask1 = equal(matCovInfo.MatIDs1[i], ToUInt3(materialID));
:159	float3 alphaMask1 = float3(isMatIDMask1) * matCovInfo.Alphas1[i] * matCovInfo.BilerpFactors[i];
```

i.e. equality against the id being drawn, weighted by the alpha. All 32 values are usable and the
shipped sets use both ends: `terra_01.xml` declares ground id **0** (`a_hill_12`) and ground id
**31** (`m_beach_03`).

### 1.2 The value is the set's `<ID>`, not an array index

`constants_terrain.fxh:30-32` (shipped) describes the *other* array — the 32-entry constant
buffer — and is the only place a "ref index" appears:

```
:30  float4 cMaterialSetParams[32];   ///< Parameters for every material, passed to the shader
:31                                  ///< [x = Repetition, y = Alpha Sharpness, z = Grit..., w = ((SPECIAL MEANING))]
:32                                  ///< Special meaning in w: This array can be indexed with a
                                        material ref index. The resulting w value maps to the
                                        appropriate material ID.
```

That array is **not** what the map indexes. `GetMaterialID` / `GetMaterialParams` are commented
out in the shipped header (`:26-49`), and the bake path passes the id explicitly:

```
terrain_baking.fx:287	uint   materialID  = uint(round(cTrnBakeSplatData.x));
terrain_baking.fx:293	float coverage = GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize);
```

The binary shows where `cTrnBakeSplatData.x` comes from — the material's `<ID>`, verbatim:

```
0x141de751d  MOV  EAX,dword ptr [RBP + 0x80]     ; material descriptor +0x80 = the set's <ID>
0x141de7523  CVTSI2SS XMM3,RAX                   ; x = (float)ID
0x141de74e6  MOVSS XMM0,dword ptr [RBP + 0xa8]   ; y = Repetition
0x141de74f1  MOVSS XMM1,dword ptr [RBP + 0xac]   ; z = AlphaSharpness
0x141de7544  MOVUPS xmmword ptr [RBX + 0x98],XMM3 ; cTrnBakeSplatData = that float4
```

`+0x80` is `<ID>` because `0x141d0a770` reads the `<Material>` element with the key strings
`0x14506f2d8` = `"ID"` (bytes `49 44 00 00`) into `entry+0x00` and `0x145058714` = `"Type"`
(bytes `54 79 70 65`) into `entry+0x04`. `FUN_141ddb400` then copies that whole 0x80-byte entry
to `descriptor+0x80` (decompiled: `FUN_141d75a30(lVar10 + 0x80, &uStack_2a8)`) and pushes the
0x120-byte descriptor (`0x141ddb81d ADD qword ptr [R14 + 0x2e0],0x120` — element stride 0x120).

And the id is used as a **5-bit index into a 32-bit mask** — the same 32-value id space, measured
from the other side:

```
0x141de6f50  CMP  dword ptr [RBX + 0x84],R12D    ; <Type> == 0   (only ground materials)
0x141de6f59  CMP  byte ptr  [RBX + 0xf0],R12B    ; GritEnabled == 0  (this pass)
0x141de6f69  MOV  EDX,dword ptr [RBX + 0x80]     ; EDX = <ID>
0x141de6f73  MOV  EAX,dword ptr [RCX + 0x40]     ; 32-bit "material enabled" mask
0x141de6f76  BT   EAX,EDX                        ; bit (ID mod 32)
0x141de6f8e  ADD  RBX,0x120
```

`BT` masks the index to 0..31, so the engine's id space is provably 32 wide and it indexes it by
`<ID>`. The second splat loop in the same function repeats the body for `GritEnabled == 1`
(`0x141de70be CMP byte ptr [RBX+0xf0],0x1`, `0x141de70ce MOV EDX,[RBX+0x80]`,
`0x141de70db BT EAX,EDX`) — same id, same 5-bit index.

### 1.3 Only `Type 0` (ground) materials can ever be referenced

`0x141ddb400` builds the island's ground-material vector and keeps **only** `Type == 0`:

```
0x141ddb7aa  CMP  dword ptr [RBX + -0x1c],0x0    ; RBX = entry+0x20, so this is entry+0x04 = <Type>
0x141ddb7b8  CALL 0x141d0a860                    ; load the material's 4 textures
0x141ddb81d  ADD  qword ptr [R14 + 0x2e0],0x120  ; push one 0x120-byte descriptor
```

So `Type 1` (vegetation prop) entries are never splatted, and their ids are unreachable from the
map **twice over**: in `terra_01.xml` they are 32..39 and 41 (outside 5 bits), and in
`south_america_01.xml` they are 15, 22, 27 and 32..36 (inside 5 bits, but still not ground).

Measured from the two shipped set files themselves (`data/config/engine/material_sets/`):

| set | materials | `Type 0` ids | `Type 1` ids |
|---|---:|---|---|
| `terra_01.xml` | 37 | 28 values: 0–21, 23–26, 30, 31 | 32–39, 41 |
| `south_america_01.xml` | 37 | 29 values: 0–14, 16–21, 23–26, 28–31 | 15, 22, 27, 32–36 |

That last fact matters for the `declared` set — see §8.

### 1.4 The raster is per 2×2 block, not per triangle

`0x141dda9d0` creates the id texture, and its size is the material map **divided by the block
size**:

```
0x141dda9d0  FUN_141dda9d0(longlong param_1, char param_2)
   uVar3 = *(uint *)(param_1 + 0xb8) / *(uint *)(param_1 + 0xbc) << 0x10 |
           *(uint *)(param_1 + 0xb4) / *(uint *)(param_1 + 0xbc) & 0xffff;
   FUN_140051850(auStack_28,L"TerrainIsland MaterialIDTex",uVar3,param_2,2,0x15,0x10001,uVar1);
   ...
   lVar2 = *(longlong *)(param_1 + 0x1c8);      ; the MaterialIDs2 buffer
```

`+0x1c8` is `MaterialIDs2` (filled by `FUN_1400978b0(param_2,"MaterialIDs2",param_1 + 0x1c8)`,
`named.c:317606`, in `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`). For the shipped
islands `MaterialMapWidth = MaterialMapHeight = 256` and `MaterialIDBlockSize = 2`, so the texture
is 128 × 128 words = **16,384 words = 65,536 B**, and it holds 16,384 × 6 = **98,304 slots**.

So the shape in the problem statement — "16,384 blocks × 4 bytes = one byte per triangle for 65,536
triangles" — has the right byte count for the wrong reason. Three independent disproofs of
"one id per byte":

* the shader fetches `RF_R32_UINT` and masks/shifts 6 fields out of one word (`:59-68`);
* the engine divides the map size by the block size before making the texture (`0x141dda9d0`);
* the raw 65,536 B of `moderate_3rdparty06_01` contain **233 distinct byte values, 0..255**
  (§3). One byte per id could only ever hold the 42 ids that exist.

---

## 2. What the id namespace therefore is

```
id space            0 .. 31            (5 bits, 32 values, none reserved)
carrier             one u32 per 2x2 material block, 6 ids per word, bits 30-31 unused
                     MaterialIDs2, 16,384 words, 128x128 for a 256x256 map with block 2
meaning             the material set's <Material><ID> integer, compared 1:1 by the shader
resolution          <ID> -> the <Material> element with that ID, Type 0 only
unreachable         any <ID> >= 32, and every Type 1 entry
companion raster    MaterialAlphas2, one u32 per texel (256x256), 6 alphas of 5 bits
                    slot s is painted only where the alpha of slot s is non-zero
```

The "sparse" declared-but-unused pattern in the audit line is fully explained by this and is *not*
evidence of a wrong index model:

* `declared but unused [11,16,32,33,34,35,36,37,38,39,41]` — 32..41 are `Type 1` ids, i.e. outside
  the 5-bit space **by construction**; 11 and 16 simply do not occur in that island's map.
* `used but NOT declared [27,28,29]` — ids inside 0..31 that `terra_01.xml` does not declare at
  all (it declares 0..21, 23..26, 30, 31 and the props 32..41; 22, 27, 28, 29, 40 are absent from
  the file entirely).

---

## 3. Independent byte verification — `moderate_3rdparty06_01`

Source: the `moderate_3rdparty06_01` bundle member
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data`
(1,334,376 B, the raw FileDB document, no parser involved), obtained with
`SequenceCore --extract "<game>" "<that path>" <out>` (or `--dump-island`, which extracts the
whole bundle).

The field was located by matching the shipped word run, then confirmed word-for-word against the
game's own decoded document:

```
MaterialIDs2  at 0x16970 : 16,384 words, matches reference\decoded\...\rd3d\Terrain.xml 16384/16384
               prefix at 0x16968: 00 00 01 00 1c 80 00 00   (byte length 0x00010000)
MaterialAlphas2 at 0x26978 : 65,536 words, matches .../Terrain.xml  65536/65536
               prefix at 0x26970: 00 00 04 00 1d 80 00 00   (byte length 0x00040000)
```

(An earlier attempt to place the alphas at `ids+0x10000` matched only 36,659/65,536 — the 8-byte
FileDB attribute prefix sits between the two rasters. Recorded so the offset is not re-guessed.)

Decode, 6 × 5 bits per word, exactly as `functions_terrain_internal.fxh:62-68`:

```
words 16,384 = 65,536 B      slots 98,304      distinct id values 29, range 0..31
raw byte histogram of the same 65,536 B: 233 distinct values, 0..255

 id    slots     share      id    slots     share      id    slots     share
  0    4,831   4.9143%      13      429   0.4364%      24      314   0.3194%
  1   16,344  16.6260%      14       10   0.0102%      25      418   0.4252%
  2      517   0.5259%      15      743   0.7558%      26    1,218   1.2390%
  3       63   0.0641%      17    2,619   2.6642%      27    9,249   9.4086%  <-
  4       24   0.0244%      18    3,063   3.1158%      28   10,108  10.2824%  <-
  5        7   0.0071%      19    1,531   1.5574%      29   10,756  10.9416%  <-
  6       10   0.0102%      20    2,968   3.0192%      30   15,695  15.9658%
  7      270   0.2747%      21    1,715   1.7446%      31   12,108  12.3169%
  8       63   0.0641%      23    1,699   1.7283%
  9      278   0.2828%
 10    1,249   1.2705%
 12        5   0.0051%

used but not declared : [27, 28, 29]
declared but not used : [11, 16, 32, 33, 34, 35, 36, 37, 38, 39, 41]
```

That reproduces the audit's line **exactly**, including both lists. So the ids 27, 28, 29 are
genuinely in the shipped bytes — our parser is not inventing them.

---

## 4. The same ids, weighted by their alpha

`MaterialAlphas2` is one `u32` per **texel**; the ids are one `u32` per **block**. Weight of a
block/slot = sum of that slot's 5-bit alphas over the block's `blockSize²` = 4 texels (0..124).
Weight 0 means the id can never contribute coverage there (`functions_terrain_internal.fxh:147-168`)
and the splat pass clips it away (`terrain_baking.fx:298 clip(coverage - 0.02)`).

`moderate_3rdparty06_01`, 16,384 blocks:

| id | block-slots | of which weight 0 | sum of weights | note |
|---:|---:|---:|---:|---|
| 1 | 16,344 | 0 | 2,018,073 | dominant ground |
| 30 | 15,695 | 9,227 | 552,518 | dominant ground |
| 20 | 2,968 | 235 | 228,868 | |
| 0 | 4,831 | 200 | 226,161 | |
| **27** | **9,249** | **9,249** | **0** | not declared |
| **28** | **10,108** | **10,108** | **0** | not declared |
| **29** | **10,756** | **10,756** | **0** | not declared |
| 17 | 2,619 | 2,619 | 0 | *declared*, also dead |
| 2 | 517 | 517 | 0 | *declared*, also dead |
| 3 | 63 | 63 | 0 | *declared*, also dead |

Full alpha-joined result:

```
distinct ids with any alpha anywhere : 23 -> [0,1,4,5,6,7,8,9,10,12,13,14,15,18,19,20,21,23,24,25,26,30,31]
not declared among those             : []          <- the audit passes
```

**The three undeclared ids are referenced with alpha exactly 0 in every single block that
mentions them.** They are the editor's leftover contents of unused slots, not references.

---

## 5. Cross-check against a passing island

`moderate_3rdparty08_01` — one of the 128 that pass — same family (`moderate`, no
`MaterialSetFileName`, so the same `terra_01.xml` fallback), extracted fresh from the install:

```
RdaConsole gameindex ... "data/sessions/islands/pool/moderate/moderate_3rdparty08_01/
                          moderate_3rdparty08_01.a7m|rd3d.data"
  -> 1,284,816 B ; same layout: ids at 0x16970 (prefix 00 00 01 00 1c 80 00 00),
     alphas at 0x26978 (prefix 00 00 04 00 1d 80 00 00)
```

| | `moderate_3rdparty06_01` (FAIL) | `moderate_3rdparty08_01` (PASS) |
|---|---|---|
| material set bound (B3) | `terra_01.xml` (profile default, `MaterialSetFileName` absent) | same |
| distinct ids, all 6 slots | **29** | **23** |
| undeclared, all slots | `27,28,29` | *(none)* |
| distinct ids with alpha > 0 | **23** | **20** |
| undeclared, alpha-joined | *(none)* | *(none)* |
| dead ids present (alpha 0 everywhere) | `27,28,29` + declared `17,2,3` | `3,4,5` (all declared) |
| alpha mass of the undeclared ids | **0** | n/a |

**The difference is not structural.** Both islands carry dead ids in unused slots; `08_01` passes
only because its dead ids happen to be ids `terra_01.xml` declares (`3,4,5`), while `06_01`'s dead
ids happen to be ones it does not (`27,28,29`). The check's verdict is decided by the *identity of
dead data*, which is why it looks like a data defect and is not one.

---

## 6. Why the engine is consistent with this

For an island without `Terrain/MaterialSetFileName`, the engine itself binds `terra_01.xml`:

```
0x141dd6ffb  LEA  RDX,[0x1451f5710]      ; "data/config/engine/material_sets/terra_01.xml"
0x141dd7006  CALL 0x140051850            ; default the 96-byte field to that string
0x141dd700c  LEA  R8,[RDI + 0x2b8]       ; destination = Terrain/MaterialSetFileName
0x141dd7016  LEA  RDX,[0x1452013d8]      ; "MaterialSetFileName"
```

(inside `FUN_141dd6890`, `rd3d::CTerrainIsland::SerializeBinary`). `moderate_3rdparty06_01` is one
of the islands where the attribute is absent, so at runtime the engine uses `terra_01.xml` — exactly
the set the audit tests against — and the spatial join shows that every painted id, `27/28/29`
included, is declared by it. The engine's behaviour and the alpha measurement agree.

---

## 7. How far this verdict carries

Measured byte-for-byte: 2 islands (§3–§5), both from the `moderate` family. The live/declared join was
then run on five islands (`colony01_d_06`, `colony01_m_06`, `colony03_a01_01`, `colony03_d_02`,
`moderate_3rdparty06_01`); all of them resolve every alpha-positive id by XML `<ID>`
(`docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md`).

What is *not* established: the per-island live/declared comparison for the other islands. The rule it
rests on is not an empirical guess — a slot with alpha 0 cannot be painted, which is what
`functions_terrain_internal.fxh:147-168` and `terrain_baking.fx:298` compute.

To run it over all 301 islands the procedure is:

1. take `Terrain/MaterialIDs2` (16,384 u32) and `Terrain/MaterialAlphas2` (65,536 u32) from the
   island's `rd3d.data`;
2. for block `b = (bx,by)` and slot `s`, weight = Σ over the 4 texels `(2bx+dx, 2by+dy)` of
   `(alphas[(2by+dy)*256 + 2bx+dx] >> 5s) & 31`;
3. `live` = ids with weight > 0 in at least one block;
4. report `live − declaredGround` as the failure list, and `allSlots − declaredGround` as
   information.

If any island yields a **live** undeclared id, that is a genuine finding and must be reported as
such — it means the map paints a material the bound set does not provide, and the engine will
leave that area un-splatted.

---

## 8. Two facts about the id space that matter to any audit

### 8.1 `declared` must mean "splattable", not "listed"

A set lists every material, ground and prop. Only `Type 0` entries can be splatted (§1.3), and in
`south_america_01.xml` the props occupy **15, 22 and 27** — inside the 5-bit space. So a live ground id
of 27 would be silently "declared" by a prop entry that the bake loop skips
(`0x141de6f50 CMP dword ptr [RBX+0x84],R12D`). A declared-set comparison should therefore use
`Type == 0` only, which also removes 32..41 from the "declared but unused" noise. Shipped sets do
declare ids above 31 (the grass batches `32..41` of `terra_01.xml`), and those ids can never appear in
`MaterialIDs2` because the field is 5 bits wide.

### 8.2 Nothing to change in the unpacking

`MaterialBits = 5`, `32 / MaterialBits = 6` slots, `(packed >> 5*slot) & 31` are correct and match
`functions_terrain_internal.fxh:62-68`. `TerrainMaterialPackEncoding`
(`SlotCount 6`, `BitsPerSlot 5`, `SlotMask 31`, `IsValidPackedSix5Bit` = `value >> 30 == 0`) is
also correct.

---

## 9. What would overturn this

* An island whose **alpha-live** id set exceeds the ground ids of every shipped set. That would be
  a real content/set-selection defect; §7 step 4 is the test.
* Any shipped set with more than 32 `Type 0` materials — that would break the 5-bit space and the
  32-bit mask at `0x141de6f73`, and would mean the id model above is incomplete. Not observed in
  the 20 sets enumerated in `docs/anno1800/audit/AUDIT-MATERIALS.md` §4 (max is `south_america_01.xml` with 29
  ground / 37 total), but only 2 of the 20 were read at file level here.
* A `Type 0` material whose `<ID>` is ≥ 32 in a shipped set. None in `terra_01.xml` or
  `south_america_01.xml`; **UNKNOWN** for the other 18.

Not established here: whether the other 18 shipped sets keep every `Type 0` id inside 0..31; and
the per-island live/declared comparison for the 299 islands not measured byte-for-byte.

---

## 10. Reproduction

```powershell
# corpus first (seconds)
Select-String -Path "$env:TEMP\opencode\annore\corpus\renderer.c" -Pattern 'AlphaSharpness|GroundType'
Select-String -Path "$env:TEMP\opencode\annore\corpus\range_141dd8000_141de4000.c" -Pattern 'MaterialID'

# binary (disposable project copy; ghproj_anim was locked, ghproj_targets used instead)
$env:ANNO_LOCK_WAIT=180
.\tools\annore\ghidra.ps1 decomp 141de7470 --project ghproj_targets
.\tools\annore\ghidra.ps1 disasm 141de6f3c 141de6f92 --project ghproj_targets
.\tools\annore\ghidra.ps1 disasm 141dda9d0 141ddab00 --project ghproj_targets

# bytes (no project code); the probe scripts were throwaway and are not kept in the repo
python matid_probe2.py "<extracted rd3d.data>" 0x16970 "<declared ids>"
python matid_weight.py "<extracted rd3d.data>" "<declared ids>"
python matid_weight.py "<second extracted rd3d.data>" "<declared ids>"

# fresh island document
& RdaConsole gameindex "<game folder>" `
  "data/sessions/islands/pool/moderate/moderate_3rdparty08_01/moderate_3rdparty08_01.a7m|rd3d.data" `
  "--out=<dir>\moderate_3rdparty08_01.rd3d"
```

`declared ids` for `terra_01.xml` (ground + props, as the audit reads them):
`0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41`
