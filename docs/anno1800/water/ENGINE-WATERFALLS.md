# How Anno 1800 renders waterfall particle effects

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-13 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-13. Game: **Anno 1800** (`Anno1800.exe`, sha256 `c323fd6b…50da1e7`, image base
`0x140000000`). Binary: Ghidra project `ghproj_water_fall` (private clone, disposable, opened
transient — nothing written back). Data: `<game>\maindata` read through this repository's `RdaConsole`.
Frame evidence: `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\anno1800_frame100367.rdc.*`
(the capture whose `CATALOG.json` entry lists `"features": ["rivers", "waterfalls", …]`).

Analysis only: no viewer or sequence source was touched, no render gate was run.

## 0. Evidence classes used below

| tag | meaning |
|---|---|
| **VERIFIED** | I name the address **and** the instruction (or the shipped bytes) that proves it. `verify`/`const` output, or a decompiled statement whose operands are all shown. |
| **OBSERVED** | Seen in the shipped data or the frame capture, exactly one reading fits the sample. |
| **INFERRED** | Follows from VERIFIED pieces but the last link is a reading of the decompiler, not an instruction. |
| **UNKNOWN** | Not established. The scan that was run is named. |

Two caveats that apply to every decompiled line: the project's listing holds **no instructions**
(`info`: `analysis none`), so `decomp` is P-code output typed by Ghidra and `role`/`callers` are
byte scans. Every structural claim below is either checked against shipped bytes, against the shipped
shader source, or against the capture, and the addresses are the ones `dossier`/`verify` reported.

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

There is **no simulation**: the `.rdp` track *is* the animation, uploaded once as textures and
indexed by the loop phase in the vertex shader.

## 2. Question 1 — who reads a `.rdp`

### 2.1 The field-name table is in the exe

`0x14520e008 … 0x14520e578` (`.xtext`) is the reader's own attribute dictionary, 30 ASCII names,
8/16-byte aligned, and it contains **exactly** the `.rdp` element names plus the material keys:

| address | string | address | string |
|---|---|---|---|
| `0x14520e578` | `FrameCount` | `0x14520e140` | `P_Starts` |
| `0x1450c5910` | `FrameTime` | `0x14520e14c` | `P_Ends` |
| `0x14520e4a0` | `MaxScale` | `0x14520e158` | `P_Materials` |
| `0x1451127e8` | `Looped` | `0x14520e130` | `ParticleCount` |
| `0x14520e4b0` | `SelfOcclusion` | `0x14520e460` | `TotalTickCount` |
| `0x14515fb68` | `Lighting` | `0x14520e470` | `T_Positions` |
| `0x14520e4c0` | `DoSort` | `0x14520e480` | `T_Rotations` |
| `0x14520e4c8` | `Invincible` | `0x14520e490` | `T_Scales` |
| `0x14520e078` | `MaxSH` | `0x14520e3a8` | `T_Colors` |
| `0x1451c1460` | `Center` | `0x14520e168` | `cropUVWH` |
| `0x1451129e0` | `Extents` | `0x14520e038/48/58/68` | `ColorBoost`/`ViewAligned`/`Refractive`/`WaveParticle` |
| `0x14520e080` | `TexturePath` | `0x14520e178/188/198` | `LineType`/`LineTiling`/`LineLength` |
| `0x14520e0a0` | `Order` | `0x1451e8fe0` | `Additive` |

Every one of them is referenced exactly once, by `LEA` (`rip-rel op8d`), from **one function body**
plus its three callees:

```
refs 14520e578 -> 0x141edaef7      (FrameCount)      } all inside
refs 14520e470 -> 0x141edb194      (T_Positions)     } FUN_141edac80 / FUN_141edb0f0 /
refs 14520e140 -> 0x141ede3d4      (P_Starts)        } FUN_141ede250
refs 14520e168 -> 0x141edd3ae      (cropUVWH)        } FUN_141edc370
```

No other reference to any of them exists outside `.pdata` (`refs`, 14 addresses, 1 hit each).
**VERIFIED** (byte scan + one site per name).

### 2.2 `FUN_141edac80` is the reader, not a writer

`FUN_141edac80(out, bytes, length)` — 264 instructions, body `0x141edac80..0x141edb0ec`.

* `0x141edacf0`-region: `if (length < 3 || bytes[0] != 'R' || bytes[1] != 'D' || bytes[2] != 'M')`
  → **text** arm; else → **binary** arm. The magic is the file's own first three bytes
  (`waterfall_01.rdm` starts `52 44 4D 01` = `RDM\x01`, `Format-Hex` of the extracted file).
  **VERIFIED**.
* Text arm: builds the pseudo-XML parser (`FUN_140074790`, `FUN_14008a4e0`, `FUN_14008c860`) and then
  reads fields straight into the particle object:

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

**VERIFIED** (decompiled statements; every string operand is one of the addresses in §2.1).
Then `if (FrameCount < 0x101)` (i.e. ≤ 256 — the limit comes from
`PARTICLE_MAX_FRAME_COUNT_BY_128 × 128` in `constants_particle.fxh:84`, and it is *enforced* here)
it calls the three stage readers in order: `FUN_141edc370` → `FUN_141ede250` → `FUN_141edb0f0`,
short-circuiting on any failure.

`role 141edac80` → **READER** (`ReadVectorProperty`, `ReadBoolProperty`, `ReadFloatProperty`,
`ReadStringProperty`, no write API in the tree). `role 141edc370` → **READER**. The three texture
builders return `UNKNOWN` from `role` because their only "API" is `CreateTextureFromResourceDesc`;
their direction is settled by the call tree instead: **none** of `FUN_141edb0f0`,
`FUN_141ede250`, `FUN_141edb4b0`, `FUN_141edba50`, `FUN_141edbe70`, `FUN_141edc110`,
`FUN_141ede840` reaches `WriteToFile`/`Serialize`/`Encode` (`dossier` callee lists; the leaves are
`CreateTextureFromResourceDesc`, `HeapAllocate/HeapFree`, `StringInitFromLiteral`, `memcpy`).
**VERIFIED** as "not a writer"; the reader/packer distinction is proven by the direction of data flow
(bytes in → texture out).

### 2.3 Where the bytes come from

`FUN_141e80df0` (72 instr, vtable slot `0x145207650`) →
`FUN_141e80f90` → `FUN_141edac80(particleObject, blob + header, blobLength)`:

```
141e81034:  MemcpyBytes(stack, blob+8+offset, length)
141e81046:  puVar6 = FUN_141e7fa10(manager, name, 0, 0)   // resource cache lookup / create
141e81048:  func_0x000141eda9d0(puVar6)                    // reset
141e8104c:  bVar9 = FUN_141edac80(puVar6, lVar8, iVar2)    // <-- the reader
141e81055:  *puVar6 = 0x101;  *(byte*)(puVar6+1) = bVar9 ^ 1;   // loaded / failed flag
```

So the engine feeds the **archive blob** of the `.rdp`/`.rdm` straight into `FUN_141edac80`; the
`FileName` string a `.cfg` names is resolved elsewhere and arrives already read.
**VERIFIED** (call site + the two flag stores).

### 2.4 Reader vs writer, summary

| function | body | role | direction evidence |
|---|---|---|---|
| `FUN_141edac80` | `0x141edac80..141edb0ec` | **READER** | `role`=READER; `RDM` magic test; every field name in §2.1 |
| `FUN_141edc370` | `0x141edc370..141ede087` | **READER** | `role`=READER; reads `TexturePath`, `cropUVWH`, the material keys; produces a texture handle + a material array |
| `FUN_141ede250` | `0x141ede250..141ede830` | **READER** (packer) | reads `ParticleCount`/`P_Starts`/`P_Ends`/`P_Materials`, writes the in-memory per-particle array |
| `FUN_141edb0f0` | `0x141edb0f0..141edb4xx` | **READER** (packer) | finds `T_Positions` (len = n×6), `T_Rotations`/`T_Scales` (n×3), `T_Colors` (n×4) by name and length, then 5× `CreateTextureFromResourceDesc` |

