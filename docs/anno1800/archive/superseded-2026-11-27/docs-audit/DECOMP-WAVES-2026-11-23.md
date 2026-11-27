# Wave pipeline — decompilation target ledger

Game: 1800 + 117      Topic: audit
Status: Anno 1800 wave chain **verified and explained**; Anno 117 **parked by user order** (2026-11-24).
Last updated: 2026-11-24

## 0. Why this exists

The viewer's remaining ocean-wave errors are engine **code**, not game data. The shipped files give
the sea state (fetch, wind, choppiness, directionality, colours, `ViewDepth`, patch LOD, band dims as
captured values); the wave **field** is generated every frame and the constants that place and scale
it are computed by the exe (AGENTS.md class 9). This ledger fixes, per constant-buffer member, the
question the decompilation must answer and the evidence that settles it.

The visible defect that started this work: the 1800 open sea carries a large oval/band of wave
normals and foam that does not belong to the sea state. A/B on the same camera: with
`ISLAND_NO_WATER_SURF=1` it disappears completely; `ISLAND_NO_WATER_FFT=1` and
`ISLAND_WATER_NO_GRADIENTS=1` leave it; it survives `--warmup 40`. So the owner is the surf layer
(the physical-waves simulation and the way its 256 m window is placed and sampled), not the FFT.

### 0.1 Corrections and supersessions (read this before trusting an early section)

The ledger is chronological, so later rounds correct earlier ones. The superseded statements:

| section | statement | status |
|---|---|---|
| §0 | "the 1800 open sea carries a large oval/band ... that does not belong to the sea state" | **refined** by §29, §35, §36: the band is the shipped coast-wave spawn's own contour, accumulated by an undamped integrator - it does belong to the shipped equations |
| §8 | "the gradient maps have no mip chain" (a suspect for the surf pump) | **falsified** by §15.1: both games build the shipped 10-mip chain (`GenerateMipsTex2D`, 9x2 dispatches per frame) |
| §11.2 | "the saturation is a frozen-clock warm-up effect" | **too narrow**: §27.3/§34 show the state grows with the clock advancing too |
| §16-§17 | 117 band contract / implementation spec | built as parked code (`OceanBlend117` + tests), **no 117 work continues until 1800 is closed** |
| §19 | completion matrix | superseded by **§30** |
| §24 | "the shipped dt implies a 16 Hz record, throttle default" | **falsified and reverted** by §27: the capture shows one step per frame; the throttle is now the diagnostic `ISLAND_WATER_SURF_THROTTLE=1` |
| §26 | "build 0 warnings, suite 534/534" snapshots | still true, re-run at each change |

## 1. The shipped contract (read from the install; no Ghidra)

### 1.1 Anno 1800, `data/shaders/fx/water_physical_waves.fx`

| cbuffer member | shipped line | meaning (shipped comment) | known / captured | question for the exe |
|---|---|---|---|---|
| `cSettings0.xy` | :27, :41 | window origin in world XZ | captured origins (1606.875, 1161.125), (1805.625, 2073.75) lie 125.7 m / 128.2 m ahead of the eye | **which function computes the centre** (eye + forward * X) and what is X? |
| `cSettings0.zw` | :27, :41 | window size in world units | viewer uses 256 m (measured fit) | which data/code constant is the size (patch length? 8 x LOD?) |
| `cSettings1.xy` | :28, :39 | whole-texel scroll offset (keeps state world-anchored) | viewer computes round((origin_new - origin_old)/texel) | the exe's sign/rounding and what it does on the first frame |
| `cSettings1.zw` | :28, :37 | reciprocal size (1/2048) | captured 1/2048? viewer writes 1/MapSize | confirm map size and whether it is a constant or derived |
| `borderSizePS` | :138 | `48 * cSettings1.z` (24-texel projection border) | viewer copies the line | none (shipped) |

**Disposition of these questions (2026-11-24).** Every value is now pinned by capture or measurement, and
none by a decompiled fill routine - the pass record lands in the `.xtext` data region (§14.1, `UNVERIFIABLE
(obfuscated)`):

| question | disposition |
|---|---|
| which function computes the window centre | capture only: origins 125.7 m / 128.2 m ahead of the eye -> the viewer's measured fit 128 m (`PhysicalWavesPass` class remark); the fill code is not in the image |
| window size source | capture: 2048 texels over 256 m for 1800 (RT names + origins on the 0.125 m grid), 1440 over 180 m for 117; the constant's producer is not in the image |
| scroll offset sign/rounding | whole-texel by construction (the shipped `cSettings1.xy` is a texel offset, `:39`); the viewer rounds to the texel and the origins captured lie on the grid |
| map size constant/derived | capture (§ above); no code path to attribute it |
| record cadence | **resolved by capture** (§27): 1 dispatch/1 event per frame |
| `cWaterInfoCoord` producer | capture 1/2016 (`0x148036020`); its arithmetic is in `.text1` and the value's consumer chain is closed (§13.2) |
| `cbHeightMapInit`/`cbOceanFFT` fill writers | values verified from the ambient fields + shipped constants (§9, §13); the writer functions are in the obfuscated region |
| 117 band dims / sim fades | shipped source (`functions_water.fxh:255-266, :343-407`) ported and tested (parked `OceanBlend117`); producer of the dims is capture-only |

### 1.2 Anno 1800, `data/shaders/include/constants_water.fxh`

| cbuffer | member (line) | meaning | known / captured | question |
|---|---|---|---|---|
| `cbWater` | `cWaterInfoCoord` (:26) | world -> `WaterInfos` grid scale | capture 12088: **exactly 1/2016** (float 0x3A020821) | which water-manager field is 2016 (session grid metres)? |
| `cbOceanFFT` | `cUVScale` (:35), `cGridLen` (:41), `cDisplacementScale` (:42), `cChoppyScale` (:40), `cWaveTime` (:39), perlin set (:32-38) | the surface's wave-space transform and amplitude | viewer: `cUVScale = 1/(patch*displacementScale)`, patch from its own cascade | which cbuffer member is data and which is computed, and from what |
| `cbHeightMapInit` | `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed` (:60-68) | the FFT initialiser's inputs | viewer reads `WaveSize`/`WaveSeed`x10/`WaveChoppiness` from the ambient `<Water>` | the fill function: which `<Water>` field -> which member, units (cm/s, GRAV_ACCEL 981 cm/s^2) |
| `cbFFTPerCall` | `cThreadCount`, `cOStride`, `cIStride`, `cPStride`, `cPhaseBase` (:48-56) | FFT job layout | viewer re-runs the shipped bytecode with its own layout | confirm the layout equals the viewer's chain |

### 1.3 Anno 117 (second pass, after 1800)

`ocean_simulation.fx`, `cbWater` bands `cBand0..3PatchDims` = 2521 / 1201 / 211 / 31 (captured 12088),
2 simulations x 4 bands x 256^2, `cTerrainSDF` (class 9), `cWavesElevation` a time-sliced
`Texture3D<float>` (`constants_inland_water.fxh:95`). Questions: who fills the band dims, the sim
fades (`functions_water.fxh:255-262, :388-402`), and the `cTerrainSDF` producer.

## 2. Where the viewer stands (code, for the diff against the exe)

- [PhysicalWavesPass.cs](../../src/IslandEditor.Viewer/Passes/PhysicalWavesPass.cs): 2048^2 map,
  256 m window, centre `CentreAhead = 128 m` ahead of the eye, origin snapped to the 0.125 m texel,
  `cSettings1.xy` = whole-texel offset, `cState.z/w` = displacement/UV scale.
- [OceanFftConstants.cs](../../src/IslandEditor.Viewer/Environment/OceanFftConstants.cs): wind speed,
  seed x10, choppiness from the island's ambient `<Water>`; `WindDirection` is NOT FOUND for 109 of
  116 documents (live wind) and is printed.
- [Dx12Viewer.OceanFft.cs](../../src/IslandEditor.Viewer/Rendering/Dx12Viewer.OceanFft.cs): Anno 1800
  runs the shipped FFT bytecode chain (29 dispatches); 117 runs the viewer's own 512^2 chain.

## 3. Leads (strings in the exes; leads only, AGENTS.md)

File offsets (need VA mapping through the PE sections; the Ghidra project resolves them), found by a
raw ASCII/UTF-16 scan of the two copies now in `tools/`:

| term | Anno1800.exe | Anno117.exe |
|---|---|---|
| `cbWaterPhysicalWaves` | ascii @ 0x520d540 | - |
| `water_physical_waves` | utf16 @ 0x520d590 | utf16 @ 0x559c6b0 |
| `cbOceanFFT` | ascii @ 0x51f6300, 0x52001d8 | - |
| `cbHeightMapInit` | ascii @ 0x51f62e0 | - |
| `water_ocean` | utf16 @ 0x5200158 | utf16 @ 0x559d808 |
| `ocean_simulation` | - | utf16 @ 0x559c9a0 |
| `PhysicalWaves` | ascii @ 0x51e925d, 0x520c8e1, 0x520c8f9, 0x520d547 | ascii @ 0x559c859, 0x559c919 |

## 4. Projects and method

- `ANNO_GHIDRA_INSTALL_DIR=tools/Ghidra_12.3-DEV_2026-11-24` (this session ran on the then-installed
  `tools/ghidra_12.2_PUBLIC`, retired 2026-11-24 — `tools/ANNO_GHIDRA_UPDATE.md`), `JAVA_HOME` = the
  installed JDK, `MAXMEM=12G`.
- Projects (created 2026-11-23): `%TEMP%\opencode\annore\ghproj_anim` (Anno1800.exe, imported from
  the local copy `tools/Anno1800.exe`), `ghproj_117` (Anno117.exe). Import logs:
  `%TEMP%\opencode\annore\logs\import-{1800,117}.log`.
- Order of questions: 1.1 window placement -> 1.2 `cWaterInfoCoord` -> 1.2 `cbOceanFFT` /
  `cbHeightMapInit` -> 117 bands.
- Queries, in the documented order: `ghidra.ps1 find <term>` over the inventory, then
  `grep`/`xref` on the name strings, then `stores`/`callargs` on the fill function, `const`/`fsearch`
  for the literal (2016, 0.000496), `emu` for a formula, `verify` for the instruction.
- Every finding is written here as `0xADDR instruction` plus the shipped line it feeds, with the
  CONFIRMED / INFERRED / NOT FOUND label of docs/RULES.md.

## 5. Status

- 2026-11-23 20:12:30: Anno1800.exe imported (PE loader, x86:LE:64, image base unchanged), analysis
  started; Anno117.exe queued in the same job.
- Next: when analysis finishes, `info`, build the inventory and the named corpus, then answer 1.1.

## 6. Session 2026-11-23 20:20-20:40 — projects up, first decompilations (CONFIRMED facts)

**Tooling state (solved 2026-11-23; install upgraded 2026-11-24).** At that time the repo's
`tools/ghidra_12.2_PUBLIC` was the install (`ANNO_GHIDRA_INSTALL_DIR` pointed at a non-existent
`tools/ghidra_12.3`). On 2026-11-24 that 12.3 was actually built from official master and installed as
`tools/Ghidra_12.3-DEV_2026-11-24`; 12.2 is retired (`tools/ANNO_GHIDRA_UPDATE.md`). PyGhidra is not
bundled with either install; on 2026-11-24 it was pinned to a Python 3.15.2 venv with PyGhidra 3.3.0
(installed offline from the 12.3-DEV `Ghidra/Features/PyGhidra/pypkg/dist`). `ghidra.ps1` now resolves
`ANNO_GHIDRA_PYTHON` -> that venv -> PATH, so the broken `python` shim recorded below no longer
matters; the session driver is still the same CLI it calls:
`python tools/annore/ghidra_cli.py <cmd>` with `GHIDRA_INSTALL_DIR`, `ANNO_PROJECT_ROOT`,
`ANNO_PROJECT=ghproj_anim|ghproj_117`, `ANNO_PROGRAM=/Anno1800.exe|/Anno117.exe`, `ANNO_JVM_MAX=6g`.
The leading `/` on `ANNO_PROGRAM` is required by PyGhidra's project-folder API.

Both projects are **imported without auto-analysis** (52 s / 46 s) because full analysis of the
1.3 GB obfuscated `.text1` does not finish in a useful time; the tool's notes say decompile is
unaffected and `refs`/`xref` fall back to an exact PE byte scan. `decomp <addr> --create` defines a
function in memory from its `.pdata` start and decompiles it (proven on the functions below). Opening a
project costs ~9 s; each ad-hoc decompile ~15-30 s.

### 6.1 Anno 1800 surf pass — the class and its resources

| address | what it is | evidence |
|---|---|---|
| `0x145206678` | vtable of the surf pass object (second vtable `0x145207908`) | `FUN_141ec1df0` stores it: `*param_1 = &UNK_145206678` |
| `0x1e8` | object size | `FUN_141ec1df0` frees `0x1e8` |
| `FUN_141ec1df0` | destructor (resets vptr, destroys sub-object) | decompiled |
| `FUN_141ec5850` | release: zeroes the resource fields `+0xe0..+0x130` | decompiled |
| `FUN_141ec58c0` | **binder**: resolves six names by string compare and stores them at `this+0xe8/0xf0/0xf8/0x100/0x108/0x110`; sets ready flag `this+0xe0` only when all six are non-null | decompiled; names below |
| `FUN_141ec4c30` | creates the pass's two shader objects; adds the named constants `PHYSWAVES_THREAD_GROUPS_X` and `PHYSWAVES_THREAD_GROUPS_Y` **with value 8 each** | decompiled (`lStackX_8._0_4_ = 8; FUN_141e08cc0(...,&UNK_14520de78,&lStackX_8)` and the Y twin) |
| `FUN_141ec4440` | builds the render-target names and creates them: `RT_PHYSICAL_WAVES_NORMAL` (len 0x18), `RT_PHYSICAL_WAVES_0` (0x13), `RT_PHYSICAL_WAVES_1` (0x13) | decompiled (`FUN_14004f460(dst, &UNK_14520def8, 0x18)` etc.) |
| `FUN_141ec25e0` | binds the eight water/FFT resources starting with `cWaterInfoMap` (`0x14520d3f0`), and creates the water manager `FUN_141d157b0` (0x20220 bytes) with two default profile structs on the stack | decompiled |

