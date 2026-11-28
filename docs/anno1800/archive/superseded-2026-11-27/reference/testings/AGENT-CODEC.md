# Anno 1800 — RD3D texture pipeline (DDS → GPU) and block-codec audit

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Program: `Anno1800.exe` (Ghidra project `ghproj_fxo`, read-only, no analysis).
All addresses are image-base-relative RVA-style VAs as used by the project (`0x14xxxxxxx`).
Everything below is from decompilation/disassembly unless explicitly marked as inference.

---

## 1. The numeric EFormat → DXGI_FORMAT table

### 1.1 The enum is built at runtime from `RF_*` names

`FUN_141eeb3a0` (`0x141eeb3a0`, body `0x141eeb3a0..0x141eebc0f`) is the one-time
registrar. For each engine format it does:

```
FUN_14004f950(auStack_28, "RF_BC7");      // make std::string
puVar6 = FUN_141f09c00();                 // name -> slot lookup
*puVar6 = 0x2b;                           // numeric id
FUN_14004f180(auStack_28);
```

Resulting numeric values (verbatim from the decompilation):

| id | name | id | name | id | name |
|----|------|----|------|----|------|
| 1 (0x01) | RF_D16 | 16 (0x10) | RF_R8_UINT | 31 (0x1f) | RF_R10G10B10A2 |
| 2 (0x02) | RF_D24S8 | 17 (0x11) | RF_R16 | 32 (0x20) | RF_R11G11B10F |
| 3 (0x03) | RF_D32FS8 | 18 (0x12) | RF_R16F | 33 (0x21) | RF_BC1 |
| 4 (0x04) | RF_D32F | 19 (0x13) | RF_R16_UINT | 34 (0x22) | RF_BC1_SRGB |
| 5 (0x05) | RF_R8G8B8X8 | 20 (0x14) | RF_R32F | 35 (0x23) | RF_BC2 |
| 6 (0x06) | RF_R8G8B8A8 | 21 (0x15) | RF_R32_UINT | 36 (0x24) | RF_BC2_SRGB |
| 7 (0x07) | RF_R8G8B8A8_SNORM | 22 (0x16) | RF_R16G16F | 37 (0x25) | RF_BC3 |
| 8 (0x08) | RF_R8G8B8A8_SRGB | 23 (0x17) | RF_R32G32F | 38 (0x26) | RF_BC3_SRGB |
| 9 (0x09) | RF_B8G8R8A8 | 24 (0x18) | RF_R32G32_UINT | 39 (0x27) | RF_BC4 |
| 10 (0x0a) | RF_A8 | 25 (0x19) | RF_R32G32B32F | 40 (0x28) | RF_BC5 |
| 11 (0x0b) | RF_R8 | 26 (0x1a) | RF_R32G32B32_UINT | 41 (0x29) | RF_BC6H_UNSIGNED |
| 12 (0x0c) | RF_R8G8 | 27 (0x1b) | RF_R16G16B16A16F | 42 (0x2a) | RF_BC6H_SIGNED |
| 13 (0x0d) | RF_R8G8B8 | 28 (0x1c) | RF_R16G16B16A16_UINT | 43 (0x2b) | RF_BC7 |
| 14 (0x0e) | RF_R5G6B5 | 29 (0x1d) | RF_R32G32B32A32F | 44 (0x2c) | RF_BC7_SRGB |
| 15 (0x0f) | RF_R24X8 | 30 (0x1e) | RF_R32G32B32A32_UINT | 45 (0x2d) | invalid / "not found" |

`FUN_141eeb3a0` returns `0x2d` (45) when the name lookup fails (`LAB_141eebb8a`, `uVar5 = 0x2d`),
so 45 is the "invalid" sentinel, not a format.

**So: BC7 = 43 (0x2b), BC7_SRGB = 44 (0x2c).**

### 1.2 Name table `0x145f04a70` (the anchor you already had)

`ptrstr 0x145f04a70 46` confirms 46 `char*` entries and the same numbering:

```
[0]  "UNKNOWN"     [33] "BC1"      [40] "BC5"
[1]  "D16"         [34] "BC1_SRGB" [41] "BC6H_UNSIGNED"
...                [35] "BC2"      [42] "BC6H_SIGNED"
[31] "R10G10B10A2" [36] "BC2_SRGB" [43] "BC7"        <- 0x1451e9344
[32] "R11G11B10F"  [37] "BC3"      [44] "BC7_SRGB"   <- 0x1451e9018
                   [38] "BC3_SRGB" [45] "NULL"       (sentinel, end of table)
```

