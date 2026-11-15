# DDS reader: every texture the game ships, classified

Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`

Index: file.db v3, 442,067 live files, 38 archives, md5 `4e72cc883480ea26b719089537dd6981`.

`.dds` files: **160,374**, **39,222,297,477 bytes** (36.53 GiB). Unreadable: **0**. Not found: **0**.

Produced by `src\IslandEditor.Dds` (`DdsReader <gameFolder> --out docs\anno1800\readers\DDS-READER.md`), which reads
the first 160 bytes of every `.dds` in the live index through `GameFileDatabase` +
`RdaFileSystem.ReadPrefix`. Nothing is extracted to disk and nothing is cached.

## 1. What the reader reads

The layout is `dds.h`'s `DDS_HEADER` (the 124 bytes after the magic) followed by
`DDS_HEADER_DXT10` when `dwFourCC == 'DX10'`. Offsets are from the start of the file.

| offset | field | read as | used for |
|---:|---|---|---|
| 0 | `dwMagic` | `'DDS '` (0x20534444) | validity: anything else is NOT FOUND |
| 4 | `dwSize` | 124 | validity: anything else is NOT FOUND |
| 8 | `dwFlags` | `DDSD_*` | `DDSD_DEPTH` (0x00800000) makes `dwDepth` meaningful |
| 12 | `dwHeight` | u32 | reported extent |
| 16 | `dwWidth` | u32 | reported extent |
| 20 | `dwPitchOrLinearSize` | u32 | reported, not interpreted (pitch for uncompressed, top-level block bytes for BC) |
| 24 | `dwDepth` | u32 | 1 unless `DDSD_DEPTH` and non-zero |
| 28 | `dwMipMapCount` | u32 | 0 means one surface |
| 76 | `ddspf.dwSize` | 32 | validity: anything else is NOT FOUND |
| 80 | `ddspf.dwFlags` | `DDPF_*` | which of the four format vocabularies applies |
| 84 | `ddspf.dwFourCC` | u32 | `'DX10'`, a FourCC string, or a D3DFORMAT number |
| 88 | `ddspf.dwRGBBitCount` | u32 | total bits per pixel for uncompressed |
| 92 | `ddspf.dwRBitMask` | u32 | channel layout for uncompressed |
| 96 | `ddspf.dwGBitMask` | u32 | channel layout for uncompressed |
| 100 | `ddspf.dwBBitMask` | u32 | channel layout for uncompressed |
| 104 | `ddspf.dwABitMask` | u32 | channel layout for uncompressed |
| 108 | `dwCaps` | `DDSCAPS_*` | reported |
| 112 | `dwCaps2` | `DDSCAPS2_*` | `DDSCAPS2_CUBEMAP` (0x200) marks a legacy cube |
| 128 | `dxgiFormat` | DXGI_FORMAT | only when `dwFourCC == 'DX10'` |
| 132 | `resourceDimension` | D3D10_RESOURCE_DIMENSION | `TEXTURE1D` / `TEXTURE2D` / `TEXTURE3D` |
| 136 | `miscFlag` | u32 | `D3D10_RESOURCE_MISC_TEXTURECUBE` (0x4) marks a DX10 cube |
| 140 | `arraySize` | u32 | 6 for a cube, 6N for a cube array; 0 means 1 |

## 2. Where the format name comes from

The four vocabularies are tried in this order, and the source is recorded with each name.
A name is never guessed from the file size or the block size: when none of the four
vocabularies names the format, the file is reported as **NOT FOUND** with its header bytes.

| order | condition | vocabulary | citation |
|---:|---|---|---|
| 1 | `dwFourCC == 'DX10'` | `DDS_HEADER_DXT10.dxgiFormat` → `DXGI_FORMAT` | `dxgiformat.h` |
| 2 | `dwFourCC != 0` and value ≤ 0xFFFF | `D3DFORMAT` **number** | `d3d9types.h` |
| 3 | `dwFourCC != 0` and value > 0xFFFF | FourCC string | `dds.h`, `D3DFORMAT` FourCC members |
| 4 | `dwFourCC == 0`, `dwRGBBitCount != 0` | channel layout from the masks | `dds.h` |

Rule 2 exists because D3D9-era exporters wrote the numeric `D3DFORMAT` into `dwFourCC`.
The two ranges cannot collide: every `MAKEFOURCC` value is four printable bytes, i.e.
≥ 0x20202020, while `d3d9types.h` defines no member above 199. Without rule 2 the
numeric values decode as the ASCII strings `q`, `t`, … — which is exactly what an earlier
baseline recorded, and why its `q` and `t` rows are not formats.

Rule 4 names the layout in DXGI order: channels sorted by their lowest set bit, so
`A8R8G8B8` (B in the low byte) is reported as `B8G8R8A8_UNORM` and `A8B8G8R8` as
`R8G8B8A8_UNORM`. A non-contiguous mask, or a mask total above `dwRGBBitCount`, is
NOT FOUND rather than a partially correct name.

Cube detection: `dwCaps2 & DDSCAPS2_CUBEMAP` (0x200) for rules 2–4,
`miscFlag & D3D10_RESOURCE_MISC_TEXTURECUBE` (0x4) for rule 1.

FourCC strings this reader accepts, and what they mean:

| fourCC | meaning |
|---|---|
| `ATI1` | BC4 (single channel, 4 bpp) |
| `ATI2` | BC5 (two channels, 8 bpp) |
| `BC4U` | BC4 unsigned (single channel, 4 bpp) |
| `BC5U` | BC5 unsigned (two channels, 8 bpp) |
| `DXT1` | BC1 (4 bpp, 8-byte blocks, optional 1-bit alpha) |
| `DXT2` | BC1 with premultiplied alpha |
| `DXT3` | BC2 (4 bpp, 16-byte blocks, explicit 4-bit alpha) |
| `DXT4` | BC3 with premultiplied alpha |
| `DXT5` | BC3 (4 bpp, 16-byte blocks, interpolated alpha) |
| `GRGB` | D3DFMT_G8R8_G8B8 |
| `MET1` | D3DFMT_MULTI2_ARGB8 |
| `RGBG` | D3DFMT_R8G8_B8G8 |
| `UYVY` | D3DFMT_UYVY (packed 4:2:2 YUV) |
| `YUY2` | D3DFMT_YUY2 (packed 4:2:2 YUV) |

## 3. Result

| format source | files | share |
|---|---:|---:|
| DX10 header → DXGI_FORMAT | 87,602 | 54.62% |
| legacy dwFourCC → FourCC string | 72,722 | 45.35% |
| uncompressed → channel masks | 33 | 0.02% |
| legacy dwFourCC → D3DFORMAT number | 17 | 0.01% |

At a glance:

- **17** distinct format names cover the whole set; `DX10 BC7_UNORM` + `DXT1` alone are 159,814 files (99.65%) and 38,814,348,704 bytes.
- Block-compressed: **160,320** files (99.97%), **39,104,840,280** bytes. Everything else is uncompressed or float.
- Cube maps: **19** files (both `dwCaps2` and DX10 `miscFlag` are read). 3D textures: **4**. Texture arrays: **3**.
- Not found: **0**. Unreadable: **0**.

## 4. Classified formats

One row per distinct format (cube is part of the name), sizes are the stored file sizes.
`depth` is `dwDepth` (a value above 1 is a 3D texture) and `array` is the DX10
`arraySize` (a value above 1 is a texture array; a cube is 6).

| format | files | bytes | width | height | mips | depth | array |
|---|---:|---:|---|---|---|---|---|
| DX10 BC7_UNORM | 87,594 | 28,673,931,176 | 4..12288 | 4..4608 | 1..13 | 1 | 1 |
| DXT1 | 72,220 | 10,140,417,528 | 16..4096 | 16..4096 | 1..13 | 1 | 1 |
| BC4U | 423 | 151,447,944 | 128..2048 | 128..2048 | 8..12 | 1 | 1 |
| DXT5 cube | 3 | 100,664,160 | 2048 | 2048 | 12 | 1 | 1 |
| D3DFORMAT 116 D3DFMT_A32B32G32R32F cube | 6 | 67,109,568 | 256..512 | 256..512 | 1..10 | 1 | 1 |
| DX10 BC6H_SF16 | 2 | 25,166,120 | 512 | 512 | 1 | 48 | 1 |
| uncompressed R8G8B8A8_UNORM | 22 | 23,534,064 | 8..2140 | 8..2048 | 1..7 | 1 | 1 |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F cube | 10 | 21,034,160 | 16..256 | 16..256 | 1..9 | 1 | 1 |
| DXT5 | 76 | 13,158,496 | 32..2048 | 16..1024 | 1..11 | 16 | 1 |
| uncompressed L8_UNORM | 6 | 3,458,349 | 16..1024 | 32..1024 | 1..11 | 64 | 1 |
| uncompressed B8G8R8A8_UNORM | 3 | 1,763,028 | 64..1024 | 64..256 | 1..9 | 1 | 1 |
| DX10 R16G16_FLOAT | 1 | 349,672 | 256 | 256 | 9 | 1 | 1 |
| uncompressed A8_UNORM | 2 | 131,328 | 256 | 256 | 1 | 1 | 1 |
| DX10 BC7_UNORM_SRGB | 2 | 54,856 | 64..128 | 64..128 | 5 | 1 | 2 |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F | 1 | 43,816 | 64 | 64 | 7 | 1 | 1 |
| DX10 R8G8_UNORM | 2 | 24,872 | 32..64 | 128 | 1 | 1 | 1 |
| DX10 R8G8B8A8_UNORM | 1 | 8,340 | 32 | 32 | 1 | 1 | 2 |

3D textures: **4**. Texture arrays (`arraySize > 1`): **3**.

- 3D `data/graphics/effects/environment/rainsplash2_bump.dds` — 256×256×16, 1 mip(s), DXT5
- 3D `data/graphics/effects/noise/noise_3d.dds` — 64×64×64, 7 mip(s), uncompressed L8_UNORM
- 3D `data/graphics/effects/water/waves_small_xz.dds` — 512×512×48, 1 mip(s), DX10 BC6H_SF16
- 3D `data/graphics/effects/water/waves_small_y.dds` — 512×512×48, 1 mip(s), DX10 BC6H_SF16
- array `data/graphics/effects/damage/damage_interior_diff_0.dds` — 128×128×2 slices, 5 mip(s), DX10 BC7_UNORM_SRGB
- array `data/graphics/effects/damage/damage_interior_diff_1.dds` — 64×64×2 slices, 5 mip(s), DX10 BC7_UNORM_SRGB
- array `data/graphics/effects/damage/damage_interior_diff_2.dds` — 32×32×2 slices, 1 mip(s), DX10 R8G8B8A8_UNORM

## 5. Format + mip count, and the diff against the earlier baseline

The baseline grouped by `format + "+mips"/"+1 mip"`, so the same key is used here for a
row-by-row comparison. Counts and bytes must be identical for a row that did not change
name; a row that only changed name is matched by its identical (count, bytes) pair.

Three things change by construction and account for every renamed or split row:
cube maps are now part of the name, `D3DFORMAT` numbers are decoded instead of being read
as ASCII, and uncompressed formats are named from their masks. A row can therefore split
into a 2D row plus a `cube` row without a single file changing.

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
| D3DFORMAT 113 D3DFMT_A16B16G16R16F cube +1 mip | 5 | 62,080 | 16 | 16 | 1 |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F cube +mips | 5 | 20,972,080 | 256 | 256 | 9 |
| D3DFORMAT 116 D3DFMT_A32B32G32R32F cube +1 mip | 4 | 25,166,336 | 256 | 256 | 1 |
| DXT5 cube +mips | 3 | 100,664,160 | 2048 | 2048 | 12 |
| DX10 BC7_UNORM_SRGB +mips | 2 | 54,856 | 64..128 | 64..128 | 5 |
| D3DFORMAT 116 D3DFMT_A32B32G32R32F cube +mips | 2 | 41,943,232 | 256..512 | 256..512 | 9..10 |
| DX10 R8G8_UNORM +1 mip | 2 | 24,872 | 32..64 | 128 | 1 |
| uncompressed A8_UNORM +1 mip | 2 | 131,328 | 256 | 256 | 1 |
| uncompressed B8G8R8A8_UNORM +mips | 2 | 1,746,516 | 256..1024 | 256 | 5..9 |
| DX10 BC6H_SF16 +1 mip | 2 | 25,166,120 | 512 | 512 | 1 |
| DX10 R16G16_FLOAT +mips | 1 | 349,672 | 256 | 256 | 9 |
| DX10 R8G8B8A8_UNORM +1 mip | 1 | 8,340 | 32 | 32 | 1 |
| uncompressed B8G8R8A8_UNORM +1 mip | 1 | 16,512 | 64 | 64 | 1 |
| uncompressed L8_UNORM +1 mip | 1 | 1,152 | 32 | 32 | 1 |
| D3DFORMAT 113 D3DFMT_A16B16G16R16F +mips | 1 | 43,816 | 64 | 64 | 7 |
| uncompressed R8G8B8A8_UNORM +mips | 1 | 22,368,384 | 2048 | 2048 | 7 |

| baseline row | new row | verdict |
|---|---|---|
| `uncompressed 8 bpp +mips` | `uncompressed L8_UNORM +mips` | same files and bytes, name corrected |
| `q +1 mip` | `D3DFORMAT 113 D3DFMT_A16B16G16R16F cube +1 mip` | same files and bytes, name corrected |
| `t +1 mip` | `D3DFORMAT 116 D3DFMT_A32B32G32R32F cube +1 mip` | same files and bytes, name corrected |
| `t +mips` | `D3DFORMAT 116 D3DFMT_A32B32G32R32F cube +mips` | same files and bytes, name corrected |
| `DX10 #34 +mips` | `DX10 R16G16_FLOAT +mips` | same files and bytes, name corrected |
| `DXT5 +mips` | `DXT5 +mips` | count -3, bytes -100664160 |
| `uncompressed 32 bpp +1 mip` | — | gone (22 file(s), 1,182,192 B) |
| `q +mips` | — | gone (6 file(s), 21,015,896 B) |
| `uncompressed 8 bpp +1 mip` | — | gone (3 file(s), 132,480 B) |
| `uncompressed 32 bpp +mips` | — | gone (3 file(s), 24,114,900 B) |
| — | `uncompressed R8G8B8A8_UNORM +1 mip` | new (21 file(s), 1,165,680 B) |
| — | `uncompressed B8G8R8A8_UNORM +1 mip` | new (1 file(s), 16,512 B) |
| — | `uncompressed L8_UNORM +1 mip` | new (1 file(s), 1,152 B) |
| — | `D3DFORMAT 113 D3DFMT_A16B16G16R16F +mips` | new (1 file(s), 43,816 B) |
| — | `D3DFORMAT 113 D3DFMT_A16B16G16R16F cube +mips` | new (5 file(s), 20,972,080 B) |
| — | `DXT5 cube +mips` | new (3 file(s), 100,664,160 B) |
| — | `uncompressed A8_UNORM +1 mip` | new (2 file(s), 131,328 B) |
| — | `uncompressed B8G8R8A8_UNORM +mips` | new (2 file(s), 1,746,516 B) |
| — | `uncompressed R8G8B8A8_UNORM +mips` | new (1 file(s), 22,368,384 B) |

