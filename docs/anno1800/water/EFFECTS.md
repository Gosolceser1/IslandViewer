# Effects — waterfalls and particles: `.cfg`/`.rdp`, emitters, the five channel textures, the viewer pass

Game: 1800        Topic: water/effects
Status: current
Sources: exe, captures, shipped files
Last verified: 2026-11-14
Supersedes: `anno1800/water/ENGINE-WATERFALLS.md`, `anno1800/water/WATERFALL-EFFECT-DATA.md`,
`anno1800/water/CAUSTICS-PORT.md`, `anno1800/water/WATER-ANIMATION-SPEC-2026-11-12.md`, and
`audit/DELIVERY-WATER-2026-11-10.md` §11

Scope: what an island's waterfalls and water particles are made of, how the engine replays them, what
the viewer draws today, and the one analytic water effect (caustics) that belongs with them. The ocean
surface is `OCEAN.md`; the river ribbons that end in a fall are `INLAND.md`; the file inventory and the
placement counts are `DATA.md` §4.

**There is no simulation.** A waterfall `.rdp` *is* the animation: four baked tracks, uploaded once as
five textures, indexed by the loop phase in the vertex shader. Nothing in the format stores velocity,
gravity or an emitter shape — those are consequences of the stored tracks.

---

## 0. Corrections this document carries

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| E1 | "no waterfall renderer exists / the `.rdp` semantics are not recovered" (`WATERFALL-EFFECT-DATA` header, `WATER-ANIMATION-SPEC` §1.7, 2026-11-12) | recovered 2026-11-13 from the exe reader + shipped `particle.fx`; the viewer draws them (one A/B: 3,919 px on `colony01_c_01`) | CONFIRMED |
| E2 | "`T_Rotations` encoding UNKNOWN" | three half-angles `h = byte·π/255`, byte0→X, byte1→Y, byte2→Z, all negated, `q = qY(−2h1)·qZ(−2h2)·qX(−2h0)`; stored `q·0.5+0.5` | CONFIRMED (2026-11-13) |
| E3 | "`T_Scales` → world size undecided (`byte/255` vs `byte/255 × MaxScale`)" | **`scale = sample.xyz * MaxScale`** | CONFIRMED (2026-11-13) |
| E4 | "`cropUVWH` order not established; keep the document's `w,x,y,z`" (`WATERFALL-EFFECT-DATA` §9 item 7) | `(u0, v0, du, dv) = (x, y, z, w)`, with a one-texel inset — proven by the load-time adjustment that divides the **even** slots by the atlas *width* and the **odd** slots by its *height* | CONFIRMED (instruction + shader) |
| E5 | "`T_Occlusion` is read by the engine" (implied by the field existing) | the string does **not exist** in `Anno1800.exe`; self-occlusion is computed analytically in the vertex shader. Class 1: exporter output with no consumer. **Do not use it.** | CONFIRMED (absence scan) |
| E6 | "the caustics come from `caustics.dds`" | the live term is analytic (`functions_water.fxh:104-167`); the map path is commented out. The DDS is loaded and never sampled. | CONFIRMED (shipped shader) |
| E7 | "`FrameTime` is seconds / unit unknown" | **milliseconds**; it is the only clock scale, and one loop is `FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000` | CONFIRMED (division sites) + INFERRED (the "ms" step) |
| E8 | "the water does not animate" (`WATER-ANIMATION-SPEC` §0, 2026-11-12 start state) | the sea pass exists and consumes the clock since 2026-11-12: `--scene-time 0/1/2` produce three different frames, two runs at the same scene time are byte-identical | CONFIRMED (frames) |
| E9 | "the per-frame sea strobe is a blend/colour problem" | the constant-buffer **slot was written at one stride and bound at another** (120 floats vs 512 bytes); frames 1 and 2 of a 3-frame ring read a 32-byte-shifted block | CONFIRMED (measured, fixed) |
| E10 | "the 21,370 `d3d12:710` messages are noise" | they were real errors: a root CBV at `instances*64 + instances*256 + 32784` is misaligned by 80 mod 256 for every frame > 0; the stride is now a multiple of 256 | CONFIRMED (fixed) |

---

## 1. The chain, at a glance

```
 .rdp (text, CDATA)  ─┐
 .rdm (binary, "RDM")─┴→ FUN_141edac80  header + dispatch
                          ├→ FUN_141edc370  atlas texture + materials (crop, Additive, LineType…)
                          ├→ FUN_141ede250  P_Starts/P_Ends/P_Materials → per-particle record (0x40 B)
                          └→ FUN_141edb0f0  the four T_ streams → 5 GPU textures
                                               (pos, rot, scale, colour, born)
per emitter instance ─→ FUN_141cb49d0  age = FUN_141cb48f0(now_ms − startTick)
                          → FUN_141cb52f0  age → emitter-matrix index (age×FrameCount)
                          → FUN_141d985a0  FillParticleStructuredBuffers → cbParticle{PerConfig,PerConfigData,PerDrawCall}
                          → FUN_141d96c80  per-pass instance lists → the 5 textures + 3 buffers bound
 data/shaders/fx/particle.fx  (technique ParticleDefault, pass p0)
   pass "Particles After Transparent"   (FUN_141c389b0 registration, list 6)
```

---

## 2. Who reads a `.rdp` — and why that took a proof

### 2.1 The field-name table is in the exe

`0x14520e008 … 0x14520e578` (`.xtext`) is the reader's own attribute dictionary, 30 ASCII names,
8/16-byte aligned, containing **exactly** the `.rdp` element names plus the material keys:
`FrameCount`, `FrameTime`, `MaxScale`, `Looped`, `SelfOcclusion`, `Lighting`, `DoSort`, `Invincible`,
`MaxSH`, `Center`, `Extents`, `TexturePath`, `Order`, `P_Starts`, `P_Ends`, `P_Materials`,
`ParticleCount`, `TotalTickCount`, `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors`, `cropUVWH`,
`ColorBoost`, `ViewAligned`, `Refractive`, `WaveParticle`, `LineType`, `LineTiling`, `LineLength`,
`Additive`.

Every one of them is referenced exactly once, by `LEA` (`rip-rel op8d`), from **one function body**
plus its three callees: `refs 14520e578 -> 0x141edaef7` (`FrameCount`),
`refs 14520e470 -> 0x141edb194` (`T_Positions`), `refs 14520e140 -> 0x141ede3d4` (`P_Starts`),
`refs 14520e168 -> 0x141edd3ae` (`cropUVWH`) — all inside `FUN_141edac80` / `FUN_141edb0f0` /
`FUN_141ede250` / `FUN_141edc370`. No other reference exists outside `.pdata`. **VERIFIED** (byte scan,
one site per name).

### 2.2 `FUN_141edac80` is the reader, not a writer

`FUN_141edac80(out, bytes, length)` — 264 instructions, body `0x141edac80..0x141edb0ec`.

* `0x141edacf0`-region: `if (length < 3 || bytes[0] != 'R' || bytes[1] != 'D' || bytes[2] != 'M')`
  → **text** arm; else → **binary** arm. The magic is the file's own first three bytes
  (`waterfall_01.rdm` starts `52 44 4D 01` = `RDM\x01`). **VERIFIED**.
* Text arm: builds the pseudo-XML parser (`FUN_140074790`, `FUN_14008a4e0`, `FUN_14008c860`) and reads
  fields straight into the particle object:

```
FUN_1400903e0 (parser, "FrameCount", out+0x04, 0)
ReadFloatProperty (parser, "FrameTime", out+0x08)
ReadFloatProperty (parser, "MaxScale",  out+0x10)
ReadBoolProperty  (parser, "Looped",       out+0x0c)
ReadBoolProperty  (parser, "SelfOcclusion",out+0x41)
ReadBoolProperty  (parser, "Lighting",     out+0x40)
ReadBoolProperty  (parser, "DoSort",       out+0x0d)
ReadBoolProperty  (parser, "Invincible",   out+0x0e)
ReadVectorProperty(parser, "MaxSH",        out+0x44)
FUN_141c240f0     (parser, "Center",       out+0x14)
FUN_141c240f0     (parser, "Extents",      out+0x20)
```

**VERIFIED** (decompiled statements; every string operand is one of the §2.1 addresses). Then, if
`FrameCount < 0x101` (≤ 256 — the limit comes from `PARTICLE_MAX_FRAME_COUNT_BY_128 × 128` in
`constants_particle.fxh:84`, and it is *enforced* here), it calls the three stage readers in order:
`FUN_141edc370` → `FUN_141ede250` → `FUN_141edb0f0`, short-circuiting on any failure.

`role 141edac80` → **READER** (`ReadVectorProperty`/`ReadBoolProperty`/`ReadFloatProperty`/
`ReadStringProperty`, no write API in the tree). `role 141edc370` → **READER**. The three texture
builders return `UNKNOWN` from `role` because their only "API" is `CreateTextureFromResourceDesc`;
their direction is settled by the call tree: **none** of `FUN_141edb0f0`, `FUN_141ede250`,
`FUN_141edb4b0`, `FUN_141edba50`, `FUN_141edbe70`, `FUN_141edc110`, `FUN_141ede840` reaches
`WriteToFile`/`Serialize`/`Encode` (the leaves are `CreateTextureFromResourceDesc`, `HeapAllocate`/
`HeapFree`, `StringInitFromLiteral`, `memcpy`). **VERIFIED** as "not a writer"; the reader/packer
distinction is proven by the direction of data flow (bytes in → texture out). This is the discipline
`AGENTS.md` demands: a format string xref does not make a function a reader.

### 2.3 Where the bytes come from

`FUN_141e80df0` (72 instr, vtable slot `0x145207650`) → `FUN_141e80f90` →
`FUN_141edac80(particleObject, blob + header, blobLength)`:

```
141e81034:  MemcpyBytes(stack, blob+8+offset, length)
141e81046:  puVar6 = FUN_141e7fa10(manager, name, 0, 0)   // resource cache lookup / create
141e81048:  func_0x000141eda9d0(puVar6)                    // reset
141e8104c:  bVar9 = FUN_141edac80(puVar6, lVar8, iVar2)    // <-- the reader
141e81055:  *puVar6 = 0x101;  *(byte*)(puVar6+1) = bVar9 ^ 1;   // loaded / failed flag
```

The engine feeds the **archive blob** straight into the reader; the `FileName` a `.cfg` names is
resolved elsewhere and arrives already read. **VERIFIED** (call site + the two flag stores).

### 2.4 Reader vs writer, summary