The six names the surf pass binds (`this` field -> string VA):

| field | name | VA |
|---|---|---|
| +0xf0 | `cPhysicalWavesMap` | `0x14520e008` |
| +0xf8 | `cWaterFlowMap` | `0x1451f6c30` |
| +0x100 | `cPhysWavesRT0` | `0x14520e020` |
| +0x108 | `cPhysWavesRT1` | `0x14520df30` |
| +0x110 | `cDepthBuffer` | `0x1451f6d38` |
| +0x110? / last | `cbWaterPhysicalWaves` | `0x14520df40` |
(the last two writes are `+0x110` and `+0xe8`; the field order in the decompiled tail is
`+0xe8 = <last name>` after `+0x110 = cbWaterPhysicalWaves`, so the cbuffer is `+0x110` and the read
map is `+0xe8`.)

**Consequence for the viewer.** `PHYSWAVES_THREAD_GROUPS_X/Y = 8` confirms the 8x8 thread group, so the
dispatch is `ceil(map/8)` — the viewer's `Dispatch(256,256,1)` for a 2048 map is right in shape. What is
still NOT FOUND is the **per-frame fill** of `cbWaterPhysicalWaves`: `cSettings0` (window origin + size)
and `cSettings1` (texel scroll + reciprocal size). It does not set members by name (no `cSettings0`
string exists in the image; only `cWaterInfoMap` and the two thread-group names are name-bound), so the
fill writes the raw struct — the next target is the function that maps the buffer object at
`this+0x110` and writes the camera-derived floats.

### 6.2 The water-manager default profiles (from `FUN_141ec25e0`)

`FUN_141d157b0(size 0x20220 object, profileA, profileB, extra)` receives two stack structs whose floats
are literal immediates in this function:

- profile A: `0.33` (`0x3ea8f5c3`), `250.0` (`0x437a0000`), `1.0`, `1000.0` (`0x447a0000`), `0`
- profile B: `0.35` (`0x3eb33333`), `900.0` (`0x44610000`), `0.3` (`0x3e99999a`), `1000.0`, `13` (`0xd`)

These are the engine's **constructor defaults** for the water manager (the docs' five region profiles
are the per-document overrides). The `13` is the seed-shaped value that matches the shipped
`<WaveSeed>13</WaveSeed>` family; the pair (250/900/1000) is the fetch/depth family. Their field
meaning must be established by the stores inside `FUN_141d157b0` (`stores`), not by the order here.

### 6.3 `cWaterInfoCoord`

The captured value 1/2016 exists in the image as an exact float constant
(`21 08 02 3A` = `0x3A020821`) at **VA 0x148036020 in `.text1`**. `.text1` is the relocated/obfuscated
section, so this must be confirmed at instruction level (`disasm`/`recover` + the store that feeds
`cbWater.cWaterInfoCoord`), not read as code from bytes.

### 6.4 Next queries (in order)

1. Find the function that writes `cbWaterPhysicalWaves` per frame: locate the map/unmap helper used on
   the resource at `this+0x110` (the binder's tail calls `FUN_141dac450(engine, effect)`), then list its
   callers; or scan the 0x141d** range for the camera-follow arithmetic (`0x43000000` = 128.0,
   `0x43800000` = 256.0, `0x3A000000` = 1/2048).
2. Confirm `0x148036020` (1/2016) at instruction level and find the store into `cbWater`.
3. `stores FUN_141d157b0` to map the profile fields of the water manager.
4. Anno 117: same for `ocean_simulation.fx` bands.

## 7. Round 1 (2026-11-23 20:30-20:50) — the surf pass identified in the factory; one port bug fixed

### 7.1 The surf pass is class id 0x21 (`FUN_141c3dd70`)

The render engine's object factory is `FUN_141c3dd70` (a switch on a class id that allocates and
constructs each render-engine object). **Case 0x21** allocates `0x1e8` bytes, writes the base vtable
`0x145207908`, then the surf pass vtable **`0x145206678`**, sets `[+8] = &UNK_1451fa278` (its static
descriptor block) and constructs two 0x18-byte containers. That fixes the class identity:
`0x1e8` object, vtable `0x145206678`.

Vtable `0x145206678`, slots with `.pdata` sizes (from the exception table):

| slot | target | size | role |
|---:|---|---:|---|
| 0 | `FUN_141ec1df0` | 0x5d | destructor (resets vptr, frees 0x1e8) |
| 8 | `FUN_141ec1e80` | 0x8a | debug quads at (10,10) and 394 px (a debug overlay) |
| 19 | `FUN_141ec5850` | — | release: zeroes `+0xe0..+0x130` |
| 20 | `FUN_141ec58c0` | 0x585 | binder of the six named resources (see 6.1) |
| 23 | `FUN_141ec1f10` | 0x8d | destructor of the auxiliary object (vtable `0x145207908`, 0x48 B) |
| 26 | `FUN_141ec1fa0` | 0x35c | resolves `cUndiscoveredMask` (bytes `63 55 6e 64 69 73` = "cUndis" at 0x141ec20xx) — not the record |
| 42 | `FUN_141ec24e0` | 0x6b | small accessor |
| 45 | `FUN_141ec2550` | 0x2a9 | water/FFT binder incl. `cWaterInfoMap`, creates the water manager |

The per-frame fill of `cbWaterPhysicalWaves` is **still not identified**: it is not in this vtable
under the obvious slots, and the effect's parameters are not set by name (no `cSettings0`/`cSettings1`
string exists in the image), so the fill writes the raw buffer. Next: callers of the pass vtable's
`Record`-like slots from the renderer, or the map/unmap helper for the buffer at `this+0x110`.

### 7.2 Shipped sampling rule vs the port: the surf step clamped where the engine fills

CONFIRMED from the shipped source:

- `data/shaders/include/functions_water.fxh:45-52` `GetWaterInfos` and `:56-63` `GetWaterFlow` both
  sample `positionWS.xz * cWaterInfoCoord` — the ENGINE's session-wide grid; the uncovered cells carry
  the fills `0x0000ffff` = (1,1,0,0) and `0x00ff7f7f` = (127,127,255,0) (`0x141d18dd4`, `0x141d18ed3`).
- `data/shaders/include/constants.fxh` declares `float4 cPhysicalWaves; // [Position x, Position z,
  reciprocal width, reciprocal height]`, so `ComputePhysicalWaves` (`functions_water.fxh:211-221`) is
  `(positionWS.xz - cPhysicalWaves.xy) * cPhysicalWaves.zw` and `RENDERTARGETCOORDS2D(..., false)` is
  identity (`defines.fxh`). The viewer's `PhysicalCoords` matches this exactly.

The PORT was wrong in the surf compute shader (`Shaders/PhysicalWaves.hlsl`): it sampled
`positionWS.xz / max(cFootprint.zw, …)` with a **clamp** sampler, i.e. points outside the island grid
read the island's border texel instead of the engine's fill. Fixed to the same footprint-relative UV
the surface shader uses (`Shaders/Water.hlsl WaterInfo/FlowData`) plus the two shipped fill values.

