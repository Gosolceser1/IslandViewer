# READER-FXO — the game's compiled shaders (`data/shaders/cache/*.fxo`)

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **measured from the shipped bytes**. Every statement below is a field or a byte pattern
observed in `maindata`; anything not yet proven from an engine function is labeled **UNKNOWN**.

## 0. Why this matters

The game does **not** compile its shaders at run time from the `.fx` sources. `maindata` ships
**605,409** `.fxo` files under `data/shaders/cache/`, and **55,104 of the 56,832** in the base
cache contain real DXBC bytecode (`DXBC`, `RDEF`, `ISGN`, `OSGN`, `SHEX`, `STAT` chunks).
That means the renderer can bind the game's own compiled shaders instead of a hand-ported HLSL
copy.

Measured on `data/shaders/cache/1322b0ad…_841c580b…_8600c8cb….fxo` (882,408 B):
**56 DXBC blobs**, entry points `vsGhost`, `psGhostDepth`, `psGhostSolid`, `gsGhostLines`,
`psGhostLines`, `psDiffuseHighlight`, `vsConstructionShadow`, …, each in `ps_5_1`/`vs_5_1`.

## 1. Container

A file is a flat list of 4-byte-aligned tagged records. A tag is a little-endian `u32` in the
`0x8000` range; the payload follows immediately.

Two record layouts ship, and they order the last fields differently:

- **DX12 effects** (`DX_VERSION 120`): `0x8007` = `u64 size + u32 size`, then `0x8008` = DXBC blob.
- **DX11 effects** (`DX_VERSION 110`): `0x8007` = the DXBC blob itself, with no `0x8008`.

The reader is therefore **blob-driven**: it walks the `DXBC` magics (size at `+24`, chunk count at
`+28`) and reads the entry-point name backwards from the blob. That is measured, and it is why the
same reader works on both versions.

| tag | payload | meaning |
|---|---|---|
| `0x8001` | NUL-terminated ASCII | a name: an effect define, or a shader entry point |
| `0x8002` | NUL-terminated ASCII or 4 bytes | the value of the define named by the preceding `0x8001` |
| `0x8003` | NUL-terminated ASCII | a profile / annotation string |
| `0x8004` | 16 bytes | four `u32` values (UNKNOWN meaning) |
| `0x8005` | 12 bytes | three `u32` values (UNKNOWN meaning) |
| `0x8006` | 12 bytes | an 8-byte hash plus a `u32` |
| `0x8007` | 12 bytes, or the DXBC blob | bytecode size pair (DX12) / the blob (DX11) |
| `0x8008` | DXBC blob | the compiled shader (DX12 effects) |

The define table comes first, then one record per shader. The first shader record of the sample
starts at file offset `0x548` with:

```
1348: 05 00 00 00 00 00 00 00 01 00 00 00 07 00 00 00
1364: 01 80 00 00 "vsGhost\0" 07 00 00 00
1380: 03 80 00 00 "0.00.00\0" 04 00 00 00
1396: 04 80 00 00 00*16        04 00 00 00
1420: 04 80 00 00 00*16        05 00 00 00
1428: 05 80 00 00 04 00 00 00 00 00 00 00 08 00 00 00
1444: 06 80 00 00 9d d1 39 94 4e 9f ca ca 04 00 00 00
1460: 07 80 00 00 70 30 00 00 00 00 00 00 70 30 00 00
1476: 08 80 00 00 44 58 42 43 …            ("DXBC", 0x3070 = 12,400 B)
```

### Reader

`src/IslandEditor.Formats/Effects/FxoEffect.cs` implements exactly this:
`0x8001` → name, `0x8002` → define value, `0x8008` + `DXBC` → blob (size from the DXBC header at
`+24`, cross-checked against `0x8007`).

Indexing tool: `python tools/fxo/index_fxo.py dir <cache> <out.tsv>` for an extracted tree, or
`python tools/fxo/index_fxo.py scan <maindata> <regex> <out.tsv>` to stream every `.rda` without
extracting.

Locating a shader for the renderer: `SequenceCore --shader-audit <game> <entry...> [--csv <path>]`
uses `FxoCatalog` (cached index under `%TEMP%\IslandEditor\fxo-catalog.tsv`), then prints the
define set and the shader's RDEF bindings through `DxbcShader`.

Measured output for the shipped ocean pass (`psWaterFFT`, `data1.rda`, 38,888 B of bytecode):

