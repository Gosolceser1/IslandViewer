# Anno 1800 — `cbPerFrame` fill (`0x141e678a0`) mapped onto the shipped layout

Game: Anno 1800. Date: 2026-11-08. Input: Binary Ninja pseudo-C of `0x141e678a0`, `0x141fc95f0`,
`0x141c6f9d0`, `0x141d57630` supplied by the user; shipped `include/constants.fxh:78-207`.

**Status of this document.** The block starts at `arg1+0x60` (`141e678d4`) and is uploaded with size
`0x2ec` (`141e68680`). The field map below rests on two independent sources: the store offsets in the
code and the field order in the shipped `cbuffer`. They agree on every row checked. The *formulas* are
confirmed at instruction level from the disassembly of `141e678a0..141e688d3` (§0); the callees named in §4 remain open.

**Resolved by §0, kept for the record:** in the pseudo-C the decompiler lost the base register on most reads, so `*(0x4d60)`
means "some base + 0x4d60". The same small offset (`0x138`, `0x13c`, `0x144`) is read from different
objects. **A source offset below does not identify its object** until the instruction is read.
The variable list of the same decompile names no register for these bases and the call at `141e67977`
reads as `(*(*(uint64_t*)0 + 0x58))(0, ...)`, so the base was folded to the constant 0. INFERRED: these
are global pointers Binary Ninja treats as zero-initialised constants; `RUNTIME-CAPTURE.md:166-167`
records `DAT_1462bc5e8` (`CEngineSettings`) and `DAT_1462bc5f8` for this function.

## 0. Source objects (disassembly)

Each base is a global pointer loaded by `mov reg, [rel …]`; the static file value is 0, which is why
the pseudo-C folded it. Object names are INFERRED from the fields read; the addresses are not.

| global | loaded at | fields read → `cbPerFrame` | reads as |
|---|---|---|---|
| `0x1462bc798` (`rbx`) | `141e680dd` | `+0xb0…+0xf4` light directions and colours, `+0xf8…+0x128` environment matrix, `+0x13c` spec cube log2, `+0x140…+0x14c` exposure and tone map, `+0x150/+0x154` glow, `+0x70` SSR state | light and post state |
| `0x1462bc7d0` (`r8`) | `141e6798d` | `+0x4d68` `cTimeOfDay`, `+0x4d78` `cDayNight`, `+0x4d88`/`+0x4dc8` sky matrices, `+0x4e08` cloud density, `+0x4d60` pointer | session clock |
| `[0x1462bc7d0+0x4d60]` | `141e679a0` | `+0x48` `cTimer`, `+0x3c` frame ms, `+0x7ac…+0x7b4` AO, `+0xba0/+0xba4` wetness and rain, `+0x7b8…+0x7e0`, `+0x4d28/+0x4d2c` | ambient state |
| `0x1462d7748` (`rsi`) | `141e678c9` | `+0x388` render-target override, `+0x3c8` crop, `+0x3d8` `cRealTimer`, `+0x3e8` frame counter, `+0x306/+0x308/+0x310` flags | frame state |
| `0x1462bc5e0` | `141e6835c` | `+0x34` gamma input, vtable `+0x58` back-buffer size | device |
| `0x1462bc5e8` (`r9`) | `141e67d36` | `+0x124`, `+0x194`, `+0x195` | engine settings |
| `0x1462bc780` | `141e683a0` | `+0x328` mip-bias strength | |
| `0x1462bc758` | `141e68416` | `+0x138` `cTerrainSize`, `+0x148` `cTintUVScale`, `+0x150…+0x174` grass, grit, cliff, slush | terrain scene |
| `0x1462bc748` | `141e684d1` | `+0x14` `cPhysicalWaves`, `+0x24…+0x30` absorption, caustics, depths | water |
| `0x1462bc7c8` (`rdx`) | `141e67f91` | `+0x28` wind strength, `+0x2c/+0x30` direction, `+0x14`, `+0xc` weather | wind and weather |
| `0x1462bc708` | `141e67e10` | `+0xa8` probe texture, `+0x130` flags, `+0x134…+0x13c` LSAO and GI | probe grid |
| `0x1462bc6e8` | `141e68509` | `+0x11c` display mode, `+0x120…+0x13c` overrides, `+0x140`, `+0x141` filmic, `+0x144/+0x148` | debug overrides |
| `0x1462bc740` | `141e68121` | `[+8]+0xb8`: `+0x18` undiscovered height, `+8/+0xc/+0x10` colour `pow(x, 2.2) * 4` | undiscovered |

