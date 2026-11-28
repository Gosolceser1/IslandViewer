# Height page proof — raw measurements

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

> **RETRACTED (2026-11-02, later pass).** The "reconstruction formula" proved below is **not** what
> the engine does. `CTerrainIsland::GetHeight` `0x141dd8730` samples an int16 `CoarseHeightMap` at
> `+0x270` with nearest neighbour; the `.ctt` pages are a **GPU mip chain** (`Pages[k].w == w0 >> k`)
> that is uploaded and then freed, and `ScaleFactor`/`QuantBits` feed `cbTerrainCompress`, not a CPU
> reconstruction.
>
> The measurements below are real, but they measure a *fitted approximation*. Keep them only as
> evidence of why the approximation looked convincing. Current spec: `docs\anno1800\island\HEIGHT-PAGE.md`.
> Corrected implementation: `src\IslandEditor.Core\Data\CoarseHeightSampler.cs`.

Commands run from `C:\Users\vadim\Desktop\IslandEditor-Old`.

## 1. `--height-page` on a shipped page

```
dotnet run --project src\IslandEditor.Sequence --no-build -- ^
  --height-page "reference\decoded\moderate_3rdparty06_01\pages\normalmaps\0\0x3.ctt"
```

```
file        reference\decoded\moderate_3rdparty06_01\pages\normalmaps\0\0x3.ctt
container   _CTT + zlib  31,290 B -> 374,861 B
finest      528 x 528 = 278,784 samples
downsampled 66 x 66
  raw int16 30725..31608  world 120.020..123.469
delta 0     528 x 528  ScaleFactor 2048  QuantBits 6  centre 32  step 32
  byte 10..62  contributes -704.0..960.0 raw
delta 1     264 x 264  ScaleFactor 1024  QuantBits 7  centre 64  step 8
  byte 27..119  contributes -296.0..440.0 raw
delta 2     132 x 132  ScaleFactor 512  QuantBits 8  centre 128  step 2
  byte 65..217  contributes -126.0..178.0 raw
reconstructed raw -2080..-7  world -8.125..-0.027  meshRaw 30688..32761
```

`ScaleFactor` is read as a **float** (2048, 1024, 512 — not the integers those bit patterns would
be), and `QuantBits` on level 2 is **absent**, so the engine default 8 applies.

## 2. Delta bytes are zero-mean at `2^(QuantBits-1)`

```
L0: n=278784 mean=32.00 min=10 max=62 ScaleFactor=2048 QuantBits=6
L1: n=69696  mean=64.01 min=27 max=119 ScaleFactor=1024 QuantBits=7
L2: n=17424  mean=128.02 min=65 max=217 ScaleFactor=512  QuantBits=None
```

## 3. Reconstruction vs. the island's `CoarseHeightMap`

Units: the island grid is in **nuggets**; `UnitScale = 1/32` converts nugget → world unit.
`GridWidth` 4096 nuggets, `PageSize` 512 nuggets, `HeightPageBorderTexels` 8, so a page holds
`512 + 16 = 528` samples at **one sample per nugget**, and `CoarseHeightMap` is 257 × 257 over
4096 nuggets = **16 nuggets per coarse cell**. The comparison below is done entirely in nugget
space, so it is independent of `UnitScale`.

Source: cached `rd3d.xml` for `moderate_3rdparty06_01`
(`%LOCALAPPDATA%\Anno Island Editor\cache\native-islands\interpreted\D744B3…D29.zip`).
Coarse map: 257 × 257 int16, range `-2048 … 5077` (1/256 world unit).

Page `(0,3)` reconstructed, then box-averaged over the 16 × 16 fine samples of each coarse cell:

```
compared 1,024 cells
mean absolute difference : 1.20 raw units  (0.0047 world units)
mean signed difference   : -0.10 raw units
```

Alignment sweep over page origins (`x` in −24…8, `y` in 1512…1544 nuggets) picked `(-1, 1535)`
with the same 1.20 mean absolute error; the error is flat across a ±8-nugget window because the
field is smooth, which is why page placement comes from `PageSize` / `HeightPageBorderTexels`
instead.

## 4. Engine code that fixes the format

All decompiled from the full Ghidra project `ghproj` (272,473 functions / 37,889,831
instructions).

