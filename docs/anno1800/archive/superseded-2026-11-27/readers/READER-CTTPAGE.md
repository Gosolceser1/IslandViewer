# READER-CTTPAGE — the island page object and the `.ctt` height-page decoder

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **recovered from the binary.** Every claim carries an address plus the instruction that
proves it, or a byte offset in a named shipped file. Anything I could not prove is marked
`INFERRED` or `UNKNOWN` with the list of what was tried.

Project `ghproj_anim`, program `/Anno1800.exe`, image base `0x140000000`, Ghidra 12.2.
Decompiled bodies used for this note are cached in
`%TEMP%\opencode\annore\ctt\` (`<addr>_<name>.c`).

---

## 0. The brief's entry points are the **writer**, not the reader

The task named five entry points. Three are right; the chain is not.

| brief said | what the code actually is | proof |
|---|---|---|
| `FUN_141dbeeb0` — "the per-page loader" | **the page *serializer*** | body `0x141dbeeb0..0x141dbf963` ends in `rdsdk__CInOutBinary__WriteToFile(auStack_118, param_2, 1)`; `FileDb_WriteTag` / `FileDb_WriteEnd` throughout |
| `FUN_141dd00d0` — "builds the `.ctt` path and dispatches the decode" | **the page *saver*** | `rdsdk__WriteBC1ImageToDDS(auStack_60, …)` for `.dds`, `FUN_141dd2540` for `.ctt` |
| `FUN_141dd11e0` — `CHeightPage::DeserializeCTT` | **correct** — the `.ctt` document decoder | called only from `FUN_141dcf910` (`0x141dcf9bd`) |
| `FUN_141dd41c0` — `UploadPages` | **correct** | `CopyTextureSubresource(tex, cell, k, …)` |
| `FUN_141dd4610` — normal/BC5 compute | **correct** | creates and binds `TerrainCompress.NormalTexBC5` (`0x145201250`) at `0x141dd4796` |

`FUN_141dd00d0` never calls `FUN_141dd11e0`. The two are opposite directions of the same format:

```
SAVE   FUN_141dbeeb0 (island page serializer)
         -> FUN_141dd00d0 (per page-set save)
              -> +0x65 == 0 : rdsdk__WriteBC1ImageToDDS        tintmaps/<l>/<x>x<y>.dds
              -> +0x65 != 0 : FUN_141dd2540 (CTT writer)        normalmaps/<l>/<x>x<y>.ctt

LOAD   FUN_141dbe330 (island load)
         -> FUN_141dd7c70 (sets the two dir strings, then loads meshes)
              -> FUN_141dcfb40 (per-cell request)
                   -> +0x65 == 0 : FUN_141dd1d50 (".dds") + FUN_141ebca50  tint
                   -> +0x65 != 0 : FUN_141f78490 (".ctt" async load)
                        -> FUN_141dcf910  (_CTT + zlib)
                             -> FUN_141dd11e0  (FileDB HeightMap document)
                             -> FUN_141dd1b30  (Materialize)
                                  -> FUN_141dd41c0 (UploadPages)
                                  -> FUN_141dd4610 (BC5 normal)
```

Call-graph evidence (Ghidra `func_info`):

* `FUN_141dd00d0` callers: `0x141dbeffb`, `0x141dbf057` — both inside `FUN_141dbeeb0`.
* `FUN_141dd11e0` caller: `0x141dcf9bd` inside `FUN_141dcf910`. **Only one.**
* `FUN_141dd7c70` caller: `0x141dbe43f` inside `FUN_141dbe330`.
* `FUN_141dd41c0` caller: `0x141dd1bf4` inside `FUN_141dd1b30`.
* `FUN_141dd4610` callers: `0x141dda53e` (`FUN_141dda370`), `0x141dd1d16` (`FUN_141dd1b30`).
* `FUN_141dcfb40` callers include `rd3d::CSession::DoFinalizeLoading` at `0x141dbfbbd`, `0x141dbfc03`.

---

## 1. The page object layout

"Page" in the brief means the **island** object (`rd3d::CTerrainIsland`). It is the base of every
offset below. `FUN_141dd7c70` receives it as `param_1` and `FUN_141dbe330` passes
`*(longlong *)(uStack_118 + 0xf8)` as that argument, so the island is `*(island_owner+0xf8)`.

### 1.1 The three sub-objects the brief asks about

| offset | object | proof |
|---:|---|---|
| `+0x148` | **mesh page set** — the `.tmc` pages | `FUN_141ddcd00(param_1 + 0x148, param_2)` at `0x141dd7c70` (decompile line 47); writer side `FUN_141ddcf40(lVar16 + 0x148, param_2)` in `FUN_141dbeeb0` |
| `+0x4c0` | **`CHeightPage` #1 — the height page**, dir `/normalmaps/` | `FUN_141dd00d0(lVar16 + 0x4c0, &ppppuStack_1a0)` after `FUN_14007b620(…, L"/normalmaps/")` in `FUN_141dbeeb0` |
| `+0x5a0` | **`CHeightPage` #2 — the tint page**, dir `/tintmaps/` | `FUN_141dd00d0(lVar16 + 0x5a0, …)` after `L"/tintmaps/"` in `FUN_141dbeeb0` |

The two `CHeightPage`s are `0x5a0 - 0x4c0 = 0xe0` bytes apart, and the directory strings they own
land exactly there:

```
0x141dd7c70 (island, path):
    island+0x530 <- L"/normalmaps/"     ; = CHeightPage(+0x4c0) + 0x70
    island+0x610 <- L"/tintmaps/"       ; = CHeightPage(+0x5a0) + 0x70
