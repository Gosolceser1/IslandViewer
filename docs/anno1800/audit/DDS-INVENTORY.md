# DDS formats actually shipped

> **Superseded by [DDS-READER.md](../readers/DDS-READER.md) (2026-11-07).** Same measurement (160,374 files, 39,222,297,477 B); the linked document is the current prose.

Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`

Index: file.db v3, 442,067 live files, 38 archives.

`.dds` files: **160,374**, **39,222,297,477 bytes**. Unreadable: **0**.

| format | files | bytes | width | height | mips |
|---|---:|---:|---|---|---|
| DX10 BC7_UNORM +mips | 87,564 | 28,652,383,744 | 4..12288 | 4..4608 | 3..13 |
| DXT1 +1 mip | 69,658 | 9,139,129,600 | 512..512 | 512..512 | 1 |
| DXT1 +mips | 2,562 | 1,001,287,928 | 16..4096 | 16..4096 | 5..13 |
| BC4U +mips | 423 | 151,447,944 | 128..2048 | 128..2048 | 8..12 |
| DXT5 +mips | 62 | 112,730,944 | 32..2048 | 16..2048 | 2..12 |
| DX10 BC7_UNORM +1 mip | 30 | 21,547,432 | 4..2048 | 4..2048 | 1 |
| uncompressed 32 bpp +1 mip | 22 | 1,182,192 | 8..2140 | 8..128 | 1 |
| DXT5 +1 mip | 17 | 1,091,712 | 32..256 | 32..256 | 1 |
| q +mips | 6 | 21,015,896 | 64..256 | 64..256 | 7..9 |
| uncompressed 8 bpp +mips | 5 | 3,457,197 | 16..1024 | 64..1024 | 7..11 |
| q +1 mip | 5 | 62,080 | 16..16 | 16..16 | 1 |
| t +1 mip | 4 | 25,166,336 | 256..256 | 256..256 | 1 |
| uncompressed 8 bpp +1 mip | 3 | 132,480 | 32..256 | 32..256 | 1 |
| uncompressed 32 bpp +mips | 3 | 24,114,900 | 256..2048 | 256..2048 | 5..9 |
| DX10 BC7_UNORM_SRGB +mips | 2 | 54,856 | 64..128 | 64..128 | 5 |
| t +mips | 2 | 41,943,232 | 256..512 | 256..512 | 9..10 |
| DX10 R8G8_UNORM +1 mip | 2 | 24,872 | 32..64 | 128..128 | 1 |
| DX10 BC6H_SF16 +1 mip | 2 | 25,166,120 | 512..512 | 512..512 | 1 |
| DX10 #34 +mips | 1 | 349,672 | 256..256 | 256..256 | 9 |
| DX10 R8G8B8A8_UNORM +1 mip | 1 | 8,340 | 32..32 | 32..32 | 1 |

## Which reader handles each shipped format

The audit reads headers only; it does not decode. This table states which viewer code path
decodes each shipped format, so a format that ships but has no decoder is visible as a gap
instead of being discovered as a black texture.

| shipped format | decoder | evidence |
|---|---|---|
| `DXT1` / `DXT5` / `BC4U` / `ATI1` / `ATI2` / `BC5U` | CPU block decoder | `src/IslandEditor.Viewer/Assets/DdsTexture.cs:60-108` |
| `DX10 BC1/BC2/BC3/BC4/BC5` (DXGI 70-84) | CPU block decoder | `DdsTexture.cs:47-58` |
| uncompressed 24/32 bpp | CPU mask decoder | `DdsTexture.cs:73-108`, `:336-379` |
| `DX10 BC7_UNORM` / `BC7_UNORM_SRGB` | D3D12 decode of the BC7 blocks into RGBA | `src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs:17-28`, `:113` |
| `DX10 BC6H_SF16` | D3D12 decode (same path) | `GpuTextureDecode.cs:113`, `Dx12Viewer.cs:6383` |
| `DX10 R16G16_FLOAT` (DXGI 34) - the BRDF LUT | direct upload, no CPU decode | `Dx12Viewer.cs:6188-6193` |
| uncompressed 8 bpp R8 - `blue_noise_32_0.dds` | dedicated R8 reader | `src/IslandEditor.Viewer/Environment/ShippedPost.cs:143-175` |
| uncompressed 8 bpp - water wave pages | not sampled; declared omission | `src/IslandEditor.Viewer/Environment/Water.cs:136` |
| `DX10 BC6H_SF16` - `waves_small_xz/y.dds` | not sampled; declared omission | `Water.cs:136` |
| `q` / `t` fourCC - sky panoramas | not used; the sky is `sky.fx` scattering | `Dx12Viewer.cs:809-857` (no panorama texture path) |
| `DX10 R8G8_UNORM` - SMAA `areas.dds` / `areas2x.dds` | not used by the viewer AA | no `smaa/areas` reference in `src/IslandEditor.Viewer` |
| `DX10 R8G8B8A8_UNORM` - `damage_interior_diff_2.dds` | no island material set references it | INFERRED from the path: it is a damage effect page, not an island material; confirmed by the all-island material run when it completes |

### Files with a non-standard fourCC or format

`DdsAudit --odd` lists all 17 of them:

```
DX10 #34 (R16G16_FLOAT)  data/graphics/effects/brdf/prefiltered_environment_brdf.dds
q                        data/graphics/effects/noise/perlin_noise.dds
q                        data/graphics/effects/sky/anno_panorama_diffuse.dds
q                        data/graphics/effects/sky/anno_panorama_specular.dds
q                        data/graphics/effects/sky/daytimes/panorama_*_diffuse.dds   (5)
q                        data/graphics/effects/sky/daytimes/panorama_*_specular.dds  (5)
t                        data/graphics/effects/sky/anno_panorama.dds
t                        data/graphics/effects/sky/anno_panorama_large_with_sun.dds
t                        data/graphics/effects/sky/daytimes/panorama_{arctic_noon,dawn,night,noon}.dds
```

`q` and `t` are Anno's own fourCCs for the sky panorama pair (colour and prefiltered specular);
no island material, tint page or prop `.cfg` references them.

### Uncompressed 8-bpp files (all 8)

```
data/graphics/effects/environment/rainstreak.dds      16x526
data/graphics/effects/noise/blue_noise_32_0.dds       32x32    <- read by ShippedPost
data/graphics/effects/noise/noise_3d.dds              64x64
data/graphics/effects/water/coast_waves.dds           256x256
data/graphics/effects/water/noise.dds                 256x256
data/graphics/effects/water/waves_001_0.dds           512x512
data/graphics/effects/water/waves_002_0.dds           1024x1024
data/graphics/effects/water/waves_003_0.dds           1024x1024
```

### Per-island page inventory

`%TEMP%\opencode\island-page-inventory.csv` lists, for all **301** island folders, the shipped
`tintmaps/<level>/*.dds`, `meshes/<level>/*.tmc` and `normalmaps/<level>/*.dds` counts read from
the live `file.db` index. No island ships zero tint pages and no island ships zero mesh pages,
so a render that reports "no tint page resolved" is a viewer defect, not an empty island.
