# Anno 1800 — textures: DDS reader, shipped DDS formats, codec audit, texture upload

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-10 (newest source)
Supersedes: `anno1800/audit/DDS-INVENTORY.md`, `anno1800/readers/DDS-READER.md`, `anno1800/readers/READER-DDS.md`,        Superseded by: -
`anno1800/reference/testings/AGENT-CODEC.md`, `anno1800/reference/testings/RD3D-TEXTURES.md`, `audit/READER-DDS-2026-11-10.md`
(archived under `anno1800/archive/superseded-2026-11-27/`, see `docs/MOVED.md`)
Primary elsewhere: `readers/ENGINE-READERS-CATALOG.md` §6.1 (DDS reader `0x141db9090`, live) and §6.4 (PNG sniffer, live) —
not repeated here. Raw decompilations: `RD3D-TEXTURES-DECOMPILED.txt` (69 function blocks, `===== FUNCTION AT <addr> =====`).
Generator of §1: `src\IslandEditor.Dds` (`DdsReader <gameFolder> --out …`); its full generated output (per-format header
dumps with the first 128 bytes) stays in the archived `DDS-READER.md`. Terrain-page textures (`.ctt`, tint, bake arrays) →
`ANNO1800-09-TERRAIN-PAGES-MESH.md` / `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`; `.fxo` → `ANNO1800-06-SHADERS-FXO.md`;
renderer core → `ANNO1800-16-RENDERER-CORE.md`.
Ledger rows: none yet — proposed rows in §Z

Labels: **CONFIRMED** = address + instruction, or data counts (ideally two methods); **INFERRED**; **OPEN**; **NOT FOUND**.
Labels are the sources' own; none was upgraded in the merge. Everything here is Anno 1800.

Summary (CONFIRMED, two methods each):
- 160,374 `.dds`, 39,222,297,477 B, 0 unreadable, 0 not found (header read of every file, `DdsReader`; full chain
  validation, `DdsChainAudit`, §1).
- The engine never decodes a shipped DDS on the CPU: `0x141db9090` reads the 128-byte header (+20-byte DX10 header),
  maps `dxgiFormat` → engine EFormat by a switch, keeps `payloadPtr = buffer + 0x80/0x94`; `(&DAT_1451f5920)[format]`
  maps back to DXGI at `0x141d67e6a`; `CreateCommittedResource` `0x141d3fa4c`; `GetCopyableFootprints` `0x141d3def2`;
  `memcpy` `0x141d3e011`; `CopyTextureRegion` `0x141d3e1b1` — the GPU decodes BC7 (§2, §4, §5).
- sRGB is decided by the file's DXGI value, not by use (§2.5).
- The only engine block compression is GPU `terrain_compress.fx` (§5).

## 0. Section map

The previous (assembled) layout of this file kept each source section whole as §1.1–§8.1. This condensed layout merges
them by subject. Old merged § and source § → new §:

| source § | old merged § | new § |
|---|---|---|
| `DDS-READER.md` preamble, §1 What the reader reads, §2 Where the format name comes from | 1.1–1.3 | §1.1 |
| `DDS-READER.md` §3 Result, §4 Classified formats, §6 Not found, §7 Unreadable | 1.4, 1.5, 1.7, 1.8 | §1.2 |
| `DDS-READER.md` §5 Format + mip count / baseline diff; `DDS-INVENTORY.md` preamble table | 1.6, 1.12 | §1.3 (table) + §C row 1 |
| `DDS-READER.md` §8 texconv as the oracle | 1.9 | §1.4 |
| `DDS-READER.md` §9 Headers behind the inferred names | 1.10 | §1.5 (summary; dumps in archive) |
| `READER-DDS-2026-11-10` §1 The population (1.1 by format, 1.2 cubes/arrays/volumes, 1.3 non-multiple-of-4) | 1.14 | §1.2, §1.6, §1.7 |
| `DDS-INVENTORY.md` §Which reader handles each shipped format (+ odd fourCC, 8-bpp list, per-island inventory) | 1.13 | §6.1, §1.6, §1.8 |
| `DDS-READER.md` §10, `READER-DDS-2026-11-10` §9 How to reproduce | 1.11, 6.12 | §7 |
| `READER-DDS.md` preamble, §1 The functions | 2.1, 2.2 | §2.1 |
| `READER-DDS.md` §2 What the engine reads out of a DDS header; RD3D §3.7 | 2.3, 3.4(3.7) | §2.2 |
| `READER-DDS.md` §3 The format table (3.1–3.5); AGENT-CODEC §1 (1.1–1.5); RD3D §4 (4.1, 4.2) | 2.4, 2.9, 2.10 | §2.3, §2.4 |
| tint-side note (`readers/READER-CONTAINER-AND-TINT.md` §7.4) | 2.4 (3.6) | §2.4.4 |
| `READER-DDS.md` §4 sRGB | 2.5 | §2.5 |
| `READER-DDS.md` §5 Mip chain, array, depth, cube (+5b); RD3D §4.3, §4.4 | 2.6, 2.10 | §2.6, §2.7 |
| `READER-DDS.md` §6 Channel swizzle and premultiply | 2.7 | §2.8 |
| AGENT-CODEC preamble; RD3D preamble | 2.8, 3.1 | §3 preamble |
| RD3D §1 Class map, §2 Method table | 3.2, 3.3 | §3.1, §3.2 |
| RD3D §3 `CStreamedTexture` bodies (3.1–3.6), §4.5 formats used | 3.4, 2.10 | §3.3 |
| RD3D §5 Streaming policy | 3.5 | §3.4 |
| AGENT-CODEC §2 upload path; RD3D §6 Upload path | 4.1, 4.2 | §4.1, §4.2 |
| RD3D §7 Mip generation | 4.3 | §4.3 |
| AGENT-CODEC §3 Block-codec search, §4 Bottom line; RD3D §4.1a | 5.1, 5.2, 2.10 | §5 |
| `READER-DDS.md` §7 corpus, §8 reader vs engine, §9 code changes, §10 verification | 6.1–6.4 | §6.2, §6.3 |
| `READER-DDS-2026-11-10` preamble, §0, §2, §3, §4, §5, §6 | 6.5–6.11 | §6.1, §6.4–§6.8 |
| `READER-DDS.md` §11, AGENT-CODEC §5, RD3D §8, audit §8 (UNKNOWN / NOT FOUND) | 7.1–7.4 | §O |
| audit §7 Corrections to existing documents | 8.1 | §C |

## 1. Shipped DDS population (data, CONFIRMED)

Game `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`; index `file.db` v3, 442,067 live files, 38 archives, md5
`4e72cc883480ea26b719089537dd6981`. `.dds`: **160,374** files, **39,222,297,477 bytes** (36.53 GiB). Measured twice:
`DdsReader` (`src\IslandEditor.Dds`, reads the first 160 bytes of every `.dds` through `GameFileDatabase` +
`RdaFileSystem.ReadPrefix`, nothing extracted or cached; 2026-11-07) and `tools/projects/DdsChainAudit` (full chain validation,
2026-11-10). The 2026-11-07 `DdsAudit` run (`tools\projects\DdsAudit.exe "<game>"`) is the same population with fourCC read as text.

### 1.1 What the reader reads, and how a format is named

Layout = `dds.h` `DDS_HEADER` (124 bytes after the magic) + `DDS_HEADER_DXT10` when `dwFourCC == 'DX10'`. File offsets:

| offset | field | read as | used for |
|---:|---|---|---|
| 0 | `dwMagic` | `'DDS '` (0x20534444) | validity: anything else is NOT FOUND |
| 4 | `dwSize` | 124 | validity |
| 8 | `dwFlags` | `DDSD_*` | `DDSD_DEPTH` (0x00800000) makes `dwDepth` meaningful |
| 12 / 16 | `dwHeight` / `dwWidth` | u32 | extent |
| 20 | `dwPitchOrLinearSize` | u32 | reported, not interpreted |
| 24 | `dwDepth` | u32 | 1 unless `DDSD_DEPTH` and non-zero |
| 28 | `dwMipMapCount` | u32 | 0 means one surface |
| 76 | `ddspf.dwSize` | 32 | validity |
| 80 | `ddspf.dwFlags` | `DDPF_*` | which vocabulary applies |
| 84 | `ddspf.dwFourCC` | u32 | `'DX10'`, a FourCC string, or a D3DFORMAT number |
| 88 | `ddspf.dwRGBBitCount` | u32 | bits per pixel (uncompressed) |
| 92–104 | `ddspf.dwRBitMask` / `dwGBitMask` / `dwBBitMask` / `dwABitMask` | u32 | channel layout (uncompressed) |
| 108 / 112 | `dwCaps` / `dwCaps2` | `DDSCAPS_*` | `DDSCAPS2_CUBEMAP` (0x200) marks a legacy cube |
| 128 | `dxgiFormat` | DXGI_FORMAT | only when DX10 |
| 132 | `resourceDimension` | D3D10_RESOURCE_DIMENSION | `TEXTURE1D` / `TEXTURE2D` / `TEXTURE3D` |
| 136 | `miscFlag` | u32 | `D3D10_RESOURCE_MISC_TEXTURECUBE` (0x4) |
| 140 | `arraySize` | u32 | 6 for a cube, 6N for a cube array; 0 means 1 |

Four vocabularies, tried in order; a name is never guessed from size — if none names it, NOT FOUND with header bytes:

| order | condition | vocabulary | citation |
|---:|---|---|---|
| 1 | `dwFourCC == 'DX10'` | `DDS_HEADER_DXT10.dxgiFormat` → `DXGI_FORMAT` | `dxgiformat.h` |
| 2 | `dwFourCC != 0` and ≤ 0xFFFF | `D3DFORMAT` **number** | `d3d9types.h` |
| 3 | `dwFourCC != 0` and > 0xFFFF | FourCC string | `dds.h` |
| 4 | `dwFourCC == 0`, `dwRGBBitCount != 0` | channel layout from the masks | `dds.h` |

Rule 2: D3D9-era exporters wrote the numeric `D3DFORMAT` into `dwFourCC`; every `MAKEFOURCC` is ≥ 0x20202020 and
`d3d9types.h` has no member above 199, so the ranges cannot collide. Without rule 2 the numbers read as ASCII `q`, `t` —
the earlier baseline's bogus rows. Rule 2 is also what the engine implements (§2.3.1). Rule 4 names the layout in DXGI
order (channels sorted by lowest set bit: `A8R8G8B8` → `B8G8R8A8_UNORM`, `A8B8G8R8` → `R8G8B8A8_UNORM`); a non-contiguous
mask or a mask total above `dwRGBBitCount` is NOT FOUND. Cube: `dwCaps2 & DDSCAPS2_CUBEMAP` for rules 2–4,
`miscFlag & D3D10_RESOURCE_MISC_TEXTURECUBE` for rule 1.

FourCC strings accepted: `ATI1` BC4; `ATI2` BC5; `BC4U` BC4 unsigned; `BC5U` BC5 unsigned; `DXT1` BC1 (8-byte blocks,
optional 1-bit alpha); `DXT2` BC1 premultiplied; `DXT3` BC2 (explicit 4-bit alpha); `DXT4` BC3 premultiplied; `DXT5` BC3
(interpolated alpha); `GRGB` D3DFMT_G8R8_G8B8; `MET1` D3DFMT_MULTI2_ARGB8; `RGBG` D3DFMT_R8G8_B8G8; `UYVY` / `YUY2` packed
4:2:2 YUV.

### 1.2 Result by format

| format source | files | share |
|---|---:|---:|
| DX10 header → DXGI_FORMAT | 87,602 | 54.62% |
| legacy dwFourCC → FourCC string | 72,722 | 45.35% |
| uncompressed → channel masks | 33 | 0.02% |
| legacy dwFourCC → D3DFORMAT number | 17 | 0.01% |

17 distinct names cover the set; `DX10 BC7_UNORM` + `DXT1` are 159,814 files (99.65%), 38,814,348,704 B. Block-compressed:
**160,320** files (99.97%), **39,104,840,280** B. Cubes 19, 3D textures 4, arrays 3. Not found 0, unreadable 0.

| format (`DdsReader` name) | files | bytes | width | height | mips | depth | array | kind (`DdsChainAudit`) |
|---|---:|---:|---|---|---|---|---|---|
| DX10 BC7_UNORM | 87,594 | 28,673,931,176 | 4..12288 | 4..4608 | 1..13 | 1 | 1 | 2D |
| DXT1 | 72,220 | 10,140,417,528 | 16..4096 | 16..4096 | 1..13 | 1 | 1 | 2D |
| BC4U | 423 | 151,447,944 | 128..2048 | 128..2048 | 8..12 | 1 | 1 | 2D |
| DXT5 cube | 3 | 100,664,160 | 2048 | 2048 | 12 | 1 | 1 | cube |
| D3DFORMAT 116 D3DFMT_A32B32G32R32F cube | 6 | 67,109,568 | 256..512 | 256..512 | 1..10 | 1 | 1 | cube |
| DX10 BC6H_SF16 | 2 | 25,166,120 | 512 | 512 | 1 | 48 | 1 | volume |
| uncompressed R8G8B8A8_UNORM | 22 | 23,534,064 | 8..2140 | 8..2048 | 1..7 | 1 | 1 | 2D |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F cube | 10 | 21,034,160 | 16..256 | 16..256 | 1..9 | 1 | 1 | cube |
| DXT5 | 76 | 13,158,496 | 32..2048 | 16..1024 | 1..11 | 16 | 1 | 2D 75, volume 1 |
| uncompressed L8_UNORM | 6 | 3,458,349 | 16..1024 | 32..1024 | 1..11 | 64 | 1 | 2D 5, volume 1 |
| uncompressed B8G8R8A8_UNORM | 3 | 1,763,028 | 64..1024 | 64..256 | 1..9 | 1 | 1 | 2D |
| DX10 R16G16_FLOAT | 1 | 349,672 | 256 | 256 | 9 | 1 | 1 | 2D |
| uncompressed A8_UNORM | 2 | 131,328 | 256 | 256 | 1 | 1 | 1 | 2D |
| DX10 BC7_UNORM_SRGB | 2 | 54,856 | 64..128 | 64..128 | 5 | 1 | 2 | **array** |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F | 1 | 43,816 | 64 | 64 | 7 | 1 | 1 | 2D |
| DX10 R8G8_UNORM | 2 | 24,872 | 32..64 | 128 | 1 | 1 | 1 | 2D |
| DX10 R8G8B8A8_UNORM | 1 | 8,340 | 32 | 32 | 1 | 1 | 2 | **array** |

`DdsChainAudit` groups the same files by the header's own vocabulary: DXT5 79 files / 113,822,656 B (2D 75, cube 3,
volume 1); uncompressed 32 bpp 25 / 25,297,092 B; D3DFORMAT 113 `A16B16G16R16F` 11 / 21,077,976 B (cube 10, 2D 1);
uncompressed 8 bpp 8 / 3,589,677 B (2D 7, volume 1).

**Chain closure** (`DdsChainAudit`): computes the chain the header declares (levels × slices, the format's own
block/texel size) and compares it with the archive bytes:

```
file.db v3: 442,067 live files, 38 archives
.dds files: 160,374, 39,222,297,477 bytes, 0 unreadable header(s)
chain status: exact 160,374 / 160,374   (0 truncated, 0 slack, 0 mip0-only, 0 overrun)
```

`sum(chain) + 160,374 × 128 B + 87,602 × 20 B = 39,222,297,477 B` — every shipped `.dds` holds exactly its declared chain,
no padding, no missing level; it is also the closure proof for the slice model (cube = 6 faces, `arraySize`, `depth`) on
the 69 non-2D-or-multi-level-special files.

**Mip histogram:** `1 mip` 69,744 files, 2 mips 9, 3 mips 946, 4 mips 3,301, 5 mips 9,266, 6 mips 12,398, 7 mips 16,368,
8 mips 17,343, 9 mips 13,030, 10 mips 10,298, 11 mips 6,409, 12 mips 1,202, 13 mips 60. **90,630 of 160,374 (56.5 %) ship
more than mip 0**; those levels are **7,506,158,581 B = 19.1 %** of the DDS bytes. Of the 69,744 single-level files,
69,658 are the terrain tint pages (`DXT1`, 512×512, under `…/tintmaps/…`) — so "the tint pages ship one mip"
(`DdsTexture.cs:12`) is true for tint pages only.

### 1.3 Format + mip-count rows, and the diff against the earlier baseline

