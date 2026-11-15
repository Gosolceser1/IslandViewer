# Height data — what the engine actually does

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Status: **corrected against the decompiled engine.** An earlier version of this note described a
"delta pyramid" reconstruction formula. That formula was fitted to shipped data, not recovered, and
**the engine does not do it**. This file now records what the code at the recovered addresses does.

## Three separate height stores

| store | where | format | used for |
|---|---|---|---|
| `CoarseHeightMap` | `rd3d.data Terrain/CoarseHeightMap`; in memory at `CTerrainIsland+0x270` | int16, `(cells·NodeSizeWS)·2+1` per axis → 257 × 257 | the **only** CPU height sampler |
| height pages `.ctt` | `normalmaps/<level>/<x>x<y>.ctt` | FileDB document: `Downsampled` + 3 `Deltas` mip levels | GPU only — uploaded as a texture, then freed |
| mesh `.tmc` | `meshes/<lod>/<x>x<y>.tmc` | 16-byte vertices, `heightRaw` uint16 | rendered geometry |

They are not interchangeable, and the mesh is not generated from the `.ctt` pages.

## `CTerrainIsland::GetHeight` — `0x141dd8730`

The only CPU height sampler in the terrain module. Verbatim behaviour:

```c
int    w    = *(int  *)(this + 0x270);
int    h    = *(int  *)(this + 0x274);
short *data = *(short**)(this + 0x280);
if (data == 0) return DAT_14550e26c;              // -12.0f

int ix = (int)(2.0f * x + 0.5f);                  // DAT_14550d700 == 0.5f
int iy = (int)(2.0f * y + 0.5f);
ix = clamp(ix, 0, w - 1);
iy = clamp(iy, 0, h - 1);
return (float)data[w * iy + ix] * (1.0f/256.0f);  // DAT_14550d480 == 0x3b800000
```

* **Nearest neighbour.** One load, no interpolation.
* **2 samples per world unit**, `x`/`y` in world units.
* **1/256 world units per raw step**, signed int16.
* **Missing map returns −12.0f**, not 0.

### `CTerrainIsland::GetHeightEx` — `0x141dd87c0` (bilinear)

The decompiler loses this one (it shows two bare `FUN_144c0af48()` calls). Reading the
disassembly recovers it: `FUN_144c0af48` is `floorf`, and the body is standard bilinear sampling of
the **same** map.

```
XMM7 = 2x ; XMM6 = 2y
ix = (int)2x ; iy = (int)2y
fx = 2x - floorf(2x) ; fy = 2y - floorf(2y)
A,B,C,D = data[clamp(iy..iy+1)*w + clamp(ix..ix+1)]   // per-corner clamps
return (A*(1-fx)*fy + B*(1-fx)*(1-fy) + C*(1-fy)*fx + D*fy*fx) * (1/256)
```

Port: `CoarseHeightSampler.GetHeightBilinear`. Verified against the shipped meshes — bilinear
agrees better than nearest on every LOD (all-LOD mean 31.08 vs 41.37 raw units), which is what you
would expect if the mesh is generated from a bilinearly sampled field.

Port: `src/IslandEditor.Core/Data/CoarseHeightSampler.cs`.
Verified by `--height-mesh <game> <island>`, which runs exact assertions (no tolerance) against the
decompiled arithmetic, including a truncation probe on a column where two adjacent samples differ:

```
heightmap   257 x 257  engine size formula gives 257  MATCH
  ok    missing map returns -12.0f         actual -12          expected -12
  ok    scale is 1/256                     actual 0.00390625   expected 0.00390625
  ok    2 texels per world unit            actual 2            expected 2
  ok    map size = cells*NodeSizeWS*2+1    actual 257          expected 257
  ok    (0,0) -> texel 0                   actual -2048        expected -2048
  ok    (127.9,127.9) -> last texel        actual -2048        expected -2048
  ok    x=18 -> texel 36                   actual -2048        expected -2048
  ok    x=18.5 -> texel 37                 actual -2047        expected -2047
PASS
```

The map size check independently confirms `+0x270` is the `CoarseHeightMap`: the recovered
`SerializeBinary` formula `(int)(cells · NodeSizeWS) · 2 + 1` gives 257, and the shipped map is
257 × 257. `SerializeBinary` `0x141dd6890` also writes exactly this tag through `0x141e13680`.

## Height pages `.ctt` — GPU mip chain, not a delta pyramid

Container: `_CTT` + `uint32` uncompressed size + zlib → FileDB document.

