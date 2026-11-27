# Anno 1800 — water, rivers, waterfalls and weather — what the game ships, and the port plan (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Survey only: nothing in `src/` changed. Every row was measured on `<game>\maindata` with
`RdaConsole find` (11 wildcards, 53,109 hits; raw list `%TEMP%\opencode\water-weather-files.txt`,
families `%TEMP%\opencode\water-families.txt`) and `RdaConsole filedb` on
`data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01_river_01.a7m`
(dump `%TEMP%\opencode\river-dump\`). Sample size for the island-document claims in §1: **one
island**. Superseded for the water grids and splines by §1b's population run (301/301 islands,
2026-11-08).

## 1. What exists in the game data

| effect | shipped source | evidence | viewer today |
|---|---|---|---|
| ocean surface | `data/shaders/fx/water_ocean.fx`, `constants_water.fxh`, `functions_water.fxh`, `water_physical_waves.fx`, `water_reflection.fx` | file list | colour/depth lerp + planar terrain reflection; no FFT waves |
| island water mask | `rd3d.data` `<WaterInfos>` `width 192 height 192 <map>` | river_01 dump, offset 18,178,261 | **not read** |
| island flow field | `rd3d.data` `<WaterFlow>` `192x192 <map>` (value pairs, e.g. `-31355 255`) | offset 18,401,697 | **not read** |
| rivers | `gamedata.data` objects with `<BezierPath><Path><BezierCurve>` knots (`p`, `i`, `o`, `w` width, `u0`) and a `<River><WaterColor>` (signed ARGB int, e.g. `-16573390`) | 32 BezierPath, 5 River on river_01 | **not read** |
| river/lake grids | `gamedata.data` `<Water>` and `<RiverGrid>` `x 384 y 384 <bits>` | offsets 3,507,853 / 3,557,601 | **not read** |
| inland water shading | `data/shaders/fx/water_inland_water.fx` (55,548 B), `constants_inland_water.fxh`, `water_cluster_flow.fx` | file list | **absent** |
| inland water passes | `"Render Inland Waters"` `0x141c39700 → 0x141e42270`, `"Inland Water SSR"` `0x141c393c0` (renderer `0x09`) | `docs/anno1800/engine/ENGINE-PASS-INVENTORY.md:190,263` | **absent** |
| flow/foam textures | `data/graphics/shared_textures/water/` (`water_flow_01`, `water_flow_large_foam(_norm)`, `water_flowmap_twirl01`, `water_normal`), `data/graphics/effects/water/` (`foam*`, `beach_foam`, `coast_waves`, `caustics`, `ripples`, `water_plane_0{1,2}_norm`, `water_animated`) | file list | **absent** |
| waterfalls | `data/graphics/effects/water/waterfall_*.cfg` (+ dlc06 `waterfall_01_darker`): `ConfigType MAIN` with **no mesh** (`MeshExtent 0`) and `<Particles>` children pointing at `.rdp` files (`waterfall_falling_white_new.rdp`, `…/waterfall/waterfall_falling_white_bottom.rdp`, …), plus `fallin_water_plane.rdm` | `RdaConsole read waterfall_01.cfg` | not drawn (particle-only object) |
| particles | 39 `.rdp` under `particles/water/`, ~85 total `.rdp` across data11–33 | `docs/anno1800/audit/ARCHIVE-FILES-2026-11-07.csv` | **no `.rdp` reader, no particle pass** |
| water models | `data/shaders/fx/model_water.fx`, water decals `data/graphics/effects/decals/water_decals/` (52), canal props `dlc06/graphics/props/water_canal/` (60) | file list | drawn as ordinary props/decals |
| underwater | `underwater.fx`, `underwater_builder.fx` | file list | absent |
| rain / storm / fog weather | ambient documents `data/config/engine/ambientsettings/local/moderate_01_uncle_rain.xml`, `…_rain_heavy.xml`, `…_jailer_fog.xml`, `fpp_storm_test.xml`; textures `effects/environment/rainstreak.dds`, `rainsplash.dds`, `rainsplash2_bump.dds`, `fog_*.dds`; `effects/clouds/weather*.dds`; pass `"CloudLayer/Rain/Snow"` (transparent phase, `docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md:406`) | file list | absent |
| snow | `posteffect_snowdrift.fx`, `functions_snow.fxh`, `terrain_arctic.fx`; `effects/water/snow.cfg` | file list | absent (arctic terrain textures are read as terrain materials) |

Which ambient the game applies for rain/fog (a session field, a quest trigger, a weather manager) is
**NOT FOUND** — the four `local/` files are the only weather-named ambients; tracing their loader is
part of step 6.

## 1b. Step 1 status

- Reader `src/IslandEditor.Sequence/IslandWater.cs`, command `SequenceCore --water-audit <game> [csv] [filter]`.
- Channels (shipped `functions_water.fxh:45-63`): `WaterInfos` = depth / coast waves / beach-vs-cliff /
  static foam; `WaterFlow` = flow dir X / flow dir Z / distance from coast / unused; both sampled at
  `positionWS.xz * cWaterInfoCoord`.
- Texture-format leads (strings only, `inventory\strings.tsv`): `0x1451f6610` "SessionWater m_pWaterInfoTex",
  `0x1451f6bc0` "SessionWater m_pWaterFlowTex", `0x14520d3f0` cWaterInfoMap, `0x1452bbbd8`
  MissingWaterInfolayer. Next: `refs` on the two texture-name strings to find the create call and its
  DXGI format, and the `cWaterInfoCoord` store.

### 1b.1 Population measurement — 301/301 islands, 0 failed (2026-11-08)

```
SequenceCore --water-audit "<game>" %TEMP%\opencode\water-audit-all.csv
```

Report: `%TEMP%\opencode\water-audit-all.csv` (301 data rows + 1 header) and
`%TEMP%\opencode\water-audit-all.log`. `islands 301  read 301  failed 0`.

| grid | islands | payload | sizes |
|---|---|---|---|
| `WaterInfos` (`rd3d`) | 301/301, non-zero bytes on 301 | 4 B/cell | 32²×28, 64²×105, 96²×41, 128²×13, 160²×82, 192²×29, 384²×3 |
| `WaterFlow` (`rd3d`) | 301/301 | 4 B/cell | same as `WaterInfos` |
| `World Water` (`gamedata`) | 301/301 present, non-zero on 299 | 1 bit/cell | 64²×28, 128²×105, 192²×41, 256²×13, 320²×82, 384²×29, 768²×3 |
| `RiverGrid` (`gamedata`) | 301/301 present, non-zero on 68 | 1 bit/cell | same as `World Water` |

Splines, read from `gamedata.data`:

| kind | paths | knots | islands | notes |
|---|---:|---:|---:|---|
| `River` | 521 | 8,217 | 114 | 500 knots carry `WaterColor` |
| `Lake` | 6 | 59 | 6 | — |
| `CoastLine` | 369 | 2,968 | 159 | — |
| other `BezierPath` | 2,214 | 17,766 | — | 204 `EditorObject` + 2,010 `GameObject` |

`0 malformed knot(s)` in every row. Waterfalls: 47 shipped asset records name a waterfall, 4,765
placements on 100 islands (3,093 `VisualObject` + audio spots).

**What this settles.** Inland water cannot be spline-only: **187 islands have non-zero
`WaterInfos` and no `River` spline at all**, and **295 of 301 have no `Lake` spline**. The 4-byte
water-info grid is the only water source present on the whole population, so a renderer built only
from Bezier paths would leave those islands without water. The splines remain authoring data and are
the only carrier of `WaterColor`.

**What it does not settle.** Which of the two the *renderer's* geometry comes from. In the
`INLANDWATER_CREATE` (`0xa4`) chain, `0x141c65c70` looks the object up by id in the render
interface's table (`+0x178`/`+0x180` pointer vector, `+0x190` parallel byte array; check at
`0x141c65cb4` `and cl,0x1f` / `0x141c65cb7` `cmp cl,0xc`) and only then calls `0x141e77310`.
Note that **`0xc` here is the handler's own category byte, not the object-type id**: the type
space used to choose a class is `0..0x26` (`FUN_141d1d0b0`, jump tables at `0x141d1d430` /
`0x141d1d450`, only 7 types have their own constructor and everything else, including `0xc`, falls
through to `RenderObjectFactoryCreate 0x141c3dd70`, where water is `0x1c`). `0x141c3dd70` is itself
a virtual: **`NFW`'s `ZDU`-subobject vtable `0x1451f18f0` slot 1** (BN:
`.?AVNFW::.?AVZDU::VTable {for .?AVNFW}::vFunc_1`, ref at `0x1451f18f8`). That table is 4 slots:

```
0x1451f18f0  [0] 0x141c3e920
0x1451f18f8  [1] 0x141c3dd70   <- the factory
0x1451f1900  [2] 0x1443d7da0   abort()
0x1451f1908  [3] 0x1443d7da0   abort()
```

Signature `(this, uint8 type)`, switch bound `cmp rdx,0x27` (40 types); 4 code refs
(`0x141d1d416` call, `0x141d37db7`, `0x141d57e8e`, `0x141d1ddb0`). The switch table is
**`jump_table_141c3e874`** — `.text 0x141c3e874`, 35 refs, readable:

```
0x141c3dd94  lea rdx,[_dos_header]              ; rdx = image base
0x141c3dd9b  mov ecx,[rdx + type*4 + 0x1c3e874] ; 40 RVAs
0x141c3dda2  add rdx,rcx
0x141c3dda5  jmp rdx
```

| type | case | type | case |
|---|---|---|---|
| 0,2,3,4,5,6,0x26 | `0x141c3e85a` (returns `r14`, no object) | 0x0c | `0x141c3e128` |
| 0x01 | `0x141c3dda7` | 0x1b | `0x141c3e215` |
| 0x07 | `0x141c3e7ff` | **0x1c (water)** | **`0x141c3e233`** |
| 0x08 | `0x141c3defe` | 0x1d | `0x141c3e327` |
| 0x09 | `0x141c3ddc5` | 0x1e | `0x141c3e50b` |
| 0x0a | `0x141c3df1c` | 0x1f | `0x141c3e529` |
| 0x0b | `0x141c3dde3` | 0x20 | `0x141c3e581` |
| 0x0d | `0x141c3e146` | 0x22 | `0x141c3e6ae` |
| 0x0e | `0x141c3e164` | 0x25 | `0x141c3e7c9` |
| 0x0f | `0x141c3e1f7` | 0x27 | `0x141c3e841` |
| 0x10 | `0x141c3e7e4` | | |

The water case `0x141c3e233` allocates **`0xe8`** bytes (`0x141c3e233 mov ecx,0xe8` — the earlier
`0xe8` figure was right; a `0x4b8` reading came from misaligning BN's ref list, and `0x1d` is the
`0xb8` case). Its construction:

```
0x141c3e233  mov ecx,0xe8              ; operator new
0x141c3e244..0x141c3e26a  write vtables at +0 and +8 (two bases)
0x141c3e26e  mov ecx,0x20              ; sub-object
0x141c3e273  call 0x1443d5968
0x141c3e286..  vtable at +0, zeroed to +0x20 ; stored at [rbx+0x10]
0x141c3e2ac  lea rcx,[rbx+0x30]
0x141c3e2c3  mov edx,0x18 ; lea r8d,[rdx-0x15] (=3)
0x141c3e2cc  call 0x1443d612c          ; three vectors, 0x18-byte elements, at +0x30
0x141c3e2d2..  zero +0x80..+0xcf, byte [rbx+0x80]=0
0x141c3e2ff  mov qword [0x1462bc7b0],rbx
0x141c3e306..  [rbx+0x78]=0, [rbx+0xd0..+0xe0]=0
```

So the water object is a **container of three 0x18-stride vectors at `+0x30`/`+0x48`/`+0x60`**, with
a 0x20-byte sub-object at `+0x10` and a byte flag at `+0x80`.

Its vtables, as written by the ctor (`lea` targets computed from the instructions):

| slot | vtable | slot 0 |
|---|---|---|
| `[obj+0]` | `0x145207eb0` | `0x141e76e80` — the **deleting destructor** |
| `[obj+8]` | `0x145207f48` | `0x141e77810` |
| `[obj+0x10]` | `0x145203a10` | `0x141f23110` |

The destructor `0x141e76e80` is the size/vector proof: `mov edx,0xe8` before `operator delete`,
and `0x1443d619c(obj+0x30, 0x18, 3, dtor)` — the *destructor* counterpart of the ctor's
`0x1443d612c` — iterating exactly three 0x18-byte `std::vector` objects. Because slot 0 is the
destructor, the class has no other meaningful virtuals, so the code that **fills** the three lists
is a free function that receives the manager; it cannot be found from the vtable.

**The consumer is `0x141e422b9`** (inside the same pass family as the `Render Inland Waters` entry):
it sets `esi = 0x30`, then loops `ebx = 0..2`, `add esi,0x18`, taking `[rcx+rsi]` / `[rcx+rsi+8]`
(begin/end of each vector) and calling `0x141e42910(rbp, bl, r8d, …)` per vector. `0x141e420ca`
walks a separate vector at `+0x10`/`+0x18` and dereferences each item's `+0x80` byte. All 14 refs to
`0x1462bc7b0` are accounted for: **one writer (the ctor) and 13 readers in `0x141e414d0..0x141e423c0`**
— so the code that *fills* the three vectors must receive the object as an argument, not through the
global.

Each case body also writes the new object's `DABU`/`ZJ5` base vtables (BN types the target `arg_20`
as `DABU::VTable***`), so the factory builds a multiple-inheritance object.

### 1b.3 Consumer side: the water lists are page lists (2026-11-08)

`0x141e422b9` loops the three lists and calls `0x141e42910(manager, index, …)`. Inside it, the list
is addressed by `(index+2)*3` — 6, 9, 12 qwords, i.e. offsets `0x30`/`0x48`/`0x60` — and counted with
`sar 3`, so **the element size is 8 bytes** (a pointer):

```
141e42ac6  movzx eax,r12b            ; index 0..2
141e42aca  add rax,0x2
141e42ad0  lea rdx,[rax+rax*2]       ; (index+2)*3
141e42ad2  mov rax,[0x1462bc7b0]
141e42ade  mov rcx,[rax+rdx*8+8]     ; end
141e42ae3  sub rcx,[rax+rdx*8]       ; - begin
141e42ae7  sar rcx,3                 ; count = bytes/8
```

Per element it reads a packed extent at `+0xac` and allocates `W*H`:

```
141e42dea  mov eax,[rcx+0xac]        ; rcx = element pointer
141e42df9  shr r9d,0x10              ; W = high 16
141e42e00  movzx eax,ax              ; H = low 16
141e42e03  imul r9d,eax              ; W*H
141e42e13  call [r10+0xa0]           ; (r15, 2, W*H, 0, 0)
...
141e42e1c  (non-square) call [rax+0xa8]  ; (r15, W, H, 0, 0)
141e42e3d  (count only) call [rax+0x98]  ; (r15, count)
141e42e4b  add r13,0x8               ; next element
```

`0xa0` = area, `0xa8` = 2-D, `0x98` = 1-D: an allocator/resource interface. After the loop the
temporaries are released (`[rbx+0x130]` via `[rax+0x30]`, then zeroed with `[rbx+0x168]`,
`0x141e42e91..0x141e42eb0`), where `rbx` came from `[0x1560 + tls]` — the per-thread render context
that the same function gates on with the `[tls+0x14]` byte.

**Conclusion (PROVEN for the shape, INFERRED for the pointee class):** the water manager holds
**three lists of 8-byte page pointers**, and the submit path allocates one `W×H` resource per page.
Nothing in this path reads knot/tangent data, so a spline-lofted mesh is inconsistent with the code;
the water geometry is **page-based**. The remaining inference is the class of the pointee that
carries the 16:16 extent at `+0xac`.

### 1b.4 UNKNOWN — who fills the three lists (tried-list, 2026-11-08)

Stated as UNKNOWN, not as a finding. Everything below was read in the binary:

| probe | result |
|---|---|
| all refs to `0x1462bc7b0` in `.text` | 14 — **one writer** (the ctor `0x141c3e2ff`) and 13 readers |
| manager ctor `0x141c3e233` | only writes vtables, a 0x20-byte sub-object and three **empty** vectors |
| manager dtor `0x141e76e80` | confirms `0xe8` and `0x1443d619c(+0x30, 0x18, 3)`; **slot 0 only**, no filler |
| vtables `0x145207eb0` / `0x145207f48` / `0x145203a10` | only two `lea` refs each in `.text` — ctor and dtor |
| three `create(0x1c)` sites `0x141cd4b65`, `0x141e0dc4d`, `0x141e7285c` | a **different** factory: `edx=0x1c`, then 28 bytes written at the new object's `+0..+0x1b`, which would overwrite the manager's vtables — so these build 28-byte descriptor records, not the manager |
| all 25 callers of `vector<void*>::resize 0x1402479a0` | none passes `lea rcx,[x+0x30/0x48/0x60]` |
| manager creator | only `0x141c3dd70` case `0x1c`; no direct caller in `.text` passes type `0x1c` through that switch |

So the lists are filled by code that receives the manager as an argument, and that code is not
reachable from the global, the vtables, the ctor/dtor or the three `create` sites. The remaining
possibilities are a boot-time table walk and `.text1`; both are outside what a static `.text` scan
can settle. **No viewer behaviour depends on it** — the viewer reads the shipped `WaterInfos` grid.

Corrected claim: an earlier interim reading of this session called the three `create(0x1c)` sites
"the manager's creators". That is withdrawn; the 28-byte write at `+0` contradicts the manager's
vtables at `+0`/`+8`.

### 1b.2 The table writer — found (2026-11-08)

The `+0x178`/`+0x190` table is filled by **`0x141c54a60`** `SetObject(interface, id, ptr, kind)`:

```
0x141c54a77  lea rsi,[rcx+0x178]      ; &objects
0x141c54a99  lea r15d,[r14+1]         ; id+1
0x141c54aad  call 0x1402479a0         ; grow objects to id+1
0x141c54ab5  lea rcx,[rbp+0x190]      ; &types
0x141c54abc  call 0x140092240         ; grow types to id+1
0x141c54b0d  mov [r10+r14*8], r13     ; objects[id] = ptr
0x141c54b1d  mov byte [r14+rax], r12b ; types[id]  = r9b   <- the category byte
```

The byte is **argument `r9b`**, which is why no literal store to `[object+0x190]` exists anywhere
in `.text`. All **22** registration sites, with the kind they pass:

| site | kind | site | kind |
|---|---|---|---|
| `0x14110841b` | 6 | `0x141c633d6` | **0xc** |
| `0x141c55002` | 3 | `0x141c65cf5` | 0xa (the water body from `0xa4`) |
| `0x141c5cfcc`, `0x141c5d0dc` | 4 | `0x141c65f46` | 7 |
| `0x141c5da1a` | 0x10 | `0x141c666ba` | 5 |
| `0x141c5dc2e` | 0x11 | `0x141c68254` | 6 |
| `0x141c5ddd2` | 9 | `0x141c6a6ac` | 0xe |
| `0x141c5f763` | 0 | `0x141c6ab9f` | 0xf |
| `0x141c623b6`, `0x141c6314c` | 1 | `0x141d09561` | 8 |

The single kind-`0xc` registration, and therefore the object the `0xa4` handler consumes:

```
0x141c633b9  mov rcx,[0x1462bc740]    ; singleton
0x141c633c0  call 0x141e96c20         ; new 0x118-byte object, vtable 0x1451f4d98
0x141c633ca  mov r9b,0xc
0x141c633d6  call 0x141c54a60         ; SetObject(id, object, 0xc)
```

**Next: `0x141e96c20`** — it allocates `0x118` bytes, writes vtable `0x1451f4d98`, initialises a
`std::string` at `+8` and a list at `+0x28`, then takes `(singleton, id, arg3)`. Reading it is what
decides spline vs grid for the water mesh.

**Texture build (`WATER_INFO_UPDATE` `0xa0`, read 2026-11-08).** `0x141c4d0bd` → `0x141c65a10` → `0x141d19000`:
each 4-byte cell is copied unchanged (`141d191a3`/`141d191ae`), at `(x >> 1, z >> 1)`, and `0x141d193b0` creates one mip of
format id 6, `RF_R8G8B8A8` (`141d19444`). This closes the "int16 → four channels" question: there is no conversion.

**Viewer status.** `WaterInfos` is uploaded as `cWaterInfoMap` and `r` drives `viewDepthRange` (`water_ocean.fx:454`).
`g`, `b`, `a`, `WaterFlow` and the splines are still not consumed.

## 2. Order of work (each step: all-island gate, omission baseline, frame compare)

1. **Reader, no rendering.** Read `WaterInfos`, `WaterFlow` (rd3d) and `River`/`Lake`
   `BezierPath`s, `Water`, `RiverGrid` (gamedata) for **every** island; CSV of counts per island.
   Decode the `WaterInfos`/`WaterFlow` value meaning from `water_inland_water.fx` /
   `functions_water.fxh` (which sampler reads them, which channel), not from the preview.
2. **Inland water surface.** Port `water_inland_water.fx` + `constants_inland_water.fxh` as a pass
   in the slot of `"Render Inland Waters"`.

   **Correction (2026-11-08, corpus + Binary Ninja HLIL).** `0x141e42270` is the **pass body** of pass
   46, *Render Inland Waters* (`ENGINE-PASS-INVENTORY.md:263`) — it is the **consumer**, not the mesh
   builder. The old "find the builder from `0x141e42270`" wording was wrong.

   **The chain is now closed (2026-11-08, corpus decompilation + instruction-level confirmation).**
   Every arrow below has an address and a line; nothing here is inferred from naming.

   *The object.* `RenderObjectFactoryCreate 0x141c3dd70` case `0x1c`:

   ```
   puVar6 = HeapAllocate(0xe8);                                    // 0xe8 = 232 bytes, NOT 0x188
   *puVar6 = &UNK_145207908; *puVar6 = &UNK_145207eb0;             // vtable @ +0x00
   puVar6[1] = &UNK_1451fd280; puVar6[1] = &UNK_145207f48;         // vtable @ +0x08
   puVar6[2] = <0x20-byte helper, vtable 0x145203a10>;             // +0x10
   FUN_1443d612c(puVar6 + 6, 0x18, 3, FUN_140053fc0, FUN_1400afaa0);  // 3 vectors @ +0x30
   puRam00000001462bc7b0 = puVar6;
   ```

   `FUN_1443d612c(dst, 0x18, 3, ctor, dtor)` is the MSVC *vector constructor iterator*: **three
   0x18-byte `std::vector`s at `+0x30`, `+0x48`, `+0x60`.** This is confirmed independently by the
   consumer arithmetic (`[+8] - [+0]`, `sar 3`, stride `0x18`, loop bound 3 in `0x141e42270`), so the
   three groups are established from both ends. Field map, each row backed by an instruction:

   | offset | meaning | evidence |
   |---|---|---|
   | `+0x00`, `+0x08` | two vtables (`0x145207eb0`, `0x145207f48`) | case `0x1c` stores |
   | `+0x10` | 0x20-byte helper (vtable `0x145203a10`) | case `0x1c` stores |
   | `+0x18/+0x20/+0x28` | free list of water bodies + count | `0x141e77310` head/tail/count |
   | `+0x30/+0x48/+0x60` | **three vectors of water-body pointers** | `FUN_1443d612c` ×3; pass loop |
   | `+0x78` | material/technique object | `BeginTerrainTechnique(lVar16=b7b0+0x78,0)` |
   | `+0x80` | byte "ready" flag | `cmp byte [b7b0+0x80],0` |
   | `+0x88` | constant-buffer object (`+0xe9 & 1`) | `0x141e41870` |
   | `+0x90` | target/technique object | `0x141e420b0` (`call [rax+0x10]`) |
   | `+0xa8..+0xc8` | world rect + `1/w`, `1/h` (water CB) | `0x141e41870` copies 6 floats |
   | `+0xd0` | reflection render target, `(x+0x7f)&~0x7f` | `0x141e77570` (`0xb0` create) |
   | `+0xd8` | second texture, `CreateTextureFromResourceDesc` | `0x141e41340` |
   | `+0xe0` | byte enable flag | `cmp byte [b7b0+0xe0],0` |

   *The consumer.* `0x141e42270` resolves three separate globals — `0x1462bc748`
   (`call [rax+8]`, feature query), `0x1462bc650` (object with a `+0x30` element carrying a `+0x151`
   byte flag), and `0x1462bc7b0` (the object above) — then loops `ebx = 0..2`, `rsi = 0x30`,
   `rdi += 4`, calling `0x141e42910(pass, ebx, table[ebx])` once per **non-empty** group. `0x141e4237a`
   is the same loop with the constant `4` instead of the table.

   *The water body (`0x70` bytes).* Allocated from the manager's free list and initialised by
   `0x141e77310` (BN signature `(int64_t arg1, void* arg2, int128_t* arg3, int32_t arg4,
   int32_t* arg5)`; `arg2` = container, `arg3` = descriptor, `arg4` = **count**, `arg5` = **vertex
   array, `int32_t*`**). Stride proven at `0x141e77380: lea rax,[rcx+0x70]`:

   | offset | init value | meaning |
   |---|---|---|
   | `+0x14` | `0xff031c32` | colour/flags default — **code default, not game data** |
   | `+0x18` | `3` | layer/tier count default |
   | `+0x1c` | `1.0f` (`0x3f800000`) | scale default |
   | `+0x24/+0x28/+0x2c` | `+FLT_MAX` ×3 | AABB min |
   | `+0x30/+0x34/+0x38` | `-FLT_MAX` ×3 | AABB max |
   | `+0x40/+0x48/+0x50` | `0` | vertex buffer (vector) filled by `FUN_141e3e3e0` |
   | `+0x58/+0x60/+0x68` | `0` | second buffer slot |
   | `+0x18` (head) / `+0x20` / `+0x28` | free list | on the **manager**, not the body |

   `0x141e77310` then pushes the body into `[container+0xa0]`, sets `[owner+0x38] = 1`, and calls
   `FUN_141e3e3e0(body, desc, count, vertices)`. Afterwards `body[0]` (a pointer) has
   `[body[0]+0xa0]→+0x38 = 1` — a "dirty/ready" flag on the owning chunk.

   **Rule compliance:** `0xff031c32`, `3` and `1.0f` are **engine code defaults**. They are what a
   freshly allocated body holds before any data arrives — they are *not* the river colour. The shipped
   colour is `<River><WaterColor>` in `gamedata.data` (signed ARGB int; `-16573390` on `river_01`),
   which is a different value from `0xff031c32` (signed `-16442318`). Any viewer code that rendered
   `0xff031c32` as river water would be using a code default as content, which `AGENTS.md` forbids.

   *The vertex format.* `.rdata` at `0x145f24520` holds the shipped **vertex-format registry**: **25**
   interleaved `{char* name, char* format}` pairs, extracted to
   `docs/anno1800/engine/engine-vertex-formats.tsv`. The count is proved by the consumer's loop bound,
   `0x141d4cf62 cmp r9d,0x19`, and by reading all 25 pairs; the first extraction stopped at 23 and
   missed `StreetTangentVertex` (`0x5f24610`, `G3f_B3f`) and `DClusterVertex` (`0x5f246a0`,
   `P1d_T1d`). The format field is the qword at entry `+8`
   (`0x141d4d01e mov rdx,[0x145f24520 + 2*index*8 + 8]`). The water entries are:

   ```
   InlandWaterVertex      P3f_T4b_T4b_T4b_T2f_T3f_T1u     46 B (computed)
   OceanVertex            P2f                             8 B
   WaterVertex            P2f                             8 B
   WaterParticleVertex    P2f                             8 B
   UnderwaterVertex       P3f                            12 B
   ```

   Read as position 3 floats, three 4-byte attributes (the flow / foam / mask channels), a 2-float
   UV, a 3-float term, and one 16-bit value. **The format string is shipped data; the byte totals are
   my arithmetic** from `f=4, h=2, u=2, d=8, b=c=1`, not values read from the file, and the TSV header
   says so. `u=2` is not a guess: `NuggetsVertex` must total the **proven** 16-byte `.tmc` terrain
   stride (`141ddf2dd` / `141ddf2e3`), and the shipped technique declares
   `VertexLayout = NuggetsVertex`, which fixes `C4u` = 8 B = 4 × uint16. `InlandWaterVertex` has no
   proven consumer stride, so its 46 B is **INFERRED** from that same unit rule (the earlier 48 came
   from a wrong `u=4`). The ocean surface and its quads are `P2f` — position-free UV quads, consistent
   with an FFT-displaced screen-space plane rather than a world-space mesh.

   The registry has exactly **one** code reference in `.text`: `0x141d4cf01` — the vertex-declaration
   lookup. That is the join point if a layout ever needs to be traced into the mesh builder.

   *Open mismatch.* `FUN_141e3e3e0` scans the copied blob with a **7-dword (28 B)** stride in one
   branch and **9-dword (36 B)** in the other, and neither is `48`. So either the message descriptor
   picks a different declaration than `InlandWaterVertex`, or the copied blob is a compact
   intermediate that the render path expands. **Do not assume 48 B in the viewer** until that is
   settled — this is a declared format plus two observed strides that do not yet agree.

   *The registry the handlers index.* Every `Process*` case resolves its object the same way, verified
   in two handlers (`ProcessSessionCreateTerrain 0x141c63620` and the water body `0x141c65c70`):

   ```c
   if (index == -1) obj = *(void**)(0x1462bc740 + 0x10);       // default object
   else if (index < (count = (reg[+0x180] - reg[+0x178]) / 8)) {
       tag = reg_bytes[+0x190][index];                          // parallel byte array
       if (tag & 0x20) return;                                  // skip flag
       if ((tag & 0x1f) == 0xc) obj = reg_ptrs[+0x178][index];  // tag 0xc = session
   }
   ```

   The entry is a **session**, not an island: `ProcessSessionCreateTerrain` logs
   `"Creating terrain for session '{}'\n"` (`0x1451e5228`) reading a `std::string` at `object+0x48`
   (SSO test `0xf < [obj+0x60]`), then calls `FUN_141dbe800(session, worldSizeX, worldSizeY)`.
   `0x141c54a60` writes this registry (tags = kind, water = `10`).

   The handler family is named by the engine's own log strings in one `.xtext` block — the reliable
   symbol source per `AGENTS.md`:

   | handler | log string |
   |---|---|
   | `0x141c63620` | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` (`0x1451e51f0`) |
   | — | `ProcessSessionCreate` `0x1451e5160`, `ProcessSessionDelete` `0x1451e51a8`, `ProcessSessionDeleteTerrain` `0x1451e5250`, `ProcessSessionCreateEmptyIsland` `0x1451e52b0` |

   Source file from the same block: `...\RenderEngine\Common\RenderInterface.cpp` (`0x1451e5050`).

   *The producers.* The only **write** to `0x1462bc7b0` in the whole binary is `0x141c3e2ff` inside
   case `0x1c` (RIP-relative store of `rbx`; 24 references total, all others read). The water bodies
   inside the three vectors are created by:

   ```
   0x141c65c70                          submit-by-index: tag = flags & 0x1f, 0x20 = skip;
                                        tag == 0xc  -> object from [param_1+0x178][index]
                                        else        -> default from [0x1462bc740+0x10]
        -> 0x141e77310                 alloc 0x70-byte body from the free list (+0x18/+0x20/+0x28),
                                        push into [container+0xa0], then
        -> FUN_141e3e3e0(body, desc, count, vertices)
                                        body+0x40 = alloc(count); MemcpyBytes(from vertices);
                                        then AABB: +0x24..+0x38 over the vertex blob
                                        (stride 7 floats when desc[0]==1, else 9 floats)
        -> 0x141c54a60(renderer, id, body, 10, x)      kind 10 = "inland water body"
   ```

   `FUN_141e3e3e0` is the only place the geometry leaves the caller's hands, and it **copies a
   caller-supplied blob** — it does not generate a spline or sample `WaterInfos`. So the decision
   "spline ribbon vs `WaterInfos` grid" is made **one hop earlier**, by whoever calls `0x141c65c70`
   with that vertex buffer. `0x141c65c70` has exactly two direct callers: `0x141c4d5c2` and the
   relocated twin `0x14f8ee2dd` (`0x141c65d10` is a `jmp 0x14f8fbb80` trampoline, and
   `FUN_14f8fbb80` contains the same `FUN_141e3e3e0` call). **That is the next and last address to
   read.**

   *Correction on the slot.* `call qword [reg+0x38]` is **not** a reliable signature for
   `Create(type)`. On `rd3d::CMessageQueue` (vtable `0x1451f1a60`) `+0x38` is *append(size, data)*, so
   the 24 slot-`0x38` calls inside engine-referencing functions all pass byte counts
   (`0x40`, `4`, `8`, `0x58`, `0xc`, `0x18`, `0xff`). The earlier note that the type-dispatch caller
   "must be found through slot `0x38`" was wrong; the factory is reached as `obj->vtable[7]` with a
   computed type, and the object is best identified through its global and its consumer, which is what
   the table above does.

   The message fields are read by the archive at `[rdi+0xa8]` via `vtable[0x50]` — the command-stream
   deserialiser — and the last four become the water-body call. `ProcessRenderMessage 0x141c46150`
   (55,876 B; Ghidra `DECOMP FAILED`) dispatches through the table at `0x141c53648`, whose entries are
   **image-base-relative RVAs** (`entry + 0x140000000`):

   | opcode | case entry | note |
   |---|---|---|
   | `0xa3` | `0x141c4d450` | |
   | **`0xa4`** | **`0x141c4d4a9`** | **create inland water body**; code ends `ret` at `0x141c4d5d6` |
   | `0xa5` | `0x141c4d5d7` | starts `xor ebx,ebx` — exactly the instruction after that `ret` |

   **Opcode confirmed twice, independently.** The shipped render-message **name table at
   `0x1451f0d10`** (8-byte `char*`, the address `AGENTS.md` already cites) is indexed by the same
   opcode:

   | opcode | name (shipped table) |
   |---|---|
   | `0x81` | `SESSION_CREATE_TERRAIN` |
   | `0xa0` | `WATER_INFO_UPDATE` |
   | `0xa1` | `WATER_CHUNKS_UPDATE` |
   | `0xa2` | `WATER_SET_DESC_FFT` |
   | `0xa3` | `WATER_SET_WATER_INFO_DEBUG_MODE` |
   | **`0xa4`** | **`INLANDWATER_CREATE`** |
   | `0xa5` | `INLANDWATER_UPDATE` |
   | `0xa6` | `INLANDWATER_DELETE` |
   | `0xa7` | `INLANDWATER_SET_HEIGHT_OFFSET` |

   Method 1 (computed): jump-table entry `0xa4` → `0x141c4d4a9`, whose body builds the water body.
   Method 2 (data): the name table calls `0xa4` `INLANDWATER_CREATE`. Method 3 (corroboration):
   `0x81` reads `SESSION_CREATE_TERRAIN`, matching the independently established
   "`0x81` = session-create-terrain" in `AGENTS.md`. The water messages are contiguous `0xa0`–`0xa7`
   in both enumerations. **A first pass used the wrong table base (`0x1451f0c00`, off by `0x22`
   entries) and produced a contradiction; the base was corrected to `0x1451f0d10` and the three
   anchors then agreed.** The payload is `{int32 id, ptr desc, int32 count, ptr vertices,
   int32 index}`, read as five handle resolutions (`call [rax+0x50]` on `[rdi+0xa8]`).

   `0x141c54a60(void* reg, int32_t index, int64_t object, char kind)` is the **render-object
   registry insert** (BN signature): `lea rsi,[rcx+0x178]` → grow to `index+1` → `ptrs[index] =
   object`, `tags[index] = kind`. Kind `10` is the tag for an inland water body. `0x141c65c70`
   conversely *reads* `ptrs[i]` with `tag & 0x1f == 0xc` (skip when `tag & 0x20`) as the **source**
   object, builds the water body from it, and registers the result at the message's own id.

   **Still open: the poster of `0xa4`.** Three scans now bound the problem:
   (a) `mov edx,0xa4` / `push 0xa4` / `mov eax,0xa4` in `.text` (115 hits) — no site followed by a
   `call [reg+0x30]`; (b) the post helper `0x141c5a060` has only **two** callers
   (`0x1402885d8`, `0x1411763a8`) and passes a **computed** 16-bit opcode (`movzx edx, ax` after
   `FUN_1408949c0` / `FUN_1402a84a0(…,5)`); (c) `AGENTS.md`'s own worked example `FUN_1411762d0`
   shows the same computed form. So the opcode is not a literal at the post site. These are negative
   results about those encodings, not a claim that no poster exists.

   **New evidence (2026-11-08, Binary Ninja HLIL).** `FUN_141e423e0` is the inland-water **constant
   binder**: it guards on `*(arg2+0x150) != 0`, resolves `cInlandWaterClusterFlowTex` through
   `sub_14004f950`, then walks two vectors (`arg2+0x108..+0x110` and `arg2+0x138..+0x140`) applying the
   handle with `sub_14004e920(obj+8, &handle)` (fallback `sub_141e676e0`). The name says **cluster**, so
   inland water has at least three candidate organisations — spline ribbon, `WaterInfos` grid, or a
   cluster list — and this function is a binder, not the geometry builder. Note: the string is **not**
   in the Ghidra corpus (0 hits); BN resolved it, which is exactly where a second decompiler earns its
   place.

   **Search log (2026-11-08).** The engine singleton is `0x1462d7748` (set by the `ZDU`
   constructor `0x141c376e0` at `0x141c37783`); the active variant is stored at `0x1462d7888`
   by the factory `0x141c43a20` (mode 0 → `ZFH` vtable `0x1451f3fb8`, mode 1 → `ZIX`
   `0x1451f5638`). The engine has a manager array at `+0xf0` (40 × 0x28) and a renderer array
   at `+0x230` (26 × 0x28); `0x141c41305` walks the managers calling `vtable[0x50]`.

   The obvious hunt — `mov edx,0x1c; call [reg+0x38]` — produced three sites
   (`0x141cd4b6d`, `0x141e0dc55`, `0x141e72864`), but all three copy exactly **0x1c bytes**
   into the result, so `0x1c` there is a **byte size, not the factory type**. **Closed:** see
   *Correction on the slot* above — the factory is a virtual `Create(type)` reached with a computed
   argument, and the object was instead identified through its single writing store and its consumer.
3. **Flow and foam.** `water_cluster_flow.fx` + the `shared_textures/water` flow/foam maps.
4. **`.rdp` reader + particle pass.** Needed for waterfalls, spray, smoke, fog banks and rain.
   Format first (header is pseudo-XML; `RdaConsole inspect` on all ~85 files).
5. **Waterfalls.** `waterfall_*.cfg` particles + `fallin_water_plane.rdm` with `model_water.fx`.
6. **Weather.** Find the weather ambient selector in the exe, then `"CloudLayer/Rain/Snow"`,
   `rainstreak`/`rainsplash`, fog; snow via `functions_snow.fxh` / `posteffect_snowdrift.fx`.
7. **Ocean completion.** FFT waves (`cUVScale`/`cUVOffset` stores still unrecovered), sky in the
   reflection, props in the reflection (in progress).
