# Anno 1800: where the ocean shader constants come from (trace, 2026-11-08)

> **Update 2026-11-24:** these values are now machine-readable instead of transcribed —
> `tools/annore/engine_constants.py` reads them from the exe with a per-value build guard and
> emits JSON (48/48 PASS on the 2026-11-24 exe). See `docs/anno1800/engine/ENGINE-CONSTANTS.md`.
> This trace remains the provenance for every address and formula below.

Game: **Anno 1800**. Project `ghproj_claude_set`. Each row is an address plus the store that proves it.
Status words follow `AGENTS.md`: a value is **confirmed** only when two independent methods agree.
Everything in sections 1-4 was read at one level (decompiled stores, with the literals shown by
`stores` as hex and float). It is **instruction-read, second method pending** (a live read of the
constant buffers is the planned check).

## 1. The simulation object

`water manager + 0x4680` (`DAT_1462bc748`), allocated `0x20220` bytes at `0x141ec261b`, constructed by
`FUN_141d157b0(obj, &a, &b, &c)`. The caller `FUN_141ec2550` (`0x141ec2550`, vtable slot at `0x1452067e0`)
passes literals; the constructor stores the same values at `0x141d157f2..0x141d15868`, then copies its
arguments over them at `0x141d15981..0x141d159bc`.

| float index | byte offset | value | used as |
|---:|---:|---:|---|
| 0 | 0x00 | 4096 | patch scale; `cOceanPatchLength` on the path in section 3 |
| 1 | 0x04 | 0.00390625 | `cDisplacementScale` |
| 2 | 0x08 | 1.4 | `cChoppyScale` |
| 3 | 0x0c | 2.6 | `cPerlinSize` |
| 4 | 0x10 | 0.3 | perlin movement speed |
| 5..7 | 0x14 | 35, 39, 46 | `cPerlinAmplitude` |
| 8..10 | 0x20 | 2, 2.2, 2.6 | `cPerlinGradient` |
| 11..13 | 0x2c | 0.45, 0.23, 1.09 | `cPerlinOctave` |
| 14..18 | 0x38 | 0.33, 250, 1, 1000, 0 | first wave set (`&b`) |
| 19..23 | 0x4c | 0.35, 900, 0.3, 1000, 13 | second wave set (`&c`) |

## 2. `cbOceanFFT`: `FUN_141daaf70` (0x48 bytes from `renderer + 0xa0`)

Reached by `jmp` from `0x141ec54fb`. `renderer` is `DAT_1462bc658`.

| shader field (`constants_water.fxh:28-42`) | store | formula | value with section 1 |
|---|---|---|---:|
| `cPerlinAmplitude` | `+0xa0` | `sim[5..7]` | 35, 39, 46 |
| `cTexelLengthX2` | `+0xac` | `sim[0]/512 + sim[0]/512` | 16 |
| `cPerlinOctave` | `+0xb0` | `sim[11..13]` | 0.45, 0.23, 1.09 |
| `cUVScale` | `+0xbc` | `1 / (sim[1] * sim[0])` | 0.0625 |
| `cPerlinGradient` | `+0xc0` | `sim[8..10]` | 2, 2.2, 2.6 |
| `cPerlinSize` | `+0xcc` | `sim[3]` | 2.6 |
| `cUVOffset` | `+0xd0` | literal `0x3a800000` | 0.0009765625 |
| `cWaveTime` | `+0xd4` | `renderer + 0x40` (clock) | run time |
| `cChoppyScale` | `+0xd8` | `sim[2]` | 1.4 |
| `cGridLen` | `+0xdc` | `512 / sim[0]` | 0.125 |
| `cDisplacementScale` | `+0xe0` | `sim[1]` | 0.00390625 |
| `cWaterInfoDebugMode` | `+0xe4` | `renderer + 0x44` | not traced |

The field names are matched by position against the shipped cbuffer order.

The same function fills a 0x38-byte block from `renderer + 0x58`: `fract(t*0.04)`, `0`, `fract(t*0.04+0.5)`,
`fract(0.4)` and five `pow(manager[0x164..0x178], 2.2)` colours, then two reciprocals. Which cbuffer
that is has not been established.

## 3. `cbHeightMapInit`: `FUN_141d18260`

Stores at `0x141d18343..0x141d18372`, on the one path `stores` printed:
`cOceanPatchLength = sim[0]`, `cWaveAmplitude = sim[0x13] * (float 0x322bcc77)`, `cWaveWindSpeed = sim[0x14]`,
`cWaveWindDamping = sim[0x15]`, `cWaveMinSize = sim[0x16]`, `cWaveSeed = sim[0x17] * 10`.
Field names are by position. The first wave set (index 14..18) is presumably the other layer; the branch that selects
it was not read. **Inferred.**

## 4. `cbOceanFFTPerCall`: `FUN_141d1aa10` (0x9c bytes from `this + 0x88`)

Per cascade entry `c` (stride 0x24; `c[0], c[1]` world xz, `c[2]` size, `c[3]` LOD level):

