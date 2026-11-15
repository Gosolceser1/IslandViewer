# The shipped waterfall effect data (Anno 1800)

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Scope: the bytes of a waterfall effect — the `.cfg` that declares it and the `.rdp`
particle documents it names — decoded to the point where a renderer can consume them. The reader is
`src/IslandEditor.Sequence/WaterfallEffect.cs` (`WaterfallEffect` / `WaterfallEmitter` /
`WaterfallParticleSystem` / `WaterfallParticle`), the population audit is
`src/IslandEditor.Sequence/WaterfallEffectAudit.cs` (`SequenceCore --waterfalls <game> [csv]`), and the
tests are `tests/IslandEditor.Tests/WaterfallEffectTests.cs`. ~~**No waterfall renderer exists yet**~~
(**superseded 2026-11-13:** a renderer exists — `Water/WaterfallTextures.cs` +
`Water/WaterfallScene.cs` + `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl`, evidence in
`docs/anno1800/water/ENGINE-WATERFALLS.md` §8). This document is about the data only; the two rows that
were UNKNOWN here (`T_Rotations`, `MaxScale`) are now settled by the shipped shader and are marked so
below (§3, §6, §9).

Everything below is measured from the install in `<game>\maindata`
(`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`, Anno 1800 with every DLC), read
through the project's own RDA index. Status words follow `docs/process/ENGINEERING-STANDARDS.md` §3:
**verified** (I can name the bytes), **observed** (seen in samples), **assumed**.

## 1. What ships

| fact | count | how |
|---|---|---|
| `.cfg` files in the install | **7,927** | read every one to look for the token `waterfall` |
| `.cfg` whose **file name** carries `waterfall` | **6** | the effect objects themselves |
| `.cfg` that mention `waterfall` in their text | **78** | 6 named + 72 others |
| …of those, that name a waterfall **particle document** | **51** | 27 pass a mention of the word without playing one (`skipped` in the audit) |
| `.rdp` files whose **name** carries `waterfall` | **20** | 2,909,114 B, 2,349 particles, 179,348 ticks |
| …named by at least one shipped `.cfg` | **14** | the audit's 182 emitter rows |
| …named by no `.cfg` | **6** | `waterfall_bottom_flow`, `waterfall_falling_white_middle`, `waterfall_falling_white_top`, `waterfall/hit_bottom`, `waterfall/hit_bottom_02`, `waterfall_middle_spray` |
| islands in the install | **301** | |
| islands that place a waterfall asset | **100** | `assets.xml` GUID → `.cfg`, then the island's own `gamedata.data` |
| waterfall placements | **3,113** | |
| particle streams those placements play | **8,749** | placements × the emitters of the selected config |

The six effect configs, and the particle documents each names:

| config | bytes | Center | Extent | Radius | emitters | distinct `.rdp` |
|---|---|---|---|---|---|---|
| `data/graphics/effects/water/waterfall_01.cfg` | 6,600 | 0.563978, 2.46506, −0.029898 | 1.562978, 6.028492, 1.693699 | 6.454009 | 5 | 3 |
| `data/graphics/effects/water/waterfall_01_bttm.cfg` | 3,883 | 1.652084, 2.380954, 0.031942 | 3.960287, 3.516716, 2.896043 | 6.036408 | 3 | 3 |
| `data/graphics/effects/water/waterfall_02_bttm.cfg` | 1,660 | same as `_01_bttm` | same as `_01_bttm` | 6.036408 | 1 | 1 |
| `data/graphics/effects/water/waterfall_03_bttm.cfg` | 2,809 | 0.120008, 0.089856, 0.008326 | 0.864153, 0.568848, 1.222642 | 1.601625 | 2 | 2 |
| `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` | 6,636 | same as `_01` | same as `_01` | 6.454009 | 5 | 3 |
| `data/graphics/effects/animated/waterfall_01.cfg` | 6,302 | −2.143782, 3.774853, −0.554913 | 3.788941, 4.449318, 2.30745 | 6.283059 | 3 | 3 |

