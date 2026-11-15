# DDS / texture reader — partial-read audit (2026-11-10)

Scope: every place the viewer turns a shipped `.dds` into pixels, measured against the shipped
population. No `src/` file was modified; two measuring tools were added under `tools/`
(`DdsChainAudit`, `DdsDecodeCompare`).

Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` (Anno 1800). Anno 117 was not
measured (its `.dds` population is not in this install's index).

**The question this audit answers:** does the reader read *all* of what the file holds — every
format, every mip, every cube face, every array slice — and where it does not, does it fail loudly
or return something that merely looks plausible?

---

## 0. Which code is actually the decoder (framing correction)

The task called `src/IslandEditor.Dds` "the block decoder". It is not in the render path:

* `src/IslandEditor.Viewer/IslandEditor.Viewer.csproj` references `IslandEditor.Core`,
  `IslandEditor.Formats`, `IslandEditor.Sequence` — **not** `IslandEditor.Dds`
  (`IslandEditor.Viewer.csproj` ProjectReference lines). There is no `DdsReader.dll` in the viewer
  output.
* `src/IslandEditor.Dds` (`DdsHeader.cs`, `DdsFormatTables.cs`, `Program.cs`) is a header-audit CLI.
  It parses and names a header; it decodes nothing and uploads nothing.
* The shipping decode/upload paths are **four separate parsers** in the viewer:

| path | file | formats it accepts |
|---|---|---|
| CPU block decode → RGBA8 | `src/IslandEditor.Viewer/Assets/DdsTexture.cs` | `DXT1/DXT3/DXT5/ATI1/ATI2/BC4U/BC5U`, DX10 70–84 (BC1…BC5 incl. TYPELESS and SRGB), uncompressed 32/24 bpp by masks |
| GPU block decode → RGBA8 | `src/IslandEditor.Viewer/Assets/GpuTextureDecode.cs` | DX10 only, BC1/BC2/BC3/BC4/BC5/BC7 |
| block upload, **shipped mips** | `src/IslandEditor.Viewer/Assets/RawDds.cs` | DX10 70–84, 94–99; legacy `DXT1/2/3/4/5`, `ATI1/2`, `BC4U/BC5U` |
| bespoke cube / LUT uploads | `Dx12Viewer.Textures.cs` (`TryParseIrradianceCube`, `TryParseBrdf`), `Passes/SkyCubeDds.cs` | fourCC 113, DX10 10/34/96; `DXT5` cube |

That fragmentation is itself a defect class (see §6, item 7): the same bytes get different answers
depending on which path reads them, e.g. `BC4_SNORM` is signed in `RawDds.cs:42` and unsigned in
`DdsTexture.cs:106-107`.

---

## 1. The population — 160,374 of 160,374 files measured

Method: `tools/DdsChainAudit` walks the live `file.db` index (442,067 files, 38 archives), reads each
`.dds` header, computes the mip chain the header **declares** (levels × slices, using the format's
own block/texel size) and compares it with the bytes the archive entry actually holds.

```
file.db v3: 442,067 live files, 38 archives
.dds files: 160,374, 39,222,297,477 bytes, 0 unreadable header(s)
chain status: exact 160,374 / 160,374   (0 truncated, 0 slack, 0 mip0-only, 0 overrun)
```

`sum(chain) + 160,374 × 128 B + 87,602 × 20 B = 39,222,297,477 B` — i.e. **every shipped `.dds`
holds exactly the mip chain its header declares, with no padding and no missing level.** That is
also the closure proof for the slice model below: if `cube = 6` faces, `arraySize`, or `depth` were
wrong, the byte arithmetic could not close on 69 files.

### 1.1 By format, kind and mip count

| shipped format (as the file states it) | files | bytes | mips | kind |
|---|---:|---:|---|---|
| DX10 BC7_UNORM | 87,594 | 28,673,931,176 | 1..13 | 2D 87,594 |
| DXT1 | 72,220 | 10,140,417,528 | 1..13 | 2D 72,220 |
| BC4U | 423 | 151,447,944 | 8..12 | 2D 423 |
| DXT5 | 79 | 113,822,656 | 1..12 | 2D 75, cube 3, volume 1 |
| uncompressed 32 bpp | 25 | 25,297,092 | 1..9 | 2D 25 |
| D3DFORMAT 113 `A16B16G16R16F` | 11 | 21,077,976 | 1..9 | cube 10, 2D 1 |
| uncompressed 8 bpp | 8 | 3,589,677 | 1..11 | 2D 7, volume 1 |
| D3DFORMAT 116 `A32B32G32R32F` | 6 | 67,109,568 | 1..10 | cube 6 |
| DX10 BC6H_SF16 | 2 | 25,166,120 | 1 | volume 2 |
| DX10 BC7_UNORM_SRGB | 2 | 54,856 | 5 | **array 2** |
| DX10 R8G8_UNORM | 2 | 24,872 | 1 | 2D 2 |
| DX10 R16G16_FLOAT | 1 | 349,672 | 9 | 2D 1 |
| DX10 R8G8B8A8_UNORM | 1 | 8,340 | 1 | **array 2** |
| **total** | **160,374** | **39,222,297,477** | | |

Mip-count histogram over the population: `1 mip` 69,744 files, then 2 mips 9, 3 mips 946, 4 mips
3,301, 5 mips 9,266, 6 mips 12,398, 7 mips 16,368, 8 mips 17,343, 9 mips 13,030, 10 mips 10,298,
11 mips 6,409, 12 mips 1,202, 13 mips 60. **90,630 of 160,374 files (56.5 %) ship more than mip 0**,
and those levels are **7,506,158,581 B = 19.1 %** of the shipped DDS bytes.

Only **69,744** files ship a single level, and 69,658 of those are the terrain tint pages
(`DXT1`, 512×512, all under `…/tintmaps/…`) — so "the tint pages ship one mip" (the comment at
`DdsTexture.cs:12`) is true for tint pages and false as a statement about DDS in general.

### 1.2 Cubes, arrays and volumes — all 26 of them, by name

```
cube    16x16    1 mip   D3DFORMAT 113   data/graphics/effects/sky/anno_panorama_diffuse.dds
cube    16x16    1 mip   D3DFORMAT 113   .../sky/daytimes/panorama_{arctic_noon,dawn,noon,night}_diffuse.dds
cube    256x256  9 mips  D3DFORMAT 113   data/graphics/effects/sky/anno_panorama_specular.dds
cube    256x256  9 mips  D3DFORMAT 113   .../sky/daytimes/panorama_{...}_specular.dds
array   128x128  x2  5 mips  DX10 BC7_UNORM_SRGB  data/graphics/effects/damage/damage_interior_diff_0.dds
array    64x64   x2  5 mips  DX10 BC7_UNORM_SRGB  data/graphics/effects/damage/damage_interior_diff_1.dds
array    32x32   x2  1 mip   DX10 R8G8B8A8_UNORM  data/graphics/effects/damage/damage_interior_diff_2.dds
volume  256x256  x16 1 mip   DXT5           data/graphics/effects/environment/rainsplash2_bump.dds
volume   64x64   x64 7 mips  uncompressed   data/graphics/effects/noise/noise_3d.dds
volume  512x512  x48 1 mip   DX10 BC6H_SF16 data/graphics/effects/water/waves_small_xz.dds
volume  512x512  x48 1 mip   DX10 BC6H_SF16 data/graphics/effects/water/waves_small_y.dds
```
(plus the 3 `DXT5` cubes `data/graphics/effects/sky/skybox_earth2048_0{1,1_night,4}.dds`, 2048², 12 mips;
and the 6 `D3DFORMAT 116` panoramas, 256²/512², 1..10 mips.)

Verified header facts for the sample files (`SequenceCore --extract`, offsets 8/12/16/28/80/84/108/112):

```
anno_panorama_diffuse.dds    12416 B  w16 h16   mips 0(→1) caps2 0x0000FE00 pfFlags 0x4 fourCC 0x71
panorama_dawn_specular.dds 4194416 B  w256 h256 mips 9      caps2 0x0000FE00 pfFlags 0x4 fourCC 0x71
damage_interior_diff_0.dds   43796 B  w128 h128 mips 5      caps2 0  dxgi 99 dim 3 misc 0 array 2
```
All 19 cubes are **legacy** cubes (`dwCaps2 & 0x200` plus all six face bits `0xFE00`); no shipped
file is a DX10 cube. All 3 arrays are DX10 2D with `arraySize 2`.

### 1.3 Files where a "block texture" assumption breaks

Exactly **4** block-compressed files have a top level that is not a multiple of 4
(`RawDds.cs:28` refuses those, see §3):

```
data/graphics/buildings/production/mining_05/maps/blanks_1.dds            BC7 230x600   8 mips
data/graphics/buildings/production/mining_05/maps/blanks_2.dds            BC7 115x300   7 mips
data/graphics/ui/3d_objects/expedition_marker/expedition_marker_1.dds     BC7 830x250   8 mips
data/graphics/ui/3d_objects/expedition_marker/expedition_marker_2.dds     BC7 415x125   7 mips
```

---

## 2. Format coverage — decoder by decoder, verified by probe

`IslandViewer --dds <game> <path>` runs the **decode** chain — CPU decoder, then
`GpuTextureDecode.Decode` when the CPU decoder answers `unsupported format`
(`App/Program.FileCommands.cs:118-128`). It does **not** exercise the `RawDds` upload path used by
props (§3a), so a format that these two decoders refuse can still be uploaded elsewhere in the
viewer (the BRDF LUT and the ambient cubes are the two cases below). One file per shipped variant,
2026-11-10:

| shipped format | file probed | result | verdict |
|---|---|---|---|
| DX10 BC7_UNORM 230×600 | `mining_05/maps/blanks_1.dds` | `230x600 BC7_UNorm` | decoded (GPU) |
| DXT1 16² 5 mips | `campaign/.../ruins_grass_mask_4.dds` | `16x16 BC1` | decoded (CPU, mip 0 only) |
| BC4U | `terra/t_stones_02_height_2.dds` | `128x128 BC4` | decoded (CPU, mip 0 only) |
| DXT5 | `…/trees/moderate/maps/tree_moderate_01_diff_4.dds` | `32x32 BC3` | decoded (CPU, mip 0 only) |
| uncompressed 32 bpp | `effects/damage/damage_interior_wall_diff_4.dds` | `8x8 RGBA8` | decoded (CPU, masks honoured) |
| uncompressed 32 bpp (BGR masks) | `effects/environment/rainsplash.dds` | `64x64 RGBA8` | decoded (CPU) — **mask order, not engine order** (`DdsTexture.cs:327-334`) |
| DX10 BC7_UNORM_SRGB **array ×2** | `effects/damage/damage_interior_diff_0.dds` | `128x128 BC7_UNorm_SRgb` | decoded, **slice 1 silently dropped**, sRGB linearised (§4, §5.3) |
| DX10 R8G8B8A8_UNORM **array ×2** | `effects/damage/damage_interior_diff_2.dds` | `NOT FOUND … dxgiFormat 28 is not a supported block format` | **refused, loud** |
| DX10 R16G16_FLOAT 9 mips | `effects/brdf/prefiltered_environment_brdf.dds` | `NOT FOUND … dxgiFormat 34 is not a supported block format` | refused here; uploaded by a **separate** path (`TryParseBrdf`, `Dx12Viewer.Textures.cs:211-266`) |
| DX10 R8G8_UNORM | `effects/smaa/areas.dds` | `NOT FOUND … dxgiFormat 49 is not a supported block format` | refused, loud |
| DX10 BC6H_SF16 **volume** | `effects/water/waves_small_xz.dds` | `NOT FOUND … dxgiFormat 96 is not a supported block format` | **refused, loud** (doc says otherwise — §7) |
| uncompressed 8 bpp | `effects/noise/blue_noise_32_0.dds`, `water/coast_waves.dds` | `NOT FOUND … no DX10 header` | refused by this chain; `blue_noise` has its own R8 reader (`ShippedPost.cs:155-181`), `coast_waves` is a declared omission |
| uncompressed 8 bpp volume | `effects/noise/noise_3d.dds` | `NOT FOUND … no DX10 header` | refused, loud |
| D3DFORMAT 113 (A16B16G16R16F) cube | `effects/sky/anno_panorama_diffuse.dds` | `NOT FOUND … no DX10 header` | refused by this chain; the ambient cube path handles it (`Dx12Viewer.Textures.cs:391-454`) |
| D3DFORMAT 116 (A32B32G32R32F) cube | `…/daytimes/panorama_arctic_noon.dds` | `NOT FOUND … no DX10 header` | refused (unused by the viewer) |
| DXT5 **volume** | `effects/environment/rainsplash2_bump.dds` | `cpu=ok` (256×256 from a 256×256×16 volume) | **slice 0 only, silently** (§5.4) |

### 2.1 Format support matrix (code, not probe)

| format | engine (`0x141db9090`) | `DdsTexture` CPU | `GpuTextureDecode` GPU | `RawDds` upload | shipped files |
|---|---|---|---|---|---|
| BC1 (DXT1 / DXGI 71,72,70) | accept `0x21`/`0x22`; 70 refused | yes (`:76`, `:63`) | yes (8 B blocks) | yes (`:38`,`:52`) | 72,220 |
| BC2 (DXT3 / 74,75,73) | accept; 73 refused | yes (`:77`) | yes (16 B) | yes | 0 |
| BC3 (DXT5 / 77,78,76) | accept; 76 refused | yes (`:78`) | yes | yes | 79 |
| BC4 (81/80/79, `BC4U`,`ATI1`) | accept 80 only | yes, **unsigned only** (`:106`) | 80 yes, 81 yes | yes, 80 + 81 (`:41-42`) | 423 |
| BC5 (84/83/82, `BC5U`,`ATI2`) | accept 83 only | yes, unsigned only (`:109`) | 83 yes | yes, 83 + 84 | 0 |
| BC6H (95/96/94) | accept 95/96 | **no** | **no** — `blockBytes` switch has no BC6H (`:116-123`), error at `:126` | yes (`:45-46`, 16 B) | 2 (25 MB) |
| BC7 (98/99/97) | accept 98/99 | **no** | yes | yes | 87,596 |
| R8G8B8A8 / B8G8R8A8 / B8G8R8X8 (28/87/88 + legacy 32/24 bpp) | accept | yes by masks (`:86-91`, `:335-356`) | no (not a block format) | no | 26 |
| R8_UNORM (61 / 8 bpp) | accept | **no** (falls to `"8bpp"`, `:90`) | no | no | 8 |
| R8G8_UNORM (49) | accept | no | no | no | 2 |
| R16G16_FLOAT (34), R16G16B16A16F (10/113), R32G32B32A32F (2/116) | accept | no | no | no | 18 |
| R32_FLOAT, R32_UINT, depth D16/D24/D32, R11G11B10F, R10G10B10A2, B5G6R5, R24_X8 | **accept** | no | no | no | 0 shipped |
| typeless (39/44/48/53/60/70/73/76/79/82/90/92/94/97) | **refuse** (default `0x141db9642` → 0) | BC1–BC5 typeless **accepted** | BC1/BC4/BC7 typeless **accepted** | BC1–BC7 typeless **accepted** (`:38-47`) | 0 shipped |

Two silent conversions are visible in that table and nowhere logged:

* `DdsTexture.cs:61-69` collapses DXGI 70–84 onto BC1…BC5 *UNORM*, so a `BC4_SNORM` (81) or
  `BC5_SNORM` (84) page is decoded as unsigned — a wrong result that looks like a texture.
* `RawDds.cs:35-49` maps the *TYPELESS* members (79, 82, 94, 97) onto concrete formats although the
  engine refuses a typeless DDS outright (`READER-DDS.md` §3.3). Unreachable in the shipped corpus
  (0 files), reachable by a mod.

---

## 3. Mip handling — where shipped mips survive and where they are thrown away

Three distinct behaviours coexist in one viewer:

**(a) Shipped mips preserved — prop textures.** `Dx12Viewer.PropTextureBudget.cs:50-55` tries
`RawDds.TryParse` first; on success `UploadRawDds` (`:89-119`) creates one `Texture2D` with
`(ushort)raw.Levels` levels and copies **every** level at its own row pitch, and the SRV declares
`MipLevels = raw.Levels`. Verified on a real frame (see 3.1): **279 of 279 prop texture uploads took
this path and zero of them logged a decode.**

**(b) Shipped mips discarded, mip 0 decoded — terrain material pages and tint pages.**
`Terrain/TerrainMaterialColors.cs:321-343` (and `:362`, `:386`, `:398`) decodes the diffuse / normal
/ spec / height page with `DdsTexture.Decode`, i.e. **mip 0 only** (`DdsTexture.cs:12` says so, and
`:94` allocates exactly `width*height*4`). `DdsImage` has no field for a level count
(`DdsTexture.cs:7`), so a caller *cannot* see that levels 1+ existed. The tint atlas does the same
(`Terrain/TintAtlas.cs:318`) — harmless there, because tint pages ship exactly one level (§1.1).

**(c) Mips regenerated by a viewer rule** — `BuildAlbedoMipChain` / `BuildNormalMipChain`
(`Rendering/Dx12Viewer.Terrain.cs:603-650`, `:658-701`), each level a 2×2 box of the level above;
used by `UploadRgbaTexture` (`:1028-1032`), the material bake array, and the **decode fallback
inside the prop path** (`Dx12Viewer.Props.cs:446-453`).

### 3.1 The log line about "prop diffuse mips are a 2x2 box filter" is stale

`src/IslandEditor.Viewer/PropModels.cs:326` prints, unconditionally, on every island:

> `RenderOmission  prop shading: … the prop diffuse mip chain is a 2x2 box filter, not the shipped
> DDS mips (docs/engine/ENGINE-PROP-SHADING.md §7)`

Measurement, `moderate_3rdparty06_01`, 64×64 render (`--size 64x64 --screenshot`, session
`c8ee3e46`), read from `trace.tsv`:

```
prop/upload/ok          279     over 258 distinct .prp descriptors
                                (144 with no <Type>, 63 SimplePBR, 43 Plant, 25 Terrain, 4 Grass)