| address | recovered as | what it proves |
|---|---|---|
| `0x141dd6890` | `rd3d::CTerrainIsland::SerializeBinary` | default material set is `L"data/config/engine/material_sets/terra_01.xml"`, read into `+0x2b8` via `FileDb_ReadStringField(…, "MaterialSetFileName", …)` |
| `0x141debb60` | height page serializer | `Downsampled` then `Deltas`; `Deltas` length at chunk header `+0x28`, resized with a 48-byte stride |
| `0x141deb370` | one delta element | writes `Data`, then `ScaleFactor` only when `\|scale − 1\| > 2·FLT_EPSILON`, then `QuantBits` |
| `0x141e26e40` | 2D byte-array serializer | `{width:int, height:int, byte[]}`; element count = `width * height` |
| `0x141dd11e0` | `.ctt` loader | `dst16[i] = (uint16)src8[i] << 8`; copies `ScaleFactor` (`+0x28`) and `QuantBits` (`+0x2c`) per level; writes `_CTT` + zlib on save |
| `0x141dd2540` | `.ctt` writer | 3 levels; `ScaleFactor[3]` at `+0x70`, `QuantBits[3]` at `+0x7c` |
| `0x141dd8a00` | coarse height sampler | `heightRaw = (short)(int)(height * 256.0f)`; sample step `0.5`; dims `floor(nodes·NodeSizeWS)·2 + 1` |

Constants read from `.rdata`:

```
14550de70  00 00 80 43  = 256.0f   (raw units per world unit)
14550d700  00 00 00 3f  = 0.5f     (coarse sample step)
14550d868  00 00 80 3f  = 1.0f     (default ScaleFactor)
14550f880  ff ff ff 7f  = 0x7fffffff  (abs mask)
14550d418  00 00 00 34  = 1.1920929e-07f  (FLT_EPSILON)
145202070.. "Spec\0Deltas\0Downsampled\0QuantBits\0ScaleFactor\0512\01024\0"
```

## 5. All three delta levels are named `None`

`HeightMap/Deltas/None/Data/map` returns every level, because all three elements are named
`None`:

```
278,784 (528²) + 69,696 (264²) + 17,424 (132²) = 365,904 B
```

which is exactly what the first decoder attempt reported. The fix pairs
`HeightMap/Deltas/None` nodes with their `HeightMap/Deltas/None/Data` children **by document
order**, not by path.

## 6. Cross-island structure is identical

Sampled 15 pages from 5 islands, all levels:

| island | page | finest | downsampled | SF / QuantBits (finest → coarsest) | reconstructed world |
|---|---|---|---|---|---|
| colony01_m_06 | normalmaps/0/10x16 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 1.934 |
| colony01_m_06 | normalmaps/0/7x12 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 5.199 |
| colony01_m_06 | normalmaps/5/0x0 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 6.820 |
| colony03_a01_01 | normalmaps/0/10x12 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … −128.000 |
| colony03_a01_01 | normalmaps/0/7x11 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 0.484 |
| colony03_a01_01 | normalmaps/5/0x0 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 6.664 |
| colony01_d_06 | normalmaps/0/2x3 | 528² | 66² | 2048/6, 1024/7, 512/8 | −8.000 … −1.984 |
| colony01_d_06 | normalmaps/1/2x1 | 528² | 66² | 2048/6, 1024/7, 512/8 | −8.688 … 1.785 |
| colony01_d_06 | normalmaps/3/0x0 | 528² | 66² | 2048/6, 1024/7, 512/8 | −12.168 … 5.734 |
| colony03_d_02 | normalmaps/2/0x0 | 528² | 66² | 2048/6, 1024/7, 512/8 | −22.285 … 5.703 |
| moderate_3rdparty06_01 | normalmaps/0/0x2 | 528² | 66² | 2048/6, 1024/7, 512/8 | −8.000 … −0.082 |
| moderate_3rdparty06_01 | normalmaps/0/4x6 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 4.168 |
| moderate_3rdparty06_01 | normalmaps/3/0x0 | 528² | 66² | 2048/6, 1024/7, 512/8 | −128.000 … 6.180 |

The pyramid shape and the six quantisation constants are therefore engine constants.

`-128.000` is the clamp floor: `accumulator` below 0 is clamped to raw 0, which is the engine's
void value — the shipped meshes also store `heightRaw = 0` outside the island
(e.g. `colony01_m_06/normalmaps/0/10x16` reconstructs to `meshRaw 0..33263`).