`waterfall_01.cfg` and `_01_bttm.cfg`/`_02_bttm.cfg` carry the **same `Center`/`Extent`**, which is the
sibling `.ifo` `BoundingBox` (`waterfall_01.ifo`: position `0.5639783, 2.46506, −0.029898`, extents
`1.562978, 6.028492, 1.693699`). The `_03_bttm` box is ten times smaller and `_02_bttm` reuses
`_01_bttm`'s box — the bottom spray of the same fall.

`data/graphics/effects/animated/waterfall_01.cfg` is **not placed by any island**: it is the texture
sheet variant (`waterfall_01.rdm` + the three `waterfall_foam*` particle documents).

### Which config the islands actually use

| placements | config |
|---|---|
| 1,308 | `data/graphics/effects/water/waterfall_03_bttm.cfg` |
| 831 | `data/graphics/effects/water/waterfall_01.cfg` |
| 527 | `data/graphics/effects/water/waterfall_02_bttm.cfg` |
| 392 | `data/graphics/effects/water/waterfall_01_bttm.cfg` |
| 55 | `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` |

`waterfall_03_bttm.cfg` is the most-placed one — a three-second bottom splash is what most islands
carry, and the full fall (`waterfall_01.cfg`, six emitters/streams) is placed 831 times.

## 2. The document format

Both `.cfg` and `.rdp` are the engine's **pseudo-XML**, shipped as text:

* an element opens with `<Name>`, and closes with `</>` (the innermost open element) or `</Name>`;
  both spellings occur — `.rdp` uses `</>` everywhere, `.cfg` closes its `Config` nodes by name;
* a leaf's value is the text up to the next `<` (whitespace trimmed);
* in a `.rdp` a leaf may instead carry **binary**: the text `CDATA[`, then a little-endian `uint32`
  **byte count**, then that many raw bytes, then `]`.

That count is not optional: the payloads contain `0x00`, `0x0A`, `0x0D` and `0x3C` (`<`), so scanning
for the `]` terminator is ambiguous. It is checked on every read — the byte after the declared length
must be `]`, otherwise the reader refuses the file and names the offset
(`WaterfallDocument.Parse`, `WaterfallFormatException`).

`.rdp` is a **flat** list of top-level elements (no single wrapper element); `.cfg` wraps everything in
one `<Config>` whose `<ConfigType>` is `MAIN`.

### Element offsets, `waterfall_falling_white_new.rdp` (55,436 B, the stream `waterfall_01.cfg` plays)

| element | `<` at | payload | content |
|---|---|---|---|
| `FrameCount` | 0x0000 | — | `66` |
| `FrameTime` | 0x0013 | — | `33.333336` |
| `Looped` | 0x002c | — | `1` |
| `ParticleCount` | 0x003a | — | `56` |
| `SelfOcclusion` | 0x0050 | — | `0` |
| `Lighting` | 0x0065 | — | `1` |
| `DoSort` | 0x0075 | — | `0` |
| `Invincible` | 0x0083 | — | `0` |
| `MaxScale` | 0x0095 | — | `0.230400` |
| `Center` | 0x00ac | — | `x 0.650626  y -3.730574  z -0.008494` |
| `Extents` | 0x00eb | — | `x 1.313403  y 3.865170  z 0.501239` |
| `TexturePath` | 0x0129 | — | `data\graphics\effects\particles\maps\static_atlas\effects_particle_atlas_01.psd` |
| `Materials` | 0x018a | — | 4 × `Material` |
| `P_Starts` | 0x059e | 0x05a8 | 112 B = 56 × `uint16` |
| `P_Ends` | 0x0628 | 0x0630 | 112 B = 56 × `uint16` |
| `P_Materials` | 0x06b0 | 0x06bd | 56 B = 56 × `uint8` |
| `TotalTickCount` | 0x0705 | — | `3344` |
| `T_Positions` | 0x071e | 0x072b | 20,064 B = 3,344 × 6 |
| `T_Rotations` | 0x559b | 0x55a8 | 10,032 B = 3,344 × 3 |
| `T_Scales` | 0x7ce8 | 0x7cf2 | 10,032 B = 3,344 × 3 |
| `T_Colors` | 0xa432 | 0xa43c | 13,376 B = 3,344 × 4 |