The length checks are in the exe, not only in our reader: `*(int*)(lVar13+0x18) != uStackX_18`
with `uStackX_18 = TotalTickCount*6` (positions), then `uVar1*3`, `uVar1*3`, `uVar1*4`
(`uVar1 = TotalTickCount`). **VERIFIED** — the stride table of
`docs/anno1800/water/WATERFALL-EFFECT-DATA.md` §3 is the engine's own.

## 3. Question 2 — how the tracks are replayed

### 3.1 Baked, not simulated — the streams become 5 textures

`FUN_141edb0f0` allocates the texel staging buffer and calls five builders; each names the texture it
creates (`FUN_140051850(&desc, "ParticleObject m_p…")` — UTF-16 names at `0x14520e208/3c0/410/4e0/530`):

| builder | texture field | debug name | content |
|---|---|---|---|
| `FUN_141edb4b0` | `P+0xa8` | `m_pParticlePositionTex` | 3 × 10-bit position |
| `FUN_141edba50` | `P+0xb0` | `m_pParticleRotationTex` | quaternion, 4 × 8-bit |
| `FUN_141edbe70` | `P+0xb8` | `m_pParticleScaleTex` | scale xyz + material, 4 × 8-bit |
| `FUN_141edc110` | `P+0xc0` | `m_pParticleColorTex` | RGBA8 |
| `FUN_141ede840` | `P+0xc8` | `m_pBornTex` | `(start frame, stagger, lifetime, 1)` — all four divided by 255 |

**VERIFIED** (the five names are the shader's `cParticle*Tex`; `constants_particle.fxh:112-116`
declares `cParticleBornTex` as `Texture1D` and the other four as `Texture2D`).

**The born row's red lane is the particle's START FRAME, not its material** (corrected 2026-11-14).
`FUN_141ede840` (body `0x141ede840..0x141edec64`, decompiled in `ghproj_water_fall`) walks the 6-byte
particle records at `P+0x70` and packs one texel per particle:

```
141ede9xx: bVar2 = *(byte*)(record + 0)                  // low byte of P_Starts
141ede9yy: fVar15 = (float)(index within this start frame / count of that frame) * 255
141ede9zz: uStack_68 = CONCAT44(fVar15/255, bVar2/255)   // .r = start/255, .g = stagger/255
141ede9zz: uStack_60 = CONCAT44(1.0f, lifetime/255)      // .b = lifetime/255, .a = 1
```

`particle.fx`'s `GetCurrentFrameAge` (`functions_particle.fxh:292-294`) reads `.r * 255` as `born` and
`.b * 255` as `lifespan`, and `GetEmitterWorldMatrix` (`:237`) reads `.r` as the emitter index, which is
a frame index in the non-emitter-bound path — so the lane is a frame, and the material travels only in
the scale texture's `w` (`FetchScaleDataAndMaterialID`). The earlier `(material, …)` reading was wrong.

### 3.2 The texture layout — column = frame, row = particle

The size is packed as `width = FrameCount`, `height = ParticleCount`:

```
141edb35e:  uVar1 = (P+0x78 − P+0x70) / 6            // = ParticleCount
141edb37x:  uVar12 = uVar1 * 0x10000 | *(ushort*)(P+4)   // height<<16 | FrameCount
141edb39x:  buffer = alloc((count & 0xffff) * *(ushort*)(P+4) * 4)
```

`*(ushort*)(P+4)` = `FrameCount`, `ParticleCount = (P+0x78−P+0x70)/6` because `P+0x70` holds one
**6-byte record per particle**: `u16 P_Starts, u16 P_Ends, u8 P_Materials, u8 pad`
(`FUN_141ede250`: `*(u16*)(rec+0)=start; *(u16*)(rec+2)=end; *(u8*)(rec+4)=material`).
`width = low16 = FrameCount`, `height = high16 = ParticleCount` — which the frame confirms exactly
(§3.3). **VERIFIED**. The single staging buffer allocated here is `ParticleCount × FrameCount × 4`
bytes and is the one handed to the born builder (`FUN_141ede840`), whose 1-D texture uses only its
first `ParticleCount` dwords; the other four builders receive their source stream pointer as the 3rd
argument (`uStack_98`, `lVar17`, `lVar16`, `lVar13` = `T_Positions`, `T_Rotations`, `T_Scales`,
`T_Colors`). The 4th/5th parameters (the texel staging pointer) are not recovered in the decompiled
call sites — the callees have no prototypes in this project — so the *wiring* of that pointer is
**INFERRED**, while every write index inside the builders is VERIFIED.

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

* `1/32767` is `0x14550d434` = `3.0518509447574615e-05` = **1/32767** (`const`), multiplied at
  `141edb597`-region; `0.5` is `0x14550d700` and the `+0.5` is in
  `fStack_b8 = fVar20*0.5 + 0.5`. **VERIFIED** — the engine's divisor is exactly the
  `PositionDivisor` of `src/IslandEditor.Sequence/WaterfallEffect.cs:310`.
* the row stride is `FrameCount`: `iStack_104 += uStack_fc` where `uStack_fc = *(ushort*)(desc+0xc)`
  = `FrameCount`, and the write index is `(iStack_104 + column) * 4`. **VERIFIED**.
* the scale stream writes `mat/255` into the 4th channel (`fStack_8c = *(byte*)(rec+4) * 0.00390625`
  = material / 256), the colour stream writes `0` for columns outside the life
  (`code_r0x000141edc1d2: uVar8 = 0`), the scale stream writes the zero vector
  (`uStack_78 = 0; uStack_70 = 0`). **VERIFIED** for colour/scale; see §9 for the position stream's
  out-of-life branch (the decompiler emits two nested range tests, `0x141edb5c0..0x141edb690`, and I
  did not resolve which store the empty arm performs — it is invisible either way, because the colour
  texel is 0 and the pixel shader clips on alpha).

### 3.3 Frame evidence: the sizes are the `.rdp` numbers

From `anno1800_frame100367.rdc.draws.jsonl` + `.resources.json`, the particle draws of the frame:

| # | event | instances | position tex | rotation tex | born tex | `.rdp` that matches |
|---|---|---|---|---|---|---|
| 1 | 19400 | 99 | 51×99 `R10G10B10A2_UNORM` | 51×99 `R8G8B8A8_UNORM` | 1D × 99 | `waterfall_hit_bottom(.rdp/_new)` — `FrameCount 51`, `ParticleCount 99` |
| 2 | 19404 | 42 | — | — | — | `waterfall_hit_bottom_02` — 51 / **42** |
| 3 | 19409 | 181 | — | — | — | `waterfall_bottom_vapor` — 102 / **181** |
| 4 | 19422 | 56 | — | — | — | `waterfall_falling_white` — 66 / **56** |
| 5 | 19436 | 54 | — | — | — | `waterfall_falling_white_bottom` — 66 / **54** |

**VERIFIED / OBSERVED**: 487 particle draws in the frame, every one
`DrawIndexedInstanced(indices = 6, instances = <ParticleCount>)`; the width is `FrameCount`, the
height is `ParticleCount`, the born texture is 1-D of `ParticleCount`. The three formats
(`R10G10B10A2` for positions, `R8G8B8A8` for the other four — `constants_particle.fxh` uses the
position texel as an `[0,1]³` value and the rotation as a 4-channel vector) also confirm the 5 built
textures are exactly these five bindings.