Instruction evidence for the constants: `0x14550d868` 1.0 (`141e67997`), `0x14550d614` and `0x14550d700`
for §2, `0x14550dbec` the ×4 (`141e67d2d`), `0x14550da78` 2.2 (`141e680f7`), `0x14550da48` the base of
§4 (`141e683b4`), `0x14550d460` the ms scale and `0x14550df94` the wind wrap (§5).

`cFilmicToneMapEnabled` is read from the same object as `cLightingDisplayMode` and the
`cOverride*` values, so it is a debug-override flag rather than an ambient field (INFERRED).

## 1. Field map

| `cbPerFrame` | field (`constants.fxh`) | store | source / formula |
|---|---|---|---|
| `+0x00` | `cTimer` | `141e679ad` | `[ptr+0x48]`, `ptr = [base+0x4d60]` |
| `+0x20` | `cTimeOfDay` | `141e67b19` | `[base+0x4d68]` |
| `+0x30` | `cDayNight` | `141e67b25` | `[base+0x4d78]` |
| `+0x40` / `+0x80` | `cMtxSkyRotDay` / `Night` | `141e67bb7…`, `141e67c9a…` | `[base+0x4d88…]`, `[base+0x4dc8…]`, stored transposed |
| `+0xc0` | `cSkyCloudDensity` | `141e67d61` | `[base+0x4e08]` |
| `+0xc4` | `cSSAOOffset` | `141e67df6` | 0 when the two flag tests pass, else 1 |
| `+0xd0` / `+0xd8` | `cBackBufferSize` / `Rec` | `141e679de…` | target size, 1/size |
| `+0xe0`,`+0xe4`,`+0xe8` | `cSunAO`, `cAOIntensity`, `cSOIntensity` | `141e67dc8…` | `[ptr+0x7ac]`, `+0x7b0`, `+0x7b4` |
| `+0xec` | `cDepthBiasFactor` | `141e6860e` | 1, or `0.2` when bit 33 of the flags at `+0x310` is set |
| `+0xf0` | `cAccumulatedWind` | `141e68057…` | see §5 |
| `+0xf8`,`+0x100` | `cWindDirection`, `cWindStrength` | `141e67ff3`, `141e68003` | `[+0x2c,+0x30]`, `[+0x28]` |
| `+0x110`,`+0x114` | `cWetness`, `cRainDensity` | `141e68045`, `141e68091` | `saturate([ptr+0xba0]+[+0x14])`, `saturate([ptr+0xba4]+[+0xc])` |
| `+0x130`,`+0x140`,`+0x150`,`+0x160` | `cLgtDirection`, `Inv`, `Bound`, `Uncapped` | `141e68220…141e6829c` | `[+0xb0]`, `[+0xbc]`, `[+0xc8]`, `[+0xd4]` |
| `+0x12c`,`+0x13c` | `cGlowBrightness`, `cNightGlowBrightness` | `141e68206`, `141e68212` | `[+0x150]`, `[+0x154]` |
| `+0x14c` | `cLgtCamBoundActive` | `141e68262` | byte `[+0x138]` as 0/1 |
| `+0x15c` | `cPrefilteredCubeMapLerpFac` | `141e67db3` | §2 |
| `+0x16c` | `cPrefilteredSpecCubeSizeLog2` | `141e68318` | `[+0x13c]` |
| `+0x170`,`+0x180` | `cLgtAmbient`, `cLgtDiffuse` | `141e682aa`, `141e682c6` | `[+0xe0]`, `[+0xec]` |
| `+0x18c…+0x198` | `cExposure`, `cToneMappingEnabled`, `MaxLinear`, `White` | `141e68328…141e6834c` | `[+0x140…+0x14c]` |
| `+0x19c`,`+0x1a0` | `cInvGammaAdjusted`, `cGammaAdjust` | `141e68376`, `141e68393` | §3 |
| `+0x1a4…+0x1ac` | `cUpscaleFactor`, `MipBias`, `MipBiasGrad` | `141e683a7…141e6843b` | §4 |
| `+0x1f0` | `cMtxEnvironmentRotation` | `141e682e1…` | `[+0xf8…+0x128]` (copied; the fill is elsewhere) |
| `+0x270` | `cFilmicToneMapEnabled` | `141e685b1` | byte `[+0x141]` as 0/1 |
| `+0x2a0`,`+0x2a4` | `cProbeFading` | `141e67e8d`, `141e67e97` | literals 60.0, 8.0 |