Offsets differ per file (the text lengths differ), so nothing reads by offset: the reader walks the
elements and uses the declared counts. The second document measured byte for byte is
`waterfall_bottom_flow.rdp` (4,162 B: `FrameCount` 55, `ParticleCount` 4, `TotalTickCount` 204,
`P_Starts`@0x02a3 8 B, `T_Positions`@0x0321 1,224 B, `T_Rotations`@0x0806 612 B,
`T_Scales`@0x0a84 612 B, `T_Colors`@0x0d02 816 B).

## 3. What each field is

`status` is the evidence level. "20/20" means every shipped waterfall `.rdp` was checked.

| field | meaning | status |
|---|---|---|
| `FrameCount` | frames in one loop of the baked animation (49…114 shipped) | **verified**: it is the modulus of the `P_Starts`/`P_Ends` frame indices (§4) |
| `FrameTime` | one frame's duration; the shipped values are 16.6667, 17.9167, 22.5 and 33.3333 ms | **observed**: the number is read as shipped; that the unit is **milliseconds** is **inferred** (33.333336 ≈ 1000/30, 17.916666 ≈ 1000/55.8, and nothing else makes a 49–114 frame loop a plausible effect length) |
| `Looped` | the effect repeats (`1` in 20/20) | **verified** value, meaning by name |
| `ParticleCount` | particles alive over one loop | **verified**: `P_Starts`/`P_Ends`/`P_Materials` are exactly that many entries |
| `SelfOcclusion` | a soft-particle self-occlusion flag | **observed** (`1` in 4 of 20 files); only one of those four ships the matching stream (§5) |
| `Lighting`, `DoSort`, `Invincible` | draw-state flags | **observed** (values present; no engine path traced) |
| `MaxScale` | **the per-config maximum particle size** (`ParticlePerInstanceScaleMax`), i.e. the factor the normalised scale texel is multiplied by: `scale = sample.xyz * MaxScale` | ~~**observed**: … whether the renderer multiplies the normalised scale by it is **UNKNOWN**~~ **CONFIRMED 2026-11-13** by the shipped shader, `functions_particle.fxh:638-651` (`scale = scaleSample.xyz; scale *= cParticlePerConfigData[…].ParticlePerInstanceScaleMax`, the field filled from `P+0x10` = `MaxScale`, `ENGINE-WATERFALLS.md` §3.5-3.6). This also explains the earlier observation: the **255 byte** is the normaliser (`byte/255` = 1.0 on the largest axis of some particle), not `MaxScale` — so the two numbers are expected to differ in every file |
| `Center`, `Extents` | the box the stored positions are normalised to; `Extents` is a **half** size | **verified** (§5) |
| `TexturePath` | the authored atlas (`*.psd`, not a shipped `.dds`): 8 of 20 files carry it, the others inherit the material's `MovieTexPath` or name no texture | **verified** value; the resolution of `*.psd` → `_0.dds` pages is the existing texture path's business |
| `Materials/Material` | the sprite/sub-sprite list: `ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH`, `Additive`, `MovieFPS`, `MovieTexPath` | **verified** values (1–4 per file, 26 in total); their rendering meaning is **observed by name only** |
| `P_Starts`, `P_Ends` | the frame each particle appears on and the last frame it is alive on, **wrapping** the loop | **verified** (§4) |
| `P_Materials` | one `uint8` per particle: index into `Materials` | **verified**: every value is below the declared material count (reader refuses otherwise) |
| `TotalTickCount` | total per-frame samples across all particles | **verified** (§4) |
| `T_Positions` | 3 × `int16` per sample: the particle's position, normalised to `Center ± Extents` | **verified** (§5) |
| `T_Rotations` | **three half-angles** `h = byte · π / 255` — byte 0 → X, byte 1 → Y, byte 2 → Z, all three negated, composed `q = qY(−2h1) · qZ(−2h2) · qX(−2h0)` (Hamilton, X first); stored on the GPU as `(qx,qy,qz,qw)·0.5 + 0.5` in `R8G8B8A8_UNORM` | ~~**UNKNOWN** (§6)~~ **CONFIRMED 2026-11-13** (§6): CPU decode `FUN_141edba50` at `0x141edbb06…0x141edbc3x` (×2π, ÷255, ×0.5 → half-angle, `ENGINE-WATERFALLS.md` §4.1), the unique algebraic composition over an exhaustive axis/sign/order search (§4.2), and the consumer `FetchRotationData`: `rotation = sample*2 − 1` (`functions_particle.fxh:615-624`) → `RotateWithQuaternion`, which uses `.w` (`functions.fxh:298`) |
| `T_Scales` | 3 bytes per sample: one per axis, `byte / 255`, then **multiplied by `MaxScale`** — `scale = sample.xyz * MaxScale` | ~~**observed**: … the multiplication by `MaxScale` is unproven~~ **CONFIRMED 2026-11-13**: `functions_particle.fxh:638-651` (the same line that proves `MaxScale`'s meaning, above), so world size = `(byte/255) · MaxScale · emitterScale`; the ramp itself stays **observed** (smooth, `0` at birth, `255` at full size) |
| `T_Colors` | 4 bytes per sample: RGBA8 | **verified**: RGB is constant per particle and identical across its material's sprites, alpha ramps 0 → peak → 0 |
| `T_Occlusion` | 4 bytes per sample, only in `waterfall_stream_top.rdp` (9,820 B = 2,455 × 4) | **UNKNOWN** |
| `MaxSH` (`w,x,y,z`) | present in `waterfall_stream_top.rdp` only | **UNKNOWN** (kept in `UnreadFields`) |

`.cfg` side: `ConfigType`, `Center.x/y/z`, `Extent.x/y/z` and `Radius` are read; `RenderPropertyFlags`,
`Mass`, `Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius` and `Sequences` are **preserved** in
`WaterfallEffect.UnreadFields` with their offsets (11 fields), not interpreted. Each `PARTICLE` node
gives `FileName` (the `.rdp`), the `ORIENTATION_TRANSFORM` `Position`/`Rotation`/`Scale`, the
`DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice`, and `TimeScale`, `WindImpact`, `ReceiveShadows`,
`SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`, `UseDepthBias`, `AdaptTerrainHeight`,
`DelayFadeOut`, `AlwaysVisible`, `DarkenAtNight`, `Color`, `Alpha`, `TextureAtlas` — all shipped values,
`null` when the key is absent (`<Name></>` is empty in all six configs).

## 4. The stream layout: a baked animation, one track per particle

`TotalTickCount` is **not** "ticks per particle": it is the **sum of the particles' lifetimes**, and
that identity is the key to the whole format.

1. **Lifetime.** `lifetime(p) = ((P_Ends[p] − P_Starts[p]) mod FrameCount) + 1`. Both indices are frame
   numbers inside the loop, so a particle that spawns at frame 65 of a 66-frame loop and dies at 56
   lives 58 frames (`waterfall_falling_white_new.rdp`, particle 0).
   **Verified:** in 20/20 documents `max(P_Starts) < FrameCount`, `max(P_Ends) < FrameCount`, and
   `Σ lifetime(p) == TotalTickCount` exactly. The reader computes this sum and refuses a document where
   it disagrees.
2. **Per-particle blocks.** The four `T_` streams are the particles' tracks **concatenated in particle
   order**, each `lifetime(p)` samples long:
   `file length = Σ_p lifetime(p) × stride`.
   **Verified:** on `waterfall_bottom_flow.rdp` the mean step between consecutive samples inside a block
   is 1,367 int16 units, and the step across a block boundary is 80,001 — a 58× jump, i.e. the blocks
   are separate tracks, not one continuous curve. The same holds on the other four documents measured
   (within-block 565…1,434 vs boundary 47,142…80,001).
3. **Spawn staggering.** `P_Starts` is the spawn schedule: `waterfall_falling_white_new.rdp` spawns 4
   particles every 5 frames (65, 60, 55, … 0, four times over, 56 particles), which is how the fall
   gets a continuous sheet from 56 baked tracks.

So the `.rdp` is a **baked** particle animation: no spawn rate, no velocity, no gravity, no emitter
shape. Those are consequences of the stored track (§7), not fields.

## 5. Positions, and what "Centre ± Extents" is proven by

`T_Positions` stores three `int16` per sample; the reader decodes

```
position = Center + (raw / 32767) · Extents        (component-wise, object space)
```

**Verified** two ways:

* `/32767` (`int16.MaxValue`) is the only divisor that maps the stored range onto the box: in **all 20**
  documents the position stream reaches `int16.MaxValue` (32767) and never exceeds it, and the reader
  rejects any sample that would land outside the box.
* On `waterfall_bottom_flow.rdp` the decoded x range is exactly `−2.689 … 2.393` = `−0.147128 ± 2.541557`
  = `Center.x ± Extents.x` to 3 decimals, and y is exactly `0.0073 … 0.1140` = `Center.y ± Extents.y`.
  So `Extents` is a **half size** (the `.ifo` `BoundingBox/Extents`), not a full extent.
* `waterfall_falling_white_new.rdp` particle 0 frame 0 is raw `(-32766, 32496, 10975)` →
  `(-0.662737, 0.102880, 0.159384)`, the top-left corner of the declared box — where a waterfall's
  water leaves the lip.

The extents are **not** re-derived per frame: they are the shipped `Center`/`Extents`, which is why a
moved effect must move both together.

## 6. Colours, scales and the rotation stream (rotation was UNKNOWN until 2026-11-13)

* **`T_Colors`** — RGB is constant for the whole track and equals the material's tint
  (`waterfall_falling_white_new` 205,205,205; `waterfall_bottom_flow` 198,147,116; `stream_top`
  255,255,255; `bottom_fog` 255,202,184). The alpha channel is the fade: 0 at birth, a peak of 197/48/
  232/118 depending on the document, back to 0. **Verified** by reading the bytes at the block edges.
* **`T_Scales`** — three bytes per sample; the ramp is smooth (0 → 213 → 246 → 255 over one lifetime of
  `falling_white_new`), and `waterfall_bottom_flow` holds it constant per particle (248, 247, 255 while
  `MaxScale` is 0.869222). ~~Whether the renderer uses `byte/255` alone or `byte/255 × MaxScale` is
  **UNKNOWN**; the reader exposes the normalised value and the shipped `MaxScale` separately and never
  multiplies them.~~ **CONFIRMED 2026-11-13: `byte/255 × MaxScale`.** The shipped pixel/vertex path is
  `scale = scaleSample.xyz; scale *= cParticlePerConfigData[cParticleOffsets.x].ParticlePerInstanceScaleMax`
  (`reference/shaders/1800/data/shaders/include/functions_particle.fxh:638-651`), and
  `ParticlePerInstanceScaleMax` is filled from the document's `MaxScale` (`ENGINE-WATERFALLS.md` §3.5,
  `P+0x10`). So the 255 byte is the per-axis normaliser (1.0) and `MaxScale` is the per-config factor:
  `waterfall_bottom_flow`'s 255 axis is `0.869222` world units before the emitter scale. The reader still
  keeps the two separate (that is the reader's contract, unchanged); the *meaning* is no longer unknown.
* **`T_Rotations`** — three bytes per sample, and the mapping is **no longer UNKNOWN**
  (**CONFIRMED 2026-11-13**; the paragraph below is kept as the record of what was open). Each byte is a
  **half-angle** `h = byte · π / 255`, so one byte is one full turn about its axis in steps of
  `360/255 ≈ 1.41°`; byte 0 → X, byte 1 → Y, byte 2 → Z, **all three angles negated**, composed
  `q = qY(−2h1) · qZ(−2h2) · qX(−2h0)` (Hamilton product, X first, then Z, then Y). Evidence: the CPU decode
  `FUN_141edba50` at `0x141edbb06…0x141edbc3x` (`×2π`, `÷255`, `×0.5` → half-angle, then `cosf`/`sinf`;
  `ENGINE-WATERFALLS.md` §4.1), the composition as the **unique** solution of an exhaustive
  axis × sign × order search against the four component polynomials (§4.2), the storage
  `texel = q·0.5 + 0.5` in `R8G8B8A8_UNORM` with the hemisphere flip (§4.3,
  `CALL qword ptr [RAX+0xb0]` at `0x141edbd51`), and the consumer: `FetchRotationData` returns
  `sample*2 − 1` (`functions_particle.fxh:615-624`) and a **quaternion**, because
  `functions.fxh:298 RotateWithQuaternion(p,q) = p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)` reads `.w`.
  The viewer mirrors it in `Water/WaterfallTextures.cs:47-56` (`DecodeRotation`) and
  `Shaders/Waterfall.hlsl:53-57,74`.
  *Superseded (2026-11-12), kept because it records what the data alone did and did not show:* "three
  bytes per sample, and **the mapping is UNKNOWN**. What is proven: the stream exists in all 20
  documents, is 3 bytes per sample, is smooth from sample to sample in the documents where it varies
  (`waterfall_foam_wave`: 237,119,241 → 236,119,241 → …), and is constant per particle in others
  (`waterfall_bottom_flow` particle 0: 0,228,0 for all 51 samples). Candidates rejected: a normalised
  direction (`(0,228,0)` as int8/127 has length 0.22), and three Euler angles in `1/256` turns (nothing in
  the data distinguishes the axes)." Both rejections were correct and are consistent with the half-angle
  answer: `1/256`-turn Euler angles are not `π/255` half-angles, and the values are a quaternion's three
  imaginary components, not a direction.
* **`T_Occlusion`** — 4 bytes per sample, present in exactly one document
  (`waterfall_stream_top.rdp`, `SelfOcclusion` 1). Three other documents set `SelfOcclusion` 1 without
  shipping the stream, so the flag does not imply the data. Meaning **UNKNOWN**; the reader reports
  `OcclusionSamples` and keeps nothing else.

## 7. Velocity, gravity and the emitter shape are derived, not stored

There is no such field in any of the 20 documents (`Gravity`, `Velocity`, `Speed`, `Acceleration`,
`Wind`: zero occurrences). What a renderer needs is in the track:

* **velocity** = `(position[k+1] − position[k]) / (FrameTime/1000)` — `WaterfallParticle.Velocity`;
* **acceleration** = the second difference of the same track; its y component is the only "gravity"
  the data has.

Derived per document (the audit prints these; `u` = world units):

| document | frames | ms/frame | particles | ticks | materials | lifetime (frames) | mean accel y (u/s²) | max speed (u/s) | spawn cloud x/y/z |
|---|---|---|---|---|---|---|---|---|---|
| `waterfall_bottom_flow` | 55 | 33.333 | 4 | 204 | 1 | 51–51 | 0.000 | 4.827 | 0.16 / 0.11 / 6.21 |
| `waterfall_bottom_foam` | 102 | 16.667 | 283 | 27,735 | 1 | 98–99 | −0.884 | 0.725 | 2.61 / 0.01 / 2.87 |
| `waterfall_bottom_fog` | 95 | 17.917 | 37 | 3,374 | 1 | 91–92 | 1.037 | 2.030 | 2.38 / 0.00 / 2.46 |
| `waterfall_bottom_vapor` | 102 | 16.667 | 181 | 17,222 | 1 | 90–100 | −0.527 | 3.918 | 1.08 / 0.01 / 2.12 |
| `waterfall_falling_white` | 66 | 33.333 | 56 | 3,344 | 4 | 56–63 | −1.924 | 10.062 | 0.00 / 0.09 / 0.91 |
| `waterfall_falling_white_bottom` | 66 | 33.333 | 54 | 2,970 | 1 | 45–65 | −0.371 | 0.940 | 0.07 / 1.18 / 0.95 |
| `waterfall_falling_white_bottom_new` | 66 | 33.333 | 54 | 2,970 | 1 | 45–65 | −0.371 | 0.940 | 0.07 / 1.18 / 0.95 |
| `waterfall_falling_white_middle` | 98 | 22.500 | 146 | 12,440 | 1 | 74–96 | −0.035 | 2.195 | 0.08 / 4.26 / 1.28 |
| `waterfall_falling_white_new` | 66 | 33.333 | 56 | 3,344 | 4 | 56–63 | −1.906 | 10.082 | 0.00 / 0.09 / 1.00 |
| `waterfall_falling_white_top` | 98 | 22.500 | 156 | 13,270 | 1 | 75–96 | −0.516 | 1.595 | 0.30 / 0.08 / 0.86 |
| `waterfall_foam` | 114 | 17.917 | 93 | 7,361 | 1 | 74–84 | −6.176 | 11.138 | 0.06 / 0.10 / 1.78 |
| `waterfall_foam_02` | 114 | 17.917 | 76 | 6,007 | 1 | 74–84 | −4.965 | 9.203 | 0.05 / 0.10 / 1.78 |
| `waterfall_foam_wave` | 114 | 17.917 | 43 | 2,662 | 1 | 37–83 | −0.009 | 1.058 | 3.52 / 0.01 / 3.43 |
| `waterfall_hit_bottom` | 51 | 33.333 | 99 | 4,706 | 1 | 45–50 | 0.000 | 0.093 | 1.08 / 0.00 / 2.12 |
| `waterfall_hit_bottom_02` | 51 | 33.333 | 42 | 2,005 | 1 | 45–50 | 0.000 | 0.092 | 0.99 / 0.00 / 2.07 |
| `waterfall_hit_bottom_new` | 51 | 33.333 | 99 | 4,706 | 1 | 45–50 | 0.000 | 0.093 | 1.08 / 0.00 / 2.12 |
| `waterfall_hit_bottom_new_02` | 51 | 33.333 | 42 | 2,005 | 1 | 45–50 | 0.000 | 0.092 | 0.99 / 0.00 / 2.07 |
| `waterfall_middle_spray` | 95 | 17.917 | 177 | 16,464 | 1 | 93–94 | −3.609 | 6.224 | 0.30 / 0.11 / 1.21 |
| `waterfall_stream_top` | 49 | 33.333 | 58 | 2,455 | 1 | 36–48 | 0.071 | 1.322 | 0.00 / 0.08 / 0.72 |
| `waterfall_top_spray` | 114 | 17.917 | 593 | 44,104 | 1 | 65–84 | −0.417 | 1.265 | 0.06 / 0.10 / 1.29 |

How to read it:

* The **emitter shape** is the spawn cloud — the bounding box of `Positions[0]` over all particles. It is
  a **line**: x and y spans are ~0.0–0.3 for the falling streams while z spans 0.7–1.8, i.e. the water
  leaves a lip that runs along z. The wide ones are sheets (`bottom_flow` z 6.21, `foam_wave` z 3.43) and
  the flat ones are horizontal sprays (y span 0.01–0.03).
* **Lifetime** is per document 0.66 s … 2.17 s at the shipped `FrameTime`, and the loop is 1.7 s … 2.2 s:
  a particle lives most of one loop.
* The **mean y acceleration is not −9.81** and, in most documents, is not constant: the tracks swirl
  (`falling_white_new` particle 0 runs vy 0.04 → −4.5 → −1.3 u/s over its life) because the effect is a
  baked art asset, not a simulation. Do not treat the column as a physical constant; it is the average
  vertical curvature of the shipped art.

## 8. Reading it

```powershell
# every waterfall config + particle document, the population counts, and a CSV
$exe = "C:\Users\vadim\AppData\Local\Temp\opencode\fall-bin\x64\Debug\net10.0\SequenceCore.exe"
& $exe --waterfalls "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" "$env:TEMP\waterfalls.csv"
```

Code:

```csharp
using GameFileDatabase database = GameFileDatabase.Open(maindata);
RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
using RdaFileSystemReader reader = index.OpenReader();
ArchiveGameDataSource source = new(index, reader);

WaterfallEffect effect = WaterfallEffect.Read(source, "data/graphics/effects/water/waterfall_01.cfg");
foreach (WaterfallEmitter emitter in effect.Emitters)
{
    WaterfallParticleSystem system = emitter.Particle!;   // one .rdp
    foreach (WaterfallParticle particle in system.Particles)
    {
        // particle.Positions[k] is object space, particle.Scales[k] 0..1, particle.Colors[k] RGBA 0..1
    }
}
```

Contracts the reader enforces (a violation is a `WaterfallFormatException` naming file, element and
offset — never a silent default):

* `P_Starts`/`P_Ends` exist for every particle, `P_Materials` too, and every material index is in range;
* every stream's length is exactly `count × stride` for the measured strides (2/2/1, then 6/3/3/4/+4);
* `Σ lifetime(p) == TotalTickCount`, `P_Starts`/`P_Ends` < `FrameCount`;
* every decoded position is inside `Center ± Extents`.

`SequenceCore --waterfalls` currently reports **0 failure(s)** over 51 configs and 182 emitter rows, and
the test `EveryShippedWaterfallParticleDocumentDecodes` decodes all **20** shipped waterfall `.rdp`
documents and asserts the invariants above plus the totals (179,348 ticks, 2,349 particles, 1 document
with occlusion data).

## 9. UNKNOWN

**Items 1 and 4 were resolved on 2026-11-13** by the shipped shader, not by the data alone; they are kept
with their numbers so earlier references still resolve.

1. ~~**`T_Rotations` encoding** (§6). Three bytes per sample, smooth, meaning not established.~~
   **RESOLVED 2026-11-13 — CONFIRMED:** three half-angles `h = byte·π/255`, byte 0 → X / 1 → Y / 2 → Z, all
   negated, `q = qY(−2h1)·qZ(−2h2)·qX(−2h0)`, stored `q·0.5+0.5` and read back `sample*2 − 1` as a
   quaternion (`functions_particle.fxh:615-624` → `functions.fxh:298`; CPU decode
   `0x141edbb06…0x141edbc3x`, `ENGINE-WATERFALLS.md` §4). See §6.
2. **`T_Occlusion` content** — one document only; four bytes per sample, meaning not established. (The
   engine reads it in no shader either: `ENGINE-WATERFALLS.md` §5.1, "do not use".)
3. **`MaxSH`** (`w,x,y,z`, one document) — read and preserved, not interpreted.
4. ~~**`T_Scales` → world size relation**: `byte/255` against `byte/255 × MaxScale` is undecided.~~
   **RESOLVED 2026-11-13 — CONFIRMED:** `scale = sample.xyz * MaxScale`
   (`functions_particle.fxh:638-651`; `ParticlePerInstanceScaleMax` = the document's `MaxScale`,
   `ENGINE-WATERFALLS.md` §3.5-3.6). See §3 and §6.
5. **`FrameTime` unit** — milliseconds by inference (§3); a different unit would rescale every derived
   velocity and acceleration in §7 by the same factor.
6. **Whether the engine replays these curves as baked data.** ~~No engine function was traced for `.rdp`~~
   — **superseded 2026-11-13:** the reader is `FUN_141edac80` and the texture builder `FUN_141edb0f0`
   (`ENGINE-WATERFALLS.md` §2.2, §3), so the engine *does* replay the baked tracks; what remains open from
   this item is only whether any runtime re-simulation is layered on top (no evidence of one was found).
7. **Material keys** `LineType`, `LineLength`, `LineTiling`, `Additive`, `Refractive`, `WaveParticle`,
   `ColorBoost`, `ViewAligned`, `MovieFPS`, `MovieTexPath` — read as shipped values; their rendering
   meaning is by name only. `cropUVWH` is kept in the document's own order (`w,x,y,z`) because which
   member is the atlas cell's origin is not established.
8. **The six `.rdp` files no `.cfg` names** (§1). They are shipped and decodable, but this install's
   configs never name them. Not scanned for references: `.prp` (3,405 files), `.ifo` (10,206),
   `assets.xml`/`templates.xml`, and code-side literal paths — so "unused" is not claimed, only
   "named by no `.cfg`".
9. **`Sequences` in the `.cfg`** (`SequenceID`, `Looped`, `Speed`) — preserved, not interpreted.
10. **Which `TexturePath`/`MovieTexPath` reaches which sub-sprite** — the material list is read, the
    atlas-cell rule is not.