### 3.4 `FrameTime` is **milliseconds**, and it is the only clock scale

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
constants `0x25` = 37 and `0.027027028` = 1/37).

* `P->FrameCount` = `P+4`, `P->FrameTime` = `P+8`, `P->Looped` = `P+0xc` — the same slots
  `FUN_141edac80` wrote (§2.2). **VERIFIED**.
* The **unit**: `ticks` is `*(int*)(*(DAT_1462bc7d0+0x4d60)+0x34)` (the session clock). Its sibling
  field `+0x3c` of the *same object* is converted to seconds by `(float)x / 1000.0f`, clamped to
  0.1 s, in `FUN_141e82870` (`corpus/range_141e7f000_141ea0300.c` line 2713); and the day/night fade
  in `FUN_141cb49d0` divides the same clock's delta by `1200.0` / `1500.0` (ms fade lengths from
  `DAYNIGHT_TRANSFORM/FadeTime`). So `+0x34` is a **millisecond** counter and `FrameTime` is
  **milliseconds**.
  **VERIFIED** for the /1000 and /1200 divisions and for the shared object; the step "therefore +0x34
  is ms" is **INFERRED** (two independent divisions by 1000 on the same struct).
* Consequence: `loopSeconds = FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000`. For
  `waterfall_falling_white_new` (`FrameCount 66`, `FrameTime 33.333`, `TimeScale 3.4` from
  `waterfall_01.cfg`) one loop is **7.48 s**; for `waterfall_03_bttm` (`TimeScale 1`) it is 2.2 s.

The clock consumer, in `FUN_141cb49d0` / `0x141cb4bxx`:

```
if (instance->visible /*+0x27*/) {
    instance->age /*+0x58*/ = FUN_141cb48f0(now_ms /*+0x34*/ - instance->startTick /*+0x48*/, 1, instance);
    FUN_141cb52f0(instance, drawCall);          // age → emitter-matrix index
}
```

**VERIFIED** (stores `*(undefined4*)(param_1+0x58) = uVar14` right after the call, `corpus` line 143-145).
`FUN_141cb52f0` then quantises it: `index = clamp((age − floorf(age)) * FrameCount, 0, FrameCount−1)`
— **VERIFIED** and the same `ParticleAge × FrameCount` relation as the shader.

### 3.5 The constant block the renderer fills

`FUN_141d985a0` (`FillParticleStructuredBuffers`, 954 instructions) writes the per-config cbuffer
(stride **0x130**, derived from `*param_3 * 0x130 + *(param_1+0x170)` and the field offsets below):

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
`alStackX_10[0]+0x58`, the age from §3.4). The 0x130 stride and the field offsets match
`ParticlePerConfigDataCB` in `constants_particle.fxh:23-35` if
`PARTICLE_MAX_MATERIAL_COUNT = 8` (crops 0x00..0x80, params 0x80..0x100, Center 0x100, …MaxScale
0x120, pad 0x124) — **VERIFIED** by the params base `pfVar22[0x1e] = lVar21 + 8 + 0x78 = +0x80`.

### 3.6 **`T_Scales` is multiplied by `MaxScale`** — settled

`functions_particle.fxh:638-651`:

```hlsl
float4 scaleSample = SAMPLETEXTURE2D_LOD(cParticleScaleTex, cLinearWrapSampler, tickCoords, 0);
scale = scaleSample.xyz;
scale *= cParticlePerConfigData[...].ParticlePerInstanceScaleMax;   // <-- MaxScale
materialID = scaleSample.w * 256.0;
```

with `ParticlePerInstanceScaleMax` filled from `P+0x10` = `MaxScale` (§3.5). **VERIFIED** twice, from
opposite ends (CPU fill + shipped shader).

So `worldSize = (T_Scales/255) · MaxScale · emitterScale`, where `emitterScale =
cParticlePerConfig[..].ParticleScale · aliveFac` (`functions_particle.fxh:234-243`) and
`emitterScale` is also folded into the view-aligned offset (`:372-378`).

### 3.7 The replay rule (pseudocode, engine order)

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
     rotTex [c,j] = float4(q.xyz, q.w) * 0.5 + 0.5                    # R8G8B8A8, see §4
     sclTex [c,j] = float4(track.xyz[k]/255, material/256)            # R8G8B8A8
     colTex [c,j] = inLife ? track.rgba[k]/255 : (0,0,0,0)            # R8G8B8A8
  bornTex1D[j] = (start_frame/255, stagger_j/255, min(lifetime,255)/255, 1)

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

Addresses for the shader half: `particle.fx:114-130` (`GetTexCoordsForParticleAtAge`,
`FetchPositionData`, `FetchRotationData`, `FetchColorData`, `FetchScaleDataAndMaterialID`),
`functions_particle.fxh:439-489` (uv), `:594-651` (fetch), `:341-435` (offset + quaternion),
`particle.fx:206-233` (cull, depth bias), `:817-966` (pixel shader).

## 4. Question 3 — `T_Rotations` (3 bytes per sample)

### 4.1 The CPU decode, instruction by instruction