- `s = c[2] / (settings(0x1462bc5e8)+0xfc >> c[3])`.
- `cMtxOceanLocal` (`+0x88`): the identity at `0x145e64e90` with x and z scaled by `s` and y zeroed.
- `cMtxOceanWorld` (`+0xc8`): identity with translation `(c[0], 0, c[1])`.
- `cUVBase` (`+0x108`): `(c[0], c[1]) / (sim[1]*sim[0]) * sim[3]`.
- `cPerlinMovement` (`+0x110`): `clock * (-1, 0) * sim[4]`.
- `cLocalEye` (`+0x118`): origin through the inverse (`FUN_141fb2000`) of world times the matrix at `DAT_1462bc808 + 0x158`.

Draw: layer 0 `DrawIndexedInstanced`-style `vtbl[0xa8](puVar[1]+2, puVar[2], puVar[0], 0)`; layer 1 `(puVar[4]*3, puVar[5], puVar[3], 0)`.
Cascade entries come from `FUN_141ec76d0` (not yet read).

## 4b. Simulation fields are refreshed from the water manager every frame

`FUN_141ec4e80` (vtable slot at `0x145206808`) compares and copies, setting the dirty flag `sim + 0x68`:

| water manager (`DAT_1462bc748`) | simulation | shader slot (section 3, by position) |
|---|---|---|
| `+0x140` | `+0x4c` (`sim[0x13]`) | `cWaveAmplitude` |
| `+0x144` | `+0x08` (`sim[2]`) | `cChoppyScale` |
| `+0x148` | `+0x50` (`sim[0x14]`) | `cWaveWindSpeed` |
| `+0x14c` | `+0x54` (`sim[0x15]`) | `cWaveWindDamping` |
| `+0x150` (int) | `+0x5c` (`sim[0x17]`) | `cWaveSeed` |
| `DAT_1462bc7c8 + 0x2c, +0x30` | `+0x60` | wind vector (use not read) |

So the constructor's wave values in section 1 are **defaults**. Patch length (`sim[0]`) and `sim[0x16]` are not in this copy.

**INFERRED, writer not found:** the manager block matches the ambient `<Water>` block field for field:
`+0x13c` WindStrength (`CAmbientSettings+0xb2c`), `+0x140` WaveAmplitude, `+0x144` WaveChoppiness, `+0x148` WaveSize, `+0x14c` WindDamping,
`+0x150` WaveSeed, `+0x154` ViewDepth, `+0x158` LightDepth, `+0x15c` Absorption, `+0x160` CausticsIntensity, `+0x164..+0x16c` deep colour,
`+0x170..+0x178` shallow colour. Evidence is the order and the defaults (900 next to the shipped `WaveSize` 800; 0.35 next to 0.25). If it holds,
`WaveSize` feeds `cWaveWindSpeed`, **not** `cOceanPatchLength`, and the patch stays 4096. That contradicts the inference in `ENGINE-WATER.md` section 5.2.

**`cbWater` (0x38 bytes from `renderer + 0x58`, `FUN_141daaf70`), by size and field order against `constants_water.fxh:16-24`:**
`cWaterCausticsOffset` = `fract(t*0.04), fract(0), fract(t*0.04+0.5), fract(0.4)` with `t = *(DAT_1462bc7d0+0x4d60+0x34)/1000`;
`cWaterColorDeep` = `pow(manager[0x164..0x16c], 2.2)`; `cWaterColorShallow` = `pow(manager[0x170..0x178], 2.2)`;
`cWaterInfoCoord` = `1/*(tex+8), 1/*(tex+0xc)` where `tex = *(*(DAT_1462bc740+8)+0x80)`. The fract form is read from `x - floor(x)` assuming `0x144c0af48` is floor (not verified).

Dead ends, so they are not repeated: `FUN_141de8100` writes the same offsets but its object is the terrain bake pass (`RCX = RSI` in `TerrainBakePassExecute`, `0x141de7398`);
`FUN_141e4ddd0` at `0x141e4e8cc..` copies 4x4 matrices.

**The live check that settles it:** read `*(0x1462bc748)+0x13c..+0x178` and `*(*(0x1462bc7d0)+0x4d60)+0x1048+0xb2c..` in one session and compare.

## 5. Not established

1. **The code that writes water manager `+0x13c..+0x178`.** And, before section 4b was found, the direct route: scan of `0x141000000..0x142100000`:
   `movss` (`F3 0F 10`, and `F3 ?? 0F 10` for the `+0xb38` field), `movups`, `lea`, `mov` encodings of
   `+0xb2c`, `+0xb30`, `+0xb34`, `+0xb38` (not every encoding of every field). Hits: `FUN_141c704e0` (adds two ambient sets, `+0xb2c..+0xb6c`),
   `FUN_141c70b20` (XML name to field), `0x141c52174` (a stack variable in `ProcessRenderMessage`, unrelated).
   No consumer was found in the code paths examined. A consumer that reaches the fields through a base pointer into the
   block would not match these patterns, so this is **not** an absence claim.
2. `cWaterQuality`.
3. `FUN_141ec76d0` (the cascade list) and `settings + 0xfc`.
4. Which of the 192 compiled variants of each water shader matches a given settings tier.
5. `WaterInfos`/`WaterFlow` to the four-channel maps; the file bound to `cWaterFoamMap`, `cNoiseTex3D`, `cNoiseTex2`, `cWaterRippleBumpMap`.
6. The two unnamed shaders in the `.fxo` (2,940 B and 2,116 B) are identified as `csOceanGradients` and `csOceanFFTWrapUp` from their bindings only. **Inferred.**
7. `cWaveSeed = sim[0x17] * 10` as printed by `stores`; check the instruction before using it.