| function | body | role | direction evidence |
|---|---|---|---|
| `FUN_141edac80` | `0x141edac80..141edb0ec` | **READER** | `role`=READER; `RDM` magic test; every field name in §2.1 |
| `FUN_141edc370` | `0x141edc370..141ede087` | **READER** | `role`=READER; reads `TexturePath`, `cropUVWH`, the material keys; produces a texture handle + a material array |
| `FUN_141ede250` | `0x141ede250..141ede830` | **READER** (packer) | reads `ParticleCount`/`P_Starts`/`P_Ends`/`P_Materials`, writes the in-memory per-particle array |
| `FUN_141edb0f0` | `0x141edb0f0..141edb4xx` | **READER** (packer) | finds `T_Positions` (len = n×6), `T_Rotations`/`T_Scales` (n×3), `T_Colors` (n×4) by name and length, then 5× `CreateTextureFromResourceDesc` |

The length checks are in the exe, not only in our reader: `*(int*)(lVar13+0x18) != uStackX_18` with
`uStackX_18 = TotalTickCount*6` (positions), then `uVar1*3`, `uVar1*3`, `uVar1*4`
(`uVar1 = TotalTickCount`). **VERIFIED** — the stride table in §5 is the engine's own.

---

## 3. The document format

Both `.cfg` and `.rdp` are the engine's **pseudo-XML**, shipped as text:

* an element opens with `<Name>` and closes with `</>` (the innermost open element) or `</Name>`;
  both spellings occur — `.rdp` uses `</>` everywhere, `.cfg` closes its `Config` nodes by name;
* a leaf's value is the text up to the next `<` (whitespace trimmed);
* in a `.rdp` a leaf may instead carry **binary**: the text `CDATA[`, then a little-endian `uint32`
  **byte count**, then that many raw bytes, then `]`.

That count is not optional: the payloads contain `0x00`, `0x0A`, `0x0D` and `0x3C` (`<`), so scanning
for the `]` terminator is ambiguous. It is checked on every read — the byte after the declared length
must be `]`, otherwise the reader refuses the file and names the offset (`WaterfallDocument.Parse`,
`WaterfallFormatException`).

`.rdp` is a **flat** list of top-level elements (no single wrapper); `.cfg` wraps everything in one
`<Config>` whose `<ConfigType>` is `MAIN`.

**Element offsets, `waterfall_falling_white_new.rdp` (55,436 B, the stream `waterfall_01.cfg` plays):**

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

### 3.1 The `.rdm` binary arm

`FUN_141edac80`'s binary arm reads `puVar3[1..3]` as `FrameCount`/`FrameTime`/`MaxScale` and
`puVar3[4..7]`/`[8..10]`/`[0xb..0xd]` as `MaxSH`/`Center`/`Extents`. The 1,748-byte `waterfall_01.rdm`
starts with a document directory (`52 44 4D 01 | 14 00 00 00 | 00 … 04 00 00 00 | 1C …`), so the header
is *somewhere* in the parsed document and was not located in the bytes. **UNKNOWN**, and **not needed
for `.rdp`**.

---

## 4. What each field is

"20/20" means every shipped waterfall `.rdp` was checked.

| field | meaning | status |
|---|---|---|
| `FrameCount` | frames in one loop of the baked animation (49…114 shipped) | **VERIFIED**: it is the modulus of the `P_Starts`/`P_Ends` frame indices |
| `FrameTime` | one frame's duration; shipped values 16.6667, 17.9167, 22.5, 33.3333 ms | **OBSERVED** as read; the **millisecond** unit is **INFERRED** (33.333336 ≈ 1000/30, 17.916666 ≈ 1000/55.8, and nothing else makes a 49–114 frame loop a plausible effect length) — plus the two `/1000` divisions in §8 |
| `Looped` | the effect repeats (`1` in 20/20) | **VERIFIED** value, meaning by name |
| `ParticleCount` | particles alive over one loop | **VERIFIED**: `P_Starts`/`P_Ends`/`P_Materials` are exactly that many entries |
| `SelfOcclusion` | a soft-particle self-occlusion flag (`1` in 4 of 20) | **OBSERVED**; one of those four ships the matching stream |
| `Lighting`, `DoSort`, `Invincible` | draw-state flags | **OBSERVED** (`Lighting` 1 in 6 of 10, `DoSort` 0 in 10/10). `Invincible` → `P+0xe`, **no consumer found** |
| `MaxScale` | **the per-config maximum particle size** (`ParticlePerInstanceScaleMax`), the factor the normalised scale texel is multiplied by | **CONFIRMED 2026-11-13** (`functions_particle.fxh:638-651`; `P+0x10` → `+0x120`). This also explains the observation: the **255 byte** is the normaliser (`byte/255` = 1.0 on the largest axis of some particle), not `MaxScale`, so the two numbers differ in every file |
| `Center`, `Extents` | the box the stored positions are normalised to; `Extents` is a **half** size | **VERIFIED** (§6) |
| `TexturePath` | the authored atlas (`*.psd`, not a shipped `.dds`): 8 of 20 carry it, the others inherit the material's `MovieTexPath` or name no texture | **VERIFIED** value; the `*.psd` → `_0.dds` page resolution is the existing texture path's business |
| `Materials/Material` | the sprite/sub-sprite list: `ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH`, `Additive`, `MovieFPS`, `MovieTexPath` | **VERIFIED** values (1–4 per file, 26 in total); rendering meaning by name only except where §10 settles it |
| `P_Starts`, `P_Ends` | the frame each particle appears on and the last frame it is alive on, **wrapping** the loop | **VERIFIED** (§5) |
| `P_Materials` | one `uint8` per particle: index into `Materials` | **VERIFIED**: every value is below the declared material count (the reader refuses otherwise) |
| `TotalTickCount` | total per-frame samples across all particles | **VERIFIED** (§5) |
| `T_Positions` | 3 × `int16` per sample: the particle's position, normalised to `Center ± Extents` | **VERIFIED** (§6) |
| `T_Rotations` | three half-angles (§9) | **CONFIRMED 2026-11-13** |
| `T_Scales` | 3 bytes per sample, `byte/255`, then **× `MaxScale`**; world size = `(byte/255)·MaxScale·emitterScale` (the ramp stays **OBSERVED**: smooth, 0 at birth, 255 at full) | **CONFIRMED 2026-11-13** |
| `T_Colors` | 4 bytes per sample: RGBA8. RGB constant per particle and equal to the material's tint; alpha ramps 0 → peak → 0 | **VERIFIED** (bytes at the block edges) |
| `T_Occlusion` | 4 bytes per sample, only in `waterfall_stream_top.rdp` (9,820 B = 2,455 × 4) | **no consumer in the engine** (§10) |
| `MaxSH` (`w,x,y,z`) | present in `waterfall_stream_top.rdp` only | **UNKNOWN** (read and preserved, not interpreted) |
| `ColorBoost` | `record+0x54 = pow(byte·0.07, 2.1) + 1` | **VERIFIED** (`FUN_141ede090`, `PowFloat32`, constant `0x400ccccd` = 2.1); the shipped value 0 → factor 1.0 |

`.cfg` side: `ConfigType`, `Center.x/y/z`, `Extent.x/y/z` and `Radius` are read;
`RenderPropertyFlags`, `Mass`, `Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius` and `Sequences` are
**preserved** in `WaterfallEffect.UnreadFields` with their offsets (11 fields), not interpreted. Each
`PARTICLE` node gives `FileName` (the `.rdp`), the `ORIENTATION_TRANSFORM`
`Position`/`Rotation`/`Scale`, the `DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice`, and `TimeScale`,
`WindImpact`, `ReceiveShadows`, `SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`, `UseDepthBias`,
**`UseVeryHighDepthBias`**, `AdaptTerrainHeight`, `DelayFadeOut`, `AlwaysVisible`, `DarkenAtNight`,
`Color`, `Alpha`, `TextureAtlas` — all shipped values, `null` when the key is absent (`<Name></>` is
empty in all six configs). The one key the viewer's reader used to miss is **`UseVeryHighDepthBias`**
(→ `ParticleFlags` bit 6 → the 18-unit depth bias in `particle.fx:218`).

The `.cfg` reader is `FUN_141cb6070`: `Name`(+0x48), `FileName`(+0x68), `TimeScale`(+0xcc),
`WindImpact`(+0xdc), `ReceiveShadows`(+0xd0), `SoftParticlesEnabled`(+0xd1), `EarlyPass`(+0xd2),
`IsEmitterBound`(+0xd3), `UseDepthBias`(+0xd4), `UseVeryHighDepthBias`(+0xd5),
`AdaptTerrainHeight`(+0xd6), `DelayFadeOut`(+0xd7), `AlwaysVisible`(+0xd8), `DarkenAtNight`(+0xd9),
`Color`(+0xe0), `Alpha`(+0xec), `TextureAtlas`(+0xf0), plus the two transformers
(`ORIENTATION_TRANSFORM` +0x18, `DAYNIGHT_TRANSFORM` +0x30). One `Read*Property` per key, addresses as
listed. **VERIFIED**.

---

## 5. The stream layout: a baked animation, one track per particle

`TotalTickCount` is **not** "ticks per particle": it is the **sum of the particles' lifetimes**, and
that identity is the key to the whole format.

1. **Lifetime.** `lifetime(p) = ((P_Ends[p] − P_Starts[p]) mod FrameCount) + 1`. Both indices are
   frame numbers inside the loop, so a particle that spawns at frame 65 of a 66-frame loop and dies at
   56 lives 58 frames (`waterfall_falling_white_new.rdp`, particle 0). **VERIFIED:** in 20/20
   documents `max(P_Starts) < FrameCount`, `max(P_Ends) < FrameCount`, and `Σ lifetime(p) ==
   TotalTickCount` exactly. The reader computes the sum and refuses a document where it disagrees.
2. **Per-particle blocks.** The four `T_` streams are the particles' tracks **concatenated in particle
   order**, each `lifetime(p)` samples long: `file length = Σ_p lifetime(p) × stride`. **VERIFIED:** on
   `waterfall_bottom_flow.rdp` the mean step between consecutive samples inside a block is 1,367 int16
   units and the step across a block boundary is 80,001 — a 58× jump. The same holds on the other four
   documents measured (within-block 565…1,434 vs boundary 47,142…80,001).
3. **Spawn staggering.** `P_Starts` is the spawn schedule: `waterfall_falling_white_new.rdp` spawns 4
   particles every 5 frames (65, 60, 55, … 0, four times over, 56 particles) — how a continuous sheet
   is made from 56 baked tracks.

So the `.rdp` stores **no** spawn rate, velocity, gravity or emitter shape (`Gravity`, `Velocity`,
`Speed`, `Acceleration`, `Wind`: zero occurrences in all 20 documents). What a renderer needs is in the
track: `velocity = (position[k+1] − position[k]) / (FrameTime/1000)`, `acceleration` = the second
difference, and the **emitter shape is the spawn cloud** — the bounding box of `Positions[0]` over all
particles. That cloud is a **line**: x and y spans ~0.0–0.3 for the falling streams while z spans
0.7–1.8, i.e. the water leaves a lip that runs along z. The wide ones are sheets (`bottom_flow` z 6.21,
`foam_wave` z 3.43) and the flat ones are horizontal sprays (y span 0.01–0.03). The mean y acceleration
is **not −9.81** and in most documents is not constant — the tracks swirl (`falling_white_new` particle
0 runs `vy` 0.04 → −4.5 → −1.3 u/s). Do not treat that column as a physical constant; it is the average
vertical curvature of the shipped art.