`FUN_141edba50`, sampled at `0x141edbb06 … 0x141edbc3x` (`verify` output; constants decoded with
`const`):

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
141edbbf6..141edbc10                     ; same for byte 1 (h1) and byte 2 (h2)
141edbc1c  CALL 0x14499aa00   (×3)        ; sinf
```

So each byte is a **half-angle**, `h = byte · π / 255`; the full rotation is `2h = byte·2π/255`,
i.e. **one byte = one full turn about that axis**, in steps of 360/255 ≈ 1.41°.
**VERIFIED** (`verify` + `const`).

### 4.2 The composition — a unique algebraic match

The four quaternion components the function computes (decompiled as `fVar22, fVar21, fVar26,
fVar18`, in that order = texel `.r, .g, .b, .a`) are:

```
qx = s2·s1·c0 − c2·c1·s0
qy = s2·c1·s0 − s1·c2·c0
qz = −c1·s2·c0 − s1·c2·s0
qw = s2·s1·s0 + c2·c1·c0        (si = sin hi, ci = cos hi, i = byte index)
```

I brute-forced all 3! axis assignments × 2³ sign patterns × 3! product orders against those four
polynomials (`sympy`); **exactly one** solution exists:

```
byte 0 -> X axis, byte 1 -> Y axis, byte 2 -> Z axis, all three angles negated,
q = qY(−2h1) · qZ(−2h2) · qX(−2h0)          (Hamilton product; X applied first, then Z, then Y)
```

**VERIFIED** for the formula and the component order; the axis/product identification is a
**VERIFIED** algebra result (one solution over an exhaustive search over the candidate space).

### 4.3 Storage and use

* CPU: `texel = (qx,qy,qz,qw) · 0.5 + 0.5`, packed through the format vtable slot `+0xb0`
  (`CALL qword ptr [RAX+0xb0]` at `0x141edbd51`) → `R8G8B8A8_UNORM` (**OBSERVED**: rotation texture
  format in the capture, §3.3).
* Shader: `FetchRotationData` → `rotation = sample*2 − 1` (`functions_particle.fxh:615-624`), then
  `RotateWithQuaternion(p, q)` = `p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)`
  (`data/shaders/include/functions.fxh`), which **proves the float4 order is (x, y, z, w)**.
* **Hemisphere continuity**: before storing, the CPU compares `dot(q.xyz, qprev.xyz)` with 0 and
  negates all four components if negative —
  `141edbcxx: if (uVar14 != 0 && fVar22·prev.x + fVar21·prev.y + fVar26·prev.z < 0) { all *= -1 }`.
  **VERIFIED**. This exists because the shader **linearly interpolates** the rotation texture
  (`cLinearWrapSampler`) between neighbouring frames — without the flip, a lerp across the sign
  boundary would give a degenerate quaternion.
* Consequence for a port: the quaternion is *not* normalised after ubJSON → the texture is
  interpolated as 4 independent channels, so an implementation must either (a) reproduce the
  8-bit quantisation and linear lerp exactly, or (b) slerp the decoded quaternion — the two differ
  slightly. (a) is what the game does.

## 5. Question 4 — `T_Occlusion`, `MaxSH`, `cropUVWH`

### 5.1 `T_Occlusion` — the engine never reads it

* The string `T_Occlusion` **does not exist** in `Anno1800.exe`: the raw ASCII/UTF-16 scan of the
  whole image (`inventory/strings.tsv`, 110,261 strings) has no hit, and neither the reader's field
  table (§2.1) nor any other function references it (`find T_Occlusion` → 0, `refs` would have
  nothing to point at).
* Self-occlusion is **computed analytically** in the vertex shader from the effect box and the sun
  (`functions_particle.fxh:312-337`): `saturate(dot(normalize((centerWS−posWS)/|extentsWS|),
  cLgtDirection)·(−0.5)+0.5) · SELF_OCCLUSION_INFLUENCE(=1.0)`.
**VERIFIED** (absence scan: every ASCII and UTF-16 string in every section; the only particle-data
lookups are the 30 names in §2.1). `T_Occlusion` is **exporter output with no consumer** — class 1
of the delivery classes in `AGENTS.md`, "reader never reads the resource".

### 5.2 `MaxSH` — read into the object, no consumer found

`ReadVectorProperty(parser, "MaxSH", P+0x44)` — 4 floats, slots `(x,y,z,w)` (the same function that
reads `Center`, and it maps by member *name*: `ReadVectorProperty` at `0x141cef030` reads `"w"` into
`+0xc`, `"x"` into `+0`, `"y"` into `+4`, `"z"` into `+8`; the four name pointers are
`0x1450509b8 "x"`, `0x1450509bc "y"`, `0x145050a00 "z"`, `0x1450509fc "w"` — **VERIFIED**).
`+0x44` is then copied (the binary arm stores 16 bytes there) but **no reader of `P+0x44` was found**
in the particle renderer: `FillParticleStructuredBuffers` copies `+0x14`, `+0x20`, `+4`, `+0x10`
and nothing at `+0x44`; `constants_particle.fxh` has no SH field. **UNKNOWN** — scans run: the full
`FillParticleStructuredBuffers` body (`0x141d985a0..0x141d996e2`, every store listed), the five
texture builders, and the whole `constants_particle.fxh`. It may feed the scattering/ambient path
outside the particle renderer; not traced.

### 5.3 `cropUVWH` — settled: `(u0, v0, du, dv)`, with a one-texel inset

* `ReadVectorProperty(parser, "cropUVWH", …)` loads the group by member name into slots
  `(x, y, z, w)` (§5.2), and the material record's **first float4** is that value
  (`FillParticleStructuredBuffers`: `crops[i] ← material[i]+0x00 … +0x10`).
* The shader: `cropCoords = crops.rg + uv * crops.ba` (`particle.fx:842`, `:975`, `:1083`), i.e.
  `u = u0 + uv.x·du`, `v = v0 + uv.y·dv`.
* The axis pairing is proven by the load-time adjustment, which divides the **even** slots by the
  atlas *width* and the **odd** slots by its *height*:
  `crops.x += 1/w; crops.y += 1/h; crops.z -= 2/w; crops.w -= 2/h`
  (`FillParticleStructuredBuffers`, `141d97a5x`-region, `fVar32 = 1/(uint)(*(uint*)(tex+0xac)&0xffff)`,
  `fVar27 = 1/(uint)(*(uint*)(tex+0xac)>>0x10)`).
  Only `(slot0, slot2) = (u0, du)` and `(slot1, slot3) = (v0, dv)` makes that pairing meaningful.
**VERIFIED**: therefore `u0 = <x>`, `v0 = <y>`, `du = <z>`, `dv = <w>` of the `cropUVWH` group — the
group is `UVWH` written into the float4's `xyzw` components. For `waterfall_falling_white.rdp`
`<x>0.879883 <y>0.253906 <z>0.113281 <w>0.117188` → u 0.880…0.993, v 0.254…0.371 of the atlas.
* The inset applies when the material has **no movie texture** (`record+0x18 == 0` and the movie
  speed `record+0x30 == −1.0`) and the atlas texture exists (`FUN_141ede090` sets
  `record+0x11 = 0` in the movie branch). **VERIFIED** for the condition; the exact "movie vs static"
  record semantics are INFERRED from `FUN_141ede090`'s two branches
  (`param_3+0x18` → `record[3]` movie texture, else `param_3+0x78` → `record[7]` static texture).
* A movie particle instead uses `crops` as `(speedFactor, movieFrameCount, −hasMotionTex,
  −motionMultiplier)` (`functions_particle.fxh:80-99`) — a *different* meaning for the same float4.
  **VERIFIED** (shader source).

### 5.4 The movie form — the CPU fill, settled 2026-11-14

A material whose `MovieFPS` is present is a **movie particle**: it samples an animated filmstrip
(`MovieTexPath`) instead of an atlas cell, and `crops` stops being a UV rectangle. The fill is in
`FUN_141d985a0` (`FillParticleStructuredBuffers`)'s per-material loop, and every operand is a field
whose producer is the material record `FUN_14f9c75a0` writes:

```
fVar27 = record[+0x30]                       // movie speed: -1.0 when the .rdp has no <MovieFPS>
if (fVar27 == -1.0) {                        // atlas material
    crops = record[+0x00..0x10]              // cropUVWH
    if (record[+0x18] == 0 && atlas != 0)    // no movie texture, atlas present
        crops += (+1/w, +1/h, -2/w, -2/h)    // the one-texel inset of §5.3
} else {                                     // movie material
    tex    = record[+0x38]
    aspect = (uint)*(ushort*)(tex+0xac) / (uint)*(ushort*)(tex+0xae)   // width / height, integer
    crops  = ( fVar27 / aspect, aspect, record[+0x48] ? -1 : 0, -max(0, record[+0x34]) )
}
```

**VERIFIED** at instruction level (crop loop of `FUN_141d985a0`, `ghproj_water_fall`): the two texture
dwords at `+0xac/+0xae` are the width/height pair the inset already uses, the division is integer
(`CVTTSS2SI`-free: both operands are zero-extended `ushort`s), `+0x48` is the motion texture and
`+0x34` the Houdini motion multiplier. `FUN_14f9c75a0` leaves `+0x34` and `+0x48` zero for the movie
branch, and **no shipped waterfall `.rdp` carries a motion key at all** (the exe's material attribute
table has only `MovieFPS` at `0x14520e120` and `MovieTexPath` at `0x14520e0c0`), so
`crops.z = 0` and `crops.w = 0` for every waterfall movie material.

Consequences a port must reproduce:

* `movieFrameCount = floor(filmstripWidth / filmstripHeight)` — the frames are square. The shipped
  filmstrips confirm it: `effects_particle_water_02_anim_0.dds` is 3328×256 = **13** frames and
  `effects_particle_water_05_anim_0.dds` is 9728×256 = **38** frames (both BC7, 9 mips, read from the
  DDS headers).
* `movieSpeed = MovieFPS / movieFrameCount`. **All six shipped waterfall documents declare
  `MovieFPS 0`**, and 0 is the engine's "play the movie during the particle's life exactly once"
  (`particle.fx:280-297`), so the frame is chosen from the particle's own age:
  `currentFrameAge = (ParticleAge·FrameCount − born) mod FrameCount` (`functions_particle.fxh:282-308`,
  `born`/`lifespan` from the born row of §3.1), `movieAge = currentFrameAge/lifespan`, then
  `ScaleAgeToForbidWrapping` (`:493-505`).
* The texture coordinates are built in the **vertex** shader (`particle.fx:314-345`): half a texel into
  the frame, the quad spans `(tile − texel)`, and `TexCoord.z` carries the sub-frame lerp factor which
  the pixel shader uses to blend the frame and its right-hand neighbour in premultiplied alpha
  (`functions_particle.fxh:103-183`).
* Detection is `all(crops.zw <= 0)` (`functions_particle.fxh:80-99`). A static crop has `dv > 0`, so
  the two forms never collide; an identity crop `(1,0,0,1)` is *not* a movie (its `w` is 1).


## 6. Question 5 — the draw

### 6.1 Technique selection: `particle.fx`, variant per draw mode

`FUN_141cb6f40` builds a define list and calls
`FindTechniqueSetByName(engine, &this->techniqueSet[mode + 0x12], "data/shaders/fx/particle.fx",
&defines, …)` (`0x141cb756b`: `FUN_140051850(&name, &UNK_1451eb420)` = the `particle.fx` path,
immediately followed by `FindTechniqueSetByName`). **VERIFIED** (both calls adjacent, string
`0x1451eb420`).

The define set is chosen from `mode` (the 3rd argument, 0…6) and the stream/material flags:

| condition (2nd/3rd arg of the `FUN_141cf…` push) | define pushed |
|---|---|
| any material with `+0x58 == 1` and ViewAligned (`+0x11`), or `mode == 0` | `PARTICLE_ADDITIVE` (`0x1451eb2c0`) |
| `P.SelfOcclusion` (`P+0x41`) and not additive and `mode ∉ {3,6}` | `PARTICLE_ENABLE_SELF_OCCLUSION` (`0x1451eb308`) |
| `cfg.ReceiveShadows` (`+0xd0`) and not additive and `mode ∉ {3,6}` | `PARTICLE_USE_SHADOWMAP` (`0x1451eb368`) |
| `mode == 3` | `PARTICLE_REFRACTIVE` (`0x1451eb3a8`) |
| `P.Lighting` (`P+0x40`) and not additive and `mode != 3` | `PARTICLE_ENABLE_LIGHTING` (`0x1451eb338`) |
| `mode == 2` | `PARTICLE_MESH_PARTICLE` (`0x1451eb390`) |
| `mode == 4` / `5` / `6` | `PARTICLE_MARCHING_VOLUME_LINE` / `PARTICLE_STATIC_VOLUME_LINE` / `PARTICLE_WAVE_PARTICLE` (`0x1451eb400/3d0/458`) |

**VERIFIED** for the define strings and the flags read; the `mode`→meaning naming
(0 additive, 1 alpha, …) is **INFERRED** from the defines each value selects.

### 6.2 What a waterfall gets

Shipped data (`waterfall_*.rdp`, 10 files in `data/graphics/effects/particles/water/waterfall/`,
all 20 in the install):

```
Additive = 0 for every material in all 10 files      (VA = ViewAligned = 1 in all)
Lighting = 1 in 6 of 10, 0 in 4 ;  SelfOcclusion = 1 in 4 of 10 ;  DoSort = 0 in 10/10 ; Looped = 1
```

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
`Topology = TriList`, `VertexLayout = P2f` (a 2-float corner quad). **VERIFIED** (shipped shader).

### 6.3 The pass, and its place in the pass list

`FUN_141c389b0` (515 instructions) is the pass **registration**: a straight run of
`FUN_141c3d9f0(passList, listIndex, ioId, callback, "Name")` calls (names `0x1451e3xxx`).
`"Particles After Transparent"` is registered at `0x141c390e9`
(`FUN_141c3d9f0(param_1, 6, 10, &UNK_141c39790, UNK_1451e3c30)`) — **VERIFIED**.

Its neighbours in the same list, in registration order (`0x141c39700`-region, list index 6):
`Transparent Physics` → `Transparent Light Volumes` → **`Bind ReadOnly Depth`** →
`Render Water Effects` → `Transparent Environment` → **`Particles After Transparent`** →
`Unbind ReadOnly Depth` → `Ghost Transparent` → `Misc (Arrows etc.)` → `Transparent Debug` →
`Transparent Physics`(0x12) → `BorderLine` → `Undiscovered` → `CloudLayer, Rain & Snow etc.` →
`Light Lens-Flares`. **OBSERVED** (names resolved from `inventory/strings.tsv`); that the 3rd
argument is an IO/definition id and *not* an ordering key is INFERRED (it repeats — `0xc` twice —
so a sort by it cannot be the order; "Bind ReadOnly Depth" brackets the particle pass in
registration order, which is exactly what soft particles need).

`EarlyPass 0` in every waterfall emitter means they are **not** in the `Early Particles` pass
(`0x1451e40a0`, list 5) — **VERIFIED** for the value, INFERRED for the mapping.

### 6.4 Frame evidence for the draw

| fact | value | evidence |
|---|---|---|
| draw call | `DrawIndexedInstanced(indices = 6, instances = ParticleCount)` | all 487 particle draws in `anno1800_frame100367.rdc.draws.jsonl` |
| colour target | `2D Render Target 616` = 3840×2160 `R16G16B16A16_FLOAT`, `Texture2DMS` (MSAA, the capture's 2×) | `resources.json` |
| depth target | `2D Depth Target 617` = 3840×2160 `D32S8_TYPELESS` bound as `cReadOnlyDepthBuffer` | same |
| vertex resources | `cParticleBornTex`, `cParticleColorTex`, `cParticlePositionTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleMovieTex`, `cbParticleOffsets`, `cbParticleNonEmitterBound`, `cbParticleSortingIndices`, `cParticlePerConfig`, `cParticlePerConfigData`, `cParticlePerDrawCall` | event 19400 |
| pixel resources | `cParticleMaterialTex` (**1024×1024 BC3** atlas) or `cParticleMovieTex` (**9728×256 BC7**, 9 mips), `cReadOnlyDepthBuffer`, `cShadowMap`, `cShadowInformation` | events 19409 / 19400 |
| atlas vs filmstrip | the two forms ship: physical streams name `effects_particle_atlas_01.psd` (→ 1024² BC3); `data/graphics/effects/animated/waterfall_01.rdm` + `waterfall_diff_0…4.dds` is the movie form, and a draw with `cParticleMaterialTex = ResourceId::0` but a real `cParticleMovieTex` proves the movie branch is what `waterfall_01.rdm` uses | `find *waterfall*`, draws 19400 vs 19409 |

`cShadowMap`/`cShadowInformation` in the pixel stage are consistent with
`PARTICLE_USE_SHADOWMAP` (cfg `ReceiveShadows 1`). `cParticleNonEmitterBound` is bound in the vertex
stage although `IsEmitterBound 1`; whether the shader takes that branch is decided at runtime by
`ParticleFlags` bit 1 (`functions_particle.fxh:10-14`) — see §9.

## 7. Question 6 — exe vs `maindata`: what the code reads

| `.rdp` field | engine | our reader (`WaterfallEffect.cs`) | verdict |
|---|---|---|---|
| `FrameCount` | read `P+4`, used as texture width, span modulus, `PARTICLE_MAX_FRAME_COUNT ≤ 256` | read | **agree** |
| `FrameTime` | read `P+8`, **ms**, divides the loop | read, unit UNKNOWN | **unit now known: ms** |
| `MaxScale` | read `P+0x10` → `ParticlePerInstanceScaleMax`, **multiplies the scale texel** | read, not multiplied | **meaning now known** |
| `Looped` | `P+0xc` → age wrap + per-instance desync | read | agree |
| `SelfOcclusion` | `P+0x41` → `PARTICLE_ENABLE_SELF_OCCLUSION` | read | agree |
| `Lighting` | `P+0x40` → `PARTICLE_ENABLE_LIGHTING` | read | agree |
| `DoSort` | `P+0xd` → `ParticleFlags` bit 2 → `cSortedParticleIndices` | read | agree |
| `Invincible` | `P+0xe` (no consumer found) | read | **no consumer** (UNKNOWN) |
| `MaxSH` | `P+0x44`, 4 floats, no consumer found | UNKNOWN | **still UNKNOWN** |
| `Center`/`Extents` | `P+0x14`/`P+0x20` → cbuffer, `pos = Center + (2v−1)·Extents` | same rule | **agree, exact** |
| `TexturePath` | material texture via `FUN_141ebc9f0` | read | agree |
| `Materials/Material/ViewAligned` | `record+0x10` → `ParticleMaterialParams.x` | read | agree |
| `…/ColorBoost` | `record+0x54` = **`pow(byte·0.07, 2.1) + 1`** | read as int | **formula now known** (`FUN_141ede090`, `PowFloat32`, constant `0x400ccccd` = 2.1); shipped value 0 → factor 1.0 |
| `…/Additive` | `record+0x58` → `PARTICLE_ADDITIVE` + sbParticleAdditive | read | agree |
| `…/LineType`,`LineLength`,`LineTiling` | `record+0x5c` = `LineLength·0.0625` when additive, `+0x60` = tiling → volume-line defines | read | **partly**: the stepsize is `LineLength/16`, and these only matter for `mode 4/5` |
| `…/cropUVWH` | `(u0,v0,du,dv)` = `(x,y,z,w)` + one-texel inset | UNKNOWN order | **now known** |
| `…/MovieFPS`, `MovieTexPath` | movie branch: `crops` reinterpreted as `(speed, frames, −hasMotion, −mult)` | read | **meaning now known** |
| `…/Refractive`, `WaveParticle` | mode 3 / mode 6 defines | read | agree (mode by name) |
| `P_Starts`/`P_Ends` | lifetime = `((end−start) mod FrameCount)+1`, row fill + span test | same | **agree** |
| `P_Materials` | → `scaleTex.w = material/256`, `bornTex.r` | same | agree |
| `TotalTickCount` | stream length check (`n×6`, `n×3`, `n×3`, `n×4`) | same | **agree** |
| `T_Positions` | `raw/32767·0.5+0.5` → `R10G10B10A2` | `raw/32767` | **agree** (but the GPU precision is 10 bit) |
| `T_Rotations` | 3 half-angles → quaternion → RGBA8 (§4) | UNKNOWN | **now known** |
| `T_Scales` | `/255 · MaxScale`, `w` = material | `/255`, unmultiplied | **now known** |
| `T_Colors` | RGBA8, written 0 outside the life | same | agree |
| `T_Occlusion` | **never read** (string absent from the exe) | parsed, UNKNOWN | **class 1: no consumer** |

`.cfg` side, for completeness: the `PARTICLE` reader `FUN_141cb6070` reads `Name`(+0x48), `FileName`
(+0x68), `TimeScale`(+0xcc), `WindImpact`(+0xdc), `ReceiveShadows`(+0xd0), `SoftParticlesEnabled`
(+0xd1), `EarlyPass`(+0xd2), `IsEmitterBound`(+0xd3), `UseDepthBias`(+0xd4),
**`UseVeryHighDepthBias`(+0xd5)**, `AdaptTerrainHeight`(+0xd6), `DelayFadeOut`(+0xd7),
`AlwaysVisible`(+0xd8), `DarkenAtNight`(+0xd9), `Color`(+0xe0), `Alpha`(+0xec), `TextureAtlas`
(+0xf0), plus the two transformers (`ORIENTATION_TRANSFORM` +0x18, `DAYNIGHT_TRANSFORM` +0x30).
**VERIFIED** (one `Read*Property` per key, addresses as listed). The one key our reader misses is
**`UseVeryHighDepthBias`** → `ParticleFlags` bit 6 → the 18-unit depth bias in `particle.fx:218`.

## 8. Port plan — the exact inputs a renderer needs

Nothing here may be typed in; every item names where it comes from. `M` = mandatory for a first
correct frame, `O` = optional (visual).

| # | input | source | class |
|---|---|---|---|
| 1 | `FrameCount`, `FrameTime` (ms), `Looped`, `MaxScale`, `Center`, `Extents`, `SelfOcclusion`, `Lighting`, `DoSort` | the `.rdp` (already in `WaterfallParticleSystem`) | **M** |
| 2 | per particle `start`, `end`, `material`, lifetime `((end−start) mod FrameCount)+1` | same | **M** |
| 3 | the 4 `T_` tracks, raw | same | **M** |
| 4 | 5 textures of `width = FrameCount`, `height = ParticleCount`, built with the §3.7 loop (pos `R10G10B10A2`, rot/scale/colour `R8G8B8A8`, point+linear-wrap sampling) or the equivalent direct track lookup `k = (c − start) mod FrameCount` | derive from 3 | **M** |
| 5 | born table `(start frame/255, stagger/255, lifetime/255, 1)`; `stagger = j/N` where `N` = particles born on that frame and `j` their order | derive from 2 (`FUN_141ede840`, §3.1) | **M** for exact parity, **O** visually |
| 6 | `cfg.TimeScale` per emitter, `cfg.Color`/`Alpha`, `cfg.IsEmitterBound`, `ReceiveShadows`, `UseDepthBias`, `UseVeryHighDepthBias`, `SoftParticlesEnabled`, `DarkenAtNight`, `EarlyPass`, `AdaptTerrainHeight`, `AlwaysVisible`, `DelayFadeOut`, `TextureAtlas`, and `ORIENTATION_TRANSFORM` `Position`/`Rotation`/`Scale`, `DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice` | the `.cfg` (already in `WaterfallEmitter`, **except `UseVeryHighDepthBias` — add it**) | **M** |
| 7 | the effect clock: `age = (now_ms − startTick)/loop`, `loop = FrameCount·FrameTime·TimeScale·timeScaleMul`, `+ ((seed%37)/37)` when Looped, `frac()` | the engine rule of §3.4 — the viewer's own clock is the engine's role here | **M** |
| 8 | per material: `(u0,v0,du,dv)` from `cropUVWH` = `(x,y,z,w)`, one-texel inset with the atlas size, `ColorBoost = pow(byte·0.07, 2.1)+1`, `ViewAligned`, `Additive` | the `.rdp` (mapping now known, §5.3/§7) | **M** |
| 9 | the atlas `effects_particle_atlas_01.psd` → the existing `TexturePath`/`MovieTexPath` resolver (1024² BC3 in the frame) | existing texture path | **M** |
| 10 | technique: quad (`P2f`, 6 indices, `ParticleCount` instances), `positionOffsetPreOS = (x, 0, y)`, `uv = (0.5,0.5) + (x,−y)`, view-aligned when `ViewAligned` | `particle.fx:737-784` | **M** |
| 11 | quotient `RotateWithQuaternion` + the 3-quarter quaternion decode (§4) | formula in §4.2 | **M** for orientation; **O** for a flat sheet (a sheet is a quad; rotation is what tilts the spray) |
| 12 | blend: `ZEnable`, `CullMode NONE`, `ZWrite FALSE`, standard alpha (or additive) | `particle.fx:1103-1175` | **M** |
| 13 | soft-particle fade from the depth buffer; shadow-map multiply; night darkening (`1 − cDayNight.y·0.65·DarkenAtNight`) | `particle.fx:896-926`, `functions_particle.fxh:655-696` | **O** |
| 14 | scattering extinction/inscattering | `ComputeScattering`, `particle.fx:257-259` | **O** (existing atmosphere path) |
| 15 | `T_Occlusion` | — | **do not use** (no consumer in the engine) |
| 16 | `MaxSH` | — | **UNKNOWN**, do not invent |

**Implemented 2026-11-13: the texture half.** `src\IslandEditor.Viewer\Water\WaterfallTextures.cs`
builds the five textures from a parsed document, exactly as §3.1-3.7 specifies — width `FrameCount`,
height `ParticleCount`, column = frame, the `(c - start) mod FrameCount` sample, colour and scale zeroed
outside the life, the born row `(material, j/N, lifetime, 255)`, and the half-angle quaternion with the
hemisphere flip. One labelled deviation: positions are `R16G16B16A16_FLOAT` instead of
`R10G10B10A2_UNORM` (same 0..1 value, more precision; the shader's `texel*2-1` decode is unchanged).
Four tests in `tests\IslandEditor.Tests\WaterfallTexturesTests.cs` pin the sizes, the track round-trip,
the out-of-life zeroing and the identity/one-turn quaternion.

**Also implemented: the island resolution.** `src\IslandEditor.Viewer\Water\WaterfallScene.cs` does the
population audit's GUID → `assets.xml` → `.cfg` → `.rdp` walk for one island, applies the placement
(`Position`/`Direction`/`Scale`) and the emitter's `Offset`/`Rotation`/`TransformScale`/`Colour`/
`Alpha`/`TimeScale`, and shares one texture set per distinct `.rdp`. Measured on `colony01_c_01`:

```
waterfalls 744 particle stream(s) over 3 effect(s) and 6 distinct .rdp, 48,394 particle(s),
           714 KiB of baked textures (one set per .rdp)