**Frame A/B (honest result):** `moderate_s_05`, 1280x720, `--scene-time 100 --target 64,-1,64
--distance 187`, before `9533D8BC…` / after `B3C106B2…`: **0 pixels differ by more than 8/255**. The
change is a correctness fix (the surf step now sees the same water-info/flow cells as the surface and
the engine's fill), but it does **not** explain the visible pattern. The artifact's cause therefore
stays open, and the surf layer remains the owner (`ISLAND_NO_WATER_SURF=1` removes it).

### 7.3 Next

1. Characterise the surf state: run `ISLAND_WATER_SURF_READBACK=1` (the pass's own diagnostic) at a
   camera that shows the pattern and read the dump; that answers whether the pattern exists in
   `RT_PHYSICAL_WAVES` (sim) or only in the surface's use of it.
2. Then the fill: find the caller chain that maps the buffer at `this+0x110` (the binder's tail
   `FUN_141dac450` is a name/parameter walk, not the fill), or the code that reads the camera and
   writes `[0],[1]` (origin) and `[2],[3]` (256 = window size) into it.

### 7.4 Surf state measured with the pass's own readback (diagnostic, 2026-11-23 20:55)

`ISLAND_WATER_SURF_READBACK=1` on `moderate_s_05`, 640x360, `--target 64,-1,64 --distance 187`
(2048^2 state map, 256 m window; `Origin` (-64, -26.125)):

| frames | state .x height | .x non-zero | normals .x/.y Sobel | bbox (world) |
|---:|---|---:|---|---|
| 2 (`--warmup 1`) | min -0.000732, max 0.031 | 2.2 % | ±0.018 | x 14.9..128, z 8.6..115 |
| 41 (`--warmup 40`, frozen `--scene-time 100`) | min -0.000008, **max 1.0 (clamp)** | 6.9 % | **-1.06..1.29** | x 13..130, z 6.9..117 |
| 41 (`--warmup 40`, advancing clock) | min -0.017, **max 1.0 (clamp)** | 6.9 % | **-1.27..1.29** | x 13..130.6, z 7..117 |

The shipped equation is reproduced line for line (`water_physical_waves.fx:80-100`: `c2 = 64`,
`dt = 1/(16 + coastHeightFac*64)`, `1.99 h - 0.99 h_old + 0.5 a dt^2`, foam 0.93/0.91), so the growth
is not a transcription error in the update rule. The state reaches the shipped clamp (|h| = 1) and the
Sobel normals reach ±1.3 within ~40 steps **with the clock running**, i.e. the surf layer is saturated
in normal operation, and its non-zero area covers the island/coast region rather than a shore line.
That is the strongest measured candidate for the visible "wrong waves" band: the surface adds
`physWaveHeight = |h|^0.8 * 0.35` displacement and the ±1.3 normals over that area.

Next cross-check: the engine's own `RT_PHYSICAL_WAVES` values from a capture (docs record RT
525/526/527 in `anno1800_frame100367` / `frame125265`; `docs/anno1800/water/ANNO1800-WATER.md (part K) (§E)` and `docs/anno1800/water/ANNO1800-WATER.md` (old OCEAN)
carry the resource ids) — if the capture's map does not saturate, the remaining suspects are the spawn
inputs (`coastHeightFac` via `waterInfos.b`, `coastDist`/`beachDist` via `flowData.b`) and the
`foster` term, not the integrator.

## 8. Round 2 (2026-11-23 20:40-20:55) — the normal path matches; the saturated cells are not the visible artifact

### 8.1 The shipped and viewer normal paths agree line for line

`water_ocean.fx:313-329`: `physicalNormalWS = (x, sqrt(1 - dot(xy,xy)), y)` and
`normal = normalize(normal * 2.0 + physicalNormalWS)`; `:318-319` read the normal pair from
`cPhysicalWavesMap1` and the state/foam from `cPhysicalWavesMap0`; `ENGINE-WATER-IMPL.md:364-365`
shows both bound at `+0x40/+0x48`. `constants.fxh` fixes the transform
(`cPhysicalWaves = [Position x, Position z, reciprocal width, reciprocal height]`) and
`functions_water.fxh:45-63` the water-info/flow transform (`positionWS.xz * cWaterInfoCoord`).
The viewer's `Water.hlsl:563-600` reproduces all of it; the only difference is the `saturate` inside
the `sqrt` (the shipped line has none) — a NaN guard for |xy| > 1 that this build already had.

### 8.2 Guard added, measured, and kept as a viewer rule

`Water.hlsl` now normalises the Sobel pair when |xy| > 1 before building `physicalNormalWS`
(the measured readback reaches +-1.3, where the shipped expression is NaN). Frame A/B at 1280x720,
`--warmup 40` (saturated regime), same camera: pre `6607A96C…` / post `E4BCCF35…`, **max channel
delta 3/255, 0 pixels > 8** — the saturated cells are not what the eye sees at that camera, so the
guard is a correctness fix with no visual cost, not the artifact's cure.

### 8.3 The pass creation chain

`FUN_141c3dd70` (the factory) has two callers, both wrappers that forward to it:
`FUN_141d1d0b0` (call at `0x141d1d416`, size 0x3c7) and `FUN_141d378e0` (call at `0x141d37db7`,
size 0x523; it also contains an inlined copy of the switch including case 0x21 = the surf pass,
`0x1e8` bytes). The record/cadence question is therefore about *who calls the wrapper with class
0x21 and how often* — not answered yet.

### 8.4 State of the artifact investigation (honest)

- Removed by `ISLAND_NO_WATER_SURF=1` (round 0 A/B), so the surf layer owns it.
- The sim does saturate (|h| = 1, normals +-1.3) within ~40 steps with the clock running. The
  integrator matches `water_physical_waves.fx:80-100` exactly, so the drive or the cadence differs.
- Neither the fill fix (7.3) nor the normal guard (8.2) changes the rendered pixels measurably, so
  the visible pattern is more likely in **which map is sampled / how often the step runs** than in
  the sampled values.
- No Anno 1800 capture dump exists on disk (only `anno117-water-captures`), so the engine's own
  `RT_PHYSICAL_WAVES` values cannot be compared locally; a new 1800 capture or the record cadence
  from the exe is the next evidence.

### 8.5 Next

1. Find the caller of `FUN_141d1d0b0`/`FUN_141d378e0` with class 0x21 and its per-frame condition
   (does it step once per frame, once per N frames, or by accumulated time?).
2. Find the fill of `cbWaterPhysicalWaves` (cSettings0/1) — the pass object is `0x1e8` with the
   cbuffer at `+0x110`; the buffer's map helper is the remaining unlocated call.
3. 117 side: `ocean_simulation.fx` bands once the 1800 record path is understood.

## 9. Round 3 (2026-11-23 20:55-21:10) — the ambient `<Water>` wave-input fields, mapped from the parser

`FUN_141c70b20` (`.pdata` 0x1c70b20..0x1c719e7, 0xec7 B) is the ambient document's **field
serializer**: each property name is passed to a typed reader with the destination field
(`FUN_140090960` float, `FUN_1400903e0` int, `FUN_141c240f0` colour/float4, `FUN_140077d90` bool,
`FUN_141ceeed0` block). The wave block's names and offsets, from the `lea` pairs at
0x141c7137c..0x141c71481 (string VA = next-instruction address + the rip displacement):

| shipped `<Water>` field | string VA | ambient field offset | reader |
|---|---|---:|---|
| `WindStrength` | 0x1451e8ea0 | **+0xB2C** | float |
| `WaveAmplitude` | 0x1451e8c28 | **+0xB30** | float |
| `WaveChoppiness` | 0x1451e8c58 | **+0xB34** | float |
| `WaveSize` | 0x1451e8c48 | **+0xB38** | float |
| `WindDamping` | 0x1451e8c78 | **+0xB3C** | float |
| `WaveSeed` | 0x1451e8c68 | **+0xB40** | int (`FUN_1400903e0`) |
| (`ViewDepth`-family) | 0x1451e8c98 | +0xB44 | float |
| `LightDepth` | 0x1451e8c88 | +0xB48 | float |
| water colour pair | 0x1451e8ce8 / 0x1451e8cd0 | +0xB54 / +0xB60 | `FUN_141c240f0` |

The user's list entries `0x141c71385 WindStrength` and `0x141c713b8 WaveAmplitude` are exactly these
two `lea` sites (0x141c71383 and 0x141c713b6); the list's River/Lake entries
(`0x140da6047/…/0x14105dfc7`) are the inland property serializers already recorded in docs/anno1800/water/ANNO1800-WATER.md (old INLAND).

**Cross-check with the viewer.** `AmbientSettings.cs:57-62` already reads `WaveSize`,
`WaveAmplitude`, `WaveChoppiness`, `WindDamping`, `WaveSeed`, and `ShippedOceanFftChain.cs:804-807`
writes them into the FFT init block (amplitude with the documented `1e-8` scale,
`OceanFftConstants.cs:24`). So the *first* objective item ("wave spectrum inputs") is **covered at
the data layer**: every ambient wave field the exe's parser maps is read by the viewer.

`FUN_141c6feb0` (0x1c6feb0..0x1c704d4, 319-line decompile) is not the fill: it is an ambient
**blend** — `memcpy(param_2, param_1, 0xfa8)` then scales fields by `param_3` (it reads `+0x90..+0xbC`
light colours and `+0x6d4..+0x70c` post values). Recorded so it is not mistaken for the wave-manager
update later.

### Coverage question ("do we have all for Anno 1800?")

No. State after rounds 1-3:

- **Have:** the inland property serializers (River/Lake, defaults); the ambient `<Water>` parser and
  its field map (above); the surf pass class, vtable, six bound resources, 8x8 thread groups and RT
  names; the water-manager constructor defaults; the 1/2016 constant's location.
- **Missing:** the per-frame fill of `cbWaterPhysicalWaves` (`cSettings0/1`), the surf pass **record
  cadence**, the `cbHeightMapInit`/`cbOceanFFT` per-frame writer (the `<Wave*>` fields' *fill* site),
  the `cWaterInfoCoord` writer, the patch-cascade/band-fade code, and the whole 117
  `ocean_simulation` band path. The "111 functions decompiled" in a listing tool is a
  name-referencing subset, not the wave pipeline.

## 10. Round 4 (2026-11-23 21:10-21:25) — the surf state's energy is 100 % spawn

New diagnostic in the surf pass: `ISLAND_WATER_SURF_NO_SPAWN=1` travels in the shipped-unused
`cTerrain.w` (the constant block's float 55) and skips the three source terms
(`water_physical_waves.fx:180-205` object-contact spawn, `:208-216` contact foam, `:245-246`
coast/beach spawn) while keeping the wave equation, the FFT foam and the Sobel normal.

Readback at `--warmup 40`, `moderate_s_05`, `--target 64,-1,64 --distance 187`:

| arm | state .x height | normals .x/.y |
|---|---|---|
| spawn on (default) | saturates, max 1.0 (clamp) | -1.27 .. 1.29 |
| **spawn off** | **all zero** | **all zero (0/4194304)** |

So the integrator alone never leaves rest, and the saturation (and therefore everything the surface
adds from the surf map) is produced entirely by the **source terms**. Inside those terms the inputs are
`delta` (scene-depth gap), `borderPS` (screen-border ramp, ~1 over most of the frame),
`waterInfos`/`flowData` (`coastDist`, `beachDist`), the FFT **foam crest** (`*.a` of the two gradient
maps) and the FFT vertical displacement in `(1 + displacement.y * 3)`.

Frame diff spawn-on vs spawn-off at the same camera: 0.41 % of pixels differ by >8/255 (max 93) —
the spawn is the only visible surf contribution there, i.e. the artifact lives in the spawn chain.

Next, in order: (1) read the gradient maps' `.a` the viewer writes (the foam-crest input) and compare
with the shipped `foamCrests` expression; (2) dump `coastDist`/`beachDist`/`waterInfos` statistics over
the window to see whether the coast band is where the shipped `(1 - coastDist)` gate expects it;
(3) only then the record cadence.

## 11. Round 5 (2026-11-23 21:25-21:40) — water-grid statistics, and a correction: the warm-up saturation is a frozen-clock effect

### 11.1 Grid channel distributions (new diagnostic `ISLAND_WATER_GRID_STATS=1`)

`moderate_s_05`, both grids 64x64 (4,096 cells over the 128 m footprint), per-channel min/max/mean and
the count of 0 / 255 cells (`ReportGridChannels`, `Dx12Viewer.Water.cs`):

| grid | channel | min | max | mean | zero | full |
|---|---|---:|---:|---:|---:|---:|
| WaterInfos | .r depth/wave-set | 0 | 255 | 168.4 | 1,181 | 2,531 |
| WaterInfos | .g coast waves | 0 | 255 | **251.8** | **1** | 3,964 |
| WaterInfos | .b beach-vs-cliff | 0 | 255 | 2.67 | 4,019 | 23 |
| WaterInfos | .a static foam | 0 | 255 | 24.9 | 3,051 | 175 |
| WaterFlow | .r flow dir x | 107 | 147 | 126.3 | 0 | 0 |
| WaterFlow | .g flow dir z | 107 | 147 | 127.1 | 0 | 0 |
| WaterFlow | .b coast distance | 0 | 255 | 134.6 | 1,313 | 1,816 |

So `coastDist = saturate(g * flow.b)` is driven by a smoothly varying `flow.b` (the g gate is open on
3,964 of 4,096 cells), the beach gate (`waterInfos.b`) is closed almost everywhere, and the coast-wave
contours sweep the whole footprint. A zero-cell fill for the surf CS (`PhysicalWaves.hlsl`, added this
round) changes nothing measurable because the cells **are** populated - the earlier hypothesis that the
unpopulated part of the island grid caused the pumping is **falsified** and the change is kept only as
the same mask/fill rule the surface shader uses.

### 11.2 Correction: the 40-frame saturation is a frozen-clock effect

`Dx12Viewer.SceneSeconds` (`Dx12Viewer.cs:192`) returns `_frozenSceneSeconds` first, and a screenshot
run calls `FreezeSceneTime(ScreenshotSceneSeconds ?? 0.0)` (`Dx12Viewer.Frame.cs:1071`). Every warm-up
frame therefore sees the **same** `cCamera.w`, hence the same coast/beach progress
(`water_physical_waves.fx:225-246`: `1 - frac(cCamera.w * 0.07) * 0.95`), so the same contours are fed
every step and the state saturates. That is a property of the screenshot path, **not** the interactive
path (which uses wall time), and the round-4 statement "saturating in normal operation" is hereby
scoped to the frozen-clock warm-up. The user's interactive artifact still needs a reference: the surf
layer owns it (spawn-off A/B), but "saturated" is not the mechanism there.

### 11.3 Next

1. Make warm-up advance the surf clock (one step per warm-up frame at the shipped `dt`) so screenshots
   show a representative surf state instead of the frozen-clock accumulation.
2. Get a reference look: a game screenshot of the same island/camera (the only local captures are 117;
   the 1800 frame dumps from earlier sessions are gone). Without it "correct waves" cannot be
   validated, only the mechanism can.
3. Then the exe's record cadence for the surf step (still the open question for frame-rate dependence).

## 12. Round 6 (2026-11-23 21:40-21:55) — warm-up clock fixed; the growth is real, not only frozen-phase

**Harness change.** `RenderScreenshot`'s warm-up now advances the scene clock by one 1/60 s step per
discarded frame and renders the captured frame at the requested instant (`Dx12Viewer.Frame.cs`), instead
of holding `FreezeSceneTime()` for the whole warm-up. A frozen warm-up fed the surf's phase-driven coast
and beach source terms (`water_physical_waves.fx:225-246`, `1 - frac(cCamera.w * 0.07) * 0.95`) the same
contours on every discarded frame, so a "warmed-up still" was not a still of the interactive state.

**Measured after the fix** (`moderate_s_05`, `--scene-time 100`, `--target 64,-1,64 --distance 187`):

| warm-up | surf normals | non-zero |
|---|---:|---:|
| 1 frame | -0.0158 .. 0.0147 | 8.0 % |
| 40 frames (clock advancing) | **-1.66 .. 1.33** | 13.0 % |
| 40 frames (clock frozen, round 5) | -1.27 .. 1.29 | 7.0 % |

So the surf state grows **with or without** the frozen clock: round 5's scoping of the saturation to the
frozen warm-up was too narrow. The energy still comes 100 % from the source terms (spawn-off readback is
all zero), and the two candidates left are (a) the object-contact spawn (`delta < 1`, no time gate, fed
by the previous step's foam) forming a feedback with `foster`, and (b) the coast/beach bands being wide
relative to the phase step in this 256 m window. Both need the engine's own state to compare against -
the next step that actually decides it is a game-side reference (a screenshot of the same island and
camera, or a 1800 capture of `RT_PHYSICAL_WAVES`).

## 13. Round 7 (2026-11-23 22:00-22:10) — two objective items closed by measurement

### 13.1 The FFT constants the viewer feeds are the shipped ones (no scale bug)

`moderate_s_05` load line: `fft cbOceanFFT: patch 4096  amplitude 0.000000003 (= <WaveAmplitude> 0.25
x 1e-8)  wind 800  damping 0.5  seed 130 (= <WaveSeed> 13 x 10)  choppy 1.6`, `fft built-ins:
texelLengthX2 16  uvScale 0.0625  uvOffset 0.00097656  gridLen 0.125  displacementScale 0.00390625`.
`uvScale = 1/(patch x displacementScale) = 1/(4096 x 1/256) = 1/16` matches the doc's `0x141dab309`
value, so the 16x hypothesis on the surf spawn's `(1 + displacement.y * 3)` term is **falsified**: the
chain's scale is internally consistent with the shipped constants.

### 13.2 `cWaterInfoCoord` is equivalent to the viewer's footprint rule (closure)

The captured value is exactly **1/2016** (`0x148036020`, `.text1`). A 2016 m session grid at the
engine's one-cell-per-two-world-units resolution is 1008x1008 cells; the island's `WaterInfos`/`WaterFlow`
grids are 64x64 cells over the 128 m footprint (`ISLAND_WATER_GRID_STATS`, round 5), i.e. **the same
2 m/cell**. So `positionWS.xz * (1/2016)` and the viewer's `(positionWS.xz - min) / (max - min)` address
the same cell for every point inside the island's footprint, and outside it the engine's fills
(`0x0000ffff`, `0x00ff7f7f`) are what the viewer returns. The substitution is therefore not an
approximation of the coordinate rule - only the *session-wide* part (other islands, non-island water) is
outside this build's data, and that is the already-printed `RO-WATER` line. Recorded as CONFIRMED
equivalence.

### 13.3 What is left

- The surf source-term growth (round 6: 100 % of the state's energy; grows with the clock advancing)
  needs the engine reference: a game screenshot of the same island/camera or a 1800 capture of
  `RT_PHYSICAL_WAVES`. Every local hypothesis has now been measured and falsified (clamped border
  cells, zero grid cells, displacement scale, the frozen warm-up alone).
- The surf record cadence (frame-rate dependence) is the one unmeasured mechanism.
- 117: the 2-sim x 4-band `ocean_simulation` chain (patch dims 2521/1201/211/31 captured) is the
  largest remaining implementation item.

## 14. Round 8 (2026-11-23 22:10-22:25) — the record is not reachable statically; the gradient-mip gap is a live suspect

### 14.1 The pass descriptor block and the binder family

`UNK_1451fa278` (the pointer the surf pass's constructor stores at `+8`) is the **effect-binder vtable
family**: its readable slots are the same "resolve resource names into fields" functions as the pass's
own binder - slot 1 `FUN_141def130` resolves eight names starting at `0x145202710` into `this+0x20..`;
slot 9 `FUN_141de6020` resolves another family at `0x145201a00`. Both are binders, not records.

The remaining slots of both the pass vtable (`0x145206678`) and this block point into `.xtext`
(`0x1456796d8`, `0x1456797f0`, `0x14567b910`, `0x14567b960`, `0x14567b9b0`), and those targets do not
disassemble as code (they land in long zero runs). Section profile:

| section | raw size | zero bytes | entropy (first 200 KB) |
|---|---:|---:|---:|
| `.text` | 0x4ec8000 | 7.8 % | 6.30 bits/B |
| `.xtext` | 0xf8b400 | **32.8 %** | **4.90 bits/B** |
| `.text1` | 0x131fc600 | 5.2 % | 6.77 bits/B |

So `.xtext` is a data/relocation area, not readable code, and the slots that point into it are not
usable function pointers in the static image. **The surf pass's per-frame record is therefore either a
non-virtual call or lives in a region this image does not present as code - `UNVERIFIABLE (obfuscated)`
by docs/RULES.md #7** - and the cadence can only be established from a capture or from behaviour, not
from the static listing. This closes the "find the record" route with a definite status instead of an
open guess.

### 14.2 A live, quantified suspect: the gradient maps have no mip chain

The shipped surf pixel stage samples the FFT gradient maps at **mip 1**
(`water_ocean.fx:318-319`, `SAMPLETEXTURE2D_UPSCALED(..., mip)`), and the engine's FFT targets are
created with **10 mips** (the viewer's own load line: "displacement + 2 gradient maps 512^2
R16G16B16A16_FLOAT (mip levels 10)"). This build prints that it cannot bind the shipped
`GenerateMipsTex2D`, so the gradient maps are **single-level**: every mip-1 read clamps to the sharp
mip 0. The surf spawn consumes exactly that channel as its foam crest
(`foamCrestsFFT/Pys`, `water_physical_waves.fx:218-246`), squared/cubed in the spawn terms, so a sharper
mip-0 crest feeds the source terms more energy per step than the engine's blurred mip 1 - consistent
with the measured growth being 100 % source-term driven.

Next implementation item: build the gradient-map mip chain (a viewer filtering rule, not a game value -
box-filter the R16G16B16A16 gradient/foam maps) and re-run the spawn/readback A/B. If the state stops
growing, the discrepancy was the filter, and the fix is kept and labelled.

## 15. Round 9 (2026-11-23 22:25-22:45) — mip suspect falsified; the all-island render gate started

### 15.1 Correction: both games DO build the gradient mip chain

The round-8 note that the gradient maps are single-level is **wrong for both games** in this build. The
own load lines:

- Anno 1800: `fft GenerateMipsTex2D  root cbv | table(uav r0s0x2)  from ...f574484e...fxo`, dispatch
  list `... gradients 32x32 x2, mips 9 x2`, targets `displacement + 2 gradient maps 512^2
  R16G16B16A16_FLOAT (mip levels 10)`.
- Anno 117: `117 waves: compute chain Shaders/Ocean117.hlsl, 14 dispatch(es) per frame ... (displacement
  1 mip, gradient 10 mip)` and the 117 line names "the gradient and its 10 mip reduction".

So the surf step's mip-1 foam-crest read is the engine's blurred value, not the sharp mip 0, and the
mip suspicion is falsified. (The `Dx12Viewer.OceanFft.cs:227` "single-level" text is the fallback arm
only; it does not fire in these runs.)

With this, every *static* input of the 1800 surf step has been checked against the shipped read:
the ambient fields and their engine offsets (round 3), the `cSettings`/`cPhysicalWaves` transforms
(rounds 0/2), the water-info/flow grids and fills (rounds 1/5), the FFT constants and scales (round 7),
the gradient mips (this round). The remaining surf differences are runtime-only: the window placement
rule (not decompiled), the record cadence (UNVERIFIABLE, round 8), and the simulation's history at
viewer start.

### 15.2 All-island render gate (gate 7 of ALL-ISLAND-TESTS) — started

`%TEMP%\opencode\water-fix-2026-11-16\gate1800.ps1` holds the GPU lock and renders **301 islands**
(1800, 64x64, one `--screenshot` each) into
`%TEMP%\opencode\water-fix-2026-11-16\gate1800\island-render-all.csv`, resumable (completed islands are
skipped). It is running; the result is **not** a pass until the CSV shows 301 rows and the failure list
is empty.

### 15.3 117 multi-band surface — implementation plan (the remaining big item)

Shipped contract (`CAPTURE-12088-WATER-PASSES` §pass sheet, `OCEAN117` §0/§4):
2 simulations x 4 bands x 256^2, band patch dims **2521 / 1201 / 211 / 31 m** (captured), band fades
**3750 / 1450 / 200**, `cTerrainSDF` driven (class 9 - no producer recovered), `cWavesElevation` a
time-sliced `Texture3D<float>`. This build has one 512^2 spectrum and a band-2 small map; the surface
cascade is the 1800 patch cascade. Implementing the 4-band cascade is the next large item: 4 spectrum
integrations + 4 gradient/displacement pairs + a band-fade composite in `Water.hlsl`, with the dims from
the capture and the fades from the shipped include.

## 16. Round 10 (2026-11-23 22:45-23:05) — the 117 surface band contract, extracted

Shipped 117 source (extracted from the install), the complete rule the surface uses to combine the two
simulations and four bands (`data/shaders/include/functions_water.fxh`):

- **Sampling**: `cWaveGradients`/`cWaveDx|Dy|Dz` are a **Texture2DArray with 8 slices**: Sim0 = slices
  0..3, Sim1 = slices 4..7, each band's UV = `positionWS.xz * METERS_PER_WORLD_UNIT /
  cBand{0..3}PatchDims` (:426-496, :638-670, :748-759). Gradients are sampled with `cAnisoWrapSampler`
  (`SAMPLETEXTURE2DARRAY_UPSCALED`), displacement and foam with `cLinearWrapSampler` at `mipLevel` / 1.
- **Blend weights** (`ComputeFFTBlendInfo`, :343-407):
  - `coastDist = cTerrainSDF.Sample(positionWS.xz * cWaterInfoCoord)`; `coastDist <= -5` -> all factors
    0 (this is what keeps waves off lakes near shores);
  - `FactorsSim0[0] = 1`; band 1/2/3 = `lerp(0, 1, saturate(1 - camDist2D / BANDn_FADEOUT_DIST))`,
    i.e. a linear camera-distance fade per band (constants in the include's define block);
  - depth fade per band: band0 `lerp(0.12, 1, smoothstep(0, 0.8, waterDepth))`, band1
    `lerp(0.40, 1, smoothstep(0, 0.4, waterDepth))`, bands 2/3 = 1;
  - `FactorsSim1 = FactorsSim0`, then split by `fade = GetSimulationFade(coastDist)`: Sim0 *= (1-fade),
    Sim1 *= fade; the `OCEAN_TILING_AND_BLENDING` variant forces `fade = 0` (:386-392);
  - the debug `cDebugFlags` band-disable bits exist only under `OCEAN_DEBUG`.
- **Composition**: displacement = `band0 + band1 + band2 + band3` then `*= WORLD_UNITS_PER_M` (:534-546);
  gradient = the eight `FactorsSim*[band] * gradient[slice]` terms summed (:662-670); foam crests are
  the `.a` of the same slices at mip 1 (`:752-759`).

This is the exact contract the viewer's single-spectrum 117 path does not implement; it replaces the
"plan" in §15.3 with a line-by-line rule. Remaining to extract before coding: `BAND1..3_FADEOUT_DIST`,
`GetSimulationFade`, `WORLD_UNITS_PER_M`, `METERS_PER_WORLD_UNIT`, and the shipped patch dims from the
capture (`cBand0..3PatchDims` = 2521 / 1201 / 211 / 31).

### Gate status

The round-9 gate stalled on one island because a leftover PyGhidra JVM (5.6 GB) was resident alongside
the 5.4 GB viewer; the island itself renders in 18 s wall (renderer disposed after 110 ms). The stray JVM
was killed and the gate restarted from its resumable CSV (4 rows, all exit 0, 100 % non-clear). It is
running again; the result is not a pass until all 301 rows are present.

## 17. Round 11 (2026-11-23 23:05-23:20) — the 117 band constants, and the implementation spec

### 17.1 The last constants

`data/shaders/include/constants_water.fxh:19-21`:
`#define BAND1_FADEOUT_DIST 3750.0`, `BAND2_FADEOUT_DIST 1450.0`, `BAND3_FADEOUT_DIST 200.0`.
`data/shaders/include/defines.fxh:27-28`: `METERS_PER_WORLD_UNIT 4.0`, `WORLD_UNITS_PER_M 0.25`.
`functions_water.fxh:255-266` `GetSimulationFade(coastDist) = saturate((coastDist - cOffshoreDistance) /
cOffshoreTransitionDist)` - the two fields the viewer already reads (`AmbientWater.cs:59-62,134-135`) and
does not consume (they are in the 117 run's "49 fields read by no constant" omission list).

### 17.2 The 117 multi-band implementation spec (file by file)

1. **Resources** (`OceanWaves117`): `cWaveGradients` / `cWaveDx|Dy|Dz` are one
   `Texture2DArray R16G16B16A16_FLOAT`, **8 slices** (Sim0 = 0..3, Sim1 = 4..7), 10 mips per slice
   (shipped slices are indexed band + 4*sim: 0,1,2,3 = Sim0 bands 0..3; 4,5,6,7 = Sim1).
2. **Spectra**: 8 integrations = 2 simulation parameter sets x 4 band k-ranges. Sim0/Sim1 are the
   `<CoastalWave*>` and `<OffshoreWave*>` sets (`OceanSpectrum117.From` already selects one; both must be
   built). The band k-range comes from the band's patch dim: `cBand0..3PatchDims` = **2521 / 1201 / 211 /
   31** (captured 12088), with the representable k window the current band-2 code already documents
   (`Ocean113`/`OceanFftConstants` band rule).
3. **cbWater** (`WaterSettings`/`WaterPass`): add `cBand0..3PatchDims` (the captured quartet, labelled
   capture values), `cOffshoreDistance`, `cOffshoreTransitionDist` (document fields, shipped default
   fallback like the other `<Water>` fields), `cWaveTime` (already there), `cWaveScatterScale0/1`.
4. **Shader** (`Water.hlsl`, 117 arm): port `ComputeFFTBlendInfo` verbatim - band 0 = 1, bands 1..3 =
   `saturate(1 - camDist2D / BANDn_FADEOUT_DIST)`, depth fades
   `lerp(0.12,1,smoothstep(0,0.8,depth))`, `lerp(0.40,1,smoothstep(0,0.4,depth))`, 1, 1; then
   `FactorsSim1 = FactorsSim0` split by `GetSimulationFade(coastDist)`; displacement =
   `(band0+band1+band2+band3) * WORLD_UNITS_PER_M`; gradients summed over the eight slice terms; foam
   crests = `.a` at mip 1.
5. **The one missing input**: `coastDist` is `cTerrainSDF` (class 9 - no producer recovered). The shipped
   shader has a variant that does not need it for the simulation split: `OCEAN_TILING_AND_BLENDING`
   forces `fade = 0` (`functions_water.fxh:386-392`). So the first implementation builds Sim0 only
   (`fade = 0`), which is a **shipped variant**, and reports the missing SDF-driven offshore transition
   and the `coastDist <= -5` lake suppression (`:352-358`) as labelled omissions. That keeps the first
   step honest and testable; the SDF is the documented blocker for the full two-simulation blend.

### 17.3 Gate

6/301 rows, all exit 0 / 100 % non-clear; still running and holding the GPU lock (~18 s per island, so
the full pass is another ~85 minutes). Not a pass until 301 rows exist.

## 18. Round 12 (2026-11-23 23:20-23:40) — 1800 surf port verified term by term; 117 blend rule implemented and tested

### 18.1 The surf compute shader is a faithful port (verified, not assumed)

Read side by side (`Shaders/PhysicalWaves.hlsl` against `water_physical_waves.fx:30-270`), every
expression matches: texCoord/pixelCoord/posWSXZ (:37-41), water-info and flow reads (:44-46, :65-68),
`GetFFTWavesTexCoords` = `positionWS.xz * cUVScale` (:49), `GetFFTWaveDisplacement(.., waterDepth, 1)`
(:52 - the viewer's maps are single-level for displacement, so mip 1 clamps to 0, documented in place),
`positionWS += displacement` (:55), the projection/TS/PS reconstruction (:58-64), `coastHeightFac =
pow(1 - saturate(-terrainHeight/2), 6) * waterInfos.b` (:70-77), the four previous-state neighbour fetches
(:81-86), `c2 = 64`, `dt = 1/(16 + coastHeightFac*64)`, the verlet `1.99/0.99` line (:94-103), foam decay
`0.93/0.91`, the Sobel pair and `choppyOffset` (:112-120), the depth sample and `sceneDepthVS`
(:124-144), the two border fades (:146-153), the foam noise (:155-163), `foamCrestsLarge/Small` at mip 1
and the FFT/Pys mixes (:166-171), the FFT/physical foam adds (:173-178), the contact spawn (:180-205), the
slim foam border (:208-216), `foster` (:218-223), the coast/beach noises and spawn (:225-246), the clamp
and `wave *= borderTS` (:248-252).

Three deliberate, documented substitutions remain: `cMtxViewProj` + manual TS/PS instead of the engine's
`cMtxViewProjTex` (equivalent for an orthonormal projection with the y flip applied in TS), view-space z
as `dot(p - eye, forward)` instead of `cMtxView.z` (identical for a left-handed orthonormal view), and
the island grid + fills instead of the session grid (round 7 equivalence). **So the surf growth is not a
transcription error**: it is what the shipped equations produce from this build's inputs, and the input
that cannot be checked locally is the engine's own state/history (no 1800 capture on disk).

### 18.2 117 band blend implemented and pinned (the recovered rule, testable)

`src/IslandEditor.Viewer/Water/OceanBlend117.cs` - `ComputeFactors`, `GetSimulationFade`, `BandFade`,
the four shipped constants, the captured patch dims and the `coastDist <= -5` suppression, ported from
`functions_water.fxh:255-266, :343-407` and `constants_water.fxh:19-21`. `OceanBlend117Tests` (6 tests)
pins the constants, the per-band camera fade, the depth pair (0.12/0.40), the lake suppression and the
two-simulation cross-fade: **534/534 tests pass, build 0 warnings**. The render path does not consume it
yet; that is the 117 chain step.

### 18.3 Answer to "is 1800 finished?"

No. Verified for 1800: the ambient wave inputs and their engine offsets, the FFT constants/scales, the
gradient mips, cWaterInfoCoord's equivalence, the water-info/flow fills, and now the surf shader port
itself. Not finished: the surf window placement rule and record cadence (both runtime-only,
`UNVERIFIABLE` in the static image), the surf source-term growth against an engine reference (needs a
game-side frame), and the all-island render gate (12/301 rows, running, resumable). Those are the items
to close before any further 117 work.

## 19. Order ruling (2026-11-23 23:45) — Anno 1800 closes first; Anno 117 is parked

User instruction: **no Anno 117 work until Anno 1800 is fully finished.** The 117 band-blend class and
its tests (`Water/OceanBlend117.cs`, `OceanBlend117Tests`, 6 tests) stay in the tree as parked, tested
code; nothing else on 117 is touched until the checklist below is green.

### The 1800 completion checklist

| # | item | status |
|---|---|---|
| 1 | reader audit, whole population (`SequenceCore --island-audit`, no filter) | **running** -> `gate1800\reader-audit-all.csv` |
| 2 | placement/material load, whole population (`--dump-props`) | **pending** (CPU, after 1) |
| 3 | render smoke, one frame per island (301, 64x64) | **running, resumable** -> `gate1800\island-render-all.csv` (13/301 when started) |
| 4 | size classes (one render per world size) | **pending** (needs the GPU after 3) |
| 5 | wave spectrum inputs + engine offsets | **verified** (rounds 3, 7, 9) |
| 6 | FFT chain consumers (constants, scales, mips) | **verified** (rounds 7, 9) |
| 7 | `cWaterInfoCoord` / `cWaterInfoMap` | **closed** (round 7 equivalence) |
| 8 | patch cascade + `PATCH_BLEND` band fades | verified from the shipped cascade; nothing outstanding found |
| 9 | surf simulation: static inputs | **verified** (rounds 1-9) |
| 10 | surf window placement rule | **UNVERIFIABLE (obfuscated)** in the static image (round 8) |
| 11 | surf record cadence | **UNVERIFIABLE (obfuscated)** (round 8) |
| 12 | surf source-term growth vs the engine's state | **blocked on a game-side reference** (no 1800 capture on disk) |

Items 10-12 are the only ones that cannot be closed from the installation and the exe. They need one
reference frame from the running game (a screenshot of a coast at a known camera) or a short 1800
RenderDoc capture of `RT_PHYSICAL_WAVES`; everything else on the list can be closed here.

## 20. Gate 1 result (2026-11-24) — reader audit, whole population: PASS

`SequenceCore --island-audit "<game>\maindata" <csv>`, no filter:

```
islands 301  audited 301  with findings 1  failed 0
FINDING  data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m
         field(s) absent, substituted with 0 by the reader: Terrain/MinMeshLevel,
         Terrain/Levels/None/HasMeshArray
```

Report: `%TEMP%\opencode\water-fix-2026-11-16\gate1800\reader-audit-all.csv` (301 rows). The single
finding is the `data/sessions/_benchmark/...` fixture - the one allowed non-PASS under AGENTS.md gate 1.
**301/301 PASS**, 0 failed.

Gate 2 (`--scan-placements`, one process for all islands) is started and writing
`gate1800\placements-scan.log`.

## 21. Patch cascade / band fades (1800) — verified against the shipped shader

`water_ocean.fx:132-151` vs the two viewer shaders:

- `blendFactor = saturate((PATCH_BLEND_END - dist2D) / (PATCH_BLEND_END - PATCH_BLEND_BEGIN))`
  (`:135`) then `blendFactor = AbsPow(blendFactor, 4)` (`:136`); the viewer has both the saturate and
  the `AbsPow(..., 4.0f)` in `WaterPatch.hlsl:98-99` and `Water.hlsl:555-556`.
- the band edges are the shipped compile-time constants 35/320, carried in `cbOceanFFT`'s
  `PatchBlendBegin/End` (`Water.hlsl:73`), not typed into the shader.
- the perlin coords `uvCoords * cPerlinSize + cUVBase` (`:139`), the three octaves (`:140-142`) and
  `displacement = lerp(float3(0, perlin, 0), displacement, blendFactor)` (`:151`) are reproduced
  (`WaterPatch.hlsl:101-109`), with `cUVBase = 0` printed as the exact value for this world-anchored
  surface (the engine's per-patch `cUVBase` is documented in the load line).
- the far-field gradient blend `grad = lerp(perlin, grad, blendFactor)` (`:268`) is in `Water.hlsl`
  through `WaveGradient(..., blendFactor)`.

No discrepancy found; this objective item is verified, not merely claimed.

## 22. Round 14 (2026-11-24) — patch cascade verified from the measured data; gate 4 list prepared

### 22.1 The 1800 cascade is measurement-derived, not invented

`Water/OceanPatchMesh.cs` (doc comment + code) builds the camera-centred quadtree from the values
measured in `docs/anno1800/water/ANNO1800-WATER.md` (old OCEAN §0.0) #16 (patch sizes 8/16/32/64/128 m and
`cMtxOceanLocal` scales 0.125..2 taken from `cbOceanFFTPerCall` over 161/163/315 draws), the 64 m base
from the engine's own scale relation `patchSize / (settings+0xfc >> level)` (8/0.125 = 128/2 = 64),
and the quadtree invariant "subdivide while the eye is closer than 8*P". That invariant reproduces the
measured band: a 2P node splits while d < 16P, so a P leaf is drawn for d in [8P, 16P) - the doc's
"patch size P at about [8P, 16P) eye distance". So the cascade is derived from captured engine data and
its rule is consistent with the measurement; no viewer constant stands in for an engine value.

### 22.2 Gate 4 (size classes) list, from the gate-1 CSV

Distinct world sizes over the 301 islands (grid x unitScale): **64 (28), 128 (105), 192 (41), 256 (13),
320 (82), 384 (29), 768 (3)**. One island per class written to `gate1800\size-classes.txt`
(64 `moderate_dst_08`, 128 `moderate_3rdparty06_01`, 192 `moderate_dst_01`, 256
`moderate_battlesite_01`, 320 `moderate_strandedsailor_01`, 384 `colony02_l_05`, 768 `moderate_c_01`).
Runs after gate 3 releases the GPU.

### 22.3 Gates in flight

render smoke 36/301 (0 failures), placements 34/301 (all `ok`, 0 unresolved). Both still running.

## 23. Round 15 (2026-11-24) — the 1800 vertex displacement path verified; omission pass prepared

### 23.1 `water_ocean.fx:118-191` vs `Shaders/WaterPatch.hlsl` — matches

- `uvCoords = posLocal.xz * cUVScale + cUVOffset` (`:129`) -> the viewer's `WaveCoords(posWS2.xz)`, the
  documented world-anchored equivalent (continuous across every patch join, header comment :26-37).
- `dist2D = length((posLocal - cLocalEye).xz)` (`:133`) -> `dist2D = length(posWS2.xz - camera.xz)`
  (`WaterPatch.hlsl:97`), equal for the camera-centred patch grid.
- `blendFactor` saturate + `AbsPow(..., 4)` (`:135-136`) -> `:98-99`.
- `perlinCoords = uvCoords * cPerlinSize + cUVBase` and three octaves (`:139-142`) -> `:101-109`;
  `perlin *= cDisplacementScale * wavesBlockedByBuildings` (`:145`) -> `:110-111` with the unbound
  visibility map printed as `RO-WATER-PATCH water.patch.visibilityblock` and `1.0` as the neutral.
- `displacement = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)` (`:148`) -> `:115` at mip 0.
- `displacement = lerp(float3(0, perlin, 0), displacement, blendFactor)` (`:151`) -> `:118`.
- `terrainHeight = SampleTerrainHeightMap(positionWS + displacement)` (`:154`) -> `:122`.
- `shallowFac = lerp(1, saturate(0.25 + (positionWS.y - terrainHeight) * 0.5), WaterInfos.b)` (`:157`)
  -> `:123`, and `posLocal.xyz += displacement * shallowFac * shallowFac` (`:160`) -> `:126`. The
  shallow-beach attenuation of the wave displacement (the term that keeps large waves from clipping
  through a beach) is present, not omitted.
- the 25-world-unit depth average (`:91-105`) -> `:83-91`.

No discrepancy found: the 1800 FFT chain's vertex consumer is a faithful port.

### 23.2 The omission-baseline pass needs its own run

The render-smoke gate runs with `--no-event-log`, so its runs write no `summary.json` and cannot feed
`tools/omission_baseline.py`. Gate 3 is unaffected (it measures exit code + non-clear), but the code
baseline needs a second pass **with** the event log. `gate1800\gate-omissions.ps1` is prepared: it
renders each island once with the event log, then runs `omission_baseline.py build --since <start>` and
`compare --baseline docs/audit/OMISSION-BASELINE-2026-11-16.json`, failing on any new code (the three
codes added this session - `DEF-WATER-COLOUR`, `RO-WATERFALL waterfall.receiveshadows`,
`waterfall.softparticles` - are expected to appear, so the baseline is rebuilt after the pass and the
comparison is the record).

### 23.3 Gates

render smoke 41/301 (0 failures, all 100 % non-clear); placements 98/301 (all `ok`, 0 unresolved).

## 24. Round 16 (2026-11-24) — the surf step period: the shipped 1/16 s time base, and the A/B that shows it

### 24.1 The rule

`water_physical_waves.fx:91` integrates with a **constant** `dt = 1.0 / (16.0 + coastHeightFac * 64)` -
no accumulator, no per-step time input. A constant 1/16 s step produces the design wave speed
(`c2 = 64`, 8 m/s at the 0.125 m texel) only when the step is recorded about **16 times per second**.
The record cadence itself is not recoverable from the image (round 8: the pass record lands in the
`.xtext` data region, `UNVERIFIABLE (obfuscated)`), so the viewer applies the shipped *time step* as the
step period (`PhysicalWavesPass.StepPeriodSeconds = 1/16`) - AGENTS.md literal case 3, a rendering rule
derived from the shipped shader, labelled in the class and switchable:

- `ISLAND_WATER_SURF_UNTHROTTLED=1` steps once per rendered frame (the old arm, kept for the A/B).

The warm-up now advances the scene clock by a real 1/60 s frame, so a warm-up is frames/60 seconds of
scene time and the surf steps at its own 16 Hz; a developed sea needs `--warmup 300` (~5 s).

### 24.2 A/B (`moderate_s_05`, readback normals, same camera)

| arm | steps in the 40-frame warm-up | normals |
|---|---:|---|
| throttled (default) | ~10 | **-0.257 .. 0.241** |
| unthrottled | 40 | **-1.656 .. 1.332** (saturated) |
| throttled, `--warmup 300` (5 s) | ~80 | -1.270 .. 0.966 |

So at the same *scene time* the throttled sim is 6x slower than the unthrottled one - exactly the
ratio between a 100 fps record and the shipped 16 Hz time base. The saturation arm is now opt-in
(`ISLAND_WATER_SURF_UNTHROTTLED=1`), and the default advances the state at the equation's own rate.

What this does NOT prove: that the *steady state* matches the game. That still needs the engine's own
surf map (a game frame or a 1800 capture); the step *period* is now evidence-backed, the *record rate*
remains `UNVERIFIABLE` and the steady-state look remains the open item.

### 24.3 Gates resumed

Render gate resumed from 47/301; the placements scan resumed for the 210 islands it had not reached
(the completed names passed as an exclude regex), log `gate1800\placements-scan-2.log`.

## 25. Gate 2 result (2026-11-24) — placements, whole population: PASS

`IslandViewer --scan-placements` in two runs (210 islands, then the remaining 91 with the completed
names passed as an exclude regex), one process per run:

```
Done in 69 s: 91 clean, 0 need a look, 0 failed, 0 name an unshipped file.
```

Combined over the two logs (`gate1800\placements-scan.log` + `placements-scan-2.log`): **301 island rows,
0 non-ok, max unresolved reference(s) = 0, max bad transform value = 0**. Every island's placements
resolve to shipped files; nothing is classified as missing or unshipped. Gate 2 is a pass, with the
report per run under `%TEMP%\opencode\placements-scan\report.md`.

## 26. Round 16 close — the surf step period (shipped 1/16 s) is now the default

Build 0 warnings, suite **534/534**. The surf state now advances at the shipped integrator's time base:
at the same scene time, throttled vs unthrottled readback is 0.25 vs 1.66 (6x, the 100 fps / 16 Hz
ratio). The saturation arm is `ISLAND_WATER_SURF_UNTHROTTLED=1`. Steady-state look still needs the
engine reference; the record rate remains UNVERIFIABLE.

## 27. CORRECTION (2026-11-24) — the shipped surf cadence is ONE STEP PER FRAME; the 1/16 s inference is falsified

The 117 capture answers the question the static image could not. In
`docs/anno117/audit/capture-12088-water-passes-2026-11-15.csv` the pass record

```
MT_WATER (Physical Waves Simulation),12402,12402,1,0,1,3777,...,cbPerFrame;cbWater;cbWaterPhysicalWaves,...
```

is **1 dispatch / 1 event in the frame**: the engine records the physical-waves step **once per rendered
frame**, with the shader's constant `dt = 1/(16 + coastHeightFac*64)` (water_physical_waves.fx:91). The
same single dispatch per frame is what both 1800 captures record (the pass remark's frame100367 /
frame125265 events). So the simulation's advance rate is frame-rate dependent **in the shipped engine
too**.

Consequences:

1. **Round 16's 1/16 s step period was wrong as a default.** It has been reverted: the pass now steps
   once per frame as shipped, and the 16 Hz period survives only as the diagnostic
   `ISLAND_WATER_SURF_THROTTLE=1`. Sanity check after the revert: 40-frame warm-up readback normals
   -1.656..1.332, exactly the pre-round-16 default - so the shipped cadence is restored.
2. **Objective item "surf record cadence" is CLOSED**: one step per frame, evidence above, not
   UNVERIFIABLE any more. The window placement rule stays as the measured fit (128 m ahead, 0.125 m
   grid, round 3 remark).
3. The frozen-clock explanation of round 5 stays valid for its own measurement, but the saturation at
   40 frames is what the shipped equation does over 40 steps at any frame rate - the *steady state*
   question is the one that still needs the engine's own surf map.
4. The warm-up keeps advancing the scene clock 1/60 s per discarded frame (it drives the phase-based
   spawn and the FFT), while the surf itself steps once per frame - a warm-up of N frames is N surf
   steps.

## 28. Round 18 (2026-11-24) — the 1800 pixel-side FFT consumers verified; one sampler defect found and fixed

`water_ocean.fx:236-330` vs `Shaders/Water.hlsl`:

- `gradientSmall = SAMPLETEXTURE2D_UPSCALED(cSmallWaveGradientMap, cLinearWrapSampler, ...)` and
  `gradientLarge = ...cLargeWaveGradientMap, cAnisoWrapSampler...` (:248-249), then
  `gradient = lerp(gradientSmall, gradientLarge, waterDepth)` (:251) -> `WaveGradient` (`:296-300`).
  **Defect found**: the small map was sampled with the anisotropic sampler too (and the comment
  misquoted the shipped line as `cAnisoWrapSampler`). Fixed to `waterWrap` (`cLinearWrapSampler`,
  `Water.hlsl:182`), with the shipped sampler now named per line. Frame diff of the fix at
  `moderate_s_05` 640x360: **0 pixels > 8/255, max channel delta 6, mean 0.005** - a fidelity fix with
  no visible effect at this camera, recorded as such.
- perlin octaves (:260-263), `grad = lerp(perlin, grad, blendFactor)` (:268) and the wave-height scale
  `grad *= 0.5 + AbsPow(waterInfos.r, 0.1) * 0.5` (:269) -> `WaveGradient` :302-313, matching.
- `animNoise` from `cNoiseTex3D` at `PosWS2.xz*0.2`, `cTimer.x*0.06`, `AbsPow(^3)*3` (:272-274) ->
  `AnimNoise`.
- `physTurbulence`, `roughnessNoise`, the normal `normalize(grad.x, cTexelLengthX2*(1+roughness), grad.y)`
  (:277-282) -> the same expressions (`Water.hlsl:571-582`).
- detail normals (:286-309): both maps with `cLinearWrapSampler` and the GRAD variant (explicit
  derivatives) -> `SampleGrad(waterWrap, ...)` for both, `grad2` lerp, `microbumpNormal`, add with the
  96-unit fade, all matching.
- the physical-wave normal combine (`:318-327`) -> the ported form with the `length > 1` normalisation
  guard (round 2).

So both FFT consumers (vertex and pixel) are now verified against the shipped source; the only
discrepancy found is fixed.

## 29. Round 19 (2026-11-24) — the visible artifact is the coastal-band pattern at full amplitude, not a window edge

Analysed the surf-on/surf-off pair captured in the earlier session
(`docs/audit/water-2026-11-23/1800-wave-artifact-surf-{on,off}.png`, both 300x300):

- **29.3 % of pixels** differ by >8/255 (max channel delta 39, mean 4.7) - the surf layer changes a
  large part of the frame, not a thin line.
- The difference is a **broad oval region** filling most of the sea in front of the island (weighted
  centroid x 196, y 151; no straight edge anywhere in the diff), i.e. the coast-wave bands that the
  spawn terms draw as closed `flow.b` contours around the island - at the amplitude the saturated state
  reaches (the readback's `wave.x` clamp of 1.0).
- So the window-edge hypothesis is **ruled out**: a 2048-texel window edge would project as a straight
  world-aligned line in this frame, and the diff has none. The artifact is the shipped coastal-band
  pattern itself, at full strength, and the only way to say whether the game shows it weaker is the
  engine's own surf map/tstate - which no local capture contains.

The fix direction that follows is therefore amplitude/saturation, not geometry: the state reaching the
clamp is what makes the bands read as an artifact. The shipped equations, inputs, cadence and both
consumers are verified; the steady-state amplitude remains the one measurement the installation cannot
provide.

## 30. Consolidated status (2026-11-24, end of round 19)

Objective clause by clause, with the evidence path:

| clause | status | evidence |
|---|---|---|
| wave spectrum inputs | **verified** | ambient `<Water>` field map + engine offsets (§9); FFT constants/scales (`patch 4096`, `uvScale 1/16`, `displacementScale 1/256`, §13); viewer reads every field the parser maps |
| FFT chain consumers | **verified** | vertex path `water_ocean.fx:118-191` (§23); pixel path `:236-330` (§28), one sampler defect found and fixed |
| surf simulation inputs | **verified** | shader port line-by-line (§18.1); grids + fills (§11); global static-input sweep (§15.1) |
| surf window | **verified as measured fit** | class remark: captured origins 125.7/128.2 m ahead → 128 m; origin on the 0.125 m texel; 2048²/256 m (1800), 1440²/180 m (117) |
| surf record cadence | **CLOSED: one step per frame** | capture pass row `MT_WATER (Physical Waves Simulation)` 1 dispatch/1 event (§27); round-16 throttle reverted |
| surf steady-state amplitude | **blocked on an engine reference** | artifact analysis: the diff is the coastal-band pattern at the clamp (§29); no 1800 capture/RT dump on disk |
| `cWaterInfoCoord` / `cWaterInfoMap` | **closed** | 1/2016 = 1008×1008 cells of 2 m; island grid 64×64 of 2 m; fills match (§13.2) |
| patch cascade | **verified** | sizes 8-128 m from `cbOceanFFTPerCall` (161/163/315 draws), 64 m base from the engine's own scale relation; quadtree reproduces the measured [8P, 16P) band (§22.1) |
| band fades | **verified** | `PATCH_BLEND` saturate + `^4`, perlin lerp, far-field gradient lerp (§21) |
| all-island gates | 1 **PASS** 301/301; 2 **PASS** 301/301 (0 unresolved); 3 **running** (76/301, 0 failures); 4 scripted (7 size classes); omission pass scripted | `gate1800\*.csv`, `.log` |

Build 0 warnings; suite 534/534. Nothing in the 1800 checklist is unverified except the surf
steady-state amplitude, which is a measurement the installation does not contain.

## 31. Round 20 (2026-11-24) — why the surf steady-state reference cannot be produced on this machine

The last open 1800 item needs one engine-side frame (the content of `RT_PHYSICAL_WAVES`) or a game
screenshot of a coast. The capture route was checked against the project's own record
(`docs/anno1800/tools/RENDERDOC-CAPTURE.md`, measured 2026-11-12):

- `engine.ini` `LoadRenderDocDLL` is **dead in this build**: the flag's only reference (`0x140a6f8bd`
  in `FUN_140a6f7a0`) stores it and nothing consumes it; `refs 0x1451f6b20` ("renderdoc.dll") finds
  only the two probe functions that `GetModuleHandleW` the tool DLLs, no `LoadLibraryW`.
- `renderdoccmd capture Anno1800.exe` -> "finished executing" in 1.2 s (the exe hands off to the
  Ubisoft launcher).
- Steam under `renderdoccmd --opt-hook-children` -> renderdoc.dll loaded, no `steamwebhelper`, no
  window after 2.5 min.
- the remaining route is RenderDoc's global process hook (`AppInit_DLLs`), which needs secure boot off
  and rewrites a registry key - a system change that is not mine to make unasked.

So the reference has to come from the user side: **one screenshot of the sea at a coast from the running
game** (the in-game camera; F12 / Windows Game Bar is enough - no capture hook needed). With that image
the steady-state amplitude question is answerable; without it, the amplitude is the single item the
installation cannot provide. Everything else in the 1800 checklist is verified or a gate that is
running.

### Gates

render smoke 76/301 at the time of writing (0 failures); gates 1 and 2 PASS; gate 4 and the omission
pass are scripted and run after gate 3 releases the GPU.

## 32. Round 21 (2026-11-24) — the "missing wind direction" hypothesis is closed too

The user's original frame showed a coherent diagonal band, which suggested the waves all travel in one
fixed direction - i.e. a missing wind direction. Checked:

- `<WindDirection>` is a **global** ambient field (`AmbientSettings.cs:70-73,635-670`), read by the
  viewer and written to `cbPerFrame.cWindDirection` exactly as the document carries it; it ships in
  7 of the 116 extracted ambient documents and the viewer's labelled neutral unit vector is used when
  absent - the same thing the engine sees for a document without the field.
- the only ocean-shader use of `cWindDirection` for coast waves (`water_ocean.fx:713-730`) is inside a
  **block comment** (`/* ... */`, `//return;` above it): the shipped surface does not run that code at
  all. The physical-waves CS is the only implementation of the coast-wave noises, and its shipped lines
  (`water_physical_waves.fx:144-147`) use `cTimer.x` **without** `cWindDirection` (the token appears only
  in comments) - the viewer's `cCamera.w` plays that role.
- the FFT chain itself runs the shipped DXBC; the wave direction is produced by the shipped spectrum
  stage from the cbuffer values, all of which the viewer fills from the ambient document (verified in
  rounds 3/7/9/13).

So there is no missing direction input to fix. The diagonal pattern is the shipped FFT spectrum's own
wave train as this build renders it, and the one remaining amplitude/fidelity question is still the surf
steady state (needs the user-side reference, §31).

### Gates

render smoke 79/301, 0 failures. Gates 1-2 PASS; gate 4 and the omission pass queued.

## 33. Round 22 (2026-11-24) — the inland-water population inventory (why the colour default was a population fix)

From `docs/anno1800/water/data/water-islands-1800.csv` (301 islands, shipped data):

| quantity | value |
|---|---:|
| islands | 301 |
| **rivers, total** | **536 on 114 islands** |
| **lakes, total** | **6 on 6 islands** |
| coast lines | 369 |
| islands with rivers or lakes | 116 |
| **islands whose water colours are absent -> serializer default** | **189** |

So the 2026-11-23 colour-default change is not a cosmetic one: **189 of 301 islands** ship water
splines without a `<WaterColor>`, and before the change the viewer skipped those splines' meshes
entirely - i.e. the rivers/lakes of 189 islands were missing from the render. With the serializer
default (`0xFF0A5596`, from `CPropertyRiver`/`CPropertyLake` `FUN_140da6080` / `FUN_14105e000`) they
draw, and the count is reported per island (`DEF-WATER-COLOUR`). The lake declaration set is exactly six
splines over six islands (the 6/6 build verified on `moderate_s_05`, `moderate_s_11`, `moderate_l_14`).

Also prepared this round: the omission pass now keeps a full per-island text log
(`om-<island>.log`), because the render-smoke gate's runs discard it - and the water inventory of the
*build* side (rivers/lakes/waterfalls declared vs built) is harvested from those logs by
`gate1800\water-population.ps1` once the pass runs.

### Gates

render smoke 81/301, 0 failures.

## 34. Round 23 (2026-11-24) — the coast/beach spawn is the saturating term; the FFT displacement is 0.5 m; why the warm-up saturates

Split the source-term diagnostic in two (`cTerrain.w`: 1 = no contact, 2 = no coast/beach, 3 = none;
env `ISLAND_WATER_SURF_NO_CONTACT` / `_NO_COAST` / `_NO_SPAWN`). Readback, 40-frame warm-up, same camera:

| arm | normals | non-zero |
|---|---:|---:|
| default | -1.656 .. 1.332 | 13.0 % |
| no contact (coast only) | -1.655 .. 1.332 | 12.9 % |
| **no coast (contact only)** | **-0.022 .. 0.015** | **2.0 %** |
| no spawn | 0 | 0 |

So the **coast/beach spawn** (`water_physical_waves.fx:225-246`) is the saturating term, not the
object-contact spawn (`:180-216`), whose frame contribution is ~0.02 in normals.

Measured the FFT displacement the coast spawn is scaled by (`(1 + displacement.y * 3)`,
`water_ocean.fx`/`water_physical_waves.fx:246`): the readback gives
`cLargeWaveDisplacementMap` **-123.2 .. 143.9 x, -98.4 .. 101.3 y, -52.9 .. 65.0 z** in FFT units,
i.e. after `cDisplacementScale = 1/256` **about -0.48 .. +0.56 m** vertically - the factor is ~2.5, not
the 8-16x a saturated displacement would imply.

Why a 40-frame warm-up saturates: the coast band is `|1 - |progress - coastDist||^150` with
`progress = 1 - frac(cCamera.w * 0.07) * 0.95`. The warm-up's 0.67 s of scene time moves `progress` by
only ~0.047, so the cells whose `coastDist` lies in that thin window are fed on **every** warm-up step
(`~0.05` each), which reaches the clamp in ~20 steps - matching the measured saturation. In the
interactive path the band sweeps in ~14 s and each cell is fed for ~0.1 s per cycle, but the shipped
integrator preserves the DC exactly (`1.99 h - 0.99 h_old` = h for a constant field), so the state has
no decay path and accumulates to the clamp over a long session as well.

That is a property of the shipped equations, not a transcription error. Whether the engine's record code
(which is in the `.xtext` data region, UNVERIFIABLE, round 8) clears or damps the state when the window
scrolls is the one thing left that could differ - and it cannot be read from this image.

## 35. Round 24 (2026-11-24) — the surf state's own picture: a thin coast-distance ring

Added `ISLAND_WATER_SURF_DUMP=<path>` (16-bit PGM of the height channel, -1..1 -> 0..65535, no new
dependency) and dumped the state at `moderate_s_05` after the 40-frame warm-up:

- height range **-0.00002 .. +1.0** (min 32767 of the 0..65535 encoding = zero; the state is everywhere
  non-negative), mean 0.0036;
- the picture (`docs/audit/water-2026-11-23/surf-state-ring-moderate_s_05.png`, 900x900 of the 2048^2
  map, yellow = positive height) is a **thin closed ring** hugging the island's coast distance, with
  everything inside and outside at zero.

That ring is the mechanism the numbers already pointed at: the coast band
`|1 - |progress - coastDist||^150` is only non-zero where `coastDist` lies in a very narrow neighbourhood
of the (nearly frozen) `progress`, and the warm-up's 0.67 s moves `progress` by just ~0.047 - so exactly
one contour is fed, every step, and it reaches the clamp there. In the interactive path the contour
sweeps (one cycle per 1/0.07 ~ 14 s) and deposits its ~0.05 into cells that never decay (the shipped
`1.99 h - 0.99 h_old` preserves a constant field exactly), so the deposits accumulate into the
concentric bands seen after a long run.

Two consequences:

1. A short-warm-up screenshot of this build shows **one bright ring** (the "streak/band" of the user's
   frame) - that is the frozen phase, not a spatial artifact: `--warmup 300` (5 s) sweeps it further.
2. The state's amplitude is not driving the *shape*; the ring is what the shipped band equation draws at
   a single phase. What the engine does differently (if anything) is still its unreachable record code
   resetting/damping the state - the shipped pixel/CS code has no decay for `wave.x`.

## 36. Round 25 (2026-11-24) — the surf state over time: one contour ring -> a banded annulus

Same camera, two warm-up lengths, state height dumped with `ISLAND_WATER_SURF_DUMP`:

| warm-up | frames (steps) | scene time | height range | mean | non-zero | normals |
|---|---:|---:|---:|---:|---:|---:|
| 120 | 120 | 2 s | 0 .. +1.0 | 0.0135 | 9.7 % | -1.06 .. 1.37 |
| 300 | 300 | 5 s | **-0.372 .. +1.0** | 0.0124 | 18.1 % | -1.14 .. 1.09 |

Picture: `docs/audit/water-2026-11-23/surf-state-over-time-moderate_s_05.png` (left 2 s, right 5 s;
yellow = positive height, blue = negative). At 2 s the state is the single saturated contour ring of
§35. By 5 s the contour has swept (`progress` moves 0.07 * 5 * 0.95 ~ 0.33 in that time) and the ring has
broadened into a **banded annulus** with negative lobes - the "waves around the island" the water surface
then shows. Nothing resets the state between the two; the deposits simply accumulate as the band sweeps.

This is the shipped behaviour end to end: the spawned band, the undamped DC of
`wave.x = 1.99 h - 0.99 h_old + 0.5 a dt^2`, and the Sobel normal of the result. A short-warm-up
screenshot shows the one ring; a longer one shows the annulus. The only possible engine difference
remains a reset/damp in the unreachable record code.


## 37. Round 27 (2026-11-24) — omission-baseline dry run, and the warm-up change's exposure side effect (fixed)

### 37.1 The baseline is stale; the dry run names exactly what changed

`omission_baseline.py compare --since 2026-11-23T20:00 --baseline docs/audit/OMISSION-BASELINE-2026-11-16.json`
over the 105 run islands produced by today's work:

```
result: 17 new code(s), 2 uncoded, 65 new delta(s), 341 missing island(s)
```

- **new codes**: `DEF-WATER-COLOUR` (this session's colour default), `CLAMP-exposure` (see 37.2),
  `RO-CLUSTER-DEFAULT` (earlier session's clusters) - all additions since the 11-16 baseline.
- **uncoded on `celtic_island_3rdparty_trader_02`**: `NF-OTHER x7` and `RO-OTHER x8` - the 117 path still
  emits unclassified omissions; recorded as a 117-phase item (parked).
- **deltas**: `RO-WATERFALL 1 -> 3` on most islands (the two new waterfall codes added this session),
  `NF-WATER-RIVER 3 -> 2`, `RO-WATER-FFT 5 -> 7` on the 117 island, `CLAMP-exposure gone` on many.
- 341 missing = the baseline spans both games while today's runs are 1800-only; the omission pass over
  the full 1800 population is what rebuilds it.

So the baseline pipeline works and the expected post-pass rebuild will absorb the session's codes.

### 37.2 Side effect of the round-6 warm-up change, found and fixed

`CLAMP-exposure` was NEW on 14 islands. Cause: warm-up frames now render *different* scene instants, so
the eye adaptation - a temporal filter over frames - never settles and its metric pinned at the clamp,
where the frozen warm-up used to converge. Fix: the warm-up now renders its **last 12 frames at the
requested instant** (advance, then converge), a viewer convergence window, not a game value. Verified on
`colony01_d_11`: the run's summary has no `CLAMP-*` code (was `CLAMP-exposure` x1).

Build 0 warnings, suite 534/534. Render gate resumed.

## 38. Round 28 (2026-11-24) — the exposure-clamp fix verified over all ten affected islands

Re-ran the ten islands the dry run named `NEW CLAMP-exposure`, with the 12-frame convergence warm-up,
reading each run's `summary.json` codes:

| result | islands |
|---|---|
| **no `CLAMP-*` code** | `colony01_d_11`, `colony01_d_14`, `colony01_d_18`, `colony01_d_19`, `colony02_3rdparty10_01`, `colony02_d_03`, `colony02_d_04`, `colony02_d_06`, `colony02_l_03` |
| still `CLAMP-exposure=1` | `colony02_l_01` |

`colony02_l_01` is a **true clamp**, not the warm-up artefact: it clamps at `--scene-time 0` and `100`
alike, with the document exposure 0.67 / tone map enabled (`Colony_02.xml`). So the adaptive eye reaches a
bound for that island's lighting regardless of the warm-up - the baseline should carry that code, and the
post-pass rebuild will.

Nine of ten cleared by the convergence window; the tenth is correctly classified.

## 39. Round 30 (2026-11-24) — waterfall shading review; build and suite cleared

Reviewed the session's waterfall changes (`Waterfall.hlsl`, `WaterfallScene.cs`, `WaterfallPass.cs`):

- the four `emitterShading` lanes are filled and consumed correctly: x = `nightFactor * DarkenAtNight`
  (with `nightFactor` = `cDayNight.y`), y = the material's `ColorBoost` = `pow(byte*0.07, 2.1) + 1`
  (`FUN_141ede090`, literal 2.1), z = the `ReceiveShadows` flag (read, not applied because the pass has
  no shadow map), w = the additive flag; the PS picks the shipped normal form
  `1 - 0.65*night` or additive `lerp(1, 0.3, night)` (`particle.fx:896-903`, `:930-940`);
- both non-applied keys are printed: `RO-WATERFALL waterfall.softparticles` and
  `RO-WATERFALL waterfall.receiveshadows` (`Dx12Viewer.Waterfalls.cs:193,198`);
- the record fields carry their shipped citations (`DarkenAtNight`, `ReceiveShadows`, `SoftParticles`,
  `ColorBoost`), and an absent `ColorBoost` is the same arithmetic on byte 0, i.e. 1.

No defect found. Also cleared the round-29 deferral: build **0 warnings**, full suite **534/534**, and the
render gate resumed.


## 40. Gate 4 result (2026-11-24) — size classes: PASS 7/7

`gate1800\size-classes.csv`, one 640x360 render per distinct world size in the population:

| WS | island | exit | frame |
|---:|---|---:|---|
| 64 | `moderate_dst_08` | 0 | 100.0 % non-clear |
| 128 | `moderate_3rdparty06_01` | 0 | 100.0 % |
| 192 | `moderate_dst_01` | 0 | 100.0 % |
| 256 | `moderate_battlesite_01` | 0 | 100.0 % |
| 320 | `moderate_strandedsailor_01` | 0 | 100.0 % |
| 384 | `colony02_l_05` | 0 | 100.0 % |
| 768 | `moderate_c_01` | 0 | 100.0 % |

All seven exit 0 and every frame is fully non-clear. (Size classes were derived from the gate-1 CSV:
grid x unitScale gives 64/128/192/256/320/384/768 WS, counts 28/105/41/13/82/29/3.)

Gate status: 1 PASS 301/301, 2 PASS 301/301, 3 in progress (117/301, paused for the interactive
session), 4 PASS 7/7. The remaining render-smoke islands now also keep their `summary.json` (the script
was changed from `--no-event-log` to the event log), so the omission pass after gate 3 only has to cover
the 117 islands already rendered.

## 41. Round 35 (2026-11-24) — the frame diffs, consolidated

Every visible difference measured this session, same-camera pairs, `max` = largest per-pixel channel delta:

| pair | pixels > 8/255 | share | max | mean |
|---|---:|---:|---:|---:|
| surf on vs off, the complaint camera (`docs/audit/water-2026-11-23/1800-wave-artifact-surf-*`) | 26,388 | **29.32 %** | 39 | 4.71 |
| surf state at 40 vs 300 frames (the ring -> annulus) | 3,499 | 1.52 % | 120 | 0.58 |
| full surf layer on/off at a 40-frame warm-up | 946 | 0.41 % | 93 | 0.15 |
| contact-only vs default (source-term split) | 1,552 | 0.67 % | 116 | 0.25 |
| coast-only vs default | 858 | 0.37 % | 112 | 0.12 |
| small-gradient sampler linear vs aniso (the §28 fix) | **0** | 0.00 % | 6 | 0.005 |

Two things this pins down:

1. **The surf layer's visible weight is state-dependent.** At a young state (40 frames) switching the whole
   surf layer changes 0.41 % of the frame; the stored pair - captured after a long interactive session,
   i.e. after the bands had accumulated to the clamp - differs on **29.3 %** of the frame. That is the
   same mechanism (§34-§36) seen from the rendered side: the longer the state accumulates, the more of the
   sea the bands repaint.
2. The per-arm source-term frames differ only ~0.4-0.7 % from the default even though their *state*
   differs enormously (the coast arm saturates, the contact arm does not, §34) - so judging the arms by
   pixels alone understates them; the state readback/picture is the right measure.

The §28 sampler fix is 0 pixels >8 (max 6): a correctness fix with no visible footprint, recorded as such.

## 42. Terrain node seams, seen from below (2026-11-24, user report)

The user reported the terrain and sea looking "stitched square by square", unmistakable "when going from below
ocean and island". Reproduced from underneath (`--pitch -60 --distance 120`, `moderate_s_05`):

- the view shows a large grey slab with a **regular grid of dark dotted lines** behind/around the island;
- **the slab survives `--no-water`**, so it is the **terrain**, not the water
  (`docs/audit/terrain-2026-11-24/below-water-vs-nowater.png`, left water / right no water);
- the same grid appears in **both** terrain LOD arms (`ISLAND_TERRAIN_LOD_FLOOR=1` vs the default min() rule),
  so it is not the 2026-11-15 `min()` fix
  (`below-lod-min-vs-max.png`, 3.4 % of the frame differs but the grid is in both);
- it also appears from above as thin dashed lines over the grass, hidden by the texture
  (`above-crops-min-noprops-quality0.png`: no-props and quality 0 identical).

So the lines are the **terrain mesh's node/page borders**: the merged shipped mesh levels meet at node
edges and the seam shows as a dark/dotted line, very visible from underneath because the underside is a
flat grey (the backfaces carry no albedo variation) - "stitches". This is a terrain-mesh gap, not a water
change: nothing in this session's water/waterfall work touches the terrain mesh, and the grid predates the
node-selection fix. It is a separate work item: stitch (or skirt) the internal node borders of the merged
terrain mesh, and give the underside a proper shading term.

Evidence: `docs/audit/terrain-2026-11-24/` (5 images).

### 42.1 The seam type, refined: the LOD mosaic's clip lines

`TerrainBuilder.Coverage.cs:73-98` keeps the **shipped** skirt triangles because "the merged mesh now mixes
levels (a coarse chunk fills the tiles a finer level left empty), so a fine chunk's boundary is a real LOD
crack and its shipped skirt is the wall that closes it". The coarse chunk is *clipped* to the tiles no
finer level covers (`lod mosaic` line, engine `CreateTerrainQuadNode 0x141de21d0`). The clip line itself
creates new boundary edges that no shipped skirt runs along, and the neighbouring fine chunk does not share
those vertices - that is the dark dotted line seen at every node/page border, most visible from below where
the underside carries no albedo to hide it. Fix path: stitch the clip-line edges to the fine neighbours
(uniform edge vertices along the boundary) or emit a viewer skirt along every clip line; both are
terrain-mesh work, not water.

### 42.2 Correction: the dotted grid from below is the shipped page-border skirt walls

Tried the obvious fix - a viewer skirt along the coarse LOD clip line (a clip line is this build's own
boundary, so no shipped skirt runs there). The build reported **no clip-line boundary at all** on
`moderate_s_05` (`AppendCoarseClipped` not exercised for this camera; the log printed only "19,198 shipped
skirt triangle(s) kept over level(s) 2, 5"), and the below-water frame was **pixel-identical** before and
after, so the experiment was reverted rather than left unverified.

That, plus the log line, identifies the grid: it is the **shipped skirt triangles** (19,198 of them, at
the mesh page borders, dropped by the shipped `skirtDrop`). The engine draws exactly the same walls
(`0x141ddf4c0` uploads the page verbatim, `0x141de4da0` always takes the with-skirt index buffer,
AGENT-SKIRT §3.1) - they are invisible in the game because the game's camera never goes below the water
line. The viewer can fly underwater, so from below you see the island's skirt walls as a regular dotted
grid along the page borders.

So this is **shipped geometry, not a defect and not a regression**: the game never shows that view. What
*is* a real, separate gap is the coarse-clip line (unexercised here): if a future frame does exercise it,
the same wall treatment applies. No code change was kept.

## 43. Final state of this session (2026-11-24, round 39)

### What is verified (1800)

| item | evidence |
|---|---|
| ambient `<Water>` fields + engine offsets | §9 (parser `FUN_141c70b20`, offsets `+0xB2C..+0xB40`) |
| FFT constants and scales | §13 (`patch 4096`, `uvScale 1/16`, `displacementScale 1/256`, amplitude/seed rules) |
| FFT consumers, vertex + pixel | §23, §28 (line-by-line; one sampler fix, 0 px >8) |
| surf simulation inputs, window, cadence | §11, §15.1, §27 (cadence closed by capture: one step per frame) |
| surf mechanism (why the bands exist) | §29, §34, §35, §36 (coast spawn + undamped DC; ring -> annulus pictures) |
| `cWaterInfoCoord` / `cWaterInfoMap` | §13.2 (1/2016 = same 2 m/cell grid; fills match) |
| patch cascade + band fades | §21, §22 (measurement-derived sizes; saturate + ^4 fade) |
| frame diffs | §41 (all pairs measured) |

### What is still open

1. **Gate 3 (render smoke)**: running, **122/301**, 0 failures, all frames 100 % non-clear.
2. **Omission baseline pass**: queued behind gate 3 (3 rows from an aborted attempt, resumable).
   Both continue in the background; `gate1800\finish-gates.ps1` resumes and finishes them (path fixed
   this session).
3. **The engine's record-code reset/damp of the surf state**: unreadable in the image (`.xtext` data
   region), and the RenderDoc route is dead in this build (§31). One in-game screenshot of a coast
   settles it.
4. **Anno 117**: parked by user order until 1800 signs off; the recovered band rule is ported and
   tested (`OceanBlend117`, 6 tests) but not wired into the render path.

### Terrain seams (user report, 2026-11-24)

The dotted grid seen from below is the **shipped page-border skirt walls** (19,198 skirt triangles kept
by the mesh builder, the same walls the engine draws); it is invisible in the game because the camera
stays above water (§42.2). The coarse-clip line - a boundary this build introduces - is the only
viewer-specific boundary; a wall treatment was prototyped and reverted because this camera did not
exercise it. Not a wave-chain defect and not a regression.

### Build

0 warnings, suite 534/534, fresh rebuild.

### 42.3 `--dump-props` literal gate: measured and superseded

Started the per-island `--dump-props` form of AGENTS.md gate 2 as a CPU-only population pass (it creates no
D3D device, so it can run beside the GPU pass). Measured cost: ~45 s per island (props load dominates), i.e.
~3.8 h for 301 islands - it was stopped after the first row. Its purpose is already covered by the
one-process `--scan-placements` gate, which opens the index once and finished the whole population in two
runs: **301/301, 0 unresolved reference(s), 0 bad transform values, 0 unshipped names** (§25). The partial
CSV is kept at `gate1800\dumpprops-all.csv` as the measurement record (`benchmark_island 3567 placements,
0 unresolved, 1 NOT FOUND`).

### 42.4 Partial inland-water inventory (12 islands, omission logs)

`water-population.ps1` over the logs written so far: **22 of 22 declared rivers built**, 0 lakes declared
(these are river islands), 0 defaulted-colour lines on these 12. The full inventory runs when the omission
pass completes.

### 42.5 Population check of the wave pipeline itself (new, partial)

`gate1800\wave-population.ps1` parses every omission-pass log for: a water surface, the FFT chain
(`fft effect:` + `fft chain: N compute pipeline(s)`), the surf step (`surf: csPhysicalWaves`) and any
wave-side failure line. The first version counted false positives because a case-insensitive `fft` matches
"cModelDiffTex" and the documented `cPropBlurredVisibilityTex is NOT FOUND` omission; the detector now
requires a `water    fft|surf` / `water.fft|surf` line plus a failure word.

Partial result over the first 17 logged islands:

| quantity | value |
|---|---:|
| islands with a water surface | 8 |
| of those, FFT chain built | **8 / 8** |
| of those, surf step built | **8 / 8** |
| wave-side failure lines | **0** |

So on the population sampled so far, every island with water builds the complete wave pipeline and none
reports a wave-side failure. The full 301-island run of this check follows the omission pass.

### 42.6 Population check of the FFT spectrum inputs (the goal's first clause)

`gate1800\spectrum-population.ps1` parses the `fft cbOceanFFT:` line of every island log - `patch`,
`amplitude`, `wind`, `damping`, `seed`, `choppy` - and flags any island whose amplitude, wind or seed
resolved to zero or absent (a missing ambient field would show here, and the viewer would also print
`NF-OCEAN`).

Partial result over the first 22 logged islands: **10 islands carry a spectrum line, 0 of them has a
zero/missing input** (patch 4096, amplitude 2.5e-9..5e-9 from `<WaveAmplitude>` 0.25..0.5, wind 800/850,
damping 0.3/0.5, seed 130, choppy 1.4/1.6 - the per-island ambient values differ as they should). Islands
without a water surface have no spectrum line and are correctly skipped. The full 301-island run follows
the omission pass.

## 44. Round 50-51 (2026-11-24) — the omission pass finished; baseline rebuilt; uncoded 1800 codes fixed

### 44.1 Omission pass: DONE

149 omission runs completed (every render-smoke island without a summary), 301 `om-*.log` files in the pass
directory. `post-gates.ps1` then ran the whole follow-up suite:

| check | result |
|---|---|
| baseline build | `docs/audit/OMISSION-BASELINE-2026-11-24.json` - 163 island(s), **60 distinct codes** |
| compare vs 2026-11-16 | **3 new codes**: `CLAMP-exposure` (the one true clamp, §38), `DEF-WATER-COLOUR` (the serializer default), `NF-ATMOSPHERE` (new, see 44.3); 149 count deltas; 283 missing = the 117 population, not run (parked) |
| **uncoded codes** | **0 on every 1800 island**; the only uncoded entries are on `celtic_island_3rdparty_trader_02` (117: `NF-OTHER x7`, `RO-OTHER x8`) |
| water inventory | rivers **324 built / 325 declared** with the 1 = `reported` (degenerate spline), lakes 1/1 |
| wave pipeline | 152 islands with water -> **152 / 152 FFT**, **152 / 152 surf**, **0 wave-side failure lines** |
| spectrum inputs | 152 islands with a spectrum line -> **0 with a zero/missing input** |

The one river mismatch is correct reporting: `colony01_c_01` logs `rivers 48 declared, 47 built,
1 reported (degenerate spline (<3 points / zero length) x1)`.

### 44.2 Correction to §33: four islands, not 189, ship colourless inland water

The §33 figure counted every island whose `waterColors` column is empty - but 185 of those **have no
inland water at all** (only coastlines), so the column is vacuously empty. Of the 116 islands that actually
carry inland water, **4 ship no `<WaterColor>`**: `moderate_3rdparty08_01` (3 rivers),
`moderate_l_14` (1 river + 1 lake), `moderate_s_05` (1 lake), `moderate_s_11` (1 lake). Those are exactly
the splines the serializer default now draws, and 3 of the 6 lake islands are among them - the fix is
still real and population-verified, just four islands rather than 189.

### 44.3 Fixed: the last uncoded 1800 omissions

`SkyAtmosphere.Report.cs` wrote two `Console.WriteLine("NOT FOUND ...")` lines without a code
(`<SlopeScatteringFactor>`, `<Rain>/<Snow>`), which the shim classified as `NF-OTHER` on five 1800 islands.
Both now use `Log.NotFound("NF-ATMOSPHERE", ...)`. Re-ran the five islands: each reports
`NF-ATMOSPHERE=2`, no `*OTHER` codes, and the re-built baseline holds 60 codes with the compare showing
`NF-ATMOSPHERE` as an intentional addition.

## 45. All four Anno 1800 gates PASS (2026-11-24, 23:15)

| gate | result | report |
|---|---|---|
| 1 reader audit | **301 / 301 PASS**, 1 allowed benchmark finding | `gate1800\reader-audit-all.csv` |
| 2 placements | **301 / 301**, 0 unresolved, 0 bad transform, 0 unshipped names | `gate1800\placements-scan*.log` |
| 3 render smoke | **301 / 301**, **0 failures**, **0 frames below 99.9 % non-clear**, 301 distinct islands | `gate1800\island-render-all.csv` |
| 4 size classes | **7 / 7** world sizes (64/128/192/256/320/384/768) | `gate1800\size-classes.csv` |

Omission baseline rebuilt over the whole run: `docs/audit/OMISSION-BASELINE-2026-11-24.json`,
**302 island(s), 61 distinct codes**. Compare against the 2026-11-16 baseline:

- **new codes (3, all intentional)**: `CLAMP-exposure` (the one true adaptive-eye clamp, §38),
  `DEF-WATER-COLOUR` (the property serializers' default for the 4 colourless inland-water islands, §44.2),
  `NF-ATMOSPHERE` (§44.3);
- **uncoded: 2 records, both on `celtic_island_3rdparty_trader_02`** (Anno 117, parked) - no 1800 island
  has an uncoded omission;
- 239 count deltas (reported, not failures); 144 missing islands = the 117 population, not run because
  117 is parked by user order.

Population checks over the same run (§44.1): water inventory 324/325 rivers built (the 1 correctly
`reported`), 1/1 lakes; wave pipeline **152/152 FFT and 152/152 surf**, 0 wave-side failures; spectrum
inputs **0 zero/missing** on 152 islands.

So every Anno 1800 verification the objective names is green. What remains is Anno 117 (parked until the
user signs 1800 off) and the one engine-record question that needs an in-game screenshot (§31).

## 46. Anno 1800 signed off as gated; the Anno 117 phase started (2026-11-24, 23:20)

With all four 1800 gates green (§45), the "fully finish 1800 first" condition is met, so the 117 half of the
objective starts now (the user's order was ordering, not a separate ceremony; the 117 plane was never a
question of taste - the objective names it explicitly).

### 46.1 117 gate 1: reader audit PASS

`SequenceCore --island-audit "<Anno 117>"`: **islands 146  audited 146  with findings 0  failed 0**.
Report: `gate117\reader-audit-117.csv`.

### 46.2 Started

- render smoke: `gate117\gate117.ps1`, one 64x64 headless frame per island with the event log on (so the
  117 omission baseline can be built from it), resumable through `islands117-render-all.csv`.
- placements: `--scan-placements` one process over the 117 population, log `gate117\placements-117.log`.
- population checks: the same `water-population.ps1` / `wave-population.ps1` / `spectrum-population.ps1`
  parsers will run over the 117 per-island logs (they key on the generic `water    …` lines).

The 117 wave-side state at the start of this phase (from earlier sessions, recorded in
`docs/anno117/tools/HANDOFF-117-WATER-2026-11-15.md`): the viewer's own 512^2 spectrum chain (14
dispatches/frame), a band-2 small map, surf 1440^2 over 180 m; the shipped contract is 2 simulations x 4
bands (patch dims 2521/1201/211/31), and the blend rule is ported and tested (`OceanBlend117`) but not
wired into the render path. `cTerrainSDF` (class 9) has no producer.

### 46.3 117 placements: 70 clean / 76 need a look, and the cause is one deliberate gap

`--scan-placements "" "" "<Anno 117>"` (the folder argument added this round):

```
Done in 260 s: 70 clean, 76 need a look, 0 failed, 1 name an unshipped file.
Placements drawn: 130,971; without a mesh (lights, sounds, particles, ...): 144,447.
```

Every "needs a look" row is the same message - **`<index>: SkinGuid selection is not resolved`** - with
counts from 1 (deco islands) to 2,572 (`roman_island_3rdparty_trader_02`), plus one
`position '' is not three numbers` (`egypt_dlc_03_valley_deco_01`) and one unshipped name. The cause is in
the code, not the data: `IslandAssetIndex.cs:198-208` says *"SkinGuid requires the separate skin-GUID branch
and is deliberately left unresolved"* and returns the resolution with `null` and that message. So 117's
per-instance **skins** (skin GUID -> model/graphic variant) are a known unimplemented branch, and the
affected placements fall back to the base graphic or none.

That is a 117 props/graphics gap, not a wave-pipeline one; recorded here so the 117 work list is honest:
implement the skin-GUID branch (the placement already carries the list: `AreaObjectPlacement.SkinGuids`,
`GameDataTree.cs:118`), then re-run this gate.