```

That is the proof that `CHeightPage` base = `island+0x4c0` / `island+0x5a0` and that the directory
`std::wstring` is at page `+0x70`.

### 1.2 `CHeightPage` (base `island+0x4c0`, size `0xe0`)

| off | type | meaning | proof |
|---:|---|---|---|
| `+0x10` | int | mip / level index used by the normal pass | `FUN_141dd4610` `0x141dd4724 MOV ECX,[RBP+0x10]` → `SHL EAX,CL` |
| `+0x58` | float | texel-size scale for tile UVs | `0x141dda4f0 MULSS XMM2,[R14+0x518]` (R14 = island, so `+0x4c0+0x58`) |
| `+0x5c` | int | mip shift for the same | `0x141dda4ae MOV EDX,[R14+0x51c]` |
| `+0x64` | byte | copied into the load request | `FUN_141dcfb40`: `*(byte *)(param_1 + 100) \| … \| 0xffff00` |
| `+0x65` | char | **`1` = `.ctt` height page, `0` = `.dds` BC1 tint page** | `FUN_141dd00d0` decompile line 73 `if (*(char *)(param_1 + 0x65) == '\0')`; same test in `FUN_141dcfb40` line 44 |
| `+0x70` | `std::wstring` (32 B, cap at `+0x88`) | directory, `/normalmaps/` or `/tintmaps/` | `FUN_141dcfb40`: `if (7 < *(ulonglong *)(param_1 + 0x88)) plVar6 = (longlong *)*plVar6;` |
| `+0xb8`/`+0xc0`/`+0xc8` | `vector<PageDesc>` | the page grid, `0x50` bytes per descriptor | `FUN_141dd00d0` line 53–57 `*(longlong *)(param_1 + 0xb8)` / `+0xc0`, stride `0x50`; `FUN_141dda370` `0x141dda38f MOV R11,[R14+0x578]` / `0x141dda399 MOV R10,[R14+0x580]` |
| `+0xd8` | int | load-request throttle (frame stamp) | `FUN_141dcfb40` `*(int *)(param_1 + 0xd8) = *(int *)(DAT_1462d7748 + 1000) + 2;` |

`PageDesc` (stride `0x50`), proven by `FUN_141dda370`:

| off | type | meaning | proof |
|---:|---|---|---|
| `+0x00` | int | cells wide | `0x141dda3d1 CMP EBX,[RCX]` |
| `+0x04` | int | cells high | `0x141dda3d5 CMP R8D,[RCX+0x4]` |
| `+0x10` | `Cell*` | cell array, `0x90` bytes per cell | `FUN_141dd00d0` line 70 `(longlong)(iVar12 * *piVar10 + iVar11) * 0x90 + *(longlong *)(piVar10 + 4)` |
| `+0x28` | int | row stride of the valid-mask | `0x141dda3db IMUL R8D,[RCX+0x28]` |
| `+0x38` | `byte*` | valid-mask, bit 0 = "has data" | `0x141dda3e6 ADD RBX,[RCX+0x38]`; `FUN_141dd00d0` line 72 `& 1` |

`Cell` (stride `0x90`):

| off | meaning | proof |
|---:|---|---|
| `+0x38` | DDS / BC1 source (the `+0x65 == 0` branch) | `FUN_141dd00d0` line 74 `*(longlong *)(lVar8 + 0x38) != 0` → `rdsdk__WriteBC1ImageToDDS` |
| `+0x50` | `.ctt` source (the `+0x65 != 0` branch) | `FUN_141dd00d0` line 90 `*(longlong *)(lVar8 + 0x50) != 0` → `FUN_141dd2540(uVar13, lVar8, …)` |

### 1.3 The **decoded page object** is a different allocation

This is the trap. `FUN_141dd11e0`'s `param_1` is *not* `island+0x4c0`. It has a `vector` at `+0x58`
and `ScaleFactor[3]` at `+0x70`, while `CHeightPage` has a `std::wstring` at `+0x70`. So the decoded
pages live in a separate object, reached as `*(request+0x58)`:

```
0x141dcf910:  lVar3 = *(longlong *)(param_2 + 0x58);
              FUN_141dd11e0(lVar3, *(longlong *)(lVar3 + 0x20),
                            *(int *)(lVar3 + 0x28) - *(int *)(lVar3 + 0x20));