texture/decode-cpu/ok   148     subject: all under data/graphics/landscape/terrain/… (+ tint/normal pages)
texture/decode-cpu/to-gpu 30    (BC7 material pages → GPU)
texture/decode-gpu/ok    30
decode events whose path is a prop/page under props/ or buildings/maps: 0
```

`DdsTexture.Decode` logs a `texture/decode-cpu` line on **every** call (`DdsTexture.cs:21-24`), and
`GpuTextureDecode.Decode` logs `texture/decode-gpu` (`:92-95`). With 0 such events for the 279 prop
uploads and 0 for any `…/maps/…` path, **every prop texture on this island was uploaded with its
shipped mip chain**. The omission line therefore describes a code path that is now only a fallback.

Where the box filter still runs: `RawDds.TryParse` returns false for (i) uncompressed files, (ii) any
top level whose width or height is not a multiple of 4, (iii) an unrecognised format. Over the
population that is:

```
files under …/maps/ (prop, building, building-material pages): 48,808
  BC7 46,885 · DXT1 1,858 · DXT5 65      → 48,806 pass RawDds (top level is a multiple of 4)
  DXT5 with only 1 shipped level: 16       → box chain adds levels the file does not have (harmless)
  fail the %4 test: 2 (mining_05/maps/blanks_1.dds 230x600, blanks_2.dds 115x300)