Key `format + "+mips"/"+1 mip"` (the baseline's own key), so rows compare one to one:

| format | files | bytes | width | height | mips |
|---|---:|---:|---|---|---|
| DX10 BC7_UNORM +mips | 87,564 | 28,652,383,744 | 4..12288 | 4..4608 | 3..13 |
| DXT1 +1 mip | 69,658 | 9,139,129,600 | 512 | 512 | 1 |
| DXT1 +mips | 2,562 | 1,001,287,928 | 16..4096 | 16..4096 | 5..13 |
| BC4U +mips | 423 | 151,447,944 | 128..2048 | 128..2048 | 8..12 |
| DXT5 +mips | 59 | 12,066,784 | 32..2048 | 16..1024 | 2..11 |
| DX10 BC7_UNORM +1 mip | 30 | 21,547,432 | 4..2048 | 4..2048 | 1 |
| uncompressed R8G8B8A8_UNORM +1 mip | 21 | 1,165,680 | 8..2140 | 8..128 | 1 |
| DXT5 +1 mip | 17 | 1,091,712 | 32..256 | 32..256 | 1 |
| uncompressed L8_UNORM +mips | 5 | 3,457,197 | 16..1024 | 64..1024 | 7..11 |
| D3DFORMAT 113 cube +1 mip | 5 | 62,080 | 16 | 16 | 1 |
| D3DFORMAT 113 cube +mips | 5 | 20,972,080 | 256 | 256 | 9 |
| D3DFORMAT 116 cube +1 mip | 4 | 25,166,336 | 256 | 256 | 1 |
| DXT5 cube +mips | 3 | 100,664,160 | 2048 | 2048 | 12 |
| DX10 BC7_UNORM_SRGB +mips | 2 | 54,856 | 64..128 | 64..128 | 5 |
| D3DFORMAT 116 cube +mips | 2 | 41,943,232 | 256..512 | 256..512 | 9..10 |
| DX10 R8G8_UNORM +1 mip | 2 | 24,872 | 32..64 | 128 | 1 |
| uncompressed A8_UNORM +1 mip | 2 | 131,328 | 256 | 256 | 1 |
| uncompressed B8G8R8A8_UNORM +mips | 2 | 1,746,516 | 256..1024 | 256 | 5..9 |
| DX10 BC6H_SF16 +1 mip | 2 | 25,166,120 | 512 | 512 | 1 |
| DX10 R16G16_FLOAT +mips | 1 | 349,672 | 256 | 256 | 9 |
| DX10 R8G8B8A8_UNORM +1 mip | 1 | 8,340 | 32 | 32 | 1 |
| uncompressed B8G8R8A8_UNORM +1 mip | 1 | 16,512 | 64 | 64 | 1 |
| uncompressed L8_UNORM +1 mip | 1 | 1,152 | 32 | 32 | 1 |
| D3DFORMAT 113 +mips | 1 | 43,816 | 64 | 64 | 7 |
| uncompressed R8G8B8A8_UNORM +mips | 1 | 22,368,384 | 2048 | 2048 | 7 |

Three changes by construction explain every renamed or split row: cubes are part of the name, `D3DFORMAT` numbers are
decoded instead of read as ASCII, and uncompressed formats are named from their masks. Baseline rows (`DDS-INVENTORY.md`
/ `DdsAudit`) → new: `uncompressed 8 bpp +mips` → `uncompressed L8_UNORM +mips`; `q +1 mip` → `D3DFORMAT 113 … cube +1
mip`; `t +1 mip` / `t +mips` → `D3DFORMAT 116 … cube`; `DX10 #34 +mips` → `DX10 R16G16_FLOAT +mips` (all same files and
bytes, name corrected); `DXT5 +mips` count −3, bytes −100664160 (the 3 cubes split out of 62 / 112,730,944 B); gone and
redistributed: `uncompressed 32 bpp +1 mip` (22 files, 1,182,192 B), `q +mips` (6, 21,015,896 B), `uncompressed 8 bpp +1
mip` (3, 132,480 B), `uncompressed 32 bpp +mips` (3, 24,114,900 B), into the new rows `R8G8B8A8_UNORM +1 mip`,
`B8G8R8A8_UNORM +1 mip`, `L8_UNORM +1 mip`, `D3DFORMAT 113 +mips`, `D3DFORMAT 113 cube +mips`, `DXT5 cube +mips`,
`A8_UNORM +1 mip`, `B8G8R8A8_UNORM +mips`, `R8G8B8A8_UNORM +mips`. Unchanged rows: **10**. Both totals 160,374 files /
39,222,297,477 B. (Baseline ranges printed as `512..512`, `16..16`, `256..256`, `32..32`, `128..128`; `DdsAudit` read
`q`/`t` as ASCII of the number — §C row 1.)

### 1.4 texconv as the oracle (one file per format)

Each format's smallest file extracted (`tools\projects\RdaConsole\bin\x64\Debug\net10.0\RdaConsole.exe read <gameFolder> <path>
<outFile>` — `read` because the checked-in build predates `gameindex --out=`; same `RdaFileSystemReader`) and decoded by
`tools\RDA-Reader-Tools\texconv.exe -nologo -y -ft png --permissive -o <dir> <file>` (DirectXTex). The oracle is
texconv's `reading <file> (WxH,mips FORMAT DIM)` line. A PNG write failing with `80070032` (R8G8, R16G16) is a WIC
limit on the output; the decode had succeeded. **All 19 agree.**

| our name | file | texconv | note |
|---|---|---|---|
| `DX10 BC7_UNORM` | `default_model_diffuse_0.dds` | `BC7_UNORM` 2D 4×4, 1 mip | |
| `DXT1` | `ruins_grass_mask_4.dds` | `BC1_UNORM` 16×16, 5 mips | DXT1 = BC1 |
| `BC4U` | `p_cracks_03_height_2.dds` | `BC4_UNORM` 128×128, 8 mips | |
| `DXT5` | `tree_moderate_01_4.dds` | `BC3_UNORM` 32×32, 1 mip | |
| `uncompressed R8G8B8A8_UNORM` | `damage_interior_floor_diff_4.dds` | `R8G8B8A8_UNORM` 8×8 | masks R=0xFF G=0xFF00 B=0xFF0000 A=0xFF000000 |
| `D3DFORMAT 113 … cube` | `anno_panorama_diffuse.dds` | `R16G16B16A16_FLOAT` Cube 16×16, 6 faces | cube from caps2 0x200 |
| `uncompressed L8_UNORM` | `blue_noise_32_0.dds` | `R8_UNORM` 32×32 | DDPF_LUMINANCE mask 0xFF; DirectXTex normalises to R8 |
| `D3DFORMAT 116 … cube` | `panorama_arctic_noon.dds` | `R32G32B32A32_FLOAT` Cube 256×256 | |
| `uncompressed B8G8R8A8_UNORM` | `rainsplash.dds` | `B8G8R8A8_UNORM` 64×64 | A8R8G8B8 masks |
| `DXT5 cube` | `skybox_earth2048_01.dds` | `BC3_UNORM` Cube 2048×2048, 12 mips | |
| `DX10 BC7_UNORM_SRGB` | `damage_interior_diff_1.dds` | `BC7_UNORM_SRGB` 2DArray 64×64, 2 slices, 5 mips | |
| `DX10 R8G8_UNORM` | `areas.dds` | `R8G8_UNORM` 32×128 | PNG write 80070032 |
| `uncompressed A8_UNORM` | `coast_waves.dds` | `A8_UNORM` 256×256 | DDPF_ALPHA mask 0xFF |
| `DX10 BC6H_SF16` | `waves_small_xz.dds` | `BC6H_SF16` 3D 512×512×48 | resourceDimension 4, dwDepth 48 |
| `DX10 R16G16_FLOAT` | `prefiltered_environment_brdf.dds` | `R16G16_FLOAT` 256×256, 9 mips | PNG write 80070032 |
| `DX10 R8G8B8A8_UNORM` | `damage_interior_diff_2.dds` | `R8G8B8A8_UNORM` 2DArray 32×32, 2 slices | |
| `D3DFORMAT 113` | `perlin_noise.dds` | `R16G16B16A16_FLOAT` 64×64, 7 mips | the baseline's format `q` |
| `DXT5 (3D)` | `rainsplash2_bump.dds` | `BC3_UNORM` 3D 256×256×16 | DDSD_DEPTH, dwDepth 16 |
| `uncompressed L8_UNORM (3D)` | `noise_3d.dds` | `R8_UNORM` 3D 64×64×64, 7 mips | DDSD_DEPTH, dwDepth 64 |

### 1.5 Headers behind the inferred names (summary)

Smallest file of each format named through a `D3DFORMAT` number or masks (`magic 0x20534444`, `dwSize 124`, `dwDepth 1`
for all). Full field dumps and first-128-byte hex: archived `DDS-READER.md` §9.

| format (files, bytes) | file (size) | dwFlags | W×H | pitch | mips | pf.dwFlags | fourCC | bits | masks R/G/B/A | dwCaps | dwCaps2 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| D3DFORMAT 116 cube (6, 67,109,568 B) | `sky/daytimes/panorama_arctic_noon.dds` (6,291,584 B) | 0x00081007 | 256² | 1048576 | 1 | 0x00000004 | 0x00000074 | 0 | 0 | 0x00001008 | 0x0000FE00 |
| uncompressed R8G8B8A8_UNORM (22, 23,534,064 B) | `damage/damage_interior_floor_diff_4.dds` (384 B) | 0x0002100F | 8² | 32 | 1 | 0x00000041 | 0 | 32 | 0x000000FF/0x0000FF00/0x00FF0000/0xFF000000 | 0x00001000 | 0 |
| D3DFORMAT 113 cube (10, 21,034,160 B) | `sky/anno_panorama_diffuse.dds` (12,416 B) | 0x00001007 | 16² | 0 | 1 | 0x00000004 | 0x00000071 | 0 | 0 | 0x00001008 | 0x0000FE00 |
| uncompressed L8_UNORM (6, 3,458,349 B) | `noise/blue_noise_32_0.dds` (1,152 B) | 0x0002100F | 32² | 32 | 1 | 0x00020000 | 0 | 8 | 0x000000FF/0/0/0 | 0x00001000 | 0 |
| uncompressed B8G8R8A8_UNORM (3, 1,763,028 B) | `environment/rainsplash.dds` (16,512 B) | 0x00081007 | 64² | 16384 | 1 | 0x00000041 | 0 | 32 | 0x00FF0000/0x0000FF00/0x000000FF/0xFF000000 | 0x00001000 | 0 |
| uncompressed A8_UNORM (2, 131,328 B) | `water/coast_waves.dds` (65,664 B) | 0x00081007 | 256² | 65536 | 1 | 0x00000002 | 0 | 8 | 0/0/0/0x000000FF | 0x00001000 | 0 |
| D3DFORMAT 113 (1, 43,816 B) | `noise/perlin_noise.dds` (43,816 B) | 0x00021007 | 64² | 0 | 7 | 0x00000004 | 0x00000071 | 0 | 0 | 0x00401008 | 0 |

### 1.6 Cubes, arrays, volumes (all 26) and odd fourCCs

```
cube    16x16    1 mip   D3DFORMAT 113   data/graphics/effects/sky/anno_panorama_diffuse.dds
cube    16x16    1 mip   D3DFORMAT 113   .../sky/daytimes/panorama_{arctic_noon,dawn,noon,night}_diffuse.dds
cube    256x256  9 mips  D3DFORMAT 113   data/graphics/effects/sky/anno_panorama_specular.dds
cube    256x256  9 mips  D3DFORMAT 113   .../sky/daytimes/panorama_{...}_specular.dds
cube    2048²   12 mips  DXT5           data/graphics/effects/sky/skybox_earth2048_0{1,1_night,4}.dds   (3)
cube    256²/512² 1..10  D3DFORMAT 116  sky/anno_panorama.dds, anno_panorama_large_with_sun.dds,
                                        daytimes/panorama_{arctic_noon,dawn,night,noon}.dds            (6)
array   128x128  x2  5 mips  DX10 BC7_UNORM_SRGB  data/graphics/effects/damage/damage_interior_diff_0.dds
array    64x64   x2  5 mips  DX10 BC7_UNORM_SRGB  data/graphics/effects/damage/damage_interior_diff_1.dds
array    32x32   x2  1 mip   DX10 R8G8B8A8_UNORM  data/graphics/effects/damage/damage_interior_diff_2.dds
volume  256x256  x16 1 mip   DXT5           data/graphics/effects/environment/rainsplash2_bump.dds
volume   64x64   x64 7 mips  uncompressed   data/graphics/effects/noise/noise_3d.dds
volume  512x512  x48 1 mip   DX10 BC6H_SF16 data/graphics/effects/water/waves_small_xz.dds
volume  512x512  x48 1 mip   DX10 BC6H_SF16 data/graphics/effects/water/waves_small_y.dds
```

Verified header facts (`SequenceCore --extract`, offsets 8/12/16/28/80/84/108/112):
`anno_panorama_diffuse.dds 12416 B w16 h16 mips 0(→1) caps2 0x0000FE00 pfFlags 0x4 fourCC 0x71`;
`panorama_dawn_specular.dds 4194416 B w256 h256 mips 9 caps2 0x0000FE00 pfFlags 0x4 fourCC 0x71`;
`damage_interior_diff_0.dds 43796 B w128 h128 mips 5 caps2 0 dxgi 99 dim 3 misc 0 array 2`.
All 19 cubes are **legacy** (`dwCaps2 & 0x200` plus all six face bits `0xFE00`); no shipped file is a DX10 cube. All 3
arrays are DX10 2D, `arraySize 2`. All 4 volumes carry `dwCaps2 & 0x00200000` (`VOLUME`) **and** `dwFlags & 0x00800000`
(`DDSD_DEPTH`) — e.g. `rainsplash2_bump.dds` `dwFlags 0x00801007`, `dwDepth 16`, `dwCaps2 0x00200000`;
`waves_small_xz.dds` `resourceDimension 4 (TEXTURE3D)`.

The 17 non-standard fourCC / DXGI files (`DdsAudit --odd`): `DX10 #34 (R16G16_FLOAT)`
`data/graphics/effects/brdf/prefiltered_environment_brdf.dds`; `q` = `noise/perlin_noise.dds`,
`sky/anno_panorama_diffuse.dds`, `sky/anno_panorama_specular.dds`, `sky/daytimes/panorama_*_diffuse.dds` (5),
`sky/daytimes/panorama_*_specular.dds` (5); `t` = `sky/anno_panorama.dds`, `sky/anno_panorama_large_with_sun.dds`,
`sky/daytimes/panorama_{arctic_noon,dawn,night,noon}.dds`. `q`/`t` are D3DFORMAT 113/116 (§2.3.1) — the sky panorama
pair (colour and prefiltered specular); no island material, tint page or prop `.cfg` references them (`DDS-INVENTORY`).

Uncompressed 8-bpp files (all 8): `environment/rainstreak.dds` 16x526; `noise/blue_noise_32_0.dds` 32x32 (read by
`ShippedPost`); `noise/noise_3d.dds` 64x64; `water/coast_waves.dds` 256x256; `water/noise.dds` 256x256;
`water/waves_001_0.dds` 512x512; `water/waves_002_0.dds` 1024x1024; `water/waves_003_0.dds` 1024x1024.

### 1.7 Block files whose top level is not a multiple of 4 (exactly 4)

`RawDds.cs:28` refuses these (§6.5):
`data/graphics/buildings/production/mining_05/maps/blanks_1.dds` BC7 230x600 8 mips; `…/blanks_2.dds` BC7 115x300 7 mips;
`data/graphics/ui/3d_objects/expedition_marker/expedition_marker_1.dds` BC7 830x250 8 mips; `…/expedition_marker_2.dds`
BC7 415x125 7 mips. The engine accepts them: it checks the block multiple per mip in `ValidateDesc` (§2.6) — INFERRED
from the rule, not run on these files.

### 1.8 Per-island page inventory

`%TEMP%\opencode\island-page-inventory.csv`: for all **301** island folders, shipped `tintmaps/<level>/*.dds`,
`meshes/<level>/*.tmc` and `normalmaps/<level>/*.dds` counts from the live index. No island ships zero tint pages or
zero mesh pages — "no tint page resolved" is a viewer defect, not an empty island.

## 2. Engine DDS reader `0x141db9090` and the format tables

Source projects: `ghproj_textures` (READER-DDS 2026-11-08, RD3D-TEXTURES 2026-11-03, Ghidra 12.2, `-readOnly`) and
`ghproj_fxo` (AGENT-CODEC 2026-11-07, read-only, no analysis). Engine target `rd3d::CTexture12` / `rd3d::CCommandContext12`.
Image base `0x140000000`; class names from the engine's own log tags, not RTTI. CONFIRMED unless marked.

### 2.1 Functions and tables

| address | what it is |
|---|---|
| `0x141db9090` | **DDS header parser** ("LoadFromMemory/DDS"), 2375 bytes, `CTexture12` vtable slot 14 (`+0x70`) of `0x1451fa970`; zero direct callers. Builds rd3d's descriptor (type, w/h, format, mips, depth, array, payload ptr/len); last act calls slot `+0x80` (`0x141db9af0`) and returns its result. |
| `0x141db9af0` | **`ValidateDesc`** (slot `+0x80`): rejects format 0, width/height 0, type 6, or a block format whose w/h is not a multiple of the block size; type 0..5 |
| `0x141db9cf0` | copies the descriptor into the texture object at `+0x80`/`+0xa0`, adjusts flag byte `+0xcc` (bits 2, 1) |
| `0x141db9d60` | `CTexture12::Create(desc, userData)` (slot 15, `0x78`) → `CreateResource` then `CreateViews` |
| `0x141d67d10` | **`CTexture12::CreateResource`** (slot 16, `0x80`; only ref is vtable slot `0x1451f20a8` = `0x1451f2028 + 0x80`): validates type/array, `auStackX_18[0] = (&DAT_1451f5920)[*(int *)((longlong)param_2 + 0x14)]`, calls `0x141d3f8c0` |
| `0x141d68220` | `CreateFromDesc` (slot 17, `0x88`): bind `0x141d41620`, `0x141d69640`, views `0x141d69150`; `subresourceCount = (*(ushort *)(param_1 + 0x17) & 0x3ff) * sVar4` |
| `0x141d3f8c0` | `rd3d::CCommandContext12::CreateTexture` — log `"…\DirectX12\Command\CommandContext12.cpp"` line `0xd87`; builds `D3D12_RESOURCE_DESC`, device vtable `+0xd8` |
| `0x141d69150` | `rd3d::CTexture12::CreateViews` — `"…\DirectX12\Resources\Texture12.cpp"` line `0x397` |
| `0x141dba550` | mip-chain size reducer (§2.6) |
| `0x141fa3650` | rdsdk generic picture loader, reached when the stream does not start with `'DDS '` |

| table | contents |
|---|---|
| `0x1451f5920` | engine EFormat → `DXGI_FORMAT`, `u32[45]` (0x2d dwords, ids 0..44), then three zero dwords `0x1451f59d4..0x1451f59df`; a different table starts at `0x1451f59e0` (`0x2f, 0x16`). READ xrefs `0x141d4d42d`, `0x141d4d858` (`FUN_141d4d2a0`) and `0x141d67e6a` |
| `0x145f04a70` | EFormat name table, 46 `char*` (`ptrstr 0x145f04a70 46`): `[0] "UNKNOWN"`, `[43] "BC7"` (`0x1451e9344`), `[44] "BC7_SRGB"` (`0x1451e9018`), `[45] "NULL"` sentinel |
| `0x1451ebe70` | `float[45]` EFormat → bytes per texel, used by `ComputeTotalSizeBytes` `0x141dba420`: `bytes = pixels * *(float*)(&DAT_1451ebe70 + format*4)` |
| `0x1451f4040` | texture type → `D3D12_RESOURCE_DIMENSION`, `u32[6]` `{2,2,3,3,4,3}` (§2.7) |
| `0x1451f2910` / `0x1451f2b20` | per-DXGI block dim (1 or 4) / bits per texel; only refs `0x141d3fc86`, `0x141d3fc8f` (`FUN_141d3fbf0`) and `0x141dba5aa`, `0x141dba5b3` (`FUN_141dba550`). `[98] = 4` / `[98] = 8` → BC7 4x4, 16 B/block |
| `0x1451ec120` | dimension code → descriptor first dword: identity `0..6 → 0..6` (index 7 unrelated). Decodes nothing. |

### 2.2 What the parser reads out of a DDS header

Requires `'DDS '` (`CMP dword ptr [RCX],0x20534444` at `0x141db90f7`, `JNZ 0x141db96ad` at `0x141db90fd`) and length ≥
0x80 (`CMP R9D,0x80` / `JC` at `0x141db9179`). Eight header fields:

| offset | field | proof |
|---|---|---|
| `0x0C` | `dwHeight` | `MOV RCX,[RBP + -0x40]` / `SHR RCX,0x20` at `0x141db92c9` (only the high dword of the qword at `0x08`) |
| `0x10` | `dwWidth` | `MOVZX EAX,word ptr [RBP + -0x38]` at `0x141db92d1` |
| `0x18` | `dwDepth` | `CMP dword ptr [RBP + -0x30],ECX` / `CMOVG` at `0x141db92e3` |
| `0x1C` | `dwMipMapCount` | `MOV RAX,[RBP + -0x30]` / `SHR RAX,0x20` / `CMOVG` at `0x141db92f7..0x141db9306` |
| `0x50` | `ddspf.dwFlags` | `MOV ECX,dword ptr [RBP + 0x8]` / `TEST CL,0x4` at `0x141db9365` |
| `0x54` | `ddspf.dwFourCC` | `CMP R8D,0x30315844` at `0x141db9398`; `0x141db9371/0x141db9384/0x141db938e/0x141db93a1/0x141db93ae/0x141db95d8/0x141db95e1` |
| `0x58` | `ddspf.dwRGBBitCount` | `MOV EAX,dword ptr [RBP + 0x10]` / `CMP EAX,0x20` at `0x141db95fe` |
| `0x70` | `dwCaps2` | `TEST dword ptr [RBP + 0x28],0x200000` and `,0x200` at `0x141db927c` / `0x141db928a` |

When DX10 (`CMP R8D,0x30315844` / `JNZ` at `0x141db91f6`): `0x80` `dxgiFormat` (`MOV EAX,dword ptr [RBP + 0x38]` at
`0x141db93c8`); `0x84` `resourceDimension` (`MOVQ RAX,XMM0` / `SHR RAX,0x20` / `SUB EAX,EDX` at
`0x141db9221..0x141db923e`); `0x88` `miscFlag` (`TEST byte ptr [RBP + 0x40],R10B`, `R10D = 4`, at `0x141db926b`); `0x8C`
`arraySize` (`MOV R9,qword ptr [RBP + 0x40]` / `SHR R9,0x20` at `0x141db922e`).

**Never read:** `dwSize` (`0x04`, no read of `[RBP + -0x44]`); `dwFlags` (`0x08`, so no `DDSD_DEPTH` / `DDSD_MIPMAPCOUNT`
test); `dwPitchOrLinearSize` (`0x14`, `[RBP + -0x34]`; sizes come from the format); `ddspf.dwSize` (`0x4C`, `[RBP +
0x4]`); the four masks (`0x5C..0x68`); `dwCaps` (`0x6C`), `dwCaps3`, `dwCaps4`; `DDS_HEADER_DXT10.miscFlags2` (`0x90`,
stored at `[RBP + 0x48]` by `0x141db920b`, read by nothing — no alpha-mode / premultiply handling).

A stream without `'DDS '` is not rejected: `0x141db90fd` → `0x141db96ad` calls `0x141fa3650` and returns its verdict — a
picture loader that special-cases DDS. Descriptor written back at `0x141db9646..0x141db965b`: payload pointer, payload
length, w/h, type, format, mip/depth/array, flags — no swizzle field. Out `+0x18` = `(ushort)dwWidth | dwHeight<<16`;
kind index `uStack_3c` into `0x1451ec120`.

### 2.3 Format decision

Branches on `DDPF_FOURCC` first (`TEST CL,0x4` / `JZ 0x141db95fe` at `0x141db9368`). Both branches are reproduced by
`DdsHeader.EngineFormatOf` (`src\IslandEditor.Dds\DdsHeader.cs`).

#### 2.3.1 `DDPF_FOURCC` set — `dwFourCC` decides

| `dwFourCC` | engine fmt | DXGI created | case |
|---|---|---|---|
| `'DXT1'` `0x31545844` | `0x21` | 71 `BC1_UNORM` | `0x141db953e` |
| `'DXT3'` `0x33545844` | `0x23` | 74 `BC2_UNORM` | `0x141db93bb` |
| `'DXT5'` `0x35545844` | `0x25` | 77 `BC3_UNORM` | `0x141db95c0` |
| `'BC4U'` `0x55344342` | `0x27` | 80 `BC4_UNORM` | `0x141db95f4` |
| `'BC5U'` `0x55354342` | `0x28` | 83 `BC5_UNORM` | `0x141db95ea` |
| `0x00000071` (number 113 `D3DFMT_A16B16G16R16F`) | `0x1b` | 10 `R16G16B16A16_FLOAT` | `0x141db95b3` |
| `0x00000074` (number 116 `D3DFMT_A32B32G32R32F`) | `0x1d` | 2 `R32G32B32A32_FLOAT` | `0x141db95a6` |
| `'DX10'` | switch §2.3.3 | | `0x141db9398` |
| anything else (incl. `'DXT2'`, `'DXT4'`) | `0` — refused | | `0x141db9642` |

`0x71` as ASCII is `"q\0\0\0"` — why a fourCC-only reader prints the 17 files as `q`/`t`. The engine treats the field
as a number, so `DdsFormatFamily.D3dFormatNumber` is the exe's behaviour, not a guess.

#### 2.3.2 `DDPF_FOURCC` clear — `ddspf.dwFlags` compared for equality, plus `dwRGBBitCount`

| `ddspf.dwFlags` | bits | engine fmt | DXGI | proof |
|---|---|---|---|---|
| `0x41` (`RGB\|ALPHAPIXELS`) | 32 | `0x06` | 28 `R8G8B8A8_UNORM` | `CMP ECX,0x41` / `CMP EAX,0x20` at `0x141db9601..0x141db960b` |
| `0x40` (`RGB`) | 32 | `0x05` | 88 `B8G8R8X8_UNORM` | `CMP ECX,0x40` / `CMP EAX,0x20` at `0x141db9612..0x141db961c` |
| `0x40` | 24 | `0x0d` | 88 `B8G8R8X8_UNORM` | `CMP EAX,0x18` at `0x141db9623..0x141db9628` |
| any | 8 | `0x0b` | 61 `R8_UNORM` | `CMP EAX,0x8` at `0x141db9633..0x141db9638` |
| other | any | `0` — refused | | `0x141db9642` |

The masks are not consulted: a legacy 32-bpp file is `R8G8B8A8_UNORM` whatever `dwRBitMask` says; 8 bpp is always
`R8_UNORM`.

#### 2.3.3 `'DX10'` — the `dxgiFormat` switch

Two-level jump table: `0x141db93c8` loads `dxgiFormat`, `ADD EAX,-0x2` / `CMP EAX,0x61` / `JA` bounds it to `2..99`,
`0x141db93de` indexes the byte table `0x141db9a80`, `0x141db93e6` loads a dword offset from `0x141db99d8`, `0x141db93f0`
jumps. No case → `0x141db9642` stores 0 ("no format"), texture dropped. **41 accepted values** — in the table of §2.4
(column "DX10 case"). Short form (RD3D §4.2): `2→0x1d, 3→0x1e, 6→0x19, 7→0x1a, 10→0x1b, 0xc→0x1c, 0x10→0x17, 0x11→0x18,
0x14→3, 0x18→0x1f, 0x1a→0x20, 0x1c→6, 0x1d→8, 0x22→0x16, 0x28→4, 0x29→0x14, 0x2a→0x15, 0x2d→2, 0x2e→0xf, 0x31→0xc,
0x36→0x12, 0x37→1, 0x38→0x11, 0x39→0x13, 0x3d→0xb, 0x41→0xa, 0x47→0x21, 0x48→0x22, 0x4a→0x23, 0x4b→0x24, 0x4d→0x25,
0x4e→0x26, 0x50→0x27, 0x53→0x28, 0x55→0xe, 0x57→9, 0x58→0x0d (0x05 if the bit-count is 0x20), 0x5f→0x29, 0x60→0x2a,
0x62→0x2b, 99→0x2c`. Decompiled: `case 0x62: uStack_150 = 0x2b;` / `case 99: uStack_150 = 0x2c;`.

Refused: every `*_TYPELESS`, `*_SINT`, `*_SNORM`, `BC4_SNORM`, `BC5_SNORM`, `R1_UNORM`, `R9G9B9E5_SHAREDEXP`,
`B8G8R8A8_UNORM_SRGB` (91), `B8G8R8X8_UNORM_SRGB` (93), everything ≥ 100. `62 R8_UINT` (EFormat `0x10`) has a table entry
but no DX10 case.

### 2.4 The EFormat table (one table, three independent sources)

The enum is built at runtime from `RF_*` names by the one-time registrar `FUN_141eeb3a0` (body
`0x141eeb3a0..0x141eebc0f`): per format `FUN_14004f950(auStack_28, "RF_BC7")` (make string), `puVar6 = FUN_141f09c00()`
(name → slot), `*puVar6 = 0x2b`, `FUN_14004f180(auStack_28)`. Lookup failure returns `0x2d` (`LAB_141eebb8a`, `uVar5 =
0x2d`) — 45 is the "invalid" sentinel. Name table `0x145f04a70` and numeric table `0x1451f5920` share one index:
`FUN_141d4d2a0` (validates the device's format support list) uses the same `iVar6` for
`((&DAT_1451f5920)[iVar6] == aiStack_94[uVar12]) || (DAT_1462bc1a8 == 0)` and `puStack_368 =
(&PTR_s_UNKNOWN_145f04a70)[iVar6]`. The DX10 switch is the exact inverse of `0x1451f5920` (closure check below).

DXGI names are from `dxgiformat.h` (the exe proves the number and position, not the name). B/texel from `0x1451ebe70`.

| id | `RF_*` | DXGI | DXGI name | B/texel | DX10 case in `0x141db9090` | observed at a creation site |
|---|---|---:|---|---|---|---|
| `0x00` | (UNKNOWN) | 0 | UNKNOWN | 0.0 | — | invalid; `ValidateDesc` rejects |
| `0x01` | RF_D16 | 55 | D16_UNORM | 2.0 | `0x141db93f2` | |
| `0x02` | RF_D24S8 | 45 | D24_UNORM_S8_UINT | 4.0 | `0x141db93ff` | |
| `0x03` | RF_D32FS8 | 20 | D32_FLOAT_S8X24_UINT | 8.0 | `0x141db940c` | |
| `0x04` | RF_D32F | 40 | D32_FLOAT | 4.0 | `0x141db941a` | |
| `0x05` | RF_R8G8B8X8 | 88 | B8G8R8X8_UNORM | 4.0 | `0x141db9424` (88, 32 bpp) | |
| `0x06` | RF_R8G8B8A8 | 28 | R8G8B8A8_UNORM | 4.0 | `0x141db960b` | DDS 32-bpp RGBA |
| `0x07` | RF_R8G8B8A8_SNORM | 31 | R8G8B8A8_SNORM | 4.0 | — | |
| `0x08` | RF_R8G8B8A8_SRGB | 29 | R8G8B8A8_UNORM_SRGB | 4.0 | `0x141db943a` | |
| `0x09` | RF_B8G8R8A8 | 87 | B8G8R8A8_UNORM | 4.0 | `0x141db9447` | |
| `0x0a` | RF_A8 | 65 | A8_UNORM | 1.0 | `0x141db9454` | |
| `0x0b` | RF_R8 | 61 | R8_UNORM | 1.0 | `0x141db9638` | DDS 8-bpp |
| `0x0c` | RF_R8G8 | 49 | R8G8_UNORM | 2.0 | `0x141db9461` | |
| `0x0d` | RF_R8G8B8 | 88 | B8G8R8X8_UNORM | 3.0 | (24 bpp legacy) | |
| `0x0e` | RF_R5G6B5 | 85 | B5G6R5_UNORM | 2.0 | `0x141db946e` | |
| `0x0f` | RF_R24X8 | 46 | R24_UNORM_X8_TYPELESS | 4.0 | `0x141db947b` | |
| `0x10` | RF_R8_UINT | 62 | R8_UINT | 1.0 | — | |
| `0x11` | RF_R16 | 56 | R16_UNORM | 2.0 | `0x141db9488` | **terrain height map** (`0x141dce140`) |
| `0x12` | RF_R16F | 54 | R16_FLOAT | 2.0 | `0x141db9495` | |
| `0x13` | RF_R16_UINT | 57 | R16_UINT | 2.0 | `0x141db94a2` | |
| `0x14` | RF_R32F | 41 | R32_FLOAT | 4.0 | `0x141db94af` | |
| `0x15` | RF_R32_UINT | 42 | R32_UINT | 4.0 | `0x141db94bc` | |
| `0x16` | RF_R16G16F | 34 | R16G16_FLOAT | 4.0 | `0x141db94c9` | |
| `0x17` | RF_R32G32F | 16 | R32G32_FLOAT | 8.0 | `0x141db94d6` | |
| `0x18` | RF_R32G32_UINT | 17 | R32G32_UINT | 8.0 | `0x141db94e3` | |
| `0x19` | RF_R32G32B32F | 6 | R32G32B32_FLOAT | 12.0 | `0x141db94f0` | |
| `0x1a` | RF_R32G32B32_UINT | 7 | R32G32B32_UINT | 12.0 | `0x141db94fd` | |
| `0x1b` | RF_R16G16B16A16F | 10 | R16G16B16A16_FLOAT | 8.0 | `0x141db95b3` | |
| `0x1c` | RF_R16G16B16A16_UINT | 12 | R16G16B16A16_UINT | 8.0 | `0x141db950a` | |
| `0x1d` | RF_R32G32B32A32F | 2 | R32G32B32A32_FLOAT | 16.0 | `0x141db95a6` | |
| `0x1e` | RF_R32G32B32A32_UINT | 3 | R32G32B32A32_UINT | 16.0 | `0x141db9517` | |
| `0x1f` | RF_R10G10B10A2 | 24 | R10G10B10A2_UNORM | 4.0 | `0x141db9524` | |
| `0x20` | RF_R11G11B10F | 26 | R11G11B10_FLOAT | 4.0 | `0x141db9531` | |
| `0x21` | RF_BC1 | 71 | BC1_UNORM | 0.5 | `0x141db953e` | **island base texture**, **tint map** |
| `0x22` | RF_BC1_SRGB | 72 | BC1_UNORM_SRGB | 0.5 | `0x141db954b` | |
| `0x23` | RF_BC2 | 74 | BC2_UNORM | 1.0 | `0x141db93bb` | DDS `"DXT3"` |
| `0x24` | RF_BC2_SRGB | 75 | BC2_UNORM_SRGB | 1.0 | `0x141db9558` | |
| `0x25` | RF_BC3 | 77 | BC3_UNORM | 1.0 | `0x141db95c0` | DDS `"DXT5"` |
| `0x26` | RF_BC3_SRGB | 78 | BC3_UNORM_SRGB | 1.0 | `0x141db9565` | |
| `0x27` | RF_BC4 | 80 | BC4_UNORM | 0.5 | `0x141db95f4` | **slush map** (`0x141dce6b0`) |
| `0x28` | RF_BC5 | 83 | BC5_UNORM | 1.0 | `0x141db95ea` | **grit map** (`0x141dce6b0`) |
| `0x29` | RF_BC6H_UNSIGNED | 95 | BC6H_UF16 | 1.0 | `0x141db9572` | |
| `0x2a` | RF_BC6H_SIGNED | 96 | BC6H_SF16 | 1.0 | `0x141db957f` | |
| `0x2b` | RF_BC7 | 98 | BC7_UNORM | 1.0 | `0x141db958c` | **terrain material diffuse** (`m_*_diff_0.dds`, every mip) |
| `0x2c` | RF_BC7_SRGB | 99 | BC7_UNORM_SRGB | 1.0 | `0x141db9599` | |
| `0x2d` | invalid / "not found" | — | — | — | — | registrar return on failure |

Verbatim oddities: `0x05` and `0x0d` both map to DXGI 88 (the only many-to-one entry); `0x0d` reports 3 B/texel. (The
source's third oddity, "`0x22` BC2_TYPELESS at 0.5", disappears under the corrected names: `0x22` is BC1_SRGB.) The BC block is exactly `0x21..0x2c` — `ValidateDesc` tests `format - 0x21 < 0xc` for the
block path (block size `0x20` halved per compressed mip, 4x4 alignment). **BC7 = 43 (0x2b) → 98, BC7_SRGB = 44 (0x2c) →
99.** (The RD3D-TEXTURES source printed different DXGI *names* for the same numbers — §C.)

#### 2.4.1 Closure check — the numbering is the engine's

`0x1451f5920` is the inverse of the switch for all 41 accepted values: `2→0x1d→2`, `28→0x06→28`, `29→0x08→29`,
`71→0x21→71`, `72→0x22→72`, `98→0x2b→98`, `99→0x2c→99`, … That closure makes the reader's DXGI numbering checkable.

#### 2.4.2 The "DXGI 16/65" correction

`DdsFormatTables.Dxgi` `[16] = R32G32_FLOAT`, `[65] = A8_UNORM`; both reachable: **16** → `0x141db94d6` (`MOV dword ptr
[RSP + 0x48],0x17`), engine `0x17`, `0x1451f5920[0x17] = 16` (entry 23); **65** → `0x141db9454` (`MOV dword ptr [RSP +
0x48],0xa`), engine `0x0a`, `0x1451f5920[0x0a] = 65` (entry 10). Structural corroboration: the engine accepts exactly
the `FLOAT`/`UINT` pair of each float family (`2/3`, `6/7`, `10/12`, `16/17`), never `TYPELESS`/`UNORM`/`SINT`; and `61
R8_UNORM` at `0x0b`, `65` at `0x0a`, `62 R8_UINT` at `0x10` only fit the published enum if 65 is the alpha-only member
after `64 R8_SINT`. Neither value is shipped; the correction only stops a wrong name being printed.

#### 2.4.3 Every shipped variant is accepted

`DdsReader --dump` on the smallest file of each of the 17 variants:

```
DX10 BC7_UNORM                             format 0x2B -> DXGI 98 BC7_UNORM   (accepted)  (0x141db9090 case 0x141db958c)
DXT1                                       format 0x21 -> DXGI 71 BC1_UNORM   (accepted)
BC4U                                       format 0x27 -> DXGI 80 BC4_UNORM   (accepted)
DXT5 / DXT5 cube                           format 0x25 -> DXGI 77 BC3_UNORM   (accepted)
uncompressed R8G8B8A8_UNORM / B8G8R8A8_UNORM / DX10 R8G8B8A8_UNORM
                                           format 0x06 -> DXGI 28 R8G8B8A8_UNORM   (accepted)  (DX10: case 0x141db960b)
D3DFORMAT 113 (cube and 2D)                format 0x1B -> DXGI 10 R16G16B16A16_FLOAT   (accepted)
uncompressed L8_UNORM / A8_UNORM           format 0x0B -> DXGI 61 R8_UNORM   (accepted)
D3DFORMAT 116 cube                         format 0x1D -> DXGI 2 R32G32B32A32_FLOAT   (accepted)
DX10 BC7_UNORM_SRGB                        format 0x2C -> DXGI 99 BC7_UNORM_SRGB   (accepted)  (case 0x141db9599)
DX10 R8G8_UNORM                            format 0x0C -> DXGI 49 R8G8_UNORM   (accepted)  (case 0x141db9461)
DX10 BC6H_SF16                             format 0x2A -> DXGI 96 BC6H_SF16   (accepted)  (case 0x141db957f)
DX10 R16G16_FLOAT                          format 0x16 -> DXGI 34 R16G16_FLOAT   (accepted)  (case 0x141db94c9)
```

The `case` suffix appears only for a DX10 header; the legacy branches have the fixed addresses of §2.3.1–§2.3.2.

#### 2.4.4 Same parser read from the tint side (`readers/READER-CONTAINER-AND-TINT.md` §7.4)

The tint-page note re-reads `0x141db9090` and agrees with §2.3 value for value (fourCC switch on header bytes
`0x54..0x57`; `DDPF_RGB` / `DDPF_ALPHAPIXELS` legacy rows; the `DDS_HEADER_DXT10.dxgiFormat` sub-switch, numeric values
PROVEN, names INFERRED from public `d3d12.h` except the fourCC-anchored BC1/BC2/BC3/BC4/BC5 rows). Additions: zero direct
callers; vtable `0x1451fa970` slot `+0x70` (`0x1451fa9e0 -> 0x141db9090`, `ptrstr` dump); tail call slot `+0x80`
(`0x1451fa9f0 -> 0x141db9af0`, `ValidateDesc`); kind index `uStack_3c` into `0x1451ec120` (identity); out `+0x18` =
`(ushort)dwWidth | dwHeight<<16`. The chain from the tint page loader to this vtable is **not** established (INFERRED in
the source).

### 2.5 sRGB — a property of the format, decided by the file

The DXGI value in the header decides, and survives into `D3D12_RESOURCE_DESC` unchanged (`0x1451f5920` is a pure relabel,
`0x06`→28 and `0x08`→29 kept apart). sRGB formats accepted: `29` → `0x08`, `72` → `0x22`, `75` → `0x24`, `78` → `0x26`,
`99` → `0x2c`; their linear twins are different engine formats (`28`→`0x06`, `71`→`0x21`, `74`→`0x23`, `77`→`0x25`,
`98`→`0x2b`). **Every legacy fourCC DDS is linear** (`'DXT1'`/`'DXT3'`/`'DXT5'` → `_UNORM`); the only route to sRGB is a
DX10 header naming one of the five. No `miscFlags2` read, no twin conversion anywhere in the loader.

Corpus: **87,594 of the 87,596 `BC7` files are `BC7_UNORM` (98, linear); 2 are `BC7_UNORM_SRGB`**. The viewer's terrain
shader converts to linear itself (`Dx12Viewer.cs:173` `float3 albedo = pow(max(albedoSrgb, 0.0f), 2.2f);`, citing
`functions.fxh` `GammaToLinear`; `Dx12Viewer.cs:171-173`) — matching the engine for the linear files; for the 2 sRGB files
hardware and shader would both convert (§O).

### 2.6 Mip chain, array, depth, cube

| what | engine rule | proof |
|---|---|---|
| mip count | `max(1, dwMipMapCount)`, no flag test; bits 0..9 of the descriptor | `MOV ECX,0x1` / `CMP EAX,ECX` / `CMOVG ECX,EAX` at `0x141db92ff..0x141db9306`, `AND ECX,0x3ff` at `0x141db9314` |
| depth | `max(1, dwDepth)`, no flag test | `CMP [RBP + -0x30],ECX` / `CMOVG` at `0x141db92e3` |
| array size | `arraySize`; `0` → `1`, cube `0` → `6` | `MOV R11D,0x6` / `CMP EDX,R13D` (`R13D` = 5) / `CMOVZ R9D,R11D` at `0x141db9324..0x141db9338` |
| type, DX10 | dim 2 → 1D (`arraySize>1` 1D array), 3 → 2D (array), 4 → 3D; `miscFlag & 4` → cube | `0x141db9221..0x141db9268`, `0x141db926b` |
| type, legacy | 2D unless `dwCaps2 & 0x200000` → 3D or `& 0x200` → cube; no arrays | `0x141db9279..0x141db9295` |
| cube | `type==5` needs `arraySize==6` and `width==height` | `case 5:` in `0x141d67d10`: `if (*(short *)((longlong)param_2 + 0x1e) != 6) return 0;` / `if (*(uint *)(param_2 + 3) >> 0x10 != (*(uint *)(param_2 + 3) & 0xffff)) return 0;` |
| array types | type 1/3 need ≥ 2 slices, 0/2/4 exactly 1 | `case 1: case 3: if (*(ushort *)((longlong)param_2 + 0x1e) < 2) return 0;` |
| payload | `header + 0x80` (+ `0x14` for DX10); length `- 0x80` / `- 0x94`; no per-mip offset table | `LEA R14,[RCX + 0x80]` at `0x141db91d7`, `LEA R15D,[R9 + -0x80]` at `0x141db91e2`, `ADD R14,0x14` at `0x141db920e`, `LEA R15D,[R9 + -0x94]` at `0x141db9216` |
| subresources | `mipCount × (arraySize or depth)`, mip 0 first, each slice contiguous | `0x141d68220` |
| block size | block format refused unless w/h divide by the block size | `if (((int)((ulonglong)uVar8 % uVar6) != 0) \|\| (uVar4 % uVar6 != 0)) { log; return 0; }` in `0x141db9af0` |
| `dwPitchOrLinearSize` | never read | §2.2 |

**The engine computes the chain in `0x141dba550`** (called from `0x141db9090` at `0x141db967d`, guarded by
`if ((var_148_1 >> 96) & 1 && (*(uint8_t*)(arg1 + 0xcc) & 5) == 1) sub_141dba550(engineFormat, rdi);`):
`mips = *(uint32_t*)(out + 0x24) & 0x3ff; if (mips < 2) return; dxgi = UNK_1451f5920[engineFormat]; bpp =
UNK_1451f2910[dxgi]; blk = UNK_1451f2b20[dxgi];` — the per-DXGI tables are the engine's block/texel terms. A validating
reader should follow the same route rather than trust `dwPitchOrLinearSize`.

### 2.7 Resource type and descriptor layout

`0x1451f4040` `u32[6]` indexed by type (`desc+0x0c`): `{TEXTURE1D, TEXTURE1D, TEXTURE2D, TEXTURE2D, TEXTURE3D, TEXTURE2D}`
(a cube is a 2D array of 6). Types: 0/2/4 = 1D/2D/3D (array 1); 1/3 = 1DArray/2DArray (≥ 2); 5 = Cube (array 6,
square); 6 invalid.

Public desc (0x20 bytes, as built by callers): `+0x00` type · `+0x04` usage · `+0x08` format · `+0x0c` extent =
`pixelWidth | (pixelHeight << 16)` · `+0x10` `mipLevels | (arraySize << 16)` · `+0x14` flags · `+0x18` flags2 (bit0
valid, bit1 sRGB-ish). `CTexture12::Create` `0x141db9d60` converts to the internal desc: `+0x0c` type · `+0x10` usage ·
`+0x14` format · `+0x18`/`+0x1a`/`+0x1c`/`+0x1e` `u16` width/height/depth/arraySize · `+0x20` flags (`&0xffff00`,
`0xcfff00` = "no mip chain") · `+0x24` mips (`&0x3ff`) · `+0x28` flags2 · `+0x30` out resource · `+0x88` flag · `+0x8c`
out creation flags. Extent is always **pixels**; BC CPU data is in 4x4 blocks, hence callers pass `blocksW*4` (base/tint)
and `cells*2` (height). The exact copy sequence in `0x141db9d60` was not re-derived (§O).

### 2.8 Channel swizzle and premultiply — none

`0x1451f5920` is a pure relabel (`0x21`→71, `0x22`→72, …); `miscFlags2` written and never read (`0x141db920b`) so
`DDS_ALPHA_MODE_PREMULTIPLIED` is ignored; the descriptor has no swizzle field. Visible consequence: the 3 shipped files
whose masks say `B8G8R8A8` are created as `R8G8B8A8_UNORM`, so the engine samples red/blue exchanged relative to the
masks (§6.3).

## 3. Runtime texture classes and streaming (RD3D-TEXTURES, 2026-11-03)

Renderer namespace `rd3d`, engine `AnnoEngine`, game project `Anno7`. CONFIRMED from ctors / vtable stores unless marked.

### 3.1 Class map

| object | ctor | vtable(s) | size | evidence |
|---|---|---|---|---|
| `rd3d::CStreamedTexture` | `0x141dcecf0` | `0x1451fa388` (15 slots); base `0x1452a4d98` overwritten | `0xe0` | dtor `thunk_FUN_1443e9800(param_1,0xe0)` at `0x141dcee20` |
| `rd3d::CTextureManager` (base) | `0x141ebaf30` | `0x1452068e0` (27 slots) + `0x145206860` (interface, 16) | `0x498` | logs `"CTextureManager"`, sets `DAT_1462bc750 = this` |
| `rd3d::CTextureManager12` | `0x141d378e0` case 3 | `0x1451f3300` (28) + `0x1451f33e0` (`ITextureManager`) + `0x1451f3460` (sub-object `+0x498`) | `0x540` | `FUN_1443d5968(0x540)` → base ctor → vtable overwrite |
| `rd3d::CTexture12` | `0x141d5afa0` (manager slot 20) → `0x141db8ea0` | `0x1451f2028` (26) + `0x1451f2100` (`+0x30`) + `0x1451f2130` (`+0xd8`) | `0x198` | `FUN_1443d5968(0x198)` |
| `rd3d::CStagingTexturePool` | `0x141d378e0` case 0 | `0x1451f34e0` | `0x5e0` | `DAT_1462bc608`; dtor `0x141d55930` |

Singletons: `DAT_1462bc750` `CTextureManager*`; `DAT_1462bc608` `CStagingTexturePool*` (mirrored in `DAT_1462bc820`,
command-context owner); `DAT_1462d7748` `CRenderEngine*` (frame counter `+0x3e8`, device `+0x330`); `DAT_1462bc758`
render-interface/thread object (`+0xd8` upload thread). DX11 variant: same factory, `0x141d1d0b0` (`CTextureManager11`,
base ctor called from `0x141d1d14c`). The shipped install creates DX12 (`D3D12CreateDevice(adapter,0xC000,…)`).

`CStreamedTexture` fields: `+0x00` vtable · `+0x08` `std::string` name (SSO, capacity `+0x20`, e.g.
`"IslandBaseTexture"`) · `+0x28` list head (0x48-byte sentinel) · `+0x58` float LOD scale (ctor `0x3f800000`) · `+0x5c`
int LOD shift (0) · `+0x64` u16 1 · `+0x6c` u8 async streaming enable · `+0x88` int 7 (array default) · `+0x90`/`+0x94`
width/height (blocks for BC) · `+0xa0` CPU base data, 8 B/block · `+0xb8`/`+0xc0` page-table vector (0x50-byte entries)
· `+0xd0` `CTexture12*` · `+0xd8` u32 earliest frame for a new tile request (throttle).

### 3.2 Method tables

`CStreamedTexture` (`StreamedTexture.cpp`):

| address | method | notes |
|---|---|---|
| `0x141dcecf0` / `0x141dcee20` / `0x141dcee60` | ctor / dtor vtable[0] / dtor body | size `0xe0`; body releases page vector `+0x17*8`, base data `+0x14*8`, name |
| `0x141dce140` | `SessionTerrain::UpdateHeightTexture` | `"SessionTerrain m_pHeightTexture"`, format `0x11` |
| `0x141dce6b0` | `SessionTerrain::CreateGroundTextures` | `m_pTintTexture` (`+0x88`), `m_pGritMapTexture` (`+0x90`), `m_pSlushMapTexture` (`+0x98`) |
| `0x141dceec0` | `RebuildPages` (name INFERRED, no tag) | 0x90-byte page structs; old textures → `CTextureManager+0x480` |
| `0x141dcf6f0` | `ReleaseAll` | pages + `+0xd0` → `+0x480` |
| `0x141dcf890` | `GetBaseLevel` | `+0xd0`, else level-0 page's 4 qwords |
| `0x141dcf910` | `OnStreamedData` (vtable[5]) | magic `0x5454435f` (`"_CTT"`), calls `0x141dd11e0` |
| `0x141dcfa00` | `OnPageReady` (vtable[6]) | `0x141dd1b30`, clears page flag, notifies device |
| `0x141dcfa70` | `FindPage(x,y,level)` | `(level*0x50 + 0xb8)`; `(w*y + x)*0x90 + base` |
| `0x141dcfae0` | `GetPageFlags` | 1 byte/page; bit0 "data present" |
| `0x141dcfb40` | `RequestPage` | builds name, `CTextureManager::LoadTexture` `0x141ebca50` |
| `0x141dcfe00` | `SelectLevel` | mip selection |
| `0x141dd00d0` | `BakeLevels` (name unresolved) | `0x141dd1de0` + `rdsdk::WriteBC1ImageToDDS` `0x141fccaf0` — a writer (§5) |
| `0x141dd06d0` | page-struct destructor | frees `+0x28`, `+0x10` |
| `0x141dd0700` | `LoadFromFileDB` | FileDB key `"Levels"` (6-byte FNV-1a hash) |
| `0x141dd0dc0` | `UpdateBaseTextureData` | `StreamedTexture.cpp:0x310`; `"IslandBaseTexture"` |
| `0x141dd11e0` | `ParseStream` | FileDB section parse, FNV-1a (`0xcbf29ce484222325`, `0x100000001b3`), 9-byte key |
| `0x141dd1b30` | `UploadMipLevels` | sync `0x141dd4a00` / async `0x141dd5580` (priority `0x11`) |
| `0x141dd1d50` | `BuildFileName` | `L"%ls%d/%d%s%d%s"`, `L".dds"` or `L".ctt"` |
| `0x141dd1de0` | `BuildMipChain` | block dims `w>>2`, `h>>18` of `+0xac` |

`CTextureManager12` vtable `0x1451f3300`: 0 `0x141d5a8a0` dtor; 9 `0x141d5ab00` `PerFrameUpdate` (purge slot 24 → flush
release queues → poll async); 10 `0x141d5ab60` `RetireUploads` (ring `+0x520..+0x538`, release at `frame >= submitFrame +
2`); 18 `0x141d5ac20` alloc 0x50; 19 `0x141d5ac70` `DeleteResource` (`(*(*p+0x20))(p,1)`); 20 `0x141d5afa0`
**`CreateTextureObject`** (`CTexture12` 0x198); 21 `0x141d5b0a0` alloc 0x178; 22 `0x141d5b0d0` alloc 0x58; 24
`0x141d5b120` **`PurgeUnused`** (drains `+0x480`, `0x141ec12c0` per texture, clears `+0x4b8/+0x4d0/+0x4e8/+0x500`); 26
`0x141d5b2d0` **`ReleaseTexture`** (deferred free of `tex+0x30` into `+0x518`, then `0x141ec1670`). Interface
`0x1451f33e0` (object `+0x8`): `[5] = 0x141d5acf0` readback copy (guard `iVar1-1 < 0x12c00000` = 300 MiB), `[6] =
0x141d5ad50`, `[3] = 0x141d5ac90`. Base vtable `0x1452068e0` slot 20 is `_purecall`-equivalent (`0x1443d7da0`) — resolve
`CreateTexture` through the derived `0x1451f3300`.

`CTexture12` vtable `0x1451f2028`: 0 `0x141d67c60` dtor; 3 `0x141dba730` SetDesc/GetName helper; 5 (`0x28`) `0x141d68870`
`GetRTV` (`+0x148`, 8 B/slot); 6 (`0x30`) `0x141d688a0` `GetSRV` (`+0x160`); 14 (`0x70`) `0x141db9090`; 15 (`0x78`)
`0x141db9d60` `Create`; 16 (`0x80`) `0x141d67d10` `CreateResource`; 17 (`0x88`) `0x141d68220` `CreateFromDesc`; 18
(`0x90`) `0x141d683b0` `ReleaseStaging` (`+0xd8` vtable+0x58); 22 (`0xb0`) `0x141d68450` `Lock/Map`; 23 (`0xb8`)
`0x141d686e0` `Unlock/Unmap`; 25 (`0xc8`) `0x141d68be0` `FillStreamedDesc` (`3 - CTextureManager+0x48` mip delta).

Creation / upload entry points: `0x141ebaf30` `CTextureManager` ctor (from `0x141d378e0` case 3, `0x141d1d0b0`);
**`0x141ebdc40` `CTextureManager::CreateTexture`** (pool alloc → name → `tex->Create(desc)` → refcount++ → register);
**`0x141ebca50` `LoadTexture`** (streamed `.ctt`/`.dds`, 2943 bytes); **`0x141ec12c0` `DestroyTexture`** (unlink from 3
LRU lists + name map, dtor); `0x141ec1670` `ReturnToPool` (free list `+0x400/+0x408`, index `tex+0x90`); `0x141d3f8c0`
`CCommandContext12::CreateTexture`; `0x141d5ce10` `CTransientGPUDescriptorPool12::AllocateGPUDescriptors` (log
`TransientGPUDescriptorPool12.inl`, from `0x141d5ae30`); `0x141d5ae30` descriptor-heap commit (manager `+0x498`
sub-object, writes through `ctx+0x28`).

`0x141ebdc40` call sites (~60): `0x141dce140`, `0x141dce6b0` (×3), `0x141dd0dc0`, `0x141dda9d0`, `0x141ddab00`,
`0x141ee47e0`, `0x141ebf8c0` (×2), `0x141d193b0`, `0x141d19620`, `0x141e36930`, `0x141d0b970`, `0x141ece1b0`,
`0x141df0480` (×2), `0x141dafaf0` (×2), `0x141db88d0`, `0x141c5cff0`, `0x141c744d0` (×2), `0x141c612b0` (×2),
`0x141dd5f60` (×3), `0x141eba9f0`, `0x141dd5580`, `0x141eba1f0`, `0x141eba390`, `0x141eba530`, `0x141dda5b0`,
`0x141e41340` (×2), `0x141cb1dd0`, `0x141d157b0` (×3), `0x141d16800`, `0x141d18780`, `0x141d2f460`, `0x141ebb6b0`,
`0x141d6c000` (×2), `0x141d90840`, `0x141dd4a00`, `0x141dd56b0`, `0x141e44a90`, `0x141e739e0`, `0x141edb4b0`,
`0x141edba50`, `0x141edbe70`, `0x141edc110`, `0x141ede840`, `0x141ee3c60`, `0x141ef8640` (×4), `0x141eb0410` (×5),
`0x141eb7590`, `0x141eba720`, `0x141ebe2f0`.

### 3.3 Key bodies and the formats actually created

`UpdateBaseTextureData` `0x141dd0dc0`: bounds check vs `+0x90`/`+0x94` (log "Base texture data size ({}, {}) w/ offset
({}, {}) larger than expected!"), clip, copy u64 blocks into `baseData`; if `+0xd0` null create desc `type = 2`, `format =
0x21`, `extent = (width*4) | (height<<18)`, `mipsArray = 0x10001`, `flags = (flags & ~0x3fe) | 1`, via `CreateTexture(
DAT_1462bc750, &d, L"IslandBaseTexture", 0)`; then `Lock` (write) and per row `memcpy(map.base + row*map.rowPitch,
baseData + row*width*8, width*8)`, `Unlock(0, 0, 1)`. Width/height are BC1 blocks → a `4*width x 4*height`, 1-mip BC1
texture.

`SelectLevel` `0x141dcfe00`: `lodBits = (req->flags2c >> 22) & 0xf`; `maxLevel = max(+0x4c, +0x48)`; per level, if
`page->blocksPerRow <= ((1<<lodBits) + maxLevel/pageSize(+0x50) - 1) >> lodBits`: `scale = lodShift(+0x5c) << level`, `k =
pageSize << lodBits`, tile `tx = (flags2c & 0x7ff) * k / scale`, `ty = ((flags2c >> 11) & 0x7ff) * k / scale` (11-bit
tile X/Y), `RequestPage`; when ready `*outLodScale = (float)levelBase / (float)(scale * blocksPerRow) * blocksPerRow`.
Fallback `GetBaseLevel` `0x141dcf890`.

`RequestPage` `0x141dcfb40`: `FindPage`; if flag bit0 set and `page->texture (+0x38) == 0`: sync (`+0x65` clear) →
`BuildFileName(…, ".ctt")`, `desc.type=7; desc.mips=0x10000; flags |= 3 if level+1 != pageCount`, `LoadTexture`; async
only when `nextRequestFrame (+0xd8) <= engine->frame (DAT_1462d7748+0x3e8)` — the per-texture re-request throttle.

`UploadMipLevels` `0x141dd1b30`: sync `0x141dd4a00` (`DAT_1462bc758+0xd0`) or async `0x141dd5580` (priority `0x11`);
`BuildMip` `0x141dd3ae0`; `lodScale = (float)(lodShift << (level & 0x1f)) * lodScale(+0x58)`; `BindSrc` `0x141dd3e00` →
`CopyToTexture` `0x141dd4610` (uses `+0x68` base data) → `Commit` `0x141dd43f0`.

`UpdateHeightTexture` `0x141dce140`: desc `type=2`, `format=0x11`, `extent = (width*2) | (height<<17)`, `mipsArray =
0x10001`, `flags = 5`, name `L"SessionTerrain m_pHeightTexture"`, then `flags &= ~2`; per texel `f = (height[src] -
DAT_14550e2a8) * DAT_14550d480`, clamp to `[0, DAT_14550d868]`, store `(u16)(f * DAT_14550dfd0 + DAT_14550d700)` (≈
65535.0, ≈ 0.5); `Notify(heightTex, 0x15, -1, 0)`.

`CreateGroundTextures` `0x141dce6b0`: tint `type=2, format=0x21, extent = width*4 | height<<18`; grit `format=0x28,
extent = width*2 | height<<17`; slush `format=0x27`, same extent; all mips 1 array 1, names `L"SessionTerrain
m_pTintTexture"`, `L"SessionTerrain m_pGritMapTexture"`, `L"SessionTerrain m_pSlushMapTexture"`; then clear bits 0 and 1
of flag byte `+0xc`.

Formats created inside the texture pipeline:

| texture | enum | DXGI | created at |
|---|---|---|---|
| `SessionTerrain m_pHeightTexture` | `0x11` | 56 R16_UNORM | `0x141dce140` |
| `SessionTerrain m_pTintTexture` | `0x21` | 71 BC1_UNORM | `0x141dce6b0` |
| `SessionTerrain m_pGritMapTexture` | `0x28` | 83 BC5_UNORM | `0x141dce6b0` |
| `SessionTerrain m_pSlushMapTexture` | `0x27` | 80 BC4_UNORM | `0x141dce6b0` |
| `IslandBaseTexture` | `0x21` | 71 BC1_UNORM | `0x141dd0dc0` |

(DXGI names corrected from the source's shifted names — §C.) An exhaustive per-call-site frequency over all ~60
`CreateTexture` callers was not produced (§O); the DX10 switch is the complete list of formats the asset path can express
(41 values).

### 3.4 Streaming policy

**Staging pool budgets** — `CStagingTexturePool::Init` `0x141d69df0`, `param_2` = quality level, heap descriptors `{kind,
size, ?, alignment, heapType}`:

| heap | tier 0 | tier 1 | tier 2 | tier 3 | tier 5 | default |
|---|---|---|---|---|---|---|
| main staging (kind 1, align `0xac3`, heap 2) | `0x19000000` 400 MiB (`0x141d69f15`) | `0x12c00000` 300 MiB (`0x141d69f0c`) | `0xa000000` 160 MiB (`0x141d69efa`) | `0x2800000` 40 MiB (`0x141d69f03`) | `0xa000000` 160 MiB | `0x6400000` 100 MiB (`0x141d69eca`) |
| readback (kind 2, align `0x400`, heap 3) | `3 * screenW*screenH*4` | `0x200000` 2 MiB | 2 MiB | 2 MiB | 2 MiB | `0x200000` (`0x141d69e2d`) |
| small heaps (0x290-byte objects) | `0x400000` 4 MiB + 2 MiB | 2 MiB | 2 MiB | 2 MiB | 2 MiB | 2 MiB |
| descriptor rings (0x48-byte objects) | `0x10000`, `0x10`, `0x100` | same | same | same | same | same |

Then a 0x70-byte budget tracker (vtable `0x1451f21b0`) with per-tier "recently used" caps: tier 0 `300000`/`30000`, tier 1
`300000`, tier 2 `330000`, tier 3 `360000`/`80000`, tier 4 `440000`, tier 5 `470000` (KB) — `0x141d6a178..0x141d6a1a7`.

**Upload admission** — `CTextureManager12::UploadPendingTextures` `0x141d5b340`: `budget = ctx->memInfo[0]; used =
ctx->memInfo[2]` (`ctx = *(device+0x330)+8, +0x50`); `limit = budget - 0x1400000` (`0x141d5b3c1`); newest first, admit
while `used + size <= limit`. `0x1400000` = **20,971,520 bytes (20 MiB) headroom** is the only hard admission constant.

**Residency accounting** — `CTexture12::ComputeTotalSizeBytes(mipCount)` `0x141dba420`: `pixels = w*h*depth*arraySize`;
`total = (int)(pow(4.0, mips) * pixels * bpp[format] + 0.5)`; `for i in 1..mips-1: total += (int)(total / pow(4.0, i))`;
`* depth`. `DAT_14550dbec` ≈ 4.0, `DAT_14550d700` ≈ 0.5. Resident counter `CTextureManager+0x150` (`this[0x2a]`),
decremented in `PollAsyncLoads` `0x141d5b7b0` by `ComputeTotalSizeBytes(tex, 2 - CTextureManager+0x48)`.
`CTextureManager+0x48` = streamed mip-count setting; `0x141d68be0` uses `3 - value` (chain planned for 3 levels).

**Cache, refcount, lifetime** — name map `std::map` at `CTextureManager+0x1e0` (head `+0x1f0`), key `std::string` at
`CTexture+0x60`; refcount int `CTexture+0x8` (++ in `0x141ebdc40`, -- in `0x141ec12c0`); registration vector
`+0x200/+0x208`; LRU lists (16-byte entries) `+0x438`, `+0x450`, `+0x468`; pending-release `+0x480..+0x488` (pushed by
`0x141dcf6f0`, `0x141dceec0`; drained by `PurgeUnused`, which unlinks from `+0x4b8`, `+0x4d0`, `+0x4e8` (0x20-byte) and
`+0x500` (0x28-byte)); deferred free ring `+0x520/+0x528/+0x530/+0x538` freed at `engine->frame >= submitFrame + 2` (fixed
**2-frame** deferral); frame-fenced list `0x141d5b580` moves `+0x4e8`/`+0x468` into `+0x500` stamped with
`CStagingTexturePool+0x578` and pushes `+0x4a0` into the pool free list `+0xd0`.

**Eviction** — no size-driven LRU eviction found. Released only by refcount → 0 (`DestroyTexture`, from `PurgeUnused` and
`ReleaseTexture`), page drop (`ReleaseAll`, page rebuild), and the 2-frame retire ring. `PurgeUnused` runs once per frame
from `PerFrameUpdate`, only while `CRenderEngine+0x388 == 0` (not paused) and `CTextureManager+0x4b4 == 0`.

**Streamed-texture flow (`.ctt` / `.dds`):**

```
renderer → CStreamedTexture::SelectLevel   0x141dcfe00   (page/LOD pick, LOD scale = lodShift<<level * lodScale)
         → CStreamedTexture::RequestPage   0x141dcfb40   (throttle: this+0xd8 <= engine+0x3e8)
         → CStreamedTexture::BuildFileName 0x141dd1d50   ("%ls%d/%d%s%d%s", ".dds" | ".ctt")
         → CTextureManager::LoadTexture    0x141ebca50   (sync 0x141dd4a00 / async 0x141dd5580, priority 0x11)
async completion → OnStreamedData 0x141dcf910 ("_CTT" magic 0x5454435f) → ParseStream 0x141dd11e0 (FNV-1a, 9-byte key)
                 → OnPageReady 0x141dcfa00 → UploadMipLevels 0x141dd1b30
CTextureManager12::PollAsyncLoads 0x141d5b7b0 → CTexture12::CreateFromDesc 0x141d68220 → size accounting
```

## 4. GPU upload and mip generation

### 4.1 DDS payload → D3D12 resource, bytes copied verbatim (AGENT-CODEC, all verified)

```
RDA file bytes (DDS)
  └─ FUN_141db9090  parse header (+DXT10), dxgiFormat -> EFormat; descriptor +0x00 payload ptr, +0x08 payload size,
                    +0x0c type, +0x14 EFormat, +0x18 width|height<<16;  CALL [this->vtbl + 0x80] @0x141db968b
                    (CALL qword ptr [RAX + 0x80], RCX=this, RDX=&desc)
  └─ FUN_141d67d10  dxgi = (&DAT_1451f5920)[desc->format] @0x141d67e6a; dim = (&DAT_1451f4040)[desc->type] @0x141d67e0x;
                    CALL FUN_141d3f8c0(dim, dxgi, w, h, ...); CALL FUN_141d3fbf0(ctx, tex, desc->data, ...) @0x141d6812d
  └─ FUN_141d3f8c0  D3D12_RESOURCE_DESC on stack: +0x00 Dimension, +0x08 Alignment, +0x10 Width, +0x18 Height,
                    +0x1c DepthOrArraySize, +0x1e MipLevels, +0x20 Format (0x141d3f905), +0x24 SampleDesc, +0x28 Layout,
                    +0x2c Flags (0x141d3f8f5..0x141d3f9f7); CALL [device->vtbl + 0xd8] CreateCommittedResource @0x141d3fa4c
                    (heap props 0x1451f4160, out ID3D12Resource at RBP+0x40)
  └─ FUN_141d3fbf0  blockDim = (&DAT_1451f2910)[dxgi] @0x141d3fc86; bits/px = (&DAT_1451f2b20)[dxgi] @0x141d3f8f;
                    rowBytes = ceil(w/blockDim) * ((blockDim*bpp*blockDim) >> 3); sliceBytes = ceil(h/blockDim) * rowBytes;
                    {dataPtr,rowBytes,sliceBytes}[] -> FUN_141d3dde0
  └─ FUN_141d3dde0  [device->vtbl + 0x130] GetCopyableFootprints @0x141d3def2; FUN_141d60500 upload-ring alloc @0x141d3df4a;
                    FUN_1443d82b0 memcpy per block-row @0x141d3e011; [cmdlist->vtbl + 0x80] CopyTextureRegion @0x141d3e1b1
                    (buffer path: [resource->vtbl + 0x78] WriteToSubresource @0x141d3e0fe)
```

Inner loop of `FUN_141d3dde0`: `FUN_1443d82b0(lVar10, lVar14 * plVar6[-1] + lVar12 + lVar8, uVar5);` — `uVar5 =
*puStack_118` is `pRowSizeInBytes` from GetCopyableFootprints; `FUN_1443d82b0` is CRT `memcpy` (`0x1443d82b0`); source =
the descriptor pointer `buffer + 0x80` / `+ 0x94` (`*param_2 = (longlong)piStack_48;`, `piStack_48 = piVar2 + 0x20` /
`piVar2 + 0x25`); size `*(int *)(param_2 + 1) = iStack_40;` (`fileSize - 0x80` / `- 0x94`). No decoded-pixel buffer, no
conversion loop: the **compressed block stream** reaches D3D12 unchanged.

### 4.2 Lock/Unlock path — Map/Unmap + CopyTextureRegion, no UpdateSubresource (RD3D-TEXTURES)

`CTexture12::Lock` `0x141d68450` (`bool Lock(out {void* base; u32 ?; void* mapped; u32 rowPitch}, u32 mipSlice, u32
arraySlice, u32 mode, bool blocking)`): stores `mode` at `+0x180`; if blocking and `mode != 1` and staging `tex+0x178`
null, allocates from `ctx+0x50` / `ctx+0x70` / `ctx+0x58` via `FUN_141d60500(..., size, 0x200)` (512-byte alignment);
`CopyTextureRegion(ctx, tex+0xd8, subresource, staging)` `0x141d3e410`; flush `(*ctx->queue+0xa8)(queue, ctx, 1)`; `Map`
`0x141d639a0`, CPU pointer `*(staging+0x18)` in `out[2]`. `Unlock` `0x141d686e0`: `CopyTextureRegion` staging→texture
(`0x141d401a0` mode 1, `0x141d3fde0` mode 2), `Unmap` `0x141d63b80`, staging back to pool (`0x141d60780` / `0x141d67410`),
clear `+0x178`, `+0x190`. Subresource = `(mipLevels & 0x3ff) * arraySlice + mipSlice`, inline; row pitch always from
`Map`.

### 4.3 Mip generation (`cMipGen*`)

The `cMipGen*` names are **effect parameters**, resolved per material by `FUN_141db24b0` (`cMipGenTextureSrc`,
`cMipGenTextureDst`, `cMipGenTexArraySrc`, `cMipGenTexArrayDst`, `cbMipGenerator`) and per terrain material by
`FUN_141de6020` (`cMipGenDiffuseTexture`, `cMipGenHeightTexture`, `cMipGenGlossTexture`, `cMipGenNormalTexture`,
`cbMipGenerator`, `cCompressSrcTex`/`cCompressDstTex`). Both only resolve names from the effect's parameter blocks
(`effect+0x108` groups, name at `item+8`) into handles at `+0x18..+0x38` and set a valid byte at `+0x10`; no dispatch in
a texture TU — mip generation runs as an ordinary effect pass of the owner (terrain baker / post-sequence compiler).
`ValidateDesc` constrains the engine's mip path: for the 12 block formats `0x21..0x2c` each level must keep w/h multiples
of 4; otherwise only non-zero. `CreateViews` allocates one RTV/SRV pair per mip (`mips & 0x3ff` × arraySize).

## 5. Block-codec audit (engine) — no CPU codec, CONFIRMED

**String sweep** (`strings` over 67 506 defined strings): `bc7 bc6 squish ispc bc7enc dxt` → 7 hits, all engine format
names (`0x1451e9018 "BC7_SRGB"`, `0x1451e9330/0x1451e9348 "BC6H_*"`, `0x14520fa28..0x14520fa58 "RF_BC6H_*/RF_BC7*"`);
`PictureLoader ReadDDS LoadDDS DirectXTex nvtt compressonator texconv ImageFunctions` → 2 hits (`0x1452a5780`
`...\RDSdk\PictureLoader\ImageFunctions.cpp`, `0x1452a65a0` `...\EXRLoader.cpp`); `compress decompress encode decode` →
77 hits, none a BC codec (zlib/HTTP `144f66170 JobGetDataDecompressed::decompressData`, RDA `1454a8220
DetectUncompressible`, `145058538 CompressFile`, audio `STORM_EAL_ID_*_ENCODER/DECODER`, terrain below).

**Function classification:**

| address | what | codec? |
|---|---|---|
| `0x141eeb3a0` | EFormat registrar | neither |
| `0x141d67d10`, `0x141d3f8c0`, `0x141d3fbf0` | CreateResource, CreateCommittedResource wrapper, subresource sizing | neither |
| `0x141d3dde0` | staging + footprints + memcpy + CopyTextureRegion | **verbatim copy** |
| `0x141db9090` | DDS header parse + switch | **no decode** |
| `0x141fcd480` | DDS/PNG header reader; picks DXGI 0x41/0x58/0x1c by channel count | neither |
| `0x141fa3710` | generic CPU image decoder: PNG `0x474e5089`, PSB `0x38425053`, `0x1312f76`…; `if (*puVar3 == 0x20534444) return 0;` | PNG/PSB only, **refuses DDS** |
| `0x141fccaf0` | `rdsdk::WriteBC1ImageToDDS` (assert name `0x1452a5758`, `ImageFunctions.cpp`): header `uStack_188 = 0x7c20534444` ("DDS " + 124), `uStack_138 = 0x3154584400000004` (4 + "DXT1"), then `WriteFile` of `param_2[-2] << 3` bytes per mip straight from the pointer | **writer, not encoder** |
| `0x141fc9ea0` | DDS writer, `"DDS "` + `"DX10"` (`0x30315844`) | writer |
| `0x141dd00d0` | terrain page debug dump (`"%ls%d/%d%s%d%s"` + `".dds"`, calls `0x141fccaf0`) | dump only |

**Terrain "compression" is a GPU compute shader.** Strings: `0x145201368 "cbTerrainCompress"`, `0x145201250
"TerrainCompress.NormalTexBC5"`, `0x145201100 "TerrainCompress.pDecompressedHeightTex"`, `0x145201150
"StreamedPage.pCompressedHeightTex"`, `0x145201198 "TerrainCompress.DownsampledTex"`, `0x1452011f0
"CTerrainCompressor.PooledCompressedHeightTex"`, `0x145201380 "cDstCompressedNormal"`, `0x1452018f0
"data/shaders/fx/terrain_compress.fx"`, `0x145201938 "HEIGHT_COMPRESS_DELTA_COUNT"`, `0x145201958/0x145201980
"TERRAIN_COMPRESS_THREAD_GROUPS_Y/X"`, `0x1451e4e70 "RTT_TERRAIN_BAKE_COMPRESS"`.
- `FUN_141dd3290` loads it: `FUN_140051850(auStack_38, L"data/shaders/fx/terrain_compress.fx")`, `FUN_141e9b9b0(...)`,
  defaults `TERRAIN_COMPRESS_THREAD_GROUPS_X = 8`, `_Y = 8`, `HEIGHT_COMPRESS_DELTA_COUNT`.
- `FUN_141dd53d0` dispatcher: pass count from `FUN_141cdd150`; per pass bind (`[pass->vtbl+0x28]`), dispatch
  `cmdlist->vtbl[200]((param_3+7)>>3, (param_4+7)>>3)` (8x8 groups), close (`[pass->vtbl+0x30]`). Compute, not CPU.
- `0x141dd3ae0` (`CTerrainCompressNode::Compress`, earlier called "CompressPages"): binds
  `"TerrainCompress.pDecompressedHeightTex"` (`0x141dd3b7f`), copies the source page per mip into `param_1+0x128`, then
  `FUN_141dd53d0(param_1, 4, w, h)` once and `(param_1, 5)` per mip — the **height-page decompressor**, in compute.
- `FUN_141dd3640` height-page *compressor*: `R32F` target (`FUN_141dd5580(...,4,0x14)` = EFormat 20) and
  `"StreamedPage.pCompressedHeightTex"` at EFormat `0x11` (`0x141dd36xx`), source rows `memcpy`'d between `Map`/`Unmap`
  (`[tex->vtbl+0xb0]`/`[tex->vtbl+0xb8]`), techniques **0** (per mip), **1**, **2** at 1/8 size → 16-bit delta-coded
  height, not BC.
- `FUN_141dd4610` normal-map path: `"TerrainCompress.NormalTexBC5"` at `w>>2, h>>2`, EFormat `0x1c` (28 =
  R16G16B16A16_UINT, one 8-byte texel per 4x4 block), techniques **7** then **10**; `FUN_141dd4c40` binds it as
  `"cDstCompressedNormal"`. BC5-style blocks are produced on the GPU.

Techniques: 0/1/2 height downsample+delta (`0x141dd3640`), 4/5 height decompress (`0x141dd3ae0`), 7/10 normal BC5
(`0x141dd4610`). Older notes (`..\..\archive\testings\RD3D-TERRAIN-BAKE.md`) say 6/8/9/7 are compute mip generation and
4/5 height-page compression (§C).

**Bottom line:** (1) a shipped DDS is never decoded by the engine — header only, `payloadPtr = buffer + 0x80/0x94`,
`payloadSize = fileSize - header`; (2) EFormat → DXGI by `(&DAT_1451f5920)[format]` at `0x141d67e6a` into
`D3D12_RESOURCE_DESC.Format` (`0x141d3f905`, `+0x20`) → `CreateCommittedResource` `0x141d3fa4c`; (3) bytes copied
verbatim (`0x141d3def2`, `0x141d3e011`, `0x141d3e1b1`); (4) BC7 decoded by the GPU — no CPU BC7 decoder/encoder and no
compute BC7 decoder in `Anno1800.exe` (string- and function-based, §O); terrain material diffuse is DXGI 98 at every mip
(`m_beach_01_diff_0.dds` 1024×1024 through `_4.dds` 64×64; `m_gras_02_diff_0`, `d_grass_03_diff_0` likewise); (5) the
only block-compression code executed is `terrain_compress.fx` on the GPU; the only BC file code is
`rdsdk::WriteBC1ImageToDDS`, a debug dump of pre-compressed DXT1. RD3D-TEXTURES §4.1a reached the same verdict.

## 6. Viewer DDS paths vs the engine (`src/`, 2026-11-08 / 2026-11-10 audit)

Audit scope (2026-11-10): every place the viewer turns a shipped `.dds` into pixels, against the population; no `src/`
change; tools added `tools/projects/`, `tools/projects/`. Anno 117 not measured. Question: does the reader read
all of the file — every format, mip, face, slice — and fail loudly otherwise?

### 6.1 Which code is the decoder — four parsers

`src/IslandEditor.Dds` (`DdsHeader.cs`, `DdsFormatTables.cs`, `Program.cs`) is a **header-audit CLI**, not in the render
path: `IslandEditor.Viewer.csproj` references `IslandEditor.Core`, `IslandEditor.Formats`, `IslandEditor.Sequence` only;
no `DdsReader.dll` / `IslandEditor.Dds.dll` in the viewer output. The viewer has four separate parsers:

| path | file | formats |
|---|---|---|
| CPU block decode → RGBA8 | `src/IslandEditor.Viewer/Assets/DdsTexture.cs` | `DXT1/DXT3/DXT5/ATI1/ATI2/BC4U/BC5U`, DX10 70–84 (incl. TYPELESS, SRGB), uncompressed 32/24 bpp by masks |
| GPU block decode → RGBA8 | `src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs` | DX10 BC1/BC2/BC3/BC4/BC5/BC7 |
| block upload, **shipped mips** | `src/IslandEditor.Viewer/Assets/RawDds.cs` | DX10 70–84, 94–99; legacy `DXT1/2/3/4/5`, `ATI1/2`, `BC4U/BC5U` |
| bespoke cube / LUT uploads | `Dx12Viewer.Textures.cs` (`TryParseIrradianceCube`, `TryParseBrdf`), `Passes/SkyCubeDds.cs` | fourCC 113, DX10 10/34/96; `DXT5` cube |

The paths diverge only on ids the engine refuses: `RawDds` types BC4_SNORM/BC5_SNORM (81/84) as their
signed DXGI formats for the upload, while the CPU `DdsTexture` path now **refuses** them with the
engine's own rule (`0x141db9642`, 2026-11-29) instead of decoding them unsigned.

**BC2/BC3 colour blocks (fixed 2026-11-29):** DXT3/DXT5 blocks always carry the four-colour table; only
BC1 has the three-colour + transparent-black mode when `c0 <= c1`. `DdsTexture` used the BC1 rule for
every format, so a BC2/BC3 block with `c0 <= c1` produced the half colour and transparent black at
index 3 instead of the 2/3 and 1/3 blends with the block's own alpha. `FillColours`/`WriteBc1Block` now
take the mode (`DdsTextureFormatTests` covers BC1 3-colour and BC3 4-colour).

Earlier (2026-11-07, `DDS-INVENTORY`) mapping of shipped format → viewer path, with the audit's corrections in §C:
`DXT1/DXT5/BC4U/ATI1/ATI2/BC5U` → CPU (`src/IslandEditor.Viewer/Assets/DdsTexture.cs:60-108`); DX10 BC1–BC5 (DXGI
70-84) → CPU (`DdsTexture.cs:47-58`); uncompressed 24/32 bpp → CPU masks (`DdsTexture.cs:73-108`, `:336-379`); DX10
BC7_UNORM/SRGB → D3D12 decode (`src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs:17-28`, `:113`); DX10 BC6H_SF16 →
"same path" (`GpuTextureDecode.cs:113`, `Dx12Viewer.cs:6383`) — false, §C; DX10 R16G16_FLOAT (BRDF LUT) → direct upload
(`Dx12Viewer.cs:6188-6193`); 8 bpp R8 `blue_noise_32_0.dds` → dedicated R8 reader
(`src/IslandEditor.Viewer/Environment/ShippedPost.cs:143-175`); 8-bpp water wave pages and `waves_small_xz/y.dds` → not
sampled, declared omission (`src/IslandEditor.Viewer/Environment/Water.cs:136`); `q`/`t` sky panoramas → not used, sky
is `sky.fx` scattering (`Dx12Viewer.cs:809-857`); DX10 R8G8_UNORM SMAA `areas.dds`/`areas2x.dds` → not used (no
`smaa/areas` reference); DX10 R8G8B8A8_UNORM `damage_interior_diff_2.dds` → no island material references it
(INFERRED from the path).

### 6.2 Format coverage by probe (2026-11-10)

`IslandViewer --dds <game> <path>` runs CPU decode then `GpuTextureDecode.Decode` on `unsupported format`
(`App/Program.FileCommands.cs:118-128`); it does not exercise `RawDds`.

| shipped format | file probed | result | verdict |
|---|---|---|---|
| BC7_UNORM 230×600 | `mining_05/maps/blanks_1.dds` | `230x600 BC7_UNorm` | decoded (GPU) |
| DXT1 16² 5 mips | `campaign/.../ruins_grass_mask_4.dds` | `16x16 BC1` | CPU, mip 0 only |
| BC4U | `terra/t_stones_02_height_2.dds` | `128x128 BC4` | CPU, mip 0 only |
| DXT5 | `…/trees/moderate/maps/tree_moderate_01_diff_4.dds` | `32x32 BC3` | CPU, mip 0 only |
| uncompressed 32 bpp | `effects/damage/damage_interior_wall_diff_4.dds` | `8x8 RGBA8` | CPU, masks honoured |
| 32 bpp BGR masks | `effects/environment/rainsplash.dds` | `64x64 RGBA8` | **mask order, not engine order** (`DdsTexture.cs:327-334`) |
| BC7_UNORM_SRGB array ×2 | `effects/damage/damage_interior_diff_0.dds` | `128x128 BC7_UNorm_SRgb` | **slice 1 dropped, now reported** (`RO-TEXTURE dds.slice` CPU / `dds.slice.gpu` GPU, 2026-11-29); sRGB linearised |
| R8G8B8A8_UNORM array ×2 | `effects/damage/damage_interior_diff_2.dds` | `NOT FOUND … dxgiFormat 28 is not a supported block format` | refused, loud |
| R16G16_FLOAT | `effects/brdf/prefiltered_environment_brdf.dds` | `… dxgiFormat 34 …` | refused here; `TryParseBrdf` (`Dx12Viewer.Textures.cs:211-266`) uploads it |
| R8G8_UNORM | `effects/smaa/areas.dds` | `… dxgiFormat 49 …` | refused, loud |
| BC6H_SF16 volume | `effects/water/waves_small_xz.dds` | `… dxgiFormat 96 is not a supported block format` | **refused, loud** |
| 8 bpp | `effects/noise/blue_noise_32_0.dds`, `water/coast_waves.dds` | `NOT FOUND … no DX10 header` | refused; `blue_noise` has its R8 reader (`ShippedPost.cs:155-181`), `coast_waves` declared omission |
| 8 bpp volume | `effects/noise/noise_3d.dds` | `… no DX10 header` | refused, loud |
| D3DFORMAT 113 cube | `effects/sky/anno_panorama_diffuse.dds` | `… no DX10 header` | refused; ambient cube path handles it (`Dx12Viewer.Textures.cs:391-454`) |
| D3DFORMAT 116 cube | `…/daytimes/panorama_arctic_noon.dds` | `… no DX10 header` | refused (unused) |
| DXT5 volume | `effects/environment/rainsplash2_bump.dds` | `cpu=ok` 256×256 | **slice 0 only, now reported** (`RO-TEXTURE dds.slice`, 2026-11-29) |

Support matrix (code):

| format | engine | `DdsTexture` CPU | `GpuTextureDecode` | `RawDds` | shipped |
|---|---|---|---|---|---|
| BC1 (DXT1 / 71,72,70) | `0x21`/`0x22`; 70 refused | yes (`:76`, `:63`) | yes (8 B) | yes (`:38`,`:52`) | 72,220 |
| BC2 (DXT3 / 74,75,73) | accept; 73 refused | yes (`:77`) | yes (16 B) | yes | 0 |
| BC3 (DXT5 / 77,78,76) | accept; 76 refused | yes (`:78`) | yes | yes | 79 |
| BC4 (81/80/79, `BC4U`,`ATI1`) | 80 only | 80; 79/81 refused (2026-11-29) | 80, 81 | 80 + 81 (`:41-42`) | 423 |
| BC5 (84/83/82, `BC5U`,`ATI2`) | 83 only | 83; 82/84 refused (2026-11-29) | 83 | 83 + 84 | 0 |
| BC6H (95/96/94) | 95/96 | **no** | **no** — no BC6H in `blockBytes` (`:116-123`), error `:126` | yes (`:45-46`) | 2 (25 MB) |
| BC7 (98/99/97) | 98/99 | **no** | yes | yes | 87,596 |
| RGBA/BGRA/BGRX 8-bit (28/87/88, legacy 32/24) | accept | by masks (`:86-91`, `:335-356`) | no | no | 26 |
| R8_UNORM (61 / 8 bpp) | accept | **no** (`"8bpp"`, `:90`) | no | no | 8 |
| R8G8_UNORM (49) | accept | no | no | no | 2 |
| R16G16_FLOAT (34), R16G16B16A16F (10/113), R32G32B32A32F (2/116) | accept | no | no | no | 18 |
| R32_FLOAT, R32_UINT, D16/D24/D32, R11G11B10F, R10G10B10A2, B5G6R5, R24_X8 | **accept** | no | no | no | 0 |
| typeless (39/44/48/53/60/70/73/76/79/82/90/92/94/97) | **refuse** (`0x141db9642`) | BC1–BC5 typeless accepted | BC1/BC4/BC7 typeless accepted | BC1–BC7 typeless accepted (`:38-47`) | 0 |

One silent conversion is now loud: `DdsTexture.cs` refuses the TYPELESS ids 70/73/76/79/82 and the
SNORM ids 81/84 with the engine's rule (`0x141db9642`, 2026-11-29); before, DXGI 70–84 collapsed onto
BC1…BC5 UNORM and 81/84 decoded unsigned. **`RawDds` now refuses the same ids (2026-11-29):** TYPELESS
70/73/76/79/82/94/97 and SNORM 81/84 return `Format.Unknown`, so `TryParse` fails instead of uploading
bytes the engine never samples; tests pin 79/81/82/94/97.

### 6.3 Reader (`src/IslandEditor.Dds`) vs engine, and the code changes of 2026-11-08

Our reader is correct on all 160,374 files (0 unreadable, 0 not found, 0 refused by the engine). Differences:

| # | our reader | engine | reachable? |
|---|---|---|---|
| 1 | rejects `dwSize != 124`, `ddspf.dwSize != 32` | never reads either | no — all pass |
| 2 | `dwDepth` only with `DDSD_DEPTH` | unconditional `max(1,·)` | no — all 4 volumes set it |
| 3 | `ArraySize` 1 when 0 | 1, or 6 for a cube | no — cubes are legacy, arrays declare 2 |
| 4 | names legacy 32-bpp from masks (`B8G8R8A8_UNORM`, 3 files), 8-bpp alpha-only as `A8_UNORM` (2 files) | masks ignored: `R8G8B8A8_UNORM` / `R8_UNORM` | **yes — 5 files** |
| 5 | `DdsTexture.Decode` honours masks for those 5 | engine samples with §2.3.2 format | **yes — 5 files** |

Item 4 is now reported (`DdsHeader.EngineFormat` / `EngineDxgiFormat`; `--dump` shows `uncompressed B8G8R8A8_UNORM` next to
`-> DXGI 28 R8G8B8A8_UNORM`). Item 5 deliberately not changed: the engine rule exchanges red/blue on
`data/graphics/effects/environment/rainsplash.dds` (and `particles_foam.dds`, `particles_spray.dds`) and reads the alpha
of `data/graphics/effects/water/coast_waves.dds` (and `noise.dds`) as red; copying it is a behaviour change on 5 files
with no covering screenshot, so it stays a documented divergence (`DdsTexture.DecodeUncompressed` carries the citation;
`DdsTexture.cs:327-334`, `:350-353` honour the masks against `0x141db9601..0x141db960b`). Mask census over the 25 32-bpp
files: B8G8R8A8 masks (R=0x00FF0000) on 3; alpha-only 8-bpp (A=0x000000FF, pfFlags 0x2) on 2; the other 23 × 32-bpp and
6 × 8-bpp declare R=0x000000FF. Deliberate and **unreported at run time**.

Code changes (2026-11-08, no behaviour change; histogram byte-identical):
`src\IslandEditor.Dds\DdsFormatTables.cs` — `EngineAcceptsDxgi` (41 values, engine format, case address from
`0x141db99d8` / `0x141db9a80`), `EngineFormatToDxgi` (`DAT_1451f5920`, 0x2d dwords), `EngineAccepts`, `EngineDxgi`,
`EngineFormatCase`. `src\IslandEditor.Dds\DdsHeader.cs` — `EngineFormat`, `EngineAccepts`, `EngineDxgiFormat`,
`EngineFormatOf` (branch for branch incl. `0x71`/`0x74` and mask-ignoring rules), `Describe()` printing `engine  format
0x2B -> DXGI 98 BC7_UNORM   (accepted)  (0x141db9090 case 0x141db958c)` or `engine  REFUSED: …`; comments citing
`0x141db90f7`, `0x141db9179`, `0x141db92e3`, `0x141db92ff`, `0x141db926b`, `0x141db928a`.
`src\IslandEditor.Viewer\Assets\DdsTexture.cs` — comment only (`DecodeUncompressed` addresses).
`src\IslandEditor.Viewer\Assets\GpuTextureDecode.cs` — comment only: `CreateResource` *passes* `(&DAT_1451f5920)[format]`
to `CreateTexture`; pure relabel, sRGB stays sRGB; no swizzle, premultiply or mip reinterpretation to apply.

Verification (2026-11-08): `DdsReader` over the live index — 160,374 / 39,222,297,477 B, 0 unreadable, 0 not found, all
17 variants accepted. `IslandViewer "<game>" moderate_3rdparty06_01 --screenshot …` built into
`%TEMP%\opencode\annore\viewer_dds`: **`props 99 GPU mesh(es), 40/40 diffuse texture(s), 93,426 vertices`**. Pixel metric
**645,026/921,600 (70.0 %)** vs 902,025 in `docs\anno1800\reference\testings\VISUAL-TEST.md` — not a texture result (the
viewer does not reference `IslandEditor.Dds`); every input line matched the baseline (`VISUAL-TEST.md:53-119`) except
`albedo 28/28 material diffuse(s) sampled` vs `28/37` (another in-flight change). The difference is framing: the camera
shows the water horizon, clear-colour sky = top 276,574 px (30 %); the recorded PNG also has the debug overlay, which
`--screenshot` does not draw (`Dx12Viewer.cs:1257` returns when `!_logVisible`). Observation only; `Dx12Viewer.cs`,
`Camera.cs`, `Terrain.cs` were out of scope.

### 6.4 Mip handling — where shipped mips survive

**(a) Preserved — prop textures.** `Dx12Viewer.PropTextureBudget.cs:50-55` tries `RawDds.TryParse`; `UploadRawDds`
(`:89-119`) creates one `Texture2D` with `(ushort)raw.Levels` and copies every level at its own pitch, SRV `MipLevels =
raw.Levels`. **279 of 279 prop uploads took this path, zero logged a decode.**
**(b) Discarded, mip 0 decoded — terrain material and tint pages.** `Terrain/TerrainMaterialColors.cs:321-343` (and
`:362`, `:386`, `:398`) uses `DdsTexture.Decode` (mip 0 only: `DdsTexture.cs:12`, `:94` allocates `width*height*4`;
`DdsImage` has no level count, `DdsTexture.cs:7`). Tint atlas the same (`Terrain/TintAtlas.cs:318`) — harmless, tint
pages ship one level.
**(c) Regenerated by a viewer rule** — `BuildAlbedoMipChain` / `BuildNormalMipChain`
(`Rendering/Dx12Viewer.Terrain.cs:603-650`, `:658-701`), 2×2 box; used by `UploadRgbaTexture` (`:1028-1032`), the material
bake array, and the decode fallback in the prop path (`Dx12Viewer.Props.cs:446-453`).

**The "prop diffuse mips are a 2x2 box filter" line is stale.** `src/IslandEditor.Viewer/PropModels.cs:326` prints
unconditionally `RenderOmission prop shading: … the prop diffuse mip chain is a 2x2 box filter, not the shipped DDS mips
(docs/engine/ENGINE-PROP-SHADING.md §7)`. Measured `moderate_3rdparty06_01`, `--size 64x64 --screenshot`, session
`c8ee3e46`, `trace.tsv`: `prop/upload/ok 279` over 258 distinct `.prp` (144 no `<Type>`, 63 SimplePBR, 43 Plant, 25
Terrain, 4 Grass); `texture/decode-cpu/ok 148` (all under `data/graphics/landscape/terrain/…` + tint/normal pages);
`texture/decode-cpu/to-gpu 30`; `texture/decode-gpu/ok 30`; decode events under props/ or buildings/maps: 0.
`DdsTexture.Decode` logs every call (`DdsTexture.cs:21-24`), `GpuTextureDecode.Decode` too (`:92-95`). The box runs only
when `RawDds.TryParse` refuses (uncompressed, top level not a multiple of 4, unknown format): of 48,808 files under
`…/maps/` (BC7 46,885 · DXT1 1,858 · DXT5 65), 48,806 pass; 16 DXT5 ship one level (box adds levels, harmless); 2 fail
the %4 test (`blanks_1.dds`, `blanks_2.dds`). Prop-ish corpus (`…/maps/` + `data/graphics/props/…`): 48,995 files, 48,979
ship > 1 level (9 only two), 16 ship one.

**Cost of discarding shipped mips (material path):** 2,336 files under `data/graphics/landscape/terrain/`, all 5..12
levels, levels 1+ = **25.0 %** of their bytes; corpus-wide 1+ = **7.51 GB of 39.22 GB**. The regenerated box is neither
the shipped chain nor the engine generator (`psGenerateMip` point-samples LOD 0, `terrain_baking.fx:679-684`, quoted at
`Rendering/Dx12Viewer.Terrain.cs:598-601`) — a declared viewer rule; the shipped-bake path
(`Rendering/Dx12Viewer.ShippedTerrainBake.cs:543`) also rebuilds a box chain from a decoded image. Time (from
`docs/anno1800/engine/ANNO1800-GPU-MIPS-DESIGN.md`, `colony01_l_04_river_01`, Release, not re-run): normal 382 ms + height
150 ms + spec 34 ms + diffuse 4 ms ≈ **570 ms per island**.

### 6.5 Cubes, arrays, volumes — who reads all of it

| path | cube | array | volume | mips |
|---|---|---|---|---|
| `Dx12Viewer.Textures.cs:320-389` `UploadCube` (irradiance + prefiltered specular) | **all 6 faces** (`face*mips + mip`), `DepthOrArraySize = 6` (`:327`) | n/a | n/a | all (SRV `MipLevels = mips`, `:280`) |
| `Passes/SkyCubeDds.cs:88-109` (DXT5 sky boxes) | all 6, face-major | n/a | n/a | all |
| `Assets/RawDds.cs` | **ignored** (`dwCaps2`/`miscFlag`) | **ignored** (`arraySize`) | ignored | first slice's chain |
| `Assets/DdsTexture.cs` | **ignored** (offsets 112/136/140) | ignored | ignored | **mip 0** |
| `Assets/GpuTextureDecode.cs` | ignored | ignored | ignored | **mip 0** (`ResourceDescription.Texture2D(format, w, h, 1, 1)`, `:166`) |

`damage_interior_diff_0.dds` (`mips=5`, `arraySize=2`, `dxgi=99`) and `_1` decode to one image, no message;
`rainsplash2_bump.dds` (`256×256×16`, `dwCaps2 0x00200000`) to slice 0 of 16. Ambient cubes are complete:
`LoadIrradianceCube` (`Dx12Viewer.Textures.cs:85-117`) → `UploadCube` with the file's mips (live: `shade EnvIrradiance …`
lines). Gap: `TryParseIrradianceCube` (`:391-454`) has no length check and `UploadCube` skips out-of-range rows (`:367`
`if (cursor + rowBytes <= source.Length)`) — unreachable today. `SkyCubeDds.TryReadHeader` (`:34-82`) checks `needed = 128
+ Σ(faces × rows × rowBytes)`, and is stricter than the engine: demands `caps2 & 0xFE00` (`:22`, `:60`) where the engine
tests `0x200`; all 19 shipped cubes carry `0xFE00`.

### 6.6 Where the decoder produces a plausible-looking wrong result

1. **BC2/BC3 colour blocks with `c0 <= c1` (latent).** `DdsTexture.FillColours` (`:286-302`) takes the 3-colour +
   transparent-black branch; `DecodeBc2`/`DecodeBc3` (`:100-101`, `:183-200`) used to reuse it, but BC2/BC3 always use 4
   colours. **Fixed 2026-11-29:** `FillColours`/`WriteBc1Block` take the mode, so BC2/BC3 always decode the four-colour
   table and the transparent index-3 rule is BC1-only (`DdsTextureFormatTests`). The audit numbers below are the before state. `tools/projects/DdsDecodeCompare --synth`, 8×8: `synth BC2 c0>c1/c0<c1, idx2+idx3 diff 32/64 ( 50.0 %) channels >1: 64
   max 170`; BC3 same; BC1 `diff 0/64` (its 3-colour mode is correct). Index-3 texels become `(0,0,0)` instead of `(c0 +
   2·c1)/3`. Reach over all 79 BC3/BC2 files (`--bc3audit`, 1,360,128 mip-0 colour blocks): `c0 <= c1` 247,017 (18.16 %),
   of those using index 2/3: 0 → 0 texels affected.
2. **BC1/BC3/BC4 rounding vs hardware, |Δ| ≤ 6.** 233 files (148 `DXT1`, 75 `DXT5`, 10 `BC4U`, re-headered as DX10 with
   the same payload): BC1 max 6, worst pages 44–62 % texels differing; BC3 max 6, 55–95 %; BC4 max 3 (R; G/B replicate by
   design). A second BC1 decoder (bit-replication, rounded 1/3 and 2/3) still differs by up to 5 LSB, so the cause is
   INFERRED (`DdsTexture.Rgb565` `:372-378` multiply-and-round, `FillColours` truncates; hardware interpolates finer);
   measurement CONFIRMED. ≤ 2.4 % per channel; quality, not a wrong-format decode. **2026-11-29:** `Rgb565` now expands
   5/6-bit endpoints by hardware bit replication (`DdsTextureFormatTests.Bc1EndpointsUseHardwareBitReplication`);
   `FillColours` still truncates the 1/3 and 2/3 blends, so a residual difference remains and has not been re-measured.
3. **sRGB linearised twice — 2 files.** `GpuTextureDecode.cs:114-115` builds the view from the file's DXGI (incl.
   `*_SRGB`) into an `R8G8B8A8_UNORM` target (`:252`) → bytes are linear. `damage_interior_diff_0.dds` as 99 vs 98: `mean
   (0.0805)` vs `(0.2617)`, ratio 0.3075. Shaders apply `GammaToLinear` (`functions.fxh:107-109`, quoted in
   `SkyShader.cs:91-92`) → 0.0805 → ~0.004. The sampled run decoded no file under `data/graphics/effects/damage/` (0 of
   208 decode events); "not reached on one island" is not "unreachable". `RawDds` decides the opposite (uploads as
   `BC7_UNorm`, `:47`, comment `:34`). **2026-11-29:** the decode now prints `RO-TEXTURE dds.srgb` per
   `*_SRGB` dxgi id instead of staying silent; the correct upload path itself is still open.
4. **Silent slice reduction** — fixed 2026-11-29: `DdsTexture` prints `RO-TEXTURE dds.slice` when the
   header declares an array or a volume and only slice 0 is decoded (§6.5).
5. **Short input → partial image reported as success** — fixed 2026-11-29: the block decoders return
   false at the first short block and `Decode` refuses the file with `truncated <format>: the file ends
   before the last block/texel of mip 0` instead of returning a black-padded image.
   (`RawDds` keeps only complete levels; `UploadCube`/`Upload2D` skip rows.) No shipped file triggers it.
6. **Uncompressed 32-bpp mask order** — deliberate divergence, 5 files (§6.3).

### 6.7 Ranked fix list (audit 2026-11-10; file:line = where to change)

1. `PropModels.cs:326` — prop-mip omission sentence is false (279/279 shipped chain; 2 of 48,808 map pages can fall back);
   name the fallback condition or print it only when used.
2. Cube/array/volume must be refused, not reduced — `DdsTexture.cs:27-121`, `GpuTextureDecode.cs:98-148`,
   `RawDds.cs:16-85`: read offset 112 / 128+4 / 128+12 and return `unsupported: cube/array/volume`. No current call site
   passes one (all 13 `DdsTexture.Decode` sites read). Shape exists in `SkyCubeDds.cs:34-82`.
3. BC2/BC3 always 4-colour — `DdsTexture.cs:286-302` + `:100-101`/`:196-200`; split `FillColours` into BC1 and BC2/BC3
   entry points. Wrong by up to 170/255 on a re-encoded page.
4. `RawDds` must not accept what the engine refuses — `RawDds.cs:35-49`: refuse 79/82/94/97.
5. BC4/BC5 signedness disagree — `DdsTexture.cs:66-67` (79/80/81 → `"BC4"`, 82/83/84 → `"BC5"`, unsigned at
   `:106-110`) vs `RawDds.cs:41-44` (81 → `BC4_SNorm`, 84 → `BC5_SNorm`); make `DdsTexture` refuse 81/84.
6. sRGB decided twice — `GpuTextureDecode.cs:114-115` vs `RawDds.cs:34`,`:47`; state the choice once per texture in the log.
7. Truncation never fails — `DdsTexture.cs:133-136/154-157/191-194/229-232/342-345`, `RawDds.cs:69-72`,
   `Dx12Viewer.Textures.cs:174`/`:367`; return `null`/`false`.
8. `--dds` writes to a log file, not stdout — `App/Program.cs:57` attaches logging before `TryRunFileCommand` (`:58`),
   `Program.FileCommands.cs:142` prints through the redirected `Console`; results land in
   `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<host>_<ts>_<id>.log`, exit 1.
9. Rounding in BC1/BC3/BC4 — `DdsTexture.cs:286-302`, `:262-284`, `:372-378`; not urgent (needs a bit-exact reference).
10. One header parser, four copies — `DdsTexture.cs:27-92`, `GpuTextureDecode.cs:98-135`, `RawDds.cs:16-85`,
    `Textures.cs:211-266`/`:391-454`, `SkyCubeDds.cs:34-82`; reuse `src/IslandEditor.Dds/DdsHeader.cs`.
11. No test covers any DDS decoder — `tests/IslandEditor.Tests` (grep `tests/**/*.cs`: 0 hits for `DdsTexture`,
    `GpuTextureDecode`, `RawDds`); `tools/projects/DdsDecodeCompare --synth` is 90 % of one.

## 7. Reproduction

```
dotnet build src\IslandEditor.Dds\IslandEditor.Dds.csproj -c Debug -p:Platform=x64
DdsReader.exe "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" --out docs\anno1800\readers\DDS-READER.md --oracle <oracle.tsv>
#   --dump <path> (one header + first 128 bytes), --samples <tsv> (smallest file per format), --depth (3D + arrays)

dotnet build tools/projects/ -c Release
tools/projects/DdsChainAudit/bin/Release/net10.0/DdsChainAudit.exe "<game>" %TEMP%\opencode\dds-chain-all.csv
#    -> 160,374 files, 0 unreadable, 0 non-"exact", written <csv>
dotnet build tools/projects/ -c Release
tools/projects/DdsDecodeCompare/bin/Release/net10.0-windows/DdsDecodeCompare.exe "<game>" <list.txt> --csv out.csv
tools/projects/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" x --synth | --bc3audit | --bc1ref
tools/projects/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" "<path>" --srgb
src/IslandEditor.Viewer/bin/Release/net10.0-windows/IslandViewer.exe --dds "<game>" "<path>"
#    then: %LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_*.log (newest)
src/IslandEditor.Viewer/bin/Release/net10.0-windows/IslandViewer.exe "<game>" moderate_3rdparty06_01 \
    --size 64x64 --screenshot %TEMP%\opencode\dds-audit-frame.png
#    then: %LOCALAPPDATA%\IslandEditor\log\runs\<session>\trace.tsv  (count decode-cpu / prop/upload)
```

Artifacts: `%TEMP%\opencode\dds-chain-all.csv` (160,374 rows), `dds-compare2.csv` (233 rows), `dds-synth.csv`,
`dds-bc1ref.csv`.

## C. Corrections

| older claim | newer claim | evidence that decided | dates |
|---|---|---|---|
| `DDS-INVENTORY.md`: `DXT5 +mips` 62 files / 112,730,944 B; `uncompressed 32 bpp` / `8 bpp`; `q`/`t` rows (fourCC read as ASCII) | `DDS-READER.md`: cubes split out (`DXT5 +mips` 59 / 12,066,784 + cube rows), `D3DFORMAT` 113/116 decoded instead of `q`/`t`, uncompressed named from masks (`R8G8B8A8_UNORM`, `L8_UNORM`, `A8_UNORM`, `B8G8R8A8_UNORM`) | same 160,374-file measurement, row-by-row diff (§1.3) — every changed row matched by identical (count, bytes) | 2026-11-07 |
| `DdsFormatTables.Dxgi` names DXGI 16/65 wrongly (earlier reading) | `[16] = R32G32_FLOAT`, `[65] = A8_UNORM`, both reachable: `0x141db94d6` → engine `0x17`, `0x141db9454` → `0x0a`, `0x1451f5920[0x17] = 16`, `[0x0a] = 65` | jump table + table dump (§2.4.2) | 2026-11-08 |
| `DDS-INVENTORY.md:46`: DX10 `BC6H_SF16` decoded by the D3D12 path (`GpuTextureDecode.cs:113`) | false — no BC6H arm in `GpuTextureDecode.cs:116-123`; probe prints `dxgiFormat 96 is not a supported block format`; only `RawDds.cs:45-46` names BC6H, nothing uploads a volume | probe + code read (§6.2) | 2026-11-10 |
| `DDS-INVENTORY.md:42-44` CPU decoder lines `DdsTexture.cs:60-108`, `:73-108`, `:336-379` | `:55-92` (format decision), `:335-356` (uncompressed); claims hold, citations moved | code (§6.1) | 2026-11-10 |
| `DDS-INVENTORY.md:47` `R16G16_FLOAT` upload at `Dx12Viewer.cs:6188-6193` | `Rendering/Dx12Viewer.Textures.cs:123-144` / `:211-266` | code | 2026-11-10 |
| `PropModels.cs:326` "prop diffuse mip chain is a 2x2 box filter" | 279/279 prop uploads on the sampled island used the shipped chain | run trace (§6.4) | 2026-11-10 |
| `DdsTexture.cs:12` "the tint pages ship one mip" (read as a general rule) | true only for tint pages; 90,630 other files ship up to 13 levels | population (§1.2) | 2026-11-10 |
| `src/IslandEditor.Dds` called "the block decoder" | a header-audit CLI not referenced by the viewer; the viewer has four separate parsers | csproj references (§6.1) | 2026-11-10 |
| `READER-DDS.md` §10 "the Viewer does not reference `IslandEditor.Dds`" | still true — and it means the header audit and the viewer parsers are two independent implementations that can drift (fix item 10) | audit §7 | 2026-11-10 |
| RD3D-TEXTURES (Ghidra 12.2, `ghproj_textures`, 2026-11-03) vs AGENT-CODEC (`ghproj_fxo`, 2026-11-07) on the EFormat ↔ DXGI table | no contradiction in the numbers: both give `0x1451f5920` `u32[45]`, BC7 = `0x2b` → 98, BC7_SRGB = `0x2c` → 99; AGENT-CODEC adds the name table `0x145f04a70` and the shared-index proof | two projects, same addresses | 2026-11-03 / 2026-11-07 |
| RD3D-TEXTURES §4.1 / §4.5 DXGI **names**: 71 `BC1_UNORM_SRGB`, 72 `BC2_TYPELESS`, 74 `BC2_UNORM_SRGB`, 75 `BC3_TYPELESS`, 77 `BC3_UNORM_SRGB`, 78 `BC4_TYPELESS`, 80 `BC4_SNORM`, 83 `BC5_SNORM`, 95 `BC6H_SF16`, 96 `BC7_TYPELESS`, 88 `R10G10B10_XR_BIAS_A2_UNORM`, 87 `B8G8R8X8_UNORM`, 85 `B5G5R5A1_UNORM` (so "tint/base = BC1_UNORM_SRGB", "grit = BC5_SNORM", "slush = BC4_SNORM") | names per `dxgiformat.h`, as READER-DDS and AGENT-CODEC give them: 71 `BC1_UNORM`, 72 `BC1_UNORM_SRGB`, 74 `BC2_UNORM`, 75 `BC2_UNORM_SRGB`, 77 `BC3_UNORM`, 78 `BC3_UNORM_SRGB`, 80 `BC4_UNORM`, 83 `BC5_UNORM`, 95 `BC6H_UF16`, 96 `BC6H_SF16`, 88 `B8G8R8X8_UNORM`, 87 `B8G8R8A8_UNORM`, 85 `B5G6R5_UNORM`; the `RF_*` names (`RF_BC1`, `RF_BC4`, `RF_BC5`, `RF_R5G6B5`) agree with the corrected names. Numbers unchanged; tint/base textures are linear BC1 | `RF_*` registrar `0x141eeb3a0` + name table `0x145f04a70` (same index, `FUN_141d4d2a0`) + texconv oracle (§1.4) | 2026-11-03 → 2026-11-07/08 |
| RD3D-TEXTURES §3.7 raw-RGBA fallback "0x40/0x41 → `5`/`0xd`" | `0x41`+32 → `0x06`; `0x40`+32 → `0x05`; `0x40`+24 → `0x0d`; any 8 bpp → `0x0b` | instruction-level READER-DDS §3.2 (`0x141db9601..0x141db9638`) | 2026-11-03 → 2026-11-08 |
| AGENT-CODEC: `0x1451f4040` "table = {2,2,3,3,4}" | `u32[6]` `{2,2,3,3,4,3}` (type 5 cube → TEXTURE2D) | RD3D §4.3 and READER-DDS §1 dumps | 2026-11-07 / 2026-11-08 |
| `..\..\archive\testings\RD3D-TERRAIN-BAKE.md`: techniques 6/8/9/7 compute mip generation, 4/5 height-page compression | 4/5 = height-page **decompress** (`0x141dd3ae0` binds `pDecompressedHeightTex`), 0/1/2 = compress (`0x141dd3640`), 7/10 = normal BC5; whole mapping INFERRED from dispatch sites (FXO not disassembled) | AGENT-CODEC §3.3 | older → 2026-11-07 |
| AGENT-CODEC §2.1/§3.2: `0x141d67d10` = "`CCommandContext12::CreateTexture`" / "`CTexture12::CreateTexture` as a virtual" | `0x141d67d10` is `CTexture12::CreateResource` (vtable slot `+0x80`); it calls `0x141d3f8c0`, which is the function the log string `"rd3d::CCommandContext12::CreateTexture"` names | READER-DDS §1 log-string attribution + RD3D §2.3 vtable slot 16 | 2026-11-07 → 2026-11-08 |

## O. Open

From `READER-DDS.md` §11 (UNKNOWN):
1. **sRGB shader permutation** — whether the engine picks a different shader for the 2 `BC7_UNORM_SRGB` files
   (`DXGI_FORMAT 99`, `0x2c`, `0x141db9599`); the viewer's terrain shader applies `GammaToLinear`
   (`Dx12Viewer.cs:171-173`). Needs the terrain PS `t*` binding and permutation key (shader scope).
2. **The 2 `A8_UNORM` files** — masks say alpha (`A=0x000000FF`), engine builds `R8_UNORM` (`0x0b`); whether the shader
   reads `.a` or `.r` for `coast_waves.dds` is not established.
3. **The 3 `B8G8R8A8` files** — red/blue exchanged vs masks; not verified against a reference image; no shipped document
   states the intended order.
4. **Block-size derivation in `ValidateDesc`** — `0x141db9af0` starts from 32 and halves through 16/8/4 using per-object
   flags `+0x38..+0x3c` and global `DAT_1462bc750 + 0x48`; only the effect is established.
5. **`miscFlags2` semantics** — never read; whether a shipped file carries `DDS_ALPHA_MODE_PREMULTIPLIED` not established.
6. **Non-DDS picture path** `0x141fa3650` — not decompiled (PNG? TGA?); no shipped `.dds` reaches it. (AGENT-CODEC
   classified the related `0x141fa3710` as PNG/PSB.) PNG sniffer: catalogue §6.4.
7. **`dwCaps2` face bits** — engine checks only `0x200` + `arraySize == 6` + square; partial-face cube untested.

From AGENT-CODEC §5 (UNKNOWN):
8. No formal proof of absence of a CPU codec: string search (`bc7/bc6/squish/ispc/bc7enc/dxt/DirectXTex/nvtt/
   compressonator/texconv`) + classification of every function touching `0x20534444`, `0x1451f5920`, `0x1451f2910`,
   `0x1451f2b20`. A table-only decoder with no strings could exist; none found or reachable.
9. `terrain_compress.fx` content — FXO not disassembled; technique mapping inferred; BC5 bit layout of 7/10 unverified.
10. Source of `WriteBC1ImageToDDS` input blocks — `FUN_141dd1de0` not decompiled (shipped BC1 or GPU-produced).
11. Runtime size agreement — payload = Σ subresource sizes of `FUN_141d3fbf0` assumed, not checked at run time
    (the data closure of §1.2 holds for every shipped file).
12. Desc fields `+0x1c`/`+0x20`/`+0x24`/`+0x28` — built from DDS mip/depth and `CTexture12` `this+0x98/+0x9c` at
    `0x141db96xx`; bit meanings partly unproven.
13. EFormat 45 `"NULL"` — ever stored as a real format, or only the registrar's "not found"?
14. DXGI 99 vs 98 for `_SRGB` proven for the DDS path only; material-system override at bind time not checked.

From RD3D-TEXTURES §8 (NOT FOUND):
15. `CStreamedTexture` vtable slot names — 15 slots at `0x1451fa388`; only `[0]`, `[5]` `0x141dcf910`, `[6]` `0x141dcfa00`
    are distinct; the rest `_guard_check_icall` (`0x14004ee00`) or shared stubs `0x14006b010` / `0x141fbefc0`; no tags.
16. Explicit `MakeResident` / `Evict` — strings `"MakeResident"`, `"Evict"`, `"Residency"`, `"StreamingQueue"` absent
    (whole-image `AsciiFind`); residency is the structures of §3.4.
17. A single "8 MiB" (or any) streamed-texture cap — searched; only the staging budgets, the `0x1400000` reserve and the
    `0x12c00000` readback guard in `0x141d5acf0` exist.
18. Normal-map and water texture creation — no site in the texture TUs; `cNormalTexture` / `cNormalPageTex` /
    `cGritBakedNormalTexture` only as bindings in `0x141de6020` (terrain binder).
19. Exhaustive per-DXGI frequency over all `CreateTexture` callers — ~60 callers outside the texture TUs, not attempted.
20. `CTexture12::Create` desc conversion field by field — byte-shuffled in `0x141db9d60`; §2.7 assembled from
    `0x141d67d10`, `0x141db9af0`, `0x141db9090`, which agree; literal copy sequence not re-derived.
21. Names for `0x141dd00d0` / `0x141dceec0` — behaviour known, no tag.

From the 2026-11-10 audit §8 (UNKNOWN):
22. Hardware BC1/BC3 interpolation rule — bound ≤ 6 (≤ 5 LSB vs a second reference) measured, rule not; needed before
    fix item 9.
23. Reachability of the 2 `BC7_UNORM_SRGB` arrays from an island render — not decoded on `moderate_3rdparty06_01`, no
    all-island gate run; `DDS-INVENTORY.md:53` marks "no island material references it" INFERRED.
24. Live-bake vs shipped-bake material path per island (`TerrainMaterialColors.cs` vs `ShippedTerrainBake.cs:543`).
25. Whether an unexercised call site hands `DdsTexture.Decode` a cube or array (13 sites read, none today, nothing
    prevents it).
26. `RawDds` fallback frequency over all 301 islands (map pages: 2 of 48,808 by %4, 16 by level count; one island: 0).
27. **Anno 117** — not measured; re-establish in the 117 exe before use (`docs/anno117/`).

## N. Not carried

| token(s) | reason |
|---|---|
| per-format header dumps (`first 128 bytes` hex rows `0000 … 0070`) of §9 of `DDS-READER.md` | generated listing; the field values are in §1.5, the hex stays in the archived `DDS-READER.md` |
| `data/graphics/effects/damage/damage_interior_floor_diff_4.dds` `data/graphics/effects/noise/perlin_noise.dds` `data/graphics/effects/sky/daytimes/panorama_arctic_noon.dds` `ddspf.dwABitMask` `ddspf.dwBBitMask` `ddspf.dwGBitMask` `"rd3d::CCommandContext12::CreateTexture"` `"rd3d::CTexture12::CreateViews"` `DDS_HEADER.dwFlags` `DDS_HEADER.dwPitchOrLinearSize` `DDS_HEADER.dwSize` `DDS_HEADER_DXT10.arraySize` `DDSCAPS2_CUBEMAP_POSITIVEX` `NEGATIVEX` `R8_*` `src\IslandEditor.Dds\**` `UNK_1451ec120[dimension]` `0x141db94xx..0x141db95xx` `0x14xxxxxxx` `bc7/bc6/squish/ispc/bc7enc/dxt/DirectXTex/nvtt/compressonator/texconv` `CTexture12::CreateTexture` `"CStreamedTexture"` `&PTR_FUN_1451fa388` `*(u32*)(dds+0x10)` `*(u32*)(dds+0x1c)` `*(u32*)(dds+0xc)` `0x1451f2028/0x1451f2100/0x1451f2130` `CommandContext12.cpp:0xd87` `CStreamedTexture::BuildMipChain` `CStreamedTexture::CStreamedTexture` `CStreamedTexture::FindPage(x,y,level)` `CStreamedTexture::GetPageFlags(x,y,level)` `CStreamedTexture::LoadFromFileDB` `CStreamedTexture::OnPageReady` `CStreamedTexture::OnStreamedData` `CStreamedTexture::ParseStream` `CStreamedTexture::RebuildPages` `CStreamedTexture::ReleaseAll` `CStreamedTexture::RequestPage(x,y,level)` `CStreamedTexture::UploadMipLevels` `CStreamedTexture::~CStreamedTexture` `CTexture12::Unlock` `CTextureManager+0x200/+0x208` `CTextureManager::CTextureManager` `CTextureManager::DestroyTexture` `CTextureManager::ReturnToPool` `GetRTV(index)` `GetSRV(index)` `Map(staging)` `std::vector<CTexture*>` `Texture12.cpp:0x397` `this->CreateResource` `~CStreamedTexture` `c0<=c1` `c0≤c1` `data/graphics/effects/sky/skybox_earth2048_0{1,1_night,4}.dds` `docs/anno1800/audit/DDS-INVENTORY.md:42-44` `docs/anno1800/audit/DDS-INVENTORY.md:46` `docs/anno1800/audit/DDS-INVENTORY.md:47` `src/IslandEditor.Viewer/Assets/DdsTexture.cs:12` `src/IslandEditor.Viewer/IslandEditor.Viewer.csproj` `…/maps/…` | spelling variants of names, paths, signatures and citations whose fact is carried under a shorter spelling (class-qualified method names → §3.2 tables; header field names → §1.1/§2.2; file paths → §1.4–§1.6; `DDS-INVENTORY.md:NN` citations → §C; `0x14xxxxxxx` = the VA notation of the projects, §2) |
| `DdsAudit` histogram block (`DX10 BC7_UNORM +mips 87,564 …` with `512..512`-style ranges) of `READER-DDS.md` §7 | duplicate of §1.3 (same rows; ranges printed `a..a`) |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| engine DDS header reader + EFormat ↔ DXGI tables | have | `0x141db9090`, `0x1451f5920`, `0x145f04a70` | DS |
| verbatim block upload (no CPU decode) | have | `0x141d3def2`, `0x141d3e011`, `0x141d3e1b1` | DS |
| viewer: one DDS parser instead of four (BC4_SNORM sign mismatch `RawDds.cs:42` vs `DdsTexture.cs:106-107`) | missing | §6.1, §6.7 | VW |
| viewer: BC2/BC3 `c0 <= c1` branch, sRGB double-linearise (2 files), silent slice reduction, short-input success | missing | §6.6 | VW |
| BC6H upload path in the viewer | missing | §C row 3 | VW |
| `terrain_compress.fx` BC5 layout | open | §O 9 | DS |