---

## 6. Positions, and what "Centre ± Extents" is proven by

The reader decodes `position = Center + (raw / 32767) · Extents` (component-wise, object space).
**VERIFIED** two ways:

* `/32767` (`int16.MaxValue`) is the only divisor that maps the stored range onto the box: in **all
  20** documents the position stream reaches `int16.MaxValue` (32767) and never exceeds it, and the
  reader rejects any sample that would land outside the box.
* On `waterfall_bottom_flow.rdp` the decoded x range is exactly `−2.689 … 2.393` =
  `−0.147128 ± 2.541557` = `Center.x ± Extents.x` to 3 decimals, and y is exactly `0.0073 … 0.1140`.
  So `Extents` is a **half** size (the `.ifo` `BoundingBox/Extents`), not a full extent.
* `waterfall_falling_white_new.rdp` particle 0 frame 0 is raw `(-32766, 32496, 10975)` →
  `(-0.662737, 0.102880, 0.159384)`, the top-left corner of the declared box — where a waterfall's
  water leaves the lip.

The extents are **not** re-derived per frame: they are the shipped `Center`/`Extents`, which is why a
moved effect must move both together.

`T_Colors`: RGB is constant for the whole track and equals the material's tint
(`waterfall_falling_white_new` 205,205,205; `waterfall_bottom_flow` 198,147,116; `stream_top`
255,255,255; `bottom_fog` 255,202,184). The alpha channel is the fade: 0 at birth, a peak of
197/48/232/118 depending on the document, back to 0.

`T_Scales`: the ramp is smooth (0 → 213 → 246 → 255 over one lifetime of `falling_white_new`), and
`waterfall_bottom_flow` holds it constant per particle (248, 247, 255 while `MaxScale` is 0.869222).
With `scale = sample.xyz * MaxScale` (§4), that 255 axis is 0.869222 world units **before** the emitter
scale.

---

## 7. The five channel textures

`FUN_141edb0f0` allocates the texel staging buffer and calls five builders; each names the texture it
creates (`FUN_140051850(&desc, "ParticleObject m_p…")` — UTF-16 names at
`0x14520e208/3c0/410/4e0/530`):

| builder | texture field | debug name | content |
|---|---|---|---|
| `FUN_141edb4b0` | `P+0xa8` | `m_pParticlePositionTex` | 3 × 10-bit position |
| `FUN_141edba50` | `P+0xb0` | `m_pParticleRotationTex` | quaternion, 4 × 8-bit |
| `FUN_141edbe70` | `P+0xb8` | `m_pParticleScaleTex` | scale xyz + material, 4 × 8-bit |
| `FUN_141edc110` | `P+0xc0` | `m_pParticleColorTex` | RGBA8 |
| `FUN_141ede840` | `P+0xc8` | `m_pBornTex` | `(material, stagger, lifetime, 1)` |

**VERIFIED** (the five names are the shader's `cParticle*Tex`; `constants_particle.fxh:112-116`
declares `cParticleBornTex` as `Texture1D` and the other four as `Texture2D`).

### 7.1 The layout — column = frame, row = particle

The size is packed as `width = FrameCount`, `height = ParticleCount`:

```
141edb35e:  uVar1 = (P+0x78 − P+0x70) / 6            // = ParticleCount
141edb37x:  uVar12 = uVar1 * 0x10000 | *(ushort*)(P+4)   // height<<16 | FrameCount
141edb39x:  buffer = alloc((count & 0xffff) * *(ushort*)(P+4) * 4)
```

`*(ushort*)(P+4)` = `FrameCount`; `ParticleCount = (P+0x78−P+0x70)/6` because `P+0x70` holds one
**6-byte record per particle**: `u16 P_Starts, u16 P_Ends, u8 P_Materials, u8 pad` (`FUN_141ede250`:
`*(u16*)(rec+0)=start; *(u16*)(rec+2)=end; *(u8*)(rec+4)=material`). `width = low16 = FrameCount`,
`height = high16 = ParticleCount`. **VERIFIED**. The staging buffer is `ParticleCount × FrameCount × 4`
bytes and is handed to the born builder (`FUN_141ede840`), whose 1-D texture uses only its first
`ParticleCount` dwords; the other four builders receive their source stream pointer as the 3rd argument
(`uStack_98`, `lVar17`, `lVar16`, `lVar13` = `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors`).
The 4th/5th parameters (the texel staging pointer) are **INFERRED** — the callees have no prototypes —
while every write index inside the builders is VERIFIED.