Unchanged rows: **10**. Baseline total 160,374 files / 39,222,297,477 B; this run 160,374 files / 39,222,297,477 B.

## 6. Not found

None. Every `.dds` the game ships is named by one of the four vocabularies above.

## 7. Unreadable

None.

## 8. texconv as the oracle

One file per distinct format was extracted and decoded by the shipped
`tools\RDA-Reader-Tools\texconv.exe` (DirectXTex). The oracle statement is texconv's own
`reading <file> (WxH,mips FORMAT DIM)` line: it is the format DirectXTex chose for the
header, so a disagreement there is a reader bug, not a matter of taste.

```
tools\RdaConsole\bin\x64\Debug\net10.0\RdaConsole.exe read <gameFolder> <path> <outFile>
tools\RDA-Reader-Tools\texconv.exe -nologo -y -ft png --permissive -o <dir> <file>
```

`read` is used because the checked-in `RdaConsole` build predates its `gameindex --out=`
option; it reads the same index entry through the same `RdaFileSystemReader`. A PNG
write that fails with `80070032` (R8G8, R16G16) is a WIC limitation on the *output*
format — the decode had already succeeded, which is what the table records.

| our name | file | texconv reports | agrees | note |
|---|---|---|---|---|
| `DX10 BC7_UNORM` | `default_model_diffuse_0.dds` | `BC7_UNORM` 2D, 4×4, 1 mip | yes | identical name |
| `DXT1` | `ruins_grass_mask_4.dds` | `BC1_UNORM` 2D, 16×16, 5 mips | yes | DXT1 = BC1; the legacy and DX10 vocabularies name the same block format |
| `BC4U` | `p_cracks_03_height_2.dds` | `BC4_UNORM` 2D, 128×128, 8 mips | yes | BC4U = BC4_UNORM |
| `DXT5` | `tree_moderate_01_4.dds` | `BC3_UNORM` 2D, 32×32, 1 mip | yes | DXT5 = BC3 |
| `uncompressed R8G8B8A8_UNORM` | `damage_interior_floor_diff_4.dds` | `R8G8B8A8_UNORM` 2D, 8×8, 1 mip | yes | masks R=0xFF G=0xFF00 B=0xFF0000 A=0xFF000000 |
| `D3DFORMAT 113 D3DFMT_A16B16G16R16F cube` | `anno_panorama_diffuse.dds` | `R16G16B16A16_FLOAT` Cube, 16×16, 6 faces, 1 mip | yes | D3DFMT_A16B16G16R16F = R16G16B16A16_FLOAT; cube from caps2 0x200 |
| `uncompressed L8_UNORM` | `blue_noise_32_0.dds` | `R8_UNORM` 2D, 32×32, 1 mip | yes | DDPF_LUMINANCE with mask 0xFF; DirectXTex normalises legacy luminance to R8_UNORM — same 8-bit layout |
| `D3DFORMAT 116 D3DFMT_A32B32G32R32F cube` | `panorama_arctic_noon.dds` | `R32G32B32A32_FLOAT` Cube, 256×256, 6 faces, 1 mip | yes | D3DFMT_A32B32G32R32F = R32G32B32A32_FLOAT; cube from caps2 0x200 |
| `uncompressed B8G8R8A8_UNORM` | `rainsplash.dds` | `B8G8R8A8_UNORM` 2D, 64×64, 1 mip | yes | the A8R8G8B8 masks derive to exactly the name texconv reports |
| `DXT5 cube` | `skybox_earth2048_01.dds` | `BC3_UNORM` Cube, 2048×2048, 6 faces, 12 mips | yes | legacy DXT5 header with caps2 0x200 |
| `DX10 BC7_UNORM_SRGB` | `damage_interior_diff_1.dds` | `BC7_UNORM_SRGB` 2DArray, 64×64, 2 slices, 5 mips | yes | DX10 arraySize 2 |
| `DX10 R8G8_UNORM` | `areas.dds` | `R8G8_UNORM` 2D, 32×128, 1 mip | yes | decoded; PNG write fails with 80070032 because WIC cannot store 2-channel |
| `uncompressed A8_UNORM` | `coast_waves.dds` | `A8_UNORM` 2D, 256×256, 1 mip | yes | DDPF_ALPHA with mask 0xFF |
| `DX10 BC6H_SF16` | `waves_small_xz.dds` | `BC6H_SF16` 3D, 512×512×48, 1 mip | yes | resourceDimension 4 = TEXTURE3D, dwDepth 48 |
| `DX10 R16G16_FLOAT` | `prefiltered_environment_brdf.dds` | `R16G16_FLOAT` 2D, 256×256, 9 mips | yes | decoded; PNG write fails with 80070032 because WIC cannot store 16-bit float |
| `DX10 R8G8B8A8_UNORM` | `damage_interior_diff_2.dds` | `R8G8B8A8_UNORM` 2DArray, 32×32, 2 slices, 1 mip | yes | DX10 arraySize 2 |
| `D3DFORMAT 113 D3DFMT_A16B16G16R16F` | `perlin_noise.dds` | `R16G16B16A16_FLOAT` 2D, 64×64, 7 mips | yes | the file the baseline reported as format `q` |
| `DXT5 (3D)` | `rainsplash2_bump.dds` | `BC3_UNORM` 3D, 256×256×16, 1 mip | yes | DDSD_DEPTH with dwDepth 16 — a volume texture in a legacy DXT5 header |
| `uncompressed L8_UNORM (3D)` | `noise_3d.dds` | `R8_UNORM` 3D, 64×64×64, 7 mips | yes | DDSD_DEPTH with dwDepth 64 |