```

| off | type | meaning | proof |
|---:|---|---|---|
| `+0x20` | `vector<byte>` | zlib target / FileDB image | `0x141dcf977 CALL 0x140092240` with `RCX = RSI+0x20`; `0x141dcf9bd` passes `RSI+0x20` |
| `+0x50` | texture | `StreamedPage.pCompressedHeightTex` | `FUN_141dd3640` `0x141dd3640` line 32 `FUN_141dd5580(L"StreamedPage.pCompressedHeightTex", param_2+0x50, …)` |
| `+0x58` | `vector<Page>` ×4, `0x28` each | the four decoded grids | `0x141dd1721 LEA RDI,[R15+0x58]` → `0x141dd172f CALL 0x141e069c0` (resize) |
| `+0x70` | float `ScaleFactor[3]` | per delta band | `0x141dd173e MOVUPS [R15+0x70],XMM0` (zero-fill) then `FUN_141dd11e0` line 404 |
| `+0x7c` | int `QuantBits[3]` | per delta band | same zero-fill covers `+0x70..+0x87`; line 405 writes `+0x7c` |

`Page` (stride `0x28`): `+0x00 int w`, `+0x04 int h`, `+0x08 int count`, `+0x10 vector<uint16> data`
(`FUN_141dd11e0` line 372–386; `FUN_141dd41c0` line 57–59 `*(longlong *)(lVar4 + 0x10 + lVar12)`,
stride `0x28`).

### 1.4 The terrain settings block — `island+0xa4`

`rd3d::CTerrainIsland::SerializeBinary` calls the settings serializer with `RCX = island+0xa4`:

```
0x141dd6f86  LEA RCX,[RDI + 0xa4]
0x141dd6f8d  CALL 0x141c72510
```

`FUN_141c72510` names every field it writes:

| island off | tag | proof |
|---:|---|---|
| `+0xa4` | `GridWidth` | `FUN_1400997c0(param_2,"GridWidth",param_1,0,0)` |
| `+0xa8` | `GridHeight` | `FUN_1400997c0(param_2,&DAT_14514c4f8,param_1+4,0)` |
| `+0xac` | `NodeSize` | `FUN_1400997c0(param_2,"NodeSize",param_1+8,0)` |
| `+0xb0` | **`UnitScale` (float)** | `pfStack_50 = (float *)(param_1 + 0xc)`; tag built as immediates `0x74696e55`("Unit")+`0x6c616353`("Scal")+`0x65`('e'), length 9 |
| `+0xb4` | `MaterialMapWidth` | `FUN_1400997c0(param_2,"MaterialMapWidth",param_1+0x10,0)` |
| `+0xb8` | `MaterialMapHeight` | `+0x14` |
| `+0xbc` | `MaterialIDBlockSize` | `+0x18` |
| `+0xc0` | `TintMapWidth` | `+0x1c` |
| `+0xc4` | `TintMapHeight` | `+0x20` |
| `+0xc8` | `GritMapWidth` | `+0x24` |
| `+0xcc` | `GritMapHeight` | `+0x28` |
| `+0xd0` | **`PageSize`** | `+0x2c` |
| `+0xd4` | **`TintPageSize`** | `+0x30` |
| `+0xd8` | `MinMeshLevel` | `+0x34` |
| `+0xdc` | `MaxMeshLevel` | `+0x38` |
| `+0xe0` | `NodesPerMeshCluster` | `+0x3c` |
| `+0xe4` | `UsingSplitImageHeightMaps` | `+0x40` |
| `+0xe8` | **`HeightPageBorderTexels`** | `FUN_1400997c0(param_2,"HeightPageBorderTexels",param_1+0x44,0)` |

Two of these are load-bearing for §3 and §6: `+0xb0 UnitScale` and `+0xe8 HeightPageBorderTexels`.

---

## 2. The `.ctt` container

`FUN_141dcf910` — the only reader of a `.ctt` file. It is 235 bytes and does exactly four things.

```c
0x141dcf95a  CMP EBP,0x8                    ; file length >= 8
0x141dcf963  CMP dword ptr [RDI],0x5454435f ; "_CTT"
0x141dcf96b  MOV EDX,dword ptr [RDI + 0x4]  ; declared uncompressed size
0x141dcf977  CALL 0x140092240               ; resize out-buffer (RSI+0x20) to EDX
0x141dcf980  LEA R8,[RDI + 0x8]             ; zlib input  = magic+8
0x141dcf984  MOV EAX,[RSI+0x28] / SUB EAX,ECX
0x141dcf993  MOV dword ptr [RSP+0x50],EAX   ; input length = filelen - 8
0x141dcf99e  CALL 0x140166520               ; rdsdk inflate(out, &outlen, in, &inlen)
0x141dcf9bd  CALL 0x141dd11e0               ; decode the FileDB image
```

`0x5454435f` little-endian is `5f 43 54 54` = `_CTT`. The next `u32` is the uncompressed length;
`zlib` follows from offset 8. Verified on a shipped page:

```
.../normalmaps/0/2x3.ctt   9703 bytes on disk
  5f 43 54 54 | 60 b9 05 00 | 78 01 ed 9d ...
  "_CTT"      | 0x0005b960  | zlib (deflate, 32 K, no dict)
  declared 375136  actual 375136
```

The inflated image is a **FileDB document** (`docs/anno1800/readers/READER-FILEDB.md` §1). Two serializations of it
are shipped and both decode to the same tree:

* **size-first** — `u32 size; u16 id; u16 0; payload`, payload padded to 8 bytes. 288 of 584 pages.
* **id-first** — `u16 id;` then, for attributes, a LEB128 length and the payload. 296 of 584 pages.

The tag table and attribute table live in the 24-byte footer (size-first) or at the end of the
document (id-first). Names actually used by the height pages:

| id | name | where the name lives |
|---:|---|---|
| `0x0002` | `HeightMap` | built as immediates `0x614d746867696548` + `0x70` in `FUN_141dd11e0` / `FUN_141dd2540` |
| `0x0003` | `Downsampled` | string `0x145202088`, used by `FileDb_WriteTag(param_2,&DAT_145202088,…)` in `FUN_141debb60` |
| `0x0004` | `Deltas` | immediates `0x746c6544` + `0x7361746c65` (len 6) in `FUN_141debb60` |
| `0x0005` | `Data` | document tag table |
| `0x0001` | *(unnamed)* | document tag table — this is the per-band container the XML dump shows as `<None>` |
| `0x8001` | `width` | document attribute table |
| `0x8002` | `height` | document attribute table |
| `0x8003` | `map` | document attribute table |
| `0x8004` | `ScaleFactor` | string `0x1452020a8` |
| `0x8005` | `QuantBits` | string `0x145202098` |

`FUN_141debb60` is the codec for that tree in **both** directions: `*(char *)(param_2 + 0x40)` is
the FileDb read/write flag. It selects `Downsampled` (`FileDb_SelectChunk` → `FUN_141e26950`), then
`Deltas`, then resizes the band vector from the chunk's own count:

```c
uVar10 = (ulonglong)*(uint *)(*(longlong *)(*(longlong *)(param_2 + 0x90) + -0x10) + 0x28);
FUN_141e06760(param_1 + 0x28, uVar10);        /* band count is DATA, not a constant */
for (; uVar10 != 0; uVar10 = uVar10 - 1) FUN_141e20ab0(param_2);
```

The **writer** pins it to 3: `FUN_141dd2540` calls `FUN_141e06760(pppppuVar16, 3)` and loops
`if (2 < uVar23) break;`. The **reader** accepts whatever the file says.

---

## 3. The `.ctt` decode, end to end

### 3.1 What `FUN_141dd11e0` does

1. Wraps the inflated buffer into a FileDB (`FUN_1400982f0`, `FileDb_ParseFooter`).
2. Round-trips the `HeightMap` chunk through `FUN_141debb60` to normalise it, then selects it back.
3. Reads `Downsampled` into a temp (`aiStack_168`) via `FUN_141e26950`.
4. Reads the three `Deltas` children, each `{Data{width,height,map}, ScaleFactor, QuantBits}`.
5. Resizes the page vector to `bands + 1 = 4` and fills it:

```c
/* 0x141dd1721 */  LEA RDI,[R15 + 0x58]          ; vector<Page>
/* 0x141dd172f */  CALL 0x141e069c0               ; resize to uVar9 + 1  (uVar9 = 3)
/* 0x141dd173e */  MOVUPS [R15 + 0x70], XMM0      ; zero ScaleFactor[3] and QuantBits[3]
/* 0x141dd1749 */  MOVSD  [R15 + 0x80], XMM0
```

   * page `[0..2]` = the three `Deltas` children, in file order (finest first);
   * page `[3]` = `Downsampled` (`piVar17 = lVar18 - 0x28` where `lVar18 = *(param_1+0x60)` = end).

6. Copies `ScaleFactor` and `QuantBits` from each band record into the decoded object
   (`FUN_141dd11e0` decompile lines 404–405):

```c
*(undefined4 *)((longlong)plStack_128 + -0xc) = *(undefined4 *)(lVar28 + 0x28 + lVar4);  /* -> +0x70,0x74,0x78 */
*(undefined4 *)plStack_128                    = *(undefined4 *)(lVar28 + 0x2c + lVar4);  /* -> +0x7c,0x80,0x84 */
```

### 3.2 The one arithmetic step: `byte << 8`

This is the whole of the CPU decode. `FUN_141dd11e0`, inner loop:

```
0x141dd1a65  MOVZX ECX, byte ptr [RAX + RDX*0x1]   ; one byte from the band map
0x141dd1a69  SHL   CX, 0x8                         ; << 8
0x141dd1a72  MOV   word ptr [RAX + RDX*0x2], CX    ; 16-bit page texel
```

So

```
page[k].data[i] = (uint16)delta[k].map[i] << 8          for k = 0..2
page[3].data[i] = Downsampled.map[i]                    (already uint16, read by FUN_141e26950)
```

`Downsampled` is the only level stored at 16 bits. The three `Deltas` are **one byte per texel**.

### 3.3 The mip chain

`FUN_141dd41c0` (`CHeightPage::UploadPages`) proves page index = mip index:

```c
uVar8 = uVar1 >> ((byte)uVar13 & 0x1f);   /* width  of mip k */
uVar9 = uVar2 >> ((byte)uVar13 & 0x1f);   /* height of mip k */
...
FUN_1443d82b0(dst + (aiStack_48[0] * uVar7) + lStack_40,
              *(longlong *)(lVar4 + 0x10 + lVar12) + (uVar7 * *(int *)(lVar4 + lVar12)) * 2,
              (ulonglong)uVar8 * 2);        /* width * 2 bytes per row  = raw 16-bit copy */
