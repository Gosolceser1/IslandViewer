# Anno 1800 — lighting, atmosphere and post-processing

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-14 (newest source: `engine/SCATTERING-VIEWER-STATUS.md`)
Supersedes: `anno1800/engine/ANNO1800-CBPERFRAME-FILL.md`, `anno1800/engine/DECODE-CBPERFRAME-POST.md`,        Superseded by: -
`anno1800/engine/ENGINE-AA-SSAO-BLOOM.md`, `anno1800/engine/ENGINE-ANTIALIASING.md`,
`anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md`, `anno1800/engine/ENGINE-ATMOSPHERE.md`,
`anno1800/engine/ENGINE-EYE-ADAPTATION.md`, `anno1800/engine/ENGINE-LIGHTING.md`,
`anno1800/engine/ENGINE-POST-CONSTANTS.md`, `anno1800/engine/SCATTERING-PRODUCERS.md`,
`anno1800/engine/SCATTERING-VIEWER-STATUS.md`, `anno1800/engine/TERRAIN-SSAO-SPEC.md`,
`anno1800/reference/testings/AGENT-LIGHT.md`, `audit/DELIVERY-LIGHTING-2026-11-10.md`
Primary elsewhere: shadows → `anno1800/ANNO1800-15-SHADOWS.md` (its §9.8 — `cSunAO`/`cAOIntensity`/`cSOIntensity`/
`cDepthBiasFactor` — is owned here, §3.4); water scattering consumers → `anno1800/water/ANNO1800-WATER.md`;
camera near/far → `ANNO1800-18-CAMERA-WINDOW-INPUT.md`; pass list → `ANNO1800-20-EXE-MAP-TOOLING.md`.
Ledger rows: none yet — proposed rows in §Z