## 2. `cPrefilteredCubeMapLerpFac`

```
141e67d70  y = cDayNight.y - 0.25        141e67d89  y *= 4
141e67d81  z = cDayNight.z - 0.5         141e67d8e  z += z
141e67db3  result = 1 - (saturate(y) + saturate(z))
```

Identical to the commented formula at `functions_pbr_lighting.fxh:33`, which the shipped comment says
moved to C++. **Two sources agree.** This is the producer earlier notes called not recovered.

The viewer computes this value differently, from `<Time>` and a `1/13` half-width
(`PrefilteredCubeSelection.Select`). The two can be compared only when the writer of
`[base+0x4d78]` is read. Until then the viewer's rule is unconfirmed; `1/13` does not occur in the
shader lines it cites.

## 3. `cGammaAdjust` (`[+0x34]` = `[0x1462bc5e0+0x34]`, `0x388` = `[0x1462d7748+0x388]`)

```
render target at 0x388 set:   cInvGammaAdjusted = 1;  cGammaAdjust = 1
otherwise:                    inv = 1 / ([+0x34] - 1 + 2.2);  cInvGammaAdjusted = inv;  cGammaAdjust = inv * 2.2
```

`2.2` = `0x400ccccd` (`141e680f7`). At `[+0x34] = 1` the result is 1, which matches the live read in
`LIVE-READ-2026-11-06.md`. **Corrects** the earlier note giving this branch as `±1 / (…)`.

## 4. Upscale constants (`[+0x328]` = `[0x1462bc780+0x328]`)

```
U     = sub_141ee3200()                                  (stored to cUpscaleFactor)
bias  = (1 - 2^(U-1)) * [+0x328]                         (cUpscaleMipBias)
grad  = 1 / (log2(1 - (1 - 2^(U-1)) * [+0x328]) + 1)     (cUpscaleMipBiasGrad)
```

`sub_1443fe4c0` is read as `pow` from its arguments (INFERRED). `constants.fxh:145` states the factor
is 1.0 when FSR is off, so `bias = 0` and `grad = 1` regardless of `[+0x328]`. The viewer has no FSR, so
its `cUpscaleMipBias = 0` is the engine's value on that path rather than a stand-in.
Still to confirm: `sub_141ee3200` returns 1 with FSR off.

## 5. Wind

```
ms = [ptr+0x3c];  t = ms * 0.001
accum += cWindDirection * cWindStrength * t
if accum.x > 10000 or not (accum.y <= 10000):  accum -= floor(accum / 10000) * 10000
```

## 6. Graph evaluation `0x141fc95f0`

Header `u8 count`; 20-byte keys from `+4`: time, r, g, b, a. Count 0 returns `(1,1,1,1)`; before the
first key the first; after the last the last; between keys a linear lerp of `rgb * a`; `w` is 1.
`LightingGraph.Evaluate` (`AmbientSettings.cs`) matches on every branch.