```

and the run prints `RO-WATERFALL waterfall.clock` for the one viewer rule it applies (see below).

**Also implemented: the draw.** `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl` record one
`DrawInstanced(6, ParticleCount)` per emitter, no vertex buffer, into the scene colour with the depth
test on and depth write off (alpha blend, `Additive 0`), after the water and the transparent props.
Measured with `ISLAND_NO_WATERFALLS=1` as the A/B: on `colony01_c_01` at `--target 314,8,404
--distance 25` the pass changes **3,919 pixels** (0.86 % of the frame, one waterfall-shaped cell at
39 %), where the frame without it is unchanged.

**Implemented 2026-11-14: the movie form (§5.4), and two reporting defects it exposed.**

*Four of the six shipped waterfall streams are movie particles and were silently dropped.*
`waterfall_falling_white_bottom`, `waterfall_falling_white_bottom_new`, `waterfall_hit_bottom_new`
and `waterfall_hit_bottom_new_02` declare no `<TexturePath>`; their single material names
`MovieTexPath` + `MovieFPS` instead. The pass matched on `TexturePath`/cfg `TextureAtlas` only, so all
four fell into one deduplicated `NOT FOUND (no TextureAtlas)` line and no draw. They are now classified
from the shipped materials (`MovieFPS` present = movie, §5.4), resolved through the same
`.psd → <stem>_0.dds` path, uploaded as the filmstrip (`t5`), filled into `t6` as
`(MovieFPS/frames, frames, 0, 0)`, and drawn with the VS frame selection and the PS two-frame blend of
§5.4. On `campaign_moderate_player01_01` (27 placed objects, 4 effects, 69 emitters, 6 distinct `.rdp`)
the draw count goes from **25 of 69** to **69 of 69** (`2 atlas + 4 filmstrip` texture sets, 5,830
particles). A/B on the same build at 1280x720, `--scene-time 100`:

```
frame MD5  before (movie streams skipped)  1ADAC74FE8313B7BCF201AC97CC42496
frame MD5  after                         53CB2A5BDBDB92E8D8D76CF376C3BF37   (71 pixels differ)
close-up --target 148,6,128 --distance 30:  atlas streams 71,672 px, movie streams 19,295 px
```

`ISLAND_NO_WATERFALL_MOVIES=1` reproduces the pre-change frame exactly (it skips a movie stream before
any upload, which is what the pass did before the branch existed).

*The draw line overstated the pass.* It printed `scene.Emitters.Count` as the instance-draw count, so
an island whose streams did not resolve still claimed every emitter drew (69 when 25 did). It now
prints the pass's own count and the atlas/filmstrip split, and the 1-D born row was corrected to the
start frame (§3.1) — the movie frame needs it, and the old row put the material index there.

Two reporting notes: the placement report's `RO-WATER water.waterfalls` line in `PropModels.cs` still
says "the viewer binds no particle/effect pass, so the falls are not drawn"; that sentence predates the
pass and the run now prints the truth next to it (`Log.Info water.waterfalls.draw`, one line with the
draw/stream/effect counts). It is corrected in `PropModels.cs` by that file's owner.
`NF-WATERFALL waterfall.texture` now names the stream and the reason instead of a bare
`(no TextureAtlas)`, so a stream that cannot resolve is identifiable in one line.

Three defects the first frames exposed, all fixed: the root signature had the sampler and the SRV table
visible to the pixel stage only while the vertex shader samples the tracks (the PSO then failed with
`E_INVALIDARG` and the viewer fell back to the software rasteriser); the billboard used
`offsetOS.y` where the quad's second axis is `offsetOS.z` (it collapsed to a line); and a degenerate
particle was written with `w = 0`, which divides by zero and can cover the frame.

**What is still approximate, in order of visual weight:** the age is the scene clock (no spawn event),
the per-instance desync is a stable function of the placement (the engine uses a pointer hash), and the
atlas-crop semantics (`cropUVWH` as `(u0,v0,du,dv)` with the one-texel inset) are applied but not
compared against a captured sprite. `ISLAND_WATERFALL_NODEPTH=1` is the diagnostic that separates a
depth rejection from a missing draw.

**Depth bias: implemented, and the shipped data says "off".** `particle.fx:215-226` does not use a
rasteriser bias: it moves the vertex 1 world unit toward `cCamPosition` (18 units with
`UseVeryHighDepthBias`) and re-projects only z. The viewer now reads both keys
(`WaterfallEffect` → `WaterfallEmitter.UseDepthBias`/`UseVeryHighDepthBias` → `emitterFlags.z/.w`) and
applies that formula in `WaterfallVS`. It draws nothing differently on real data because **all six
shipped waterfall `.cfg` documents declare `UseDepthBias 0`** and none declares
`UseVeryHighDepthBias`, which the run prints per island:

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
are uploaded per stream as a 1 x N `R32G32B32A32_FLOAT` row (t6) and loaded by the particle's own
material index; the earlier "first particle's material" shortcut was wrong for exactly that document.
The measured cells: `waterfall_falling_white_new` = (0.88, 0.254, 0.113, 0.117) for all four
materials, `waterfall_bottom_vapor` = (0, 0.126, 0.123, 0.123).

A structured buffer does **not** work here and the reason is worth recording: the descriptor was
created with `StructureByteStride = 16` on a resource the engine created without a stride, and every
read returned zero (the draw discarded everything) even though the same descriptor path works for
textures. Passing 16 as the buffer's *Alignment* instead returns `E_INVALIDARG` (a D3D12 buffer may
only be 0 or 64 KiB aligned). A `Texture2D.Load(int3(materialIndex, 0, 0))` needs no such contract and
is what the pass uses.

Two porting traps that the data alone would hide:
* the **row is filled for every column**, not only the alive span, and the sample index wraps
  (`(c − start) mod FrameCount`). A naive implementation that writes only the alive span and lets
  wrap-sampling read `0` columns will show the sheet popping in.
* the phase is **sub-frame interpolated**: the shader linear-filters the column axis, and the
  quaternion hemisphere flip exists for exactly that reason.

## 9. UNKNOWN (with the scans that were run)

1. **`MaxSH` consumer.** `P+0x44` is written by the reader (`ReadVectorProperty`) and copied in the
   binary arm; no load of `P+0x44` exists in `FillParticleStructuredBuffers`
   (`0x141d985a0..0x141d996e2`, all 954 instructions decompiled and grepped for `0x44`), in the five
   texture builders, or in `constants_particle.fxh` / `particle.fx`. Scanned: those bodies + the whole
   shipped particle shader source. Not a proof of absence outside the particle renderer.
2. **`Invincible` consumer.** Read to `P+0xe`; not read by `FillParticleStructuredBuffers`, the
   texture builders or `FUN_141cb6f40` (the define selector). Scanned: same set. It is most likely a
   *game-side* flag (culling/LOD), not a render flag.
3. **The position stream's out-of-life columns.** The colour stream provably writes 0 and the scale
   stream the zero vector for those columns; the position builder's control flow
   (`0x141edb5c0..0x141edb690`) has two nested range tests and the decompiler's arm structure did not
   resolve to a single store site. Invisible in the output (alpha is 0 → `clip`), but a pixel-exact
   port must decide it. The colour/scale halves are VERIFIED.
4. **Which of the four per-pass instance lists** (`FUN_141d96c80` passes `param_4 = 3, 2, 1, 0` to
   `FillParticleStructuredBuffers`) is drawn by `Particles After Transparent` vs `Early Particles`
   vs the reflection pass. `ParticleFlags` bit 4 (`UseSoftParticles`) is only set for the `3` list
   and only when `cfg.SoftParticlesEnabled` is set (VERIFIED), and the capture's particle draws bind
   `cReadOnlyDepthBuffer`, so list 3 is almost certainly the after-transparent one — **INFERRED**.
5. **`IsEmitterBound` runtime branch.** The frame binds `cbParticleNonEmitterBound` for every particle
   draw while `waterfall_01.cfg` says `IsEmitterBound 1`; `ParticleFlags` bit 1 selects the branch at
   runtime (`functions_particle.fxh:10-14`, fill at `0x141d994xx`), and I did not read the constant.
6. **`LineType`/`LineLength`/`LineTiling` meaning** beyond "volume-line mode 4/5": the waterfall
   documents set `LineType 1`, `LineLength 0.88`, `LineTiling 3` while the capture draws *quads*, so
   `LineType 1` does not by itself select a line technique. `record+0x5c = LineLength·0.0625` is
   VERIFIED (`FUN_141ede090`), the mode selection is not.
7. **`_01_darker`/`animated` variants**: the `data/graphics/effects/animated/waterfall_01.rdm`
   movie-particle path (`MovieFPS`, the 9728×256 BC7 filmstrip) is only named here; its frame-index
   rule (`movieAge` from `cTimer.x·speed` + `particleID·0.27`) is read from the shipped shader
   (`particle.fx:271-346`) but not traced through the C++.
8. **The `.rdm` binary header layout.** `FUN_141edac80`'s binary arm reads `puVar3[1..3]` as
   `FrameCount`/`FrameTime`/`MaxScale` and `puVar3[4..7]`/`[8..10]`/`[0xb..0xd]` as
   `MaxSH`/`Center`/`Extents`; the 1,748-byte `waterfall_01.rdm` starts with a document directory
   (`52 44 4D 01 | 14 00 00 00 | 00 … 04 00 00 00 | 1C …`), so the header is *somewhere* in the
   parsed document and I did not locate it in the bytes. Not needed for `.rdp`.

## 10. Evidence index

| address | what |
|---|---|
| `0x141edac80` | `.rdp`/`.rdm` reader: header fields, `RDM` magic, dispatch to the 3 stage readers |
| `0x141edc370` | atlas texture + material records (`TexturePath`, `cropUVWH`, `Additive`, …) |
| `0x141ede250` | `ParticleCount` + `P_Starts`/`P_Ends`/`P_Materials` → per-particle 6-byte records |
| `0x141edb0f0` | `T_*` stream lookup + the 5 texture creations, sizes `FrameCount × ParticleCount` |
| `0x141edb4b0` | position texture (`1/32767`, `·0.5+0.5`, column = frame) |
| `0x141edba50` | rotation texture (half-angles `byte·π/255`, quaternion, hemisphere flip) |
| `0x141edbe70` | scale texture (`/255`, `w = material/256`) |
| `0x141edc110` | colour texture (`0` outside the life) |
| `0x141ede840` | born texture (`Texture1D`, `(start frame, stagger, lifetime, 1)`, §3.1) |
| `0x141ede090` | material record constructor (thunk to `0x14f9c75a0`): `ColorBoost = pow(b·0.07, 2.1)+1`, the movie/static texture trio, the `record+0x30` movie-speed sentinel `-1.0` |
| `0x141d985a0` | `FillParticleStructuredBuffers`: the per-material `crops` fill of §5.4 (`-1.0` sentinel, `width / height`, `-hasMotion`, `-multiplier`) and the atlas one-texel inset |
| `0x141e80df0` / `0x141e80f90` | loader: archive bytes → `FUN_141edac80`, loaded/failed flags |
| `0x141eda5e0` | mesh-particle VB/IB (`ParticleMeshVB/IB`), only for `PARTICLE_MESH_PARTICLE` |
| `0x141cb48f0` | the age formula (FrameCount · FrameTime · TimeScale · mul, +1/37 desync, wrap) |
| `0x141cb49d0` | per-instance update: writes `instance+0x58` = age, calls `141cb52f0`; 1200/1500 ms fades |
| `0x141cb52f0` | age → emitter-history index `frac(age)·FrameCount` |
| `0x141cb6070` | `.cfg` `PARTICLE` reader (17 keys + 2 transformers) |
| `0x141cb6f40` | define selection and `FindTechniqueSetByName(… "data/shaders/fx/particle.fx")` |
| `0x141d96c80` | particle renderer prepare: 4 instance lists → `FillParticleStructuredBuffers` |
| `0x141d985a0` | `FillParticleStructuredBuffers`: cbuffer 0x130 stride, `MaxScale` at `+0x120` |
| `0x141c389b0` | render-pass registration; `Particles After Transparent` at `0x141c390e9` |
| `0x141cef030` | `ReadVectorProperty`: components by name `x,y,z,w` (`0x1450509b8/bc/…/a00/9fc`) |
| `0x14550d434` | `1/32767` (position divisor) |
| `0x14550dc44` / `0x14550de68` / `0x14550d700` / `0x14550e1b0` | `2π` / `255` / `0.5` / `−1` (rotation) |
| `0x400ccccd` | the `ColorBoost` exponent, 2.1 |
| shipped | `data/shaders/fx/particle.fx`, `include/functions_particle.fxh`, `include/constants_particle.fxh`, `include/functions.fxh` (`RotateWithQuaternion`) |
| frame | `anno1800_frame100367.rdc.{draws,resources}.jsonl/json` — 487 particle draws, sizes and formats |
