# The families the viewer does not decode — byte layout, engine reader, and the consumer each needs

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

**2026-11-10.** Companion to `docs/anno1800/audit/ARCHIVE-SCAN-2026-11-07.md` (442,067 records, 121
families, 15 READ / 105 NOT RENDER / 1 UNKNOWN). That scan classified families by *one sampled
file per family*. This document goes the other way: it reads **every shipped file of the five
families that carry visible content and have no consumer**, states the byte layout from those bytes,
finds the engine function that reads the same bytes, and names the viewer subsystem that would
consume it.

Nothing under `src/` was modified. Every number below was produced by the commands in §8.

| family | files | bytes | status today | what the bytes actually carry | §|
|---|---:|---:|---|---|---:|
| `.rdp` particle effect document | 307 | 54,715,740 | no reader, no pass | full particle simulation cache (per-tick position/rotation/scale/colour) + material list | 1 |
| `.brp` binary Prop document | 3,424 | 17,465,765 | **occlusion probes only** | SH probe grid; **606 also carry a low-poly mesh** | 2 |
| `.bfg` binary Config document | 7,885 | 317,830,958 | no consumer at all | probe grid + baked voxel GI + **5,133 low-poly meshes (92 % of the bytes)** | 3 |
| `.ifo` building info document | 10,206 | 48,972,924 | no consumer at all | bounding boxes (10,204 files), dummies (8,419), blocker lists (10,082), animation sequences | 4 |
| `.sp` | 1 | 409 | UNKNOWN | unidentified; **not** compressed, **not** referenced by the exe | 5 |

Three of the audit's claims about these families do not survive a population read (§6 lists all
five corrections). The biggest is `.bfg`, which the audit described as "probe documents, not
geometry" from two files of 73 B and 6,210 B. **5,133 of 7,885 `.bfg` carry a vertex buffer, an
index buffer, a material list and 16-bit texture names** — 317 MB of renderable distance geometry
that the viewer has never opened.

---

## 0. Populations, method, self-checks