Then in each builder, for particle `i` and **every column `c` in `0 … FrameCount-1`** (not only the
particle's own lifetime):

```
141edb5xx (positions):
   start = rec[i].start ; end = rec[i].end
   alive(c) = (start <= end) ? (start <= c <= end) : (c >= start || c <= end)
   sample   = (c - start) mod FrameCount          // index inside this particle's track
   texel    = track[sample] * (1/32767) * 0.5 + 0.5
   write    at (i * FrameCount + c)               // row-major, row = particle
```

* `1/32767` is `0x14550d434` = `3.0518509447574615e-05` (`const`), multiplied at the `141edb597`
  region; `0.5` is `0x14550d700`, the `+0.5` is in `fStack_b8 = fVar20*0.5 + 0.5`. **VERIFIED** — the
  engine's divisor is exactly the `PositionDivisor` of `src/IslandEditor.Sequence/WaterfallEffect.cs:310`.
* the row stride is `FrameCount`: `iStack_104 += uStack_fc` where `uStack_fc = *(ushort*)(desc+0xc)`,
  and the write index is `(iStack_104 + column) * 4`. **VERIFIED**.
* the scale stream writes `mat/255` into the 4th channel (`fStack_8c = *(byte*)(rec+4) * 0.00390625`),
  the colour stream writes `0` for columns outside the life (`code_r0x000141edc1d2: uVar8 = 0`), the
  scale stream the zero vector. **VERIFIED** for colour/scale; the position stream's out-of-life
  branch is **UNKNOWN** (see §15) and invisible either way, because the colour texel is 0 and the
  pixel shader clips on alpha.

### 7.2 Frame evidence: the sizes are the `.rdp` numbers

From `anno1800_frame100367.rdc.draws.jsonl` + `.resources.json`, the particle draws of the frame:

| # | event | instances | position tex | rotation tex | born tex | `.rdp` that matches |
|---|---|---|---|---|---|---|
| 1 | 19400 | 99 | 51×99 `R10G10B10A2_UNORM` | 51×99 `R8G8B8A8_UNORM` | 1D × 99 | `waterfall_hit_bottom(.rdp/_new)` — `FrameCount 51`, `ParticleCount 99` |
| 2 | 19404 | 42 | — | — | — | `waterfall_hit_bottom_02` — 51 / **42** |
| 3 | 19409 | 181 | — | — | — | `waterfall_bottom_vapor` — 102 / **181** |
| 4 | 19422 | 56 | — | — | — | `waterfall_falling_white` — 66 / **56** |
| 5 | 19436 | 54 | — | — | — | `waterfall_falling_white_bottom` — 66 / **54** |

**VERIFIED / OBSERVED**: 487 particle draws in the frame, every one
`DrawIndexedInstanced(indices = 6, instances = <ParticleCount>)`; the width is `FrameCount`, the height
is `ParticleCount`, the born texture is 1-D of `ParticleCount`. The three formats (`R10G10B10A2` for
positions, `R8G8B8A8` for the other four) also confirm the five built textures are exactly these five
bindings.

---

## 8. The clock, and the constant block the renderer fills

`FUN_141cb48f0(startTick, wrap, instance)` — the age formula, 29 instructions:

```c
P = *(ParticleSystem**)(instance->config + 0x88);
if (!P || !P->loadedOk /*+1*/ || P->failed /*+2*/) return 0.0f;
age = (float)ticks /
      ( (float)P->FrameCount * P->FrameTime * instance->config->TimeScale /*+0xcc*/
                             * instance->timeScaleMul /*+0x4c*/ );
if (P->Looped) age += (float)(((uint)instance & 0xfff) % 0x25) * 0.027027028f;  // 1/37
if (wrap && age > 1.0f && P->Looped) age -= floorf(age);
```

**VERIFIED** (decompiled operands `[lVar1+4]`, `[lVar1+8]`, `[config+0xcc]`, `[instance+0x4c]`;
constants `0x25` = 37 and `0.027027028` = 1/37). `P->FrameCount = P+4`, `P->FrameTime = P+8`,
`P->Looped = P+0xc` — the slots `FUN_141edac80` wrote.

**The unit.** `ticks` is `*(int*)(*(DAT_1462bc7d0+0x4d60)+0x34)` (the session clock). The sibling field
`+0x3c` of the *same object* is converted to seconds by `(float)x / 1000.0f`, clamped to 0.1 s, in
`FUN_141e82870`; the day/night fade in `FUN_141cb49d0` divides the same clock's delta by `1200.0` /
`1500.0` (ms fade lengths from `DAYNIGHT_TRANSFORM/FadeTime`). So `+0x34` is a **millisecond** counter
and `FrameTime` is **milliseconds**: **VERIFIED** for the /1000 and /1200 divisions and the shared
object; the step "therefore +0x34 is ms" is **INFERRED** (two independent divisions by 1000 on the same
struct).

Consequence: `loopSeconds = FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000`. For
`waterfall_falling_white_new` (`FrameCount 66`, `FrameTime 33.333`, `TimeScale 3.4` from
`waterfall_01.cfg`) one loop is **7.48 s**; for `waterfall_03_bttm` (`TimeScale 1`) it is 2.2 s.

The clock consumer, in `FUN_141cb49d0`:

```
if (instance->visible /*+0x27*/) {
    instance->age /*+0x58*/ = FUN_141cb48f0(now_ms /*+0x34*/ - instance->startTick /*+0x48*/, 1, instance);
    FUN_141cb52f0(instance, drawCall);          // age → emitter-matrix index
}
```

**VERIFIED** (the store `*(undefined4*)(param_1+0x58) = uVar14` right after the call).
`FUN_141cb52f0` then quantises: `index = clamp((age − floorf(age)) * FrameCount, 0, FrameCount−1)` —
**VERIFIED**, the same `ParticleAge × FrameCount` relation as the shader.

`FUN_141d985a0` (`FillParticleStructuredBuffers`, 954 instructions) writes the per-config cbuffer
(stride **0x130**, from `*param_3 * 0x130 + *(param_1+0x170)` and the field offsets below):

```
entry->ParticleCount          (+0x10c) = (P+0x78 − P+0x70)/6      // ParticleCount
entry->ParticleFrameCount     (+0x11c) = *(uint*)(P+4)             // FrameCount
entry->ParticlePerInstanceScaleMax (+0x120) = *(float*)(P+0x10)    // MaxScale
entry->ParticleCenter         (+0x100) = *(vec3*)(P+0x14)
entry->ParticleExtents        (+0x110) = *(vec3*)(P+0x20)
entry->ParticleAge            (+0x74)  = *(float*)(instance+0x58)
entry->ParticleColor          (+0x60)  = instanceRGBA8/255 ⊗ cfg(Color.xyz, Alpha)
entry->ParticleScale          (+0x70)  = instance scale (cfg ORIENTATION_TRANSFORM Scale)
entry->ParticleWindImpactPerFrame (+0x78) = FrameCount·FrameTime·TimeScale·timeScaleMul / FrameCount · WindImpact · min(2, x)
```

**VERIFIED** (the store at `+0x120` reads `uVar5+0x10`; `+0x11c` reads `uVar5+4`; `+0x74` reads
`alStackX_10[0]+0x58`). The 0x130 stride and the offsets match `ParticlePerConfigDataCB` in
`constants_particle.fxh:23-35` if `PARTICLE_MAX_MATERIAL_COUNT = 8` (crops 0x00..0x80, params
0x80..0x100, Center 0x100, … MaxScale 0x120, pad 0x124) — **VERIFIED** by the params base
`pfVar22[0x1e] = lVar21 + 8 + 0x78 = +0x80`.

### 8.1 `T_Scales` is multiplied by `MaxScale` — settled

`functions_particle.fxh:638-651`:

```hlsl
float4 scaleSample = SAMPLETEXTURE2D_LOD(cParticleScaleTex, cLinearWrapSampler, tickCoords, 0);
scale = scaleSample.xyz;
scale *= cParticlePerConfigData[...].ParticlePerInstanceScaleMax;   // <-- MaxScale
materialID = scaleSample.w * 256.0;
```

with `ParticlePerInstanceScaleMax` filled from `P+0x10` = `MaxScale`. **VERIFIED twice**, from opposite
ends (CPU fill + shipped shader).

### 8.2 The replay rule (engine order)

```
# --- once per .rdp (FUN_141edac80 + stage readers) -------------------------------
P.FrameCount, P.FrameTime(ms), P.MaxScale, P.Center, P.Extents, P.Looped
P.Materials[i] = { crop(u0,v0,du,dv), ViewAligned, Additive, LineType, ColorBoost=pow(b·0.07,2.1)+1 }
P.Particle[j] = { start, end, material }                      # P_Starts/P_Ends/P_Materials
built textures, width = FrameCount, height = ParticleCount:
  for j, for c in 0..FrameCount-1:                            # every column is written
     inLife = start<=end ? start<=c<=end : (c>=start or c<=end)
     k      = (c - start) mod FrameCount
     posTex [c,j] = float4(track.xyz[k] / 32767 * 0.5 + 0.5, 1)       # R10G10B10A2
     rotTex [c,j] = float4(q.xyz, q.w) * 0.5 + 0.5                    # R8G8B8A8, see §9
     sclTex [c,j] = float4(track.xyz[k]/255, material/256)            # R8G8B8A8
     colTex [c,j] = inLife ? track.rgba[k]/255 : (0,0,0,0)            # R8G8B8A8
  bornTex1D[j] = (material/255, stagger_j/255, min(lifetime,255)/255, 1)

# --- once per frame, per emitter instance --------------------------------------
loop      = FrameCount * FrameTime_ms * TimeScale * timeScaleMul      # ms
age       = (now_ms - startTick) / loop
if (Looped) age += ((ptr & 0xfff) % 37) / 37                           # per-instance desync
if (Looped) age = frac(age)                                            # else it runs past 1 once
ParticleAge = age

# --- per particle (particle.fx vsParticle/psParticle) --------------------------
uv.x = age (+0.5/FrameCount texel), wrap-sampled        # sub-frame linear interpolation
uv.y = (particleID + 0.5) / ParticleCount
uv.x += -(1/FrameCount) * (1 - bornTex.g)               # "interpolate with last tick"
posOS   = ParticleCenter + (tex2D(posTex,uv).xyz*2-1) * ParticleExtents
q       = tex2D(rotTex,uv)*2-1                          # (x,y,z,w)
scale   = tex2D(sclTex,uv).xyz * MaxScale ; mat = round(w*256)
colour  = tex2D(colTex,uv) * ParticleColor
if (colour.a < 0.02) positionWS = 0                      # degenerate triangle
offsetOS = RotateWithQuaternion(cornerOS, q) * scale
if (ViewAligned) offsetWS = (offsetOS.x, offsetOS.z, 0) in view space
else             offsetWS = offsetOS in emitter/object space
ws      = emitterMatrix * (posOS + offsetWS)  (+ wind, 0 for these streams)
alpha  *= saturate(8·dot(quadNormal,camDir)²)  when not ViewAligned
out     = colour * texture(atlas crop) ; clip(a − 0.002)
```

Shader half: `particle.fx:114-130` (`GetTexCoordsForParticleAtAge`, `FetchPositionData`,
`FetchRotationData`, `FetchColorData`, `FetchScaleDataAndMaterialID`), `functions_particle.fxh:439-489`
(uv), `:594-651` (fetch), `:341-435` (offset + quaternion), `particle.fx:206-233` (cull, depth bias),
`:817-966` (pixel shader).

---

## 9. `T_Rotations` — three half-angles

The CPU decode, instruction by instruction (`FUN_141edba50`, sampled at `0x141edbb06 … 0x141edbc3x`;
constants decoded with `const`):

```
141edbb06  MOVSS XMM1,[0x14550dc44]      ; 6.2831855 = 2π
141edbb0e  MOVSS XMM2,[0x14550de68]      ; 255.0
141edbb16  MOVSS XMM12,[0x14550d700]     ; 0.5
141edbb1f  MOVSS XMM13,[0x14550e1b0]     ; -1.0   (the hemisphere flip)
141edbba1  MOVZX EAX,byte [track+0]      ; byte 0
141edbba9  CVTSI2SS XMM9,EAX
141edbbae  MULSS XMM9,XMM1               ; * 2π
141edbbb3  DIVSS XMM9,XMM2               ; / 255
141edbbe4  MULSS XMM9,XMM12              ; * 0.5      -> half-angle h0 = byte0·π/255
141edbbed  CALL 0x144999cf0              ; cosf
141edbbf6..0x141edbc10                   ; same for byte 1 (h1) and byte 2 (h2)
141edbc1c  CALL 0x14499aa00   (×3)       ; sinf
```

So each byte is a **half-angle**, `h = byte · π / 255`; the full rotation is `2h = byte·2π/255`, i.e.
**one byte = one full turn about that axis**, in steps of `360/255 ≈ 1.41°`. **VERIFIED**.

The four quaternion components the function computes (`fVar22, fVar21, fVar26, fVar18`, in that order
= texel `.r, .g, .b, .a`):

```
qx = s2·s1·c0 − c2·c1·s0
qy = s2·c1·s0 − s1·c2·c0
qz = −c1·s2·c0 − s1·c2·s0
qw = s2·s1·s0 + c2·c1·c0        (si = sin hi, ci = cos hi, i = byte index)
```

Brute-forcing all 3! axis assignments × 2³ sign patterns × 3! product orders against those four
polynomials (`sympy`) leaves **exactly one** solution:

```
byte 0 -> X axis, byte 1 -> Y axis, byte 2 -> Z axis, all three angles negated,
q = qY(−2h1) · qZ(−2h2) · qX(−2h0)          (Hamilton product; X applied first, then Z, then Y)
```

**VERIFIED** for the formula and the component order; the axis/product identification is a **VERIFIED**
algebra result (one solution over an exhaustive search).

Storage and use:

* CPU: `texel = (qx,qy,qz,qw) · 0.5 + 0.5`, packed through the format vtable slot `+0xb0`
  (`CALL qword ptr [RAX+0xb0]` at `0x141edbd51`) → `R8G8B8A8_UNORM` (**OBSERVED**: the rotation
  texture format in the capture).
* Shader: `FetchRotationData` → `rotation = sample*2 − 1` (`functions_particle.fxh:615-624`), then
  `RotateWithQuaternion(p, q) = p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)` (`functions.fxh:298`),
  which **proves the float4 order is (x, y, z, w)**.
* **Hemisphere continuity**: before storing, the CPU compares `dot(q.xyz, qprev.xyz)` with 0 and
  negates all four components if negative (`141edbcxx: if (uVar14 != 0 && fVar22·prev.x +
  fVar21·prev.y + fVar26·prev.z < 0) { all *= -1 }`). **VERIFIED.** This exists because the shader
  **linearly interpolates** the rotation texture (`cLinearWrapSampler`) between neighbouring frames;
  without the flip a lerp across the sign boundary gives a degenerate quaternion.
* Consequence for a port: the quaternion is *not* normalised after ubJSON → the texture is
  interpolated as 4 independent channels, so an implementation must either (a) reproduce the 8-bit
  quantisation and linear lerp exactly, or (b) slerp the decoded quaternion — the two differ slightly.
  (a) is what the game does.

---

## 10. `T_Occlusion`, `MaxSH`, `cropUVWH`

### 10.1 `T_Occlusion` — the engine never reads it

The string `T_Occlusion` **does not exist** in `Anno1800.exe`: the raw ASCII/UTF-16 scan of the whole
image (`inventory/strings.tsv`, 110,261 strings) has no hit, and neither the reader's field table
(§2.1) nor any other function references it (`find T_Occlusion` → 0). Self-occlusion is **computed
analytically** in the vertex shader from the effect box and the sun
(`functions_particle.fxh:312-337`): `saturate(dot(normalize((centerWS−posWS)/|extentsWS|),
cLgtDirection)·(−0.5)+0.5) · SELF_OCCLUSION_INFLUENCE(=1.0)`. **VERIFIED** (absence scan: every ASCII
and UTF-16 string in every section). `T_Occlusion` is exporter output with no consumer — class 1 of the
delivery classes, "reader never reads the resource".

### 10.2 `MaxSH` — read into the object, no consumer found

`ReadVectorProperty(parser, "MaxSH", P+0x44)` — 4 floats, slots `(x,y,z,w)` (the same function that
reads `Center`; it maps by member *name*: `"w"` → `+0xc`, `"x"` → `+0`, `"y"` → `+4`, `"z"` → `+8`;
the four name pointers are `0x1450509b8 "x"`, `0x1450509bc "y"`, `0x145050a00 "z"`, `0x1450509fc "w"` —
**VERIFIED**). `+0x44` is then copied but **no reader of `P+0x44` was found**:
`FillParticleStructuredBuffers` copies `+0x14`, `+0x20`, `+4`, `+0x10` and nothing at `+0x44`;
`constants_particle.fxh` has no SH field. **UNKNOWN** — scans run: the full
`FillParticleStructuredBuffers` body (`0x141d985a0..0x141d996e2`, every store listed), the five texture
builders, and the whole `constants_particle.fxh`. It may feed the scattering/ambient path outside the
particle renderer; not traced.

### 10.3 `cropUVWH` — `(u0, v0, du, dv)`, with a one-texel inset

* `ReadVectorProperty(parser, "cropUVWH", …)` loads the group by member name into slots `(x, y, z, w)`,
  and the material record's **first float4** is that value (`FillParticleStructuredBuffers`:
  `crops[i] ← material[i]+0x00 … +0x10`).