...
(**(code **)(*plVar3 + 0x158))(plVar3, param_2, uVar13, 0, plVar5, 0, 0, 1);  /* CopyTextureSubresource, subresource = k */
```

`uVar1`/`uVar2` are `page[0]`'s dimensions, so `page[0]` is the base level. With the shipped
dimensions that gives

| page | dims | mip | bytes/texel on disk | stored as |
|---:|---:|---:|---:|---|
| 0 | 528 × 528 | 0 | 1 | `delta[0] << 8` |
| 1 | 264 × 264 | 1 | 1 | `delta[1] << 8` |
| 2 | 132 × 132 | 2 | 1 | `delta[2] << 8` |
| 3 | 66 × 66 | 3 | 2 | `Downsampled` uint16 |

Immediately after the upload, `FUN_141dd1b30` frees every page buffer and empties the vector
(lines 35–54: `FUN_14009d580(lStackX_18 + 0x10)` per page, then
`*(longlong *)(param_2 + 0x60) = lVar7`). **No CPU copy of a height page survives.**

### 3.4 `ScaleFactor` and `QuantBits`

They are **engine constants**, read out of `.rdata` at `0x141dda459` / `0x141dda466` /
`0x141dda479` / `0x141dda485`:

```
0x1451fd3b0  00 00 00 45 | 00 00 80 44 | 00 00 00 44     = 2048.0f, 1024.0f, 512.0f
0x1451fd3c8  06 00 00 00 | 07 00 00 00 | 08 00 00 00     = 6, 7, 8
```

```
0x141dda459  MOVSD XMM0,qword ptr [0x1451fd3b0]   ; {2048.0f, 1024.0f}
0x141dda466  MOV   EAX,dword ptr [0x1451fd3b8]    ; 512.0f
0x141dda479  MOVSD XMM0,qword ptr [0x1451fd3c8]   ; {6, 7}
0x141dda485  MOV   EAX,dword ptr [0x1451fd3d0]    ; 8
```

A third, independent copy is inlined in `FUN_141dd3640` (the Synthesize pass):

```c
*(undefined4 *)(param_1 + 0x80) = 0x45000000;   /* 2048.0f */
*(undefined4 *)(param_1 + 0x90) = 0x44800000;   /* 1024.0f */
*(undefined4 *)(param_1 + 0xa0) = 0x44000000;   /*  512.0f */
*(undefined4 *)(param_1 + 0xb0) = 6;
*(undefined4 *)(param_1 + 0xc0) = 7;
*(undefined4 *)(param_1 + 0xd0) = 8;
```

and `FUN_141dd3ae0` (`CompressPages`) writes the same six numbers into `cbTerrainCompress`
`+0x80/+0x90/+0xa0` (ScaleFactor) and `+0xb0/+0xc0/+0xd0` (QuantBits) from the document's own
`ScaleFactor[3]`/`QuantBits[3]`. So the values are both a shipped constant and a document field.

### 3.5 Reconstruction — what the binary does and does not do

**There is no CPU reconstruction.** The decode is `<< 8` and nothing else (§3.2), the pages are
uploaded as mips (§3.3), and the buffers are freed (§3.3). The composition of `Downsampled` and
`Deltas` happens on the GPU, driven by the per-level `ScaleFactor`/`QuantBits` that `CompressPages`
places in `cbTerrainCompress`. The shader that consumes them is not in this repository.

What the bands *are* is nevertheless provable from the data, because the three bands are exactly
zero-mean on the `2^(QuantBits-1)` bias:

| band | dims | min | max | mean | `2^(q-1)` | diff |
|---|---:|---:|---:|---:|---:|---:|
| 0 | 528² | 24 | 42 | **32.00** | 32 (q=6) | +0.00 |
| 1 | 264² | 49 | 84 | **64.01** | 64 (q=7) | +0.01 |
| 2 | 132² | 100 | 167 | **128.01** | 128 (q=8) | +0.01 |

Measured on `colony01_d_06/normalmaps/0/2x3.ctt`; the same means hold for every page (below).
So each band is a **signed residual biased by `2^(q-1)`**, with quantisation step
`ScaleFactor / 2^q`:

| level | ScaleFactor | QuantBits | step (raw, 1/256 WS) |
|---|---:|---:|---:|
| 0 (528²) | 2048 | 6 | 32 |
| 1 (264²) | 1024 | 7 | 8 |
| 2 (132²) | 512 | 8 | 2 |

`INFERRED` reconstruction (the GPU's job, not the CPU's):

```
fine[3] = Downsampled                                   (uint16, 1/256 world units)
fine[k] = upsample(fine[k+1]) + (delta[k] - 2^(q[k]-1)) * ScaleFactor[k] / 2^q[k]
```

Evidence that this is the right reading rather than an absolute field: applying it makes the 528²
field **4× smoother** than the raw `byte << 8` grid, and each level only refines the previous one:

```
reconstructed level ranges (raw 1/256 units)
  66^2   min 30720.0  max 31767.0  range 1047.0  (4.09 world units)
  132^2  min 30720.0  max 31831.0  range 1111.0  (4.34)
  264^2  min 30720.0  max 31972.0  range 1252.0  (4.89)
  528^2  min 30720.0  max 32260.0  range 1540.0  (6.02)