## 7. Graph storage `0x141c6f9d0`

Serializes one structure, with the `arg2[0x91]` mode flag (direction of each call path not established):
`AmbientGraph +0`, `DiffuseGraph +0x1e4`, then under `Atmosphere`: `ScatteringStartGraph +0x3c8`,
`ScatteringIntensityGraph +0x5ac`, `ScatteringFallOffGraph +0x790`, `HorizonColorGraph +0x974`,
`ZenithColorGraph +0xb58`, `HorizonFallOffGraph +0xd3c`, `SunColorGraph +0xf20`. Stride `0x1e4`; with
the 4-byte header and 20-byte keys that is room for 24 keys (INFERRED). Callers `0x141c35b87`,
`0x141dfcc80`. It is **not** the `cbScattering` fill.

## 8. Correction

`0x141d57630` only appends a 16-byte element to the vector at `this+0x378/+0x380/+0x388`; its one
caller is `0x141d5de9f` in `0x141d5dcb0`. It is not a light-direction producer.

## 8a. Session clock writer `0x141e95bc0` (disassembly)

`this` holds the pointer at `+0x4d60` (`141e95bd5`, `rbx = [this+0x4d60]`), matching the object read
through `0x1462bc7d0`. That `this` is that global is INFERRED from the shared layout. Order below is the
result of the `shufps` chains, traced by hand.

| field | store | value |
|---|---|---|
| `cTimeOfDay` | `141e95eec` | `T = [rbx+0x4cf0]`, `float(byte [rbx+0x4cf8])`, `[rbx+0x4cfc]`, `[rbx+0x4d00]` |
| `cDayNight` | `141e95f2f` | `[rbx+0x4d04]`, `[rbx+0x4d0c]`, `[rbx+0x4d08]`, `[rbx+0x4d10]` (note y and z) |
| `cSkyCloudDensity` | `141e95f3c` | `[rbx+0xb98]` |

Constants read from the exe: `0x14550dc44` = 6.2831855 (2π), `0x14550d700` = 0.5, `0x14550e5b0` =
(0,0,1,0), `0x14550f8c0` = sign bit. `0x144999cf0` is `cos` (`AGENTS.md`, `emu` 0.085 → 0.99639);
`0x14499aa00` is read as `sin` (INFERRED from its use).

```
a = T * 2π                      b = 2π - T * 2π           d = frac(T + 0.5) * 2π * 0.5

cMtxSkyRotDay (141e95fef…)      cMtxSkyRotNight (141e961fe…)
 cos a   0   sin a  0            cos b        0      sin b        0
 0       1   0      0            sin d sin b  cos d  -sin d cos b 0
-sin a   0   cos a  0           -cos d sin b  sin d   cos d cos b 0
 0       0   0      1            0            0      0            1
```

The night matrix equals `RotX(d) * RotY(b)`. The rows are as stored at `+0x4d88`/`+0x4dc8`; the fill
(§0) copies them transposed into `cbPerFrame`, which is what a column-major `float4x4` expects, so
the shader sees them as written here (INFERRED: `constants.fxh` declares no `row_major`).

Applied in the viewer 2026-11-08: `SkyFrameConstants.SkyRotation`, input `cTimeOfDay.x`, uploaded `row_major` in
the order above. The instruction trace is the only source: no live read of either matrix exists.

Before those stores (`141e95c60…141e95e7c`, one pass over three slots): three 0x100-byte records at
`[rbx+0xd34 + i*0x100]` are copied to `[rbx+0x46c8 + i*0x208]`; bit 10 of `[rbx+0x4688]` is set when any
record's first word is non-zero. With `w = min(1, [rbx+0x4d30] / 100)`: `[rbx+0x4ce0] = w`,
`[rbx+0x4ce4] = 1 - w`; on this pass `[rbx+0x4ce8]` is not written. The meaning of the records is UNKNOWN
(the first-word test reads like a wide-string path, INFERRED).