* The shader: `cropCoords = crops.rg + uv * crops.ba` (`particle.fx:842`, `:975`, `:1083`), i.e.
  `u = u0 + uv.x·du`, `v = v0 + uv.y·dv`.
* The axis pairing is proven by the load-time adjustment, which divides the **even** slots by the atlas
  *width* and the **odd** slots by its *height*: `crops.x += 1/w; crops.y += 1/h; crops.z -= 2/w;
  crops.w -= 2/h` (`FillParticleStructuredBuffers`, `141d97a5x`-region, `fVar32 = 1/(uint)(tex+0xac &
  0xffff)`, `fVar27 = 1/(uint)((tex+0xac)>>0x10)`). Only `(slot0, slot2) = (u0, du)` and
  `(slot1, slot3) = (v0, dv)` makes that pairing meaningful. **VERIFIED**: therefore
  `u0 = <x>`, `v0 = <y>`, `du = <z>`, `dv = <w>` — the group is `UVWH` written into the shader's
  `xyzw`. For `waterfall_falling_white.rdp` `<x>0.879883 <y>0.253906 <z>0.113281 <w>0.117188` →
  u 0.880…0.993, v 0.254…0.371 of the atlas.
* The inset applies when the material has **no movie texture** (`record+0x18 == 0` and the movie speed
  `record+0x30 == −1.0`) and the atlas texture exists (`FUN_141ede090` sets `record+0x11 = 0` in the
  movie branch). **VERIFIED** for the condition; the exact "movie vs static" record semantics are
  **INFERRED** from `FUN_141ede090`'s two branches (`param_3+0x18` → `record[3]` movie texture, else
  `param_3+0x78` → `record[7]` static texture).
* A movie particle instead uses `crops` as `(speedFactor, movieFrameCount, −hasMotionTex,
  −motionMultiplier)` (`functions_particle.fxh:80-99`) — a *different* meaning for the same float4.
  **VERIFIED**.

---

## 11. The draw

### 11.1 Technique selection

`FUN_141cb6f40` builds a define list and calls
`FindTechniqueSetByName(engine, &this->techniqueSet[mode + 0x12], "data/shaders/fx/particle.fx",
&defines, …)` (`0x141cb756b`: `FUN_140051850(&name, &UNK_1451eb420)` = the `particle.fx` path,
immediately followed by `FindTechniqueSetByName`). **VERIFIED**.

The define set is chosen from `mode` (0…6) and the stream/material flags:

| condition | define pushed |
|---|---|
| any material with `+0x58 == 1` and ViewAligned (`+0x11`), or `mode == 0` | `PARTICLE_ADDITIVE` |
| `P.SelfOcclusion` (`P+0x41`) and not additive and `mode ∉ {3,6}` | `PARTICLE_ENABLE_SELF_OCCLUSION` |
| `cfg.ReceiveShadows` (`+0xd0`) and not additive and `mode ∉ {3,6}` | `PARTICLE_USE_SHADOWMAP` |
| `mode == 3` | `PARTICLE_REFRACTIVE` |
| `P.Lighting` (`P+0x40`) and not additive and `mode != 3` | `PARTICLE_ENABLE_LIGHTING` |
| `mode == 2` | `PARTICLE_MESH_PARTICLE` |
| `mode == 4` / `5` / `6` | `PARTICLE_MARCHING_VOLUME_LINE` / `PARTICLE_STATIC_VOLUME_LINE` / `PARTICLE_WAVE_PARTICLE` |

**VERIFIED** for the define strings and the flags read; the `mode`→meaning naming is **INFERRED** from
the defines each value selects.

### 11.2 What a waterfall gets

Shipped data (`waterfall_*.rdp`, 10 files under `data/graphics/effects/particles/water/waterfall/`, all
20 in the install): `Additive = 0` for every material in all 10 files (`VA = ViewAligned = 1` in all);
`Lighting = 1` in 6 of 10; `SelfOcclusion = 1` in 4 of 10; `DoSort = 0` in 10/10; `Looped = 1`.
`waterfall_01.cfg` emitters: `ReceiveShadows 1`, `SoftParticlesEnabled 1`, `EarlyPass 0`,
`IsEmitterBound 1`, `UseDepthBias 0`, `DarkenAtNight 1`, `Color 3,3,3`, `Alpha 1`, `TimeScale 3.4`
(the falling sheet) / `1.0` (the rest), `FadeTime 3.0`, `TimeSlice 4`, `TextureAtlas` empty.
**OBSERVED**.

→ mode 1 (alpha), defines `PARTICLE_ENABLE_LIGHTING` (+ `SELF_OCCLUSION` / `SHADOWMAP` for the streams
that set them), technique **`ParticleDefault`**, pass `p0`:

```
renderstateblock sbParticleAlpha {  ZEnable = TRUE;  CullMode = NONE;
                                    ZWriteEnable = FALSE;  STANDARD_ALPHA_BLEND_STATES; }
```

(`particle.fx:1126-1132`), render targets `RTT_DEFAULT` + `RTT_REFLECTION` (`:1180-1216`),
`Topology = TriList`, `VertexLayout = P2f` (a 2-float corner quad). **VERIFIED**.

### 11.3 The pass, and its place in the pass list

`FUN_141c389b0` (515 instructions) is the pass **registration**: a straight run of
`FUN_141c3d9f0(passList, listIndex, ioId, callback, "Name")` calls. `"Particles After Transparent"` is
registered at `0x141c390e9` (`FUN_141c3d9f0(param_1, 6, 10, &UNK_141c39790, UNK_1451e3c30)`) —
**VERIFIED**. Its neighbours in the same list, in registration order: `Transparent Physics` →
`Transparent Light Volumes` → **`Bind ReadOnly Depth`** → `Render Water Effects` →
`Transparent Environment` → **`Particles After Transparent`** → `Unbind ReadOnly Depth` →
`Ghost Transparent` → `Misc (Arrows etc.)` → `Transparent Debug` → `Transparent Physics`(0x12) →
`BorderLine` → `Undiscovered` → `CloudLayer, Rain & Snow etc.` → `Light Lens-Flares`. **OBSERVED**;
that the 3rd argument is an IO/definition id and *not* an ordering key is **INFERRED** (it repeats —
`0xc` twice — so a sort by it cannot be the order; "Bind ReadOnly Depth" brackets the particle pass,
which is exactly what soft particles need). `EarlyPass 0` in every waterfall emitter means they are
**not** in the `Early Particles` pass (`0x1451e40a0`, list 5) — **VERIFIED** for the value, INFERRED
for the mapping.

### 11.4 Frame evidence for the draw

| fact | value | evidence |
|---|---|---|
| draw call | `DrawIndexedInstanced(indices = 6, instances = ParticleCount)` | all 487 particle draws in `anno1800_frame100367.rdc.draws.jsonl` |
| colour target | `2D Render Target 616` = 3840×2160 `R16G16B16A16_FLOAT`, `Texture2DMS` (MSAA 2) | `resources.json` |
| depth target | `2D Depth Target 617` = 3840×2160 `D32S8_TYPELESS` bound as `cReadOnlyDepthBuffer` | same |
| vertex resources | `cParticleBornTex`, `cParticleColorTex`, `cParticlePositionTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleMovieTex`, `cbParticleOffsets`, `cbParticleNonEmitterBound`, `cbParticleSortingIndices`, `cParticlePerConfig`, `cParticlePerConfigData`, `cParticlePerDrawCall` | event 19400 |
| pixel resources | `cParticleMaterialTex` (**1024×1024 BC3** atlas) or `cParticleMovieTex` (**9728×256 BC7**, 9 mips), `cReadOnlyDepthBuffer`, `cShadowMap`, `cShadowInformation` | events 19409 / 19400 |
| atlas vs filmstrip | both forms ship: physical streams name `effects_particle_atlas_01.psd` (→ 1024² BC3); `data/graphics/effects/animated/waterfall_01.rdm` + `waterfall_diff_0…4.dds` is the movie form, and a draw with `cParticleMaterialTex = ResourceId::0` but a real `cParticleMovieTex` proves the movie branch is what `waterfall_01.rdm` uses | draws 19400 vs 19409 |

`cShadowMap`/`cShadowInformation` in the pixel stage are consistent with `PARTICLE_USE_SHADOWMAP`
(cfg `ReceiveShadows 1`). `cParticleNonEmitterBound` is bound in the vertex stage although
`IsEmitterBound 1`; whether the shader takes that branch is decided at run time by `ParticleFlags` bit
1 (`functions_particle.fxh:10-14`) — see §15.

### 11.5 `T_Occlusion` in the material record

`MaxSH`, `cropUVWH` and `Additive` live in the material record built by `FUN_141ede090`; the
`ColorBoost` exponent is `0x400ccccd` = 2.1 and `LineLength·0.0625` is stored at `record+0x5c` when
additive, the tiling at `+0x60`. The `LineType`/`LineLength`/`LineTiling` trio only matters for
`mode 4/5` (volume lines) — see §15.

---

## 12. What the viewer does