```xml
<Content><HeightMap>
  <Downsampled><width>66</width><height>66</height><map>…</map></Downsampled>
  <Deltas>
    <None><Data><width>528</width><height>528</height><map>…</map></Data>
          <ScaleFactor>2048</ScaleFactor><QuantBits>6</QuantBits></None>
    <None>… 264 × 264 …</None>
    <None>… 132 × 132 …</None>
  </Deltas>
</HeightMap></Content>
```

* `CHeightPage::DeserializeCTT` `0x141dd11e0` builds the in-memory pages with
  `Pages[k].data[i] = (uint16)delta[k].map[i] << 8`.
* **`Pages[k].w == w0 >> k`** — page *k* is **mip level *k***, not a delta to be added to its
  parent. The sizes 528 → 264 → 132 → 66 are one mip chain.
* `CHeightPage::UploadPages` `0x141dd41c0` copies each level into a D3D12 upload texture with
  `CopyTextureSubresource(tex, cell, k, 0, …)`, `2·(w0>>k)` bytes per row — a raw 16-bit texel copy.
* `CHeightPage::Materialize` `0x141dd1b30` **frees every page buffer and empties the vector**
  immediately after the upload. No CPU copy of the pages survives.
* `ScaleFactor[3]` (`+0x70`) and `QuantBits[3]` (`+0x7c`) are read **only** by
  `CHeightPage::CompressPages` `0x141dd3ae0`, which writes them into `cbTerrainCompress`
  (`+0x80/0x90/0xa0` = ScaleFactor, `+0xb0/0xc0/0xd0` = QuantBits) for GPU techniques 4/5.

So `ScaleFactor` / `QuantBits` are GPU compression parameters, **not** coefficients of a CPU
reconstruction.

## Retraction

The previous version of this file claimed:

```
fine_raw = -32768 + upsample(Downsampled) + Σ (delta_byte - 2^(QuantBits-1)) * ScaleFactor / 2^QuantBits
```

That expression was fitted so that page `(0,3)` matched `CoarseHeightMap` to ~2 raw units. It is a
plausible approximation of a smooth field, but no recovered function performs it. The terrain
agent's evidence against it:

1. The only CPU sampler (`0x141dd8730`) reads the int16 map at `+0x270`, not the pages.
2. The pages have exactly three readers: the loader, the writer, and the uploader.
3. The page buffers are freed right after upload.
4. A full-image scan for `mov r32,[reg+0x7c]` / `movss xmm,[reg+0x70]` in the terrain module finds
   zero hits other than the compress node.

The formula is therefore **withdrawn**. `HeightPageTerrain` keeps the mip-chain decode (useful for
structure checks and for re-serializing a page) but must not be used as a height source.

## What the mesh agrees with

Mesh `heightRaw` is uint16 with `world = heightRaw/256 − 128`, so `heightRaw − 32768` is the same
raw int16 the coarse map stores.

Measured on `moderate_3rdparty06_01`, all LODs (67,833 vertices):

| LOD | vertices | mean abs delta (nearest) | max | within 1 raw |
|---:|---:|---:|---:|---:|
| 2 | 30,554 | 25.94 | 553 | 27.05 % |
| 3 | 14,541 | 38.34 | 553 | 22.57 % |
| 4 | 9,100 | 49.95 | 553 | 18.55 % |
| 5 | 7,177 | 58.62 | 553 | 16.36 % |
| 6 | 4,409 | 87.47 | 839 | 12.13 % |
| 7 | 2,052 | 95.06 | 1,331 | 9.50 % |

Nearest-neighbour sampling of the coarse map gives mean 25.94 raw on LOD 2; bilinear gives 18.79
(p99 56 vs 134). So the mesh is generated from a **finer field** and the coarse map is a
2-samples-per-unit downsample of it. Exact equality is therefore not expected, and the check does
not assert a tolerance it cannot justify — it asserts the sampler arithmetic and reports the
agreement as information.

## Open

* The producer of `island+0x270` is `CTerrainIsland::SetHeightmapBlock` `0x141dd9320`, which is
  virtual with no resolved caller; the `.ctt` path never writes it. So the fine field that
  generates the mesh is not recoverable from the shipped documents yet.
* `GetHeightEx` `0x141dd87c0` arithmetic is not recovered (Ghidra lost the float expression).
* `WaterInfos` / `WaterFlow` are written only by the island data serializer `0x141dbeeb0`; no
  terrain function reads them.