### 1.3 The numeric table: `0x1451f5920`, u32[45], index = EFormat id

Read out with `hex 0x1451f5920 200`. Entries 0..44, followed by three zero dwords
(`0x1451f59d4..0x1451f59df`); a different table starts at `0x1451f59e0` (`0x2f, 0x16`).

| EFormat | DXGI | name | EFormat | DXGI | name |
|---|---|---|---|---|---|
| 0 | 0 | UNKNOWN | 23 | 16 | R32G32_FLOAT |
| 1 | 0x37 (55) | D16_UNORM | 24 | 17 | R32G32_UINT |
| 2 | 0x2d (45) | D24_UNORM_S8_UINT | 25 | 6 | R32G32B32_FLOAT |
| 3 | 0x14 (20) | D32_FLOAT_S8X24_UINT | 26 | 7 | R32G32B32_UINT |
| 4 | 0x28 (40) | D32_FLOAT | 27 | 10 | R16G16B16A16_FLOAT |
| 5 | 0x58 (88) | B8G8R8X8_UNORM | 28 | 12 | R16G16B16A16_UINT |
| 6 | 0x1c (28) | R8G8B8A8_UNORM | 29 | 2 | R32G32B32A32_FLOAT |
| 7 | 0x1f (31) | R8G8B8A8_SNORM | 30 | 3 | R32G32B32A32_UINT |
| 8 | 0x1d (29) | R8G8B8A8_UNORM_SRGB | 31 | 24 | R10G10B10A2_UNORM |
| 9 | 0x57 (87) | B8G8R8A8_UNORM | 32 | 26 | R11G11B10_FLOAT |
| 10 | 0x41 (65) | A8_UNORM | 33 | 0x47 (71) | BC1_UNORM |
| 11 | 0x3d (61) | R8_UNORM | 34 | 0x48 (72) | BC1_UNORM_SRGB |
| 12 | 0x31 (49) | R8G8_UNORM | 35 | 0x4a (74) | BC2_UNORM |
| 13 | 0x58 (88) | B8G8R8X8_UNORM | 36 | 0x4b (75) | BC2_UNORM_SRGB |
| 14 | 0x55 (85) | B5G6R5_UNORM | 37 | 0x4d (77) | BC3_UNORM |
| 15 | 0x2e (46) | R24_UNORM_X8_TYPELESS | 38 | 0x4e (78) | BC3_UNORM_SRGB |
| 16 | 0x3e (62) | R8_UINT | 39 | 0x50 (80) | BC4_UNORM |
| 17 | 0x38 (56) | R16_UNORM | 40 | 0x53 (83) | BC5_UNORM |
| 18 | 0x36 (54) | R16_FLOAT | 41 | 0x5f (95) | BC6H_UF16 |
| 19 | 0x39 (57) | R16_UINT | 42 | 0x60 (96) | BC6H_SF16 |
| 20 | 0x29 (41) | R32_FLOAT | **43** | **0x62 (98)** | **BC7_UNORM** |
| 21 | 0x2a (42) | R32_UINT | **44** | **0x63 (99)** | **BC7_UNORM_SRGB** |
| 22 | 0x22 (34) | R16G16_FLOAT | | | |

**Answer to task 1:** table at `0x1451f5920`, 45 entries (ids 0..44), `[43] = 98 (BC7_UNORM)`,
`[44] = 99 (BC7_UNORM_SRGB)`.

### 1.4 Proof that name table and numeric table share one index

`FUN_141d4d2a0` (`0x141d4d2a0`) validates the device's format support list against the engine
enum and uses the *same* loop variable `iVar6` for both tables:

```
iVar6 = *(int *)(lVar8 + 0x38);                                    // 0x141d4d4xx
if (((&DAT_1451f5920)[iVar6] == aiStack_94[uVar12]) || (DAT_1462bc1a8 == 0)) ...
puStack_368 = (&PTR_s_UNKNOWN_145f04a70)[iVar6];                   // 0x141d4d5xx
```

The `READ` xrefs to `0x1451f5920` are at `0x141d4d42d` and `0x141d4d858` (inside `FUN_141d4d2a0`).

### 1.5 The DXGI side is also produced by an explicit reverse switch

`FUN_141db9090` (below) contains a `switch (dxgiFormat)` that assigns the EFormat id. This is the
DXGI→EFormat direction and it agrees exactly with table `0x1451f5920`:

| DXGI in DDS | EFormat | | DXGI in DDS | EFormat |
|---|---|---|---|---|
| 0x62 (98 BC7_UNORM) | 0x2b (43 BC7) | | 0x47 (71 BC1) / 'DXT1' 0x31545844 | 0x21 (33 BC1) |
| 99 (BC7_UNORM_SRGB) | 0x2c (44 BC7_SRGB) | | 0x48 (72) | 0x22 (34) |
| 0x5f (95 BC6H_UF16) | 0x29 (41) | | 0x4a (74) / 'DXT3' 0x33545844 | 0x23 (35) |
| 0x60 (96 BC6H_SF16) | 0x2a (42) | | 0x4b (75) | 0x24 (36) |
| 0x53 (83 BC5_UNORM) / 'BC5U' 0x55354342 | 0x28 (40) | | 0x4d (77) / 'DXT5' 0x35545844 | 0x25 (37) |
| 0x50 (80 BC4_UNORM) / 'BC4U' 0x55344342 | 0x27 (39) | | 0x4e (78) | 0x26 (38) |

(BC branches at `0x141db94xx..0x141db95xx`; `case 0x62: uStack_150 = 0x2b;` / `case 99: uStack_150 = 0x2c;`.)

---

## 2. The upload path: DDS payload → D3D12 resource, bytes copied verbatim

### 2.1 Chain (all verified)

```
RDA file bytes (DDS)
  └─ FUN_141db9090  (0x141db9090)  texture-object "set source from memory"
       · parses 128-byte DDS header, optional 20-byte DXT10 header
       · dxgiFormat -> EFormat  (switch above)
       · builds a descriptor: +0x00 = payload ptr, +0x08 = payload size,
                              +0x0c = texture type, +0x14 = EFormat,
                              +0x18 = width|height<<16, ...
       · CALL [this->vtbl + 0x80]            @0x141db968b
  └─ CTexture12 vtbl 0x1451f2028, slot +0x80 = FUN_141d67d10
       (CCommandContext12::CreateTexture)
       · dxgi = (&DAT_1451f5920)[desc->format]   @0x141d67e6a
       · dim  = (&DAT_1451f4040)[desc->type]     @0x141d67e0x   (table = {2,2,3,3,4})
       · CALL FUN_141d3f8c0(dim, dxgi, w, h, ...)   (0x141d3f8c0)
       · CALL FUN_141d3fbf0(ctx, tex, desc->data, ...) @0x141d6812d
  └─ FUN_141d3f8c0  (0x141d3f8c0)  builds D3D12_RESOURCE_DESC on stack and creates the resource
       · desc+0x00 Dimension, +0x08 Alignment, +0x10 Width, +0x18 Height,
         +0x1c DepthOrArraySize, +0x1e MipLevels, +0x20 Format, +0x24 SampleDesc,
         +0x28 Layout, +0x2c Flags      (0x141d3f8f5..0x141d3f9f7)
       · CALL [device->vtbl + 0xd8]  = CreateCommittedResource   @0x141d3fa4c
         (heap props 0x1451f4160, out ID3D12Resource at RBP+0x40)
  └─ FUN_141d3fbf0  (0x141d3fbf0)  subresource sizing from the DXGI format
       · blockDim = (&DAT_1451f2910)[dxgi]      @0x141d3fc86   (1 or 4)
       · bits/px  = (&DAT_1451f2b20)[dxgi]      @0x141d3f8f    (BC7 -> 8)
       · rowBytes  = ceil(w / blockDim) * ((blockDim*bpp*blockDim) >> 3)
       · sliceBytes= ceil(h / blockDim) * rowBytes
       · builds {dataPtr, rowBytes, sliceBytes}[] and CALL FUN_141d3dde0
  └─ FUN_141d3dde0  (0x141d3dde0)  staging + copy
       · CALL [device->vtbl + 0x130] = GetCopyableFootprints @0x141d3def2
       · CALL FUN_141d60500 (mapped upload-ring allocator)    @0x141d3df4a
       · CALL FUN_1443d82b0 = memcpy, once per block-row      @0x141d3e011
       · CALL [cmdlist->vtbl + 0x80] = CopyTextureRegion      @0x141d3e1b1
         (buffer path uses [resource->vtbl + 0x78] = WriteToSubresource @0x141d3e0fe)
```

Supporting facts:

* `0x141d67d10` is only referenced from vtable slot `0x1451f20a8` (= `0x1451f2028 + 0x80`),
  i.e. it is `CTexture12::CreateTexture` as a virtual.
* `0x141db968b` is `CALL qword ptr [RAX + 0x80]` with `RCX=this`, `RDX=&desc`.
* `0x1451f2910` / `0x1451f2b20` are only referenced from `FUN_141d3fbf0` (`0x141d3fc86`,
  `0x141d3fc8f`) and `FUN_141dba550` (`0x141dba5aa`, `0x141dba5b3`).
  `(&DAT_1451f2910)[98] = 4` and `(&DAT_1451f2b20)[98] = 8` → BC7 = 4x4 block, 8 bits/texel
  = 16 bytes per block. This is the standard BC7 block size, and it is what the copier uses to
  size the copy.

### 2.2 The copy is verbatim — no decode anywhere in the path

The inner loop of `FUN_141d3dde0` (decompiled):

```
lVar15 = <dst staging row> ;  lVar8 = plVar6[-2] (source = DDS payload pointer)
FUN_1443d82b0(lVar10, lVar14 * plVar6[-1] + lVar12 + lVar8, uVar5);
```

* `uVar5` is `*puStack_118`, i.e. `pRowSizeInBytes` returned by **GetCopyableFootprints** — the
  pitch D3D12 itself wants for that format/subresource.
* `FUN_1443d82b0` is the CRT `memcpy` (switch-on-size vectorised copy, `0x1443d82b0`).
* The source pointer is exactly the descriptor's data pointer that `FUN_141db9090` set to
  `buffer + 0x80` (or `buffer + 0x94` when a DXT10 header is present):
  `*param_2 = (longlong)piStack_48;` and `piStack_48 = piVar2 + 0x20` / `piVar2 + 0x25`.
* `*(int *)(param_2 + 1) = iStack_40;` is the payload size (`fileSize - 0x80` / `- 0x94`).

There is no intermediate CPU buffer sized for decoded pixels, no conversion loop, and no call to
any decode routine between the file bytes and the staging memcpy. The engine therefore hands the
**compressed block stream** to D3D12 unchanged.

---

## 3. Block-codec search

### 3.1 String sweep

`strings` over all 67 506 defined strings:

| terms | hits | verdict |
|---|---|---|
| `bc7 bc6 squish ispc bc7enc dxt` | 7 hits, all engine format names: `0x1451e9018 "BC7_SRGB"`, `0x1451e9330/0x1451e9348 "BC6H_*"`, `0x14520fa28..0x14520fa58 "RF_BC6H_*/RF_BC7*"` | no codec library |
| `PictureLoader ReadDDS LoadDDS DirectXTex nvtt compressonator texconv ImageFunctions` | 2 hits: `0x1452a5780` = `...\RDSdk\PictureLoader\ImageFunctions.cpp`, `0x1452a65a0` = `...\EXRLoader.cpp` | no third-party BC codec |
| `compress decompress encode decode` | 77 hits: zlib/HTTP (`144f66170 JobGetDataDecompressed::decompressData`), RDA (`1454a8220 DetectUncompressible`, `145058538 CompressFile`), audio (`STORM_EAL_ID_*_ENCODER/DECODER`), terrain (below) | no BC codec |

### 3.2 Function-level classification

| address | what it is | encoder / decoder? |
|---|---|---|
| `0x141eeb3a0` | EFormat registrar (RF_* → id) | neither |
| `0x141d67d10` | `CCommandContext12::CreateTexture` (EFormat→DXGI→desc) | neither |
| `0x141d3f8c0` | `CreateCommittedResource` wrapper | neither |
| `0x141d3fbf0` | per-subresource size computation | neither |
| `0x141d3dde0` | staging + `GetCopyableFootprints` + memcpy + `CopyTextureRegion` | **verbatim copy** |
| `0x141db9090` | DDS header parse + DXGI→EFormat switch + hand-off to CreateTexture | **no decode** |
| `0x141fcd480` | DDS/PNG header reader; picks DXGI 0x41/0x58/0x1c by channel count | neither |
| `0x141fa3710` | generic CPU image decoder: PNG `0x474e5089`, PSB `0x38425053`, `0x1312f76`…; **`if (*puVar3 == 0x20534444) return 0;`** → refuses DDS | PNG/PSB decoder only, **no DDS/BC decode** |
| `0x141fccaf0` | `rdsdk::WriteBC1ImageToDDS` (assert name `0x1452a5758`, file `ImageFunctions.cpp`); writes a `"DDS "` header with FourCC `"DXT1"` (`0x31545844`) and then writes each already-compressed mip (`param_2[-2] << 3` bytes) unchanged | **writer, not encoder** |
| `0x141fc9ea0` | DDS writer, `"DDS "` + `"DX10"` (`0x30315844`) header | writer |
| `0x141dd00d0` | terrain page debug dump: formats `"%ls%d/%d%s%d%s"` + `".dds"` and calls `0x141fccaf0` | dump only |