mean |dx| reconstructed 528^2 : 2.2 raw units
mean |dx| raw (byte<<8) 528^2 : 8.9 raw units
```

Read as absolute heights, band 2 alone would be off by `32768 - 128*256 = 0` — i.e. the bias is
exactly `Downsampled`'s own zero point, which is why an absolute reading "almost" works and must not
be used. `INFERRED`; the CPU never does this arithmetic.

### 3.6 Ground truth, checked against all 584 shipped pages

Scanned every `*.ctt` under `packages/` (584 files, 2 serializations):

| claim | verdict | measurement |
|---|---|---|
| every page is a **66 × 66** downsampled grid | **CONFIRMED** | `width`/`height` = 66 in 584/584; `map` = 8712 bytes = 66·66·**2** |
| **64 + 2 border** | **CONFIRMED** | `PageSize 512 + 2·HeightPageBorderTexels 8 = 528`; the 66 grid is `528 / 8`, i.e. 1 coarse texel per 8 page texels. The "2" is the `Downsampled` grid's own 1-texel ring, not the page border |
| exactly **3 delta bands** | **CONFIRMED** | 3 `ScaleFactor` records in every page that parses (288/288 and 296/296) |
| **QuantBits 6 and 7** | **CONFIRMED, and incomplete** | the files carry exactly two `QuantBits` records: `6` and `7`. The engine's table is `{6,7,8}` at `0x1451fd3c8` and the third band's bias measures `128 = 2^7`, so band 2's value **is 8** and the field is simply **absent from the file** |
| **ScaleFactor 2048 / 1024 / 512** | **CONFIRMED** | every page: `2048.0f`, `1024.0f`, `512.0f` — bit-identical to `0x1451fd3b0` |
| **370,273 numeric tokens** | **CONFIRMED, and accounted for** | `66² + 528² + 264² + 132² = 370,260` samples `+ 2` (Downsampled w,h) `+ 9` (3 × w,h,ScaleFactor) `+ 2` (2 × QuantBits) `= 370,273` |

Map byte sizes across all pages: `8712` (66²·2), `278784` (528²), `69696` (264²), `17424` (132²).

---

## 4. Border texels

`HeightPageBorderTexels` is `island+0xe8` (§1.4). It is passed to the normal pass as the 5th
argument and subtracts **twice** from each axis:

```
0x141dda521  MOV EAX,dword ptr [R14 + 0xe8]      ; HeightPageBorderTexels
0x141dda53a  MOV dword ptr [RSP + 0x20],EAX      ; 5th arg of FUN_141dd4610

FUN_141dd4610:
uVar9  = (*(uint *)(param_3 + 0xac) >> 0x10) + param_5 * -2;   /* height - 2*border */
uVar10 = (*(uint *)(param_3 + 0xac) & 0xffff) + param_5 * -2;  /* width  - 2*border */
if (((uVar9 | uVar10) & 3) != 0) return 0;                      /* must divide by 4 for BC5 */
...
FUN_141dd5580(uVar2, param_1 + 0x130, uVar10, uVar9, 1, 6);                 /* height texture   */
FUN_141dd5580(L"TerrainCompress.NormalTexBC5", param_1 + 0x138,
              uVar10 >> 2, uVar9 >> 2, 1, 0x1c);                            /* BC5, 4x4 blocks   */