prop-ish corpus (…/maps/ + data/graphics/props/…): 48,995 files · 48,979 ship more than one level
(9 of those only two) · 16 ship one
```

So the honest statement is *"2 of 48,808 map pages, and 0 of the 279 textures this island uploaded,
would use the box chain"* — not *"the prop diffuse mip chain is a box filter"*.

### 3.2 What discarding the shipped mips costs on the material page path

Measured over the 2,336 files under `data/graphics/landscape/terrain/` (the exact set the run
decoded): all ship 5..12 levels; **levels 1+ are 25.0 %** of their bytes. Corpus-wide, levels 1+ are
**7.51 GB of 39.22 GB**.

Quality: the regenerated chain is not the shipped chain, and not the engine's own generator either.
The shipped `psGenerateMip` point-samples LOD 0 (`terrain_baking.fx:679-684`, quoted at
`Rendering/Dx12Viewer.Terrain.cs:598-601`); the viewer's box is a deliberate deviation from *both*,
already declared as a viewer rule. It matters only for the live-bake path: the shipped-bake path
(`Rendering/Dx12Viewer.ShippedTerrainBake.cs:543`) also rebuilds a box chain from a **decoded**
image rather than uploading the shipped levels.

Time (from the existing design note `docs/anno1800/engine/ANNO1800-GPU-MIPS-DESIGN.md`, measured on
`colony01_l_04_river_01`, Release): normal 382 ms + height 150 ms + spec 34 ms + diffuse 4 ms ≈
**570 ms per island** spent generating mips that are sitting in the file. This audit did not re-run
that timing.

---

## 4. Cubes, arrays and volumes — who reads all of it

| path | cube | array | volume | mips |
|---|---|---|---|---|
| `Dx12Viewer.Textures.cs:320-389` `UploadCube` (ambient irradiance + prefiltered specular) | **all 6 faces** (`face*mips + mip`), `DepthOrArraySize = 6` (`:327`) | n/a | n/a | **all levels** (SRV `MipLevels = mips`, `:280`) |
| `Passes/SkyCubeDds.cs:88-109` (DXT5 sky boxes) | **all 6 faces**, face-major | n/a | n/a | all levels |
| `Assets/RawDds.cs` (prop block upload) | **ignored** — never reads `dwCaps2`/`miscFlag` | **ignored** — never reads `arraySize` | ignored | all declared levels of the first slice's chain |
| `Assets/DdsTexture.cs` (CPU decode) | **ignored** — never reads offset 112/136/140 | ignored | ignored | **mip 0 only** |
| `Assets/GpuTextureDecode.cs` (GPU decode) | ignored | ignored | ignored | **mip 0 only** (`ResourceDescription.Texture2D(format, w, h, 1, 1)`, `:166`) |

Measured consequence for the two array files (probe, §2): `damage_interior_diff_0.dds` is
`array 2 × 5 mips` with `mips=5`, `arraySize=2`, `dxgi=99` in its header, and the decode returns
**one** `128x128` image with no message. Same for `damage_interior_diff_1.dds`. The `DXT5` volume
`rainsplash2_bump.dds` (`256×256×16`, `dwCaps2 0x00200000`) decodes as a single `256x256` image —
slice 0 of 16, silently.

The shipped ambient cubes are handled correctly and completely: `LoadIrradianceCube`
(`Dx12Viewer.Textures.cs:85-117`) reaches `UploadCube` with the file's own `mips`; the probe of the
sample island confirms the path is live (`shade EnvIrradiance …` lines). One gap in that path:
`TryParseIrradianceCube` (`:391-454`) never checks the file length, and `UploadCube` skips
out-of-range rows instead of failing (`:367` `if (cursor + rowBytes <= source.Length)`), so a
truncated cube would upload partly-uninitialised data with no error. Not reachable today (§1: every
cube chain closes exactly).

`SkyCubeDds.TryReadHeader` (`:34-82`) is the one place with a real length check: it computes
`needed = 128 + Σ(faces × rows × rowBytes)` and refuses a short file. It is also **stricter than the
engine** in one direction: it demands `caps2 & 0xFE00` (all six face bits, `:22`, `:60`) where the
engine only tests `0x200` — a partial-face cube would be refused here and accepted by the engine.
All 19 shipped cubes carry `0xFE00`, so nothing is lost today.

---

## 5. Where the decoder can produce a plausible-looking wrong result

Ranked by (reachable now? × size of the error).

### 5.1 BC2/BC3 colour blocks with `c0 <= c1` — wrong branch, **currently latent**

`DdsTexture.FillColours` (`:286-302`) picks the 3-colour + transparent-black branch whenever
`c0 <= c1`, and `DecodeBc2`/`DecodeBc3` (`:100-101`, `:183-200`) reuse it for their colour block.
BC2/BC3 have **no** 3-colour mode: the hardware always uses the 4-colour table.

Proof, synthetic 8×8 DDS with two `c0>c1` blocks and two `c0<c1` blocks, decoded by
`DdsTexture` and by the hardware (`tools/DdsDecodeCompare --synth`):

```
synth BC2 c0>c1/c0<c1, idx2+idx3   diff 32/64 ( 50.0 %)  channels >1: 64  max 170
synth BC3 c0>c1/c0<c1, idx2+idx3   diff 32/64 ( 50.0 %)  channels >1: 64  max 170
synth BC1 c0>c1/c0<c1, idx2+idx3   diff  0/64 (  0.0 %)  max 0        ← BC1's 3-colour mode is correct
```

(Index-3 texels come out `(0,0,0)` instead of `(c0 + 2·c1)/3` → Δ = 170 on the blue channel.)

Reachability over **all 79 shipped BC3/BC2 files** (`--bc3audit`, 1,360,128 colour blocks of mip 0):

```
blocks with c0 <= c1 : 247,017  (18.16 %)
of those, blocks that use index 2 or 3 : 0   → 0 texels affected
```

So the shipped DXT5 pages order their endpoints or use only the two endpoints in those blocks. The
defect is real but **fires on 0 shipped texels**; it would fire on a re-encoded or modded DXT5 whose
encoder left the endpoints unordered.

### 5.2 BC1/BC3/BC4 rounding deviation vs the hardware — every page, |Δ| ≤ 6

`tools/DdsDecodeCompare` over 233 shipped files (148 `DXT1`, 75 `DXT5`, 10 `BC4U`; legacy files
re-headered as DX10 with the same payload so the hardware decodes the identical blocks):

```
BC1 (148 files)  max channel delta 6; worst pages 44–62 % of texels differing (normal / spec maps)
BC3 ( 75 files)  max channel delta 6; 55–95 % of texels differing on the worst pages
BC4 ( 10 files)  max channel delta 3 (R channel; the CPU decoder's G/B replicate is by design)
```

A second BC1 decoder written straight from the layout (bit-replication endpoint expansion, rounded
1/3 and 2/3 points) still differs from the hardware on up to 5 LSB, so the cause is **not** fully
established — `DdsTexture.Rgb565` (`:372-378`) expands 5/6-bit endpoints with a multiply-and-round
and `FillColours` truncates the interpolation, and the hardware evidently interpolates at higher
precision. Marked INFERRED; the measurement is not.

Impact: ≤ 2.4 % per channel, no visible mis-tint, some banding on smooth gradients. It is a
*quality* deviation, not a wrong-format decode.

### 5.3 sRGB: the decode path linearises, then the consumer linearises again — 2 files

`GpuTextureDecode.cs:114-115` builds the source view from the file's own DXGI value (including
`*_SRGB`) and samples into an `R8G8B8A8_UNORM` target (`:252`), so the hardware performs
sRGB→linear on read and the returned bytes are **linear**. Measured on
`damage_interior_diff_0.dds`, decoding the same blocks as `BC7_UNORM_SRGB` (99) and as `BC7_UNORM`
(98):

```
as BC7_UNorm_SRgb mean (0.0805)   as BC7_UNorm mean (0.2617)   ratio 0.3075
```

Every shipped pixel shader that consumes such a byte array as a colour applies `GammaToLinear`
(`functions.fxh:107-109`, quoted in `SkyShader.cs:91-92`), so the two `BC7_UNORM_SRGB` files would be
converted twice (0.0805 → ~0.004). Reachability: those two files are the damage-effect arrays; the
sampled island run decoded **no** file under `data/graphics/effects/damage/` (0 of 208 decode
events). `README`-level caveat: "not reached on one island" is not "unreachable".

The `RawDds` path takes the opposite decision for the same two files — it uploads them as
`BC7_UNorm` (`:47`, comment `:34`) so the shader's `GammaToLinear` is the only conversion. The two
paths therefore disagree about sRGB, and neither logs it.

### 5.4 Silent slice reduction (cubes, arrays, volumes)

Covered in §4: `DdsTexture`, `GpuTextureDecode` and `RawDds` never look at `dwCaps2`,
`DDS_HEADER_DXT10.miscFlag` or `arraySize`. A cube handed to any of them yields **one face**; an
array yields **slice 0**; a volume yields **depth 0**. No log line, no error — the returned
`DdsImage` is indistinguishable from a genuine 2D page. Proven for the shipped array
(`damage_interior_diff_0`) and the shipped volume (`rainsplash2_bump`).

### 5.5 Truncated or short input → partially filled image, reported as success

Every block decoder returns early when the source runs out and leaves the rest of the RGBA buffer
zero: `DdsTexture.cs:133-136` (BC1), `:154-157` (BC2), `:191-194` (BC3), `:229-232` (BC4/BC5),
`:342-345` (uncompressed). `Decode` then reports the image as decoded (`:120`). `RawDds` does the
same one level up (`:69-72` keeps only complete levels, silently). `UploadCube`/`Upload2D` skip rows
past the end instead of failing (`Textures.cs:367`, `:174`). No shipped file triggers this (§1: all
160,374 chains close exactly), but a corrupt or truncated page renders as a black region rather
than as `NOT FOUND`.

### 5.6 Uncompressed 32-bpp mask order — deliberate divergence, 5 files

`DdsTexture.cs:327-334` and `:350-353` honour the file's channel masks; the engine ignores them and
builds `R8G8B8A8_UNORM` for every 32-bpp file (`0x141db9601..0x141db960b`). Measured over the 25
32-bpp files (`dwRBitMask`/`dwABitMask` read from each header):

```
B8G8R8A8 masks (R=0x00FF0000): rainsplash.dds, particles_foam.dds, particles_spray.dds
A8L8/alpha-only 8-bpp      (A=0x000000FF, pfFlags 0x2): coast_waves.dds, noise.dds
the other 23 x 32-bpp files and 6 x 8-bpp files declare R=0x000000FF (RGBA / luminance order)
```

For the 3 `B8G8R8A8` files the viewer shows the file's intended order and the game shows red/blue
exchanged; for the 2 alpha-only 8-bpp files the game reads alpha as red. Already documented in
`docs/anno1800/readers/READER-DDS.md` §8; the divergence is *deliberate* and *unreported at run
time* — nothing in the log says the viewer is not matching the engine here.

---

## 6. Ranked fix list

Sizes are the measured reach; file:line is the place to change.

1. **`PropModels.cs:326` — the prop-mip omission sentence is false.** 279/279 prop uploads on
   `moderate_3rdparty06_01` kept the shipped chain; only 2 of 48,808 map pages can fall back to the
   box. Reword to name the fallback condition (`RawDds` refuses: uncompressed, top level not a
   multiple of 4, unknown format) or print it only when such a file was actually used. A
   `RenderOmission` that states the opposite of what the run did is worse than no line.
2. **Cube/array/volume must be refused, not reduced** — `DdsTexture.cs:27-121`,
   `GpuTextureDecode.cs:98-148`, `RawDds.cs:16-85`. Read offset 112 (`dwCaps2`) / 128+4
   (`resourceDimension`) / 128+12 (`arraySize`) and return
   `unsupported: cube/array/volume` so the existing loud path (`NOT FOUND …`) fires. No call site
   passes a cube or array today (all 13 `DdsTexture.Decode` sites were read), so the impact is
   latent — but the moment one is resolved through these decoders it becomes one face / one slice
   with no message, which is exactly what the `--dds` probe showed for
   `damage_interior_diff_0.dds` (array 2) and `rainsplash2_bump.dds` (volume 16).
   (`SkyCubeDds.cs:34-82` shows the validation shape already in the tree.)
3. **BC2/BC3 must always use the 4-colour table** — `DdsTexture.cs:286-302` +
   `:100-101`/`:196-200`. Latent today (0 of 247,017 `c0≤c1` blocks use index 2/3), wrong by up to
   170/255 on any re-encoded page. Cheapest correct form: split `FillColours` into a BC1 entry point
   (3-colour branch when `c0<=c1`) and a BC2/BC3 entry point (always 4-colour).
4. **`RawDds` should not accept what the engine refuses** — `RawDds.cs:35-49` maps typeless
   79/82/94/97 onto concrete formats; the engine's DX10 switch has no case for them
   (`READER-DDS.md` §3.3, `0x141db9642`). 0 shipped files; a mod's release build would silently
   change precision. One `switch` arm: refuse 79/82/94/97.
5. **Two decoders disagree about BC4/BC5 signedness** — `DdsTexture.cs:66-67` (79/80/81 → `"BC4"`,
   82/83/84 → `"BC5"`, decoded unsigned at `:106-110`) vs `RawDds.cs:41-44` (81 → `BC4_SNorm`,
   84 → `BC5_SNorm`). 0 shipped files; make `DdsTexture` refuse 81/84 instead of decoding them
   unsigned.
6. **sRGB is decided twice and differently** — `GpuTextureDecode.cs:114-115` (hardware linearises)
   vs `RawDds.cs:34`,`:47` (kept as UNORM). 2 files. Either always decode to UNORM and let the shader
   convert (matching `RawDds`), or keep the SRGB view and have the consumer skip `GammaToLinear`;
   the choice must be stated in one place, per texture, in the log.
7. **Truncation never fails** — `DdsTexture.cs:133-136/154-157/191-194/229-232/342-345`,
   `RawDds.cs:69-72`, `Dx12Viewer.Textures.cs:174`/`:367`. Return `null`/`false` when the payload is
   short, so the existing `NOT FOUND` path reports it. §1 proves no shipped file needs this today,
   which is exactly why it can be made strict now.
8. **`--dds` writes to a log file, not stdout** — `App/Program.cs:57` attaches logging before
   `TryRunFileCommand` (`:58`), and `Program.FileCommands.cs:142` prints through the redirected
   `Console`. Every probe result lands in
   `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<host>_<ts>_<id>.log` and the process exits
   1; from a terminal it looks like a crash with no output. (This audit worked around it by reading
   the newest log file.)
9. **Rounding in the BC1/BC3/BC4 decoders** — `DdsTexture.cs:286-302`, `:262-284`,
   `:372-378`. |Δ| ≤ 6 against the hardware on 233 sampled files. Worth aligning once a reference
   that matches the hardware bit-exactly is found (§5.2, UNKNOWN 2); not urgent.
10. **One header parser, four copies** — `DdsTexture.cs:27-92`, `GpuTextureDecode.cs:98-135`,
    `RawDds.cs:16-85`, `Textures.cs:211-266`/`:391-454`, `SkyCubeDds.cs:34-82` each re-read the same
    offsets with different validation. Items 2–6 are all consequences of that split. A single
    `DdsHeader` reader (the logic in `src/IslandEditor.Dds/DdsHeader.cs`, which already reproduces
    the engine's decision branch for branch) reused by the viewer would collapse them.
11. **No test covers any DDS decoder** — `tests/IslandEditor.Tests` has no reference to
    `DdsTexture`, `GpuTextureDecode` or `RawDds` (grep over `tests/**/*.cs`: 0 hits). Items 3, 4, 6
    are exactly the regressions a 20-line unit test would catch; `tools/DdsDecodeCompare --synth`
    is 90 % of such a test already.

---

## 7. Corrections to existing documents (measured contradictions)

| document | claim | measurement |
|---|---|---|
| `docs/anno1800/audit/DDS-INVENTORY.md:46` | "`DX10 BC6H_SF16` / D3D12 decode (same path) / `GpuTextureDecode.cs:113`" | **False.** The `blockBytes` switch (`GpuTextureDecode.cs:116-123`) has no BC6H arm; the probe prints `dxgiFormat 96 is not a supported block format`. Only `RawDds.cs:45-46` names BC6H, and nothing uploads a volume. |
| `docs/anno1800/audit/DDS-INVENTORY.md:42-44` | CPU decoder at `DdsTexture.cs:60-108`, `:73-108`, `:336-379` | The lines moved: format decision `:55-92`, uncompressed `:335-356`. The claims hold, the citations do not. |
| `docs/anno1800/audit/DDS-INVENTORY.md:47` | `R16G16_FLOAT` (34) "direct upload, no CPU decode — `Dx12Viewer.cs:6188-6193`" | The upload now lives in `Rendering/Dx12Viewer.Textures.cs:123-144`/`:211-266`. |
| `src/IslandEditor.Viewer/PropModels.cs:326` | "the prop diffuse mip chain is a 2x2 box filter, not the shipped DDS mips" | 279/279 prop uploads on the sampled island used the shipped chain (§3.1). |
| `docs/anno1800/readers/READER-DDS.md` §10 | "the Viewer does not reference `IslandEditor.Dds`" | Still true and worth keeping — but it means the header/format audit in `src/IslandEditor.Dds` and the viewer's real parsers are two independent implementations that can drift (item 10). |
| `src/IslandEditor.Viewer/Assets/DdsTexture.cs:12` | "Mip 0 is decoded; the tint pages ship one mip." | First half true, second half true only for tint pages: 90,630 other files ship up to 13 levels (§1.1). |

---

## 8. UNKNOWN

1. **What the hardware BC1/BC3 interpolation actually is.** A bit-replication + rounded-1/3
   reference still differs from the GPU by ≤5 LSB on 233 sampled files, so the exact fixed-point
   rule is not established; only the *bound* (≤6) is measured. Needed before item 9 can be "fixed"
   rather than "changed".
2. **Whether the 2 `BC7_UNORM_SRGB` arrays are reachable from an island render.** They were not
   decoded on `moderate_3rdparty06_01`; no all-island render gate was run for this audit (not a
   renderer change), and `DDS-INVENTORY.md:53` itself marks the "no island material references it"
   claim as INFERRED. Until then the double-`GammaToLinear` is a latent defect with a measured
   magnitude, not a visible one.
3. **Whether the live-bake material path or the shipped-bake path produced the frame on other
   islands.** Both exist (`TerrainMaterialColors.cs` vs `ShippedTerrainBake.cs:543`); this audit
   measured the decode path, not which one runs per island/quality preset.
4. **Whether `DdsTexture.Decode` is ever handed a cube or array by an unexercised call site.** The
   thirteen call sites in `src/IslandEditor.Viewer` were read and none passes one today, but nothing
   in the code *prevents* it (item 2).
5. **The exact `RawDds` fallback frequency over the whole population.** Measured for map pages
   (2 of 48,808 by the `%4` test, 16 by level count) and for one island's 279 uploads (0). Not
   measured across all 301 islands.
6. **Anno 117.** Not measured here; the Anno 1800 rule must be re-established before it is used
   there (`AGENTS.md`, "Never carry a finding between games").

---

## 9. How to reproduce

```
# 1. population + structural validation of every chain (new tool)
dotnet build tools/DdsChainAudit -c Release
tools/DdsChainAudit/bin/Release/net10.0/DdsChainAudit.exe "<game>" %TEMP%\opencode\dds-chain-all.csv
#    -> 160,374 files, 0 unreadable, 0 non-"exact", written <csv>

# 2. CPU decoder vs hardware reference, per file (new tool)
dotnet build tools/DdsDecodeCompare -c Release
tools/DdsDecodeCompare/bin/Release/net10.0-windows/DdsDecodeCompare.exe "<game>" <list.txt> --csv out.csv
tools/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" x --synth      # BC2/BC3 4-colour proof
tools/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" x --bc3audit   # c0<=c1 exposure, all files
tools/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" x --bc1ref     # rounding, second reference
tools/DdsDecodeCompare/.../DdsDecodeCompare.exe "<game>" "<path>" --srgb  # sRGB linearisation proof

# 3. per-format verdict from the real chain (output goes to the log file, see item 8)
src/IslandEditor.Viewer/bin/Release/net10.0-windows/IslandViewer.exe --dds "<game>" "<path>"
#    then: %LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_*.log (newest)

# 4. prop texture path on a real frame
src/IslandEditor.Viewer/bin/Release/net10.0-windows/IslandViewer.exe "<game>" moderate_3rdparty06_01 \
    --size 64x64 --screenshot %TEMP%\opencode\dds-audit-frame.png
#    then: %LOCALAPPDATA%\IslandEditor\log\runs\<session>\trace.tsv  (count decode-cpu / prop/upload)
```

Artifacts from this run: `%TEMP%\opencode\dds-chain-all.csv` (160,374 rows),
`dds-compare2.csv` (233 rows), `dds-synth.csv`, `dds-bc1ref.csv`.