At the start the function calls `sub_141e43a90(rbx+0x58, T)` (`141e95c25`), a vtable slot of class
`.?AVBACQ` (`0x145207438`). It is the candidate producer of `+0x4cf8…+0x4d10`.

Open: that `T` equals the ambient document's `<Time>` (the viewer already feeds `<Time>` to `cTimeOfDay.x`).

## 8b. Sun path `0x141c719f0` (`141c71d1c…141c71fa9`, disassembly)

Input: the document `<LightDirection>` at `CAmbientSettings+0x6f8…+0x700`, as `az = atan2(z, x)`
(`141c71d40`) and `e0 = π/2 - acos(y / length)` (`141c71d91`, `141c71daa`). Progress `p` is
`[state+0x4cfc]` when `[state+0x4cf8] != 0` (day), else `[state+0x4d00]` (night). `state` =
`[0x1462bc7d0+0x4d60]`. Constants from the exe: `0x14550d938` π/2, `0x14550df30` 1440, `0x14550db50` π,
`0x14550d5d4` π/20, `0x14550e10c` -π/8, `0x14550e1e4` -π/2.

```
e  = e0 - π/20
q  = floor(p * 1440 + 0.5) / 1440 * π          (quantised to the 1440 steps)

day:    φ1 = az + π/2 * cos q        φ2 = az + π/2 * cos(p π)
night:  φ1 = az - π/2 * cos q        φ2 = az - π/2 * cos(p π)

θ1 = π/2 - min(-π/8, sin q * e + π/20)
θ2 = π/2 - (sin(p π) * e + π/20)

+0x6d4 = (cos φ1 sin θ1, cos θ1, sin φ1 sin θ1)
+0x6ec = (cos φ2 sin θ2, cos θ2, sin φ2 sin θ2)
```

`+0x6ec` has no `-π/8` clamp and no quantisation, which fits `cLgtDirectionUncapped` (INFERRED).
At `p = 0.5`: `cos q = 0`, `sin q = 1`, so `φ = az` and `θ = π/2 - e0` (given `e0 <= -π/8`): the
**document vector unchanged**. Mid-day is the authored direction.

**Applied in the viewer 2026-11-08** (`SunPath`, `AmbientSettings.SunDirections`), day branch only, with `p = (t - 0.25) / 0.5` INFERRED (§8c); azimuth has no live check. `sub_141e43a90` (§8a) is not the clock producer: it calls this function at `141e43b19` and blends ambient regions. `141c71a12` skips the function only when `[this+0x80]`, the object passed to `0x141fc95f0`, is null; it is not a time-of-day switch. A flow edge reaches `0x141c72020` without
passing these blocks, and `RENDER-IMPROVEMENTS.md:429` read `+0x6d4/+0x6e0/+0x6ec/+0x6f8` all equal in a
live session, which this formula gives only at `p = 0.5` or if the block is skipped. Open: the
writer of `[state+0x4cfc]`/`[state+0x4d00]`, which decides what `p` is at the shipped times.

### 8c. Checked against `maindata` and the live reads

`data/config/engine/ambientsettings` (116 files, 89 carrying the field): `<TimeEnabled>0</>` in **89 of 89**.
`<Time>` values: 0.447917 ×64, 0.5 ×11, 0.645833 ×9, 0.15625 ×3, 0.427083 ×1, 0.739583 ×1.
`TimeEnabled` is `+0x88`, the byte tested at `141c71a7c`; 0 only skips the crossfade branch
(`ENGINE-LIGHTING.md:43,259`). The sun code still runs.

Cross-check of §8b against a live value (`LIVE-READ-2026-11-06.md:72`, `moderate_01.xml` has `y = -0.629321`):
live `cLgtDirection.y = -0.625444` requires `sin q = 0.9942`, i.e. `p` about 0.466. The independent
colour fit gave an engine clock of about 0.4817 (`ENGINE-LIGHTING.md:251,261`); with `p = (T - 0.25) / 0.5`
(INFERRED) that is `p` = 0.463, predicted `y` = -0.6250. Two independent measurements agree to about
0.0004 in `y`. So the formula is live, and `p` follows the **engine clock**, not `<Time>` (0.447917 would
give `p` = 0.396). The clock's source is in no shipped document examined. Azimuth was not checked, because that session was camera-bound.

