# `cbPropGenerate`: the CPU side of the vegetation scatter, recovered

Game: 1800        Topic: scene
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

Recovered 2026-11-12 from `Anno1800.exe` (SHA-256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`), project `ghproj_props`
(clone of `ghproj_anim`), plus the shipped shader source
`data/shaders/fx/prop_generate.fx` (copy in `reference/shaders/1800/`).

This document answers the single question left open by
`docs/anno1800/scene/VEGETATION-SCATTER-2026-11-12.md` §6.1/§6.2 and
`docs/audit/ISLAND-DRESSING-AND-WATER-GAPS-2026-11-12.md` §1: **what fills
`cbPropGenerate`, and where each number comes from.** Every field is now located, with the
instruction that writes it. Eight of the eleven values come straight from the shipped island
document and `prop_sets.xml`; the remaining three are computed from those plus **one** live
graphics setting (the Object quality factor).

Evidence tags: **verified** = an instruction address plus its text; **observed** = matched
against shipped data; **INFERRED** = stated as a hypothesis.

---

## 0. Result in one table

`cbPropGenerate` is a **72-byte (0x48)** block. HLSL packing of
`prop_generate.fx:38-52` gives the offsets; the C++ side keeps the identical layout in the
`CPropManager` object itself, starting at **`CPropManager+0x310`**, and `memcpy`s it to the GPU.

| shader field | cb off | manager off | writer (address + instruction) | value | source |
|---|---:|---:|---|---|---|
| `cTerrainSize` | 0x00 | +0x310 | `141e954ed MOVUPS [RBP+0x310],XMM3` | `(W, H, 1/W, 1/H)` | **shipped**: island world size (WS units) |
| `cChunkRectMin` | 0x10 | +0x320 | `141e95599 MOVSD [RBP+0x320],XMM0` | `(chunkX·8, chunkZ·8)` | **shipped** + engine chunk grid |
| `cChunkRectMax` | 0x18 | +0x328 | `141e955a9 MOVSD [RBP+0x328],XMM1` | `(min + 8, min + 8)` | ditto |
| `cMatIDBlockSize` | 0x20 | +0x330 | `141e955b1 MOV EAX,[R13+0xbc]` / `141e955b8 MOV [RBP+0x330],EAX` | material-block size | **shipped** (`Terrain/MaterialIDBlockSize`), field identity INFERRED (§2.5) |
| `cCircleRadius` | 0x24 | +0x334 | `141e95504 MULSS XMM7,[RAX]` ; `141e955be MOVSS [RBP+0x334],XMM7` | `CEngineSettings[0x8c] · <Radius>` | **runtime setting** × shipped `<Radius>` |
| `cCircleCount` | 0x28 | +0x338 | `141e955e6 MOV [RBP+0x338],RAX` | `(ceil(Δx/2r)+1, ceil(Δz/(0.75√3 r))+1)` | computed |
| `cHexagonOffset` | 0x30 | +0x340 | `141e955c6 MOVSS [RBP+0x340],XMM8` ; `141e955cf MOVSS [RBP+0x344],XMM6` | `(2r, 0.75·√3·r)` | computed |
| `cThresholdMin` | 0x38 | +0x348 | `141e955f5 MOVSS XMM0,[RAX+4]` → `141e955fe` | `<ThresholdMin>/255` | **shipped** `prop_sets.xml` |
| `cThresholdMax` | 0x3c | +0x34c | `141e95606 MOVSS XMM0,[RAX+8]` → `141e9560f` | `<ThresholdMax>/255` | **shipped** |
| `cVegetateThresholdMin` | 0x40 | +0x350 | `141e95617 MOVSS XMM1,[RAX+0xc]` → `141e95620` | `<VegetateThresholdMin>/255` | **shipped** |
| `cVegetateThresholdMax` | 0x44 | +0x354 | `141e95628 MOVSS XMM0,[RAX+0x10]` → `141e95631` | `<VegetateThresholdMax>/255` | **shipped** |

`RAX` in the threshold rows is `param_6` — the **`CPropSet` section record**
(`set + 0x20 + i*0x30`, `i` = 0 `Large`, 1 `Medium`, 2 `Small`), the same record
`CPropSet::Load`'s section reader `0x141e03a00` fills (`Radius +0`, `ThresholdMin +4`,
`ThresholdMax +8`, `VegetateThresholdMin +0xc`, `VegetateThresholdMax +0x10`,
`docs/anno1800/scene/VEGETATION-SCATTER-2026-11-12.md` §2). `255.0` is
`0x14550de68` (**verified**, `ghidra.ps1 const 14550de68` → `255.0`).

**So the `ThresholdMin/Max` scaling is `/255`** — the density target is a `unorm` RG pair sampled
as 0..1 (`prop_generate.fx:55-56`), and the document's 0..255 thresholds are normalised by 255.
`Large` 100/250 → `[0.3922, 0.9804]`, `Medium` 50/70 → `[0.1961, 0.2745]`,
`Small` 0/10 → `[0, 0.0392]`.

---

## 1. The call chain that was missing

The scatter is **not** driven per island. It is driven **per chunk, per section**, from the
island's prop grid:

```
island prop tick            FUN_141efd4a0(uint* propGrid)                    (0x141efd4a0)
  for each chunk flagged in its 0x18-byte chunk record (+0x10 bit 1)
    FUN_141f028c0(propGrid, chunkX, chunkZ, chunkRecord)                      (0x141f028c0)
      cell   = (float)(uint)propGrid[2]                      ; = 8.0
      min    = (chunkX*cell, chunkZ*cell)
      max    = min + cell
      chunkObj = FUN_141dccad0(islandMatMap, centre)          ; 8-unit cell lookup
      FUN_141e945b0(mapNode, chunkObj)                        ; upload cbPropTerrainConstants
      FUN_141e949c0(?, &staticPropList, &min, &max)           ; density MRT (techniques 0..3)
      for section i = 0..2:  set + 0x20 + i*0x30
        if (<Radius> > 0 && section has props)
          FUN_141e952a0(?, &out, &min, &max, &centre, section) ; cbPropGenerate + techniques 4,5
```

`FUN_141e952a0` (body `141e952a0..141e957a0`) is the generate pass; `FUN_141e949c0`
(`141e949c0..141e952a0`) is the density build. Both take `(rectMin, rectMax)` as two `float2*`
and both end in the same constants upload, which is why the density pass also sees
`cChunkRectMin/Max` (`vsPropDensity` needs them, `prop_generate.fx:109-115`).

`FUN_141f028c0` is reached only through `FUN_141efd4a0`, which is the prop grid's per-frame tick;
the grid itself is created by `FUN_141dbe800` (island terrain setup), which allocates it at
`island+0x88` and initialises it with `FUN_141efce70`.

---

## 2. Field-by-field

### 2.1 `cTerrainSize` = island world size, and its reciprocal

```
141e95493  MOV EAX,dword ptr [RBX + 0x8]     ; island+0x80 object: size X (uint)
141e954a7  CVTSI2SS XMM3,RAX
141e954ac  MOV EAX,dword ptr [RBX + 0xc]     ; size Z
141e954af  CVTSI2SS XMM0,RAX
141e954bb  DIVSS XMM1,XMM3                   ; 1/X      (XMM1 = 1.0, 0x14550d868)
141e954d7  DIVSS XMM2,XMM0                   ; 1/Z
141e954ed  MOVUPS [RBP+0x310],XMM3           ; (X, Z, 1/X, 1/Z)
```

The two dwords are written by `FUN_141dbe800`, the island's terrain setup, together with the
world-size divisibility test:

```
141dbe8bd  MOV EAX,R14D                  ; sizeX (param_2)
141dbe8c0  OR EAX,EBP                    ; | sizeZ (param_3)
141dbe8c2  TEST AL,0x7
141dbe8c4  JNZ 0x141dbe8d2               ; fail: size not a multiple of 8
141dbe8c6  MOV qword ptr [RBX],RSI       ; island           (object at island+0x80)
141dbe8c9  MOV dword ptr [RBX + 0x8],R14D ; +0x08 = sizeX
141dbe8cd  MOV dword ptr [RBX + 0xc],EBP  ; +0x0c = sizeZ
…
141dbe8dd  MOV qword ptr [RSI + 0x80],RBX
```

and `param_2`/`param_3` are the **`WorldSizeX`/`WorldSizeY`** of
`ProcessSessionCreateTerrain` `0x141c63620` (`141c63641 MOV R15D,R8D`, `141c63644 MOV R12D,EDX`,
`141c63842 MOV EDX,R12D`/`141c6383f MOV R8D,R15D` → `141c63848 CALL 0x141dbe800`), i.e. the
terrain-create message payload already documented as `WorldSizeX, WorldSizeY, sessionObjectId`
(`AGENTS.md`, `docs/anno1800/readers/READER-COMMAND-STREAM.md` §7).

**Unit = world units (WS).** Not a guess, three independent checks:

1. `SampleVegetateMask` (`include/functions_terrain.fxh:196-201`) computes
   `texCoord = positionWS.xz * cTerrainSize.zw`, i.e. `.zw` is `1/extent`, so `.xy` is the world
   extent over which the mask spans 0..1.
2. `FUN_141efce70` derives the chunk grid as `WorldSize >> 3` on both axes; a 128 WS island then
   has 16×16 chunks. If the payload were `GridWidth` (8192) it would be 1024² chunks and
   ~25 MB of chunk records per island.
3. The shipped documents already prove `GridWidth × UnitScale = MapSize` in WS units
   (`docs/anno117/04-ISLANDS.md` §6.3, 35/35 islands) and `MapSize` is a multiple of 8, which is
   exactly the divisibility the code enforces (`141dbe8c2 TEST AL,0x7` / `141dbe8c4 JNZ`).

The same three arguments are passed on to the prop grid — `FUN_141dbe800` allocates it
(`FUN_141efc6c0`, call at `0x141dbe9a4`), stores it at `island+0x88` and calls
`FUN_141efce70(grid, island, param_2, param_3)` — which is where the chunk cell size comes from
(§2.2). One size value is used for both.

So `W = H = GridWidth × UnitScale` per island: **128** for the corpus example
`GridWidth 4096, UnitScale 0.03125` (`docs/anno1800/audit/AUDIT-MATERIALS.md:159`).

### 2.2 `cChunkRectMin/Max` = one 8-WS-unit chunk

`FUN_141efce70` (in-memory recovered; `--create`) is the prop grid's init:

```
           uVar2 = param_4 >> 3;                 ; sizeZ/8
           *(propGrid + 0x10)  = island;
           *propGrid           = sizeX >> 3;     ; chunk count X   (propGrid+0x00)
           propGrid[1]         = uVar2;          ; chunk count Z   (propGrid+0x04)
           propGrid[2]         = 8;              ; chunk cell size (propGrid+0x08)
```

and `FUN_141f028c0` turns a chunk index into the rect in the same 8-unit world space:

```
141f02923  MOV EAX,dword ptr [RCX + 0x8]     ; propGrid+0x08 = 8
141f0293e  CVTSI2SS XMM0,RAX
141f0294b  MULSS XMM11,XMM0                  ; chunkX * 8
141f02950  MULSS XMM9,XMM0                   ; chunkZ * 8
           min = (chunkX*8, chunkZ*8);  max = min + 8      ; fStack_f0/fStack_e8 pair
```

The rect is `(minX, minZ, maxX, maxZ)` as two `float2`, passed unchanged to both passes and stored
as `MOVSD qword [RBP+0x320],XMM0` / `[RBP+0x328]` (0x141e95599 / 0x141e955a9). Note the shader's
`positionWS.z` is the second component — the engine's Z, not Y (`prop_generate.fx:313`).

Derivable from shipped data: `chunkCount = WorldSize/8`, `rect = index·8 … +8`. Nothing random.

### 2.3 `cCircleRadius` and `cHexagonOffset` — the lattice

```
141e954cf  MOVSS XMM1,dword ptr [0x14550db48] ; 3.0
141e954f4  MOVSS XMM7,dword ptr [RAX + 0x8c]  ; rd3d::CEngineSettings +0x8c   (RAX = [0x1462bc5e8])
141e95504  MULSS XMM7,dword ptr [RAX_2]       ; * section->Radius  (param_6[0])
141e95508  MOVAPS XMM8,XMM7
141e9550c  ADDSS XMM8,XMM7                    ; XMM8 = 2r
141e95516  SQRTSS XMM6,XMM1                   ; sqrt(3)   (negative-arg fallback at 0x141e9551c)
141e95535  MULSS XMM6,dword ptr [0x14550d700] ; * 0.5   -> 0.8660254
141e95541  MULSS XMM6,XMM8                    ; * 2r
141e95546  MULSS XMM6,dword ptr [0x14550d7ac] ; * 0.75
141e955be  MOVSS [RBP+0x334],XMM7             ; cCircleRadius   = r
141e955c6  MOVSS [RBP+0x340],XMM8             ; cHexagonOffset.x = 2r
141e955cf  MOVSS [RBP+0x344],XMM6             ; cHexagonOffset.y = 0.75*sqrt(3)*r = 1.29904 r
```

Constants, decoded with `ghidra.ps1 const` (not by eye): `0x14550d868 = 1.0`,
`0x14550d700 = 0.5`, `0x14550d7ac = 0.75`, `0x14550db48 = 3.0`. (The decompiler prints the
product `0.5·√3` as the literal `0.8660254`, which is why a float search for `0.8660254` in
`.rdata` finds nothing used here — it is computed, not stored.)

So:

```
r               = CEngineSettings[+0x8c] * <Radius>      (section Large/Medium/Small)
cHexagonOffset  = ( 2r , 0.75·√3·r ) = ( 2r , 1.29904 r )  world units
```

`CEngineSettings+0x8c` is the **Object quality factor**: 3.0 / 2.5 / 1.8 / 1.4 / 1.0 for
quality tiers 0…4, written by the Object option applier at `0x14f8da9bd`, `0x14f8da9e9`,
`0x14f8daa06`, `0x14f8daa34`, `0x14f8daa5b`
(`docs/anno1800/engine/ENGINE-SETTINGS-APPLY.md` §7; the same document already noted
"`+0x8c` multiplied by a per-instance value at `0x141e954f4`" — this is that site).
Tier 4 is the highest quality and gives `r = Radius`; tier 0 gives `r = 3·Radius`.

**This is the one input that is live runtime state, not shipped data.** The viewer must read the
same value it uses elsewhere (or print the tier it assumed). It scales the candidate count by ~6×
between tier 0 and tier 4.

### 2.4 `cCircleCount` and the dispatch size

```
141e9553d  SUBSS XMM0,[RBX]                   ; maxX - minX
141e9554e  DIVSS XMM0,XMM8                    ; / (2r)
141e95553  CALL 0x14499c1dc                   ; ceilf   (14499c1ac .. tail-jmp 0x14499dac4)
141e95558  CVTTSS2SI EDI,XMM0
141e95568  INC EDI                            ; + 1
141e9555c..: same for maxZ - minZ / (0.75√3 r)
141e955e6  MOV qword ptr [RBP + 0x338],RAX    ; (countX, countZ)
```

```
cCircleCount = ( ceilf((maxX-minX)/(2r)) + 1 , ceilf((maxZ-minZ)/(0.75√3 r)) + 1 )
```

`0x14499c1dc` is `ceilf` (verified: `14499c1ac PUSH RDI … CALL 0x144403650 … JMP 0x14499dac4`,
the CRT `ceil` chain; `AGENTS.md` already records `0x14499c1dc = ceilf`).

Dispatch (`FUN_141e952a0`, after `BeginTerrainTechnique(set, 5)`):

```
iVar1 = (int)fVar15 + 8 ; iVar2 = (int)fVar16 + 8        ; = count + 7
(*(device+200))(device, (iVar1 + sign)>>3, (iVar2 + sign)>>3, 1)   ; Dispatch(ceil(cx/8), ceil(cz/8), 1)
```

so **`PROP_GENERATE_THREAD_GROUPS_X/Y = 8`** with `Dispatch = ceil(cCircleCount/8)`. The define
values are in the exe, not the fxo: `CPropManager::Create` builds the define list with
`FUN_141e08cc0(&list, 0, "PROP_GENERATE_THREAD_GROUPS_X", 0x145208cc8)` and
`…"_Y", 0x145208cbc` — the two `LEA`s are `0x141e8f863` and `0x141e8f89c` — and the dwords there
are **8** and **8**
(`ghidra.ps1 hex 145208cb0 0x80`: `cb8=0x10, cbc=0x8, cc0=0x1, cc4=0x10, cc8=0x8`).
The same table gives `PROP_VEGETATE_THREAD_GROUPS_X/Y = 16`/`16` (`LEA`s `0x141e8f808`,
`0x141e8f82a`) and `PROP_VISIBILITY_THREAD_GROUPS_X = 1` (`LEA` `0x141e8ee71`).

### 2.5 `cMatIDBlockSize` — read from the chunk's material record

```
141e955b1  MOV EAX,dword ptr [R13 + 0xbc]     ; R13 = FUN_141dccad0(islandMatMap, chunkCentre)
141e955b8  MOV dword ptr [RBP + 0x330],EAX
```

`FUN_141dccad0` is the 8-WS-unit spatial lookup (`uVar3 = (uint)(x * 0.125f)`, `uVar2 = (uint)(z * 0.125f)`
against the grid at `+0x28`/`+0x2c`, byte index array at `+0x38`, element vector at `+0x10`/`+0x18`),
returning a record whose `+0x00` the caller also uses as a **terrain material id**
(it is the key of the prop grid's `map<materialId, propSetRecord>` at `propGrid+0x278`, exactly the
map `0x141eff7d0` builds).

Now the standard by which the value will be used: `GetMaterialCoverageInfo(texCoord, cMatIDBlockSize)`
(`include/functions_terrain_internal.fxh:106`) walks a `matIDBlockSize`-texel block. The shipped
header field with that meaning is `Terrain/MaterialIDBlockSize` — **2** on every sampled Anno 1800
island (`docs/anno1800/audit/AUDIT-MATERIALS.md:159`, `DECODED-ISLANDS-STUDY.md:31`), already read
by the viewer (`IslandSceneLoader.ReadHeader`).

The `+0xbc` **field identity is INFERRED, not proven**: the writer of that field could not be
reached — it is not written by any direct `mov [reg+0xbc]` in `0x141d0000..0x141f4000`
(byte scan, 0 hits, §6) and the record is filled by a struct copy or from `.text1`. What *is*
verified is the read, its destination, and that the shader uses it as the material-block size.

### 2.6 The thresholds

Verified in full in §0: `section[+4..+0x10] / 255.0`, all four. The vegetate pair is 0 when the
document omits `<VegetateThresholdMin/Max>` — which it does on every shipped set — and the shader
then compares the density against `[0,0]` for vegetate type-1 candidates
(`prop_generate.fx:341-345`), i.e. only an exact-zero density passes. That is a real, shipped
behaviour, not a viewer choice.

---

## 3. The rest of what the pass consumes (not in `cbPropGenerate`)

These were recovered alongside and are needed for the same feature; they are listed here so the
next change does not have to re-find them.

### 3.1 Density MRT: 128 × 128, two RG targets

`CPropManager::Create` `FUN_141e8ee40`:

```
141e8f9ac  LEA RDX,[0x14520bc48]              ; "RT_PropDensityMRT_0"
141e8f9bc  MOV dword ptr [RBP + 0x40],0x80    ; width   = 128
141e8f9c3  MOV dword ptr [RBP + 0x44],0x80    ; height  = 128
141e8f9ca  MOV dword ptr [RBP + 0x50],0x1
141e8f9d1  MOV dword ptr [RBP + 0x54],0x2
141e8f9df  MOV dword ptr [RBP + 0x58],0xc     ; format word (enum not decoded)
141e8f9d8  MOV dword ptr [RBP + 0x60],0x200   ; flag word   (enum not decoded)
141e8fa32  MOV R9D,0x15                       ; texture-group slot 21
141e8fa49  CALL 0x141ebe620                   ; RegisterTextureGroup
141e8fa4e  MOV qword ptr [RSI + 0x8368],RAX   ; manager+0x8368 = RT_PropDensityMRT_0
…
141e8fa70  LEA RDX,[0x14520bc60]              ; "RT_PropDensityMRT_1"
141e8faa5  MOV R9D,0x16                       ; slot 22
141e8fabe  MOV qword ptr [RSI + 0x8370],RAX   ; manager+0x8370 = RT_PropDensityMRT_1
```

Cross-check, independent of the descriptor: `csPropDensityVegetate` hard-codes `/128.0`
(`prop_generate.fx:150-152`), the vegetate dispatch is `8,8,1` groups
(`(*(device+200))(plVar3,8,8,1)` in `FUN_141e949c0`), and the vegetate thread groups are 16×16 —
8·16 = 128 on both axes. So the map covers a chunk of 8 WS units at **16 texels per WS unit**.

### 3.2 Density contents: one gradient blob per **placed** prop

`FUN_141e949c0` builds a 12-byte record per static prop object of the chunk
`(x, z, radius)`, widens it to `float4` and copies it into the constant buffer's CPU mirror
`cStaticPropObjectInstanceData`:

```
lVar12 = *param_2                                   ; 12-byte static-prop records (x, z, radius)
*(float*)(mgr + 0x368 + i*0x10) = *(float*)(lVar12 + i*0x0c + 0)   ; x
*(float*)(mgr + 0x36c + i*0x10) = *(float*)(lVar12 + i*0x0c + 4)   ; z
*(float*)(mgr + 0x370 + i*0x10) = *(float*)(lVar12 + i*0x0c + 8)   ; radius
*(float*)(mgr + 0x374 + i*0x10) = 0.0f
```

in batches of at most **2048**
(`if (0x800 < remaining) batch = 0x800`, `memcpy` size `0x8000` = 2048·16, which is
`MAX_NUM_PROP_CONSTANTS` from `include/constants_prop.fxh:9,12`). The draw is
`(*(device+0xa0))(device, 6, 0, batchSize, 0)` with the technique-0 state block.

The records come from `FUN_141f028c0`, from the chunk's placed prop list
(`propGrid+0x1f8`, 0x18-byte chunk entries, each holding a prop container with virtual
`count`/`get`), one entry per placed instance:

```
lVar14            = instance
fVar2             = *(float*)(lVar14 + 0x40)          ; x
fVar28            = *(float*)(lVar14 + 0x48)          ; z
FUN_141d83200(*(lVar14 + 0x30) /*model*/, lVar14 + 0x40, &min2, &max2)   ; world AABB
halfX = (max2.x - min2.x) * 0.5 ; halfZ = (max2.z - min2.z) * 0.5
if ((instance_flags/*+0x78*/ & 4) || 0.4 <= (max2.y - min2.y) * 0.5)     ; keep tall / flagged
   radius = max(halfX, halfZ)
   push (x, z, radius) if the AABB overlaps the chunk rect
```

So the density is a sum of `1 - dist/radius` cones (saturated at 1 on a `unorm` target,
`ONE_ON_ONE_RGBA_BLEND_STATES(0)`, `prop_generate.fx:468`), one per **shipped placed prop**, with
the radius being the prop model's XZ half-extent and a keep-test of `flag&4 || height ≥ 0.4`.
Every input is shipped data (the `PropGrid` instances and their `.rdm` bounds); nothing is random.

Pass order (technique indices in `prop_generate.fx`: 0 `PropDensityDefault`, 1 `PropDensityVegetate`,
2 `PropDensityBlurH`, 3 `PropDensityBlurV`, 4 `PropGenerateInit`, 5 `PropGenerateObjects`):

```
FUN_141e949c0:  upload cbPropGenerate (rect only)  -> technique 0  gradients, per-batch instance draws
                                                   -> technique 1  vegetate, Dispatch(8,8,1)
                                                   -> technique 2  blur H, 6-vertex fullscreen
                                                   -> technique 3  blur V, 6-vertex fullscreen
FUN_141e952a0:  upload cbPropGenerate (all fields) -> technique 4  init, Dispatch(1,1,1)
                                                   -> technique 5  generate, Dispatch(ceil(count/8))
                                                   -> read back cGeneratedProps
```

Both density passes sample `cDensityMRT` and render into `RTT_PROP_DENSITY_MAP_BLURRED`, so the
manager rebinds the two surfaces of `RT_PropDensityMRT_0/1` (`manager+0x8368`/`+0x8370`) between
them; the exact ping-pong direction is **not** settled (§5.5).

### 3.3 `cbPropTerrainConstants` (`0xb0` bytes) per chunk

`FUN_141e945b0` fills `manager+0x260` with up to 32 material ids from the chunk's material records
(stride **0x120**, id at `+0x80`, skip when `+0x84 != 0`), pads the remainder with `0xffffffff`
(`MemsetBytes(manager + (n + 0x98)*4, 0xffffffff, (0x20-n)*4)`) and uploads 0xb0 bytes through the
same Map/copy path. This is the `cMaterials[MAX_NUM_MATERIAL_CONSTANTS]` the shader walks at
`prop_generate.fx:411-445`; material *slot* indices into it are what `GeneratedProp.Material`
returns, and the ground type of that material (from the material set) is what selects the prop.

---

## 4. What the viewer can and cannot derive

| value | derivable from shipped data? | where |
|---|---|---|
| `cTerrainSize` | **yes** | `rd3d GridWidth × UnitScale` (`Terrain/GridWidth`, `Terrain/UnitScale`) |
| `cChunkRectMin/Max` | **yes** | `WorldSize/8` chunk grid, `index·8` |
| `cCircleRadius` | **partly** | `<Radius>` shipped; the ×3.0/2.5/1.8/1.4/1.0 is the live Object quality |
| `cHexagonOffset`, `cCircleCount` | **yes**, from the two above | formulas in §2.3/§2.4 |
| `cThreshold*`, `cVegetateThreshold*` | **yes** | `prop_sets.xml` section floats `/255` |
| `cMatIDBlockSize` | **yes** | `Terrain/MaterialIDBlockSize` (field identity INFERRED) |
| density MRT contents | **yes** | the placed `PropGrid` instances + `.rdm` model bounds |
| `cMaterials` | **yes** | the island's material set, per chunk material records |

Implementation consequence: the pass is reproducible **deterministically** from shipped data plus
one printed setting (`CEngineSettings+0x8c`), and it is a *render* pass over a 128×128 RG target per
8-unit chunk, not a random scatter. This removes the reason the omission gave ("no combination
that is not invented").

---

## 5. Remaining UNKNOWN

1. **The per-instance props after the pass** — which `<Prop>` a generated position receives (the
   `<Probability>` draw), the `[MinScaleFactor, MaxScaleFactor]` scale, the yaw and the `<Colors>`
   palette entry. Located as work, not solved: `FUN_141f028c0` queues a 0x28-byte record per
   (chunk, section) at `propGrid+0x290` and `FUN_141efd4a0` consumes up to 6 per frame through
   `FUN_141f02fa0`, which reads the generated buffer (`*puVar9` = count, compared against `0x17f`)
   and creates/merges instances. `FUN_141e952a0` returns the generated buffer and its staging
   buffer (`0x8378`/`0x8390` vectors). Not analysed here.
2. **The writer of the material-record field `+0xbc`** (§2.5). Read location is proven, meaning is
   inferred from the shader's use of the same value.
3. **Which of `CPropManager+0x2e0` / `+0x2e8` is the `cbPropGenerate` wrapper.** The resolver writes
   the `cbPropGenerate` handle to `+0x2e0` (`141e91290 MOV [R14+0x2e0],RSI`, after
   `141e911c4 LEA RDX,[0x14520be20]`) and `cTerrainHeightTex` to `+0x2e8`
   (`141e90f44 MOV [RAX+0x2e8],R15`), yet the upload is
   `141e95639 MOV RCX,[RBP+0x2e8]` + `141e9557b LEA RDX,[RBP+0x2e0]`. The *data* is unambiguous
   (§0, `+0x310`, 0x48 bytes, `FUN_141f1cd50`), so this does not affect reproduction; it is an open
   detail of the resource wiring.
4. **The descriptor enums** in §3.1 (`+0x58 = 0xc`, `+0x60 = 0x200`, `+0x50 = 1`, `+0x54 = 2`) are
   recorded as read, not interpreted.
5. **The density ping-pong direction** (§3.2): which of `RT_PropDensityMRT_0/1` each of the four
   techniques 0…3 renders into. The two handles, their creation and their use by the two compute
   passes are proven; the surface rebinding between the blur passes is not.
6. **`FUN_141eff210` / `manager+0x1fb` gate** inside `FUN_141f028c0` (a second "post-process"
   branch exists under `manager+0x1fb != 0`); whether a normal island run takes it was not
   traced.

---

## 6. Scans run (for the absence claims above)

| claim | scan |
|---|---|
| no cbuffer field names in the exe | inventory `strings.tsv` grep for `cHexagonOffset`, `cCircleRadius`, `cCircleCount`, `cMatIDBlockSize` → **0 hits**; only `cbPropGenerate` (0x14520be20) and `cGeneratedProps` (0x14520bcc8) exist. Field names live only in the fxo RDEF. |
| no technique names in the exe | `strings.tsv` grep `PropGenerateObjects`, `PropDensityDefault/Blur/Vegetate`, `PropGenerateInit` → **0 hits** (techniques are selected by index 0…5). |
| find the two passes | byte scan `48 8B ?? 68 83 00 00` (`mov reg,[reg+0x8368]`, the density MRT field) over all sections → **8 hits**, all in `0x141e94a1d..0x141e95455` (i.e. `FUN_141e949c0`/`FUN_141e952a0`). |
| `+0xbc` writer | `89 ?? BC 00 00 00` (`mov [reg+0xbc],reg`) and `C7 ?? BC 00 00 00` over `0x141d0000..0x141f4000` → **0 hits**; the record is struct-copied or filled from `.text1` (not scanned). |
| no hexagon constant in `.rdata` | `fsearch 0.8660254` (9 hits, none referenced: `refs 145e57070` → 0 outside `.pdata`), `fsearch 1.7320508` (2 hits), `fsearch 0.4330127` / `1.1547005` (0 hits) → the lattice ratio is *computed* (`sqrtf(3.0)*0.5*0.75`), not stored. |
| callers | `refs 141e952a0` → `0x141f02e03` (inside `FUN_141f028c0`) only; `refs 141f028c0` → `0x141efd5b6` (inside `FUN_141efd4a0`) only; `refs 141efc6c0` (prop grid ctor) → `0x141dbe9a4`, `0x141dbedc3`; `refs 141dbe800` → `0x141c63848`, `0x141c63e76` (inside `ProcessSessionCreateTerrain`); `refs 141f1cd50` (constants upload) → `0x141e94aed`, `0x141e95640` (the two prop passes) only. |
| decompiled ranges | `corpus range 141e7f000 141ea0300` (173 functions, 0 failed) and `corpus range 141ef0000 141f10000` (362 functions, 0 failed), in `%TEMP%\opencode\annore\corpus\`. |

---

## 7. Reproduce

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 clone ghproj_anim ghproj_props
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props info

# the generate pass (all twelve stores, in order)
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props `
  disasm 141e95460 141e95650

# the cbuffer upload: 0x48 bytes from arg2+0x30
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props decomp 141f1cd50

# the chunk grid (cell 8) and its rect arithmetic
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props decomp 141efce70 --create
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props decomp 141f028c0
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props disasm 141f028c0 141f02960

# the density targets and the thread-group defines
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props disasm 141e8f960 141e8fae0
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props hex 145208cb0 0x80

# the section record and the thresholds' divisor
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props const 14550de68 14550d868 14550d700 14550d7ac 14550db48

# the density build (batch size 0x800, gradient records)
pwsh -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_props decomp 141e949c0
```

No build was run for this document and no renderer/loader file was changed: it is a report.