| family | files | source | how read |
|---|---:|---|---|
| `.rdp` | 307 | `file.db` → `RdaFileSystem` | every file extracted (54,715,740 B, matches the census byte total exactly) |
| `.brp` | 3,424 | same index | parsed through `FileDbDocument` (the viewer's own reader) in one database open |
| `.bfg` | 7,885 | same index | same |
| `.ifo` | 10,206 | same index | every file dumped and tokenised (100 % start with `<Info>`) |
| `.sp` | 1 | same index | byte statistics + decompressor sweep |

Engine: `Anno1800.exe`, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`,
Ghidra project `ghproj_anim` (213,160 functions, listing holds no instructions → every `xref` below
is a PE byte scan, every `decomp` is live on demand). Image base `0x140000000`.

**Self-checks that passed:**

1. **Blob-length rule.** All 307 `.rdp` were tokenised independently: every one of the 2,184
   `CDATA[` blobs declares a `u32` equal to `payloadLength - 4` (`bad 0`), and no blob is
   unterminated. §1.1.
2. **Grid rule.** For all 3,424 `.brp` and all 7,885 `.bfg`, the number of `Data/None` voxel records
   equals `Dimensions.x · Dimensions.y · Dimensions.z` — **11,309/11,309**. §2.2, §3.2.
3. **Tick rule.** For all 307 `.rdp`, `T_Positions/T_Rotations/T_Scales/T_Colors` are exactly
   `6/3/3/4` bytes per `TotalTickCount`, with no file off by one byte. This is the same four size
   checks the engine performs before it accepts a document (§1.6), so the file rule and the code
   rule agree on the whole population.
4. **Vertex-stride rule.** `LowPolyData/Vertices` is `20 · n` bytes and every decoded vertex
   position falls inside that file's own `BoxMin..BoxMax` (382/382 on the checked file), with
   `Indices` max index `= n - 1`. §2.5.
5. **`.cfg` mirror.** The `.bfg` section lists repeat the `.cfg`'s `ConfigType` counts exactly for
   PARTICLE / LIGHT / SEQUENCE / PROPCONTAINER on both pairs checked (§3.3).

---

## 1. `.rdp` — particle effect document

### 1.1 Container

A `.rdp` is **text with embedded binary blobs**, not XML and not FileDB. The reader is a
purpose-built tokeniser: `<Tag>value</>` for scalars, and for arrays

```
"CDATA[" (6 bytes)  u32 little-endian n  n bytes  "]" (1 byte)  "</>" (2 bytes)  CRLF
```

The `u32` is the payload length in bytes (it counts only the bytes that follow it, not the field
itself) and not a record count — proven on all 2,184 blobs of the 307 files. The writer side is in the
exe at `FUN_14008dfe0` (`0x14008dfe0`), which emits the six-byte literal from `0x145050a04`
(`"CDATA["`), then the `u32` taken from `+0x18` of the attribute, then the payload from `+0x10`, then
the one byte at `0x14504d394` (`']'`); the element close `"</>"` is written by the tag writer. The
read arm of the same function (`*(char *)(param_1 + 0x48) != 0`) reads the four-byte length and then
that many bytes (`0x14008e010`–`0x14008e033`) — the mirror of the write.

Byte offsets of one concrete file, `data/graphics/effects/particles/fire_explosion/heavy_prod_bubbling_molten_small_stuff.rdp`
(1,969 B, `FrameCount 6`, `ParticleCount 15`, `TotalTickCount 69`):

| offset | bytes | content |
|---:|---:|---|
| 0 | 588 | text header + `<Materials>` block + `<P_Starts>` (all CRLF-terminated) |
| 588 | 6 | `CDATA[` |
| 594 | 4 | `1e 00 00 00` = 30 = 15 × 2 |
| 598 | 30 | `P_Starts`, u16 per particle |
| 628 | 4 | `]</>` |
| 632 | 2 | CRLF |
| 634 | 8 | `<P_Ends>` — no CRLF before `CDATA[` |
| 642 | 40 | `CDATA[` + u32 30 + 30 B + `]</>` + CRLF |
| … | | `P_Materials` (15 B payload), then `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors` |
| 1,967 | 2 | `\r\n` |

The file always ends `]</>\r\n`; there is no trailer, no checksum, no padding.

### 1.2 Header — order, types, and the engine field each lands in

The header is **ordered, not keyed**: the tokeniser walks elements in file order. Four order variants
exist in the population (`MaxSH` present in 35/307, `Invincible` absent in 3/307), which is what makes
an order-driven tokeniser sufficient and a key-driven one unsafe.

| # | element | type (file text) | runtime field | engine read |
|---:|---|---|---|---|
| 1 | `FrameCount` | decimal integer | `+0x04` u32 | `0x141edaef7 lea rdx,[0x14520e578]` → `FUN_1400903e0(doc,"FrameCount",&u32,0)` |
| 2 | `FrameTime` | decimal float | `+0x08` f32 | `FUN_141edac80` → `ReadFloatProperty(doc,0x1450c5910,+0x08)` |
| 3 | `Looped` | 0/1 | `+0x0c` bool | `ReadBoolProperty(doc,0x1451127e8,+0x0c,0)` |
| 4 | `ParticleCount` | decimal integer | count of particles | `0x141ede2aa lea rdx,[0x14520e130]` in `FUN_141ede250` |
| 5 | `SelfOcclusion` | 0/1 | `+0x41` bool | `ReadBoolProperty(doc,0x14520e4b0,+0x41,0)` |
| 6 | `Lighting` | 0/1 | `+0x40` bool | `ReadBoolProperty(doc,0x14515fb68,+0x40,0)` |
| 7 | `DoSort` | 0/1 | `+0x0d` bool | `ReadBoolProperty(doc,0x14520e4c0,+0x0d,0)` |
| 8 | `Invincible` | 0/1 | `+0x0e` bool | `ReadBoolProperty(doc,0x14520e4c8,+0x0e,0)` |
| 9a | `MaxSH` | 4 floats, **`w` first** then `x y z` | vector → `+0x44` | `ReadVectorProperty(doc,0x14520e078,+0x44)` — 35 files |
| 9b | `MaxScale` | decimal float | `+0x10` f32 | `ReadFloatProperty(doc,0x14520e4a0,+0x10)` — all 307 files |
| 10 | `MaxScale` (in the 9a variant) | as 9b | `+0x10` | the same element, read at the same point — 35 files carry both `MaxSH` and `MaxScale` |
| 11 | `Center` | `<x><y><z>` 3 floats | `+0x14,+0x18,+0x1c` | `ReadVectorProperty(doc,0x1451c1460,+0x14)` |
| 12 | `Extents` | `<x><y><z>` 3 floats | `+0x20,+0x24,+0x28` | `ReadVectorProperty(doc,0x1451129e0,+0x20)` |
| 13 | `TexturePath` *(optional)* | Windows path, `.psd` | — | 188 files |
| 14 | `NormalMapPath` *(optional)* | path | — | 3 files |
| 15 | `Materials` | block | material array | §1.3 |

All offsets are in the engine's runtime document object (`param_1` of `FUN_141edac80`); the file
itself is text, so "offset" there means "which field the value fills".

**Engine limit worth knowing before writing a reader:** `FUN_141edac80` accepts a document only when
`FrameCount <= 0x100` (`0x141edb004: CMP R8D,0x100`, guard jumps out to the failure path), i.e. 256
frames. The shipped maximum is **250**, so the whole population is inside the limit and a reader that
enforces it will not reject a shipped file.

### 1.3 `Materials` block

```
<Materials>
  <Material><ViewAligned>1</><Order>0</><ColorBoost>85</><Refractive>0</><WaveParticle>0</>
            <LineType>0</>[<LineTiling>…</>][<LineLength>…</>]
            [<MovieFPS>…</>][<MovieTexPath>…</>]
            [<cropUVWH><w>…</><x>…</><y>…</><z>…</></>]
            <Additive>0</></>
</Materials>
```

`cropUVWH` puts **`w` before `x y z`** — the same quirk as `MaxSH`; a reader that assumes `x y z w`
will mis-UV every atlas particle. Counts over the population: 470 `<Material>` blocks in 307 files
(1 material: 209 files, 2: 62, 3: 17, 4: 10, 5: 8, 6: 1); `cropUVWH` 323, `MovieTexPath` 147
(always with `MovieFPS` 147), `LineTiling` 30, `LineLength` 26, `TexturePath` 188, `NormalMapPath` 3,
`MaxSH`/`T_Occlusion` 35.

The runtime material record is 0x68 bytes per material (`FUN_141ede250` computes `material*0x68`),
and the per-particle material index is a single byte, so the format admits at most 256 materials
(INFERRED from the byte width — no engine check was found); the population maximum is 6.

### 1.4 The four per-tick arrays

`TotalTickCount` is the number of (particle, frame) entries stored, and each array is exactly
`TotalTickCount × k` bytes:

| element | bytes/tick | content | evidence |
|---|---:|---|---|
| `T_Positions` | **6** | 3 × u16, normalised position in the `Center ± Extents` box | `0x141edb1b2: CMP dword[RBX+0x18],EAX` with `EAX = TotalTickCount*6` |
| `T_Rotations` | **3** | 3 × u8 | `0x141edb1ff: CMP dword[RBX+0x18],R15D`, `R15D = TotalTickCount*3` (`0x141edb1d0: LEA R15D,[R14+R14*2]`) |
| `T_Scales` | **3** | 3 × u8 | `0x141edb23f: CMP dword[RBX+0x18],R15D` (same ×3) |
| `T_Colors` | **4** | 4 × u8 (white `ff ff ff 00` in the sample) | `0x141edb2b6: CMP dword[RBX+0x18],R14D` (×4) |
| `T_Occlusion` | **4** | 4 × u8, only in the 35 `MaxSH` files | measured 35/35 = 4 bytes/tick; no engine size check found |

and per particle, three arrays with a **fixed** size:

| element | bytes/particle | content |
|---|---:|---|
| `P_Starts` | **2** | u16 first frame the particle is alive |
| `P_Ends` | **2** | u16 last frame |
| `P_Materials` | **1** | u8 index into `Materials` |

The engine packs those three into one 6-byte record: `FUN_141ede250` writes `u16` at `+0`, `u16` at
`+2` and `byte` at `+4` of a `stride 6` element and computes the element count as
`(end - begin) / 6` (the divide-by-6 magic `0x2aaaaaaaaaaaaaab` is at `0x141edb371` in the sibling
function, and `FUN_141ede250` uses the same stride). So 6 = 2+2+1+1 padding, and the array the
renderer indexes is `(start, end, material[, pad])`.

**The array indexing rule is NOT established** (UNKNOWN). The obvious reading — concatenate each
particle's `[start..end]` span (wrapping at `FrameCount`) — gives 75 entries for the sample file
above, while the file declares `TotalTickCount = 69` and the engine allocates exactly 69. A reader
must therefore trust `TotalTickCount` and must not recompute it from the spans. What the engine
builds from it is visible at `0x141edb35e`: it takes the particle count from the 6-byte array
(`0x141edb371: MOV RAX,0x2aaaaaaaaaaaaaab / IMUL` = ÷6), reads `FrameCount` from the **u16** at
`+0x04` (`0x141edb39e: MOVZX EAX,word ptr [R14+0x4]`), packs `count << 16 | frameCount`
(`0x141edb3a3: SHL EDX,0x10` / `0x141edb3a6: OR EDX,EAX`) into a size word and allocates
`particleCount * FrameCount * 4` bytes — i.e. a **dense particle×frame texture**, while the file
arrays stay sparse. Reconciling the two is the one open question in this format.

### 1.5 Tag census (whole population, 307 files)

42 element names. Header: `FrameCount` 307, `FrameTime` 307, `Looped` 307, `ParticleCount` 307,
`SelfOcclusion` 307, `Lighting` 307, `DoSort` 307, `Invincible` 304, `MaxScale` 307, `MaxSH` 35,
`Center` 307, `Extents` 307, `TexturePath` 188, `NormalMapPath` 3, `Materials` 307, `Material` 470.
Material fields: `ViewAligned` 470, `Order` 470, `ColorBoost` 470, `Refractive` 470, `WaveParticle` 469,
`LineType` 470, `Additive` 470, `cropUVWH` 323, `MovieTexPath` 147, `MovieFPS` 147, `LineTiling` 30,
`LineLength` 26. Vector components: `x` 972, `y` 972, `z` 972, `w` 358. Arrays: the eight above.

### 1.6 What the engine does with it

`FUN_141edac80(this, buffer, length)` is the loader. It branches on **content, not extension**: after
`0x141edacc4: CMP R8,0x3` (length ≥ 3) it compares the first three bytes with `'R'`/`'D'`/`'M'`
(`0x141edacce: CMP byte[RDX],0x52`, `0x141edacd7: [RDX+1],0x44`, `0x141edace1: [RDX+2],0x4d`). If
they do not match it takes the text path (`FUN_14008a4e0` builds the document, the `+0x91` flag puts
it in read mode, `FUN_14008c420` parses), else the binary path (`FUN_1442872f0`, `FUN_144287460` on an
`RDM` container, first record at `+0xd8`). Then `FUN_141edc370` → `FUN_141ede250` (materials +
per-particle records) → `FUN_141edb0f0` (the tick arrays and the GPU upload).

That content branch explains a fact the extension scan alone would leave open: **the string `.rdp`
does not exist anywhere in `Anno1800.exe`** (§5 states the scan), because the engine never dispatches
on it. A `.rdp` is named from the `.cfg` that owns the effect — e.g.
`data/graphics/effects/animated/waterfall_01.cfg` carries three
`<Config><ConfigType>PARTICLE</ConfigType>…<FileName>data\graphics\effects\particles\water\waterfall_foam.rdp</FileName>`
entries — and then handed to this loader, which decides text-vs-`RDM` by looking at the bytes.

The same `.cfg` entries carry the **emitter instance**, which the `.rdp` does not contain:

```
<Config><ConfigType>PARTICLE</ConfigType>
  <Transformer><Config><ConfigType>ORIENTATION_TRANSFORM</ConfigType>
    <Position.x/y/z> <Rotation.x/y/z/w> <Scale></Config></Transformer>
  <Name>  <FileName>…waterfall_foam.rdp</FileName>
  <TimeScale>1.8</TimeScale>  <WindImpact>0</WindImpact>  <ReceiveShadows>1</ReceiveShadows>
  <SoftParticlesEnabled>1</SoftParticlesEnabled>  <EarlyPass>0</EarlyPass>
  <IsEmitterBound>1</IsEmitterBound>  <UseDepthBias>0</UseDepthBias>
  <Color><x>1.000000</x><y>1.000000</y><z>1.000000</z></Color>  <Alpha>1</Alpha>
  <TextureAtlas></TextureAtlas>
</Config>
```

so a particle pass needs the `.cfg` side as well as the `.rdp`: transform, time scale, wind, colour
tint, alpha, atlas and the `EarlyPass` / `SoftParticlesEnabled` / `IsEmitterBound` switches.

### 1.7 What it would take to render it

The shader half already ships as source and the viewer already compiles `.fx`:

| shipped file | what it gives |
|---|---|
| `data/shaders/fx/particle.fx` (45,993 B) | the technique |
| `data/shaders/include/constants_particle.fxh` | the bindings: `cParticlePositionTex`, `cParticleColorTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleBornTex` (Texture1D), `cbParticleOffsets`, and the structured buffers `cParticlePerConfig`, `cParticlePerConfigData`, `cParticlePerDrawCall` |
| `data/shaders/include/functions_particle.fxh` | the decode: position `mad(sample.xyz, 2, -1)` then `*= ParticleExtents` (`:597`, `:601`, `:605`), rotation `mad(sample,2,-1)` (`:618`), scale `sample.xyz * ParticlePerInstanceScaleMax` (`:641`), born/lifespan from `cParticleBornTex.r/.b` × 255 (`:292`–`:294`) |

So a particle pass needs no new shader work, only the data side:

1. `ObjectConfig` must expose the `<Particles>` list it currently only counts (it already recognises
   `ConfigType == PARTICLE`, `src/IslandEditor.Viewer/ObjectConfig.cs:71`), including the emitter
   fields quoted in §1.6.
2. A new `Assets/ParticleDocument.cs` reading §1.1–§1.4 and a `Passes/ParticlePass.cs` uploading
   `T_*` into the five textures (position `R16G16B16A16_UNORM`-class, colour 4×u8, rotation/scale
   3×u8) plus the per-particle `P_Starts/P_Ends/P_Materials` record array.
3. `ParticlePass` draws after the transparent pass (`"Particles After Transparent"`, `0x1451e3c30`)
   with the pass-state defines the engine lists at `0x1451eb2c0`–`0x1451eb458`
   (`PARTICLE_ADDITIVE`, `PARTICLE_ENABLE_SELF_OCCLUSION`, `PARTICLE_ENABLE_LIGHTING`,
   `PARTICLE_USE_SHADOWMAP`, `PARTICLE_MESH_PARTICLE`, `PARTICLE_REFRACTIVE`,
   `PARTICLE_STATIC_VOLUME_LINE`, `PARTICLE_MARCHING_VOLUME_LINE`, `PARTICLE_WAVE_PARTICLE`).

The viewer already prints the omission this fills: `Program.Viewer.cs:357` ("waterfalls are effect
objects … and no effect pass is bound").

---

## 2. `.brp` — binary Prop document

### 2.1 Container

Not a bespoke format: a **FileDB document** (the viewer's `FileDbDocument` already parses every one:
3,424/3,424, 0 errors). Versions across the population: v1 **27**, v2 **2,767**, v3 **630**;
sizes 129 B … 8,755,432 B.

Document skeleton — two sub-trees, and this is the whole vocabulary (9 node paths):

```
Prop
├── ProbeGrid                      3,424 files (100 %)
│   ├── Dimensions       int32×3   "nx, ny, nz"
│   ├── GridOriginRS     float×3   world-space corner
│   ├── VoxelSizeRS      float     1.0 in 3,424/3,424
│   └── Data
│       └── None  ×(nx·ny·nz)      one record per voxel
│           ├── Occlusion       float×4   3,282 files
│           ├── IrradianceRed   float×4      36 files
│           ├── IrradianceGreen float×4      36 files
│           ├── IrradianceBlue  float×4      36 files
│           └── SH              float×4       8 files   (all 8 are v1)
└── LowPolyData                    606 files (17.7 %)   → §2.5
```

### 2.2 The probe grid, proven on the population

| check | result |
|---|---|
| files with `Prop/ProbeGrid` | **3,424 / 3,424** |
| `Data/None` records == `Dimensions.x·y·z` | **3,424 / 3,424** |
| `VoxelSizeRS` value | **1.0** in all 3,424 |
| `GridOriginRS` present | 3,400 (24 v2 files omit it; all 27 v1 files carry it) |
| zero-volume grid (a dimension 0) | 109 files — legal, means "no probes" |
| payload per voxel | Occlusion-only 3,246; Occlusion+Irradiance RGB 36; `SH` only 8; empty 134 |

Worked example, `data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.brp` (1,372 B, v1):
`Dimensions` = `03 00 00 00 | 06 00 00 00 | 03 00 00 00` = 3 × 6 × 3 = 54, and the document holds
exactly 54 `Data/None` records, each a 16-byte `SH` = 4 floats
(`0x3eafe068, 0xbdd55e52, 0x3d5c2800, 0xbd12053f` = `0.3435, -0.1042, 0.0538, -0.0357`).
`GridOriginRS` = `(-1.1919, -1.5645, -1.4268)`, `VoxelSizeRS` = `1.0`.

### 2.3 What the engine does with it

`FUN_141e919c0` (`0x141e919c0`) builds a two-element extension list and hands it to a resolver:

```
puStack_28 = &UNK_145202a88   uStack_20 = 4     ; ".brp"
puStack_18 = &UNK_1451127f0   uStack_10 = 4     ; ".prp"
FUN_1400525b0(param_1, &puStack_18, &puStack_28, param_4, 1)
```

So the engine tries the **text `.prp` first and the binary `.brp` as the alternative** — the exact
fallback the archive audit described, now instruction-proven rather than inferred from the file
names. The same literal is referenced by `CreateTerrainMeshInstanceGroup` at `0x141e923c9`, and the
neighbouring `FUN_141e91a40` calls the `<Info>` reader `FUN_141dff700` at `0x141e91d2d` — so **one
object load = `.ifo` + (`.prp`|`.brp`) + `.rdm`**. (A third byte-scan hit at `0x152645385` is an
`mov r32,imm32` whose immediate happens to contain the four bytes; it is not a reference and is not
counted.)

The engine's per-voxel probe reader is `FUN_141f365f0` (`0x141f365f0`), which reads four 16-byte
attributes into a 64-byte record at `+0x00/+0x10/+0x20/+0x30` and names them from the image:

```
0x14520ffe0  Occlusion        0x14520fff0  IrradianceRed
0x14520ff50  IrradianceGreen  0x14520ff60  IrradianceBlue
```

with the UI labels next to them at `0x14520ff70` / `0x14520ffa0` — `"Occlusion Probe Texture"`,
`"Irradiance Red Probe Texture"` — which is what these become: **volume textures**.

### 2.4 What the viewer already does with it

`src/IslandEditor.Viewer/Passes/OcclusionProbeVolume.cs` reads exactly this grid (same field order,
cites `0x141efc0e0` / `0x141f36607`), and `Rendering/Dx12Viewer.OcclusionVolume.cs` sums every placed
prop's grid into one LSAO volume for `cOcclusionProbeTex`, with the omission at line 98:

> `shipped plants LSAO: only prop ProbeGrids are summed (other contributors not traced); … global illumination probes are off`

So `.brp` is *not* unread — it is read for **occlusion only**. Two payloads are dropped:

- **`IrradianceRed/Green/Blue`** (36 files) — 4 coefficients per channel (16 B each), i.e. SH order-1
  irradiance (INFERRED from the coefficient count; the shader that consumes them was not traced). The
  viewer's `ProbeGrid` record carries `Vector4[] Occlusion` and has no field for it.
- **`Prop/LowPolyData`** (606 files) — a real mesh, §2.5.

### 2.5 `Prop/LowPolyData` — 606 `.brp` carry geometry

Layout (identical to `.bfg`, §3.4):

| attribute | bytes | meaning | proven by |
|---|---:|---|---|
| `Vertices` | `20·n` | n vertices, **stride 20**: `float3 position` at `+0`, 8 bytes at `+12` not decoded | 382 vertices; **all 382 positions inside `BoxMin..BoxMax`** |
| `Indices` | `2·m` | m u16 indices, max = `n-1`, m divisible by 3 | 1,428 B → 714 → 238 triangles, max index 381 |
| `BoxMin` / `BoxMax` | 12 each | float3 local bounds | used as the stride test |
| `Flags` | 4 | u32 | — |
| `Materials/None` ×k | `Color` 16, `TexSetIdx` 4, `Type`, `GlossFactor` | per-material colour + texture-set index | — |
| `TextureSets/None` ×k | `DiffTexFileName`, `GlossTexFileName`, `MetalTexFileName` (UTF-16LE paths), `MaxUV`/`MinUV` 8, `DiffAlphaData`, `GlossMetalData` | the impostor's own textures, inline | `--doc-attrs`: `d.a.t.a./.c.d.l.c.0.4./…` |

Bytes 12..19 of a vertex are **UNKNOWN**. The low-poly draw uses the engine's standard model vertex
input — `data/shaders/fx/model_lowpoly.fx` calls `UnpackVertexInput(input)` on `VSInModel`
(`data/shaders/include/model_base.fxh`), so the layout is the mesh vertex layout, not a new one; the
20-byte stride is therefore consistent with `float3 position + packed normal + packed UV`, but I did
not decode those two words and will not name them.

The subsystem is named in the image: `rd3d::CLowPolyData::Add` (`0x1451ec240`),
`…\Common\DistanceCluster\LowPolyData.cpp` (`0x1451ec2d0`), `LowPolyDataPoolCS` (`0x14520a640`),
`"LowPolyData Count: %d"` (`0x14520c800`) — the **distance-cluster** (far-LOD) system.

---

## 3. `.bfg` — binary Config document

### 3.1 Container

Same FileDB container. v1 **46**, v2 **6,559**, v3 **1,280**; 41 B … 36,160,280 B; 7,885 files,
**30 distinct node paths**, 100 % parsed by `FileDbDocument`.

```
Config
├── ConfigType                       4 B   (what kind of config this file is)
├── DamageImpacts / NumDamageImpacts 852 / 805 files
├── ProbeGrid                       5,779 files   → identical layout to §2.2
│   └── Data/None ×(nx·ny·nz)  Occlusion, IrradianceRed/Green/Blue
├── LowPolyData                     5,133 files   → §3.4
│   ├── Vertices / Indices / BoxMin / BoxMax / Flags
│   ├── Materials/None  Color, TexSetIdx, Type, GlossFactor
│   └── TextureSets/None DiffTexFileName, GlossTexFileName, MetalTexFileName,
│                        MaxUV/MinUV, DiffAlphaData, GlossMetalData
├── Models                          5,867 files
│   └── Config (ConfigType)  →  VoxelVolume (812 files): VoxelDimensions, VoxelStartOS,
│                                                 VoxelSizeOS, Voxels
├── Particles   1,395   Sequences 4,196   PropContainers 3,643
├── Decals      2,567   Files     2,353   Lights  722   Clothes 410
├── Collisions    206   Billboards    5
└── LowPolyData/TextureSets …
```

Every `Models` / `Particles` / `Lights` / `Sequences` / `PropContainers` / `Decals` / `Files` /
`Clothes` / `Collisions` child carries **only** `ConfigType` — no strings of its own. The only file
names in a `.bfg` are the three UTF-16 texture names under `LowPolyData/TextureSets/None`. (`.bfg` is
the `.cfg`'s baked twin: the `.cfg` carries the object's names, the `.bfg` carries the bake.)

That sibling relation is instruction-proven. `FUN_141e5ed70` (`0x141e5ed70`) builds the same
two-element list as the `.prp`/`.brp` resolver of §2.3:

```
puStack_28 = &UNK_145202a98   uStack_20 = 4     ; ".bfg"
puStack_18 = &UNK_145112640   uStack_10 = 4     ; ".cfg"   (0x145112640 = 2e 00 63 00 66 00 67 00)
FUN_1400525b0(param_1, &puStack_18, &puStack_28, param_4, 1)
```

so a model's config is resolved as **`.cfg` with `.bfg` as the alternative**, exactly as a prop's is
resolved as `.prp` with `.brp`.

### 3.2 Probe grids

| check | result |
|---|---|
| files with `Config/ProbeGrid` | 5,779 |
| `Data/None` records == `Dimensions.x·y·z` | **7,885 / 7,885** (both sides are 0 in the 2,106 files without a grid) |
| `VoxelSizeRS` | `1.0` in the 5,779 that have a grid; the other 2,106 have no `ProbeGrid` node at all |
| payload | Occlusion+Irradiance RGB 5,063; empty 2,217; Irradiance only 401; Occlusion only 204 |

So the same probe subsystem that reads prop (`.brp`) grids would, with no format change, read the
**building** grids. It does not: `Dx12Viewer.OcclusionVolume.cs:57` changes the prop's descriptor
extension to `.brp` and never tries `.bfg`. Buildings therefore contribute no occlusion and no
irradiance today, and the omission text already says so.

### 3.3 The `.bfg` mirrors the `.cfg`'s config list

Counts of `<ConfigType>` in the `.cfg` against child nodes of the matching `.bfg` section:

| file | section | `.cfg` | `.bfg` |
|---|---|---:|---:|
| `airship` | PARTICLE | 8 | **8** |
| `airship` | LIGHT | 11 | **11** |
| `airship` | SEQUENCE | 3 | **3** |
| `airship` | PROPCONTAINER | 2 | **2** |
| `airship` | MODEL | 7 | 14 (2 nodes each — NOT established) |
| `waterfall_01` | PARTICLE | 3 | **3** |
| `waterfall_01` | MODEL | 1 | **1** |

That is the alignment rule for those sections on those two files. MODELS is the exception and is
**not** established (2 nodes per MODEL on `airship`, 1 on `waterfall_01`); a reader must not assume
one `.bfg` child per `.cfg` MODEL. Where the counts do match, the `.bfg` becomes usable *per config
entry* rather than only as a whole file — the VoxelVolumes and the LowPolyData then belong to a named
model, and the name is in the `.cfg`.

### 3.4 `LowPolyData` — the 317 MB the audit called "probe documents"

Layout is the same as §2.5 (same attributes, same 20-byte stride, same UTF-16 texture names, same
`mLowPoly` shader). Differences from `.brp`: `.bfg` LowPolyData appears at `Config/LowPolyData`
(not `Prop/LowPolyData`), and it is **far more common** — 5,133 of 7,885 files, which between them hold
**292,975,648 B of the family's 317,830,958 B (92.2 %)**. The probe grids, the "probe documents" the
audit described, are the remaining 7.8 %.

Engine side, from the tag table in the image:

```
0x1451ebc88  LowPolyData     0x1451ec808  DiffTexFileName   0x1451eca10  TextureSets
0x1451ea3e8  PropContainers  0x1451eb6b8  VoxelVolume
```

`FUN_141cc6140` (`0x141cc6140`) descends into `LowPolyData` with
`0x141cc697f lea rdx,[0x1451ebc88]` → `FUN_140098f20(doc,"LowPolyData")`; `FUN_141cd51d0`
(`0x141cd51d0`) reads a texture set: `FUN_14009da60(doc,0x1451ec808,+0x00)` (DiffTexFileName),
`0x1451ec868→+0x20` (GlossTexFileName), `0x1451ec850→+0x40` (MetalTexFileName),
`FUN_140099f60(doc,0x1451ec884,+0x60)` (`MinUV`), `…0x1451ec87c→+0x68` (`MaxUV`), then hashes the
literal `"DiffAlphaData"` / `"GlossMetal"` with FNV-1a-64 (`0xcbf29ce484222325`, `*0x100000001b3`) to
look the inline payload up in the texture registry. `FUN_141efc0e0` is the sibling reader for
`VoxelVolume`, which likewise hashes `"VoxelSizeRS"`.

### 3.5 What it would take to render it

- **Probes (5,779 files):** point `Dx12Viewer.OcclusionVolume` at the *building's* `.bfg` as well as
  the prop's `.brp`, extend `ProbeGrid` with the three irradiance channels, and feed them to
  `cOcclusionProbeTex` + the irradiance path. No new format code: `ProbeGrid.Read` already parses
  the node, only the payload selection is missing.
- **Low-poly (5,133 files):** a `Passes/DistanceClusterPass.cs` that draws `Vertices`/`Indices` with
  `shaders/fx/model_lowpoly.fx` and the `Materials/None` colour, selected by camera distance. The
  vertex input is the existing model vertex input; the texture set is optional for the flat-shaded
  variant (the shipped `psDefault` uses vertex colour only).
- **VoxelVolume (812 files):** a `Texture3D` upload keyed by model, for baked object AO. Lowest
  value of the three; the probe grid already carries global occlusion.

---

## 4. `.ifo` — building info document

### 4.1 Container

Plain ASCII **text XML with CRLF line endings**, 10,206/10,206 start with `<Info>`, 13 B …
1,332,401 B, 51 element names, 990 distinct depth-2 skeletons. Closing tags are real (`</Name>`), so
this is *not* the pseudo-XML of §1.1 and a normal reader can parse it.

One worked example (`data/cdlc04/graphics/vehicles/airship/airship.ifo`, 6,030 B):

```xml
<Info>
  <BoundingBox>
    <Name>BoundingBox</Name>
    <Position><xf>0.7233906</xf><yf>-1.322979</yf><zf>0.110424</zf></Position>
    <Rotation><xf>0</xf><yf>0</yf><zf>0</zf><wf>1</wf></Rotation>
    <Extents><xf>40.45044</xf><yf>40.3482</yf><zf>43.73942</zf></Extents>
  </BoundingBox>
  <MeshBoundingBox> … same four children … </MeshBoundingBox>
  <DisableFeedbackArea>0</DisableFeedbackArea>
  <IntersectBox>
    <Name>Hitbox7371</Name>
    <Position><xf>0.8882537</xf><yf>4.140885</yf><zf>0.1065559</zf></Position>
    <Rotation>…</Rotation><Extents><xf>2.295577</xf>…</Extents>
  </IntersectBox>
  … more blockers, dummies, sequences …
</Info>
```

Element census over all 10,206 files:

| element | files | meaning |
|---|---:|---|
| `BoundingBox` | 10,204 | world-space box: `Name`, `Position` (`xf/yf/zf`), `Rotation` (`xf/yf/zf/wf` quaternion), `Extents` |
| `MeshBoundingBox` | 10,204 | the mesh-only box (same four children) |
| `FeedbackBlocker` | 10,082 | selection/feedback volume |
| `Dummy` | 8,419 | named attachment point (`Name`, `Position`, `Rotation`) |
| `DisableFeedbackArea` | 7,369 | 0/1 scalar |
| `Direction` | 4,664 | — |
| `IntersectBox` | 4,253 | hit box (`Hitbox<n>` names) |
| `BuildBlocker` | 3,133 | construction footprint |
| `PriorityFeedbackBlocker` | 1,298 | — |
| `UnevenBlocker` | 504 | — |
| `MeshHeightmap` | 377 | `StartPos`, `StepSize`, `MaxHeight`, `Width`, `Height`, `Map` |
| `Transformer` | 350 | `Flags`, `BBoxCenter`, `BBoxXExtents`, `BBoxZExtents` |
| `QuayArea` | 339 | harbour quay rectangle |
| `InvisibleQuayArea` | 267 | — |
| `WaterBlocker` | 111 | — |
| `PathBlocker` | 89 | — |
| `ExtraBlocker` | 41 | — |
| `AirBlocker` | 5 | — |
| `Sequence`/`Id`/`Duration`/`Looped`/`Speed` | 27,548 | animation sequence entries |
| `Spline`/`ControlPoint`/`SegmentLength`/`Point` | 9 / 12 / 9 / 18 | path splines |

### 4.2 What the engine does with it

The chain is complete and instruction-proven:

1. `FUN_141dff5a0` (`0x141dff5a0`) extends a path with the **4-byte** literal at `0x145112800` —
   `FUN_14004e610(param_2, &UNK_145112800, 4, …)` at `0x141dff638` — and `0x145112800` is
   `2e 00 69 00 66 00 6f 00` = `".ifo"` (UTF-16).
2. Its neighbour `FUN_141dff700` (`0x141dff700`) is the `<Info>` reader, reached from
   `FUN_141e91a40` at `0x141e91d2d` — the same object-load region that resolves `.prp`/`.brp`
   (§2.3), so **one placed object = `.ifo` + (`.prp`|`.brp`) + `.rdm`**.
3. `FUN_141dff700` reads four sub-trees:

```
FUN_141e0f600(doc, 0x145112900 "BoundingBox",     this+0x08)   ; 0x141dff730 lea
FUN_141e0f600(doc, 0x145112970 "MeshBoundingBox", this+0x58)   ; 0x141dff743 lea
FUN_141e0f600(doc, 0x145112958 "IntersectBox",    this+0xa8+i) ; 0x141dff85f lea
FUN_141e0f600(doc, 0x145112968 "Dummy",           this+0xc0+i) ; 0x141dff9df lea
```

`FUN_140ca9660` (`0x140ca9660`) reads the blocker half (`0x140ca98ac` `"BoundingBox"`,
`0x140ca9a27` `"IntersectBox"`, `0x140ca9e62` `"FeedbackBlocker"`). The full blocker vocabulary sits
in one string block at `0x1451126e0`:

```
0x1451126e0 FeedbackBlocker      0x1451126f0 PriorityFeedbackBlocker
0x145112704 BuildBlocker         0x145112714 PathBlocker
0x145112724 UnevenBlocker        0x145112734 QuayArea
0x145112744 AirBlocker           0x145112758 WaterBlocker
0x145112768 MeshHeightmap        0x145112778 InvisibleQuayArea
0x145112790 ExtraBlocker
```

and the same block continues into `".fc"` (`0x1451127e0`), `".prp"` (`0x1451127f0`) and `".ifo"`
(`0x145112800`), next to `rdgs::CGUIDVariation::GetFilenames` (`0x1451128e0`, source
`…\GameObjects\GuidVariation.cpp` at `0x145112810`) — the class that composes a variant's file names
(`"{}/rdm/{}_decal_detail{:0>2}_lod{}.rdm"` at `0x145202a30`). The engine therefore decides a
building's binary siblings by name, which is the same `Path.ChangeExtension` step the viewer already
does for `.brp` at `Dx12Viewer.OcclusionVolume.cs:57`.

### 4.3 What it would take to consume it

Three distinct uses, in descending value for an editor:

1. **`Dummy` (8,419 files)** — named nodes with `Position` + `Rotation`, read into the object's
   `+0xc0` array by `FUN_141dff700` (§4.2). What the engine *does* with them beyond storing them is
   not established here (INFERRED: attachment points, because the node carries a name and a full
   transform). The viewer places props from `gamedata.data` (`AreaManagerData`) only, so a
   dummy-driven placement path would need `Program` + `PlacementGraphic` to accept a second source.
2. **`BuildBlocker` / `QuayArea` / `WaterBlocker` (3,133 / 339 / 111)** — footprints. An overlay pass
   (`Rendering/Dx12Viewer.Overlay.cs` already exists) could draw them as the editor's build grid.
3. **`BoundingBox` (10,204)** — the LOD/culling bound and the framing box. `TerrainBuilder.Framing`
   currently frames from geometry; the shipped box is the value the engine uses.

None of these is a *rendering* input for the finished island, which is why "NOT RENDER" was the right
verdict for the archipelago gates — but the editor is the consumer that is missing, not a pass.

---

## 5. `.sp` — what it is not

One file, `data/config/game/2052503.sp`, 409 B. Byte facts:

```
8d 01 00 00 | 00 00 2f 73 57 2f 84 b1 bb c3 bb dc aa 50 61 78 70 46 2d 28 5c 73 46 28 14 1e 20 20 …
```

| fact | value |
|---|---|
| `u32[0]` | **397** = file size − 12 (a length prefix, exactly like the `.rdp` blob prefix) |
| `u32[1]` | 1,932,460,032 — not a length, not a plausible count |
| entropy | 5.071 bits/byte (whole file), 5.044 (from offset 12) — **not compressed, not encrypted** |
| decompressor sweep | `zlib`, raw deflate, gzip, bz2, lzma at every start offset 0…19: **0 successes** |
| ASCII runs ≥ 4 | 10, all short and mixed with control bytes (`0x14`, `0x1E`, `0x00`): `"/sW/"`, `"PaxpF-(\\sF("`, `"CC7274ARR_fuxzsR42"`, `"7RWPA7444<MK>"` |

**Absence claims, with the scan stated:**

- `searchbytes "2E 00 73 00 70 00"` (UTF-16LE `".sp"`) over the whole image: **0 hits**.
- `searchbytes "2E 73 70 00"` (ASCII `".sp\0"`): **0 hits**.
- The same two scans find the siblings the engine does use — `.brp` 1 hit, `.bfg` 1 hit, `.cfg`
  6+ hits, `.ifo`/`.prp`/`.fc` in the `CGUIDVariation` block — so the scan method is calibrated: it
  finds extension literals that exist and reports none for `.sp`.
- No island folder contains a `.sp` (`ARCHIVE-SCAN-2026-11-07.md` §"The one remaining UNKNOWN"),
  and `--island-refs` reports no `.sp` reference.

**Verdict: UNKNOWN identity, and unused by the island path.**

It is *not* "opaque" in the sense of being encrypted or opaque-by-design: entropy 5.07 with a
four-byte length prefix and runs of `0x14`/`0x1E` separators looks like a small structured record
set, not a compressed stream. But no shipped-file field, no engine string and no reference identifies
it, so **it must stay UNKNOWN**. Do not name it a "spline", "single-player profile" or "saved path"
document on the strength of the extension: the four candidate readings I considered (spline, spawn
point, profile blob, shader precompiled bundle) each predict a container or a string this file does
not have.

---

## 6. Corrections to `ARCHIVE-SCAN-2026-11-07.md`

Each of these is a sentence in the scanned audit that a full-population read contradicts.

1. **`.bfg` is not "probe documents, not geometry".** The scan says so from **two** files
   (`barrel_pile_01` 73 B, `wooden_box` 6,210 B) and adds "**Sample size 2 of 37**". In fact
   **5,133 of 7,885 `.bfg`** carry `Config/LowPolyData` with `Vertices`, `Indices`, `BoxMin`,
   `BoxMax`, `Flags`, a material list, and texture set names as UTF-16 paths. Those 5,133 files hold
   **292,975,648 B of the family's 317,830,958 B (92.2 %)**; the probes are the remaining 7.8 %. This
   is the largest single finding in this document.
2. **`.brp` is not "only Prop/ProbeGrid SH probes".** The statement is true for the **27 lone `.brp`**
   the scan listed — I re-checked all 27 by name and none carries `LowPolyData` — but **606 of
   3,424 `.brp`** do. Corrected wording: "the lone `.brp` (no `.prp` sibling) are probe-only; a
   `.brp` with a `.prp` sibling may also carry a low-poly mesh."
3. **`.brp` is not "the display data is read from the text `.prp` sibling" for all 3,424.** 606 carry
   their own `Prop/LowPolyData` mesh (§2.5), and a probe reader already exists
   (`Passes/OcclusionProbeVolume.cs` reads `Prop/ProbeGrid`, `Dx12Viewer.OcclusionVolume.cs` sums it
   into `cOcclusionProbeTex`). What is unread is the irradiance payload and the low-poly mesh, not the
   grid.
4. **`.rdp` contradicts itself across two sections.** §"Four families identified" says "no `.rdp`
   reader exists in the viewer"; §"What this scan does not prove" says "`.rdp` is decoded but not
   rendered". Only the first is right.
5. **`.ifo` "no render input" is true for the island and false for the editor.** 8,419 files carry at
   least one `Dummy` attachment point and 3,133 carry a `BuildBlocker`; those are placement and overlay
   inputs, not terrain/prop/water inputs.

---

## 7. What this still does not prove

- **`.rdp` tick indexing.** §1.4: the span reconstruction does not reproduce `TotalTickCount` on the
  one file checked (75 vs 69). A reader must use the declared count; the formula the engine uses to
  build its dense texture is not established.
- **`.rdp` byte→float decode.** The shader proves the *range* mapping (`[0,1]→[-1,1]`, `×MaxScale`)
  but the file stores `u16`/`u8` components whose normalisation divisor (255 vs 256 vs 65535) is not
  read out of the upload code.
- **Low-poly vertex bytes 12..19.** §2.5: 20-byte stride and `float3` position are proven; the packed
  normal and UV are not decoded.
- **`.bfg` `Models` child grouping.** Only the MODELS section failed the `.cfg` count test (§3.3).
- **`.ifo` semantics of `Direction`, `UnevenBlocker`, `ExtraBlocker`, `PathBlocker`.** The names are
  read out of the exe; their geometry is not read, so no claim is made about their shape.
- No island gate was re-run: nothing under `src/` changed. Before any §1.7 / §3.5 / §4.3 consumer is
  committed, the four all-island gates in `AGENTS.md` apply, including the omission-baseline diff —
  and `RO-LSAO-VOLUME` in particular will change its counts once building grids are summed.

---

## 8. Reproduce

```
# the whole population of each family, one database open
SequenceCore --extract "<game>" "<exact path>" "<out>"
SequenceCore --find    "<game>" ".rdp"        # 307
SequenceCore --find    "<game>" ".brp"        # 3,424
SequenceCore --find    "<game>" ".bfg"        # 7,885
SequenceCore --find    "<game>" ".ifo"        # 10,206

# the FileDB families, every file, no sample
SequenceCore --doc-tree  <file.bfg>           # node paths + attribute lengths
SequenceCore --doc-attrs <file.brp> "Prop/ProbeGrid"
SequenceCore --doc-save  <file.bfg> "Config/LowPolyData/Vertices" verts.bin 0
SequenceCore --doc-text  <file.bfg> "Config/LowPolyData/TextureSets/None/DiffTexFileName"

# the engine side
ghidra.ps1 info
ghidra.ps1 decomp 0x141edac80                 # .rdp loader (text vs RDM branch, header fields)
ghidra.ps1 decomp 0x141edb0f0                 # .rdp tick-size checks and texture build
ghidra.ps1 decomp 0x141ede250                 # .rdp per-particle 6-byte record
ghidra.ps1 decomp 0x141f365f0                 # probe voxel: Occlusion + Irradiance R/G/B
ghidra.ps1 decomp 0x141cc6140                 # Config binder: ProbeGrid / LowPolyData
ghidra.ps1 decomp 0x141dff700                 # <Info> reader: BoundingBox / MeshBoundingBox / IntersectBox / Dummy
ghidra.ps1 hex    0x14520e040 0x80            # the .rdp tag vocabulary
ghidra.ps1 hex    0x1451126e0 0x2d0           # the .ifo tag vocabulary + ".ifo"/".prp"/".fc"
ghidra.ps1 hex    0x14520ff30 0xd0            # the probe voxel attribute names
ghidra.ps1 searchbytes "2E 00 73 00 70 00"    # 0 hits: no ".sp" in the exe
```

Working data (throwaway, not in the repository): `%TEMP%\opencode\unread-2026-11-10\` —
`rdpall\` (307), `brpall\` (3,424), `ifoall\` (10,206), `bfg.tsv`, `brp.tsv`, `brpgrid.tsv`,
`bfggrid.tsv`, and the two analysis scripts `rdpaudit.py`, `grid.py`.

---

## 9. One-line answer per family

- **`.rdp`** — text document with `CDATA[`+u32 blobs; full particle cache; the engine loads it by
  content (`FUN_141edac80`) and the shipped `particle.fx` draws it; the viewer needs a
  `ParticlePass` and nothing else.
- **`.brp`** — FileDB document; SH probe grid (already read for occlusion) plus 606 low-poly meshes
  (not read); the distance-cluster and irradiance paths are the consumers.
- **`.bfg`** — same container; the same probe grid for **buildings** (5,779, never read), baked voxel
  GI per model (812) and 5,133 low-poly meshes — the audit's "probe only" verdict is wrong.
- **`.ifo`** — text XML `<Info>`; bounding boxes, dummies, blockers, sequences; no engine *render*
  consumer, but the placement and overlay sources for an editor.
- **`.sp`** — 409 B, unidentified, not compressed, referenced nowhere in the exe; stays UNKNOWN.