Everything here is Anno 1800 (`Anno1800.exe`, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`,
image base `0x140000000`). Labels: **CONFIRMED** (address + instruction, or data counts; the sources' "PROVEN" is
kept as CONFIRMED), **INFERRED**, **OPEN**, **NOT FOUND**. Shader citations are the shipped sources in `data1.rda`
(`reference/shaders/1800/data/shaders/...`).

## 0. Section map

| old doc § | new § |
|---|---|
| `ENGINE-LIGHTING.md` §1-§3, §6 | §1.2-§1.4 |
| `ENGINE-LIGHTING.md` §4 | §1.4 (cubemap paragraph) |
| `ENGINE-LIGHTING.md` §5 | §1.5 |
| `ENGINE-LIGHTING.md` §7, §9 | §1.6 |
| `ENGINE-LIGHTING.md` §8 | §1.7 |
| `ENGINE-LIGHTING.md` §10 | §O |
| `ANNO1800-CBPERFRAME-FILL.md` §0-§1 | §2.2-§2.3 |
| `ANNO1800-CBPERFRAME-FILL.md` §2-§5 | §2.4 |
| `ANNO1800-CBPERFRAME-FILL.md` §6-§7 | §1.4 |
| `ANNO1800-CBPERFRAME-FILL.md` §8 | §2.6, §C |
| `ANNO1800-CBPERFRAME-FILL.md` §8a-§8d | §1.5 |
| `ANNO1800-CBPERFRAME-FILL.md` §9 | §O |
| `DECODE-CBPERFRAME-POST.md` §0-§3, §5, §7 | §2.1-§2.4 |
| `DECODE-CBPERFRAME-POST.md` §4 | §2.5 |
| `DECODE-CBPERFRAME-POST.md` §5a | §1.3, §2.6 |
| `DECODE-CBPERFRAME-POST.md` §6 | §C |
| `ENGINE-ATMOSPHERE.md` §0, §1-§2 | §3.1-§3.2 |
| `ENGINE-ATMOSPHERE.md` §3.1-§3.4 | §3.3-§3.4, §3.6 |
| `ENGINE-ATMOSPHERE.md` §3.5 | §4.3 (area blend) |
| `ENGINE-ATMOSPHERE.md` §4 | §4.1, §4.2, §4.4 |
| `ENGINE-ATMOSPHERE.md` §5 | §3.9, §4.4, §4.6 |
| `ENGINE-ATMOSPHERE.md` §6-§7 | §O, evidence inline |
| `ENGINE-ATMOSPHERE-IMPL.md` §0-§1 | §3.2, §C |
| `ENGINE-ATMOSPHERE-IMPL.md` §2 | §3.3, §3.6, §3.9 |
| `ENGINE-ATMOSPHERE-IMPL.md` §3-§4 | §3.8 |
| `ENGINE-ATMOSPHERE-IMPL.md` §5-§6 | §3.9, §O |
| `ENGINE-ATMOSPHERE-IMPL.md` §7 (two), §8 | §3.2, §3.5, §3.9 |
| `SCATTERING-PRODUCERS.md` §0-§7 | §3.5 |
| `SCATTERING-PRODUCERS.md` §8-§10 | §3.6, §3.7, §N |
| `SCATTERING-VIEWER-STATUS.md` §1-§4 | §3.7 |
| `ENGINE-POST-CONSTANTS.md` §0, §9 | §N (tooling) |
| `ENGINE-POST-CONSTANTS.md` §1-§4, §6-§8 | §4.3, §4.6, §O |
| `ENGINE-POST-CONSTANTS.md` §5 | §4.1-§4.2 |
| `ENGINE-EYE-ADAPTATION.md` §0-§7 | §4.5 |
| `ENGINE-AA-SSAO-BLOOM.md` §0-§1 | §5.1-§5.2 |
| `ENGINE-AA-SSAO-BLOOM.md` §2 | §5.3 |
| `ENGINE-AA-SSAO-BLOOM.md` §3 | §5.5 |
| `ENGINE-AA-SSAO-BLOOM.md` §4-§6 | §5.5, §C, §N |
| `ENGINE-ANTIALIASING.md` (all) | §5.1, §5.2, §5.6 |
| `TERRAIN-SSAO-SPEC.md` §0-§3 | §5.3 |
| `TERRAIN-SSAO-SPEC.md` §4-§7 | §5.4, §O |
| `AGENT-LIGHT.md` §0-§6 | §6, §C |
| `DELIVERY-LIGHTING-2026-11-10.md` §0-§10 | §7 |
| `ANNO1800-15-SHADOWS.md` §9.8 (AO fields) | §2.3, §5.3 |

## 1. Light colours: `cLgtAmbient` / `cLgtDiffuse`

### 1.1 Formula — CONFIRMED (code + shipped data + live fit)

```
cLgtAmbient = pow( AmbientGraph(t).rgb * AmbientVariance.rgb , 2.2 )
cLgtDiffuse = pow( DiffuseGraph(t).rgb * DiffuseVariance.rgb , 2.2 )
```

Graphs come from the **global** ambient document named by the local `<GlobalName>`; `t` is the **engine clock**, not
`<Time>`; `2.2` = `0x14550da78` (`0x400ccccd`). Not sampled from the diffuse cubemap. Best fit to the live block
(`RUNTIME-CAPTURE.md`, pid 27868): **1.27 %** worst component at `t = 0.4817` (§1.6).

### 1.2 Chain (each arrow one instruction line)

| # | address | step | evidence |
|---|---|---|---|
| 1 | `0x141c719f0` | evaluate gradients × variances | `141c71a58 CALL 0x141fc95f0` → `141c71a70 MOVUPS [RBX+0x90]`; `141c71a77 CALL 0x141fc95f0` (`RCX = graph+0x1e4`, `141c71a5d LEA RCX,[R11+0x1e4]`) → `141c71a86 MOVUPS [RBX+0xb0]`; `141c71c53`/`141c71c5b MULSS XMM0,[RBX+0x90]` by `[RBX+0xa0]`; `141c71cb3`/`141c71cbb MULSS XMM0,[RBX+0xb0]` by `[RBX+0xc0]` |
| 2 | `0x141e43a90` (`UpdateAtmospherePerFrame`) | copy published result into sky/light object `0x1462bc798` | `141e448d8 MOVUPS XMM0,[RSI+0xd8]` → `141e448df MOVUPS [RBX+0x30]`; `141e448e3 [RSI+0xf8]` → `141e448ea [RBX+0x20]`; `141e448ee MOVSD XMM0,[RSI+0x71c]` → `141e448f6 MOVSD [RBX+0x10]`; RBX = object+8; corpus `renderer.c:378600-378607`, `lVar22 = DAT_1462bc798` (`renderer.c:378498`) |
| 3 | `0x141e79570` | `pow(.,2.2)` → object `+0xe0`/`+0xec` | `141e796d5 MOVSS XMM8,[0x14550da78]`; `141e796de MOVSS XMM0,[RDI+0x38]` + `141e796e7 CALL 0x1443fe4c0` … `141e7971e MOVSD [RDI+0xe0]`, `141e7972a MOV [RDI+0xe8]`; `141e79730 [RDI+0x28]` … `141e79770 MOVSD [RDI+0xec]`, `141e79778 MOV [RDI+0xf4]` |
| 4 | `0x141e678a0` | copy into `cbPerFrame+0x170`/`+0x180` | `141e682a2`→`141e682aa`, `141e682b2`→`141e682b8`; `141e682be`→`141e682c6`, `141e682ce`→`141e682d4` (bit-for-bit, §2). Older reading via corpus: `141e68487 MOV [RDI+0x1d0]`, `141e684b7 MOV [RDI+0x1e0]` (`renderer.c:401747`, upload `renderer.c:402171`) |

`0x141e79570` is reached through vtable `0x145207e18` **slot 8** → `0x141e78ed0` (27 bytes), which calls `0x141e79570`
then `0x141e79df0`. `0x1443fe4c0` = vectorised SVML `pow` (dispatch on `DAT_1462961d4`), called with `xmm1 = 2.2` at
`141e796e7`, `141e796f8`, `141e79709`, `141e79735`, `141e79746`, `141e79757`.

### 1.3 Field maps

`CAmbientSettings` (local `AmbientArea` object, reader `0x141c70b20`; corpus lines):

| offset | field | evidence |
|---|---|---|
| `+0x00` | `GlobalName` (wstring) | `renderer.c:64626` / `64645` |
| `+0x88` | `TimeEnabled` (byte tested at `141c71a7c`) | `renderer.c:64669` |
| `+0x8c` | `Time` (string `0x145074268`) | `renderer.c:64671` |
| `+0x90` / `+0xb0` | ambient / diffuse RGBA scratch (evaluator output) | `141c71a70`, `141c71a86` |
| `+0xa0` / `+0xc0` | `AmbientVariance` / `DiffuseVariance` RGBA (`"AmbientVariance"` @ `0x1451e89f0`; 16-byte reader `0x141ceeed0`) | `renderer.c:64672`, `64673` |
| `+0xd0`/`+0x1d0`/`+0x2d0` | `DiffuseCubePath0/1/2` | `renderer.c:64802/64816/64830` |
| `+0x3d0`/`+0x4d0`/`+0x5d0` | `SpecularCubePath0/1/2` | `renderer.c:64691/64705/64719` |
| `+0x6d0` | `EnvironmentRotation` | `renderer.c:64674` |
| `+0x6d4` / `+0x6ec` | time-adjusted / uncapped light direction | `141c71f3f`, `141c71fa9` (§1.5) |
| `+0x6f8..0x700` | `LightDirection` (document) | `renderer.c:64900` |
| `+0x748` | `<Atmosphere>` block (§3.3) | `renderer.c:62763/62764`, `64916` |
| `+0xc94/+0xd94/+0xe94` | `LUTTexturePath`, `…1`, `…2` | `renderer.c` 65032-65066 (§4.5) |
| `+0xfa8/+0xfb0/+0xfb4` | `Position`, `RadiusInner`, `RadiusOuter` | `renderer.c:65298-65300` |

The published copy sits at `param_1+0x48` in `0x141e43a90` (`FUN_1443d82b0(param_1 + 0x48, lVar22, 0xfa8)`,
`renderer.c:378088`), so ambient is read at `+0xd8`, diffuse at `+0xf8`.

Sky/light object `0x1462bc798` (0x2f0 bytes, vtable `0x145207e18`, ctor `0x141e77c20` publishes it at
`141e77e9c MOV [0x1462bc798],RDI`):

| offset | field | evidence |
|---|---|---|
| `+0x18..0x20` | frame light direction → `+0xb0` | `renderer.c:413011-413014` |
| `+0x28..0x34` | **diffuse** RGBA, ctor default `(1,1,1,1)` (`_DAT_14550f640`) | `renderer.c:412087-412090` |
| `+0x38..0x44` | **ambient** RGBA, ctor default `0.4` grey (`_DAT_14550f1e0`) | `renderer.c:412082-412083` |
| `+0xb0` / `+0xbc` | `cLgtDirection` / `Inv` (XOR `0x80000000`, `DAT_14550f8c0 = -0.0`) | `renderer.c:413019-413021` |
| `+0xe0` / `+0xec` | `cLgtAmbient` / `cLgtDiffuse` | `141e7971e`, `141e79770` |
| `+0x138` | `SunEnabled` → `cLgtCamBoundActive` (§2) | `renderer.c:413025`, `402045-402051` |
| `+0x140..+0x14c` | exposure + tone map (§2.3) | |
| `+0x150` / `+0x154` | glow pair = `pow(doc+0xc28, 2.2)` / `pow(doc+0xc2c, 2.2)` (doc fields OPEN) | `renderer.c:413042-413045`, `402039-402040` |

Note the swap: on the sky object **ambient is `+0x38`, diffuse `+0x28`**; on `CAmbientSettings` ambient `+0x90`,
diffuse `+0xb0`. Ctor memset: `141e77d53 LEA RCX,[RDI+0xb0]` / `141e77d5a XOR EDX,EDX` / `141e77d5c MOV R8D,0xa8` /
`141e77d62 CALL 0x1443d8b60` (`MemsetBytes`) zeroes `+0xb0…+0x157` — exposure, tone map, glow, `cLgtAmbient`,
`cLgtDiffuse` all start at 0 (CONFIRMED).

### 1.4 Graph format and evaluator `0x141fc95f0` — CONFIRMED

`graph[0]` = `u8` count; keys from `graph+4`, stride `0x14`, `{t, r, g, b, a}` with `a` an intensity. First key with
`t_key >= t`, `f = (t - t0)/(t1 - t0)` (not clamped inside the bracket), `out.rgb = lerp(rgb*a)` (pre-multiplied),
`out.w = 1`; count 0 → `(1,1,1,1)`; clamped to first/last key outside. Scalar twin `0x141fc97e0` returns `lerp(a)`.
`0x141fc95f0` lies outside the dumped corpus range. Graph XML parser `0x141fc9490`, called from `0x141ceed90`.
`LightingGraph.Evaluate` (`AmbientSettings.cs`) matches every branch.

Global document reader `0x141c6f9d0` (`CGlobalAmbientInfo::Read`; serializer with the `arg2[0x91]` mode flag,
direction per call path not established; callers `0x141c35b87`, `0x141dfcc80`): `AmbientGraph +0`,
`DiffuseGraph +0x1e4`, under `Atmosphere`: `ScatteringStartGraph +0x3c8`, `ScatteringIntensityGraph +0x5ac`,
`ScatteringFallOffGraph +0x790`, `HorizonColorGraph +0x974`, `ZenithColorGraph +0xb58`, `HorizonFallOffGraph +0xd3c`,
`SunColorGraph +0xf20`. Stride `0x1e4` = header + 24 keys (INFERRED). It is **not** the `cbScattering` fill.
Loader `0x141dfcc80` handles both roots (`FUN_14008c250(…,"GlobalAmbientInfo",0)`, fallback `"AmbientArea"`).

Data: local `data/config/engine/ambientsettings/local/<GlobalAmbientName>.xml` (`<Time>`, variances, `<GlobalName>`,
`<LightDirection>`, `<EnvironmentRotation>`, cube paths); global `…/global/<GlobalName>.xml` (`<AmbientGraph>`,
`<DiffuseGraph>`, `<Atmosphere><*Graph>`). `Moderate_01.xml` → `Moderate_Global_03.xml` (9,053 bytes, 11 ambient /
13 diffuse keys). Variances are RGBA, e.g. `<DiffuseVariance>` `(0.772549, 0.745098, 0.670588, 1)`;
first ambient key `<t>0.001490</><c.r>0.329412</><c.g>0.521569</><c.b>0.721569</><c.a>2.213406</>`.

The diffuse cubemap does **not** feed the colours. `FUN_141e78050` creates `cPrefilteredDiffuseCube1`
(`renderer.c:412507`) and `cPrefilteredBRDF` (`renderer.c:412511`), loads
`data/graphics/effects/brdf/prefiltered_environment_brdf.dds` (`renderer.c:412559`); sky pass `0x141e496a0` binds them
(`renderer.c:381606-381618`); terrain PS samples the cube (`01_psTerrain.asm` lines 977-985). Join from
`DiffuseCubePath0` to that texture: OPEN.

### 1.5 Sun direction, session clock and sky rotation

Direction path: `+0x6d4` → sky `+0x18` (`141e448ee/141e448f6`) → `+0xb0` (`renderer.c:413011`) → `cbPerFrame+0x130`
(`renderer.c:402041`); `+0xbc` negation → `+0x140`. Independent of the colours.

**Sun path `0x141c719f0` (`141c71d1c…141c71fa9`)** — CONFIRMED instructions, `p` mapping INFERRED. Input document
`<LightDirection>` (`+0x6f8…+0x700`) as `az = atan2(z,x)` (`141c71d40`), `e0 = π/2 - acos(y/len)` (`141c71d91`,
`141c71daa`). `p = [state+0x4cfc]` when `[state+0x4cf8] != 0` (day) else `[state+0x4d00]`; `state =
[0x1462bc7d0+0x4d60]`. Constants `0x14550d938` π/2, `0x14550df30` 1440, `0x14550db50` π, `0x14550d5d4` π/20,
`0x14550e10c` -π/8, `0x14550e1e4` -π/2.

```
e = e0 - π/20;   q = floor(p*1440 + 0.5)/1440 * π
day: φ1 = az + π/2 cos q,  φ2 = az + π/2 cos(pπ)      night: minus
θ1 = π/2 - min(-π/8, sin q * e + π/20);   θ2 = π/2 - (sin(pπ) e + π/20)
+0x6d4 = (cosφ1 sinθ1, cosθ1, sinφ1 sinθ1);   +0x6ec = same with φ2, θ2  (no clamp → cLgtDirectionUncapped, INFERRED)
```

At `p = 0.5` the document vector is unchanged. `141c71a12` skips the function only when `[this+0x80]` is null. Viewer:
`SunPath`, `AmbientSettings.SunDirections`, day branch, `p = (t-0.25)/0.5` INFERRED. `RENDER-IMPROVEMENTS.md:429`
read `+0x6d4/+0x6e0/+0x6ec/+0x6f8` all equal in one live session (only at `p = 0.5` or if skipped).

Data check: `data/config/engine/ambientsettings` — 116 files, 89 carry `<TimeEnabled>`, `0` in **89 of 89**; `<Time>`
0.447917 ×64, 0.5 ×11, 0.645833 ×9, 0.15625 ×3, 0.427083 ×1, 0.739583 ×1. `TimeEnabled` (`+0x88`) only disables the
variance cross-fade (`renderer.c:65159`). Live `cLgtDirection.y = -0.625444` (`LIVE-READ-2026-11-06.md:72`,
`moderate_01.xml` y `-0.629321`) needs `sin q = 0.9942`, `p ≈ 0.466`; colour fit clock 0.4817 → `p = 0.463`,
predicted y `-0.6250`: two methods agree to ~0.0004. So `p` follows the engine clock.

Clock source (`assets.xml`, `DayNightFeature`, `<GameDaytimeToRendererDaytimeMapInfo>`): `GametimeSunriseStart 6`,
`GametimeSunriseEnd 8`, `GametimeSunsetStart 18`, `GametimeSunsetEnd 21`, `RendertimeSunriseStart 6`,
`RenderertimeSunsetStart 15`, `DayCycleDuration 1440000` (`properties-toolone.xml:16794`). `templates.xml`
`<FixDayTime>`: Moderate/ModerateRandom/Arctic 13.5; SouthAmerica/SouthAmericaRandom/Meta 12. `<UseFixDayTime>` 1 on
the world-map session; effective value on ordinary sessions NOT FOUND (Boolean, no default). INFERRED map
`render = 6 + (game-6)*(15-6)/(18-6)`, `t = render/24`: Moderate 13.5 → 11.625 → `t` 0.484375, `p` 0.46875, y
`-0.626181`, azimuth +8.82°; South America 12 → 10.5 → 0.4375, `p` 0.375, +34.44°. Island → region over 300 session
islands: 187 by `RandomIsland/IslandRegion`, 74 by `.a7tinfo` `MapFilePath` → `MapTemplate`/`TemplateRegion`,
39 unresolved (36 in no session map, 3 maps without `TemplateRegion`); 12 sessions name their map directly
(`180014` Campaign Prologue, `SessionModerate`, map `141381`). Full region rules: `ANNO1800-07-ISLAND-DOCUMENTS.md`.

**Game→render map `0x14099b9b0` (CONFIRMED, 2026-11-28).** The closed form in the previous paragraph is
superseded by the function `FUN_14099b9b0(cfg, gameHour)`:
- the segment boundaries are the four background hours `cfg+0x48` `SunriseBackground`, `+0x4c`
  `DayBackground`, `+0x50` `SunsetBackground`, `+0x54` `NightBackground`;
- the render-hour targets come from `cfg+0x58..+0x6c` (`GametimeSunriseStart`, `GametimeSunriseEnd`,
  `GametimeSunsetStart`, `GametimeSunsetEnd`, `RendertimeSunriseStart`, `RenderertimeSunsetStart`; the
  string block is `GameDaytimeToRendererDaytimeMapInfo` at `0x1452d5d78`, reader `FUN_1421a0110`);
- it picks the segment containing `gameHour`, interpolates between the two render-hour values of that
  segment, clamps to `[0, 23.999]`, and returns `renderHour / 24` — that is the `t` the session clock
  (`0x141c5e580` → `0x141e4a0e0`) receives.
The producer `FUN_14099bfe0` posts the render message `0x3a` with the mapped hours and the day-cycle
config; the consumer case `0x141c47d98` in `0x141c46150` calls `FUN_141c5e580`. The per-segment
arithmetic is the decompile above; do not substitute the old `6 + (game-6)*9/12` simplification.

**Session clock writer `0x141e95bc0`** (`141e95bd5 rbx = [this+0x4d60]`): `cTimeOfDay` ← `141e95eec` (`[rbx+0x4cf0]`,
`float(byte [rbx+0x4cf8])`, `[rbx+0x4cfc]`, `[rbx+0x4d00]`); `cDayNight` ← `141e95f2f` (`+0x4d04`, `+0x4d0c`,
`+0x4d08`, `+0x4d10`); `cSkyCloudDensity` ← `141e95f3c` (`[rbx+0xb98]`). Constants `0x14550dc44` 2π, `0x14550d700`
0.5, `0x14550e5b0` (0,0,1,0), `0x14550f8c0` sign; `0x144999cf0` = cos (`emu` 0.085 → 0.99639), `0x14499aa00` sin
(INFERRED). `a = T·2π`, `b = 2π - T·2π`, `d = frac(T+0.5)·π`: `cMtxSkyRotDay` (`141e95fef…`) = RotY(a);
`cMtxSkyRotNight` (`141e961fe…`) = `RotX(d)·RotY(b)`, stored at `+0x4d88`/`+0x4dc8`, copied transposed. Viewer:
`SkyFrameConstants.SkyRotation` (row_major). Before: three 0x100-byte records `[rbx+0xd34+i*0x100]` →
`[rbx+0x46c8+i*0x208]` (`141e95c60…141e95e7c`), bit 10 of `[rbx+0x4688]`; `w = min(1,[rbx+0x4d30]/100)` →
`[rbx+0x4ce0]`, `1-w` → `[rbx+0x4ce4]`; `[rbx+0x4ce8]` not written; meaning UNKNOWN. `sub_141e43a90(rbx+0x58, T)` at
`141e95c25` is a vtable slot of `.?AVBACQ` (`0x145207438`); it is **not** the clock producer (it calls `0x141c719f0`
at `141e43b19` and blends regions). Producer of `+0x4cf8…+0x4d10` OPEN.

**Session-clock producer (CONFIRMED, 2026-11-28).** Two setters write the time block:
- `FUN_141c5e580(session, id, t0, w0, t1, w1)` interpolates the time along the session progress
  (`session+0x34` between `id+0x40+t0` and `id+0x40+t1`, weights `w0`/`w1`, wrap at 0.5) and calls
  `FUN_141e4a0e0(session+0x4cf4, t)`; the callers are `0x14099c1f4` (gameplay) and `0x141c47d98`
  (inside the render-message dispatcher `0x141c46150`).
- `FUN_141c5e561(session, ?, t)` is the standalone twin: it writes `+0x4cf0 = t` and runs the same
  field computation (no references — leaf/ICF duplicate).

`FUN_141e4a0e0(timeBlock, t)` computes (`timeBlock` = `session+0x4cf4`):
| field | formula |
|---|---|
| `+0x00` (`+0x4cf4`) | `clamp(t, 0, 1)` |
| `+0x04` byte (`+0x4cf8`) | `IsDay = 1` iff `amb+0x164 <= t <= 1 - amb+0x164`; `+0x05` (`+0x4cf9`) = night |
| `+0x08` (`+0x4cfc`) | `clamp((t - amb+0x164) / amb+0x158, 0, 1)` |
| `+0x0c` (`+0x4d00`) | `t <= amb+0x164 ? clamp(t/amb+0x15c + 0.5, 0.5, 1) : clamp((t - (1-amb+0x164))/amb+0x15c, 0, 0.5)` |
| `+0x10..+0x1c` (`+0x4d04..+0x4d10`) | `cDayNight`: full day `(1,1,0,0)` when `amb+0x16c <= t <= 1 - amb+0x16c`; night `(0,0,1,?)` when `t <= amb+0x170` or `t >= 1 - amb+0x170`; otherwise the dawn/dusk ramp with spans `amb+0x160`/`amb+0x168` |

`amb = [0x1462bc798]`; the thresholds are `amb+0x158` (day span), `+0x15c` (night span), `+0x160`
(fade span), `+0x164` (sunrise/sunset), `+0x168` (twilight span), `+0x16c` (night threshold), `+0x170`
(dawn/dusk). The game→render day map in §1.5 is still INFERRED; the field producer is no longer OPEN.

**Day-cycle config struct (CONFIRMED, 2026-11-28).** `FUN_1421a0630` reads the day-cycle document:
- `+0x10..+0x2f` four 8-byte records (float pairs, names from the table `0x1450f43d0`),
- `+0x30` `DayCycleDuration` via `FUN_140090ab0` (`0x1421a07a8`),
- `+0x38..+0x44` four floats from the `0x1452d5d68` block,
- `+0x48/+0x4c/+0x50/+0x54` four ints,
- `+0x58..+0x6c` the six game/render times through `FUN_1421a0110` (`0x1421a0110`):
  `GametimeSunriseStart +0x58`, `GametimeSunriseEnd +0x5c`, `GametimeSunsetStart +0x60`,
  `GametimeSunsetEnd +0x64`, `RendertimeSunriseStart +0x68`, `RenderertimeSunsetStart +0x6c`.
The field names are read at `0x1421a0123` (`GametimeSunriseStart`, one site) and `0x1421a07a8`
(`DayCycleDuration`). The consumer that maps `[game..game]` to `[render..render]` is still not found;
§1.5's map stays INFERRED.

### 1.6 Live verification

Live: `cLgtAmbient = (1.802912, 2.152930, 2.724705)`, `cLgtDiffuse = (3.263201, 2.702676, 1.878974)`.
`Moderate_Global_03` with AV `(1,1,1)`, DV `(0.772549, 0.745098, 0.670588)`:

| t | linear ambient | `cLgtAmbient` | linear diffuse | `cLgtDiffuse` |
|---|---|---|---|---|
| 0.447917 | 1.2137 1.3197 1.4866 | 1.5313 1.8410 2.3923 | 2.1941 2.0717 1.9260 | 3.1931 2.5990 1.7557 |
| 0.4800 | 1.3097 1.4196 1.5796 | 1.8105 2.1616 2.7339 | 2.2026 2.0980 1.9788 | 3.2203 2.6721 1.8632 |
| **0.48168** | 1.3148 1.4249 1.5845 | **1.8258 2.1791 2.7524** | 2.2031 2.0994 1.9816 | **3.2218 2.6759 1.8690** |

Residual 1.27 % — likely the multi-area blend in `0x141e43a90` (`renderer.c:378400-378433`). Clock 0.4817 vs `<Time>`
0.447917: 3.4 % in `t`, ≈ 18 % in ambient. The python reproduction (regex over the two XMLs at `t = 0.4817`, prints
`1.826 2.1794 2.7527` / `3.2218 2.676 1.869`) is the same evaluator as `tools\annore\atmosphere_eval.py`.

### 1.7 Viewer path

`AmbientSettings.cs`: `Time`, `AmbientVariance`, `DiffuseVariance`, `GlobalName` (`Leaf`, `AmbientSettings.cs:126`;
resolved via `paths.AmbientGlobalFile` `GamePathTable.cs:103`, `AmbientSettings.cs:132`), `LightingGraph`/`LightingKey`
(sections bounded by the next element: `Graph(global,"AmbientGraph","DiffuseGraph")`,
`Graph(global,"DiffuseGraph","Atmosphere")`). `Shade` = `pow(max(graph·variance,0), 2.2)`; no `<Time>` → `null` and the
omission path (`AmbientSettings.cs:76-84`). `Terrain.cs:1033-1042` uses `AmbientShare = Vector3.Zero`,
`DiffuseShare = Vector3.One` only as missing-data identity; `Dx12Viewer.cs:1810-1811` uploads; shader
`EnvIrradiance(N)*ambientShare + PI*diffuseShare*shadow*max(0.0001, N·L)` (`Dx12Viewer.cs:1113-1114`). Engine PS
factors `π·0.25 = 0.785398` and an ambient triple `(0.30, 0.37, 0.40)` not located in `cbPerFrame` (OPEN); the
viewer uses the `USE_COMPLEX_LIGHTING` branch (`Dx12Viewer.cs:211-215`) so the triple is unused (`Dx12Viewer.cs:5927`).

## 2. `cbPerFrame` fill `0x141e678a0` (`PackPerFrameConstants`)

### 2.1 Block and upload — CONFIRMED (instructions + `constants.fxh:78-207` sums to `0x2EC`)

| fact | instruction |
|---|---|
| entry | `141e678a0 MOV RAX,RSP` |
| block = `arg1+0x60` in RDI | `141e678d4 LEA RDI,[RCX + 0x60]` |
| no-op unless `arg1+0x50 != 0` | `141e678b4 CMP byte ptr [RCX + 0x50],0x0` / `141e678bb JZ 0x141e688c9` |
| upload gated on bit 0 of `[arg1+0x58]+0xe9` | `141e68617 MOV RBX,[R15 + 0x58]` / `141e68624 TEST byte ptr [RBX + 0xe9],0x1` / `141e6862b JZ 0x141e688b1` |
| size `0x2ec` to Map/Begin | `141e68674 MOV R8D,0x2ec` / `141e6867a` / `141e6867d` / `141e68680 CALL [RAX + 0x48]` |
| pointer getter | `141e6868e MOV EDX,0x2ec` / `141e68696 CALL [RAX + 0x38]` |
| copy 5×0x80 + 0x6c | `141e686a5 MOV R9D,0x5` … `141e6885d SUB R9,0x1` / `141e68861 JNZ 0x141e68810`; tail `141e68894` … `141e6889f MOV [RDX + 0x68],EAX` |
| unmap / submit | `141e688a5 CALL [RAX + 0x40]` / `141e688ae CALL [RAX + 0x50]` |

`stores 0x141e678a0` enumerates **243 stores**. No global multiplier, no global `saturate`, no light-intensity scale:
the only arithmetic on a light/post value is the gamma pair (§2.3). Callers: `0x141d573ae` (in `0x141d57320`) and
`0x141e67152` (in `UpdateFrameConstants` `0x141e670d0`), each followed by the `cbScattering` fill (§3.5).

Binary Ninja's pseudo-C folded the global bases to 0 (`(*(*(uint64_t*)0 + 0x58))(0, ...)` at `141e67977`); the same
small offset (`0x138`, `0x13c`, `0x144`) belongs to different objects — read the instruction. `RUNTIME-CAPTURE.md:166-167`
records `DAT_1462bc5e8` (`CEngineSettings`) and `DAT_1462bc5f8` for this function.

### 2.2 Source objects

| global | loaded at | fields | object |
|---|---|---|---|
| `0x1462bc798` (RBX, not reloaded until `141e683a0`) | `141e680dd` | `+0xb0…+0xf4` light, `+0xf8…+0x128` environment matrix, `+0x13c` spec cube log2, `+0x140…+0x14c` exposure/tone, `+0x150/+0x154` glow, `+0x70` SSR | light + post singleton (§1.3) |
| `0x1462bc7d0` (r8) | `141e6798d` | `+0x4d68` `cTimeOfDay`, `+0x4d78` `cDayNight`, `+0x4d88`/`+0x4dc8` sky matrices, `+0x4e08` cloud density, `+0x4d60` ptr | session clock / ambient manager |
| `[0x1462bc7d0+0x4d60]` | `141e679a0` | `+0x48` `cTimer`, `+0x3c` frame ms, `+0x7ac…+0x7b4` AO, `+0xba0/+0xba4` wetness/rain, `+0x7b8…+0x7e0`, `+0x4d28/+0x4d2c` | active `CAmbientSettings` |
| `0x1462d7748` (RSI) | `141e678c9` | `+0x388` RT override, `+0x3c8` crop, `+0x3d8` `cRealTimer`, `+0x3e8` frame counter, `+0x306/+0x308/+0x310` flags | frame state |
| `0x1462bc5e0` | `141e6835c` | `+0x34` gamma, vtable `+0x58` back-buffer size | device |
| `0x1462bc5e8` (r9) | `141e67d36` | `+0x124`, `+0x194`, `+0x195` | engine settings |
| `0x1462bc780` | `141e683a0` | `+0x328` mip-bias strength | |
| `0x1462bc758` | `141e68416` | `+0x138` `cTerrainSize`, `+0x148` `cTintUVScale`, `+0x150…+0x174` grass/grit/cliff/slush | terrain scene |
| `0x1462bc748` | `141e684d1` | `+0x14` `cPhysicalWaves`, `+0x24…+0x30` absorption/caustics/depths | water |
| `0x1462bc7c8` (rdx) | `141e67f91` | `+0x28` wind strength, `+0x2c/+0x30` direction, `+0x14`, `+0xc` weather | wind/weather |
| `0x1462bc708` | `141e67e10` | `+0xa8` probe texture, `+0x130`, `+0x134…+0x13c` LSAO/GI | probe grid |
| `0x1462bc6e8` (RCX) | `141e68509` | `+0x11c` display mode, `+0x120…+0x13c` overrides, `+0x140`, `+0x141` filmic, `+0x144/+0x148` | **terrain-scene object** (ctor `0x141d887f0`, vtable `0x1451fcd60`: `PrepareTerrainObjects` `0x141da1a20`, `ReleaseTerrainObjects` `0x141d89c30`, `AddTerrainObject` `0x141da1a60`, `RemoveTerrainObject` `0x141da1ac0`, `DeleteTerrainObject` `0x141d84760`) — not a "debug override" singleton (§C) |
| `0x1462bc740` | `141e68121` | `[+8]+0xb8`: `+0x18` undiscovered height, `+8/+0xc/+0x10` colour `pow(x,2.2)*4` | undiscovered |

Constants: `0x14550d868` 1.0 (`141e67997 MOVSS XMM15`), `0x14550d614` and `0x14550d700` (§2.4), `0x14550dbec` ×4
(`141e67d2d`), `0x14550da78` 2.2 (`141e680f7 MOVSS XMM9`, restored `141e68422`), `0x14550d604` 0.2 (`141e68605`),
`0x14550da48` 2.0 (`141e683b4`), `0x14550d460` ms scale, `0x14550df94` wind wrap.

### 2.3 Field map (block offset → constant → source → store), all CONFIRMED

| block | constant | source / formula | store |
|---|---|---|---|
| `+0x00` | `cTimer` | `[ptr+0x48]` | `141e679ad` |
| `+0x20` / `+0x30` | `cTimeOfDay` / `cDayNight` | `[base+0x4d68]` / `[base+0x4d78]` | `141e67b19` / `141e67b25` |
| `+0x40` / `+0x80` | `cMtxSkyRotDay` / `Night` | `[base+0x4d88…]`, `[base+0x4dc8…]` transposed | `141e67bb7…`, `141e67c9a…` |
| `+0xc0` | `cSkyCloudDensity` | `[base+0x4e08]` | `141e67d61` |
| `+0xc4` | `cSSAOOffset` | 0 when both flag tests pass (SSAO on), else 1 (`constants.fxh:90`) | `141e67df6` |
| `+0xd0`/`+0xd8` | `cBackBufferSize`/`Rec` | target size, 1/size | `141e679de…` |
| `+0xe0/+0xe4/+0xe8` | `cSunAO`, `cAOIntensity`, `cSOIntensity` | `[ptr+0x7ac]`, `+0x7b0`, `+0x7b4`; `cSOIntensity` forced **0** when `[0x1462bc6e8]+0x140 != 0` (`141e685db CMP` / `141e685e2 JZ 0x141e685ee` / `141e685e4 MOV [RDI+0xe8],0`) | `141e67dc8…` |
| `+0xec` | `cDepthBiasFactor` | 1.0, or 0.2 when bit 33 of `[0x1462d7748]+0x310` (`141e685fc SHR RCX,0x21` / `141e68600 TEST CL,1` / `141e68605`) | `141e6860e` |
| `+0xf0` | `cAccumulatedWind` | §2.4 | `141e68057…` |
| `+0xf8`/`+0x100` | `cWindDirection`/`cWindStrength` | `[+0x2c,+0x30]`/`[+0x28]` | `141e67ff3`/`141e68003` |
| `+0x104/+0x108/+0x10c` | `cScreenReflectEnabled`/`ResFactor`/`FrameCounter` | 0/1, `[0x1462bc798+0x70]+0xc`, `[0x1462d7748]+0x3e8` | `141e68100`, `141e6810f`, `141e6811b` |
| `+0x110` | `cWetness` | `saturate([ptr+0xba0]+[weather+0x14])` (`141e68022 ADDSS`, `141e6802c MAXSS`, `141e68038 MINSS`) | `141e68045` |
| `+0x114` | `cRainDensity` | `saturate([ptr+0xba4]+[weather+0xc])` (`141e68070 ADDPS`, `141e68078`, `141e6808c`) | `141e68091` |
| `+0x150`/`+0x154` | `cGlowBrightness`/`cNightGlowBrightness` | `[RBX+0x150]` (`141e681e7`) / `[RBX+0x154]` (`141e6820c`) | `141e68206`/`141e68212` |
| `+0x130/+0x140/+0x150/+0x160` | `cLgtDirection`, `Inv`, `Bound`, `Uncapped` | `[+0xb0]`, `[+0xbc]`, `[+0xc8]`, `[+0xd4]` | `141e68220…141e6829c` |
| `+0x14c` | `cLgtCamBoundActive` | byte `[0x1462bc798]+0x138` as 0/1 (`141e68250 CMP byte ptr [RBX+0x138],0`) | `141e68262` |
| `+0x15c` | `cPrefilteredCubeMapLerpFac` | §2.4 | `141e67db3` |
| `+0x16c` | `cPrefilteredSpecCubeSizeLog2` | `[+0x13c]` | `141e68318` |
| `+0x170` | `cLgtAmbient` | `141e682a2 MOVSD XMM0,[RBX+0xe0]`, `141e682b2 MOV EAX,[RBX+0xe8]` | `141e682aa`, `141e682b8` |
| `+0x17c` | `cLightingDisplayMode` | `141e68598 MOV EAX,[RCX+0x11c]` | `141e6859e` |
| `+0x180` | `cLgtDiffuse` | `141e682be [RBX+0xec]`, `141e682ce [RBX+0xf4]` | `141e682c6`, `141e682d4` |
| `+0x18c` | `cExposure` | `141e68322 MOV EAX,[RBX+0x140]` | `141e68328` |
| `+0x190` | `cToneMappingEnabled` | `141e6832e [RBX+0x144]` | `141e68334` |
| `+0x194` | `cToneMappingMaxLinear` | `141e6833a [RBX+0x148]` | `141e68340` |
| `+0x198` | `cToneMappingWhite` | `141e68346 [RBX+0x14c]` | `141e6834c` |
| `+0x19c`/`+0x1a0` | `cInvGammaAdjusted`/`cGammaAdjust` | §2.4 | `141e68376`/`141e68393` |
| `+0x1a4…+0x1ac` | `cUpscaleFactor`, `MipBias`, `MipBiasGrad` | §2.4 | `141e683a7`, `141e683dc`, `141e6843b` |
| `+0x1f0` | `cMtxEnvironmentRotation` | `[+0xf8…+0x128]` copied | `141e682e1…` |
| `+0x250`/`+0x258`/`+0x25c` | `cOverrideDiffuseColor` xy/z, `cOverrideDiffuseEnabled` | `[0x1462bc6e8]+0x124` (8 B), `+0x12c`, byte `+0x120` | `141e6856c`, `141e6857a`, `141e68528` |
| `+0x260…+0x26c` | `cOverrideGlossinessEnabled`, `MetallicEnabled`, `MetallicValue`, `GlossinessValue` | bytes `+0x138`, `+0x130`; dwords `+0x134`, `+0x13c` | `141e68542`, `141e6855c`, `141e68592`, `141e68586` |
| `+0x270` | `cFilmicToneMapEnabled` | byte `[0x1462bc6e8]+0x141` ? 1.0 : 0.0 (`141e685a4 CMP`, `141e685ab JZ 0x141e685b1`, `141e685ad MOVAPS XMM8,XMM15`; fall-through 0 from `141e67cec XORPS XMM8,XMM8`) | `141e685b1` |
| `+0x274`/`+0x278` | `cSunCamAmbientFactor`/`cSunCamAngleSharpness` | `[0x1462bc6e8]+0x144`/`+0x148`, ctor 1.0 (`141d88969`, `141d88973`) | `141e685c9`/`141e685d5` |
| `+0x2a0`/`+0x2a4` | `cProbeFading` | literals 60.0, 8.0 | `141e67e8d`/`141e67e97` |

`cAmbient…` widths: `cLgtAmbient` is float3 ending `+0x17B`; `+0x17C` = `cLightingDisplayMode` — independent layout check.
`cDarkeningFactor` is **not** in `cbPerFrame`: `cbPostEffect` (`constants_posteffect.fxh:12`, `:64`), used
`posteffect_aa_bloom.fx:377`, `:461` (§5).

**Glow / night-glow producer (CONFIRMED, 2026-11-28).** `0x141e79570` writes three fields:
- `+0x150 cGlowBrightness = pow([ambient+0xc28], 2.2)`;
- `+0x154 cNightGlowBrightness = pow([ambient+0xc2c], 2.2)`; the live **2.44006 = 1.5²·²**
  (`emu 0x1443fe4c0 XMM0=1.5 XMM1=2.2` returns 2.44006; the literal `0x400ccccd` is 2.2);
- `+0x13C cPrefilteredSpecCubeSizeLog2 = floor(ln(cubemap+0xac) / ln(2))` — the selected day/night sky
  cubemap by `cDayNight.y - 0.5` (`param_1+0x2a8` vs `+0x2b8`), `FUN_144999210` = `ln` (`emu 2.0` →
  `0.693147`), `FUN_14499c6a4` = `floor` (`emu 2.3` → `2.0`).

The earlier attribution of `+0x13C` to night glow is **withdrawn**: `+0x13C` is the spec-cube log2 size;
the night-glow value is `+0x154` (and the doc row above now uses `+0x150/+0x154`).

**Wind source (CONFIRMED 2026-11-28).** The `[+0x2c,+0x30]`/`[+0x28]` source object is the weather
singleton `[0x1462bc7c8]`; ctor `FUN_141e73650` initialises direction **`(1,0)`** (`+0x2c = 1.0`,
`+0x30 = 0`) and strength **0** (`+0x28 = 0`), clock `+0x3c = 0`. When the ambient document has no
`<WindDirection>`, the engine therefore falls back to **`(1,0)`**, not zero; `<WindStrength>` in the
ambient is **not** `cWindStrength` (it feeds `cWaveWindSpeed`). The live values come from
`<WeatherFeature><Wind>` animation, not from the ambient fields.

### 2.4 Formulas

* **`cPrefilteredCubeMapLerpFac`**: `141e67d70 y = cDayNight.y - 0.25`, `141e67d89 y *= 4`, `141e67d81 z = cDayNight.z - 0.5`,
  `141e67d8e z += z`, `141e67db3 = 1 - (saturate(y)+saturate(z))` (`MINSS` `141e67d9d`/`141e67da2`). Matches the commented
  formula `functions_pbr_lighting.fxh:33` (moved to C++): two sources. The viewer's `PrefilteredCubeSelection.Select` with
  a `1/13` half-width is unconfirmed (`1/13` occurs in no cited shader line).
* **Gamma**: `141e6831e MOVAPS XMM1,XMM15` (1.0); `141e68352 CMP [RSI+0x388],0` / `141e6835a JNZ 0x141e68376`;
  `141e68363 MOVSS XMM0,[RAX+0x34]`; `141e68368 SUBSS XMM0,XMM15`; `141e6836d ADDSS XMM0,XMM9`; `141e68372 DIVSS XMM1,XMM0`;
  `141e68376` store; `141e6837e`/`141e68386 JNZ 0x141e6838f`; `141e68388 MULSS XMM1,XMM9`; `141e6838d JMP 0x141e68393`;
  `141e6838f MOVAPS XMM1,XMM15`; `141e68393` store. So `inv = 1/(g - 1 + 2.2)`, `cGammaAdjust = inv·2.2`, both 1 when the
  RT override is set. At `g = 1.0` (live): `inv = 0.4545`, `cGammaAdjust = 1.0` (identity only at `g = 1`). The source's
  mid-text slip "`1/3.2` … 0.6875" is wrong and withdrawn (§C).
* **Upscale**: `U = sub_141ee3200()`; `bias = (1 - 2^(U-1))·[+0x328]`; `grad = 1/(log2(1 - (1-2^(U-1))·[+0x328]) + 1)`;
  `sub_1443fe4c0` read as pow (INFERRED). `constants.fxh:145`: factor 1.0 with FSR off → bias 0, grad 1 (viewer has no FSR).
  OPEN: `sub_141ee3200` returns 1 with FSR off.
* **Wind**: `t = [ptr+0x3c]·0.001`; `accum += dir·strength·t`; wrap `accum -= floor(accum/10000)·10000` when
  `accum.x > 10000` or not `accum.y <= 10000`.
* Exposure and the tone-map triple: single load/store, no `MULSS/DIVSS/MINSS/MAXSS` between `141e68322` and `141e6834c`.

### 2.5 The filmic byte `[0x1462bc6e8]+0x141`

Effect (`posteffect_aa_bloom.fx:367-394`, same at `:452-478`): filmic on replaces `× cExposure` + `ToneMappingLite`
(`:385-394`) with `FilmicToneMapping`. Ctor `0x141d887f0`: `141d88809 XOR ESI,ESI`, `141d88962 MOV word ptr [RDI+0x140],SI`
(zeroes `+0x140` **and** `+0x141`), `141d88969`/`141d88973` = 1.0 (`0x3f800000`), `141d8897d` publishes after. All 56
code refs to `0x1462bc6e8` (48 functions) only read `+0x141`. Image-wide scan of `C6 /0` and `88 /r` byte stores over
`.text` (`0x140001000..0x144ec8fff`) and `.text1` (`0x14682d000..0x159a29fff`):

| instruction | function | same object? |
|---|---|---|
| `0x14020b0c4 MOV byte ptr [R13+0x141],0x1` | `FUN_14020ac10` (`14020ac29 MOV R13,RCX`, after `CALL 0x14020a8c0`, epilogue `14020b0cc`) | not established |
| `0x1403ee812 MOV byte ptr [RSI+0x141],DIL` | `FUN_1403ee740` (`1403ee757`, then `1403ee820 CALL 0x1403db7b0`) | not established |
| `0x14148d155` | `FUN_14148ced0` copy ctor `[R12+0x138…0x142]` | copy only |
| `0x14246a7ea` | `FUN_14246a7a0`, `14246a7c4 XOR EDI,EDI`, `RAX = [[0x1462d5b98]-8+0x100]` | no |
| `0x14452d907` | `FUN_14452cde0` copy | copy only |
| `0x1418ca8e3` | `FUN_1418ca3b0` stack frame | no |
| `0x140ca75e6`, `0x140ca775b` | `FUN_140ca74f0`, `140ca7500 LEA RBP,[RSP-0x1f0]` stack local | no |

Verdict: shipped frames have `cFilmicToneMapEnabled = 0` (CONFIRMED); the two setters exist but reaching the global's
object is NOT PROVEN (`FUN_14020ac10` has 18 byte-level call sites, 3 `jmp rel32`; teardown shape, INFERRED). Viewer: keep 0.

### 2.6 Brightness producers NOT FOUND

The light/post block `+0xb0…+0x157` is zeroed at construction and **its producer of `+0x140…+0x14c` (exposure/tone) was
not found**: 22 refs to `0x1462bc798` (16 functions) — only `0x141e43a90` writes it (`+0x18…+0x40`, `0x141e448df…0x141e44901`);
`UpdateFrameConstants` `0x141e670d0` writes `+0x138…+0x174` of `[0x1462bc758]` (decompiler `lVar1 + 0x140` there is the
terrain scene — a trap); raw disp32 scan `{0x140,0x144,0x148,0x14c}`: 1224 / 75 / 1036 / 72 hits in `.text`,
uncorrelated. Next: resolve vtable `0x145207e18` slot writing `+0x140`. The data source is the local document's
`<Exposure>`, `<ToneMappingEnabled>`, `<ToneMappingMaxLinear>`, `<ToneMappingWhite>` (`Moderate_01`: 0.63 / 1 / 0.8 / 1.3).
`0x141d57630` only appends a 16-byte element to `this+0x378/+0x380/+0x388` (one caller `0x141d5de9f` in `0x141d5dcb0`):
not a light-direction producer.

**Scan run 2026-11-28 (still NOT FOUND).** The singleton is `[0x1462bc798]`, vtable `0x145207e18`. The
vtable's code slots were decompiled — 0 `0x141e77f40`, 3 `0x141e78050`, 4 `0x141e78c80`,
5 `0x141e78e70`, 8 `0x141e78ed0`, 12 `0x141e794b0`, 15 `0x141e78ef0`, 17 `0x141e79460`,
19 `0x141e76e80`, 20 `0x141d8cd10`, 22 `0x141e76f30`, 23 `0x141e77090`, 24 `0x141e77170`,
27 `0x141e771a0`, 39 `0x141e77840` — and **none stores to `+0x140/+0x144/+0x148/+0x14c`**. The 22 code
refs to the singleton are reads; `0x141e680dd` loads it into RBX and fills `+0xb0…+0xf4`, not the
exposure/tone quad. `UpdateFrameConstants 0x141e670d0` writes `[0x1462bc758]+0x138…+0x174` — the terrain
scene, not `[0x1462bc798]` (the earlier trap). The data source is still the local document's `<Exposure>`,
`<ToneMappingEnabled>`, `<ToneMappingMaxLinear>`, `<ToneMappingWhite>`; the code path that copies them into
`[0x1462bc798]+0x140` is **NOT FOUND** after this scan. Next lead: the ambient-document object at `+0xb70`
(reader `FUN_140090960(param_2,"Exposure",param_1+0xb70)`) and its consumer.

**Additional store-pattern scan (2026-11-28, still NOT FOUND).** Byte patterns for stores to `+0x140`:
`F2 0F 11 ?? 40 01 00 00` (MOVSD) **6 hits**, `F3 0F 11 ?? 40 01 00 00` (MOVSS) **22 hits**,
`89 ?? 40 01 00 00` (MOV) **25+ hits**. The `0x141e6823c` MOVSD hit is inside `0x141e680d0`, which fills
`[0x1462bc758]` (the terrain/light pack), not a store to `[0x1462bc798]+0x140`; the other hits are
stack-frame locals (`RBP+0x140`) or unrelated objects. The ambient `<Exposure>` at `+0xb70` remains
confirmed, but the copy into `[0x1462bc798]+0x140` is still **NOT FOUND**.

**Feature conclusion (2026-11-28).** The `+0x140..+0x14c` exposure/tone block is **dead**: no writer (15
vtable slots, 22 singleton refs, MOVSD/MOVSS/MOV store scans) and no consumer/cbuffer copy traced; the
ambient `<Exposure>` at `+0xb70` is read but not propagated. Exposure/tone is therefore **not applied from
this block** in the shipped build (INFERRED from the absence); the viewer's neutral exposure is honest, not
a missing engine constant. The block stays for binary layout compatibility, not as a live feature.

## 3. Atmosphere / scattering

### 3.1 No fog model

The engine has no fog colour/density term. Atmosphere = per-vertex `extinction` + `inscattering` from a horizon/zenith
gradient (`ComputeScattering`, `functions_scattering.fxh:60`). `WeatherFogColor`/`WeatherFogDensity` are a separate
weather-fog-bank effect. The rejected viewer fog `140/360` (§C) had no source.

### 3.2 `cbScattering` and the shader — CONFIRMED (`constants_scattering.fxh:18-33`, `register(b2)`, 0x70 bytes)

| member | offset | | member | offset |
|---|---|---|---|---|
| `cScatteringZenithColor` | `+0x00` | | `cScatteringSunColor` | `+0x30` |
| `cScatteringRelativeCameraHeight` | `+0x0c` | | `cScatteringSunCosOuterAngle` | `+0x3c` |
| `cScatteringHorizonColor` | `+0x10` | | `cScatteringSunFalloff` | `+0x40` |
| `cScatteringCameraHeightFactor` | `+0x1c` | | `cScatteringSunFactor` | `+0x4c` |
| `cScatteringHorizonFalloff` | `+0x20` | | `cScatteringDistanceFalloff` | `+0x50` |
| `cScatteringIntensity` | `+0x2c` | | `cScatteringStart` / `cScatteringFactor` | `+0x5c` / `+0x60` |

Spare dwords `+0x64/+0x68/+0x6c` are not declared. Bound by name `"cbScattering"` (`0x145200600`) at `0x141da35c0`
(sky renderer, corpus line 268174, `FUN_14004f950(auStack_48,"cbScattering")`); vtable `0x1451fbdd0`, slot 13
(`0x1451fbe38`) = `0x141da35c0`, handle at `this+0xA8`, valid flag `this+0xA0` (`0x141da3baf`); slot 12 `0x141da3540`
clears both. `0x141da2760` (slot 27) renders the six sky-cube faces (0x40-byte matrices), not the fill; it shows the CB
protocol `vtbl+0x48(cb,src,size)`, `vtbl+0x38` map, copy, `vtbl+0x40`/`+0x50`.

`SKY_SCATTERING_OPTIMIZATION_FACTOR = float3(0, cCamPosition.y * 0.0008, 0)` (`:12-13`), added to the view direction (`:11`).

`ComputeSkyColorHelper` (`functions_scattering.fxh:9-45`): `horizonColorAmount = 1 - saturate((v.y +
cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor)` (`:16`); `viewDotLight = dot(v, -cLgtDirectionUncapped)`
(`:19`); `illumination = 0.5 + sat³ * (cDayNight.z + cDayNight.w * 1.2)` (`:24`); `horizonLerp = AbsPow(amount,
cScatteringHorizonFalloff) * scatteringDepth` (`:27-28`); `lerp(zenith, horizon, ·) * illumination` (`:31-32`);
`sunColorAmount = saturate(sat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * AbsPow(saturate(cTimeOfDay.y +
cDayNight.w), 0.2)` (`:37`); `sunAmount = AbsPow(depth, 30)` (`:40`); `+= cScatteringSunColor * AbsPow(sunColorAmount,
cScatteringSunFalloff*fallOffFac) * sunAmount` (`:42`). Wrapper `ComputeSkyColor` (`:49-52`, `fallOffFac = 1`).

`ComputeScattering` (`:60-83`): `depth = saturate((dist - cScatteringStart) * cScatteringFactor)` (`:70`); sky colour
(`:73`); `depth = saturate(depth * cScatteringIntensity)` (`:77`); `amount = AbsPow(depth, cScatteringDistanceFalloff)`
(`:79`); `extinction = 1 - amount` (`:81`), `inscattering = amount * sky` (`:82`). Extinction-only overload `:88-93`
(`/ cProjDesc.y`, `:91-92`). `ApplyScattering` (`:99-128`): non-volumetric `sample = 0.5` (`:124`) so `color = color*E + I`
(`:127`); `VOLUMETRIC_SCATTERING` 10-tap `cNoiseTex3D` march (`:101-125`) is in no shipped variant or decoded define table
(`docs/anno1800/tools/SHADER-DECODE.md:72-77`). Helpers `functions.fxh`: `ToFloat3` `:8`, `AbsPow` `:27-30`, `LinearStep`
`:78`, `GammaToLinear` `:107-109`, `LinearToGamma` `:115-117`.

Call sites (in the surface shaders, not a post pass): terrain VS `terrain.fxh:610` (interpolators `terrain.fxh:500-501`,
`Extinction` TEXCOORD(8), `Inscattering` TEXCOORD(9)); terrain PS `terrain.fxh:1712`, alpha `terrain.fxh:1717-1718`
(`*= saturate(Extinction.x)`), also `708-709`; ocean VS `water_ocean.fx:212`, PS `water_ocean.fx:702`, `[centroid]`
interpolators `:69-70`; sky PS `sky.fx:48-55` with `scatteringDepth = (1,1,1)`.

Non-`cbScattering` inputs (`cbPerFrame` b0 `constants.fxh:78`, `cbCamera` b1 `:212`): `cTimer` `:81` `+0x00`;
`cTimeOfDay` `:83` `+0x20` (x time, y IsDay, z DayProgress, w NightProgress); `cDayNight` `:84` `+0x30`; `cLgtDirection`
`:128` `+0x130`; `cLgtDirectionUncapped` `:134` `+0x160`; `cLgtAmbient`/`cLgtDiffuse` `:136,138`; `cExposure` `:139`
`+0x18c`; `cCamPosition` `:215` `b1+0x00`; `cProjDesc` `:218` `b1+0x30` (x near, y far, z FOV, w aspect). Packing of the
rest of `constants.fxh:79-180` INFERRED, consistent with three anchors.

### 3.3 `<Atmosphere>` reader `0x141c6e030` — CONFIRMED

Called from `0x141c70b20` (`0x141c7133c LEA RCX,[RSI+0x748]`, `0x141c71346 CALL`); serializer driven by the `+0x91`
read/write flag; each field `LEA R8,[R14+off]` + `CALL 0x140090960` (float), `0x141ceeed0` (float4), `0x140077d90` (bool);
key strings `0x1451e8478..0x1451e8c38`.

| key | `CAmbientSettings` | atm. | evidence |
|---|---|---|---|
| `SlopeScatteringFactor` | `+0x750` | `+0x08` | `0x141c6e055 LEA R8,[RCX+0x8]`, `0x141c6e059 LEA RDX,[0x1451e8490]`, `0x141c6e063 CALL 0x140090960` |
| `ScatteringStartVariance` | `+0x758` | `+0x10` | `0x141c6e068` |
| `ScatteringIntensityVariance` | `+0x760` | `+0x18` | `0x141c6e07b` |
| `ScatteringFallOffVariance` | `+0x768` | `+0x20` | `0x141c6e08e` |
| `HorizonColorVariance` | `+0x77c` | `+0x34` | `0x141c6e0a1` |
| `ZenithColorVariance` | `+0x79c` | `+0x54` | `0x141c6e0b4` |
| `HorizonFallOffVariance` | `+0x7b0` | `+0x68` | `0x141c6e0c7` |
| `SunEnabled` (bool) | `+0x7b4` | `+0x6c` | `renderer.c` 62766 |
| `InvertCloudShadows` / `CloudShadowParams` / `CloudParams` | `+0x7d4`/`+0x7d8`/`+0x7e8` | `+0x8c`/`+0x90`/`+0xa0` | 62767-62769 |
| `SkyCloudDensity` / `Debris` | `+0xaf8` / — | `+0x3b0` / `+0x3b4` | 62770 |
| `Wetness`/`Rain`/`RainGust`/`Snow` | `+0xb00`/`+0xb04`/`+0xb08`/`+0xb0c` | `+0x3b8`/`+0x3bc`/`+0x3c0`/`+0x3c4` | 62772-62774 |
| `WeatherFogDensity`/`WeatherFogColor` | `+0xb10`/`+0xb14` | `+0x3c8`/`+0x3cc` | 62776-62777 |
| `SkyBoxPath`/`CloudBoxDensePath`/`SkyBoxPathNight` | `+0x7f8`/`+0x8f8`/`+0x9f8` | `+0xb0`/`+0x1b0`/`+0x2b0` | 62790-62812 |

No sun-disc angle/falloff/gain key exists. `Moderate_01.xml:31-57`: `SlopeScatteringFactor 1.0`, `ScatteringStartVariance
0.23`, `ScatteringIntensityVariance 0.6`, `ScatteringFallOffVariance 2.2`, `HorizonColorVariance (1.32,…,1)`,
`ZenithColorVariance (0.584314,…,1)`, `HorizonFallOffVariance 1.4`, `SkyCloudDensity 0.44`, `WeatherFogColor
(0.75,0.75,0.77)`, `WeatherFogDensity 1.0`, `Time 0.447917`, `Exposure 0.63`, `ToneMappingEnabled 1`,
`ToneMappingMaxLinear 0.8`, `ToneMappingWhite 1.3`. Over 51 local files the colour variances are always grey triples
with `a = 1`; `neutral_local.xml` sets all seven to 1.0; `uncle_fire_*.xml` `ZenithColorVariance = 0`,
`HorizonFallOffVariance = 0`. `<CloudBoxDensePath>` is empty in all 82 documents. Global graph layout in
`moderate_global_03.xml` (lines): `<AmbientGraph>` 2 (size 11), `<DiffuseGraph>` 71 (13), `<Atmosphere>` 152:
`ScatteringStartGraph` 152 (5), `ScatteringIntensityGraph` 185 (9), `ScatteringFallOffGraph` 242 (5),
`HorizonColorGraph` 275 (14), `ZenithColorGraph` 362 (13), `HorizonFallOffGraph` 443 (6), `SunColorGraph` 482 (13, last).
Scalar graphs carry grey rgb `0.627451` and the value in `c.a` (e.g. `:153-157` `c.a 0.053955`).

### 3.3a Loader chain: folder → document → settings object (CONFIRMED, 2026-11-28, Binary Ninja + Ghidra)

The §3.3 reader is reached only through this chain; every address is an instruction.

```
0x14031d960 / 0x1403bfc40             two callers, same literal
  LEA RDX,[0x145051220]               UTF-16 "data/config/engine/ambientsettings/"
  CALL 0x140051850                    path helper (the shader-path helper of E6.3)
  CALL 0x141dfc590                    load one ambient folder
     0x140052fe0(&s, u"%ls/global/*.xml", base)   0x1452029f0 = "%ls/global/*.xml"
     0x1400c7800(&vec, &s, ...)                   enumerate
     per entry: 0x141dfcc80(base, entry)          global document reader (graphs)
     0x140052fe0(&s, u"%ls/local/*.xml", base)    0x1452029d0 = "%ls/local/*.xml"
     per entry: 0x141dfdb50(base, entry)          local document reader
```

`sub_141dfdb50` (Binary Ninja `bn_function_decompile`) opens the file text as a FileDB document (`0x140074790`
constructor, `0x14007ee90` parse), creates a query (`.?AVNEI`, `0x14008a4e0`), finds the `"AmbientArea"` node
(`0x14008c250(&q, "AmbientArea", 0)`), allocates **0xFB8 bytes** and constructs the ambient-settings object
(live_read.py's `CAmbientSettings`; the type is unnamed) with `0x141168da0`, then calls `FUN_141c72030`. Its
`"Info"` branch runs `sub_141c70b20` (the Water / Atmosphere / GlobalName / cube / fog reader of §3.3) and then
reads `Position` → `+0xFA8` (`0x141c271c0`), `RadiusInner` → `+0xFB0`, `RadiusOuter` → `+0xFB4`
(`0x140090960`), and closes `"AmbientArea"` (`0x14008b280`, string `0x145071188`).

The `"Name"` + `"&lt;"`/`"&gt;"` fragments in the same function are FileDB query operators (strings
`0x145050348`, `0x14504d340`, `0x14504d348`), not XML output — the function reads.

Consequences for the viewer:

- the shipped folder is exactly `data/config/engine/ambientsettings/` with `global/*.xml` (27 in this install) and
  `local/*.xml` (89), the same file set the viewer resolves through its ambient path table; `<GlobalName>` inside
  a local document stays the pointer to its global document (§3.3);
- the settings object is `0xFB8` bytes and the area placement is `+0xFA8/+0xFB0/+0xFB4`; the viewer reads neither
  (irrelevant for a single-island frame);
- this loader fills a **settings object**, not the water manager: the `manager+0x140` descriptor of
  `docs/anno1800/ANNO1800-13-WATER.md` §E7.8 is still not written anywhere found, so that arrow stays open.

### 3.3b Loader callers — PARTIAL (2026-11-29, Binary Ninja)

The loader entry `0x1403bfc40` has **six direct call sites**, and the second entry `0x14031d960` has **none** — it is
reached only as a virtual method. What is proven:

| entry | sites | evidence |
|---|---|---|
| `0x1403bfc40` | `0x1403c4348`, `0x140455169`, `0x140455b03`, `0x14050a78c`, `0x14051d0e5`, `0x1405e3d64` | `bn_function_callers`; every site is inside the listed function |
| `0x1403bfc40` ← `0x140455150` | guard wrapper: `mov rax,[0x1462d6800]; test; je; lea rcx,[rax-8]; test; je; call 0x1403bfc40` | disassembly above |
| `0x140455150` | **vtable method** — data ref from `.?AVOGO::.?AVPHI::VTable` at `0x1450b74b8` (slot `0x1450b74c8`) | `bn_data_xrefs_to 0x140455150` |
| `0x140455a90` | **vtable method** — `.?AVOGO::.?AVPHO::VTable` at `0x1450b77c8` (slot `0x1450b77d8`) | `bn_data_xrefs_to 0x140455a90` |
| `0x14031d960` | **vtable method** — `.?AVPRK::.?AVPRL::VTable` at `0x1450c2678` (slot `0x1450c2680`), and that vtable has **no code reference** | `bn_data_xrefs_to` |
| `0x1403c3d80` | one real chain upward: two callers in `0x1403c43b0` and one in `0x1403c95f0` | `bn_function_callers` |
| `0x14050a780`, `0x14051d090`, `0x1405e3d40` | **no direct callers and no data refs** — registered by pointer or reached indirectly | `bn_function_callers` / `bn_data_xrefs_to` |

The global `0x1462d6800` that guards the `0x140455150` wrapper has no resolved data xrefs in the database either.

**Conclusion:** the *reader* side is complete (file → object → per-key readers, §3.3/§3.3a). The *caller* side is
**not** closed: the immediate callers are known addresses, but they sit behind virtual dispatch into unnamed classes
(`OGO::PHI`, `OGO::PHO`, `PRK::PRL`) and pointer-registered callbacks, and no path up to a UI, session-load or
settings-change entry has been established. Any claim that the loader's trigger is known would be invention.

#### Class architecture behind the loader entries (2026-11-29, BN + byte scan)

Binary Ninja's data xrefs reported none for these vtables, so the references were found by scanning `.text`/`.text1`
for RIP-relative `LEA`/`MOV` encodings (`8D/8B` with modrm `05`). Six references exist, and the containing functions
are constructors/factories — all reached through vtable slots, not direct calls:

| vtable | written by | containing function | shape |
|---|---|---|---|
| `.?AVPRK::.?AVPRL::VTable` at `0x1450c2678` (slot `0x1450c2680` = loader entry `0x14031d960`) | `0x14031d840` | `0x14031d840` | constructor: writes `.?AVPRL::\`vftable'{for .?AVPRK}` at `[0]` and `{for .?AVPRM}` at `[1]` |
| same | `0x1402a4d80` | `0x1402a4d80` | type **factory**: switch over `≤ 0x99` ids, allocates objects (`sub_1443d5968(0x90)` etc.) |
| `.?AVPRM::.?AVPRL::VTable` at `0x1450c2650` | — | `0x1407061a0` = **thunk** `return sub_14031d840(arg1 - 8, …)` | the constructor is registered as a **factory slot** in the `PRM` interface |
| `.?AVOGO::.?AVPHI::VTable` at `0x1450b74b8` | `0x140455180` | `0x140455180` | constructor: `*arg2 = &.?AVPHI::\`vftable'{for .?AVOGO}` |
| `.?AVOGO::.?AVPHO::VTable` at `0x1450b77c8` | `0x140455b20` | `0x140455b20` | constructor: allocates **0x38 bytes**, writes the vtable, inits two members |
| `.?AVOGO::.?AVPGY::VTable` at `0x1450b7250` (slot `0x1450b7260`) | — | `0x140454fd0` = **thunk** `return sub_1403c9950(arg1 + 8)` | `0x1403c9950` builds `PHJ` objects; the thunk is a `PGY` factory slot |

So the loader is a method of `PRL` (an implementation of the `PRK`/`PRM` interfaces), created through a **factory
vtable slot** (`0x1450c2650` in `PRM::PRL`), and the `OGO` side (`PHI`/`PHO`/`PGY`) follows the same pattern. The
call graph above the loader is therefore interface dispatch, and the concrete call site that *asks for* the object has
not been located; the classes are named, the trigger is not.

One negative result is worth recording: the type factory `0x1402a4d80` has **349 callees and none of them is the `PRL`
constructor** (`0x14031d840`) or either loader entry — its reference to the `PRL` vtable is therefore a **type test**
(comparing an object's vtable pointer), not a construction. So the factory does not create the object that owns the
loader.

A second negative: a qword scan of **every non-code section** for the five vtable addresses (`0x1450c2678`, `0x1450c2650`,
`0x1450b74b8`, `0x1450b77c8`, `0x1450b7250`) found **no data occurrence** — there is no static interface-registry table
that names these classes, so the trigger cannot be recovered by following a registration table. It has to come from
runtime dispatch, which is where this line of investigation stops.

### 3.4 Per-frame evaluator `0x141c6e610` — CONFIRMED

Called from `0x141c719f0` (`renderer.c` 65269) as `(this+0x748, time, blend, prevTime)`; bodies `0x141c6e642`,
`0x141c6e71e`, `0x141c6e90e`. Writes each evaluated graph into the gap before a variance field and multiplies by the
field 4 bytes after it (sites `0x141c6e72a`, `0x141c6e749`, `0x141c6e795`, `0x141c6e7c3..`, `0x141c6e85a..`,
`0x141c6e8db`):

```
P[0x0c]  = AmbientGraph.a            × P[0x10] (ScatteringStartVariance)
P[0x14]  = DiffuseGraph.a            × P[0x18] (ScatteringIntensityVariance)
P[0x1c]  = ScatteringStartGraph.a    × P[0x20] (ScatteringFallOffVariance)
P[0x24..]= ScatteringIntensityGraph  × P[0x34..] (HorizonColorVariance)
P[0x44..]= ScatteringFallOffGraph    × P[0x54..] (ZenithColorVariance)
P[0x64]  = HorizonColorGraph.a       × P[0x68] (HorizonFallOffVariance)
P[0x70..]= ZenithColorGraph          (no multiplier: 0x141c6e9d0 … 0x141c6ea06 MOVUPS [R11+0x70])
```

Smoothing: if the clock moved < 1/12 (`0.083333336`), `P = old(1-w) + new·w`, `w = saturate(1 - |Δt|/0.083333336)`.
`HorizonFallOffGraph`/`SunColorGraph` are not evaluated here. Area scale/add/interpolate: `0x141c6feb0` / `0x141c704e0` /
`0x141c6dc20`. The block is rewritten each frame by the weather blend `0x141e74096` (`0x141e74622 MOVSS [RBX+0x7e8],XMM2`).

### 3.5 The fill `0x141da2ef0` — CONFIRMED (one writer)

Block `(*0x1462bc638)+0xd0..0x13f` (`0x141da2f02 MOV RDI,[0x1462bc638]`); upload `0x141da34c3 MOV RCX,[RDI+0xc8]` /
`0x141da34db CALL 0x141e0d200` (`vtbl+0x48(src+0x10, 0x64)` then map/copy; RDEF `ByteWidth` 0x70); skipped when
`0x141da30bc CMP byte ptr [RDI+0xc0],0` / `JZ 0x141da352c`. Body `0x141da2f12..0x141da3537` (`.pdata` `0x1da2ef0..0x1da2f12`,
fragments `0x1da2f12`, `0x1da3077`, `0x1da30d0`, `0x1da352c`; `scat_dump.py 141da2e00 141da3600` = 8 fragments / 3,404
bytes / 785 rows; atmosphere fragment `0x141da30d0..0x141da352c`, 0x45c bytes, 187 rows); prologue `SUB RSP,0x120`. Not in
any vtable; two `rel32` callers right after the `cbPerFrame` fill: `0x141d573b3` (in `0x141d57320..0x141d573cd`) and
`0x141e67157` (in `0x141e670d0..0x141e67165`); caller gate `[obj+0x151]`, `[+0x40]`, `[+0xa0]`. Only four RIP sites touch
`0x1462bc638` (`0x141c3e920` factory with a 26-case jump table; the fill; `0x141dc2670` sky pass `0x141dc2688`/`0x141dc2694`
tests `[R14+0x151]`; `0x141e74096` reads `[RDI+0xd0]`). Sibling `0x141da2e10` (vtable slot 29 at `0x1451fbeb8`;
`0x141da2ea0` slot 34 at `0x1451fbee0`) zeroes `[RCX+0x130]`, no `rel32` caller — differently owned instance (INFERRED).

Inputs: `RBX = *(0x1462bc7d0)+0x4d60` (`0x141da30c9`, `0x141da30eb`); camera `*(0x1462bc808)` (`0x141da3297`); weather
`*(0x1462bc7c8)` (`0x141da32a1`); render context `*(0x1462d7748)` (`0x141da332e`); mirror `[0x1462bc638]+0xd0`.

| dword | formula | instructions |
|---|---|---|
| zenith `+0x00` | `powf(state+0x82c..0x834, 2.2)` | `141da3171-31ab` |
| horizon `+0x10` | `powf(state+0x80c..0x814, 2.2)` | `141da310d-3165` (`0x141da3136`, `0x141da314f`, `0x141da3165 CALL 0x1443fe4c0`) |
| sun colour `+0x30` | `powf(state+0x858..0x860, 2.2)` | `141da31bc-31f0` |
| horizon falloff `+0x20` | `state+0x84c · (1, 0.9, 0.75)` | `+0xf0/+0xf8` stores |
| sun cos outer `+0x3c` | `cos(state+0x86c)` | `141da3236 CALL 0x144999cf0` |
| sun factor `+0x4c` | `state+0x854 ? 1/(cos(state+0x868) - cos outer) : 0`; 0 when `sky+0x13c & 2` | `0x141da323b CMP byte ptr [RBX+0x854],0` |
| sun falloff `+0x40` | `state+0x870` broadcast | |
| rel. camera height / factor | `camera+0x14 / camera+0x144`, `1/(h+1)` | `+0xdc/+0xec` |
| **intensity `+0x2c`** | `(1 - state+0x7f0 · cb+0x68) · state+0x7fc` | `0x141da3389 MOVSS XMM1,[RBX+0x7fc]`, `0x141da33a2 MULSS XMM11,[RDI+0x138]`, `0x141da33c1 SUBSS`, `0x141da3470 MULSS`, **`0x141da34a3 MOVSS [RDI+0xfc],XMM7`** |
| **distance falloff `+0x50..0x58`** | `max(state+0x804, 0.01)·(1, 0.9, 0.75)` | `0x141da337a`, `0x141da3391 MAXSS [0x14550d4bc]`, `0x141da33b5`, `0x141da3402 MULSS XMM3,XMM13`, `0x141da33d9 MULSS [0x14550d7ac]`; stores `0x141da34ab`/`0x141da34b3`/`0x141da34bb` |
| **start `+0x5c`** | `trunc(trunc(50·(1-clamp))·state+0x7f0) + camera+0x140`; `= camera+0x144` unless `(+0x304 bit10) AND NOT(+0x308 bit10)` | `0x141da32ab`, `0x141da32d8`/`0x141da32e0`/`0x141da32e5`, `0x141da32e9`/`0x141da32f1`/`0x141da32f6`, `0x141da32fa/b01`, `0x141da3305`, `0x141da3309`, `0x141da330d MULSS [0x14550dd90]`, `0x141da3315`, `0x141da331d`, `0x141da3320`, `0x141da3325`, `0x141da3335`, `0x141da3339 ADDSS [RCX+0x140]`, `0x141da3342..3358`, `0x141da335b JNZ 0x141da3361`, `0x141da335d MOVAPS XMM8,XMM3`; **`0x141da34ca MOVSS [RDI+0x12c],XMM8`** |
| **factor `+0x60`** | `d = far - start - 5; d > 0 ? 1/d : 0` | `0x141da324e XORPS`, `0x141da32be MOVSS XMM3,[RCX+0x144]`, `0x141da3361 SUBSS`, `0x141da3366 SUBSS [0x14550dc14]`, `0x141da336e COMISS`, `0x141da3371 JBE 0x141da337a`, `0x141da3373/76`; **`0x141da34d3 MOVSS [RDI+0x130],XMM6`** |

`clamp = saturate(max(state+0xba4 + w(+0xc), state+0xbac + w(+0x8)))`. Constants (`pe_floats.py`): `0x14550d4bc` =
0.009999999776482582 (`0x3c23d70a`), `0x14550d7fc` = 0.8999999761581421 (`0x3f666666`), `0x14550d7ac` = 0.75
(`0x3f400000`), `0x14550dd90` = 50.0 (`0x42480000`), `0x14550dc14` = 5.0 (`0x40a00000`), 2.2, 1.0. `camera+0x140/+0x144`
= near/far INFERRED (copied with view `+0x158` and projection `+0x218` by `0x141e47275`/`0x141e47285`; eye `+0x10/+0x14/+0x18`,
FOV `+0x13c`, `ENGINE-TERRAIN-SCENE-GRAPH.md:214`). `cbScattering+0x68` (`find_field_sites.py 1462bc638 138`: 3 rows, all
reads — `0x141da33a2`, `0x141e746c4`, `0x141e74814`) is never written; allocator `0x1443d5968` not a calloc by inspection
→ viewer uploads 0 and prints `RO-ATMOSPHERE-CB68`.

**State object.** `0x141c5e270` allocates `0x4d38` (`MOV ECX,0x4d38` / `CALL 0x1443d5968`, at `0x141c5e296`), ctor
`0x141dbaf40` (vtable `0x1451fa690`, four `0xfa8` sub-objects at `+0xa0/+0x1048/+0x1ff0/+0x2f98`); manager vector
`+0x10/+0x18` (`0x141c5e2f6`, `0x141c5e300`); selector `0x141c5e340` (`0x141c5e35e CMP`, `0x141c5e367 LEA RCX,[R8+0x28]`,
`0x141c5e36b MOV [R8+0x4d60],RCX`).

**State → `<Atmosphere>`: `+0xa0` offset correspondence (INFERRED).** `+0x7f0` = `SlopeScatteringFactor`; `+0x7fc` =
`P[0x14]` (DiffuseGraph × ScatteringIntensityVariance); `+0x804` = `P[0x1c]`; `+0x80c..` = `P[0x24..]` (horizon colour);
`+0x82c..` = `P[0x44..]` (zenith); `+0x84c` = `P[0x64]`; `+0x854` = `SunEnabled` (byte test); `+0x858..` = `P[0x70..]`
(sun colour); `+0x868/0x86c/0x870` = keyless sun disc; `+0xba4` = `Rain`, `+0xbac` = `Snow`. One constant for eight
fields and three distinctive ones make it credible, but no instruction transfers them. Under it the shader's horizon
colour comes from the ScatteringIntensityGraph slot and the sun colour from the ZenithColorGraph slot — the same
single-slot shift as §3.4. Colour assignment **not** independently confirmed.

**Producer of `state+0x7f0/+0x7fc/+0x804` NOT FOUND.** Scans: (1) all refs to `0x1462bc7d0` (**224 sites, 206
functions**) — 0 rows with those displacements; (2) `scat_store.py` — **694,102 stores** over `.text` 0x4ec8000 +
`.xtext` 0xf8b400 + `.text1` 0x131fc600 = **419,756,544 bytes**, span rule, SIB included: overlaps 13/12/9 belong to
`0x141ea5510` (4-entry stride-`0x50` table `[R15+0x744]`…`[+0x834]`, `0x141ea5b8f..0x141ea5cc9`, `0xbf800000` padding,
writes `[R15+0x80c]` integer 0) and `0x141e74096`; (3) `--require` intersections: only the fill and `0x141ea58f1`;
(4) exact disp `0x000007f0` (`480` in `.text`, `11` in `.xtext`) and `0x000007fc` (`46`/`5`). Likely an interior base,
memcpy or indexed loop.

### 3.6 Worked values

`Moderate_01` + `Moderate_Global_03`, `t = 0.447917`, **by-name** pairing: `ScatteringStartGraph.a` 0.301062 (keys
`:159`…`:169`, `0.216095/0.227033`, `0.500000/0.317693`; IMPL doc 0.301066) × 0.23 = 0.0692; `ScatteringIntensityGraph.a`
2.023100 × 0.6 = 1.2139; `ScatteringFallOffGraph.a` 1.540759 × 2.2 = 3.3897; `HorizonColorGraph` (1.1242, 1.2028, 1.2175)
(keys `0.272727`, `0.501490`) × 1.32 = (1.484, 1.588, 1.608); `ZenithColorGraph` (0.19982, 0.68846, 0.98678) × 0.584 =
(0.1167, 0.4022, 0.5766); `HorizonFallOffGraph.a` 9.2913 (keys `0.497019/9.296696`, `0.779433/9.593416`) × 1.4 = 13.008;
`AmbientGraph.a` 2.245734, `DiffuseGraph.a` 2.334548; `SunColorGraph` (2.16471, 2.06118, 1.60000).

`south_america_caribic_01` (`TimeEnabled 0`, `Time 0.447917`, Slope 1.0, StartVar 0.23, IntVar 0.6, FallOffVar 2.0,
Horizon 1.2, Zenith 0.588235, HorizonFallOff 1.0, `SunEnabled 1`, Rain = Snow = Wetness = 0) with `ambient_graph_eval.py`:
ScatteringStart a 0.301061, Intensity 1.840495, FallOff 0.983205, HorizonColor a 1.341573 → (0.8676, 1.1107, 1.2451),
Zenith a 1.495519 → (0.1944, 0.6914, 0.9433), HorizonFallOff 8.728827, SunColor a 2.400000. **Binary** pairing:
intensity 2.334548 × 0.6 = **1.400729**; falloff **0.602122 / 0.541910 / 0.451592**; start `near + 50`; factor
`1/(far - near - 55)`. By-name: intensity 1.104297, falloff base 1.966410 → (1.966410, 1.769769, 1.474808). Example
`near = 1`, `far = 2000`: start 51, factor 1/1944 = 5.14e-4. The old start 0.069 + `1/far` + intensity 0.6 left
extinction ≈ 1 (water `ApplyScattering` a no-op).

### 3.7 Viewer status (2026-11-14, `colony01_l_06_river_01` 1280x720, `--scene-time 100 --warmup 1`, t = 0.4375, near 5.339626, far 1898.164)

| dword | viewer | |
|---|---|---|
| `+0x2c` | **1.393296** (t 0.4375) / 1.400729 at 0.447917 | `0x141da34a3` |
| `+0x50..0x58` | **(0.595470, 0.535923, 0.446602)** / (0.602122, 0.541910, 0.451592) | `0x141da34ab/b3/bb` |
| `+0x5c` | 5.339626 + 50 = **55.33963** (weather NOT FOUND → 0) | `0x141da3315..0x141da34ca` |
| `+0x60` | 1/(1898.164 - 55.33963 - 5) = **5.441218e-4** | `0x141da3361..0x141da34d3` |

Tool cross-check at 0.4375: `DiffuseGraph a = 2.322160`, `ScatteringStartGraph a = 0.297735`. Still INFERRED/omitted:
the `+0xa0` pairing; `cb+0x68`; weather `*(0x1462bc7c8)+0x8/+0xc`; render pair `0x141da3342..0x141da335b` (viewer takes
the computed arm; `ISLAND_SCATTERING_LIVE_START=1` selects `start = far`); near/far = viewer projection.

Frame MD5s (set A, one build): before `B8AEE6CD60A85129BC5D0A90CDF57F86`; binary (default) `CB91E68EF6E3D83579E32C408D2D20FB`;
by-name (`ISLAND_SCATTERING_BYNAME=1`) `F142213B265EC58DE8E0E3940657F9D4`; live start `2CABB6A0C318FE38FBFADA9FF9927111`;
water bypassed `857EEF03C856D8A3FA9D1688928142C3`; `ISLAND_NO_WATER_REFLECTION=1` `961720C5982C94840BDDFBD691A76CD3`.
Set B (final tree, after a concurrent `Waterfall.hlsl` edit): water active `C2C5A8BF2FF601B598A65CEAF3423ADC`, bypassed
`FA10A29FC5E30920987A390259912BAA`. Water term differs in 689,656 px (74.83 %), max delta 64 (+55..57 far sea, +43 mid,
+38 near); land patches identical. Sky rows 0..269 bit-identical at `--pitch 0.20` (diff rows 274..719 only). Binary column
moves island patches (63.5, 73.9, 59.7) → (66.3, 83.9, 88.7), +29 blue (transmission 0.52 at ~500 wu); by-name -1..-3
with +25 sea haze. Default follows the stores; by-name is the A/B arm. The water port docs that still call the water
`ApplyScattering` unimplemented are stale (`Shaders/Water.hlsl`, `water_ocean.fx:702`, `functions_scattering.fxh:60-83`/`99-128`).

### 3.8 Sky pass and clear colour

* `vsSkyBox` `sky.fx:198-212`: `PositionPS = MUL(float4(positionWS,0), cMtxViewProj)`, `:208 z = w - 0.0001`; layout
  `sky.fx:22-26`; `sbSky` `sky.fx:247-254` (ZEnable, ZFunc LESS, no Z write, no blend); `psSkyBox` `:216-234`
  (`alpha = AbsPow(1 - PositionOS.y, 64)`, lerp with `skyBoxColor*2.0`, `:231 a = 1`, `CompressLDR` identity under
  `HDR_ENABLED` — `functions.fxh:85-91`, else `/4.0` `:94-100`); techniques `SkyBoxAtmosphere` (`:312`, `sky.fx:312-325`,
  `RTT_DEFAULT`), `SkyCubeMap` (`:275`, `RTT_SKY_CUBEMAP`, `275-296`, p1 grey 0.6), `Moon` (`:298`, `298-310`); other cited
  ranges `15-19`, `97-101`, `162-183`. Cloud lighting `normalize(cScatteringSunColor)*10` (`functions_sky.fxh:18`; file
  `5-21`, `34-63`).
* Depth clear CONFIRMED: `0x141d60be0` `rd3d::CFrameBuffer12::Create` (`FrameBuffer12.cpp` line `0x6c`): `0x141d60fd7`
  Format from `DAT_1451f5920`, `0x141d60fda MOVSS XMM0,[0x14550d868]` 1.0, `0x141d60fe2`, `0x141d60fe7` stencil 0,
  `0x141d6101a` state 0x10, `0x141d6102d CALL [RAX+0xd8]` CreateCommittedResource; early-out `0x141d60f5b`/`0x141d60f5f JZ
  0x141d6166d`. Colour target is the swapchain buffer, no clear value (`RD3D-DEVICE12.md` §2.13).
* Colour clear is a runtime variable: `RENDERENGINE_SET_CLEARCOLOR` at `0x1451e59b0`, entry 17 of the command-name array
  `0x1451f0d10` (first `MESSAGE_QUEUE_EXECUTE`); its only reader `0x141eb6970` is a debug overlay (`0x141eb6a94`/`0x141eb6b6b`,
  `param_2+0x36590`). The clear call is NOT FOUND: whole-image scan (430,808,600 bytes) of `FF /2` disp `0x178`/`0x180`:
  **233**/**114** hits, **30**/**57** in `0x141c00000..0x142000000`; `0x141de7b60` (`0x141de7d48 CALL [RAX+0x180]` R8D 0xc,
  `0x141de7d6d CALL [RAX+0x178]` R8D 0xd) and `0x141d61fe0` are texture-state transitions; `0x141dc28d0`, `0x141db83c0` not
  decompiled; SIB form (`modrm = 0x94`) not enumerated. `RD3D-TARGETS.md` §10 agrees. Sky pass `0x141dc2670` (registered at
  `0x141c39680`) binds (`vtable+0x50`), IO set `0x141cdd150`, draws (`+0xa8` sky, `+0x98` moon), no clear.
* Because the sky covers every uncovered pixel, the clear never reaches the screen. Viewer `Dx12Viewer.cs:1640`
  `ClearColor = (0,0,0,1)` used at `:6716` — neutral identity; the old placeholder `(140,173,209)` is withdrawn (§C).
  Sky pass binds `cCloudBoxSparse`/`cSkyBoxNight` (`SkyPass.cs:148-150`).
* Pass order (`0x141c389b0` `RegisterPasses`, 70 `FUN_141c3d9f0` calls, `renderer.c` 37049-37127): sky is pass 2 sub 0xb
  ("Sky (after opaque)", 13 of 17), after opaque models/props, before "Transparent Models before Water" and before ocean
  (`0x10`) / inland (`3`) water; post is pass 1, last. Executed by `ExecutePassList` `0x141c42170` over `CRenderEngine+0x348`.
  Full table: `ANNO1800-20-EXE-MAP-TOOLING.md`. Whether "Copy Default" (pass 2 sub 0xc) copies colour+depth: OPEN.

### 3.9 Viewer scattering implementation

`Dx12Viewer.cs:895-926` (`ComputeScattering` per vertex `:897-920`, apply `:926`), interpolators `Dx12Viewer.cs:236-249`,
alpha `Dx12Viewer.cs:735-736`, `cbScattering` root CBV b2 `Dx12Viewer.cs:101-117` (shadow block in dwords 28..47,
`Dx12Viewer.cs:2933-2948`; also `2891-2910`, `2924-2952`). `SkyAtmosphere.Load` parses local + global (`SkyAtmosphere.cs:179-199`,
`Graph(…, null)` to EOF `SkyAtmosphere.cs:185`, `Scalar` `:319-333` divides out the grey, linear upload printed at
`SkyAtmosphere.cs:290`, omissions `SkyAtmosphere.cs:294-301`). `AmbientSettings.cs` spans used: `:30-45`, `:76-90`,
`:120-127`, `:161-178`, `:188-199`, `:196-214`, `:223-240`, `:286-289`, `:294-319`, `:368-394`, `:80-87`. Local keys
`<SunAO>`, `<AOIntensity>`, `<SpecOcclusionIntensity>` (Moderate_01 0.13 / 1 / 0.75, equal to live `cbPerFrame+0xE0`) are
read from the document. The sun disc uses the live MEASURED registers (cos outer 0.99639, factor 283.624, falloff 13);
one live frame had factor 0 (the start = far branch), not generalised.

History (superseded by §3.5, kept as measured evidence): uploading `<SlopeScatteringFactor>` 1.0 straight into
`cbScattering+0x60` with start 0.069 and falloff 3.39 made `extinction = 0`, so the whole island became
`cScatteringHorizonColor` — one colour `(140,143,140)` within ±2/255 on 68.7 % of terrain pixels. The then-viewer rule
`factor = 1/far` used far 610.637 (camera distance 60 + 6 × radius 91.773) → `1.6376e-3`, 1.7 % haze at ~150 wu; that
was a viewer reconstruction printed as `RenderOmission`, never a game value, and is replaced by the fill formula.

## 4. Post chain, tone map and colour grading

### 4.1 Chain — `data/config/engine/posteffects/default.pfx` (196 lines, `default.pfx:12-196`), CONFIRMED

| # | pass | call | shader |
|---|---|---|---|
| 1 | `Bright` | `default.pfx:40` | `posteffect_aa_bloom.fx` t0 |
| 2-5 | `BlurH`/`BlurV`/`BlurH2`/`BlurV2` | `default.pfx:47`, `:51`, `:55`, `:59` | t1-t4 |
| 6 | `BloomCombineAA` | `default.pfx:69` | t5 — eye-adaptation multiply, bloom, darkening, gamma, exposure, tone map, dither, GammaAdjust |
| 7-17 | snowdrift `default.pfx:76`, world_end `:84`, mirage `:92`, fisheye `:100`, blur `:108`, radialblur `:116`, depth_of_field `:124`, godrays `:132`, motionblur `:138`, lensflare `:145`, vignette `:153` | each `if (c…)` | `post/snowdrift.pfx`, `post/world_end.pfx`, … |
| 18 | colorize | `default.pfx:162` | `posteffect_colorize.fx` t0 |
| 19 | **ColorGrade** | `default.pfx:171` | `posteffect_colorgrade.fx` t0 (`RTT_POST_INTERMEDIATE`, `posteffect_colorgrade.fx:78`) |
| 20-21 | debugview `default.pfx:182` (comment `:175`), overdraw `default.pfx:193` (comment `:186`) | | |

### 4.2 `psBloomCombineAA` (non-MSAA `posteffect_aa_bloom.fx:405-501`; MSAA `:340-398` same order)

```
:405  color = DecompressLDR(cTexture2)                         (identity under HDR_ENABLED)
:407-414 if (cUseEyeAdaptation) color.rgb *= cExposureBuffer[0]   (:412)
:419-444 bloom combine (:440)       :447 max(color,0)
:452-455 if (cFilmicToneMapEnabled && cLightingDisplayMode==0) FilmicToneMapping   (OFF, §2.5)
:458-462 if ((stencil & CIRCLE_INTERSECTION_AREA_REF)==0) color.rgb *= cDarkeningFactor  (:461)
:465  LinearToGamma  (literal pow(x, 1/2.2), functions.fxh:115-117)
:473  color.rgb *= cExposure          :475-478 if (cToneMappingEnabled) ToneMappingLite (:477)
:486  FixBanding (blue noise ±1/128, posteffect_aa_bloom.fx:98-102)
:500  GammaAdjust = pow(|x|, cGammaAdjust)  (functions.fxh:123-125; LinearToGammaAdjust :119-121)
then, after optional passes: ColorGrade (default.pfx:171)
```

Exposure and tone mapping run **after** gamma; the LUT runs on the tone-mapped, gamma-encoded, GammaAdjust-ed image
(0..1 domain), so `posteffect_colorgrade.fx:48` uses the colour itself as the coordinate. `FilmicToneMapping`
(Uncharted-2, `functions.fxh:417-435`) is not the live path. `cExposure` is the ambient `<Exposure>` (reader
`FUN_140090960(param_2,"Exposure",param_1 + 0xb70)`, corpus `renderer.c:64948`; `ambientsettings/local/*.xml:86`, values
`0.45…0.93`; `constants.fxh:139` "applied to the final color (before any kind of tone mapping)").

**ToneMappingLite** (`posteffect_aa_bloom.fx:41-89`, `TONE_MAPPING_LITE_PER_CHANNEL` defined `:34`):
`p = -(w(o-1) - o² + o)/(w-1)`; for `x > o`: `o + p(x-o)/((x-o)+p)`. `Moderate_01` (`o = 0.8`, `w = 1.3`): `p = 1/3`,
`tm(x) = 0.8 + (x-0.8)/(3(x-0.8)+1)`, `tm(1.3) = 1.0`.

### 4.3 `cbPostEffect` — `constants_posteffect.fxh:12-65`, block `0x88`, CPU mirror `CPostEffectRenderer+0x50`

| off | field | line | | off | field | line |
|---|---|---|---|---|---|---|
| `0x00` | `cPostBlur` | `:15` | | `0x4c` | `cDoFDebugView` | `:37` |
| `0x04` | `cBloomBias` | `:16` | | `0x50` | `cLensFlareIntensity` | `:40` |
| `0x08` | `cBloomBrightness` | `:17` | | `0x54` | `cLensStarRot` | `:41` |
| `0x0c` | `cDebugViewMode` | `:20` | | `0x58` | `cOverdrawDivisor` | `:44` |
| `0x10` | `cPlayableArea` | `:23` | | `0x5c` | `cUsedLUTTextures` | `:47` |
| `0x20` | `cWindBlendLastParams` | `:26` | | `0x60` | `cLUTWeights` | `:48` |
| `0x2c` | `cWindBlendFactor` | `:27` | | `0x6c` | `cRadialBlurIntensity` | `:51` |
| `0x30` | `cWindBlendNextParams` | `:28` | | `0x70` | `cRadialBlurCenterPS` | `:52` |
| `0x3c` | `cFishEyeStrength` | `:31` | | `0x78` | `cBlurRadius` | `:55` |
| `0x40`/`0x44`/`0x48` | `cAperture`/`cFocalLength`/`cFocusDistance` | `:34-36` | | `0x7c` | `cVignetteAlpha` | `:58` |
| | | | | `0x80`/`0x84` | `cUseEyeAdaptation` (`:61`) / `cDarkeningFactor` (`:64`) | |

Upload `0x141ee7980` `renderer.c:484469` `(*(*plVar9 + 0x48))(plVar9, param_1 + 0x50, 0x88)` with binding at `+0x18`
(`renderer.c:484450`), resolved by `0x141ee6b90` (`renderer.c:483619` `"cbPostEffect"`; LUT textures
`renderer.c:483515/483541/483567`). `CPostEffectRenderer` singleton `0x1462bc690` (`renderer.c:483116`).
`cExposureBuffer` = `constants_posteffect.fxh:75`; LUT declarations `:46-48`, `:71-73` (`Texture3D`).

* **`cLUTWeights` = (1,0,0), `cUsedLUTTextures` = 1** — CONFIRMED (single area). Writer `0x141ee7980`, frame-flag bit 10:
  `renderer.c:484364` `+0xac = (*(DAT_1462bc780+0x238) - *(+0x230)) >> 3`; `:484366` `+0xb0 = 0`; `:484368-484373`
  bind LUT0 and `+0xb0 = **(DAT_1462bc780+0x280)`; `:484375` `+0xb4 = 0`; `:484384` `+0xb8 = 0` (range
  `renderer.c:484364-484389`). Weights from `0x141e43a90`: `renderer.c:378128`/`378129` (`+0xfa8`/`+0xfac`),
  `:378139-378153` (`w = 1 - saturate((d-rIn)/(rOut-rIn))`), normalise only if sum > 1 (`:378406`, `:378412`, `:378426`),
  `:378482` `param_1 + 0xfdc + i*4`; also `renderer.c:378173-378199`, LUT selection `378451-378482` (up to three, paths
  `+0xc94 + i*0x100`, local XML writes the first two). With `originalWeight = 0` (`posteffect_colorgrade.fx:41`) the LUT
  **replaces** the colour. The pointer joining `+0xfdc` to `*(DAT_1462bc780+0x280)` was not located
  (`renderer.c:402070` is a different 4×4 copy); `(1,0,0)` stands by construction.
* **`cDarkeningFactor` = 1.0** with no build grid — CONFIRMED. `0x141ee6030` `renderer.c:483140-483151`: default
  `*(DAT_1462bc698+0x128)`, replaced by `DAT_14550d868` when both begin/end pairs `+400`/`+0x198` (= `+0x190`) and
  `+0x1a8`/`+0x1b0` are equal; `+0xd4` store. Same function writes `cPostBlur` (`CAmbientSettings+0xc0c`), `cBloomBias`
  `+0x54`, `cBloomBrightness` `+0x58`, `cUseEyeAdaptation` `+0xd0`. No darkening key in any config (`enginesettings/`
  `{default,extended}.xml`, 40+ ambient files); exe ASCII `Darken` only `DarkenAtNight`, `DarkenIsVisible`,
  `ShowDarkenBG`. Identity of `DAT_1462bc698` OPEN.
* **`cGammaAdjust`** — §2.4 (instruction-level). In the RT-bound branch the pair is (1,1). Schema registration
  `0x141231cb1 LEA R8,[RSP+0x747]` / `0x141231cb9 LEA RDX,[0x1450ff618]` ("Gamma") / `0x141231cc0` / `0x141231cc8 CALL
  0x1412e19a0`; `GetGamma`/`SetGamma` at `0x14515fb93`; no `<Gamma>` key in shipped `enginesettings`; image scan for
  `2.2f` (`cd cc 0c 40`) / `1/2.2f` (`2f ba e8 3e`) in data sections: 0 hits. Runtime `[0x1462bc5e0+0x34]` value OPEN
  (live read `1.0`, `LIVE-READ-2026-11-06.md`). Other `cbPerFrame` anchors from the corpus: `renderer.c:401772`
  `cViewportCropFactor` (`0xC8`), `renderer.c:401773-401777` back-buffer size (`constants.fxh:93-97`),
  `renderer.c:402061-402071` `cMtxEnvironmentRotation` (`constants.fxh:164`), fallback size `renderer.c:401748-401762`,
  RPH hints `renderer.c:46427`, `0x14550dde8` = 100.0 (air/water quality divisor), `cAirQuality` sign
  (`constants.fxh:203`).
* **`cBlueNoiseTex`** — CONFIRMED. `0x141e66650`: `renderer.c:400928` `L"data/graphics/effects/noise/blue_noise_32.png"`,
  create `renderer.c:400935` (`FUN_141ebca50(DAT_1462bc750, …)`), name `renderer.c:401021`, walk passes
  `renderer.c:401022-401048` (`:401034`), bind `renderer.c:401061`. Siblings `noise_tex_3_16.png` (`:400901` → `:400908`),
  `noise01.png` (`:400910` → `:400917`), `noise_3d.dds` (`:400919` → `:400926`); name objects `0x141e668e7` `cNoiseTex`,
  `0x141e66983` `cNoiseTex2`, `0x141e66a27` `cNoiseTex3D`, `0x141e66adb` `cBlueNoiseTex` (`LEA RDX,[0x14520abb8]`). String
  pool: `0x14520a9c0` (UTF-16 path), `0x14520aa20` `cNoiseTex`, `0x14520aa30`, `0x14520aa40`, `0x14520aa50`
  `data/shaders/include/constants.fxh`, `0x14520aaa0`, `0x14520ab00`, `0x14520ab50`, `0x14520abb8`, `0x14520abc8`
  `cbPerFrame`. Paths are UTF-16 (ASCII scan finds 0). Shipped file `blue_noise_32_0.dds`: 1152 bytes, `dwFlags 0x2100f`,
  32×32, 1 mip, `DDPF_LUMINANCE` `0x20000`, 8 bpp, caps `0x1000`, payload 1024 bytes → `R8_UNORM`; shader
  `TEXELFETCH2D(cBlueNoiseTex, screenPos % BLUE_NOISE_TEX_SIZE, 0).r` (`posteffect_aa_bloom.fx:98`, also
  `functions_shadow.fxh:271`, `:524`, `functions.fxh:873`), `BLUE_NOISE_TEX_SIZE 32` (`constants.fxh:11`), `register(t8)`
  (`constants.fxh:313`). `blue_noise_64_r8g8_0.dds` (64×64) is another texture. Mip-0 suffix rule also for
  `noise_tex_3_16_0.dds`, `noise01_0.dds`.

### 4.4 Colour-grading LUT — CONFIRMED (shader + pixel test)

`psColorGrade` (`posteffect_colorgrade.fx:38-60`; also `65-88`, `41-59`): `originalWeight = 1 - Σw`; up to three
`SAMPLETEXTURE3D(cLUTTexture_i, cLinearClampSampler, originalColor.rgb) * w_i` gated by `cUsedLUTTextures`. 32³ 3-D LUT,
gamma→gamma, clamps at 1.

`data/graphics/effects/color_grading/` (12 PNGs): `color_reference.png` 1024×32, `lut_sample.png` 1024×32,
`moderate_mr.png`/`moderate_tw.png` 1479×815, `colony03_lut_02.png` 1908×1065, `fpp_moderate_01.png`/`_old` 1550×935,
`fpp_south_america_01.png` 1373×935, `ggj_south_america_caribic_01/02.png` 1617×799, `scenario02_lut_rainseason.png`/`_b`
1763×815. Layout: `red = x % 32`, `green = y`, `blue = x / 32`, `channel(i) = round(i·255/31)`. Checks on
`color_reference.png`: `(0,0)=(0,0,0)`, `(31,0)=(255,0,0)`, `(32,0)=(0,0,8)`, `(63,31)=(255,255,8)`,
`(1023,31)=(255,255,255)`. Graded files carry the chart at the top-left `(0,0)-(1024,32)`; `moderate_mr.png`
x=1000 y=0 `(71,12,241)` vs ref `(66,0,255)`, x=1024 y=0 `(50,54,35)` is screenshot, x=1000 y=32 `(131,121,105)`
screenshot. 256 probes: mean |Δ| 17 (moderate), 36 (colony03), 42 (fpp), 52 (scenario02) of 765. Converter
`0x141c89cd0` (6159 bytes) loads `L"data/graphics/effects/color_grading/color_reference.png"` (`renderer.c` 81015) and
tiles 32×32 (`renderer.c` 81030-81107, `param_9 += 0x20`, `uStack_298 += 0x80`, until `0x1002`). Why it loads the
reference image: UNKNOWN. Binding: post renderer `0x141ee6b90` (`renderer.c` 483515, 483541, 483567, `cbPostEffect`
`483619`). Viewer texture: `TEXTURE3D` 32×32×32 `R8G8B8A8_UNORM` (not `_SRGB`), one mip, clamp,
`texel[r,g,b] = png(b*32 + r, g)`, no pre-multiply/resize.

### 4.5 Eye adaptation (auto-exposure) — CONFIRMED algorithm and constants; gate OFF

Algorithm (`data/shaders/fx/eye_adaptation.fx`): luminance `dot(col, (0.299, 0.587, 0.114))`
(`constants_eye_adaptation.fxh:17`, `eye_adaptation.fx:52-55`), `log2` (`:59`), bin
`64·saturate((log - cHistogramMin)/cHistogramRange)` (`:61`, guard `:63`; use 63); `HISTOGRAM_NUM_BINS 64`,
`HISTOGRAM_TILE_SIZE 32`, `NUM_TILES_PER_GROUP 1024`, `HISTOGRAM_VIS_OFFSET 16` (`constants_eye_adaptation.fxh:10-15`).
Pass 1 `csPerTileHistogram` (`:68-123`, `[numthreads(32,32,1)]`, groupshared `:48`, `:107`, writes `:113-122`, source
`cImageOffset + dtID.xy` `:88`); pass 2 `csMergeHistograms` (`:127-149`, 1024 threads, `:144-147`); pass 3
`csCalculateExposure` (`:153-250`): filters `:158`/`:159` (`round(numSamples·filter)`), `binDelta` `:165`, loop
`:173-212` (both budgets shrink `:187-188`, `:190`, `:199`), bin centre `:204`/`:207`, `:215`, target 0.18 `:219`,
`0.18/exp2(avg)` `:221`, clamp `:223`, `cProgressive` `:226`, `:229-233` (`last + (x-last)(1 - exp(-cDeltaTime·speed))`,
speed Down if rising), `cExposureOut[0]` `:237`. `VISUALIZE_HISTOGRAM` (`:239-249`, define commented at
`constants_eye_adaptation.fxh:24`). The blend's fixed point is the target, so a still frame = the single-frame value.
Consumer: `posteffect_aa_bloom.fx:175-182` (bright pass), `:339-345` (MSAA), `:407-414` (combine), `:489-493` (vis).
`DISABLE_EYE_ADAPTATION` removes the multiply (`:175`, `:407`).

| what | address | proof |
|---|---|---|
| `CPostEffectRenderer` singleton | `0x1462bc690` | `141ee8792 MOV RDX,[0x1462bc690]` |
| settings object (`CPostEffectManager`, ctor `0x141e83f50`) | `0x1462bc780` | `141ee879c`; self-name `FUN_14004f460(puVar1,"CPostEffectManager",0x12)`; stores `0x141e84132`/`0x141e8421c` |
| vtable `0x1451fc600` installer | `0x141d9e510` | `141d9e524`, `141d9e52b` |
| renderer init | `0x141d9e580` | calls `0x141d9f4c0`, `0x141d9f240` (`renderer.c:265387`, `:265435`) |
| resources | `0x141d9f240` | `renderer.c:265753-265756`; per-tile SB `:265762`/`:265766` (`numTilesX*numTilesY*0x100`); merged `:265772`/`:265775` (`0x100`); exposure SB `0x140` bytes = 80 floats `:265781`, `:265786` `FUN_1443d5968(0x140)`, `:265790` memset, `:265792` `[0] = 0x3f800000`, `:265795` |
| tile grid | `0x141d9f0b0` | `renderer.c:265711-265722`: size × `[DAT_1462bc780+0x334]`, crop `(w-iw)/2`, `ceilf` `FUN_14499c1dc(x·DAT_14550d504)` (`0x3d000000` = 1/32) |
| bindings | `0x141ee70c0` | `renderer.c:483664-483876` |
| `cbHistogram` + dispatch | `0x141ee8780` | stack `141ee8901 LEA R15,[R13+0x138]`; upload `141ee8a31 MOV R8D,0x40`, `141ee8a3d CALL [RAX+0x48]` (`eye_adaptation.fx:9-30`) |
| caller | `0x141ee6030` | `renderer.c:483128`, thunk `0x141c39880` |

`cbHistogram` fields: `cImageOffset` `[+0x120]` (`141ee890f-141ee8916`), `cImageSize` `[+0x128]` (`141ee8919-141ee8920`),
`cNumTiles` `[+0x130]` (`141ee8927-141ee892e`), `cHistogramMin` `[engine+0x338]` (`141ee8935`), `cHistogramRange` =
`+0x33c - +0x338` (`141ee8942-141ee8952`), filter min/max `+0x340`/`+0x344` (`141ee895b-141ee8961`, `141ee8968-141ee896e`),
exposure min/max `+0x348`/`+0x34c` (`141ee8975-141ee897b`, `141ee8982-141ee8988`), `cProgressive` (`141ee8991-141ee899a`
`SETNZ`), speeds `+0x354`/`+0x358` (`141ee89a1-141ee89a7`, `141ee89ae-141ee89b4`), `cDeltaTime = [state+0x3c]/1000`
(`141ee89cc`, `141ee89d3`, `141ee89d6 CVTSI2SS`, `141ee89db DIVSS [0x14550df10]`).

Constructor immediates (`0x141e8417f–0x141e841cc`): `141e8417f` `+0x338` `0xc1400000` −12.0; `141e84189` `+0x33c`
`0x40800000` 4.0 (range 16); `141e84193` `+0x340` `0x3f000000` 0.5; `141e8419d` `+0x344` `0x3f666666` 0.9; `141e841a7`
`+0x348` 1.0; `141e841b1` `+0x34c` `0x40066666` 2.1; `141e841bb` `+0x350` byte 1; `141e841c2` `+0x354` 1.0; `141e841cc`
`+0x358` `0x3f4ccccd` 0.8. Readers `0x141ee66a0`, `0x141ee68f0`, `0x141ee6af0` store nothing; immediate-pair scan over
403,488,768 bytes: 0 other hits. Earlier misses (46 `xrefs_to 0x1462bc780`; 482,700 instructions in
`0x141c00000…0x141e00000`) were register-relative stores. No XML key (`EyeAdaption`, `Histogram`, `MinExposure`, …: 0).
`EngineGlobals.EyeAdaptionMaxExposure` (`src/IslandEditor.Core/Games/EngineGlobals.cs:8,20`) is an unproven name, not wired.

Dispatches (`0x141ee8780`): `141ee8aba CALL 0x141cdd150 (R12,0)`, `141ee8af7`/`141ee8b01`, `141ee8b07 CALL [RAX+0xc8]`
(tilesX, tilesY, 1); `141ee8b1d`, `141ee8b31 MULSS [0x14550d45c]` (`0x3a800000` = 1/1024), `141ee8b39 CALL 0x14499c1dc`,
`141ee8b8f` (ceil(tiles/1024),1,1); `141ee8bc7 MOV EDX,2`, `141ee8c44 CALL [RAX+0x28]`, `141ee8c4b`, `141ee8c63` (1,1,1).
Source `141ee87b1 MOV RBP,[RAX+0x48]`, `141ee8836`, bound as `cImageTex` `141ee8857` (pre-post HDR target INFERRED). CPU
shadow copy `141ee8a57-141ee8aa2` (slot offset unresolved).

**Gate.** `0x141ee6030` `renderer.c:483123-483129`: dispatch only when `*(char*)(DAT_1462bc780+0x330) != 0` and
`(*(byte*)(state+0x30) & 1)`; `cUseEyeAdaptation` → `cbPostEffect+0x80` (`renderer.c:483145-483151`); instructions
`0x141ee6092 CMP byte ptr [RAX+0x330],R12B`, `0x141ee60a2 TEST byte ptr [RAX+0x30],1`, `0x141ee60ab CALL 0x141ee8780`,
`0x141ee6171 MOV [RDI+0xd0],R14D`. Byte stores to `+0x330`: `C6 87 30 03 00 00` → 1 hit, the ctor's zero at
`0x141e8416e`. Dword stores `0x141ee0a59` (`FUN_141ee09a0`, `0x3f800000`), `0x141ee1133` (`FUN_141ee0ae0`, `1.0f` or copy
from `*(float*)(puVar38+1)` / `&DAT_0000000c`), `0x141c39ad5` (`FUN_141c398e0`): low byte 0 for 1.0f; float copies
unresolved → gate **OFF**. Define initializer `FUN_141e98260` adds `DISABLE_EYE_ADAPTATION=1` when absent
(`0x14520b8b0`, `FUN_141db4800`, `FUN_141e997c0`/`FUN_141db46f0`, `0x141e98c63-0x141e98c70`; called by `FUN_141d2da50`,
`FUN_141d581e0` at `renderer.c:189103`, `218854`); effect-specific path untraced.

Live cross-check recipe (`ReadProcessMemory`, RVA `0x62bc780`; ambient RVA `0x62bc7d0` → `+0x4d60` → `+0x3c` frame ms):
`tools\annore\live_read.py`. Viewer: `EyeAdaptationSettings.cs`; `Dx12Viewer.cs` compute shaders
`EyePerTileShaderSource`/`EyeMergeShaderSource`/`EyeExposureShaderSource` (4 PSOs), `0x140`-byte exposure buffer seeded 1.0,
per-tile `ceil(w/32)·ceil(h/32)·64`, merged 64 + clear dispatch, `cDeltaTime = +inf`, chain between water and bloom,
default `cUseEyeAdaptation = 0`, `--eye-adaptation` sets 1, readback print. `cExposure` + `ToneMappingLite` at
`Dx12Viewer.cs:1351-1354`, eye multiply `:1325`.

### 4.6 Viewer post tail

`Dx12Viewer.cs:1319-1360`: `max(.,0) → cDarkeningFactor (stencil gate :1329) → LinearToGamma → cExposure →
ToneMappingLite → FixBanding → GammaAdjust → LUT` = `posteffect_aa_bloom.fx:447-500` + `default.pfx:171` (order also
`Dx12Viewer.cs:130-178`; LUT body `Dx12Viewer.cs:176-178`, count `Dx12Viewer.cs:1145`). `CDarkeningFactor = 1f`
(`Dx12Viewer.cs:1825`), `CGammaAdjust = 1f` (`Dx12Viewer.cs:1826`), blue noise `& 31` (`Dx12Viewer.cs:1204`),
`_blueNoiseEnabled` 0 when the file is absent.

## 5. Anti-aliasing (MSAA only), SSAO, bloom

Engine facts: `DAT_1462bc5e8` = `CEngineSettings` (ctor `0x141c34cd0`, `renderer.c:34467`); `DAT_1462bc5e0` = render-engine
object (ctor `0x141cd0d80`, `renderer.c:126508`; vtable `0x1451ec688`). Corpus `renderer.c` covers `0x141c00000-0x142000000`
= 8,225 functions; `named.c` 5,121; shaders 89 `.fx` + 67 `.fxh`.

### 5.1 Quality settings table — CONFIRMED

13 names at `.rdata 0x145f046a0` (`+ i*8`, terminator `0x145f04708`), value at `CEngineSettings+0x4c + i*4` (dumper
`0x141cd13c0`, `renderer.c:126800-126825`; benchmark-CSV formatter `FUN_141eb11b0`):

| i | name (VA) | slot | | i | name (VA) | slot |
|---|---|---|---|---|---|---|
| 0 | `Water` (`0x1450763a8`) | `+0x4c` | | 7 | `Shader` (`0x14515fb3c`) | `+0x68` → `SHADER_QUALITY` (`0x141e98726`) |
| 1 | `Lighting` (`0x14515fb68`) | `+0x50` | | 8 | `PostEffects` (`0x1451e9118`) | `+0x6c` |
| 2 | `Shadow` (`0x14515feec`) | `+0x54` | | 9 | `VSYNC` (`0x1451e9110`) | `+0x70` (Present interval) |
| 3 | `Terrain` (`0x145075338`) | `+0x58` | | 10 | `Object` (`0x1450ea090`) | `+0x74` (`0x141c9dc5e CMP [RAX+0x74],2`) |
| 4 | `Texture` (`0x14515fb18`) | `+0x5c` | | 11 | `ViewDistance` (`0x14515fe80`) | `+0x78` (`0x141da0fe5`) |
| 5 | **`Anti-Aliasing`** (`0x1451e9100`) | **`+0x60`** | | 12 | `FSRUpscaling` (`0x1451e9138`) | `+0x7c` (6 sites from `0x141c41115`) |
| 6 | **`SMAA`** (`0x1451e90f8`, file `0x51e86f8`) | **`+0x64`** | | | | |

Maxima `0x1451e3780` = `{2, 3, 4, 2, 2, 3, 1, 2, 1, 1, 4, 4, 5}`; validator `0x141c35770` (`renderer.c:34833-34860`, literals
`renderer.c:34877-34890`, `min(value,max)` `renderer.c:34847-34849`; AA also capped by `(+0x48 - +0x40)/0x30 - 1`). Ctor sets
all 13 to `0x7fffffff` (`renderer.c:34402-34414`) → sentinel decodes to the max (AA 3, SMAA 1); whether the ini loader passes
it for a missing key is OPEN. Dirty bit `0x80` at `+0x1b0` when AA changed (`renderer.c:34918`); validation via vtable
`0x141c42600` (`renderer.c:41259`) slot `+0xd8` = `FUN_141cd17b0` (`IsValidAntiAliasMode`). `FeedbackQualityLevel`
(`engine.ini`) is not in the table. Water ≥ 2 sets up SSR `posteffect_ssr.fx` (`0x141e4a36e`, `0x141e7947d` →
`CALL 0x141e4b9e0`; resources `0x141d5733f`, `0x141e670e6`). Other slots reach the render thread only via bulk copies
`0x141c45908`/`0x141c459b1` (type `0xa`, `0x40` bytes); consumers NOT FOUND. Live read (one preset, 3840×2160,
`tools/annore/live_state.py`): `[2,3,4,2,2,1,1,2,1,1,4,4,0]`, bake factor `+0xb0 = 1.75`.

### 5.2 MSAA — CONFIRMED

Define builder `FUN_141e98260`, strings `0x14520b878` `SHADER_AA_SAMPLES`, `0x14520b890` `AA_SAMPLES`, `0x14520b8a0`
`MSAA_ENABLED`, `0x14520b8b0` `DISABLE_EYE_ADAPTATION`. Decision `0x141e989fb`-`0x141e98a92`: `141e989ad`/`141e989b8`/`141e989c5`;
`141e989fb MOV RAX,[0x1462bc5e8]`; `141e98a02 MOV ESI,[RAX+0x60]`; `141e98a05`; `141e98a0c TEST`; `141e98a0e JZ 0x141e98aa8`;
`141e98a14`/`141e98a18` end-begin; `141e98a1c MOV RAX,0x2aaaaaaaaaaaaaab`, `141e98a26 IMUL` (/0x30); `141e98a37 CMP`,
`141e98a39 JNC`; `141e98a3b`, `141e98a4c`, `141e98a59 CALL 0x141e997c0` (MSAA_ENABLED=1); `141e98a68`, `141e98a6c`,
`141e98a6f`, `141e98a73 MOV EBX,[RAX+RCX*8+0x20]` (sample count); `141e98a77`, `141e98a88`, `141e98a92`; fallback
`141e98aa8` (`AA_SAMPLES = 1`). So `MSAA_ENABLED` iff `0 < AA < entryCount`; AA mode table = 48-byte entries at
render-engine `+0x40/+0x48` (runtime container; clear `FUN_141cd1730`). Index→sample-count table is NOT FOUND (no static
array; INFERRED ascending device counts, live AA 1 / user preset 2). The viewer must not hardcode `{1,2,4,8}` (§C).

Shader: `posteffect_aa_bloom.fx:12-22` `Texture2DMS<float4> cTexture2` / `Texture2DMS<uint2> cTexture3`
(`posteffect_aa_bloom.fx:13`, `:19`; `default.pfx:7` `setTexture(2, g_ColorInput)`, `default.pfx:39` stencil); resolve
inside `psBloomCombineAA` (`posteffect_aa_bloom.fx:334-400`, per-sample tone map comment `:349-353`, stencil `:360`
`LOADSTENCILMS`, single-sample `:402-405`); bright pass averages samples (`:157-168`, `:162`). `SHADER_AA_SAMPLES`
(`defines.fxh:53-56`; `model_glass.fx:148-170`, `model_water.fx`, `model_planet_water.fx`) is specular normal AA.
MSAA colour DXGI format NOT FOUND (RT name table `0x145f04900`, 26 names, from `0x141eb2446`).

**SMAA does not exist.** 0 hits in shaders (`smaa`, `AreaTex|SearchTex|edgesearch|blend_weights`), 0 in 67,506 defined
strings; raw scan hits only the key and `0x150cc693d` inside `.text1` (file `0x1075133d`); `AreaTex`/`SearchTex` only in
`CConstructionAreaTextSource` (`0x14513d020`), `ItemSearchText` (`0x1452e4308`); 0 readers of `+0x64` (`+ 0x64)`/`+ 100)`)
in the corpus; `field_readers.py 1462bc5e8 60 64`: 142 loads, 2 reads of `+0x60`, none of `+0x64`. Stored
(`renderer.c:34940`), serialised (`0x141c44f20`, `puVar12[10]`), never consumed. `default.pfx` carries an SMAA block
commented out (`//if (cSMAA)`, four `posteffect_smaa.fx` shades; shader absent); `data/graphics/effects/smaa/areas.dds`
(8,340 B) / `areas2x.dds` (16,532 B) ship unread. GUI AA entries Off/2x/4x/8x/16x (`texts_english.xml:35671-35696`,
GUIDs 10217, 10218, 10219, 10220, 10423); `16x` (index 4) unreachable under the 0..3 clamp.

Viewer verdict: MSAA not worth porting for stills (resolve welded into the combine, PSO per sample count); never invent
SMAA. Viewer `ChooseMsaaSamples` defaults to 1 (`Dx12Viewer.cs:198-223`).

### 5.3 SSAO — CONFIRMED kernel, constants and combine

`data/shaders/fx/ambient_ssao.fx`, six compute techniques (`ambient_ssao.fx:408-454`), `[numthreads(16,16,1)]`
(`ambient_ssao.fx:12`): `csLinearizeDepth` (`:12-22`, `:18`, `:21`: `1/(d·cLinearizeDepth0 + cLinearizeDepth1)`), `csDeInterleaveDepth`
(`:26-68`: `:52` `dtID*4 + (cOffset+0.5)`, gathers `:55`, `:56`, `:57`, slices `:60-67`, `cSliceIndex` 0/8 `:59`), `csAOCompute`
(`:129-233`: `:133`, `:135-136`, `:137`, `:141`, normals `:146-167`, `:160`, `:164`, `:167`, radius `:172`, early-out
`:174-180`/`:176-180` (`RadiusPixels < 1` or `z >= cProjDesc.y - 3`), step `:187`, `cJitter` `:190` (fallback
`float4(1,0,1,1)` commented at `ambient_ssao.fx:189`), `:192`, `:198`, `:203`, `:206`, small-scale `:208-214`, `:209`,
large-scale `:216-224`, `:227`, `:229`, `saturate(1 - 2ao)` `:232`; kernel lines `:184-232`), `csAOReInterleave` (`:237-249`,
`:242`, `:245`, `:248`), `csAOBlurX`/`Y` (`:381-403`; `USE_DEPTH_SLOPE 1` `:253`; weight `:266-276`; `ProcessRadius` `:293-338`,
adaptive `:295-314`; sharpness `:342-347`; `pow(saturate(ao), cPowerExponent)` `:394-403`). Helpers: `SampleQuarterResPosVS`
(`:105-111`), `ComputeAO` (`:118-125`), radius (`:80-101`, `:88-101`, `:95`, `:98`). MSAA depth branch `ambient_ssao.fx:15-19`.

Define injector `0x141da3ee0` (`FUN_141da3ee0`): threads 16×16; `NUM_DIRECTIONS`/`NUM_STEPS`/`KERNEL_RADIUS` from
`CEngineSettings+0x154/+0x158/+0x15c`, `USE_ADAPTIVE_SAMPLING` if `+0x160`; define names `0x145200620`/`0x145200630`/`0x145200708`;
loads `data/shaders/fx/ambient_ssao.fx` via `FUN_141e9b9b0(DAT_1462bc728, …)`. Preset `FUN_14f8db900` on slot 1 `Lighting`:
`14f8db933 MOV ECX,[RCX+0x50]`, `14f8db954`, `14f8db956 JZ 0x14f8dba1e` (off), `14f8db967`, `14f8db96a JZ 0x14f8db9d6`;
high `14f8db975` 8, `14f8db97f` 4, `14f8db989` 4, `14f8db993` adaptive 1; medium (XOR-keyed with code bytes)
`14f8db9df MOV ECX,[0x1526a9f2c]` (`0x48243489`) `14f8db9e5 XOR 0x4824348f` → 6 (`14f8db9eb`); `14f8db9f1 [0x1526a9f30]`
(`0xffffc1c7`) `14f8db9f7 XOR 0xffffc1c5` → 2 (`14f8db9fd`); `14f8dba03 [0x1526a9f34]` (`0xc14800ff`) `14f8dba09 XOR
0xc14800fd` → 2 (`14f8dba0f`); `14f8dba15` adaptive 0. Levels: 0 off (`0xe8 = 0`, `0x124 = 0`), 1 → 6/2/2/0, 2-3 → 8/4/4/1.

`cbSSAOGlobal` (`constants_ssao.fxh:10-30`, packing `:12-29`, 18 floats) — writer `0x141dc4120` mirror `this+0xa0`
(`renderer.c:290434`), upload `0x58` (`renderer.c:290552`):

| off | field | value | line |
|---|---|---|---|
| `+0x00`/`+0x08` | `cInvQuarterRes`/`cInvFullRes` | `(4/W,4/H)` / `(1/W,1/H)` | `renderer.c:290438-290439` / `290436-290437` |
| `+0x10`/`+0x18` | `cUVToView0`/`1` | `(2/|m11|, -2/|m22|)` / `(-1/|m11|, 1/|m22|)` | `renderer.c:290444-290446`, `290442-290445` (`290442-290446`) |
| `+0x20`/`+0x24` | `cLinearizeDepth0`/`1` | `1/far - 1/near` / `1/near` | `renderer.c:290400` / `290399` (`290399-290400`) |
| `+0x28` | `cNegInvRadius2` | −4.0 | `renderer.c:290456` |
| `+0x2c` | `cRadiusToScreen` | `r·0.5·|m22|·H` | `renderer.c:290458` |
| `+0x30` | `cNDotVBias` | 0.2 | `renderer.c:290497` |
| `+0x34` | `cPowerExponent` | 2.0 (≤ 6) | `renderer.c:290487` |
| `+0x38`/`+0x3c` | `cBlurSharpnessFar`/`Near` | 12.0 / 120.0 | `renderer.c:290502` / `290507` |
| `+0x40`/`+0x44` | `…NearDepth`/`…FarDepth` | `(f-n)·0.05 + n` / `(f-n)·0.2 + n + 1e-6` | `renderer.c:290508` / `290511` |
| `+0x48`/`+0x4c` | `cSmallScaleAOFac`/`cLargeScaleAOFac` | 2.5 / 1.25 | `renderer.c:290526` / `290538` |
| `+0x50`/`+0x54` | `cForeground`/`cBackgroundRadiusPixels` | `R2S/max(1e-6, n, 0.05·f·0.2)` / `R2S/max(1e-6, 2n, 0.35·f·0.4)` | `renderer.c:290467` / `290477` |

Radius `renderer.c:290448-290455`: `CEngineSettings+0x128` = 2.0 (`0x40000000`, `renderer.c:34435`) × `0x14550d614` (0.25)
= **0.5 wu**, ×0.5 when not adaptive; `param_1 + 200` = `-1/r²`. Constants `0x14550d868` 1, `0x14550e1b0` −1, `0x14550dbec` 4,
`0x14550d700` 0.5, `0x14550dc2c` 6, `0x14550d74c` 0.6, `0x14550d530` 0.05, `0x14550d604` 0.2, `0x14550d694` 0.4,
`0x14550d424` 1e-6. `CEngineSettings+0x13c` never written (`renderer.c:34436-34447`) → near-depth base = near (allocator zero).
Per-draw `cbSSAOPerDraw` (`constants_ssao.fxh:34-39`, `cJitter` `:36`). Derived checks vs viewer camera
(`Camera.cs:259-263`, near/far `Camera.cs:226`, `:235`): linearize and UV-to-view port unchanged.

Resources (`FUN_141eb0410` via RT factory `FUN_141ebdc40`; descriptor stores `0x141eb047e-0x141eb0497`, `+0x08` format id):
`SSAO_VIEW_DEPTH` (`0x14520c620`) full res `0x12` = `RF_R16F` (`0x141eb047e-0x141eb04cd`, flags `0x10001`);
`SSAO_QUARTERSIZE_VIEW_DEPTH_ARRAY` (`0x14520c640`) ¼ res 16 slices `0x12` (`0x141eb04e6-0x141eb054c`, `0x100001`);
`SSAO_QUARTERSIZE_AO_TEX_ARRAY` (`0x14520c548`) `0x0b` = `RF_R8` (`0x141eb059d-0x141eb0620`); `SSAO_Z_TEX_0`
(`0x14520c588`, `0x141eb060a`) / `SSAO_Z_TEX_1` (`0x14520c5a8`, `0x141eb0656`) `0x16` = `RF_R16G16F`. Id map built by
`0x141eeb3a0` (`ANNO1800-RENDER-FORMAT-IDS.md:31`, `:35`, `:24`, `:73`, `:73-75`). Quarter-size packing XOR-obfuscated
(`0x141eb04f4-0x141eb050e`). UAV slices `constants_ssao.fxh:62-69`. Memory at 1920×1080 ≈ 18.4 MB (12.44 + 3.96 + 1.98).
Pass record `0x141c393f0` → `0x141dc28d0` (1805 B), renderer 7, record 3 of compute pass `0x12`
(`ENGINE-PASS-INVENTORY.md:199`, `:330`, `:458-460`).

Combine (`functions_lighting_base.fxh`): `CombineOcclusionFactors = lerp(min(a,b), a*b, 0.5)` (`:705-714`);
`SampleAmbientOcclusion` (`:811-844`; `ssao = saturate(cSSAOTex + cSSAOOffset)` `:834`, `:839`, `:840`, `lerp(1,·,cAOIntensity)`
`:841`); LSAO term `:823-832`. Chain: `terrain.fxh:126` `BRDF_AO`, `terrain.fxh:1541-1543` (`1 - selfAO`), `terrain.fxh:1560`;
`functions_pbr_lighting.fxh:15`, `:17`; `functions_lighting_base.fxh:156`, `:202-207`, `:216`, `sunAOFactor = lerp(1, ao, cSunAO)`
`:217`, `:219`, `:226`, `:257`. Applied in `functions_pbr_lighting.fxh:43`, `:52-54`/`:54` (IBL × `cLgtAmbient` × AO) and `:328`
(`PI·diffuse·radiance·nDotL·AO`, via `functions_lighting_base.fxh:1005-1020`). Specular occlusion `:848-878`, `:786-806`,
`dirBoost 2.0` `:793`, `0.5+0.5·ao` `:870`, `cSOIntensity` `:875`. `selfAO` only under `HI_QUALITY_SELF_AO_ENABLED`
(`terrain.fxh:980-1028`) / `LOW_QUALITY_SELF_AO_ENABLED` (`:1030-1054`), both commented at `terrain.fxh:46-47`, init 0 at
`terrain.fxh:941` → on shipped variants `aoFactor = lerp(1, lerp(min(ssao,lsao), ssao·lsao, 0.5), cAOIntensity)` (FXO define
sets not dumped). Gates: `cSSAOTex` `register(t10)` (`constants.fxh:316`), `cSSAOOffset` (`constants.fxh:89-90`);
`DISABLE_SSAO_SAMPLING` in `cloth.fx:13`, `debug.fx:11`, `distance_cluster.fx:8`, `ghost.fx:12`, `model_glass.fx:32`,
`model_icon.fx:18`, `model_vertex_anim.fx:30`, `prop_decal.fx:15`, `prop_impostor.fx:16`, `prop_plant.fx:24`,
`prop_simple_pbr.fx:19`; stencil `APPLY_SSAO_STENCIL_REF 0xFFFF` (`defines.fxh:83`; stale comment `defines.fxh:75`).
Normals input: `TerrainNormalsDepth` (`terrain.fxh:2238-2258`), `psTerrainNormalsDepth` (`terrain.fxh:1736-1766`,
`terrain.fxh:1760-1764` face normal from derivatives ×0.5+0.5; state `terrain.fxh:2072-2082`); `cSceneNormalsBuffer`
(`constants_ssao.fxh:50`); `RTT_NORMALS` is EFormat **32** → DXGI **26** (`R11G11B10_FLOAT`), depth none,
backbuffer-sized, kind 2/6 (creation `0x141e86360`; `RD3D-RTT-DEFINITIONS.md` §5).

**SCAO does not exist**: 0 hits (bytes, strings, corpus, shaders, `SCAO_ENABLED`). `SCAOMinAmbient`/`SCAOFadeStart`/`SCAOFadeEnd`
(`fpp_storm_test.xml:126-128`, 24 docs) are dead tags (siblings `PostBlur` `0x1451e8e90`, `BloomBias` `0x1451e8f18`,
`BloomBrightness` `0x1451e8f08` are exe strings; `SCAO*` are not); `SCAO_ENABLED` only in `.cfg` materials
(`ENGINE-DEBUGGING.md:101`). `<SSAOStrength>/<SSAORadius>/<SSAOBlurRadius>/<SSAOFadeout>` (7 docs): consumer not traced.

**LSAO** (`functions_lighting_base.fxh:718-782`): `GetProbeSampleCoords` (`:718-732`; offset `:721` = 1.0,
`functions_probe.fxh:8`; `:724`, `:725`, `:727`, `:729`); `SampleLSAO` (`:737-782`; `:743`, `OCCLUSION_SH_RANGE (3,1.6,1.6,1.6)`
`:745` / `functions_probe.fxh:11`, `1/√3` `:760`, `:762`, `:765`, `:769`, `:776`, `min(·, cLSAOMaximum)` `:777`, `:779`);
`probeFactor` `:210-213`. `cLSAOSampler` `constants.fxh:364-373` (U/V wrap, W border, transparent black). Constants
`cLSAOFactor = 1` (`+0x134` `0x141e87492`), `cLSAOMaximum = 0.75` (`+0x138` `0x141e8749c`), `cProbeFading = (60,8)`
(`0x141e67e8d`, `0x141e67e97`); placement `0x141ef6ae0`; 7 layers (`cmp r12d,7` `0x141ef7471`, literal `0x141efb03a`); range
divisors `0x14550f720`/`0x14550f7f0`. `constants.fxh` lines: `:100` `cSunAO`, `:101` `cAOIntensity`, `:188` origin, `:189`,
`:190`, `:191`, `:192`. `cProbeTexOriginGS` not recovered (viewer uses world origin, printed).

### 5.4 Terrain AO port plan (viewer, 2026-11-11 — plan, not run)

Viewer terrain (`Shaders/Terrain.hlsl:1119-1121`) has no AO; `envSpecular` at `Terrain.hlsl:1141`. Rank 0: compare the
shipped terrain path (`ISLAND_SHIPPED_TERRAIN=1`, `Dx12Viewer.Frame.cs:534-537`; volume at `Srv(22)`
`Dx12Viewer.ShippedPlants.cs:417-418`; `Dx12Viewer.OcclusionVolume.cs:150-161`; LSAO define `Dx12Viewer.ShippedPlants.cs:114-117`)
with `tools\measure-luma.ps1` — not run. Rank 1: LSAO in `Terrain.hlsl` at `register(t25)` (heap slot 26; `t10` is
`irradiance1`, `Terrain.hlsl:123`), sampler `s6` (`s0..s5` in `Pipelines.cs:77-175`, `Terrain.hlsl:106-212`), ten dwords in
`cbScattering` (51 = `cBumpPad` `Terrain.hlsl:90`, written 0 at `Dx12Viewer.PostEffects.cs:157`; 55..63 free:
`ScatteringSlotBytes = 256` `Dx12Viewer.cs:36`, `_scattering = new float[64]` `Dx12Viewer.cs:239`, shader to dword 54
`Terrain.hlsl:52-97`), heights via `_propHeightTexture` (`Dx12Viewer.Props.cs:1207-1238`, `:1230-1231`, `:1230-1236`;
`functions_terrain.fxh:218-221`, no `UnpackTerrainHeightSample`), SRV writer `Dx12Viewer.OcclusionVolume.cs:139-148`, upload
`:101-137`, `:103-104`, `:104`, `:126`, `:159-160`, `:159`, `:18-19`, `:21-22`, `:22`, `:98` (`RO-LSAO-VOLUME`); volume code
`OcclusionProbeVolume.cs:66`, `:71-72`, `:74`, `:74-76`, `:89-102`; parsed strengths `Dx12Viewer.ShippedPlants.cs:542-545`, `:543`,
`:544`; `cSSAOOffset = 1` `Dx12Viewer.ShippedPlants.cs:532-534`. Root budget `Dx12Viewer.Pipelines.cs:29-75` = 64/64 (comment
`Pipelines.cs:73`, gap `Pipelines.cs:59`, heap size `Dx12Viewer.cs:926`); a seventh table broke the PSO (`WaterPass.cs:77-81`);
`b0` 60/64 (`Dx12Viewer.Frame.cs:542`). New omission `RO-LSAO-TERRAIN`. Rank 2 SSAO needs a depth+normal pre-pass
(viewer has no normal target: `Dx12Viewer.Frame.cs:486-495`, `:486-491`; depth `Dx12Viewer.cs:1166-1180`, SRV `WaterPass.cs:16-17`,
transitions `Dx12Viewer.Frame.cs:590-595`, `:590`, `:594`; shadow depth `Terrain.hlsl:118` not usable). Frame recipe:
`--screenshot … --size 1280x720 --scene-time 1000 --no-props` (`Options.cs:177-180`, `Dx12Viewer.cs:169-174`,
`Dx12Viewer.Props.cs:626-629`); acceptance: localised, darker only (`RENDER-GAPS-2026-11-10.md:33`, `:127`), far field
identical, omission-code diff, population gates, `--debug-device`.

### 5.5 Bloom — CONFIRMED

`data/config/engine/posteffects/post/default.pfx`: `default.pfx:1-3` three `RF_R11G11B10F` half-res targets; Bright
`default.pfx:12`, BlurH `:19` (scale 1), BlurV `:23`, BlurHWide `:27` (scale 2), BlurVWide `:31`, combine `:41` reading
`bright0`/`bright2` (`default.pfx:37-38`); `default.pfx:12-41`. No mip pyramid. Bright (`posteffect_aa_bloom.fx:137-206`):
2×2 box (`:164`, `:171`, `/4` `:194`, reason `:139-140`), `MAX_BRIGHTNESS 256` (`:151`), eye exposure first (`:175-182`,
`:180`), threshold `max(c - cBloomBias, 0)·cBloomBrightness` lerped with `cPostBlur` (`:184-190`), `CompressLDR` (`:196`,
decompressed `:321-322`). Blur (`:218-278`): 9 taps, weights 1/0.2/0.08/0.02/0.005 (sum 1.61, normalised `:277`), +½-texel
shift, size from viewport (`:235-241`); techniques `:531-585`. Combine (`:419-444`, MSAA `:313-332`): factors
`lerp((1,0.75,0.25), (0,0.75,0.25), cPostBlur)`, `out = f.x·scene + (0.75·b1 + 0.25·b2)·sceneAlpha` (alpha load-bearing,
`:438-440`); `BLOOM_ENABLED` hard define `posteffect_aa_bloom.fx:25` (undefined only for env maps `:29-31`); output
`RTT_POST_INTERMEDIATE` (`posteffect_aa_bloom.fx:589`). Constants: `0x141ee6030` (`renderer.c:483134-483150`):
`BloomBias = pow([amb+0xc20], 2.2)`-call `FUN_1443fe4c0(…, DAT_14550da78)`, `BloomBrightness` from `+0xc24`, `PostBlur` `+0xc0c`;
brightness forced 0 when bit 5 of `[0x1462d7748+0x310]`; stores `renderer.c:483147/483148/483150`. Data: `moderate_01.xml:90-91`
1.8 / 0.65; `fpp_south_america_adjust.xml:84-85` 1.5 / 0.1; `fpp_storm_test.xml:102-103` 0 / 0. `<PostBlur>`: the AA doc found
no tag in 40+ files, the delivery audit counts it in 89/89 (§C). Memory 3 × 2 MB at 1920×1080. Viewer:
`Dx12Viewer.cs:1124-1133` six draws into three half-res R11G11B10F targets (`PostChain.cs:244-253`, `:446-455`).

Runs on UltraHigh: bloom always; SSAO at Lighting ≥ 1 (8×4×4 adaptive at 3); MSAA the only AA; SMAA never.

### 5.6 SSR and planar reflection (from the AA doc)

SSR: `posteffect_ssr.fx` copies (`csSSRCopyDefault`) and blurs (`SSRBlurX`/`SSRBlurY_TAA`); the march
`ComputeScreenSpaceReflection` (`functions_ssr.fxh`) is called from `model_water.fx:694`, read by
`water_inland_water.fx:411,820`; `water_ocean.fx` uses `ENABLE_REFLECTION_MAP` (`:23`) + planar `tWaterReflection`. Planar
targets in `FUN_141ec3b70` (callers `0x141ec258e`, `0x141ec5521`): `RT_REFLECTION_MAP_COLOR` (`0x141ec3d33`, 3 mips),
`_DEPTH` (`0x141ec3d95`), `_TEMP` (`0x141ec3ef6`), exist when `settings+0xec`/`+0xed` (`0x141ec3ba6`/`0x141ec3bb0`), scaled by
`+0xf0`; `+0xec` also read at `0x141de222c` (`CreateTerrainQuadNode`), `+0xed` at `0x141c5fa6b`, `0x141d13007`, `0x141d13477`,
`0x141d82dd2`; passes `Terrain Reflection` (`0x141c39500`), Prop/Model strings `0x1451e3f50`/`0x1451e3f60` (list from
`0x141c38d0b`); `water_ocean.fx:403-430`, `:338-371`. Live: `+0xec = 1`, `+0xed = 1`, `+0xf0 = 1.0` (full back buffer).
Owner of the water consumers: `water/ANNO1800-WATER.md`. **`RTT_SSR` formats** (archived RTT table §5):
slice0 EFormat 8 = `R8G8B8A8_UNORM_SRGB` (DXGI 29), slice1 EFormat 6 = `R8G8B8A8_UNORM` (28), slice2 depth
EFormat 3 = `D32FS8` (20), backbuffer-sized; `RTT_SSR_BLUR` (10) is EFormat 8 = `R8G8B8A8_UNORM_SRGB` (29).

## 6. Terrain lighting from the binary (`psTerrain` disassembly, 2026-11-06)

Shipped `.fxo` `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo`
(case 4 of `AUDIT-SHADERS.md`; `00_vsTerrain`, `01_psTerrain`, `02_psTerrain`, two PS bytecodes 23,212 B / 17,104 B,
identical lighting; 658 asm lines / 359 slots). Buffers: `cb0=cbTerrainRenderParams`, `cb1=cbTerrainNode`, `cb2=cbCamera`,
`cb3=cbPerFrame`, `cb4=cbShadow`, `cb5=cbPerContext` (lines 227–232); reflection layout lines 32–128; textures lines 204–226
(`t0 cNodeNormalMap` … `t15 cBakedSpecTexArray`). Terrain draw `0x141c39550` → `FUN_141de4c10(this,2,2)`, `(0,0)`, `(1,1)`.

```
ambient = albedo·cLgtAmbient·(0.30,0.37,0.40) + saturate((1-N·V)·4)·SpecCube(lerp(Cube0,Cube1,cPrefilteredCubeMapLerpFac), -R·Renv)
          ·(cLgtAmbient·0.04·BRDF.x + BRDF.y)                           (asm 572-592)
w = 0.7(1 - dot(S,Ng))²;  N = normalize(lerp(Nd, Ng, w))                (594-602)
diffuse = albedo·shadow·cLgtDiffuse·max(N·S, 1e-4)·π                    (593, 610-611, 638-640)
spec = D²/(wrap(NdotL)wrap(NdotV))·NdotL·0.25·(0.04 + 0.96·exp(-5.55473·VdotH - 6.98316))·shadow·cLgtDiffuse·saturate((1-NdotV)4)
       wrap(x) = x(1-k)+k, k = (2-gloss)²/8 (620-627, 629)
color = ambient + (diffuse+spec)(1 + shadowFilter·gloss·(cCloudShadows.w+2))   (644)
color = lerp(color, cUndiscoveredColor·saturate(cDayNight.x+0.1), wetness·heightFade); color·v7 + v8 (654); out = ×0.25 (655)
```

Net direct coefficient `π·0.25 = 0.7854`. No hemisphere, half-Lambert or wrap diffuse; exposure/tone/gamma unused in the
pass (asm 73–79); `log…2.2…exp` (343–345, 391–393, 404–406, 363–365) are sRGB decodes. Normals: vertex `COLOR1·2-1` via
`cTrnIslandMatrix0/1` (`00_vsTerrain.asm` 263–273); detail `cNodeNormalMap` (315–317, 322–324, blend 326–328); noise 411–417,
height slope 419–441. `NormalFileName` is bound by `CTerrainGroundMaterial::Bind` (`0x141de8470`, `cModelNormalTex`) for the
bake; shading uses `cNodeNormalMap` (`CTerrainNode::BindMaterial` `0x141de41e0`). Detail: `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`.
Rejected viewer term `0.70 + 0.30·|N·L|` (§C). Moderate_01 sun `S = (0.3284, 0.6293, -0.7043)`.

`<LightDirection>` reader: `FUN_141c240f0(param_2,"LightDirection",param_1+0x6f8)` in `FUN_141c70b20`, replicated into
`+0x6d4/+0x6e0/+0x6ec` (`0x141c7128b`, `0x141c712ad`, `0x141c712b3`; decompiled lines 5150/5153/5155 of
`RD3D-SHADOW-WATER-DECOMPILED.txt`); per-frame recompute in `0x141c719f0` (`FUN_14499a1f0`, `FUN_14499a608`, `FUN_144999cf0`,
`FUN_14499aa00`; §1.5); temporal damping `FUN_141e74050` writes `ambient+0x6d4/+0x6dc` from `lVar3+0x1a4/+0x1ac`.
`RSI+0x71c` = settings `+0x6d4` (settings at `RSI+0x48`, `0x141c704e0(param_1+0x48,…)`). Singleton dtor `FUN_141e77f40`
(size `0x2f0`). `cLgtDirection` stores `0x141e68218`→`0x141e68220`, `0x141e68228`/`0x141e6822e`; `Inv` `0x141e68234`/`0x141e6823c`.
Graph strings `AmbientGraph` `0x1451e8888`, `SunColorGraph` `0x1451e8450`. 748 bytes = reflected `cbPerFrame` size.

## 7. Delivery audit — lighting, shadows, reflections, post (2026-11-10)

Population: **all 89** local ambient documents (`data/config/engine/ambientsettings/local/`, 256,501 B; **125** distinct
tags, **51** read by the viewer, **62** unread); 82 of 89 carry the cube/atmosphere fields; `.cfg` light census over
`READER-PRP-2026-11-10-census.tsv` (3,405 `.prp` + 7,927 `.cfg`). Classes: **A** shipped, not read; **B** read, not fully
decoded; **C** decoded, not uploaded/bound; **D** runtime-generated or absent; **✓** delivered. Shadow rows (#42–#50) are
owned by `ANNO1800-15-SHADOWS.md` and only summarised here. The viewer line numbers are as of 2026-11-10.

### 7.1 Delivered (✓)

| # | item | reader → last stage | engine evidence |
|---|---|---|---|
| d1 | sun direction `<LightDirection>` | `AmbientSettings.cs:139`, `:302` → `Dx12Viewer.Frame.cs:542` → `Terrain.hlsl:1076`, `Prop.hlsl:471` | `functions_lighting_base.fxh:1006` |
| d2 | light colours | `AmbientSettings.cs:74-94,140-141,157-158` → `Frame.cs:186-193` | `functions_pbr_lighting.fxh:54`, `:74`; `0x141e682aa/0x141e682c6` |
| d3 | `<Exposure>` 0.45–0.93 (69/89) | `AmbientSettings.cs:171` → `TerrainBuilder.Ambient.cs:73` → `PostChain.cs:402` → `Post.hlsl:211` | `posteffect_aa_bloom.fx:473` |
| d4 | tone map (enabled = 1 in all 69) | `AmbientSettings.cs:180-183` → `TerrainBuilder.Ambient.cs:74-76` → `PostChain.cs:403-405` → `Post.hlsl:212-215` | `:41-89`, `:475-478` |
| d5 | LUT `<LUTTexturePath>` (`.png` 28, `.psd` 20, empty 40, absent 1) | `AmbientSettings.cs:182` → `ShippedPost.cs:118-142` → `ColorGradingLut.cs:26-74` → `Dx12Viewer.PostEffects.cs:194-299` → `PostChain.cs:327` (t3) → `Post.hlsl:225-228` | `posteffect_colorgrade.fx:38-60`; `0x141c89cd0`; ✓ 28/89, D for `.psd` |
| d6 | blue noise | `ShippedPost.cs:155-181` → `Dx12Viewer.PostEffects.cs:319-380` → `PostChain.cs:333` (t4) → `Post.hlsl:64` | `0x14520a9c0`, `0x141e66650` |
| d7 | water block | `AmbientWater.cs:63-77` → `WaterPass.cs:101-105`, `:169-178` → `Terrain.hlsl:1307-1344` | `water_ocean.fx:443`, `:454-455` |
| d8 | `<SunAO>`/`<AOIntensity>`/`<SpecOcclusionIntensity>` (82/71/71) | `AmbientSettings.cs:199-201` → `TerrainBuilder.Ambient.cs:108-110` → `Dx12Viewer.Props.cs:903-905` → `Prop.hlsl:51,483-485`; `ShippedPlants.cs:520-522` | `141e67dc8…` |
| d9 | `<EnvironmentRotation>` 0–0.88 rad (82) | `AmbientSettings.cs:190` → `TerrainBuilder.Ambient.cs:105` → `PostEffects.cs:150` → `Terrain.hlsl:245-255`; `ShippedPlants.cs:526` | `functions_pbr_lighting.fxh:48-54`, `:186`; C for props (#20) |
| d10 | sky atmosphere | `SkyAtmosphere.Loading.cs:68-139` → `SkyAtmosphere.cs:86-116` → `_scattering[0..23]` → `SkyShader.cs` | `0x141c6e030` |
| d11 | `<SkyBoxPath>` (89/89) | `SkyPass.cs:219-249` → `SkyPass.cs:597` | `fx/sky.fx:230`, `functions_sky.fxh:36-38` |
| d12 | `<SkyBoxPathNight>` (89/89) | `SkyPass.cs:285-309` | `functions_sky.fxh:57-62`; inert while `cDayNight.y = 0` |
| d13 | `<SkyCloudDensity>` (82) | `SkyPass.cs:202-216` → `SkyFrameConstants.cs:38` | `functions_sky.fxh:41/55` |
| d14 | `<SunEnabled>` (1 in 88/89) | `SkyAtmosphere.Loading.cs:100,161` → `_scattering[19]` | `FUN_141da2ef0` (`SkyAtmosphere.Loading.cs:156-160`) |

### 7.2 Gaps (ambient, IBL, reflections, post)

| # | item | class | evidence / change |
|---|---|---|---|
| 14 | `cDayNight` uploaded as identity `(0,0,1,0)` (`SkyAtmosphere.Loading.cs:173-174`; `Frame.cs:236-239`, `SkyPass.Draw` `:578`, `ShippedPlants.cs:498`) | B | writer `[base+0x4d78]` → `0x141e95bc0` (§1.5); consumers `functions_pbr_lighting.fxh:21-36`, `functions_sky.fxh:60-62`, `functions_shadow.fxh:205` |
| 15 | cube selector `PrefilteredCubeSelection` (`AmbientSettings.cs:381-417`, `TerrainBuilder.Ambient.cs:93-102`, `Frame.cs:243`) | B | replace with §2.4 formula |
| 16 | capped light direction: viewer writes the uncapped vector into both (`AmbientSettings.cs:104`, `Frame.cs:171`, `ShippedPlants.cs:499-500`) | B | `constants.fxh:128` vs `:134`; producer `141e68220…141e6829c`; clamp `141e68262..141e6829c` OPEN |
| 17 | `cSunCamAmbientFactor`/`cSunCamAngleSharpness` (`constants.fxh:183-184`) | B | values 1.0 from ctor (§2.3); term `functions_pbr_lighting.fxh:58`, `:96`, `:465-474` not in viewer shaders |
| 18 | scattering camera height (`SkyAtmosphere.Loading.cs:150-152`, `PostEffects.cs:145-147`, `:142-147`) | B | `camera[+0x14]` eye height INFERRED from a live 0.1 |
| 19 | `cScatteringFactor` (`PostEffects.cs:138-141`) | B | superseded by §3.5 (producer CONFIRMED) |
| 20 | prop IBL rotation missing in `Prop.hlsl` (`PropConstantLayout.cs:10-28`, 56/56) | C | `functions_pbr_lighting.fxh:66`; `propCamPosition.w` holds a `GlowBrightness` copy |
| 21 | night glow (`model_common.fxh:470-512`; `Prop.hlsl:77-80`; `PropModels.cs:819`; `<NightGlowBrightness>` 38) | A/C | blocked on #14 |
| 22 | `<WeatherFogColor>`/`<WeatherFogDensity>` (36 each; `AmbientSettings.cs:172-173`, `TerrainBuilder.Ambient.cs:77-78`, `:139-156`) | C | `environment.fx:55`, `:1008` fog-bank pass; decoded then dropped |
| 23 | weather `<Rain>` 88, `<RainGust>` 88, `<Snow>` 38, `<Debris>` 88, `<Wetness>` 88, `<InvertCloudShadows>` 88 | A | `environment.fx:20-49`; `0x141e68045/91` |
| 24 | `<CloudParams>` (3.2, 8, 48, 0.7) / `<CloudShadowParams>` (2, 1, 1.025, 0.2), all 89 | A | `environment.fx:24-27`; `cCloudShadows` `cbShadow+0x170` from `141e9e3a0` (`dbg+0x878..0x884`). Corrected 2026-11-12: unwritten cloud-shadow constants tripled the sun on shipped-effect props (`functions_shadow.fxh:184`); fixed (`DELIVERY-VEGETATION-2026-11-12.md` §2) |
| 25 | `cCloudTex` (`constants.fxh:314`, t9; `functions_shadow.fxh:164-165`): `weather_0.dds`, `weather1..4_0.dds` (4,194,452 B), `cloud_layer_0..4.dds` (87,556→516 B) | A | bind site UNKNOWN |
| 26 | `<NightGlowBrightness>` | A | `0x141e68212` |
| 27 | `<GlowBrightness>` 89/89 0.0–3.5; viewer uses `profile.Engine.GlowBrightness` (`TerrainBuilder.HeightSources.cs:123`, `Dx12Viewer.Props.cs:899`, `Prop.hlsl:48`, `:539-540`) | A | `0x141e68206`; which producer the engine uses UNKNOWN |
| 28 | water extras (`<CausticsIntensity>` 73, wave blocks in 1 doc, …) | A | `0x141e684d1…`; `water_ocean.fx:513`; `constants_water.fxh:37,40` — owner `water/ANNO1800-WATER.md` |
| 29 | `<SSAO*>` 7 / `<SCAO*>` 24 | A | §5.3; off switch `ShippedPlants.cs:511` |
| 30 | `<LUTTexturePath1>` 2 docs, `…2` 0 | A | `posteffect_colorgrade.fx:41-49`; `PostChain.cs:325-332`; single-area `(1,0,0)` correct |
| 31 | `<RadiusInner>`/`<RadiusOuter>` 82, `<Position>` 89 | A | §4.3 area blend |
| 32 | `<CamYRotOffset>` 89, `<CamYRotOffset2>` 77 | A | consumer NOT FOUND (`ENGINE-CAMERA.md`) |
| 33 | `<ImageBrightnessVariance>`, `<ImageContrastVariance>`, `<ColorBalance*Variance>` (7 each) | A | consumer NOT FOUND |
| 34 | `<SecondLight*>`, `<ThirdLight*>`, `<SunSupportLight*>` (7 each) | A | consumer NOT FOUND |
| 35 | `<LeafTint>`/`<TrunkTint>`/`<GrassTint>` (3) | A | `ENGINE-SHADER-FAMILIES.md:216` |
| 36 | `<TempVignetteMode>`/`<TempVignettePath>` 88 | A | `posteffect_vignette.fx`, `default.pfx:153` |
| 37 | `<TimeEnabled>` 89 (0 in all), `<SkyBoxMode>` 7, `<SkyBoxVisibility>` 6, `<WindDirection>` 7, `<Version>` 1 | A | session clock (`AmbientSettings.cs:230-244`) |
| 38 | irradiance cubes `<DiffuseCubePath0/1>` (82; `AmbientSettings.cs:184-185`, `TerrainBuilder.Ambient.cs:93-99`, `Dx12Viewer.Textures.cs:28-55`, `:85-117`) | B | `functions_pbr_lighting.fxh:356-371`; 2 of 3 cubes bound |
| 39 | specular cubes (`Textures.cs:62-83`, `Dx12Viewer.Props.cs:1038`) | ✓ | `functions_pbr_lighting.fxh:180-193` |
| 40 | BRDF LUT (`Textures.cs:123-144`) | ✓ | `functions_pbr_lighting.fxh:204`; `0x141e78050` |
| 41 | `cPrefilteredSpecCubeSizeLog2` (`Textures.cs:66-75`, `Frame.cs:200`) | ✓ | `constants.fxh:135` |
| 42–50 | shadows: 1 of 1–4 partitions, 0 of 5 compute dispatches, 1 PCF tap of 1+15, 2 of 7 caster records, cloud shadows, water shadow = 1 | B/C/D | `ANNO1800-15-SHADOWS.md` (ctor `0x141e9da70`, `141e9dbc6`, `0x141e9dbd8`, `0x141e9e3a0`, `0x141eaccd0`, `0x141dad640`, `0x141ea05d0`, `0x141dc1350`, `141ea0830`) |
| 42–50 (shader side) | split rule `shadow.fx:219-231` (geometric over the visible z range 5 m→500 m, `SHADOW_CASCADE_OVERLAP_FACTOR 1.1`); 5 compute passes `shadow.fx:488-516` (p0..p4: `csReduceZ` [16,16,1], `csReduceLightBounds` [16,16,1], `csCalculateSplits`/`csCalculateShadowMatrices` [SHADOW_MAP_CASCADE_COUNT,1,1], dispatched from `0x141dc1350`); SDSM `shadow.fx:117-208`, `cLastFrameBlend = a·b·0.9` at `0x141dc1350`; PCF 1 + up to 15 taps `functions_shadow.fxh:36-123`; normal-offset `slopeScale = pow(saturate(1 - dot(N,-L)),3)·7.5` `functions_shadow.fxh:450-462`; cloud shadow `min(shadow, cloudShadow)` `functions_shadow.fxh:157-176`, `:196-220`. Viewer (2026-11-10): one full-map viewport, `MapSize = 2048` (`ShadowPass.cs:45`, viewer value, not shipped) | CONFIRMED (shipped shader lines, DELIVERY-LIGHTING rows 42–47) | detail owner `ANNO1800-15-SHADOWS.md` |
| 51 | planar reflection colour 1 of 3 mips (`ReflectionPass.cs:91-105`, `:107-118`, `WaterPass.cs:145`, `Terrain.hlsl:1327`) | B | `0x141ec3d33`, `0x1b` = RGBA16F |
| 52 | reflection contents: terrain only (`Dx12Viewer.Frame.cs:29-38`) | D/C | Model `0x141ed5910`, Prop `0x141f07c40`, Cloth `0x141c82610`, Particle `0x141edfa10` |
| 53 | reflection depth map never SRV'd (`ReflectionPass.cs:100-102`) | C | `constants_water.fxh:77`; `water_ocean.fx:407-408` |
| 54 | sky cube `RTT_SKY_CUBEMAP` 64²×6×3 RGBA16F not produced (`Terrain.hlsl:1321-1323`) | D | `water_ocean.fx:366` |
| 55 | SSR | D | `0x141e42360`; `model_water.fx:16`, `water_inland_water.fx:21` |
| 56 | prop specular env | C | see #20; `functions_pbr_lighting.fxh:180-210` |
| 57 | bloom bias/brightness/post-blur 89 each (`BloomSettings.cs`, `PostChain.cs:176-221`, `Post.hlsl:123-124`, `:197-199`) | ✓ | Moderate_01 1.8 / 0.65 / 0.0 |
| 58 | bloom chain (`PostChain.cs:244-253`, `:446-455`) | ✓ | `posteffect_aa_bloom.fx:137-278` |
| 59 | eye adaptation (`EyeAdaptationPass.cs:20`, `:284-315`, `:242-248`, `EyeAdaptationSettings.cs:34-68`, `PostEffects.cs:493-537`, `PostChain.cs:337-346`) | ✓ | `eye_adaptation.fx:127-149` |
| 60 | eye-adaptation gate (`PostChain.cs:410`, `Post.hlsl:117-120`, `:183-186`) | B | §4.5 |
| 61 | filmic gate (`Post.hlsl:207-215`, `:211-215`) | B | `0x141e685a7..0x141e685b4`; `posteffect_aa_bloom.fx:470-479`; now CONFIRMED 0 (§2.5) |
| 62 | `g_ColorInput` format (`PostEffects.cs:442` RGBA16F, `PostChain.cs:300`) | B | DXGI format UNKNOWN |
| 63 | SSAO not run | D | §5.3 |
| 64 | SMAA (`Win32Window.Menus.cs:54`; 226 `.fx`/`.fxh` 0 hits) | A/D | §5.2 |
| 65 | CAS/FSR (`data/shaders/binaries/{fsr,rcas}_dx12_{fp16,fp32}.fxb`, 12 files, 2,628–10,748 B; `amd_ffx_cas.fxh`, `amd_ffx_fsr1.fxh`; `Win32Window.Menus.cs:60`) | A/D | enum `0x141ee3207`, factors `0x141ee3222..46`, CAS `0x141e84a13` (`CPostCAS_ResultTex`) |
| 66 | 15 of 21 `default.pfx` records (`default.pfx:76-193`) | D | 13 user-gated |
| 67 | post-GUI chain | D | `0x141ee66a0` |
| 68 | `cbPerFrame` coverage: `ShippedPlants.cs:480-561` writes 30 of 91 (`constants.fxh:78-207`) | C/B | missing wetness/rain/wind/glow/caustics/`cWaterQuality`/filmic |
| 69 | `cViewportCropFactor`/`cBackBufferSize` (`+0xc8/+0xd0/+0xd8`) unwritten | C | `defines.fxh:193`; `environment.fx:1558`, `light.fx:94/218`; `Post.hlsl:85` |
| 70 | `cInvGammaAdjusted = GammaAdjust/2.2` (`ShippedPlants.cs:525`) | B | engine (1,1) in RT branch; `functions.fxh:119-121` |
| 71 | `.cfg` `LIGHT` blocks: **1,917 in 726 files**, 11 fields, `ClusteredShading = 1` everywhere, unread (`ObjectConfig.cs:71`, `PlacementGraphic.cs:171`, `PropModels.cs:825` `RO-NONDRAWABLE`) | A | `functions_light.fxh:39-73`, `constants_light.fxh:24-45` |
| 72 | cluster volume 32×16×16 × 8 B = 65,536 B of zeros (`Dx12Viewer.ShippedPlants.cs:456-461`, `ShippedTerrainDraw.cs:434-436`, `ShippedPlants.cs:691`) | D | `functions_light.fxh:13-24`, `:78-95`; `0x141c53648` family |
| 73 | light index texture 512×128 (`cLightIndexTex` t2) | D | part of #72 |
| 74 | clustered decals | A/D | `functions_light.fxh:64-73`, `cDecals` b6 |

Not gaps: 41/89 without LUT (pass-through); 20 `.psd` paths (0 in `color_grading/`, NOT FOUND); `<CloudBoxDensePath>` empty in
81 of 89, absent in 7, one `test_data/.../burning_sky.psd` (weight `saturate((density-0.5)*2)` = 0 at ≤ 0.5, Moderate_01 0.44);
shadow format; `cSSAOOffset = 1` (`functions_lighting_base.fxh:834`); 61 zeroed debug/override fields; the LUT inside the
combine (no duplicate tone map). Ranked fixes (2026-11-10): clustered lights; cascaded shadows; sky cube; reflection depth;
gate bytes; cube selector + capped direction; prop IBL + SunCam factor; fog/weather; SSAO; post breadth; `cbPerFrame`
hygiene. Census scripts (`amb_fields.py`, `amb_stats.py`, `cbperframe_diff.py`) were temp files.

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| 1 | Viewer fog at `140/360`, ambient `0.4507…`, light scale `1/max(ambient+diffuse)` (AGENTS.md examples) | **rejected invented values**; the engine has no fog term (§3.1), ambient/diffuse are graph × variance ^2.2 (§1) | `functions_scattering.fxh:60-83`; `0x141e79570` | AGENTS.md / 2026-11-07 |
| 2 | Terrain diffuse `0.70 + 0.30·|N·L|` (viewer) | clamped `N·L`·π·0.25 + flat ambient | `01_psTerrain.asm` 593-655 | 2026-11-06 |
| 3 | Writer of the light block `0x1462bc798+0xb0…` NOT FOUND (AGENT-LIGHT) | `cLgtAmbient`/`cLgtDiffuse` written by `0x141e79570` (vtable slot 8); exposure/tone `+0x140…+0x14c` producer still NOT FOUND | `141e7971e`, `141e79770`; DECODE §5a | 2026-11-06 → 11-07/11-11 |
| 4 | AGENT-LIGHT: which graph is ambient vs `SunColorGraph` unproven | ambient = `AmbientGraph +0`, diffuse = `DiffuseGraph +0x1e4` | `141c71a5d LEA RCX,[R11+0x1e4]`; live fit 1.27 % | 11-06 → 11-07 |
| 5 | `0x1462bc6e8` = "debug overrides" object | terrain-scene object (vtable `0x1451fcd60`, ctor `0x141d887f0`) | vtable named slots | 11-08 → 11-11 |
| 6 | CBPERFRAME-FILL §0 lists `+0x138` for `cLgtCamBoundActive` under `0x1462bc6e8` | source is `0x1462bc798+0x138` (`141e68250`); `+0x138` of `0x1462bc6e8` is `cOverrideGlossinessEnabled` | `141e68542` | 11-08 → 11-11 |
| 7 | FILL omits `cSOIntensity` override and `cSunCamAmbientFactor`/`Sharpness` | added (§2.3) | `141e685e4`, `141e685c9`, `141e685d5` | 11-11 |
| 8 | `cDarkeningFactor` sought in `cbPerFrame` | `cbPostEffect+0x84` | `constants_posteffect.fxh:64` | 11-11 |
| 9 | POST-CONSTANTS: `cGammaAdjust` other branch = `fVar41/((g-1)+fVar41)`, `fVar41 = ±1` (`DAT_14550e1b0`, `CAmbientSettings+0x129`, `renderer.c:401778-401781`) | instruction-level: `inv = 1/(g - 1 + 2.2)`, `cGammaAdjust = inv·2.2` (`ADDSS/MULSS XMM9`, XMM9 = 2.2 from `141e680f7`) | `141e6836d`, `141e68388` | 11-07 → 11-11 |
| 10 | An earlier note gave the gamma branch as `±1/(…)` | 1 at g = 1 (live) | `141e680f7` | 11-08 |
| 11 | DECODE §2 mid-text "`1/3.2`, 0.6875" | divisor is 2.2 at g = 1 → `inv 0.4545`, `cGammaAdjust 1.0` | arithmetic of the 4 instructions | 11-11 (self-corrected) |
| 12 | ENGINE-ATMOSPHERE: shipped `GammaAdjust` value unknown, treat as 1 | (1,1) in the RT-bound branch; `g` runtime | `141e6835a` | 11-07 → 11-11 |
| 13 | `cbScattering` fill NOT FOUND (ATMOSPHERE §6.1, IMPL §6.1) | `0x141da2ef0` is the one writer | `0x141da2f02`, `0x141da34db` | 11-07 |
| 14 | `cScatteringFactor = 1/farPlane` (ATMOSPHERE §5.3, IMPL §5.2, delivery #19) and `SlopeScatteringFactor` unconsumed (delivery "not a gap") | `factor = 1/(far - start - 5)`; `SlopeScatteringFactor` (state `+0x7f0`, INFERRED) scales the start | `0x141da3361..0x141da34d3`, `0x141da3320` | 11-07 → 11-14 |
| 15 | `cScatteringStart` = graph × variance = 0.069 | `near + trunc(trunc(50(1-clamp))·Slope)` ≈ near + 50 | `0x141da34ca` | 11-07 → 11-14 |
| 16 | `cScatteringIntensity` = IntensityGraph × variance; falloff = FallOffGraph × variance (by-name) | binary: `(1 - S·cb+0x68)·state+0x7fc` (DiffuseGraph slot), `max(state+0x804,0.01)·(1,0.9,0.75)`; by-name kept as A/B arm | §3.5, MD5 set A | 11-07 → 11-14 |
| 17 | ATMOSPHERE §3.3: binary pairing vs by-name pairing "UNKNOWN which the GPU sees" | binary pairing is what the stores do; colour assignment still INFERRED (single-slot shift) | `0x141c6e72a…`; §3.5 | 11-07 → 11-14 |
| 18 | ATMOSPHERE §2.4 water call sites `water_ocean.fx:8`, `:69-70` | `:212` (VS), `:702` (PS); `:69-70` are declarations | IMPL §1.4 | 11-07 |
| 19 | Old omission: viewer clear colour `(140,173,209)` placeholder; "engine clears to the sky" | no shipped clear colour; sky covers all pixels; viewer uses `(0,0,0,1)` | `sky.fx:198-254`; `0x141d60be0` | 11-07 |
| 20 | "scattering after the surface pass" | per vertex in surface shaders; only the sky is a full-screen pass | `terrain.fxh:610`, `:1712` | 11-07 |
| 21 | Water docs: water `ApplyScattering` NOT IMPLEMENTED/reverted | implemented and measured (74.83 % of pixels) | MD5 set B | 11-14 |
| 22 | IMPL §8 sun disc from live registers only | fill formula CONFIRMED; disc state `+0x868/+0x86c/+0x870` keyless; viewer uses MEASURED live values | `141da3236` | 11-07 |
| 23 | `ENGINE-RENDERER.md:270` "SMAA (commented in this file)" / AA doc: no SMAA in `posteffect_aa_bloom.fx` | `default.pfx` has the SMAA block commented out; no SMAA shader ships | AA doc §5 | 11-09 |
| 24 | `ENGINE-RENDERER.md:272` lists `ambient_ssao.fx` as a post effect | compute chain before lighting (`t10`) | `0x141dc28d0` | 11-09 |
| 25 | `defines.fxh:75` "disabled SSAO due to quality reasons" | stale: pass live, gated on Lighting | `0x14f8db933` | 11-09 |
| 26 | AA doc §1.7 "viewer can hardcode `{1,2,4,8}`" | forbidden (no invented values); the sample table is NOT FOUND | AGENTS.md | 11-09 → 11-27 |
| 27 | AA doc: `RenderFormat` id → DXGI UNKNOWN | `0x12` R16F, `0x16` R16G16F, `0x0b` R8 (`0x141eeb3a0`) | RENDER-FORMAT-IDS | 11-09 |
| 28 | AA doc §3.8: no `<PostBlur>` tag in 40+ ambient files | delivery audit #57 counts `<PostBlur>` in 89/89 (0.0 for Moderate_01) | census of all 89 | 11-09 → 11-10 (later, full population kept) |
| 29 | Eye adaptation constants UNKNOWN (failed scans) | ctor immediates `0x141e8417f–0x141e841cc` | `0x141e83f50` | 11-06 |
| 30 | `EngineGlobals.EyeAdaptionMaxExposure` as a source | unproven name; `cMaxExposure = 2.1` | `0x141e841b1` | 11-06 |
| 31 | Delivery #61: filmic byte value unknown | 0 on every shipped frame | ctor `141d88962`; 48-function scan | 11-10 → 11-11 |
| 32 | Delivery #24/#48: cloud-shadow constants "off by construction" | unwritten values tripled the sun (inverse factor 3); fixed | `functions_shadow.fxh:184` | 11-10 → 11-12 |
| 33 | `0x141d57630` as a light-direction producer | vector append only | caller `0x141d5de9f` | 11-08 |
| 34 | `sub_141e43a90` candidate clock producer (FILL §8a, §9) | it calls the sun path and blends regions; clock producer OPEN | `141e43b19` | 11-08 |
| 35 | ATMOSPHERE §6.3 / IMPL: `cbScattering` member status "NOT FOUND" for camera height, sun disc | CONFIRMED formulas in the fill (§3.5); inputs partly INFERRED | `0x141da2ef0` | 11-07 |
| 36 | Viewer `PrefilteredCubeSelection` `1/13` rule | proven `1 - (sat(4(y-0.25)) + sat(2(z-0.5)))` | `141e67db3` | 11-08 |
| 37 | Viewer `cInvGammaAdjusted = GammaAdjust/2.2` | (1,1) | §2.4 | 11-10 |
| 38 | Shadows doc §9.8 lists `cSunAO`/`cAOIntensity`/`cSOIntensity`/`cDepthBiasFactor` | owned here (§2.3, §5.3) | — | 11-27 |

## O. Open

| item | tried |
|---|---|
| Producer of `0x1462bc798+0x140…+0x14c` (exposure, tone map) and `+0x150/+0x154` doc fields (`doc+0xc28/+0xc2c`) | **resolved 2026-11-28: not active** — 15 vtable slots, 22 refs and MOVSD/MOVSS/MOV store scans find no writer; no consumer/cbuffer copy; the ambient `<Exposure>` `+0xb70` is not propagated (§2.6) |
| Producer of `state+0x7f0/+0x7fc/+0x804` and the `+0xa0` pairing | 694,102 stores, 419,756,544 bytes, 224 refs (§3.5) |
| `cbScattering+0x68` | never written; uploaded 0 (`RO-ATMOSPHERE-CB68`) |
| weather `*(0x1462bc7c8)+0x8/+0xc`; render pair `0x1462d7748+0x304/+0x308` bit 10; `camera+0x140/+0x144` = near/far | not traced / INFERRED |
| Session clock producer `+0x4cf8…+0x4d10`; effective `UseFixDayTime`; the game→render day map code | `assets.xml`, `templates.xml` read |
| `[0x1462bc5e0+0x34]` runtime gamma; `sub_141ee3200` with FSR off | live read = 1.0 |
| `cLgtDirection` clamp vs `Uncapped` | `141e68262..141e6829c` |
| `DiffuseCubePath0` → `cPrefilteredDiffuseCube1` join; `(0.30,0.37,0.40)` triple origin (shader literal in `psTerrain`) | — |
| Eye gate float copies (`FUN_141ee0ae0`), `state+0x30` bit writer, effect-specific `DISABLE_EYE_ADAPTATION`, `cImageTex` identity, eye MSAA define (`eye_adaptation.fx:32-36,90-103`) | §4.5 |
| AA sample table; ini default; MSAA colour format; `RTT_NORMALS` format; `g_ColorInput` format | §5.2 |
| `cJitter` producer; `cSSAOOffset` two flag tests; `cSOIntensity` other branch; `cProbeTexOriginGS`; `LOW_QUALITY_SELF_AO_ENABLED` in FXO variants; `R8` UAV DXGI | §5.3–5.4 |
| `PostBlur` default; bit 5 of `+0x310`; `CompressLDR` transfer not needed under `HDR_ENABLED` | §5.5 |
| `DAT_1462bc698` identity (darkening); `cDarkeningFactor` build-grid value `+0x128`; LUT weight pointer join | §4.3 |
| Why `0x141c89cd0` loads `color_reference.png`; `RENDERENGINE_SET_CLEARCOLOR` handler; clear call (SIB forms) | §3.8, §4.4 |
| `cCloudTex` bind site; consumers of `CamYRotOffset`, image-grade, support lights; `settings+0xec/+0xed` meaning | §7 |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `cLgtAmbient`/`cLgtDiffuse` | have | §1, live 1.27 % | VW |
| sun path + session clock | have (day branch), clock producer missing | `0x141c719f0`, `0x141e95bc0` | VW/DS |
| `cbPerFrame` fill map | have (30 of 91 written by the shipped path) | §2, delivery #68 | VW |
| exposure/tone-map producer | **NOT ACTIVE (dead)** — no writer/consumer; viewer neutral is correct | §2.6 | DS |
| `cbScattering` four scalars | have (binary column) | `0x141da2ef0` | VW |
| `cbScattering` colour slot assignment | missing (INFERRED shift) | §3.5 | DS |
| post constants (LUT weights, darkening, gamma, blue noise) | have | §4.3 | VW |
| eye adaptation | have, gate OFF | §4.5 | VW |
| SSAO pass | missing (spec complete) | §5.3 | VW |
| LSAO in viewer terrain | missing (plan §5.4) | §5.4 | VW |
| MSAA | missing (sample table NOT FOUND) | §5.2 | DS |
| clustered lights (1,917 blocks) | missing | delivery #71 | VW |
| `cDayNight` writer in viewer | missing (identity upload) | delivery #14 | VW |

## N. Not carried
Tokens the coverage gate flags that are dropped on purpose, grouped by reason and source. Each fact these tokens belong to is stated in the body; only the verbatim spelling is not.

### N.A — address or offset that the body states in bare (no `0x`) or range form, or a Ghidra/PE detail of a dead end recorded in §3.5/§3.8
- **AGENT-LIGHT.md**: +0xa0..0xac · +0xc0..0xcc · 0x141e448d8 · 0x141e448d8/0x141e448df · 0x141e448e3 · 0x141e448ee · 0x141e448f6 · 0x141e448fb · 0x141e680dd · 0x141e68674 · 0x141e6867a · 0x141e68680 · 0x141e705c0 · 0x141e77d5c
- **ANNO1800-CBPERFRAME-FILL.md**: +0x18c…+0x198 · 0x141c72020 · 0x141e448f6 · 141e678a0..141e688d3 · 141e68328…141e6834c · 141e683a7…141e6843b
- **DECODE-CBPERFRAME-POST.md**: +0x0c4 · +0x0e8 · +0x0ec · +0x11c…+0x148 · +0x130/+0x138/+0x141/+0x15c · +0x170..+0x178 · +0x18/+0x20/+0x28/+0x30/+0x38/+0x40 · +0x180..+0x188 · +0x188 · +0x18c…+0x198 · +0x264 · +0x268 · +0x274/+0x278 · 0x3e4ccccd
- **DELIVERY-LIGHTING-2026-11-10.md**: +0x204 · 0x141e67b25 · 0x141e67d70 · 0x141e67d70..0x141e67db3 · 0x141e67db3 · 0x141e8417f..0x141e841cc · 0x1462bc6e8+0x141 · 0x1462bc798+0x150 · 0x1462bc798+0x154
- **ENGINE-AA-SSAO-BLOOM.md**: +0x00/+0x04/+0x08 · +0x04 · 0x14004e610 · 0x140051850 · 0x1400537f0 · 0x141e08cc0 · 0x141e09d10 · 0x141e989ad · 0x141e98a39 · 0x141e98a39-0x141e98a59 · 0x141e98a59 · 0x141e98a73 · 0x141e98a77 · 0x141e99930 · 0x14504cb43 · 0x14520b878..0x14520b8a0 · 0x14f8db933-0x14f8db993 · 0x14f8db993
- **ENGINE-ANTIALIASING.md**: +0x4c..+0x7c · 0x141e98a02
- **ENGINE-ATMOSPHERE-IMPL.md**: +0x120..+0x128 · +0x12c/+0x130 · +0xa0..+0xbc · 0x141c39320 · 0x141c39380 · 0x141c39390 · 0x141c393a0 · 0x141c393d0 · 0x141c39400 · 0x141c394e0 · 0x141c395c0 · 0x141c396f0 · 0x141da30d0-0x141da3250 · 0x141da3250 · 0x14507b7ac · 0x1451e3ff8 · 0x145b036d0 · 0x145b03708 · 0x159b2d174 · 0x159b2d180 · 0x159b38c4c · 0x1c6e610 · 0x1c6e642 · 0xffffffff
- **ENGINE-EYE-ADAPTATION.md**: +0x118 · +0xb70 · 141ee8836-141ee8857
- **ENGINE-LIGHTING.md**: +0x6d4..0x6dc · +0x6ec..0x6f4 · +0x90..0x9c · +0xa0..0xac · +0xb0..0xb8 · +0xb0..0xbc · +0xbc..0xc4 · +0xc0..0xcc · +0xe0..0xe8 · +0xec..0xf4 · 0x71c71c71
- **ENGINE-POST-CONSTANTS.md**: +0x130..+0x13c · +0x190/+0x198 · +0x190/+0x198/+0x1a8/+0x1b0 · +0x1a8/+0x1b0 · +0x230..+0x238 · +0x250..+0x28f · +0x28/+0x30/+0x38 · +0xb0/+0xb4/+0xb8 · 0x14004e920 · 0x140051850 · 0x141fc3080 · 0x1f0..0x22f · 0xd0..0xdc
- **SCATTERING-PRODUCERS.md**: +0x24..0x2c · +0x44..0x4c · +0x70..0x78 · +0x80/0x84/0x88
- **TERRAIN-SSAO-SPEC.md**: 0x141eb0410 · 0x14f8dba15

### N.B — tooling path, temp file or CLI flag of the original session (tools no longer exist or are not facts)
- **AGENT-LIGHT.md**: %temp%\shader-audit\dump\case4\shaders\*.asm
- **DELIVERY-LIGHTING-2026-11-10.md**: %temp%\opencode\amb-census
- **ENGINE-AA-SSAO-BLOOM.md**: %temp%\opencode\postscan\scanref.py · --create
- **ENGINE-ANTIALIASING.md**: tools/annore/site_context.py
- **ENGINE-ATMOSPHERE-IMPL.md**: %temp%\opencode\shaders-src · %temp%\opencode\shaders-src\data\shaders\include\functions_scattering.fxh
- **ENGINE-EYE-ADAPTATION.md**: %temp%\opencode\shaders-src\data\shaders\fx\eye_adaptation.fx
- **ENGINE-LIGHTING.md**: %temp%\opencode\annore\rda.py
- **ENGINE-POST-CONSTANTS.md**: %temp%\opencode\annore\default.pfx · %temp%\opencode\postscan\scanref.py
- **SCATTERING-PRODUCERS.md**: pe_find_qword.py · scat_callers.py · scat_scan.py
- **SCATTERING-VIEWER-STATUS.md**: tools/annore/ambient_graph_eval.py
- **TERRAIN-SSAO-SPEC.md**: --dump-props

### N.C — viewer source location as of 2026-11 (line numbers drift); the fact is carried at file level in §1.7/§3.9/§4.6/§5.4/§7
- **DELIVERY-LIGHTING-2026-11-10.md**: _scattering[24] · _scattering[25] · _scattering[3] · _scattering[7] · ambientsettings.cs:110-204 · dx12viewer.frame.cs:307-348 · dx12viewer.frame.cs:350-410 · eyeadaptationpass.cs:242-248 · frame.cs:149-245 · functions_scattering.fxh:91-92 · islandeditor.sequence/ambientwater.cs · post.hlsl:211-215 · postchain.cs:446-455 · posteffects.cs:142-147 · prop.hlsl:299-307 · prop.hlsl:539-540 · reflectionpass.cs:107-118 · shadowpass.cs:22-24 · shadowpass.cs:233-234 · shadowpass.cs:55 · shadowpass.gpu.cs:68-78 · shadowprojection.cs:135-141 · shadowprojection.cs:150-162 · shippedplants.cs:551-560 · shippedplants.cs:552-558 · shippedplants.cs:559 · skyatmosphere.cs:52-59 · terrain.hlsl:1305-1306 · terrain.hlsl:217-226 · terrain/{terrainbuilder.ambient,terrainmesh}.cs
- **ENGINE-AA-SSAO-BLOOM.md**: src\islandeditor.viewer\rendering\dx12viewer.cs:1124-1133
- **ENGINE-ATMOSPHERE-IMPL.md**: ambientsettings.cs:120-127 · ambientsettings.cs:30-45 · ambientsettings.cs:80-87 · constants_scattering.fxh:12 · data/shaders/include/functions_scattering.fxh · functions_scattering.fxh:101-125 · functions_scattering.fxh:91-92 · functions_scattering.fxh:92 · include/constants_scattering.fxh · include/constants_scattering.fxh:18-33 · include/functions_scattering.fxh · src/islandeditor.viewer/environment/ambientsettings.cs · src\islandeditor.viewer\rendering\dx12viewer.cs:1640
- **ENGINE-ATMOSPHERE.md**: data/shaders/include/constants_scattering.fxh · data/shaders/include/constants_scattering.fxh:18-33 · data/shaders/include/functions_scattering.fxh · dx12viewer.cs:897-920 · functions_scattering.fxh:101-125 · functions_scattering.fxh:127 · functions_scattering.fxh:91-92
- **ENGINE-EYE-ADAPTATION.md**: src/islandeditor.viewer
- **ENGINE-LIGHTING.md**: src\islandeditor.viewer\environment\ambientsettings.cs · src\islandeditor.viewer\terrain\terrain.cs
- **ENGINE-POST-CONSTANTS.md**: src/islandeditor.viewer/rendering/dx12viewer.cs · src\islandeditor.viewer\rendering\dx12viewer.cs
- **SCATTERING-PRODUCERS.md**: include/constants_scattering.fxh:18-33
- **TERRAIN-SSAO-SPEC.md**: dx12viewer.frame.cs:486-491 · dx12viewer.occlusionvolume.cs:101-137 · dx12viewer.occlusionvolume.cs:103-104 · dx12viewer.occlusionvolume.cs:104 · dx12viewer.occlusionvolume.cs:126 · dx12viewer.occlusionvolume.cs:159 · dx12viewer.occlusionvolume.cs:159-160 · dx12viewer.occlusionvolume.cs:18-19 · dx12viewer.occlusionvolume.cs:21-22 · dx12viewer.occlusionvolume.cs:22 · dx12viewer.occlusionvolume.cs:98 · dx12viewer.props.cs:1230-1236 · dx12viewer.shippedplants.cs:543 · dx12viewer.uploadocclusionvolume · occlusionprobevolume.cs:71-72 · occlusionprobevolume.cs:74 · occlusionprobevolume.cs:74-76 · passes/shadowpass.cs · shadowpass.gpu.cs · shippedplants.cs:544 · src/islandeditor.viewer/app/options.cs:177-180 · src/islandeditor.viewer/passes/occlusionprobevolume.cs:66 · src/islandeditor.viewer/rendering/dx12viewer.occlusionvolume.cs:18-19 · src/islandeditor.viewer/rendering/dx12viewer.shippedplants.cs:532-534 · src/islandeditor.viewer/shaders/terrain.hlsl:1119-1121 · src/islandeditor.viewer/window/camera.cs:259-263

### N.D — shader / corpus / data line number inside a range the body cites, or a decompiled-line number
- **AGENT-LIGHT.md**: 82608128
- **ANNO1800-CBPERFRAME-FILL.md**: 251261 · 43259 · engine-lighting.md:251 · engine-lighting.md:43
- **DECODE-CBPERFRAME-POST.md**: anno1800-cbperframe-fill.md:69 · posteffect_aa_bloom.fx:385-394 · posteffect_aa_bloom.fx:388
- **DELIVERY-LIGHTING-2026-11-10.md**: 1305 · 1306 · 402081 · functions_scattering.fxh:91-92 · posteffect_aa_bloom.fx:438-440 · posteffect_aa_bloom.fx:452-455 · renderer.c:378139-378153 · renderer.c:402081
- **ENGINE-AA-SSAO-BLOOM.md**: ambient_ssao.fx:105-111 · ambient_ssao.fx:118-125 · ambient_ssao.fx:146-167 · ambient_ssao.fx:52 · ambient_ssao.fx:59 · ambient_ssao.fx:88-101 · constants_posteffect.fxh:12-17 · constants_ssao.fxh:12-29 · functions_lighting_base.fxh:705-714 · functions_lighting_base.fxh:811-844 · functions_lighting_base.fxh:823-832 · posteffect_aa_bloom.fx:180 · posteffect_aa_bloom.fx:19 · posteffect_aa_bloom.fx:218-278 · posteffect_aa_bloom.fx:419-444 · renderer.c:290399 · renderer.c:290436-290437 · renderer.c:290442-290445 · renderer.c:290477 · renderer.c:290507 · renderer.c:290511 · renderer.c:290538
- **ENGINE-ANTIALIASING.md**: water_ocean.fx:338-371
- **ENGINE-ATMOSPHERE-IMPL.md**: 213148 · 27357 · constants.fxh:134 · constants.fxh:136 · constants.fxh:215 · constants.fxh:218 · constants.fxh:81 · constants.fxh:83 · constants.fxh:84 · constants_scattering.fxh:12 · engine-lighting.md:211 · engine-lighting.md:27 · functions_scattering.fxh:101-125 · functions_scattering.fxh:91-92 · functions_scattering.fxh:92 · moderate_01.xml:2 · moderate_01.xml:31-95 · moderate_global_03.xml:1-559 · sky.fx:198-234 · terrain.fxh:1718
- **ENGINE-ATMOSPHERE.md**: 12240 · 12242 · 132140148156164173181189197206214222230239247255 · 140143140 · 62768 · 75245246 · 99107115123 · constants.fxh:218 · constants_posteffect.fxh:46-48 · functions.fxh:94-100 · functions_scattering.fxh:101-125 · functions_scattering.fxh:127 · functions_scattering.fxh:91-92 · moderate_01.xml:2 · moderate_01.xml:31-95 · moderate_global_03.xml:152-559
- **ENGINE-EYE-ADAPTATION.md**: 265712 · 265714 · 265715 · 265716 · 265717 · 265718 · 265719 · 265720 · constants_posteffect.fxh:61 · eye_adaptation.fx:158-223 · eye_adaptation.fx:173-215 · eye_adaptation.fx:59 · posteffect_aa_bloom.fx:339-345 · posteffect_aa_bloom.fx:407-414 · posteffect_aa_bloom.fx:412 · posteffect_aa_bloom.fx:489-493
- **ENGINE-LIGHTING.md**: 378601 · 378603 · 378604 · 378606 · renderer.c:378601 · renderer.c:378603 · renderer.c:378604 · renderer.c:378606 · renderer.c:378607 · renderer.c:64673
- **ENGINE-POST-CONSTANTS.md**: 378140 · 378142 · 378150 · 401750 · 402077 · 402078 · 402079 · 402080 · 402081 · 402082 · 402083 · 402084 · 402085 · 402086 · 483141 · 483142 · 483143 · 483144 · 483146 · 483149 · 484370 · constants.fxh:144 · posteffect_aa_bloom.fx:458-462 · posteffect_aa_bloom.fx:99-102 · posteffect_colorgrade.fx:41-59 · renderer.c:378129 · renderer.c:378139 · renderer.c:378139-378153 · renderer.c:378140 · renderer.c:378142 · renderer.c:378150 · renderer.c:378153 · renderer.c:378406 · renderer.c:378412 · renderer.c:378426 · renderer.c:378482 · renderer.c:400901 · renderer.c:401021-401061 · renderer.c:401034 · renderer.c:401750 · renderer.c:402077 · renderer.c:402077-402086 · renderer.c:402078 · renderer.c:402079 · renderer.c:402080 · renderer.c:402081 · renderer.c:402082 · renderer.c:402083 · renderer.c:402084 · renderer.c:402085 · renderer.c:402086 · renderer.c:483141 · renderer.c:483142 · renderer.c:483143 · renderer.c:483144 · renderer.c:483146 · renderer.c:483148 · renderer.c:483149 · renderer.c:483150 · renderer.c:483151 · renderer.c:484366 · renderer.c:484368 · renderer.c:484370 · renderer.c:484373 · renderer.c:484375 · renderer.c:484384
- **SCATTERING-PRODUCERS.md**: 100104 · 110114118 · 120124128 · 130138 · 858868870
- **TERRAIN-SSAO-SPEC.md**: ambient_ssao.fx:190 · ambient_ssao.fx:52 · ambient_ssao.fx:59 · anno1800-render-format-ids.md:73-75 · constants.fxh:100 · constants.fxh:101 · constants.fxh:188 · constants.fxh:189 · constants.fxh:190 · constants.fxh:191 · constants.fxh:192 · constants_ssao.fxh:36 · decode-cbperframe-post.md:231 · decode-cbperframe-post.md:232 · decode-cbperframe-post.md:302-305 · decode-cbperframe-post.md:320 · delivery-lighting-2026-11-10.md:102 · engine-aa-ssao-bloom.md:321 · engine-aa-ssao-bloom.md:450-467 · engine-aa-ssao-bloom.md:470-509 · engine-aa-ssao-bloom.md:505-509 · engine-aa-ssao-bloom.md:513-519 · engine-aa-ssao-bloom.md:531-532 · engine-aa-ssao-bloom.md:535 · engine-aa-ssao-bloom.md:546-547 · engine-aa-ssao-bloom.md:622-637 · engine-aa-ssao-bloom.md:639-656 · engine-aa-ssao-bloom.md:940 · functions_lighting_base.fxh:202-207 · functions_lighting_base.fxh:210-213 · functions_lighting_base.fxh:216 · functions_lighting_base.fxh:217 · functions_lighting_base.fxh:219 · functions_lighting_base.fxh:226 · functions_lighting_base.fxh:257 · functions_lighting_base.fxh:745 · functions_lighting_base.fxh:811-844 · functions_lighting_base.fxh:848-878 · functions_pbr_lighting.fxh:17 · functions_pbr_lighting.fxh:328 · functions_pbr_lighting.fxh:52-54 · renderer.c:290399-290400 · renderer.c:290442-290446 · renderer.c:290507 · renderer.c:290538

### N.E — identifier, literal or XML tag quoted inside a code excerpt or table of the source; the formula/field is carried in the named section
- **AGENT-LIGHT.md**: (this,0,0) · (this,1,1) · *(*(dat_1462bc7d0+0x4d60)+0x4d00) · .zyx · 0.000000 · 0.250000 · 0.300000 · 0.370000 · 0.400000 · 02_psterrain.asm · 0f118?b0… · 3.141593 · 4?0f298?b0… · [0x1462bc798]+0xb0/0xbc/0xc8/0xd4/0xe0/0xec/0xf8/0x140 · [reg+0xb0] · [unused] · ambient+0x80 · ambient+0x80+0x1e4 · ambient+0x90..0x9c · ambient+0xb0..0xbc · c4c1?118?b0… · c5f?118?b0… · cambientsettings+0x6d4 · cambientsettings+0x6f8 · cbperframe.clgtdirection · cgrasstint · cgrittilingrec/alphasharpness/slope · cleaftint · clgtdirectionbound · clgtdirectioninv · cterrainheighttex · ctonemapping* · ctonemappingenabled/maxlinear/white · ctrunktint · cundiscoveredmaxheight · distancecluster_atlasupload_* · f20f118?b0… · f30f118?b0… · f34?0f118?b0… · fun_141c719f0 · fun_141e43a90 · fun_141e678a0 · fun_141e705c0 · fun_141e77c20 · fun_1443d8b60(param_1+0x16,0,0xa8) · fxc · ghproj_shadermgr · param_1+0x1b0/0x1c0/0x1d0/0x1e0/0x1f0/0x1ec · renderomission · singleton+0xb0…+0x157 · texcoord5
- **ANNO1800-CBPERFRAME-FILL.md**: *(0x4d60) · 0.396 · 6.2831855 · <timeenabled>0</> · [+0x138] · [+0x140…+0x14c] · [+0x141] · [+0x150] · [+0x154] · [+0x34] · [+0xe0] · [+0xec] · [0x1462bc780+0x328] · [0x1462bc798+0x18] · [0x1462bc798+0xf8] · [0x1462d7748+0x388] · [rbx+0x4d04] · [rbx+0x4d08] · [rbx+0x4d0c] · [rbx+0x4d10] · cambientsettings+0x6d4 · cambientsettings+0x6f8…+0x700 · cbuffer · coverride* · ctimeofday.x · data/config/export/main/asset/assets.xml · engine-lighting.md:251 · engine-lighting.md:251,261 · engine-lighting.md:43,259 · float4x4 · include/constants.fxh:78-207 · maindata · maptemplate/enlargedtemplatefilename · maptemplate/templatefilename · regiongoodfilter · saturate([ptr+0xba0]+[+0x14]) · saturate([ptr+0xba4]+[+0xc]) · scenariobaseassetguid · session/maptemplate · sessionarctic · sessionmeta · sessionmoderaterandom · sessionsouthamerica · sessionsouthamericarandom · shufps
- **DECODE-CBPERFRAME-POST.md**: 0.0f · 0.2f · [+0x138] · [0x1462bc6e8]+0x11c · [0x1462bc6e8]+0x138 · [0x1462bc780] · [0x1462bc798]+0x140 · [0x1462bc798]+0x144 · [0x1462bc798]+0x148 · [0x1462bc798]+0x14c · [0x1462bc798]+0x150 · [0x1462bc798]+0x154 · [0x1462bc798]+0xe0 · [0x1462bc798]+0xe0…+0xe8 · [0x1462bc798]+0xec · [0x1462bc798]+0xec…+0xf4 · [ambient+0x7b4] · [r15+0x138…0x142] · [rbp+0x120] · [rbp+0x142] · [rbx+…] · [rcx+0x13b…] · [rdx+0x13b…] · anno1800-cbperframe-fill.md:69 · c323fd6b…da1e7 · cbuffer · constants_posteffect.fxh:12,64 · coverrideglossinessvalue · coverridemetallicenabled · coverridemetallicvalue · cscreenreflectframecounter · cscreenreflectresfactor · cupscalemipbias · cupscalemipbiasgrad · disasm · fun_14020ac10(this) · fx/posteffect_aa_bloom.fx:367-394 · fx/posteffect_aa_bloom.fx:377 · fx/posteffect_aa_bloom.fx:388 · posteffect_aa_bloom.fx:385-394 · rcpss · reference/shaders/1800/data/shaders/include/constants.fxh:78-207 · reference/shaders/1800/data/shaders/include/constants_posteffect.fxh:12 · searchbytes · sqrtss · verify
- **DELIVERY-LIGHTING-2026-11-10.md**: 1/(x+1) · 14xx · 2.12 · 4.19 · <absorption> · <ambientvariance> · <bloombias> · <bloombrightness> · <castshadows> · <causticcolor> · <clusteredshading> · <colorbalanceshadowsvariance> · <colorgraph> · <daynight_transform><fadetime/timeslice/applyrandomoffset> · <diffuse.r/g/b/a> · <falloff> · <foamcreationthreshold/strength> · <foamstreaking> · <lensflare> · <lightdepth> · <lighttexture> · <phi> · <raintintenabled> · <range> · <scaofadeend> · <scaofadestart> · <scaominambient> · <secondlightcolorvariance> · <secondlightoffset> · <slopescatteringfactor> · <specularcubepath0/1> · <sunsupportlightcolor> · <sunsupportlightdirection> · <texturevolume> · <theta> · <thirdlightcolorvariance> · <thirdlightoffset> · <viewdepth> · <viewdepthexponent> · <volume> · <water><watercolordeep/shallow> · <watercolor> · <waveamplitudes0..2> · <wavechoppiness0..2> · <wavefrequencies/amplitudes/velocities/choppiness0..2> · <wavefrequencies0..2> · <wavevelocities0..2> · <…highlights…> · <…midtones…> · [0x1462bc6e8+0x141] · [cposteffectmanager+0x330] · _irradiancelerp · a*b*0.9 · amd_ffx_* · buildconstants[16..18] · cabsorption · calculatecloudshadow · calculateinversecloudshadowfac · calculateshadowmatrices · cambientsettings+0x750 · cambientsettings+0xc0c/0xc20/0xc24 · camera.xml · camy/far · cbackbuffersizerec · cbperframe+0x110/+0x114 · cbperframe+0x12c · cbperframe+0x13c · cbperframe+0x16c · cbperframe+0x170/+0x180 · cbperframe+0x19c · cbperframe+0x1a4 · cbperframe+0x24..0x30 · cbperframe+0x30 · cbperframe+0xc8/+0xd0/+0xd8 · cbperframe+0xe0/+0xe4/+0xe8 · cbposteffect+0x00/0x04/0x08 · cbscattering+0x0c/+0x1c · cbscattering+0x60 · cbshadow+0x030 · cbuffer* · ccausticsintensity · ccloudparameters · ccloudshadowsdeltas · ccloudtexcoord0..2 · cdaynight.z=1 · cdbg* · cdebristex · cenvironmentrotation · cfogcolor · cgrasstint · cinvertcloudshadows · clastframeblend · cleaftint · clightclusterbuffer · cloud_layer* · cnightglowmap · constants[24..26] · constants[35] · constants_shadow.fxh · coverride* · cpointlights · craingustintensity · creflectiondepthmap · cscalculateshadowmatrices · cscalculatesplits · cshadowmanager · cshadowmanager+0x1ec · cshadowsampleoffsets[16] · csnowtimer · csplashtex · cspotlights · csreducelightbounds · csreducez · ctrunktint · cupscale* · cwaterlightdepth · cwaterviewdepth · cweathervisibilities · d32_float · data/config/engine/ambientsettings/local/<area>.xml · data/graphics/effects/noise/blue_noise_32_0.dds · data[79] · dbg+0x874..0x884 · default.pfx:1-41 · diffusecubepath0..2 · docs/anno1800/engine/engine-camera.md · effects/clouds/weather_0.dds · effects/environment/cloud_layer_0..4.dds · enable_clustered_decals · enable_screen_space_reflections · engine-settings-re-results.md · engine-shadow-pass.md · engine-shadows.md · engine-water.md · functions_shadow.fxh:157-176 · functions_shadow.fxh:36-123 · functions_shadow.fxh:450-462 · functions_wetness.fxh · getsuncamambientfactor · input.nightglow · light_index_tex_size · luttexturepath2 · measuredscale · night_glow_enabled · pointlight · post0.x/.y/.z · post1.x · post1.y/.z/.w · posteffect_aa_bloom.fx:438-440 · posteffect_aa_bloom.fx:452-455 · prop_terrain.fx · propdaynight · psshadow2obj · r16g16b16a16_float · r16g16b16a16f · r32_typeless · renderer.c:378139-378153 · renderer.c:402081 · renderomission · renderprovenance · rendertargetcoords2d · rf_d24s8 · rf_d32fs8 · ro-placement · roughness · roughness*4 · rt_shadow_depth · samplecmplevelzero · sampletexturecube_lod · saturate((cskyclouddensity-0.5)*2) · setgraphicsroot… · settings+0x64 · settings+0xf0 · shaders/{post,terrain,prop}.hlsl · shadervisibility.all · shadow.fx:117-208 · shadow.fx:219-231 · shadow.fx:488-516 · specularcubepath0..2 · spotlight · t11/t12 · t13/t14 · vsobj2shadownormaloffsetbias* · w=(1,0,0) · weather* · writesrv
- **ENGINE-AA-SSAO-BLOOM.md**: #define · 'anti-aliasing' · 'smaa' · (offset−0x4c)/4 · (w<<16)|h · .data · .sdata · 0.000000 · 0.100000 · 0.650000 · 1.500000 · 1.800000 · 347.09 · ambient_ssao.fx:118-125 · ambient_ssao.fx:52 · ambient_ssao.fx:59 · ambient_ssao.fx:88-101 · ambientsettings/default · ao_blurx · ao_blury · ao_compute · ao_reinterleave · array.array · blurhorizontal · blurhorizontalwide · blurvertical · blurverticalwide · bright0→bright1→bright2→bright1→bright0 · bright1 · cblursharpnessfardepth · cblursharpnessnear · cblursharpnessneardepth · cenginesettings+0x50 · cenginesettings+0x60 · cenginesettings+0x64 · cforegroundradiuspixels · clineardepthtex · constants_posteffect.fxh:12-17 · constants_ssao.fxh:12-29 · creategraphicspipelinestate · csaoblury · cuvtoview1 · d3d12_resource_state_pixel_shader_resource · dat_1462d7748+0x310 · data/config/gui/texts_english.xml:35671-35696 · data/shaders/fx/posteffect_aa_bloom.fx:12-22 · docs/anno1800/engine/engine-debugging.md:101 · docs/anno1800/engine/engine-post-constants.md · docs/anno1800/engine/engine-renderer.md:270 · docs/anno1800/engine/engine-renderer.md:272 · engine+0x40 · engine+0x40/+0x48 · entry[antialiasing].+0x20 · failure_config.cfg · fun_141dc4120 · functions_lighting_base.fxh:705-714 · functions_lighting_base.fxh:811-844 · functions_lighting_base.fxh:823-832 · include/functions.fxh · int_max · jpype · logs\*.txt · memoryblock.getbytes(address,int) · outline_stencil_ref · posteffect_aa_bloom.fx:180 · posteffect_aa_bloom.fx:19 · posteffect_aa_bloom.fx:218-278 · posteffect_aa_bloom.fx:419-444 · r11g11b10_float · refs=0 · renderer.c:290399 · renderer.c:290436-290437 · renderer.c:290442-290445 · renderer.c:290477 · renderer.c:290507 · renderer.c:290511 · renderer.c:290538 · renderer.c:nnn · resolvesubresource · rt_model · s\m\a\a · sampledesc.count · smaa_ · strings_matching(['scao']) · strings_matching(['smaa']) · w<<16
- **ENGINE-ANTIALIASING.md**: *(lvar5+0xf0) · computefresnel · creflectioncolormap · creflectiondepthmap · data/shaders/fx/posteffect_ssr.fx · fun_141cd13c0 · getscreenspacereflection · gfx+0x40 · ghproj_power · pswaterreflection · rt_reflection_map_depth · rt_reflection_map_temp · rtt_water_reflection · settings+0x40..+0x7f · settings+0x64 · settings+0xed · settings+0xf0 · settings: · water_ocean.fx:338-371 · water_reflection.fx · waterps
- **ENGINE-ATMOSPHERE-IMPL.md**: "debug" · "gui" · "rd3d::cframebuffer12::create" · "renderengine_set_clearcolor" · "terrain" · "underwater" · *(*(tls+0x1560)+0x28) · 0.000000 · 0.6885 · 0.9868 · 1.5408 · 1.59 · 2.0612 · <atmosphere><slopescatteringfactor> · <c.a>… · <globalname>moderate_global_03</> · <i><t>… · <i><t>…</><c.r>…</><c.g>…</><c.b>…</><c.a>…</> · <r><g><b> · <slopescatteringfactor> · [0x1462bc7d0]+0x4d60 · _guard_check_icall · _mine · _quick · ambientsettings.shade · b0+0x00 · b0+0x130 · b0+0x160 · b0+0x170 · b0+0x180 · b0+0x18c · b0+0x20 · b0+0x30 · cambientsettings+0x750 · cbscattering+0x60 · ccloudboxdense · cleardepthstencilview · clearrendertargetview · colour*scale · constants.fxh:134 · constants.fxh:136,138 · constants.fxh:215 · constants.fxh:218 · constants.fxh:81 · constants.fxh:83 · constants.fxh:84 · creflectioncolormap · crenderengine::registerpasses · d3d12_clear_value · data/config/engine/ambientsettings/global/moderate_global_03.xml:1-559 · data/config/engine/ambientsettings/local/moderate_01.xml:31-95 · data/shaders/** · docs/anno1800/engine/engine-atmosphere.md · docs/anno1800/engine/engine-lighting.md:27 · docs/anno1800/engine/engine-renderer.md · docs\anno1800\reference\testings\rd3d-device12.md · docs\anno1800\reference\testings\rd3d-passbind.md · docs\anno1800\reference\testings\rd3d-targets.md · engine-lighting.md:211 · engine-lighting.md:27,357 · evalfloat4 · evalscalar · fun_141c39400 · fx/sky.fx:198-212 · fx/sky.fx:198-234 · fx/sky.fx:247-254 · fx/sky.fx:312-325 · fx/sky.fx:48-55 · fx/water_ocean.fx · fx/water_ocean.fx:212 · fx/water_ocean.fx:702 · ghproj · ghproj_claude · ghproj_targets · horizoncolorgraph(t) · horizonfalloffgraph(t).a · include/constants.fxh:78 · include/functions.fxh · include/functions_sky.fxh · include/terrain.fxh · include/terrain.fxh:1712 · include/terrain.fxh:1717-1718 · include/terrain.fxh:500-501 · include/terrain.fxh:610 · lab_141c39320 · lab_141c39380 · lab_141c39390 · lab_141c393a0 · lab_141c393d0 · lab_141c394e0 · lab_141c396f0 · lab_141c39880 · lightinggraph.evaluate(t) · local/<area>.xml · moderate_01.xml:2 · r8d=0xc · r8d=0xd · r9d=0xffffffff · register(b0) · register(b1) · renderomission · rtt_default_depth_copy · scatteringfalloffgraph(t).a · scatteringintensitygraph(t).a · scatteringstartgraph(t).a · sky+0x138 · skyatmosphere.graph · skyatmosphere.reportomissions · skyatmosphere.scalar · suncolorgraph(t) · terrain.fxh:1718 · tofloat3(f) · vtable+0xa8 · vtbl+0x50 · zenithcolorgraph(t)
- **ENGINE-ATMOSPHERE.md**: 0.07 · 0.12 · 1.203 · 1.218 · 1.59 · 1.6376e-3 · 3.39 · 610.637 · 91.773 · <atmosphere><slopescatteringfactor> · <globalname>moderate_global_03</> · <horizoncolorvariance> · <slopescatteringfactor> · <zenithcolorvariance> · cambientsettings+0x750 · cambientsettings+0x758/0x760/0x768/0x77c/0x79c · cambientsettings+0xa0 · cambientsettings+0xc94/+0xd94/+0xe94 · cambientsettings::read · cambientsettings::scale · cbscattering+0x60 · cbskycube · ccloudboxsparse/dense · cluttexture0/1/2 · cmoonmap · computeskyandsuncolor · constants.fxh:218 · constants_posteffect.fxh:46-48 · cskyrendertarget · d3d12_resource_dimension_texture3d · data/config/engine/ambientsettings/global/<globalname>.xml · data/config/engine/ambientsettings/global/moderate_global_03.xml · data/config/engine/ambientsettings/global/moderate_global_03.xml:152-559 · data/config/engine/ambientsettings/local/<area>.xml · data/config/engine/ambientsettings/local/moderate_01.xml:31-95 · data/graphics/effects/color_grading/*.png · data/shaders/** · data/shaders/fx/posteffect_aa_bloom.fx · data/shaders/fx/posteffect_colorgrade.fx · data/shaders/fx/sky.fx · data/shaders/include/constants_posteffect.fxh · data/shaders/include/functions.fxh · data/shaders/include/functions_sky.fxh · data/shaders/include/terrain.fxh · docs/anno1800/engine/engine-lighting.md · enginesettings/default.xml · evalfloat4 · evalscalar · fpp_moderate_01_old.png · fun_140077d90 · fun_141ceeed0 · functions.fxh:94-100 · ghproj_fxo · horizoncolorgraph(t) · horizonfalloffgraph(t).a · luttexturepath2 · moderate_01.xml:2 · p[0x24] · p[0x44] · p[0x70..0x7c] · psmain · renderomission · scatteringfalloffgraph(t).a · scatteringintensitygraph(t).a · scatteringstart/intensity/falloff · scatteringstartgraph(t).a · src\islandeditor.viewer · suncolorgraph(t) · zenithcolorgraph(t) · …variance
- **ENGINE-EYE-ADAPTATION.md**: 0.0009765625 · 0.03125 · 1000.0f · [0x1462bc780] · [16+i] · [engine+0x340] · [engine+0x344] · [engine+0x348] · [engine+0x34c] · [engine+0x354] · [engine+0x358] · [numthreads(...)] · [numthreads(1024,1,1)] · [singleton+0x120] · [singleton+0x128] · [singleton+0x130] · ambientstate+0x30 · cadaptationspeeddown · cadaptationspeedup · chistogramfiltermax · chistogramfiltermin · chistogrammax · cmergedhistogramout/in · cmergedhistogramout[64] · cminexposure · cpertilehistogramsout/in · crenderengine+0x330 · crenderengine+0x338…+0x358 · crenderengine+0x48 · cscalculateexposure(1) · csclear · csmergehistograms(ceil(tiles/1024)) · dat_1462bc690 · data/config/engine/** · data/config/engine/ambientsettings/local/*.xml:86 · data/shaders/fx/posteffect_aa_bloom.fx · data/shaders/include/constants_eye_adaptation.fxh:17 · disable_eye_adaptation\0 · eye_adaptation.fx:158-223 · eye_adaptation.fx:173-215 · eye_adaptation.fx:59 · file.db · file:line · fun_141e83f50 · fun_141ee6030 · fun_141ee8780 · fun_141ee8780(param_1) · fx_version · ghproj_anim · interlockedadd · l"data\shaders\fx\eye_adaptation.fx" · max(color,0) · posteffect_aa_bloom.fx:412 · true
- **ENGINE-LIGHTING.md**: "time" · 1.000000 · <ambientvariance> · <r> · <timeenabled>0</timeenabled> · [rbx+0x18] · _ambientshare · _dat_14550f1e0…1ec · _dat_14550f640…64c · _diffuseshare · ambientcolour · cbperframe+0x140 · cbperframe+0x170/+0x180 · cbperframe+0x18c · clgtdirectioninv · data/config/engine/ambientsettings/global/<globalname>.xml · diffusecolour · fun_141e43a90 · fun_141e78ed0 · maindata\data0.rda · paths.ambientglobalfile(globalname) · rdi+0x60 · renderer.c:64673 · sky+0x18 · sky+0x20 · sky+0x28 · sky+0x38 · source.tryfind
- **ENGINE-POST-CONSTANTS.md**: *(float*)(dat_1462bc5e0+0x34) · *(float*)(dat_1462bc698+0x128) · -1.0f · .data/.sdata/.rdata/.data2 · 100.0f · ambientsettings/*.xml · cbackbuffersizerec · ccolorgrade · ccolorize · cgodrays · cluttexture0/1/2 · clutweights[0..2] · cmirage · cmotionblur · constants.fxh:144 · csnowdrift · cupscalemipbias · cupscalemipbiasgrad · cworldend · dat_1462bc698+0x190/+0x198 · dat_1462d7748 · data/config/engine/enginesettings/ · data/config/engine/enginesettings/default.xml · data/graphics/effects/noise/blue_noise_32_0.dds · data/graphics/effects/noise/noise01.png · data/graphics/effects/noise/noise_3d.dds · data/graphics/effects/noise/noise_tex_3_16.png · default.pfx:100 · default.pfx:108 · default.pfx:116 · default.pfx:124 · default.pfx:132 · default.pfx:138 · default.pfx:145 · default.pfx:51 · default.pfx:55 · default.pfx:59 · default.pfx:84 · default.pfx:92 · disassemblecommand · dxgi_format_r8_unorm · enginesettings/*.xml · extended.xml · file.db · fun_141e43a90 · fun_141e66650 · fun_141e678a0 · fun_141ee6030 · fun_141ee6b90 · fvar41/((*(float*)(device+0x34)-1)+fvar41) · getinstructionat · getinstructionat(0x141231cb9) · l"..." · luttexture.samplelevel · posteffect_aa_bloom.fx:99-102 · posteffect_colorgrade.fx:41-59 · refs=0 · renderer.c:378139-378153 · renderer.c:400901 · renderer.c:400928/400935 · renderer.c:401021-401061 · renderer.c:401750 · renderer.c:402077-402086 · renderer.c:402081 · rph_* · w[i]
- **SCATTERING-PRODUCERS.md**: *(0x1462bc638) · 2.0612 · <atmosphere><slopescatteringfactor> · <slopescatteringfactor> · [+0x794] · [+0x7e4] · [r15+0x810] · [rbx+0x7ec] · [rcx+0x8..0x10] · [rcx+0xc0] · [rcx+0xc8] · cambientsettings* · cambientsettings+0x750 · cambientsettings+0x75c · cbscattering+0x2c · cbscattering+0x5c · cbscattering+0x60 · cprojdesc.x · data/config/engine/ambientsettings/local/south_america_caribic_01.xml · ghproj_tier · global/south_america_caribic.xml · image_scn_mem_execute · movdqa · movdqu · movlps · movupd · renderomission · saturate(·) · scat_atmp.txt · south_america_caribic_01.xml
- **SCATTERING-VIEWER-STATUS.md**: 03:0x · computeskyandsuncolor · docs/anno1800/engine/scattering-producers.md · docs/anno1800/water/anno1800-water.md · docs/anno1800/water/water-cross-reference.md · global/south_america_caribic.xml · graph*variance · renderomission · state+0x7f0/+0x7fc/+0x804/+0xba4/+0xbac
- **TERRAIN-SSAO-SPEC.md**: -1/radius^2 · 1*ssao · 4.15 · _heightrecx/_heightrecz · _occlusionvolume · ambient_ssao.fx:190 · ambient_ssao.fx:52 · ambient_ssao.fx:59 · anno1800-render-format-ids.md:73-75 · brighter · buildconstants · camera.nearplane · cblursharpnessfardepth · cblursharpnessnear · cblursharpnessneardepth · cbperframe+0xc4 · cforegroundradiuspixels · cocclusionprobetex · constants.fxh:100 · constants.fxh:101 · constants.fxh:188 · constants.fxh:189 · constants.fxh:190 · constants.fxh:191 · constants.fxh:192 · constants_ssao.fxh:36 · coutquartersizeviewdepthtex0..7 · cprobefading.x · cprobetexsizerec · csamplecount · csaoblury · cterrainselfshadowlength · d32_float · decode-cbperframe-post.md:231 · decode-cbperframe-post.md:302-305 · decode-cbperframe-post.md:320 · depth_equal · depthwrite · descriptorrange1 · docs/anno1800/engine/anno1800-render-format-ids.md · docs/anno1800/engine/decode-cbperframe-post.md · docs/anno1800/engine/decode-cbperframe-post.md:232 · docs/anno1800/engine/engine-aa-ssao-bloom.md · docs/anno1800/engine/engine-pass-inventory.md · docs/anno1800/engine/engine-pass-inventory.md:199 · docs/audit/delivery-lighting-2026-11-10.md:102 · docs/audit/render-gaps-2026-11-10.md:33 · docs/audit/{delivery-lighting,render-gaps}-2026-11-10.md · drawshippedterrain · e_invalidarg · engine-aa-ssao-bloom.md:321 · engine-aa-ssao-bloom.md:450-467 · engine-aa-ssao-bloom.md:470-509 · engine-aa-ssao-bloom.md:505-509 · engine-aa-ssao-bloom.md:513-519 · engine-aa-ssao-bloom.md:531-532 · engine-aa-ssao-bloom.md:535 · engine-aa-ssao-bloom.md:546-547 · engine-aa-ssao-bloom.md:622-637 · engine-aa-ssao-bloom.md:639-656 · engine-aa-ssao-bloom.md:940 · events.jsonl · file:line · functions_lighting_base.fxh:210-213 · functions_lighting_base.fxh:217 · functions_lighting_base.fxh:745 · functions_lighting_base.fxh:811-844 · functions_lighting_base.fxh:848-878 · inputao · loaddepthms · min(1,ssao) · occlusionprobevolume.sum/encode · pixel_shader_resource · r32_float · r32_typeless · r8g8b8a8_snorm · recordframe · reference/shaders/1800/data/shaders/{include,fx} · renderer.c:290399-290400 · renderer.c:290442-290446 · renderer.c:290507 · renderer.c:290538 · renderomission · ro-other · rt_shadow_depth · rwtexture2darray · samplelargescalespecocclusion · samplespecularocclusion · sampleterrainheightmap · saturate(1-2*ao) · staticsamplerdescription · uploadscattering · writeocclusionsrv

### N.F — cross-references and code fragments containing commas (same reasons as N.D/N.E)

- `engine-lighting.md:251,261` (docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md)
- `engine-lighting.md:43,259` (docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md)
- `constants_posteffect.fxh:12,64` (docs/anno1800/engine/DECODE-CBPERFRAME-POST.md)
- `memoryblock.getbytes(address,int)` (docs/anno1800/engine/ENGINE-AA-SSAO-BLOOM.md)
- `constants.fxh:136,138` (docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md)
- `engine-lighting.md:27,357` (docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md)
- `[numthreads(1024,1,1)]` (docs/anno1800/engine/ENGINE-EYE-ADAPTATION.md)
- `max(color,0)` (docs/anno1800/engine/ENGINE-EYE-ADAPTATION.md)
- `docs/audit/{delivery-lighting,render-gaps}-2026-11-10.md` (docs/anno1800/engine/TERRAIN-SSAO-SPEC.md)
- `min(1,ssao)` (docs/anno1800/engine/TERRAIN-SSAO-SPEC.md)
- `reference/shaders/1800/data/shaders/{include,fx}` (docs/anno1800/engine/TERRAIN-SSAO-SPEC.md)
- `(this,0,0)` (docs/anno1800/reference/testings/AGENT-LIGHT.md)
- `(this,1,1)` (docs/anno1800/reference/testings/AGENT-LIGHT.md)
- `fun_1443d8b60(param_1+0x16,0,0xa8)` (docs/anno1800/reference/testings/AGENT-LIGHT.md)
- `shaders/{post,terrain,prop}.hlsl` (docs/audit/DELIVERY-LIGHTING-2026-11-10.md)
- `terrain/{terrainbuilder.ambient,terrainmesh}.cs` (docs/audit/DELIVERY-LIGHTING-2026-11-10.md)
- `w=(1,0,0)` (docs/audit/DELIVERY-LIGHTING-2026-11-10.md)