```
cbuffer cbCamera             976 B  b0
cbuffer cbPerFrame           752 B  b1
cbuffer cbScattering         112 B  b2
cbuffer cbShadow             416 B  b3
cbuffer cbOceanFFT            80 B  b4
cbuffer cbOceanFFTPerCall    160 B  b5
cbuffer cbPerContext          32 B  b6
cbuffer cbWater               64 B  b7
textures t0..t19: cBlueNoiseTex, cNoiseTex2, cShadowMap, cUndiscoveredMask, cCloudBoxDense,
cCloudBoxSparse, cColorBufferCopy, cDepthBufferCopy, cLargeWaveGradientMap, cNoiseTex3D,
cPerlinNoiseTex, cPhysicalWavesMap0/1, cReflectionColorMap, cReflectionDepthMap, cSkyBoxNight,
cSkyRenderTarget, cSmallWaveGradientMap, cWaterFoamMap, cShadowInformation
samplers s0..s11
```

That table is the contract the viewer has to satisfy to bind the game's own ocean shader instead
of a port. `vsWaterFFT`/`psWaterFFT` ship in **192 variants**; `vsWaterReflection`/`psWaterReflection`
in **96**.

## 3a. The shipped terrain bake

The viewer's owned terrain bake (C# `BakeAlbedo` + `TerrainBakeTargets`) duplicates
`data/shaders/fx/terrain_baking.fx`. The compiled passes ship too:

| entry | shipped variants | binds |
|---|---:|---|
| `psBakeSplat` | 288 | `cbPerFrame` (752 B, b0), `cbTerrainBaking` (256 B, b1), 12 resources |
| `psBakeGritSplat` | 288 | same |
| `psGenerateMip` | 288 | 4 resources, no constant buffer |
| `hsBaking` / `dsBaking` / `vsBaking` | **NOT FOUND** | the tessellated entry points are not in the shipped cache under those names |

So the splat bake can be bound from the shipped bytecode; the tessellated geometry stage cannot and
must be reported as `NOT FOUND` until its shipped entry name is located.

## 2. Naming

`<hash1>_<hash2>_<hash3>.fxo`

- `hash1` is constant (`1322b0adf14ac311be950389d1a13dc9`) in every file observed, across
  `data1.rda` and the ghost-effect set — it is a build/compiler salt, **not** the effect id.
- `hash2` groups files that carry the same entry-point list (one effect/technique family).
- `hash3` varies per define set, so one effect compiles to one `.fxo` per shader-variant.

The exact hash inputs are **UNKNOWN** (a plain MD5 of the `.fx` path does not match). Until the
engine function that writes the name is decompiled, effects are located by **entry point**, not by
hash.

## 3. What this replaces

The viewer previously compiled its own hand-written `Shaders/Terrain.hlsl`, `Prop.hlsl` and
`Post.hlsl`. Those are copies, not the game's code. With this reader the compiled game shaders can
be bound directly; the hand ports then become removable.

## 4. Measured population (base cache, `gameshaders` extraction)

| | |
|---|---:|
| `.fxo` files in `data1.rda` | 56,832 |
| live bytecode | 9,202,344,272 B |
| files with DXBC | 55,104 |
| shader records | 329,472 |
| distinct entry points in the ghost-only extraction | 58 |

**Every later archive carries 0-byte tombstones for the same cache paths**, measured with the
archive directory reader:

| archive | `.fxo` records | 0-byte | live |
|---|---:|---:|---:|
| `data1.rda` | 56,832 | 0 | 56,832 |
| `data19.rda` | 48,288 | 48,288 | 0 |
| `data22.rda` | 50,208 | 50,208 | 0 |
| `data24.rda` | 50,688 | 50,688 | 0 |
| `data33.rda` | 0 | 0 | 0 |

So the compiled shaders are **not** overridden by the patches: the only live copy is the one in
`data1.rda`. That is also why the engine's `file.db` index (which drops the deleted records) still
resolves every `.fxo` to `data1.rda`.

## 5. Remaining unknowns

1. The meaning of tags `0x8004`, `0x8005`, `0x8006` (render-state and hash fields).
2. The hash inputs that name a file, so effect → file is a lookup rather than a scan.
3. Which engine function loads an `.fxo` and creates the pipeline (string `*.fxo` at
   `0x14520bb10`, referenced at `0x141e9b2ae`; the containing function is **not yet decompiled** —
   the project had no analysis, and `decomp` returned `NO FUNCTION`).
4. Whether every shipped `.fxo` is DXBC 5.1 or some are 5.0 (`ps_5_0`/`vs_5_0` appear in the
   metadata of `water_reflection` variants).