### 8d. The clock is in `assets.xml` (`maindata`)

`data/config/export/main/asset/assets.xml`, asset `DayNightFeature`:
`<GameDaytimeToRendererDaytimeMapInfo>` `GametimeSunriseStart 6`, `GametimeSunriseEnd 8`, `GametimeSunsetStart 18`,
`GametimeSunsetEnd 21`, `RendertimeSunriseStart 6`, `RenderertimeSunsetStart 15`; `DayCycleDuration 1440000`.
`properties-toolone.xml:16794` describes the map as stretching day and night "without changing all the curves".

`templates.xml` session defaults, `<FixDayTime>`: `SessionModerate` / `SessionModerateRandom` / `SessionArctic` 13.5;
`SessionSouthAmerica` / `SessionSouthAmericaRandom` / `SessionMeta` 12. `<UseFixDayTime>` is 1 on the world-map session
in `assets.xml`; the value in effect on ordinary sessions is NOT FOUND.

INFERRED linear map over the day segment: `render = 6 + (game - 6) * (15 - 6) / (18 - 6)`, `t = render / 24`.

| session | game | render | `t` | `p = (t-0.25)/0.5` | `y` from §8b (`moderate_01` vector) | azimuth shift |
|---|---|---|---|---|---|---|
| Moderate, Arctic | 13.5 | 11.625 | 0.484375 | 0.46875 | -0.626181 | +8.82° |
| South America, Meta | 12 | 10.5 | 0.4375 | 0.375 | not applicable (other vector) | +34.44° |

Moderate agrees with two independent live values: clock fit `t` about 0.4817 (`ENGINE-LIGHTING.md:251`) and live
`cLgtDirection.y = -0.625444`. South America has no live measurement. Open: the code applying the map, the effective
`UseFixDayTime`, and which session template an island belongs to.

Island to region, measured over the 300 session islands: 187 by `RandomIsland/IslandRegion`; 74 more by
`.a7tinfo` `MapFilePath` → `MapTemplate/TemplateFilename` + `TemplateRegion` (no conflicts); 39 unresolved:
36 are in no session map (scenario and event packs, whose `RandomIsland` records leave `IslandRegion` empty) and
3 are in maps without a `TemplateRegion`. Region to session: `RegionGoodFilter` `{Icon, Region}`.
Added afterwards: a scenario `RandomIsland` inherits `IslandRegion` from its `ScenarioBaseAssetGUID` asset, and
`MapTemplate/EnlargedTemplateFilename` shares its record's region. The final count comes from the population gate.
Not used yet: 12 session assets name their map directly (`Session/MapTemplate` = the `MapTemplate` asset GUID), a
more direct link than the region for those maps. Example: `180014` Campaign Prologue, template `SessionModerate`,
map `141381`. `UseFixDayTime` is a Boolean with no default in `properties-toolone.xml`; ordinary sessions do not set it.

## 9. Next

1. `sub_141e43a90`, the candidate producer of the clock inputs copied by §8a; with it, the remaining inputs of
   `cTimeOfDay`, `cDayNight`, both sky matrices and the §2 comparison.
2. Light direction: the path is already recorded in `ENGINE-LIGHTING.md` §5 (`CAmbientSettings+0x6d4` → `0x141e448f6` → `[0x1462bc798+0x18]` → `+0xb0`) and the camera-bound rule in `LIVE-READ-2026-11-06.md`. Open: the time-of-day adjustment in `0x141c719f0` (`141c71d1c…141c71fa9`).
3. `sub_141ee3200`, and the store to `[0x1462bc5e0+0x34]`.
4. Writer of `[0x1462bc798+0xf8]`: the `<EnvironmentRotation>` matrix.