```

With `PageSize 512`, `HeightPageBorderTexels 8`, the stored page is `528 × 528` and the normal target
is `512 × 512` (then `128 × 128` BC5 blocks). The border exists so the forward-difference kernel can
fetch `coord + int2(1,0)` / `int2(0,1)` without clamping. The stored data confirms it: the finest
band is 528 wide, not 512.

`UNKNOWN`: the *value* 8 is read from the island document at runtime; I did not extract it from a
`.a7m` (the shipped `.a7m` is a `Resource` container, and the string is not at a plain offset —
`b'HeightPageBorderTexels'` does not occur in the file, so it is inside the archive's compressed
sections). The viewer measures 8 from `Terrain/HeightPageBorderTexels` for
`moderate_3rdparty06_01`, and `528 - 2·8 = 512` is consistent with the observed `512 × 512` tint DDS.

---

## 5. Normal-map production — and `cNormalScale`

### 5.1 The chain

`FUN_141dd1b30` (`Materialize`) → `FUN_141dd3ae0` (`CompressPages`) → `FUN_141dd4610` (BC5 compute).
`FUN_141dda370` is the on-demand variant for a single cell and calls the same three.

`FUN_141dd4610` is the whole dispatch. It binds:

* `param_1 + 0x130` — the height source, created at `0x141dd4760` by
  `FUN_141dd5580(uVar2, param_1+0x130, uVar10, uVar9, 1, 6)` (format id `6`, `w × h`);
* `param_1 + 0x138` — `TerrainCompress.NormalTexBC5` (`LEA RCX,[0x145201250]` at `0x141dd4765`,
  created at `0x141dd4796` with `w>>2, h>>2`, format `0x1c` = **28 = DXGI_FORMAT_BC5_UNORM**);
* `param_1 + 0x20 / +0x28 / +0x30` — the three source views the kernel reads as
  `cSrc1/cSrc2/cSrc3`, each bound through vtable slot `0x10` (`CALL qword ptr [RAX+0x10]` at
  `0x141dd47dc`, `0x141dd4820`, `0x141dd4864`);
* `param_1 + 0x50` — the destination view, bound at `0x141dd48a6`.

The compute is dispatched by `FUN_141dd53d0(param_1, 7, uVar10, uVar9)` — `0x141dd48bc MOV EDX,0x7`
then `0x141dd48c4 CALL 0x141dd53d0` — and a second dispatch with technique `10` follows the BC5
block pass (`FUN_141dd53d0(param_1,10,uVar10,uVar9)` later in the same function).
`UNKNOWN`: which subresource of the height texture each of the three views points at — the
subresource index is packed into the vtable-call arguments and the decompiler loses it.

The kernel itself is the shipped `terrain_compress.fx:297-304` quoted by the viewer:

```
h0 = TEXELFETCH2D(cSrc1, coord,             0).r;
hx = TEXELFETCH2D(cSrc2, coord + int2(1,0), 0).r;
hz = TEXELFETCH2D(cSrc3, coord + int2(0,1), 0).r;
dx = float3(1, (hx - h0) * cNormalScale, 0);
dz = float3(0, (hz - h0) * cNormalScale, 1);
n  = normalize(cross(dz, dx));
```

### 5.2 `cNormalScale` — **answered**

The constant-buffer slot is `param_1 + 0x100` (the shader's `cbTerrainCompress + 0xA0`), and it is
computed, not typed in:

```
0x141dd4638  MOVAPS XMM7,XMM3                 ; XMM7 = param_4 (the 4th float arg)
0x141dd4724  MOV ECX,dword ptr [RBP + 0x10]   ; CL = page mip level k
0x141dd4727  MOV EAX,0x1
0x141dd4729  SHL EAX,CL                       ; 1 << k
0x141dd4736  MOVD XMM6,EAX
0x141dd4746  CVTDQ2PS XMM6,XMM6               ; (float)(1 << k)
0x141dd475c  MULSS XMM6,XMM7                  ; (float)(1<<k) * param_4
0x141dd4867  MOVSS XMM0,dword ptr [0x14550de70]   ; 0x43800000 = 256.0f
0x141dd487a  DIVSS XMM0,XMM6
0x141dd488e  MOVSS dword ptr [RSI + 0x100],XMM0   ; cNormalScale
0x141dd487e  MOV   dword ptr [RSI + 0x104],EAX    ; border texels (5th arg)
```

and the caller supplies `param_4` from the island:

```
0x141dda52b  MOVSS XMM3,dword ptr [R14 + 0xb0]    ; R14 = island (0x141dda37e MOV R14,RCX)
                                                  ; island+0xb0 = UnitScale (see §1.4)
```

Therefore:

```
cNormalScale = 256.0f / ( (float)(1 << mip) * UnitScale )
```

* **The literal is `256.0f`, at `0x14550de70`** (bytes `00 00 80 43`).
* The other factor is **`UnitScale`**, `island+0xb0`, a serialized `float` in the terrain settings
  block (`FUN_141c72510`, tag `"UnitScale"`).
* At mip 0 with `PageSize 512` over a 16 world-unit page, `UnitScale = 16/512 = 0.03125`, so
  `cNormalScale = 256 / 0.03125 = 8192`.
* The `1 << mip` divisor is why the gain halves per level: a mip-`k` texel is `2^k` times wider.

This is *arithmetically identical* to the viewer's derivation `256 · texelsPerWorldUnit`, because
`texelsPerWorldUnit = 1/UnitScale` at mip 0 — but the engine's source of truth is `UnitScale`, not a
derived texel count, and the engine applies the `2^mip` divisor.

---

## 6. Tint pages — what `FUN_141dd00d0` does differently

`+0x65` is the discriminator, and the shipped data settles which page is which.

| | `/normalmaps/` (`island+0x4c0`) | `/tintmaps/` (`island+0x5a0`) |
|---|---|---|
| `+0x65` | `!= 0` | `== 0` |
| extension | `.ctt` | `.dds` |
| format | FileDB `HeightMap` + zlib, 4-level mip chain | **BC1 / DXT1** |
| writer | `FUN_141dd2540` | `rdsdk__WriteBC1ImageToDDS(auStack_60, lStack_100, uVar7)` |
| reader | `FUN_141f78490` async → `FUN_141dcf910` → `FUN_141dd11e0` | `FUN_141ebca50(DAT_1462bc750, …)` with a request struct |
| cell field | `Cell+0x50` | `Cell+0x38` |
| source data | one byte per texel | BC1 blocks, one per `0x28`-byte record |

Empirical, `colony01_d_06`:

```
normalmaps/0/2x3.ctt     9703 bytes   _CTT + zlib + FileDB
tintmaps/0/2x2.dds     131200 bytes   "DDS " hdr 124, 512 x 512, mipmaps 1, fourcc "DXT1",
                                      pf.flags 0x4, caps 0x4001000