`WriteBC1ImageToDDS` is the only function in the binary whose name mentions a BC format. Its body
(`0x141fccaf0`) writes a fixed header (`uStack_188 = 0x7c20534444` = "DDS " + 124, `uStack_138 =
0x3154584400000004` = 4 + "DXT1") and then, for each entry of the caller's `{ptr,size}` array,
`WriteFile` of `param_2[-2] << 3` bytes straight from the pointer. No block packing, no endpoint
search, no partition search — it cannot encode anything.

### 3.3 Terrain "compression" is a GPU compute shader

Strings (all in the terrain-compress cluster):

```
0x145201368  "cbTerrainCompress"
0x145201250  "TerrainCompress.NormalTexBC5"
0x145201100  "TerrainCompress.pDecompressedHeightTex"
0x145201150  "StreamedPage.pCompressedHeightTex"
0x145201198  "TerrainCompress.DownsampledTex"
0x1452011f0  "CTerrainCompressor.PooledCompressedHeightTex"
0x145201380  "cDstCompressedNormal"
0x1452018f0  "data/shaders/fx/terrain_compress.fx"
0x145201938  "HEIGHT_COMPRESS_DELTA_COUNT"
0x145201958/0x145201980  "TERRAIN_COMPRESS_THREAD_GROUPS_Y/X"
0x1451e4e70  "RTT_TERRAIN_BAKE_COMPRESS"
```

* `FUN_141dd3290` (`0x141dd3290`) loads the effect:
  `FUN_140051850(auStack_38, L"data/shaders/fx/terrain_compress.fx")` then
  `FUN_141e9b9b0(...)`, with config defaults `TERRAIN_COMPRESS_THREAD_GROUPS_X = 8`,
  `TERRAIN_COMPRESS_THREAD_GROUPS_Y = 8`, `HEIGHT_COMPRESS_DELTA_COUNT`.
* `FUN_141dd53d0` (`0x141dd53d0`) is the dispatcher: `FUN_141cdd150` returns the pass count, then
  for each pass it binds state (`[pass->vtbl+0x28]`), dispatches
  `cmdlist->vtbl[200]((param_3+7)>>3, (param_4+7)>>3)` — 8x8 thread groups — and closes the pass
  (`[pass->vtbl+0x30]`). **It is compute, not a CPU codec.**
* `0x141dd3ae0` (the address you flagged as "CompressPages"; = `CTerrainCompressNode::Compress`):
  binds `"TerrainCompress.pDecompressedHeightTex"` (`0x141dd3b7f`), copies the source page mip by
  mip into `param_1+0x128` via texture-bind slots, then `FUN_141dd53d0(param_1, 4, w, h)` once and
  `FUN_141dd53d0(param_1, 5)` per mip. It is the **height-page decompressor**, done in the compute
  shader. It contains no block packing/unpacking code.
* `FUN_141dd3640` (`0x141dd3640`) is the height-page *compressor*:
  creates a `R32F` target (`FUN_141dd5580(...,4,0x14)` = EFormat 20) and
  `"StreamedPage.pCompressedHeightTex"` at EFormat `0x11` (17 = R16, `0x141dd36xx`), copies the
  source rows into the R32F texture with `memcpy` between `Map`/`Unmap`
  (`[tex->vtbl+0xb0]` / `[tex->vtbl+0xb8]`), then dispatches techniques **0** (per mip), **1**, **2**
  at 1/8 size. Output is a 16-bit delta-coded height texture — not a BC format.
* `FUN_141dd4610` (`0x141dd4610`) is the normal-map path: creates
  `"TerrainCompress.NormalTexBC5"` (`0x145201250`) at `w>>2, h>>2` with EFormat `0x1c`
  (28 = R16G16B16A16_UINT, i.e. one 8-byte texel per 4x4 block), binds it, dispatches technique
  **7**, then technique **10**; `FUN_141dd4c40` binds the result as `"cDstCompressedNormal"`.
  So BC5-style normal blocks are produced **by the compute shader on the GPU**, one block per
  shader invocation group — there is no CPU BC5 encoder.