## 9. Headers behind the inferred names

Every name in sections 4–5 that did not come straight out of a DX10 or FourCC tag is
an inference, so here is the header it came from: the smallest file of each format that
was resolved through a `D3DFORMAT` number or through the channel masks. Field by field,
then the first 128 bytes.

### D3DFORMAT 116 D3DFMT_A32B32G32R32F cube — 6 file(s), 67,109,568 B

`data/graphics/effects/sky/daytimes/panorama_arctic_noon.dds` (6,291,584 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x00081007
dwHeight        256
dwWidth         256
dwPitchOrLinear 1048576
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00000004
ddspf.dwFourCC  0x00000074  ''
ddspf.dwRGBBits 0
ddspf masks     R=0x00000000 G=0x00000000 B=0x00000000 A=0x00000000
dwCaps          0x00001008
dwCaps2         0x0000FE00  cube=True  volume=False
format          D3DFORMAT 116 D3DFMT_A32B32G32R32F cube   [D3dFormatNumber]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 07 10 08 00 00 01 00 00 
    0010  00 01 00 00 00 00 10 00 00 00 00 00 00 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  04 00 00 00 74 00 00 00 00 00 00 00 00 00 00 00 
    0060  00 00 00 00 00 00 00 00 00 00 00 00 08 10 00 00 
    0070  00 FE 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### uncompressed R8G8B8A8_UNORM — 22 file(s), 23,534,064 B

`data/graphics/effects/damage/damage_interior_floor_diff_4.dds` (384 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x0002100F
dwHeight        8
dwWidth         8
dwPitchOrLinear 32
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00000041
ddspf.dwFourCC  0x00000000  ''
ddspf.dwRGBBits 32
ddspf masks     R=0x000000FF G=0x0000FF00 B=0x00FF0000 A=0xFF000000
dwCaps          0x00001000
dwCaps2         0x00000000  cube=False  volume=False
format          uncompressed R8G8B8A8_UNORM   [BitMasks]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 0F 10 02 00 08 00 00 00 
    0010  08 00 00 00 20 00 00 00 01 00 00 00 01 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  41 00 00 00 00 00 00 00 20 00 00 00 FF 00 00 00 
    0060  00 FF 00 00 00 00 FF 00 00 00 00 FF 00 10 00 00 
    0070  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### D3DFORMAT 113 D3DFMT_A16B16G16R16F cube — 10 file(s), 21,034,160 B

`data/graphics/effects/sky/anno_panorama_diffuse.dds` (12,416 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x00001007
dwHeight        16
dwWidth         16
dwPitchOrLinear 0
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00000004
ddspf.dwFourCC  0x00000071  ''
ddspf.dwRGBBits 0
ddspf masks     R=0x00000000 G=0x00000000 B=0x00000000 A=0x00000000
dwCaps          0x00001008
dwCaps2         0x0000FE00  cube=True  volume=False
format          D3DFORMAT 113 D3DFMT_A16B16G16R16F cube   [D3dFormatNumber]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 07 10 00 00 10 00 00 00 
    0010  10 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  04 00 00 00 71 00 00 00 00 00 00 00 00 00 00 00 
    0060  00 00 00 00 00 00 00 00 00 00 00 00 08 10 00 00 
    0070  00 FE 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### uncompressed L8_UNORM — 6 file(s), 3,458,349 B

`data/graphics/effects/noise/blue_noise_32_0.dds` (1,152 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x0002100F
dwHeight        32
dwWidth         32
dwPitchOrLinear 32
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00020000
ddspf.dwFourCC  0x00000000  ''
ddspf.dwRGBBits 8
ddspf masks     R=0x000000FF G=0x00000000 B=0x00000000 A=0x00000000
dwCaps          0x00001000
dwCaps2         0x00000000  cube=False  volume=False
format          uncompressed L8_UNORM   [BitMasks]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 0F 10 02 00 20 00 00 00 
    0010  20 00 00 00 20 00 00 00 01 00 00 00 01 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  00 00 02 00 00 00 00 00 08 00 00 00 FF 00 00 00 
    0060  00 00 00 00 00 00 00 00 00 00 00 00 00 10 00 00 
    0070  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### uncompressed B8G8R8A8_UNORM — 3 file(s), 1,763,028 B

`data/graphics/effects/environment/rainsplash.dds` (16,512 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x00081007
dwHeight        64
dwWidth         64
dwPitchOrLinear 16384
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00000041
ddspf.dwFourCC  0x00000000  ''
ddspf.dwRGBBits 32
ddspf masks     R=0x00FF0000 G=0x0000FF00 B=0x000000FF A=0xFF000000
dwCaps          0x00001000
dwCaps2         0x00000000  cube=False  volume=False
format          uncompressed B8G8R8A8_UNORM   [BitMasks]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 07 10 08 00 40 00 00 00 
    0010  40 00 00 00 00 40 00 00 00 00 00 00 00 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  41 00 00 00 00 00 00 00 20 00 00 00 00 00 FF 00 
    0060  00 FF 00 00 FF 00 00 00 00 00 00 FF 00 10 00 00 
    0070  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### uncompressed A8_UNORM — 2 file(s), 131,328 B

`data/graphics/effects/water/coast_waves.dds` (65,664 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x00081007
dwHeight        256
dwWidth         256
dwPitchOrLinear 65536
dwDepth         1
dwMipMapCount   1
ddspf.dwFlags   0x00000002
ddspf.dwFourCC  0x00000000  ''
ddspf.dwRGBBits 8
ddspf masks     R=0x00000000 G=0x00000000 B=0x00000000 A=0x000000FF
dwCaps          0x00001000
dwCaps2         0x00000000  cube=False  volume=False
format          uncompressed A8_UNORM   [BitMasks]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 07 10 08 00 00 01 00 00 
    0010  00 01 00 00 00 00 01 00 00 00 00 00 00 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  02 00 00 00 00 00 00 00 08 00 00 00 00 00 00 00 
    0060  00 00 00 00 00 00 00 00 FF 00 00 00 00 10 00 00 
    0070  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### D3DFORMAT 113 D3DFMT_A16B16G16R16F — 1 file(s), 43,816 B

`data/graphics/effects/noise/perlin_noise.dds` (43,816 B)

```
magic           0x20534444 ('DDS ')
dwSize          124
dwFlags         0x00021007
dwHeight        64
dwWidth         64
dwPitchOrLinear 0
dwDepth         1
dwMipMapCount   7
ddspf.dwFlags   0x00000004
ddspf.dwFourCC  0x00000071  ''
ddspf.dwRGBBits 0
ddspf masks     R=0x00000000 G=0x00000000 B=0x00000000 A=0x00000000
dwCaps          0x00401008
dwCaps2         0x00000000  cube=False  volume=False
format          D3DFORMAT 113 D3DFMT_A16B16G16R16F   [D3dFormatNumber]
first 128 bytes:
    0000  44 44 53 20 7C 00 00 00 07 10 02 00 40 00 00 00 
    0010  40 00 00 00 00 00 00 00 00 00 00 00 07 00 00 00 
    0020  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0030  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 
    0040  00 00 00 00 00 00 00 00 00 00 00 00 20 00 00 00 
    0050  04 00 00 00 71 00 00 00 00 00 00 00 00 00 00 00 
    0060  00 00 00 00 00 00 00 00 00 00 00 00 08 10 40 00 
    0070  00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

## 10. Reproducing this

```
dotnet build src\IslandEditor.Dds\IslandEditor.Dds.csproj -c Debug -p:Platform=x64
DdsReader.exe "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" --out docs\anno1800\readers\DDS-READER.md --oracle <oracle.tsv>
```

`--dump <path>` prints one header field by field with the first 128 bytes, which is how
each mapping in section 2 can be checked against the file it came from. `--samples <tsv>`
writes the smallest file per format — the list the oracle run in section 8 used — and
`--oracle <tsv>` is what turns those texconv observations into section 8's table.
`--depth` lists every 3D texture and texture array the index contains.