```

So a tint page is a **single-mip 512 × 512 BC1 DDS** — no mip chain in the shipped files, and
`512 = PageSize`, i.e. the tint grid carries **no border ring** (unlike the height page's 528).

The `.dds` path is chosen in `FUN_141dd1d50`, which is the shared path builder:

```c
pwVar1 = L".dds";
if (param_7 != '\0') pwVar1 = L".ctt";
FUN_1400537f0(param_2, L"%ls%d/%d%s%d%s", dir, param_6, param_4, &DAT_1452018e4, param_5, pwVar1, 0);
```

`DAT_1452018e4` is `"x"` (`0x1452018e4` = `78 00 00 00`), so the file is `<dir><level>/<x>x<y>.<ext>`.

### 6.1 Tint level → world space

The path format is `"%ls%d/%d%s%d%s"` with `param_6` = **level**, `param_4` = x cell, `param_5` = y
cell. So level is a directory, not a suffix: `tintmaps/<level>/<x>x<y>.dds`.

`UNKNOWN`: the *span* of one tint cell in world units is not written by any function I read. The
only shipped anchor is `512 = PageSize` and the height page's `528 = PageSize + 2·8` covering the
same 16 world units (`UnitScale 0.03125`, per the viewer's measurement), which puts a level-0 tint
cell at `512 · 0.03125 = 16` world units. I did **not** find the code that computes a tint cell's
world rectangle; treat `16` as `INFERRED` from `PageSize · UnitScale`, not as a recovered constant.

---

## 7. Provenance summary

### PROVEN (address + instruction)

| claim | address |
|---|---|
| `.ctt` magic `_CTT` = `0x5454435f`, `len >= 8` | `0x141dcf963 CMP dword ptr [RDI],0x5454435f`; `0x141dcf95a CMP EBP,0x8` |
| zlib at offset 8, out size = `[+4]` | `0x141dcf96b MOV EDX,[RDI+4]`; `0x141dcf980 LEA R8,[RDI+8]`; `0x141dcf99e CALL 0x140166520` |
| decode entry is `FUN_141dd11e0` | `0x141dcf9bd CALL 0x141dd11e0` |
| `page16 = byte << 8` | `0x141dd1a65 MOVZX`; `0x141dd1a69 SHL CX,0x8`; `0x141dd1a72 MOV word …` |
| writer emits one byte per texel | `0x141dd2a07 MOVZX ECX,byte ptr […+RDX*2]`; `0x141dd2a10 MOV byte ptr […],CL` |
| page vector at decoded `+0x58`, 4 entries | `0x141dd1721 LEA RDI,[R15+0x58]`; `0x141dd172f CALL 0x141e069c0` |
| `ScaleFactor[3]`/`QuantBits[3]` at `+0x70`/`+0x7c` | `0x141dd173e MOVUPS [R15+0x70],XMM0`; `0x141dd1749 MOVSD [R15+0x80],XMM0` |
| `ScaleFactor = {2048,1024,512}` | `0x1451fd3b0` (`00 00 00 45`, `00 00 80 44`, `00 00 00 44`) |
| `QuantBits = {6,7,8}` | `0x1451fd3c8` (`06`,`07`,`08`) |
| constants loaded at run time | `0x141dda459`, `0x141dda466`, `0x141dda479`, `0x141dda485` |
| page index = mip index, raw 16-bit copy | `FUN_141dd41c0`: `uVar8 = uVar1 >> k`, `uVar8*2` bytes/row, subresource `uVar13` |
| pages freed after upload | `FUN_141dd1b30` lines 35–54 |
| `+0x65` selects `.ctt` vs `.dds` | `FUN_141dd00d0` `if (*(char *)(param_1 + 0x65) == '\0')`; `FUN_141dcfb40` line 44 |
| tint writer is BC1 | `rdsdk__WriteBC1ImageToDDS(auStack_60, lStack_100, uVar7)` in `FUN_141dd00d0` |
| `cNormalScale = 256.0f / (2^mip · UnitScale)` | `0x141dd4867`, `0x141dd487a`, `0x141dd488e`, `0x141dd475c`; caller `0x141dda52b` |
| `256.0f` literal | `0x14550de70` = `00 00 80 43` |
| `UnitScale` = `island+0xb0` | `FUN_141c72510` `pfStack_50 = (float *)(param_1 + 0xc)` + tag immediates; `0x141dd6f86 LEA RCX,[RDI+0xa4]` |
| `HeightPageBorderTexels` = `island+0xe8` | `FUN_141c72510` `FUN_1400997c0(param_2,"HeightPageBorderTexels",param_1+0x44,0)` |
| border subtracted twice for the normal target | `FUN_141dd4610` `uVar9 = … + param_5 * -2`; `0x141dda521 MOV EAX,[R14+0xe8]` |
| BC5 target at `(w-2b)>>2 × (h-2b)>>2`, format `0x1c` | `0x141dd4786`/`0x141dd478a SHR …,0x2`; `0x141dd477e MOV [RSP+0x28],0x1c` |
| mesh pages at `island+0x148` | `FUN_141ddcd00(param_1 + 0x148, …)` at `0x141dd7c70` |
| dirs at `island+0x530` / `+0x610` | `FUN_141dd7c70` `FUN_14004eec0((param_1 + 0x530), …)` / `(param_1 + 0x610)` |

### INFERRED

* The residual formula of §3.5. The bias means (`32.00 / 64.01 / 128.01`) and the 4× smoothness gain
  are measured; the arithmetic is the GPU shader's, whose source is not in this repository.
* Band 2's `QuantBits = 8`. It is **absent** from every shipped file; the value comes from
  `0x1451fd3d0` and from the measured bias `128 = 2^7`.
* `DXGI_FORMAT_BC5_UNORM = 28` for the format id `0x1c`. Standard DXGI numbering, not disassembled.
* `UnitScale` for `moderate_3rdparty06_01` = `0.03125`, hence `cNormalScale = 8192` at mip 0.
  Derived from `PageSize 512` over a 16 world-unit page (the viewer's measurement), not read from
  the document.
* Tint level-0 cell span = 16 world units (§6.1).

### UNKNOWN — and what was tried

* **The writer/reader byte asymmetry.** The reader puts a band byte in the **high** half of the
  16-bit texel (`SHL 8`, `0x141dd1a69`); the writer reads the byte at **stride 2** from the 16-bit
  page (`0x141dd2a07`), which for a `byte<<8` page is the low byte. A save→load round trip therefore
  is not bit-exact in the low byte. Tried: full decompile of `FUN_141dd2540` and `FUN_141dd11e0`,
  disassembly of both loops, and a byte-level decode of a shipped page (whose `Downsampled` is
  `byte<<8`, consistent with the reader). I did **not** find a code path that reconciles them; the
  shipped files were not produced by this writer, or the writer is only used for GPU-synthesised
  pages. Reported as an open asymmetry, not as a defect.
* **The GPU composition shader.** `terrain_compress.fx` is not in this repository (no `*.fx` /
  `*.fxh` under the workspace root), so `ComputeNormalMap` and the Synthesize technique were not
  read here.
* **`HeightPageBorderTexels`' numeric value in the document.** The `.a7m` is a `Resource` archive;
  `b'HeightPageBorderTexels'` does not occur at a plain offset, so it is inside a compressed
  section. The viewer's measured 8 and the observed `528`/`512` split agree with it.
* **The value of `island+0xb0 UnitScale` per island** — same reason.
* `FUN_141dd3640`'s 4-byte-per-texel intermediate format id `0x14` is not identified.

---

## 8. Comparison with the viewer

`src\IslandEditor.Viewer\HeightPageTerrain.cs` **does not exist**. The decoder is
`src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs`; the viewer side is
`src\IslandEditor.Viewer\Terrain\TerrainHeightPages.cs` and `TerrainNormals.cs`.

### Agrees with the binary

| viewer | binary | verdict |
|---|---|---|
| `Centre => 1 << (QuantBits - 1)` (`HeightPageTerrain.cs:24`) | measured bias `32.00 / 64.01 / 128.01` (§3.5) | **correct** |
| `Step => ScaleFactor / (1 << QuantBits)` (`:27`) | `2048/64 = 32`, `1024/128 = 8`, `512/256 = 2` | **correct** |
| `CHeightPage::DeserializeCTT 0x141dd11e0` turns each band into `(uint16)byte << 8` (`:48-49`) | `0x141dd1a65/69/72` | **correct** |
| `ScaleFactor[3]` / `QuantBits[3]` at `+0x70` / `+0x7c` (`:50`) | `0x141dd173e` zero-fill, lines 404–405 | **correct** — but on the *decoded* object, not on `CHeightPage` |
| bands finest-first, `528² / 264² / 132²`, coarse `66²` (`:45-46`) | §3.3 | **correct** |
| `UploadPages 0x141dd41c0` uploads a 16-bit mip chain (`:54`) | `uVar1 >> k`, `width*2` bytes/row | **correct** |
| page stored size `PageSize + 2·HeightPageBorderTexels = 528` (`:33`) | `528`, `+0xe8` | **correct** |
| normal target `(w-2b) × (h-2b) = 512×512`, BC5 at `>>2` (`:37-41`) | `FUN_141dd4610` | **correct** |
| kernel `terrain_compress.fx:297-304` (`:19-25`) | matches the bound resources in `FUN_141dd4610` | **correct** |
| `Reconstruct` is **viewer-only**, no engine function performs it (`:52-53`) | §3.5 | **correct** |

### Differences that matter

1. **`cNormalScale` is recovered and the viewer cites it.** The engine computes
   `256.0f / (2^mip · UnitScale)`; the literal `256.0f` is at **`0x14550de70`** and `UnitScale` is
   `island+0xb0` (§5.2). `TerrainNormals.cs:46-53` now records that address and the expression; the
   viewer's `256 · texelsPerWorldUnit` is arithmetically the same at mip 0.

2. **The band parameters come from the engine table, not from a typed-in default.** `ScaleFactor[3]`
   is `{2048, 1024, 512}` at `0x1451fd3b0` and `QuantBits[3]` is `{6, 7, 8}` at `0x1451fd3c8`;
   band 2's `QuantBits` is absent from every shipped file, and `HeightPageTerrain` takes the engine's
   `8` for that slot. A band with no record outside the table is dropped with a `RenderOmission`
   naming `0x1451fd3b0/0x1451fd3c8` (`HeightPageTerrain.cs:179-234`) instead of substituting `1.0`.

3. **The viewer's `PageSize / span` texel count and the engine's `UnitScale` are the same number
   seen from opposite ends.** `UnitScale` is world-units-per-texel; the viewer stores
   texels-per-world-unit. Same value, but the engine's field is `island+0xb0`, and it is what the
   normal gain is divided by.

4. **The brief's chain is inverted.** `FUN_141dbeeb0` and `FUN_141dd00d0` are the writer (§0). A
   reader of `FUN_141dd00d0` will conclude the page format is produced by `FUN_141dd2540` — which is
   true, but it is the *encoder*; the decoder is `FUN_141dcf910 → FUN_141dd11e0`.

5. **`docs/anno1800/island/HEIGHT-PAGE.md` §"Retraction" should be softened.** It withdrew the residual formula
   because "no recovered function performs it". That is still true for the **CPU** — but the bands
   measure exactly zero-mean on `2^(q-1)` with steps `32/8/2`, which is what `ScaleFactor`/
   `QuantBits` in `cbTerrainCompress` are *for*. The formula is not CPU code; it is the GPU pass's
   contract, and it should be labelled as such rather than as a fitted guess.

---

## 9. What I did not do

* No `.fx`/`.fxh` was read — none ships in this repository.
* No live `ReadProcessMemory` of `island+0xb0` / `island+0xe8`; no debugger was attached (per
  `AGENTS.md`).
* The `.a7m` `Resource` container was not unpacked, so the per-island `UnitScale` and
  `HeightPageBorderTexels` values are the viewer's measurements plus the arithmetic check
  `528 = 512 + 2·8`.
* `FUN_141dd2540`'s byte-at-stride-2 read was not reconciled with the reader's `<< 8` (§7, UNKNOWN).