Technique indices observed: 0/1/2 (height downsample+delta, `0x141dd3640`), 4/5 (height page
decompress, `0x141dd3ae0`), 7/10 (normal BC5 encode, `0x141dd4610`). Prior session notes
(`..\..\archive\testings\RD3D-TERRAIN-BAKE.md`) agree: techniques 6/8/9/7 are compute mip generation, 4/5 height-page
compression.

---

## 4. Bottom line

1. **A shipped DDS is never decoded by the engine.** `FUN_141db9090` reads only the 128-byte DDS
   header (plus the 20-byte DXT10 header), translates `dxgiFormat` → EFormat with a switch, and
   stores `payloadPtr = buffer + 0x80/0x94`, `payloadSize = fileSize - header`.
2. **The EFormat is translated back to DXGI** by `(&DAT_1451f5920)[format]` at `0x141d67e6a`
   (BC7 → 98, BC7_SRGB → 99) and becomes the `Format` field of a `D3D12_RESOURCE_DESC`
   (`0x141d3f905`, `+0x20`), which is passed to `CreateCommittedResource` at `0x141d3fa4c`.
3. **The compressed bytes are copied verbatim**: `GetCopyableFootprints` (`0x141d3def2`) gives the
   block-row pitch, `memcpy` (`0x141d3e011`) copies the payload rows into a mapped upload buffer,
   and `CopyTextureRegion` (`0x141d3e1b1`) puts them in the resource. Nothing expands the blocks.
4. **BC7 is decoded by the GPU (D3D12 native BC7_UNORM / BC7_UNORM_SRGB).** There is no CPU BC7
   decoder, no CPU BC7 encoder, and no engine compute-shader BC7 decoder in `Anno1800.exe`.
5. The only block-compression code the engine *executes* is its own terrain compute shader
   (`data/shaders/fx/terrain_compress.fx`), which writes BC5-style normal blocks (techniques 7/10)
   and a 16-bit delta height codec (techniques 0/1/2, 4/5) on the GPU. The only BC-related
   *file* code is `rdsdk::WriteBC1ImageToDDS`, a debug dump that writes pre-compressed DXT1 data,
   not an encoder.

---

## 5. UNKNOWN

* **No proof of absence for every possible CPU codec.** The search was string-based
  (`bc7/bc6/squish/ispc/bc7enc/dxt/DirectXTex/nvtt/compressonator/texconv`) plus manual
  classification of every function touching `0x20534444`, `0x1451f5920`, `0x1451f2910`,
  `0x1451f2b20`. A table-only BC decoder with no strings could in principle exist; none was found
  and none is reachable from the texture path, but this is not a formal proof.
* **Content of `terrain_compress.fx` is UNKNOWN here.** The compiled FXO was not disassembled in
  this pass; the technique→work mapping (0/1/2 height, 4/5 decompress, 7/10 normals) is inferred
  from dispatch sites, resource names and the shader's constant names, not from shader bytecode.
  In particular the exact BC5 bit layout written by technique 7/10 is unverified.
* **Where `WriteBC1ImageToDDS`'s input blocks come from is UNKNOWN.** `FUN_141dd1de0` (which builds
  the `{ptr,size}` list for the dump) was not decompiled; it may return shipped BC1 page data or
  GPU-produced data.
* **Runtime size agreement is UNKNOWN.** The code assumes the DDS payload is exactly the sum of
  the subresource sizes computed in `FUN_141d3fbf0`; no runtime check of that equality was made.
* **Desc fields `+0x1c`/`+0x20`/`+0x24`/`+0x28`** (mip count / array size / 10-bit flags) are only
  partially resolved; they are built from DDS mip/depth fields and from `CTexture12` fields
  (`this+0x98/+0x9c`) at `0x141db96xx` but their exact bit meanings were not fully proven.
* **EFormat 45 (`"NULL"`)** — whether it is ever stored as a real format, or only used as the
  "not found" return of `FUN_141eeb3a0`, is UNKNOWN.
* **DXGI 0x63 (99) vs 0x62 (98) selection for `_SRGB` variants** is proven only for the DDS path;
  whether the material system ever overrides sRGB-ness at bind time was not checked.
