# Runtime capture — settling what static analysis cannot

Game: 1800        Topic: tools
Status: current
Last verified: 2026-11-11 (mtime)
Supersedes: -        Superseded by: -

> Tool reference for everything below: `RENDERDOC-PLAYBOOK.md` (windows, capture options, the
> "geometry and tessellation shaders are not debuggable" limit, and the python calls —
> `GetUsage` to find a writer, `DebugPixel`/`DebugThread` to read a formula, `GetBufferData` for raw
> constant-block bytes).

Two questions are still open and both are runtime values, not code structure:

1. the **ambient/diffuse colours** the terrain lighting uses (`cLgtAmbient`, `cLgtDiffuse`), and
2. the **tint composition** (why multiplying the shipped tint atlas darkens by ~50 % and adds a
   magenta cast).

Static work recovered the *structure* (`docs\anno1800\reference\testings\AGENT-LIGHT.md`:
`ambient + diffuse·max(N·S,0)·π·0.25`) but not the numbers, because they come from ambient-graph
curve evaluation. The live reader below settled both numbers.

## Prerequisites — checked on this install

| requirement | state |
|---|---|
| RenderDoc | **not installed**; get 1.47 (Oct 2026) from renderdoc.org |
| Denuvo / anti-tamper | **absent** — no Denuvo files in the install |
| DRM present | `Bin\Win64\steam_api64.dll`, `Bin\Win64\UplayR2Unlocker.jsonc` |
| API | D3D12, feature level 12.0, RTX 4090 (runtime log) |

RenderDoc 1.47 supports D3D12 shader debugging, constant-buffer inspection (including unbounded
arrays) and texture inspection. No anti-tamper means injection should succeed.

## Procedure

1. RenderDoc → **Launch Application** → executable
   `...\Anno 1800\Bin\Win64\Anno1800.exe`, working directory the same folder.
2. Load a save and get into a session with terrain visible.
3. **F12**. Open the capture when the game exits.

## What to read out

### A. The terrain draw

In the Event Browser, find a draw whose pixel shader binds two `Texture2DArray` SRVs (`t14`, `t15`).
That is the opaque terrain (`TerrainDefault`, technique 0). Check the vertex shader input and the
index count against the mesh page sizes to be sure.

### B. The lighting constants — the actual numbers

Open the pixel shader's constant buffers. `cbPerFrame` is the 748-byte block; `AGENT-LIGHT.md`
proved `cLgtDirection` at **+0x130** and `cLgtDirectionInv` at **+0x140**. Record:

- `cLgtDirection` (should match the ambient document's `<LightDirection>` negated);
- `cLgtDiffuse` and `cLgtAmbient` — the two colours we are missing, wherever they sit relative to
  +0x130;
- any exposure/tonemap fields (the agent found them unused in `psTerrain`, confirm from the capture).

That single read replaces the placeholder `0.70/0.30` split in `Terrain.Colorize`.

### C. The tint textures

Identify `cNodeTintMap` (`t1`) and `cTerrainTintTex` (`t11`) in the same draw:

- open each in the Texture Viewer and check the **channel statistics** — is it a colour map (mean
  near neutral) or a detail/AO map (mean ~0.5, low saturation)?
- check whether they are `_SRGB` formats. A `BC1_UNORM_SRGB` tint multiplied into an already-sRGB
  albedo would explain both the darkening and the cast.

### D. The bake pass, if present in the frame

The splat bake only runs when a bake is pending, so it may not appear in an arbitrary capture. If it
does, record the **blend state** of `TerrainBakeSplat` — that is the one unknown left in
`AGENT-MATSHADER.md` §8.

### E. Shader bytecode

Export the terrain PS from the capture. That is the same code as `l_terrain.fx` in the shipped `.fxo`,
but with the pipeline state attached, so it settles the technique→blob mapping that was inferred.

## Alternative if RenderDoc is blocked

Ghidra 12.1+ ships an official **x64dbg debugger agent** (`Debugger-agent-x64dbg`). Setup, from
Ghidra's own docs:

```
cd <ghidra>\Ghidra\Debug
python3 -m pip install --no-index -f Debugger-rmi-trace\pypkg\dist -f Debugger-agent-x64dbg\pypkg\dist x64dbg_automate protobuf
```

Then launch the program with the `local-x64dbg` launcher and set a **hardware read breakpoint** on
the tier LOD² field (`settings+0xD4`) to settle the `+0x90` vs `+0x198` question, or on
`cbPerFrame` to read the colours. `ret-sync` / `Gx64Sync` are lighter alternatives that only
synchronise addresses and comments.

## Results from the first live session (PID 30468)

### `cbPerFrame` — measured layout

Breakpoint on the upload at `0x141e68674` (`mov r8d,2ECh` / `mov rdx,rdi` / `call [rax+48h]`); the
source block is **RDI**, 748 bytes. Decoded as floats:

| offset | value | meaning |
|---|---|---|
| `+0x120` | `1.3955, 1.3955, 1.3955` | grey scalar triple |
| **`+0x130`** | `0.1927, -0.6118, 0.7672` | **`cLgtDirection`** (time-of-day adjusted) |
| **`+0x140`** | `-0.1927, 0.6118, -0.7672` | **`cLgtDirectionInv`** (exact negation) |
| `+0x170` | `2.4519, 2.7706, 2.9152` | colour triple, **blue-dominant** |
| `+0x180` | `3.7558, 2.6097, 1.0455` | colour triple, **warm / orange** |

Note `cLgtDirection` is **not** the document vector `(-0.328436, -0.629321, 0.704333)` — the running
game had already recomputed it for the current time of day (`FUN_141c719f0`), exactly as
`AGENT-LIGHT.md` predicted. That is why the document value is not what the shader sees.

The two colour triples are the ambient/diffuse pair, and the **shader confirms which is which**.
In `01_psTerrain.asm` (`cbPerFrame` = `CB3`), register 23 is `+0x170` and register 24 is `+0x180`:

```
 977-985  sample the reflection cube (T26/T27) along the normal, blend by CB3[21].w,
          multiply by albedo, then  mul r9.xyz, r9.xyzx, CB3[0][23].xyzx
1004      mul r8.xyz, r3.zzzz, CB3[0][24].xyzx      ; r3.z = AO from cOcclusionProbeTex
1021-1022 dp3 r4.w, r0.xyzx, -CB3[0][19].xyzx        ; N · L, clamped   (CB3[19] = cLgtDirection)
1046-1048 r0.x = NdotL * ... * 0.25 ;  r9 = r8 * r0.x
```

So register 24 is the colour that is multiplied by `N·L` and `0.25` — the **diffuse/sun** term — and
register 23 scales the prefiltered reflection cube — the **ambient/sky** term. That matches the
colour temperatures exactly:

```
cLgtAmbient  (CB3[23], +0x170) = (2.4519, 2.7706, 2.9152)   sky, blue-dominant
cLgtDiffuse  (CB3[24], +0x180) = (3.7558, 2.6097, 1.0455)   sun, warm
cLgtDirection (CB3[19], +0x130) = (0.1927, -0.6118, 0.7672)
```

Register 19 = `0x130`, which independently confirms the `cbPerFrame+0x130` offset from
`AGENT-LIGHT.md`. The `0.7·(1−N·S)²` normal-map blend is visible at lines 1005-1010, and the final
`×0.25` at line 1047.

Both colours are HDR (>1), so a viewer cannot use them raw without the engine's tone mapping; they are
recorded as the reference target rather than pasted into the shader.

### What is still not proven

- The function that fills `+0x170..+0x188`; the register mapping and the live colours settle which
  triple is ambient and which is diffuse, but not the writer.
- The `(0.30, 0.37, 0.40)` triple has not been located in this block. It is the non-complex branch
  of `EnvIrradiance` (`functions_pbr_lighting.fxh:356-360`); the engine defines
  `USE_COMPLEX_LIGHTING` for terrain, so the viewer samples the shipped diffuse cubes instead
  (`docs/anno1800/engine/TERRAIN-DEFINES-RE.md`).

## Verification — the live reader (`tools/annore/live_read.py`)

The reader is read-only: `OpenProcess` + `ReadProcessMemory` + `VirtualQueryEx` +
`EnumProcessModules`. No debugger is attached, no breakpoint is set, nothing is written to the
process and no thread is suspended. It is the replacement for the breakpoint method above, which is
what crashed the game the first time.

### How to run it

```
python tools\annore\live_read.py             # auto-detect pid, statics only (fast)
python tools\annore\live_read.py 27868       # explicit pid
python tools\annore\live_read.py --no-scan   # CEngineSettings + CAmbientSettings only
python tools\annore\live_read.py --scan      # also cross-check cbPerFrame by signature scan
python tools\annore\live_read.py --full-scan # remove the 2 GB scan budget (slow)
```

Exit code 0 = values printed, 1 = no live session, with the reason printed on stdout.

### Static chains — no scanning needed

| object | chain | evidence |
|---|---|---|
| `CEngineSettings` | `*(0x1462bc5e8)` | `FUN_141e678a0` reads `DAT_1462bc5e8` and `+0x4c`; tier at `+0x90`, LOD0..4 at `+0x30..0x40` |
| `cbPerFrame` | `*(0x1462bc5f8) + 0x60` | `case 6` of `FUN_141d37919` allocates `0x390` and stores it in `DAT_1462bc5f8`; `FUN_141e678a0` sets `puVar1 = param_1 + 0x60` and uploads `0x2ec` from it |
| `CAmbientSettings` | `*(*(0x1462bc7d0) + 0x4d60) + 0x1048` | `FUN_141e95bc0` calls `FUN_141e43a90(*(param_1 + 0x4d60) + 0x58, ...)`; `FUN_141e43a90` runs `FUN_141c719f0(param_1 + 0xff0)`, and `FUN_141c719f0` reads `+0x6f8/+0x6fc/+0x700` as the light direction |

`cbPerFrame`'s owner is `DAT_1462bc5f8` **inferred** from field offsets: `FUN_141d57320` walks
`param_1 + 0x378..0x388` before calling `FUN_141e678a0(param_1)`, and `FUN_141d57630` walks
`DAT_1462bc5f8 + 0x378..0x388`. The live run corroborates it (unit direction, exact negation,
`+0x18C` equal to `<Exposure>`).

### Output, 2026-11-03, pid 27868, session loaded

```
pid 27868   module base 0x7FF7109B0000
CEngineSettings  0x14F3DC42F90   view 750   LOD 30/60/100/200/600
CAmbientSettings 0x14F3E9C5DE0   doc Moderate_01 (LightDirection match, 4 doc(s) share it)
  wave amp 0.25 chop 1.6 size 800 damping 0.5 seed 13 viewdepth 12
  +0x6F8 light    (-0.328436, -0.629321,  0.704333)  |v| 1.000000
  +0xB54 deep     ( 0.054902,  0.160784,  0.270588)
  +0xB60 shallow  ( 0.000000,  0.776471,  0.815686)
  doc water      deep (0.054902, 0.160784, 0.270588) shallow (0.0, 0.77, 0.82)  (max delta 0.006471)
cbPerFrame       0x14F3E193E90   (0x390 object 0x14F3E193E30 + 0x60)
  +0x130 cLgtDirection    ( 0.163367, -0.625444,  0.762976, 2.44006)
  +0x140 cLgtDirectionInv (-0.163367,  0.625444, -0.762976, 1)   exact negation
  +0x170 cLgtAmbient      ( 1.802912,  2.152930,  2.724705, 0)
  +0x180 cLgtDiffuse      ( 3.263201,  2.702676,  1.878974, 0.63)
```

`--no-scan` prints the same block minus the four `cbPerFrame` lines, which it replaces with
`cbPerFrame       skipped (--no-scan)`.

### What this run settles

- **The ambient object holds the document vector, not a time-of-day one.** `+0x6F8` is
  `(-0.328436, -0.629321, 0.704333)`, exactly `<LightDirection>` in `moderate_01.xml` (which has
  `<TimeEnabled>0</TimeEnabled>`). `FUN_141c719f0` *reads* `+0x6f8/+0x6fc/+0x700` and writes the
  adjusted vectors to `+0x6d4` and `+0x6ec`; it never writes `+0x6f8`. The earlier note that the
  game had recomputed `+0x6F8` is therefore wrong about the mechanism — `cbPerFrame +0x130` is the
  adjusted vector, and it is copied from `DAT_1462bc798 + 0xb0`, not from the ambient object.
- **The water colours are not reproduced exactly**, so colour equality is not a valid anchor test.
  Live `WaterColorShallow` is `(0, 0.776471, 0.815686)` against `(0, 0.77, 0.82)` in every shipped
  document with the same wave block — a delta of `0.006471`. `WaterColorDeep` does match exactly.
  The document is therefore identified by `LightDirection`, and the water delta is printed rather
  than hidden.
- **The anchor `(0.25 at +0xB30, 12.0 at +0xB44)` is structurally correct but not unique.** In the
  session used for the anchor probe it matched **23** live ambient areas, all with `amp 0.25`,
  `chop 1.6`, `size 800`, `seed 13`, `viewdepth 12` — which is why the static chain is used and
  the scan is only a fallback. The `0x14` gap between the two anchor fields is exactly the five XML
  fields between them (`WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed`),
  and the live `seed` reads `13` as an integer — that is what makes the anchor trustworthy at all.
  One of the 23 had `|light| = 0` (an uninitialised copy), so a unit-vector check is required.
- **`+0x170` is ambient/sky and `+0x180` is diffuse/sun.** Live: `(1.80, 2.15, 2.72)`
  blue-dominant vs `(3.26, 2.70, 1.88)` warm. This confirms the shader register mapping
  (CB3[23] / CB3[24]) recorded above with a second, independent session.
- **`+0x18C` reads `0.63`, equal to `<Exposure>0.630000`** in the same document. Inferred: the
  shader consumes `.xyz` only, so this word is exposure rather than a colour component.

### Correction to the requested `cbPerFrame` signature

The signature "(a,b,c,1.0) followed `0x10` later by (-a,-b,-c,1.0)" **does not occur**. The live
block reads

```
+0x130  ( 0.163367, -0.625444,  0.762976,  2.44006)
+0x140  (-0.163367,  0.625444, -0.762976,  1.0)
```

The triple is unit length and exactly negated, but the w of the *direction* is a scale
(`2.44006`, copied from `DAT_1462bc798 + 0x154`), and only the w of the *inverse* is the 0.0/1.0
flag (`+0x1AC`, `fVar42`). A scan requiring `1.0f` at both positions therefore misses this block
even inside its own region (`strict 0, relaxed 1` below). The implemented signature is: **unit
triple at `p`, exact negation at `p+0x10`**, anchored on a `1.0f` at either `p+0xC` or `p+0x1C`,
with the literal form still reported as a separate `strict` hit class.

Validated end to end against the live block: scanning only the 2.67 MB region containing
`0x14F3E193E90` returns exactly one hit, at that address:

```
scanned 2.67 MB, strict 0, relaxed 1, truncated False
  hit block 0x14F3E193E90 dir ( 0.163367,-0.625444, 0.762976)  <-- static block
static block found: True
```

### Failure modes (tested)

| state | printed | exit |
|---|---|---|
| no process | `NO SESSION  Anno1800.exe is not running` | 1 |
| bad pid | `NO SESSION  Anno1800.exe module not found in pid N` | 1 |
| menu / engine not initialised | `NO SESSION  DAT_1462bc5e8 is null (engine not initialised)` | 1 |
| ambient chain unresolved | `NOTE  ambient chain: ...` then `NO SESSION  CAmbientSettings not resolved (no session loaded?)` | 1 |
| `cbPerFrame` signature not found | `NO SESSION  cbPerFrame not found by signature within the N GB budget; try --full-scan` | 1 |

The menu rows were exercised by patching the statics in-process, because the live process was in a
session; the "not running" and bad-pid rows were run for real (the first by stubbing
`find_anno_pid`, since the game was up).

### Scan budget — why it is not the default

A full walk reads about 17 GB of the ~19 GB process. On 2026-11-03 a full walk (17.6 GB, 214 s)
coincided with a Windows Error Reporting `AppHangTransient` for `Anno1800.exe` and the process
exited. Read-only `ReadProcessMemory` cannot corrupt the game, and causation was not established,
but paging in the entire working set is a real cost on a machine that is already using most of its
RAM. The scan is therefore bounded to 2 GB by default, `--full-scan` is opt-in, and both objects
resolve through statics without scanning at all. A 0.25 GB bounded scan takes 0.5 s.

## File-level read order — ETW, and its hard limit

A second, complementary capture answers a question static analysis cannot: **in what order the engine
touches files**. Method:

```
wpr -start FileIO -filemode          (elevated; ~7.7 GB for a full session)
# launch the game, load an island
wpr -stop load_capture.etl
tracerpt load_capture.etl -o load_capture.csv -of CSV -y     (~29 GB, ~14 min)
python tools\annore\parse_fileio.py <etl>
```

The CSV is space-padded with unquoted commas inside `User Data`, so `csv.reader` cannot parse it —
line regexes only. `Create` rows carry the path (last quoted string) and the FileObject (first
16-hex token); `Read` rows carry the FileObject as the *second* 16-hex token, so reads are joined to
paths through the Create that opened the handle.

**The limit, stated plainly:** Anno keeps `.ctt`, `.tmc`, `.dds` and `.fxo` *inside* `.rda`, so the
trace never shows those names. What it can show is which `.rda` archives are opened, in what order,
and how many reads / bytes land on each — i.e. the archive access schedule, not the member schedule.

## Why this matters

Both runtime values are now read without a debugger: `cLgtAmbient`/`cLgtDiffuse`/`cLgtDirection`
from `cbPerFrame +0x130/+0x170/+0x180`, and the tint composition from
`UncompressTintColor` (`functions_terrain.fxh:95-126`), which the viewer implements per channel.
The remaining open item is the writer of `+0x170..+0x188`, not the values themselves.