**Implemented 2026-11-13 — the texture half.** `src\IslandEditor.Viewer\Water\WaterfallTextures.cs`
builds the five textures from a parsed document exactly as §7-§9 specify — width `FrameCount`, height
`ParticleCount`, column = frame, the `(c - start) mod FrameCount` sample, colour and scale zeroed
outside the life, the born row `(material, j/N, lifetime, 255)`, and the half-angle quaternion with the
hemisphere flip. One labelled deviation: positions are `R16G16B16A16_FLOAT` instead of
`R10G10B10A2_UNORM` (same 0..1 value, more precision; the shader's `texel*2-1` decode is unchanged).
Four tests in `tests\IslandEditor.Tests\WaterfallTexturesTests.cs` pin the sizes, the track round-trip,
the out-of-life zeroing and the identity/one-turn quaternion.

**The island resolution.** `Water\WaterfallScene.cs` does the population audit's GUID → `assets.xml` →
`.cfg` → `.rdp` walk for one island, applies the placement (`Position`/`Direction`/`Scale`) and the
emitter's `Offset`/`Rotation`/`TransformScale`/`Colour`/`Alpha`/`TimeScale`, and shares one texture set
per distinct `.rdp`. Measured on `colony01_c_01`:

```
waterfalls 744 particle stream(s) over 3 effect(s) and 6 distinct .rdp, 48,394 particle(s),
           714 KiB of baked textures (one set per .rdp)
```

and the run prints `RO-WATERFALL waterfall.clock` for the one viewer rule it applies.

**The draw.** `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl` record one
`DrawInstanced(6, ParticleCount)` per emitter, no vertex buffer, into the scene colour with the depth
test on and depth write off (alpha blend, `Additive 0`), after the water and the transparent props.
Measured with `ISLAND_NO_WATERFALLS=1` as the A/B: on `colony01_c_01` at `--target 314,8,404
--distance 25` the pass changes **3,919 pixels** (0.86 % of the frame, one waterfall-shaped cell at
39 %), where the frame without it is unchanged.

Three defects the first frames exposed, all fixed: the root signature had the sampler and the SRV table
visible to the pixel stage only while the vertex shader samples the tracks (the PSO then failed with
`E_INVALIDARG` and the viewer fell back to the software rasteriser); the billboard used `offsetOS.y`
where the quad's second axis is `offsetOS.z` (it collapsed to a line); and a degenerate particle was
written with `w = 0`, which divides by zero and can cover the frame.

**Still approximate, in order of visual weight:** the age is the scene clock (no spawn event), the
per-instance desync is a stable function of the placement (the engine uses a pointer hash), and the
atlas-crop semantics are applied but not compared against a captured sprite.
`ISLAND_WATERFALL_NODEPTH=1` separates a depth rejection from a missing draw.

**Depth bias: implemented, and the shipped data says "off".** `particle.fx:215-226` does not use a
rasteriser bias: it moves the vertex 1 world unit toward `cCamPosition` (18 units with
`UseVeryHighDepthBias`) and re-projects only z. The viewer reads both keys and applies that formula in
`WaterfallVS`. It draws nothing differently on real data because **all six shipped waterfall `.cfg`
documents declare `UseDepthBias 0`** and none declares `UseVeryHighDepthBias`:

```
data/graphics/effects/animated/waterfall_01.cfg       <UseDepthBias>0</UseDepthBias> ×3
data/graphics/effects/water/waterfall_01.cfg          <UseDepthBias>0</UseDepthBias> ×5
data/graphics/effects/water/waterfall_01_bttm.cfg     ×3
data/graphics/effects/water/waterfall_02_bttm.cfg     ×1
data/graphics/effects/water/waterfall_03_bttm.cfg     ×2
data/dlc06/graphics/effects/water/waterfall_01_darker.cfg ×5
```

**Material crops are per particle, not per stream.** `particle.fx:842` is
`cropCoords = CropUVWH[MaterialIndex].rg + TexCoord.xy * CropUVWH[MaterialIndex].ba`, and
`MaterialIndex` comes from the scale track's w byte, so one stream can use several subtitle cells:
`waterfall_falling_white_new.rdp` has four materials and its particles name 0, 1, 2 and 3. The crops
are uploaded per stream as a 1 × N `R32G32B32A32_FLOAT` row (t6) and loaded by the particle's own
material index; the earlier "first particle's material" shortcut was wrong for exactly that document.
Measured cells: `waterfall_falling_white_new` = (0.88, 0.254, 0.113, 0.117) for all four materials,
`waterfall_bottom_vapor` = (0, 0.126, 0.123, 0.123).

A structured buffer does **not** work here, and the reason is worth recording: the descriptor was
created with `StructureByteStride = 16` on a resource the engine created without a stride, and every
read returned zero even though the same descriptor path works for textures. Passing 16 as the buffer's
*Alignment* instead returns `E_INVALIDARG` (a D3D12 buffer may only be 0 or 64 KiB aligned). A
`Texture2D.Load(int3(materialIndex, 0, 0))` needs no such contract and is what the pass uses.

Two porting traps the data alone would hide: the **row is filled for every column**, not only the
alive span, and the sample index wraps (`(c − start) mod FrameCount`) — a naive implementation shows
the sheet popping in; and the phase is **sub-frame interpolated**, which is why the quaternion
hemisphere flip exists.

**The mesh half is still undrawn.** `data/graphics/effects/animated/waterfall_01.cfg`
(`cWaterFlowTex` + `cFlowSpeed 0.25` + `waterfall_01.rdm`, 1,748 B), `waterfall_foam_01.rdm` (1,272 B)
and `fallin_water_plane.rdm` (1,039 B) are the **movie/mesh family**, and no pass draws them. It is a
different asset family: the island placements resolve to `effects/water/waterfall_0*.cfg`, which are
**particle-only** (`--dump-props`: "config declares no mesh … sections: Particles, Sequences"), so a
mesh pass would not draw these islands' waterfalls.

---

## 13. Caustics — the analytic port

Module `src\IslandEditor.Viewer\Shaders\WaterCaustics.hlsl` (12,720 bytes, ASCII, LF). Status: **ported
and compiles; it is called by the water shader as spliced source** (`Water.hlsl` needs the text
concatenated because `#include` does not resolve through the embedded-shader loader, §13.4).

### 13.1 What the module contains

| shipped | module | notes |
|---|---|---|
| `functions_water.fxh:104-167` `CalculateWaterCausticIntensity` | `float CausticIntensity(float3 waterPosWS, float3 terrainPosWS, float lerpy, float2 texCoord, float3 physicalNormals, float scale)` (line 123) | argument list and order unchanged |
| `water_ocean.fx:509` fifth argument | `float3 CausticPhysicalNormals(float3 physicalNormalWS, float physWaveHeight)` (line 179) | the shipped pre-composition of `physicalNormals`; optional helper |
| `water_ocean.fx:513` | `float3 ApplyCaustics(float3 refractionColor, float causticIntensity, float3 sunColor, float shadowFinal, float causticsIntensity)` (line 188) | the composition of the caustics vector only; absorption `:517` and the lerp `:521` stay in the host |
| — | `#ifdef CAUSTICS_SELFTEST` block (lines 89-119, 198-218) | module-owned bindings and a trivial `CausticSelfTestPS` so the file compiles alone |

### 13.2 What is exact, line by line

`:NNN` is `functions_water.fxh`; the module line is on the right.

| `:NNN` | shipped expression | module |
|---|---|---|
| :106 | `distanceToCam = length(cCamPosition.xyz - terrainPosWS)` | 125 |
| :110-112 | `m = 0.3`, `cc = 0`, `k = 0.25` | 127-131 |
| :113 | `water_depth = (0.5 - terrainPosWS.y) * 0.5` | 132 |
| :127 | `pixelToLight = normalize(float3(1, 0.07, 0))` | 136 |
| :129 | `terrainPosWS.xz -= terrainPosWS.y * pixelToLight.xz` | 138 |
| :131 | `pixelToWaterSurface = pixelToLight * water_depth` | 140 |
| :135-141 | `STATIC_LOOP_HINT` + `for (i = -1..1) for (j = -1..1)` | 143-148 (`[unroll]`, `float` counters) |
| :143 | `samplePos = terrainPosWS.xz * scale * cDisplacementScale * 6.0 + float2(i,j) * k * m` | 150 |
| :145 | `SAMPLETEXTURE2D_LOD(cSmallWaveGradientMap, cLinearWrapSampler, samplePos, 1).xy` | 152 (`SampleLevel(..., 1)`) |
| :149 | `grad = gradientSmall` (the large-wave term is commented out in the shipped file) | 156 |
| :152 | `n = normalize(float3(grad.x, cTexelLengthX2, grad.y) + physicalNormals * 64.0)` | 159 |
| :154 | `pixelToLightRefracted = m * (pixelToWaterSurface + float3(i*k, 0, j*k)) - 0.25 * float3(n.x, 0, n.z)` | 161 |
| :156 | `cc += 0.12 * max(0, pow(max(0, dot(normalize(refracted), normalize(pixelToLight))), 600.0))` | 163 |
| :161 | `cc *= (50.0 / (50.0 + min(4950, distanceToCam)))` | 168 |
| :164 | `cc *= saturate(-terrainPosWS.y)` | 171 |
| :166 | `return cc` | 173 |
| :509 | `physicalNormalWS * saturate(AbsPow(physWaveHeight, 4.0) * 64.0)`, `scale = 1.0` | 179-182 |
| :513 | `dot(refractionColor.rgb, ToFloat3(1.0)) * cScatteringSunColor * causticIntensity * (0.3 + 0.7 * shadowFinal) * cCausticsIntensity` | 190 |

Macros resolved the way `defines.fxh` resolves them: `SAMPLETEXTURE2D_LOD` = `SampleLevel`
(`defines.fxh:150`), `STATIC_LOOP_HINT` = `[unroll]` (`:97`), `ToFloat3(1.0)` = `float3(1,1,1)`
(`functions.fxh:8`), `AbsPow(x,e)` = `pow(abs(x),e)` (`functions.fxh:27-30`).

**Three shipped parameters are dead**: `waterPosWS`, `texCoord` and `lerpy` appear only in the
parameter list (and `lerpy` in one commented-out line, `:149`); `refraction_disturbance` (`:108`) is
never read. They are kept so the signature stays the shipped one. The single active gradient read is
one `SampleLevel`, executed 9 times by the 3×3 loop.

### 13.3 What is approximated, and why

The module invents nothing; the approximations are in **what the host must supply**.

* **`cColorBufferCopy`.** The host must give `refractionColor` from a copy of the opaque scene colour
  (`R16G16B16A16_FLOAT`, HDR, so `DecompressLDR` is the identity; linear clamp sampler; pixel-centre
  UVs; `max(0, sample)`), i.e. `CopyResource` of `_sceneColor`. Two shipped steps stay the host's: the
  refraction UV offset `:477` (faded to zero at the shore) with the `:480-486` fallback, and
  `refractionHeight`/`viewDepth`/`lightDepth`/absorption `:499-502`, `:517`.
* **`physicalNormals` with no surf maps bound**: `:509` passes the surf normal, which
  `Water.hlsl` builds inside the `waterPhysFlags.x > 0.5` block, so the host must hoist it; when the
  surf maps are unbound, passing `float3(0,0,0)` is a **viewer substitution** and must be printed as
  `RenderOmission` like the other surf omissions.
* **`water_depth = (0.5 - terrainPosWS.y) * 0.5`** is kept verbatim — the shipped shader's own
  literal. It treats the water plane as `y = 0` with a 0.5 bias and uses the **seabed** Y, not the
  surface Y; if the viewer's sea level is not the engine's 0, the term shifts with it exactly as the
  shipped shader would.
* **Mip level 1** exists only if the shipped mip generator resolved; the viewer's chain has the levels
  precisely so that LOD 1 can be read, and the existing warning covers the case where it does not (the
  caustics then read level 0 — blurrier, not wrong).
* **Not ported (out of scope, listed so it is not mistaken for done):** the dead map-based caustics
  (`functions_water.fxh:171-195`, `cWaterCausticsMap`, `cWaterCausticsOffset` — commented out;
  `cWaterCausticsOffset` = (0.6837616, 0, 0.1837616, 0.4) on the capture is the phase of that dead
  path and nothing in the module reads it); `cUnderwaterHeightMap` (a vertex-stage input of the ocean
  shader); the absorption and the lerp `:517-521` (already in `Water.hlsl`).

### 13.4 Measured constants, integration and proof

| constant | value | source |
|---|---|---|
| `cCausticsIntensity` | **0.5** on capture frame 100367 (New World) | `docs/audit/CAPTURE-CROSSREF-1800.md` §2 |
| `<Water><CausticsIntensity>` | the shipped field behind it (`constants.fxh:171`; exe name string `0x1451e8ca8`) | read from the ambient document, not the capture |
| `cDisplacementScale` | 0.0039062 | `CAPTURE-CROSSREF-1800.md` §1 |
| `cTexelLengthX2` | 16 | same |
| `cCamPosition` | (1920.9884, 42.602, 2076.7231) on that frame — per-frame, not a constant | same |
| `cScatteringSunColor` | `cbScattering +0x30` | `constants_scattering.fxh:26` |
| `cAbsorption` 4.0, `cWaterViewDepth` 27.9, `cWaterLightDepth` 13.7 | measured on that frame | same |

The module's only literals are the shipped ones plus, in the `CAUSTICS_SELFTEST` block only, the two
measured `cbOceanFFT` values and the capture's 0.5, each commented. The host uploads
`_causticsIntensity` to `target[126]` = `waterPhysFlags.z` of the b1 `WaterFrame` block;
`WaterSettings.cs` prints `water.caustics` as an omission when the document has no
`<CausticsIntensity>`.

Integration contract, with `Water.hlsl`'s identifiers:

```hlsl
float3 refraction = max(0.0f, sceneCopy.SampleLevel(waterClamp, refractionCoord, 0).rgb);   // :488-489
float3 surfNormal = waterPhysFlags.x > 0.5f ? physicalNormalWS : float3(0.0f, 0.0f, 0.0f);  // :509
float causticIntensity = CausticIntensity(surfaceWS, bed.xyz, waterDepthAvg, uv,
                                         CausticPhysicalNormals(surfNormal, physWaveHeight), 1.0f);
float3 caustics = ApplyCaustics(refraction, causticIntensity, waterSun.rgb, shadowFinal, waterPhysFlags.z);
refraction = (refraction + caustics) * absorption;                        // :519
composed = lerp(refraction, colour, refractionLerp);                      // :521
```

**Compile proof.** Two independent compilers, both PASS: `dxc.exe` from the Windows SDK with
`-D CAUSTICS_SELFTEST` / `CausticSelfTestPS` (exit 0), and the viewer's own `Vortice.Dxc` call. Five
probes: (1) the module alone PASS 4,148 B; (2) `Water.hlsl` + module + the single call PASS 5,144 B;
(3) `Water.hlsl` + module reproduces `WaterPS`/`WaterVS`/`RiverPS`/`RiverVS` unchanged
(14,216/2,320/4,780/2,584 B); (4) `#include "WaterCaustics.hlsl"` with a bare source
name **FAILS** (`fatal error: 'WaterCaustics.hlsl' file not found` — `Dx12Viewer.CompileShader` passes
a null include handler and the bare file name); (5) the same source with `name` = the shader's
absolute path PASS 14,216 B. Two working options, both in the coordinator's files: concatenate the
module text before `CompileShader`, or pass the real path as its `name`. The water pass now splices the
text.

**Equivalence proof against the shipped function.** `shipped.hlsl` (the shipped function copied
verbatim by script, not retyped, with a shim supplying the four inputs) and `port.hlsl`
(`#define CAUSTICS_SELFTEST` + `#include` + the same entry point) compile to the **same 358 asm lines,
0 differences** (`Compare-Object` with hash/comment/blank lines excluded); the `.dxil` containers
differ by 8 bytes, which is the embedded source name.

**Not verified:** no frame diff of the *pattern* against the game (the term was never called when the
port landed, then spliced); the capture's 0.5 is a New World value while `Moderate_01` ships 1.0, so
which island gets which is a data question; the viewer binds `R16G16B16A16_FLOAT` for the small-wave
gradient map and the port did not re-read its `DXGI_FORMAT` from the capture; `reflectionOffsetFactor`
(`:477`) was not looked up and is not needed until the refraction offset is implemented; whether the
0.5 bias in `:113` is a sea-level offset or a tuning constant is not established from the exe (it is
used as shipped).

---

## 14. Animation: what moves, with what, and the port order

### 14.1 What the engine animates

* **Small-wave displacement (the base ocean motion).** Per vertex, four samples around the position,
  `float3(coords, cWaveTime)` into the two 512×512×48 volumes (`water_ocean.fx:870-877`, §`OCEAN.md`
  §7). The Z coordinate is `cWaveTime`, measured in `cbOceanFFT` at **5.3198805** (`frame12456`) and
  **159.0617981** (`frame100367`) — seconds, so the sampler's wrap plus whatever scale `coords` carries
  turns seconds into a slice. 48 slices, so the volume wraps in phase: two `--scene-time` values 10 s
  apart land on the same slice, and an A/B must differ by less than a cycle.
* **Small-wave normal / detail (the sparkle).** `:248` samples `cSmallWaveGradientMap` at
  `input.TexCoord`; `:298` again at `detailTexCoords` with explicit derivatives. The detail
  coordinates scroll by a **3D noise volume** at `cTimer.x * 0.06` / `0.03` (`:272`, `:650`), so the
  normals are time-dependent even where the heights come from the FFT.
* **Coast waves and beach waves (the shoreline pulse).** `:716-739`, driven by `cTimer` and
  `waterInfos` — **inside `/* … */` in the ocean shader**; the live copy is
  `water_physical_waves.fx:206-253` (see §`OCEAN.md` §11): `coastWaveProgress1 = 1.0 -
  frac(cTimer.x * 0.07) * 0.95`, `beachWaveProgress1 = frac(cTimer.x * 0.07) * 0.81`, three coast
  rings at 0.3/0.2/0.25 s steps and three beach waves offset 0.0/0.3/0.6 in phase — a fixed, shipped
  rhythm, not a tunable.
* **Flow (rivers).** `:606` (§`INLAND.md`): needs the island `WaterFlow` grid, which is not uploaded;
  the river pass animates from the cluster flow map instead.
* **Large waves (FFT).** `:1019` reads `cWaveHeightsFFT`; the chain that fills it is §`OCEAN.md` §6,
  driven by `cbOceanFFT` (measured `cWaveTime`, `cChoppyScale 1.4`, `cGridLen 0.125`,
  `cDisplacementScale 0.0039062`, `cUVScale 0.0625`, `cPerlinAmplitude 35 39 46`,
  `cPerlinOctave 0.45 0.23 1.09`, `cPerlinGradient 2.0 2.2 2.6`).
* **Waterfalls.** §1-§11.

### 14.2 Port order (each step separately verifiable)

| # | step | evidence it is right | acceptance |
|---:|---|---|---|
| 1 | `cTimer` in the water constant block, fed by `SceneSeconds` at 1× | the clock is single-source (`Dx12Viewer.cs:171`, no multiplier or second accumulator) | a unit test that `SceneSeconds` advances by the wall delta; no frame change yet |
| 2 | upload the two 512×512×48 volumes and bind them | the shipped formats | both textures bound and printed |
| 3 | water VS displacement per `:870-877` | | frame at t=0 vs t=1 **differs**, t=0 vs t=0 identical |
| 4 | gradient/detail normals per `:248`, `:298` + the noise scroll | | ditto, and the normal changes without a height change |
| 5 | `WaterInfos`/`WaterFlow` + coast/beach waves + flow | | shoreline band animates; river flow band animates |
| 6 | the ocean FFT chain | `OCEAN.md` §6 | `cWaveHeightsFFT` matches a reference capture's FFT target |
| 7 | river ribbons from the 536 splines | `INLAND.md` §2 | a river visible, colour = the spline palette entry |
| 8 | waterfall mesh + flow-map scroll | §`DATA.md` §4 | a fall draws on an island that places one |
| 9 | `.rdp` particle pass | §1-§11 | spray/foam streams draw — **done 2026-11-13**, A/B 3,919 px |

Steps 1-3 are the first increment: they make the sea move, and need no new shader logic beyond the
displacement sample. **What must not happen:** no invented wave formula (if a term cannot be traced to
a shipped shader line and a measured constant, it does not go in; the surface stays static and the
omission is printed); no "it looks like waves" acceptance (the test is a frame diff between two scene
times plus the bound-resource log); no silent substitution of `waves_small_*` with a 2D
approximation — the volumes are 48 slices, and one slice is a different animation.

### 14.3 The per-frame sea strobe (defect, fixed)

Symptom (live window, 2026-11-12): the whole sea alternated between its normal blue and a pale/clear
surface; two captures seconds apart show the two states. Headless `--screenshot` runs never showed it,
because a screenshot renders one frame and therefore only ever uses frame slot 0.

Cause (measured): `WaterPass.WriteConstants` mapped and sliced the water constants with
`ConstantFloats = 120` floats per frame (bytes 0 / 480 / 960), while `Draw` bound the same buffer with
`FrameSlotBytes = 512` per frame (offsets 0 / 512 / 1024). With three frames in flight, frames 1 and 2
read a 32-byte-shifted `waterInvViewProj`, `waterDeep`, `waterParams` and uninitialised bytes past the
written region: a 2-of-3-frame strobe. Fix: the write stride is now `FrameSlotBytes / sizeof(float)`
(128 floats), the same slot the draw binds; `ConstantFloats` (120) is only the used length inside the
512-byte slot. After the fix (windowed, `--debug-device`, 36 s, ~1000 frames): 2 `d3d12` errors, both
the pre-existing `NOT FOUND` lines (`flower_earth_diff.psd`, 12 Plant meshes without a `.fxo`).

### 14.4 The 21,370 root-CBV alignment errors (defect, fixed)

`d3d12:710 SetGraphicsRootConstantBufferView: Pointer ... is incorrectly aligned` was logged 21,370
times in 40 s of live rendering (all pointers ≡ 80 mod 256, 256 bytes apart). The per-frame shipped
plant block `instances*64 + instances*256 + 32784` is bound as a root CBV per draw, and 32784 is not a
multiple of 256, so every frame > 0 was misaligned (a one-instance batch gives exactly 80). The frame
stride is now `AlignRootCbv(...)`, a multiple of 256; `_shippedFrameBytes` (3072) and the `+2816`
per-context block were already aligned. With the debug layer on these are hard ERRORs, and the API
reads the descriptor with undefined results — a second source of per-frame vegetation/water flicker.

### 14.5 The surf step (`csPhysicalWaves`), implemented 2026-11-12

`Shaders/PhysicalWaves.hlsl` + `Passes/PhysicalWavesPass.cs` run the shipped surf simulation once per
frame between the opaque depth pass and the ocean draws, and `Shaders/Water.hlsl` consumes its three
targets. It is a line-for-line port of `water_physical_waves.fx`, not the shipped bytecode, so every
expression cites its shipped line.

| fact | value | source |
|---|---|---|
| targets | two 2048×2048 `R16G16B16A16_FLOAT` state maps (ping-pong) + one normals map | captures 100367 / 125265 (RT 525/526/527) |
| dispatch | `Dispatch(256, 256, 1)`, `[numthreads(8,8,1)]` | capture event 9801 |
| `cSettings0` | origin + (256, 256) m; origin = eye + forward × 128 m snapped to 0.125 m | event 9801: (1805.625, 2073.75, 256, 256), 2.4 m from that rule |
| `cSettings1` | (texel offset u, v, 1/2048, 1/2048) | (0, 0, 0.0004883, 0.0004883) |
| ocean read | `cPhysicalWaves` = (origin, 1/256); `uv = (worldXZ - origin) / 256` | `cbPerFrame` of event 18847 |
| state layout | `.x` height, `.y` previous height, `.z` FFT foam, `.w` physical foam | `water_physical_waves.fx:85-107` |
| normals layout | `.xy` Sobel slope, `.zw` choppy offset | `:112-120` |
| world scroll | `cSettings1.xy` is the per-step texel delta, read at `dtID + offset` | `:52` |
| inputs | `WaterInfos` t40, small-wave volumes t41/t42, flow t44, FFT displacement t48, gradient maps t49/t50, `noise01_0.dds` t52, coarse height t53, scene depth t7 | `:57-171`, `:225-243` |

Ocean-side terms now in `Water.hlsl`: the physical height `|h|^0.8 × 0.35` and the choppy offset
displace the shaded point (viewer rule: the quad is at y = 0), the surf height drives the turbulence
roughness, the Sobel normal is combined as `normalize(normal * 2 + physical)`, the crest and physical
foam join `isThereFoam`, and the double-refracted crest glow ports `:534-578`.

**Verification.** `ISLAND_WATER_SURF_READBACK=1` copies both targets to one 64 MiB readback and prints,
after the frame's fence, on `moderate_l_01` at `--scene-time 100 --warmup 60`: state `.x` min
−0.000001 max 1 (clamped) non-zero 534,882/4,194,304 (12.8 %), `.y` 12.6 %, `.z` max 15.02 16.5 %, `.w`
max 1 7.9 %, normals −1.2285..1.2148 13.0 %. One step from rest gives `.x` 3.6 % and zero normals (the
Sobel reads the previous, still-zero map) — the expected first-step behaviour.
`ISLAND_NO_WATER_SURF=1` is the A/B: at `--pitch 0.10 --distance 190 --warmup 60` the two frames differ
in 0.65 % of pixels (max channel delta 68), all in the water band.

**Still not modelled**, printed as `RO-WATER-SURF`: `cPropBlurredVisibilityTex` is NOT FOUND as an
input list (`DATA.md` §8), so waves spawn under coastal buildings and props; `cSettings0`'s builder is
not in the decompiled set (the 128 m placement is the measured fit); `cTerrainSize.zw` and
`cWaterInfoCoord` are session-wide in the game and per-island in the viewer — the sampling rules are
identical, the extents are not. **Magnitude against the capture:** the captured surf map in
`frame100367` is almost flat (`|height| <= 3e-4`) because that frame's 256 m window sat over open
water, so it bounds the calm case only; the viewer's state saturates at the shipped clamp (±1) where
coast waves are injected, which is the shipped behaviour, not a divergence check.

### 14.6 Refraction colour, absorption and caustics in the surface

The surface used to omit the refracted scene entirely (it multiplied its own deep colour by
`refractionLerp`), so shallow water read as a flat sheet. The shipped shader lerps *from* the refracted
colour (`:505-521`), which needs `cColorBufferCopy`:

| piece | shipped | viewer |
|---|---|---|
| `cColorBufferCopy` | a colour copy of the opaque scene before the water (its own "Copy Default" pass) | `_sceneColorCopy` (R16G16B16A16_FLOAT, client size), resolved from the MSAA target or copied each frame |
| refraction offset | `:479-487` with the fallback | ported; the fallback compares against this pixel's depth |
| absorption | `:517` | ported (was computed but unused) |
| caustics | `:509-513` + `functions_water.fxh:104-167` | `Shaders/WaterCaustics.hlsl`, spliced at compile time; `AssemblyDiff`-identical to the shipped function (§13) |
| strength | `cCausticsIntensity` = region `<CausticsIntensity>` | uploaded as `waterPhysFlags.z`: 1.0 Moderate, 0.5 New World/Cape, 0.15 Arctic |
| composition | `lerp(refractionColor*absorption + caustics, waterColor, refractionLerp)` then `lerp(·, reflection, fresnel*(0.6+0.4*shadow))` | same order |

`WaterPS`, `WaterVS` and `RiverPS` compile with `dxc -WX`, with and without the MSAA substitutions. The
frame at `--pitch 0.10 --distance 190` shows the sandy seabed through turquoise water with the sun's
dapple where it showed a flat blue sheet. **Caustics magnitude, measured:**
`ISLAND_WATER_CAUSTIC_VIEW=1` writes `CausticIntensity` as grey — mean 0.04 (linear), peak 0.6, p95
0.08: sparse highlights, not a network. The reason is in the shipped formula: its 3×3 taps are 0.25 m
apart, sub-pixel at 190 m, so the pow-600 lobes either all hit a pixel or none do. No viewer constant
was changed to make them bigger. **Not verified:** a close-in camera over the shelf against the game.

---

## 15. What is still absent, and what is UNKNOWN

Absent from the draw (each either printed or listed; `DELIVERY-WATER` §11 is the dated correction that
established the list):

* **soft-particle depth fade** although `SoftParticlesEnabled 1`;
* **shadow-map multiply** (`ReceiveShadows 1`);
* **night darkening** (`DarkenAtNight 1`, `1 − cDayNight.y·0.65·DarkenAtNight`);
* **`ColorBoost`** and the **scattering term** in the particle shader;
* the `Additive` flag is written to `slot[33]` and never read — the PSO is one fixed alpha blend;
* the **born table is uploaded and not sampled**, so `particle.fx`'s stagger is replaced by the scene
  clock;
* an emitter whose `.rdp` path does not contain "waterfall" is **skipped without a log line**
  (`WaterfallScene.cs:140-143`);
* a stream whose atlas DDS does not resolve is reported `NF-WATERFALL` and not drawn;
* `T_Occlusion` is unused (correctly — no engine consumer);
* the **mesh** waterfall (`animated/waterfall_01.cfg` + `waterfall_01.rdm`) is drawn by no pass.

UNKNOWN, with the scans that were run:

1. **`MaxSH` consumer.** `P+0x44` is written by the reader and copied in the binary arm; no load of
   `P+0x44` exists in `FillParticleStructuredBuffers` (`0x141d985a0..0x141d996e2`, all 954 instructions
   decompiled and grepped for `0x44`), in the five texture builders, or in `constants_particle.fxh` /
   `particle.fx`. Not a proof of absence outside the particle renderer.
2. **`Invincible` consumer.** Read to `P+0xe`; not read by `FillParticleStructuredBuffers`, the texture
   builders or `FUN_141cb6f40` (the define selector). Most likely a *game-side* flag
   (culling/LOD), not a render flag.
3. **The position stream's out-of-life columns.** The colour stream provably writes 0 and the scale
   stream the zero vector; the position builder's control flow (`0x141edb5c0..0x141edb690`) has two
   nested range tests and the decompiler's arm structure did not resolve to a single store site.
   Invisible in the output (alpha is 0 → `clip`), but a pixel-exact port must decide it.
4. **Which of the four per-pass instance lists** (`FUN_141d96c80` passes `param_4 = 3, 2, 1, 0` to
   `FillParticleStructuredBuffers`) is drawn by `Particles After Transparent` vs `Early Particles` vs
   the reflection pass. `ParticleFlags` bit 4 (`UseSoftParticles`) is only set for the `3` list and only
   when `cfg.SoftParticlesEnabled` is set (VERIFIED), and the capture's particle draws bind
   `cReadOnlyDepthBuffer`, so list 3 is almost certainly the after-transparent one — **INFERRED**.
5. **`IsEmitterBound` runtime branch.** The frame binds `cbParticleNonEmitterBound` for every particle
   draw while `waterfall_01.cfg` says `IsEmitterBound 1`; `ParticleFlags` bit 1 selects the branch at
   run time (`functions_particle.fxh:10-14`, fill at `0x141d994xx`), and the constant was not read.
6. **`LineType`/`LineLength`/`LineTiling` meaning** beyond "volume-line mode 4/5": the waterfall
   documents set `LineType 1`, `LineLength 0.88`, `LineTiling 3` while the capture draws *quads*, so
   `LineType 1` does not by itself select a line technique. `record+0x5c = LineLength·0.0625` is
   VERIFIED; the mode selection is not.
7. **`_01_darker`/`animated` variants**: the `animated/waterfall_01.rdm` movie-particle path
   (`MovieFPS`, the 9728×256 BC7 filmstrip) is only named here; its frame-index rule (`movieAge` from
   `cTimer.x·speed` + `particleID·0.27`) is read from the shipped shader (`particle.fx:271-346`) but
   not traced through the C++.
8. **The `.rdm` binary header layout** (§3.1). Not needed for `.rdp`.
9. **`CInlandWaterCluster`** is not in the decompiled set, so the per-cluster split of the river flow
   map is open (`INLAND.md` §5.6) — relevant here only because the flow map is the river's animation
   input.
10. **The six `.rdp` files no `.cfg` names**: `waterfall_bottom_flow`,
    `waterfall_falling_white_middle`, `waterfall_falling_white_top`, `waterfall/hit_bottom`,
    `waterfall/hit_bottom_02`, `waterfall_middle_spray`. Shipped and decodable, named by no `.cfg`; not
    scanned for references in `.prp` (3,405 files), `.ifo` (10,206), `assets.xml`/`templates.xml` or
    code literals, so "unused" is **not** claimed — only "named by no `.cfg`".
11. **`Sequences` in the `.cfg`** (`SequenceID`, `Looped`, `Speed`) — preserved, not interpreted. Which
    `TexturePath`/`MovieTexPath` reaches which sub-sprite is not established beyond the material list.

---

### Further evidence (kept as files, not folded in)

The population audit is `SequenceCore --waterfalls <game> [csv]`; it reports **0 failure(s)** over 51
configs and 182 emitter rows, and `EveryShippedWaterfallParticleDocumentDecodes` decodes all **20**
shipped waterfall `.rdp` documents and asserts the invariants in §5-§6 plus the totals (179,348 ticks,
2,349 particles, 1 document with occlusion data). The reproduction commands and the full per-document
table (frames, ms/frame, particles, ticks, lifetime, mean accel y, max speed, spawn cloud) live in the
sources named in the header; the file inventory is `DATA.md` §4.
