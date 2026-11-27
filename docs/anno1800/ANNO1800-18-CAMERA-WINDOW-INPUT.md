# Anno 1800 — camera, sequences, window, input, loading screen, launch picker

Game: 1800        Topic: camera / window / input
Status: current — the ONE Anno 1800 camera + window + input document (merged 2026-11-27, condensed 2026-11-27)
Last verified: 2026-11-14
Supersedes: anno1800/engine/ENGINE-CAMERA.md, anno1800/engine/CAMERA-SEQUENCES.md,
            anno1800/engine/ENGINE-WINDOW.md, anno1800/engine/ENGINE-INPUT-ACTIONS.md,
            anno1800/engine/ENGINE-LOADING-SCREEN.md, anno1800/engine/VIEWER-GAME-PICKER.md
            (archived under `anno1800/archive/superseded-2026-11-27/engine/`, see `docs/MOVED.md`)
Primary elsewhere: [`engine/engine-input-actions.tsv`](engine/engine-input-actions.tsv) (generated id table, linked
            not pasted); device/frame/pass detail beyond the swapchain → `ANNO1800-16-RENDERER-CORE.md`;
            graphics-settings object (`settings+0x70` vsync, quality-tier `ViewDistance`) →
            `ANNO1800-17-GRAPHICS-SETTINGS.md`; FileDB v1 container → `ANNO1800-01-CONTAINERS-FILEDB.md`;
            `.cfg` `<Sequences>` → `ANNO1800-03-CFG-OBJECT-CONFIG.md`; `.rdm` animation →
            `ANNO1800-04-RDM-MESH-SKELETON.md`; island transform `cTrnIslandMatrix0/1` →
            `ANNO1800-09-TERRAIN-PAGES-MESH.md`; shadows light view → `ANNO1800-15-SHADOWS.md`;
            PHXSC scene format → `ANNO1800-21-PHX-UI.md`; Anno 117 → `docs/anno117/`.
Ledger rows: none yet — proposed rows in §Z

Order follows the engine: what the camera is (§1) and what plays it (§2); the window that shows it (§3) and its
swapchain (§4); the input id space on top of keyboard/mouse (§5); then the two **viewer** pieces that wrap the launch —
the loading screen built from shipped data (§6) and the game picker (§7). §6 and §7 describe viewer code; where they say
what the game ships, the value is labelled. Labels: **CONFIRMED** (address + instruction, or data counts),
**INFERRED**, **OPEN** / **UNKNOWN**, **NOT FOUND**. Merging did not upgrade any label. Ghidra projects:
`ghproj_renderers` (camera), `ghproj_anim` (window first pass), `ghproj_targets` (window second pass) — disposable
copies; the authoritative `ghproj` was not written to.

## 0. Section map

The previous merged layout kept each source as a part with its own numbering; this condensed layout merges the
window source's "second pass" (old §19) into the section it corrects and splits the swapchain into §4.

| source | old heading (source §) | previous merged § | new § |
|---|---|---|---|
| ENGINE-CAMERA | Verdict | §1 | §1.0 |
| ENGINE-CAMERA | 1. view matrix LH; 2. projection; 3. Up is Y; 4. shaders do not flip | §1.1–§1.4 | §1.1–§1.4 |
| ENGINE-CAMERA | 5. shipped camera config | §1.5 | §1.5 |
| ENGINE-CAMERA | 6. why a mirror; 8. why the earlier LH test "did not reproduce the layout" | §1.6, §1.8 | §1.6 |
| ENGINE-CAMERA | 7. What the viewer does now (7.1–7.4) | §1.7 | §1.7 |
| ENGINE-CAMERA | 9. Not settled | §1.9 | §O O1.1–O1.4 |
| ENGINE-CAMERA | 10. Scans run | §1.10 | §1.8 |
| CAMERA-SEQUENCES | 1. Camera sequence (+ `.bin` decoy, `.a6cam`, FileDB v1, decoded content) | §2.1 | §2.1 |
| CAMERA-SEQUENCES | 2. Object animation; 3. Scenario scripts; 4. `flow`; 5. What the editor should read | §2.2–§2.5 | §2.2–§2.5 |
| ENGINE-WINDOW | 0. Short answer; 1. Where the code lives; 2. `COutputWindow` layout | §3.0–§3.2 | §3.0–§3.2 |
| ENGINE-WINDOW | 3. hidden helper + 19.3 second pass | §3.3, §3.3.1 | §3.3 |
| ENGINE-WINDOW | 4. main window (4.1–4.4) | §3.4 | §3.4 |
| ENGINE-WINDOW | 5. style flag word | §3.5 | §3.5 |
| ENGINE-WINDOW | 6. Message loop + 19.7 | §3.6, §3.6.1 | §3.6 |
| ENGINE-WINDOW | 7. window procedure (7.1, 7.2, 7.5) + 19.6 | §3.7, §3.7.7 | §3.7 |
| ENGINE-WINDOW | 7.3 raw mouse + 19.4 | §3.7.3, §3.7.6 | §3.8 |
| ENGINE-WINDOW | 7.4 cursor confinement; 10. Cursor | §3.7.4, §3.10 | §3.9 |
| ENGINE-WINDOW | 8. Keyboard + 19.5 | §3.8, §3.8.1 | §3.10 |
| ENGINE-WINDOW | 9. DPI | §3.9 | §3.11 |
| ENGINE-WINDOW | 13. Mode switching | §3.13 | §3.12 |
| ENGINE-WINDOW | 15. Appendix — Win32 function-pointer table | §3.15 | §3.13 |
| ENGINE-WINDOW | 16. What the viewer has to reproduce | §3.16 | §3.14 |
| ENGINE-WINDOW | 18. Reproducing the analysis | §3.17 | §3.15 |
| ENGINE-WINDOW | 11. Swapchain (11.1–11.4) + 19.2 | §3.11.1–§3.11.4, §3.11.6 | §4.1, §4.2 |
| ENGINE-WINDOW | 11.5 `Present` | §3.11.5 | §4.3 |
| ENGINE-WINDOW | 12. Resize + 19.1 vtable base | §3.12, §3.12.1 | §4.4 |
| ENGINE-WINDOW | 14. Device / swapchain creation order | §3.14 | §4.5 |
| ENGINE-WINDOW | 17. UNKNOWN; 19. intro; 19.8 Still not established | §O, §3 | §O, §3 preamble |
| ENGINE-INPUT-ACTIONS | 1–7 | §4.1–§4.7 | §5.1–§5.7 |
| ENGINE-LOADING-SCREEN | 0–9 | §5.0–§5.9 | §6.0–§6.9 |
| VIEWER-GAME-PICKER | 0–7 | §6.0–§6.7 | §7.0–§7.7 |

## 1. Engine camera — handedness, projection, up axis, `camera.xml`

Source: `ENGINE-CAMERA.md` (2026-11-07). Every address is CONFIRMED by the line quoted with it unless marked.

### 1.0 Verdict

The engine's camera is **left-handed end to end**; the viewer now uses the same LH pair (§1.7), so at the same eye,
target and up the two agree and the horizontal mirror is gone. Elevation and FOV come from `camera.xml`; the azimuth is
not shipped.

| | engine | viewer (`Camera.cs`) |
|---|---|---|
| view basis | LH: `z = normalize(target−eye)`, `x = normalize(cross(up,z))`, `y = cross(z,x)` | LH port |
| projection | LH, `w' = +z_view`, depth `[0,1]` | LH port |
| up | world Y | world Y |
| world-axis flip in the vertex path | none | none |
| vertical FOV | 0.55 rad at the default preset | loaded from the shipped default preset |
| pitch field | 0.875 rad at the default preset; mapping to eye elevation INFERRED | loaded; sign logged as an omission |
| eye-focus distance | 60 world units (`Height`, default preset 9) | orbit radius `Height / cos(Pitch)` |
| azimuth | **not shipped** — runtime camera state | neutral yaw 0, `RenderOmission` |

### 1.1 The view matrix is left-handed

**Builder `0x141fb18e0`** (`FUN_141fb18e0`, body `141fb18e0..141fb1ff8`): `fVar21 = target.x - eye.x` … normalise →
zaxis; `fVar29 = up.y*dirZ - up.z*dirY`, `fVar22 = up.z*dirX - up.x*dirZ`, `fVar26 = up.x*dirY - up.y*dirX` = `cross(up,
zaxis)` → xaxis; `fVar23 = rightZ*dirY - rightY*dirZ`, `fVar27 = rightX*dirZ - rightZ*dirX`, `fVar30 = rightY*dirX -
rightX*dirY` = `cross(zaxis, xaxis)` → yaxis; `param_1[0..11]` = columns right/up2/dir, `param_1[0xc]=-dot(eye,right)
param_1[0xd]=-dot(eye,up2) param_1[0xe]=-dot(eye,dir) param_1[0xf]=1`. That is `D3DXMatrixLookAtLH`, translation in the
last row (indices 12..14), row-vector layout for `mul(float4(pos,1), M)`. Handedness is decided by the zaxis subtraction
alone: `param_3 − param_2` = `target − eye` (`fVar21 = *param_3 − fVar5`, `fVar5 = *param_2`) → view `+Z` into the screen.

**The main camera calls it** — matrix update `0x141c79ff0`, call site `0x141c7a14e`:

```
141c7a132: MOVSS XMM0,dword ptr [RSI + 0x2c]      ; roll
141c7a137: LEA RDX,[RSI + 0x8]                    ; arg2 = eye    (camera+0x08)
141c7a145: LEA R8,[RDX + 0xc]                     ; arg3 = target (camera+0x14)
141c7a13b: LEA R9,[RDX + 0x18]                    ; arg4 = up     (camera+0x20)
141c7a149: LEA RCX,[RSP + 0x54]                   ; arg1 = out
141c7a14e: CALL 0x141fb18e0
141c7a16b: MOVUPS xmmword ptr [RDI],XMM0          ; RDI = RSI+0x150 -> camera view matrix
```

Camera object: `eye @ +0x08`, `target @ +0x14`, `up @ +0x20`, `roll @ +0x2c`, `view @ +0x150`, `proj @ +0x210`, previous
view `+0x1d0`, `view × proj` at `+0x2d0` (`fStack_164 = *pfVar3*view[0][0] + ... + view[0][3]*proj[3][0]` = `(V·P)[0][0]`).

### 1.2 The projection is perspective, left-handed, depth `[0,1]`

**Builder `0x141c6d430`** (`FUN_141c6d430`), called from `0x141c7a1ae` with `RDX = camera+0x130`; result copied to
`camera+0x210` (`141c7a1ba LEA RBX,[RSI+0x210]`, four `MOVUPS`). Parameter block from ctor `0x141c78f00`:

| offset | idx | ctor value | meaning |
|---:|---:|---|---|
| `+0x130` | 0 | `0` | flags: bit0 aspect from viewport, bit1 far from quality tier, bit2 orthographic |
| `+0x134` | 1 | `0x3f490fdb` = 0.7853982 | vertical FOV (π/4) |
| `+0x138` | 2 | `0x3f000000` = 0.5 | near |
| `+0x13c` | 3 | `0x447a0000` = 1000.0 | far (per tier: `141c7a126 MOV ECX,[RAX+0x90]; 141c7a12c MOV [RSI+0x13c],ECX`) |
| `+0x140` | 4 | `0x3faaaaab` = 1.3333 | aspect |
| `+0x144` | 5 | `0x42c80000` = 100.0 | width (ortho) |
| `+0x148` | 6 | `0.0` | depth range min |
| `+0x14c` | 7 | `0x3f800000` = 1.0 | depth range max |

Perspective branch (`141c6d4d8 TEST CL,0x4; JZ 0x141c6d5ba`): `141c6d5ba: MOVSS XMM6,dword ptr [RDX + 0x4]` (fov),
`141c6d5bf: MULSS XMM6,dword ptr [0x14550d700]` (×0.5, `0x14550d700 = 0x3f000000`), `141c6d5d0: CALL 0x144999cf0` cos,
`141c6d5dc: CALL 0x14499aa00` sin, `141c6d628: DIVSS XMM9,XMM0` cot, `141c6d67f: MOV dword ptr [RBP + -0x4d],0x3f800000`
— element 11 (M34) = +1.0 (stack base `RBP-0x79`, `[RBP-0x4d]` = base+0x2c). The `-near·far/(far−near)` term goes through
the sign mask `0x14550f8c0` = `0x80000000` (`141c6d647..141c6d654`); element 15 from zeroed globals
`0x1462da274..0x1462da2ac` (all `00`, `M44 = 0`). Stored matrix:

```
[ cot(f/2)/aspect   0           0                                 0 ]
[ 0                 cot(f/2)    0                                 0 ]
[ 0                 0           (dmax-dmin)·far/(far-near) + dmin  1 ]
[ 0                 0           -(far/(far-near))·near·(dmax-dmin) 0 ]
```

`M34 = +1` ⇒ `w' = +z_view`, positive in front — only LH; `Matrix4x4.CreatePerspectiveFieldOfView` (RH) gives −1. Depth
`[0,1]` from `dmin`/`dmax`. Orthographic branch (`0x141c6d4e1`): `141c6d528 MOV dword ptr [RBP + -0x3d], 0x3f800000` —
element 15 = 1, element 11 = 0. The island camera never takes it (ctor leaves `+0x130` = 0; `0x141c79ff0` only tests bit0
and bit1). The far plane is finite; the `terrain.fxh:574-576` "infinite z-plane" comment is a leftover (§C C3).

### 1.3 Up is Y

1. Ctor `0x141c78f00`: `param_1[4] = (ulonglong)DAT_14550d868 << 0x20;` writes `camera+0x20` = (0, 1.0f) with
   `0x14550d868` = `0x3f800000` (also the length normaliser in `0x141c79520`); `*(undefined4 *)(param_1 + 5) = 0` clears
   `+0x28` → `up = (0,1,0)`, the `arg4` of `0x141fb18e0`.
2. `IslandPositionToWS` (`functions_terrain.fxh:605-614`) rotates `p.xz` only, `result.y = p.y;`.
3. The light view passes `up = (0,1,0)` when not axis-aligned (`ANNO1800-15-SHADOWS.md`, ex `ENGINE-SHADOWS.md` §4.1).

Default state: `eye = (100, 100, 0)`, `target = (0, 0, 0)` (ctor writes `+0x08 = 100.0`, `+0x0c = 100.0`, `+0x10 = 0.0`,
`+0x14..+0x1c = 0`).

### 1.4 The shaders do not flip or swap any world axis

From the extracted shipped sources (`%TEMP%\opencode\shaders-src\data\shaders`): `fx\terrain.fx:49` includes
`include\terrain.fxh`, VS `vsTerrain` (`include\terrain.fxh:538`); `include\functions_terrain_internal.fxh:8`
`#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))` (scale +
Y bias); island → world `include\functions_terrain.fxh:605-614`; world → clip `include\terrain.fxh:580`
`output.PositionPS = MUL(float4(positionWS, 1.0), cMtxViewProj);` with `MUL(a,b) = mul(a,b)` (`include\defines.fxh:321`)
— the viewer's convention too (`Dx12Viewer.cs:41` `row_major float4x4 viewProjection`, `:95`
`mul(float4(input.position,1.0f), viewProjection)`). `ApplyIslandMirroring` (`include\terrain.fxh:158-180`) is a
per-patch `posOS.x = realIslandSize.x - posOS.x` driven by `cTrnChunkOffsetFlip.zw`, before `IslandPositionToWS` — not a
world flip. DXBC: `00_vsTerrain.asm:256-260` `dp2 r0.w, r1.xzxx, cb0[2].xyxx` / `add o2.x, r0.w, cb0[2].z` (quoted in
`TINT-COMPOSITION.md` §1). A mirror can only come from `cMtxViewProj`.

### 1.5 `camera.xml` — pitch, height, FOV, and no azimuth

`data\config\game\camera.xml` (3,062 B, 71 lines):

```
line 15-30  <Preset ID="-1..14" Height="10..135" Pitch="0.875" MinPitch="-0.375" MaxPitch="1.40" Fov="0.675..0.50" />
line 33-45  <Settings MinZoomPreset="-1" MaxZoomPreset="14" DefaultPreset="9" ZoomDuration="400"
                     ZoomSensivity="1" MouseRotSpeed="0.1" MinFromHeight="5.0" MinTerrainDistance="2.0" ... />
```

Default preset **9** (`camera.xml:36`) = `Height="60" Pitch="0.875" MinPitch="-0.375" MaxPitch="1.40" Fov="0.55"`
(`camera.xml:25`). (The viewer section quotes a different zoom range — §C C4, §O O1.6.)

Reader `0x140b502e0` (references `"Presets"`, `"Height"`, `"Pitch"`, `"MaxPitch"`, `"MinPitch"`, `"Fov"`,
`"DefaultPreset"`) writes `+0x1c` ID, `+0x20` Height, `+0x24` −Pitch, `+0x28` −MaxPitch, `+0x2c` −MinPitch, `+0x30` Fov
(`"Fov"` at `0x145108568`). The negation makes the stored elevation point down.

`0x1413e57d0` turns a preset into a camera state: eye = `focus − dir_xz·Height` (`fStack_190 = fStack_184 -
fVar24*fVar26`, `fVar26 = preset+0x20`). The direction is **horizontal**: only `x`/`z` are squared (`0x1413e5a79 MULSS
XMM1,XMM8`, `0x1413e5a81 MULSS XMM0,XMM6`), summed with a zero (`0x1413e5a85 ADDSS XMM1,XMM7`, `XMM7` zeroed at
`0x1413e5a46 XORPS XMM7,XMM7`), and `y` is multiplied by that zero (`0x1413e5abc MULSS XMM10,XMM7`) — `Height` is a
ground-plane distance. How pitch then raises the eye was not recovered (§O O1.7).

**No azimuth** in the file or the preset record; it lives only in the runtime `dir` vector — no shipped default azimuth.
Elevation: `Pitch = 0.875` rad stored as `−0.875` → eye **50.1°** above the look-at (horizon reading) or 39.9° (from the
vertical); `MinPitch/MaxPitch = −0.375 / 1.40` (21° up … 80° down) support the horizon reading (INFERRED, §O O1.2). Both
are far above the old viewer's 0.45 rad = 25.8°.

### 1.6 Why the old viewer was mirrored, and why the LH test "did not reproduce the layout"

`eye = (0,0,−10)`, `target = 0`, `up = (0,1,0)`: engine LH `z = (0,0,1)`, `x = cross((0,1,0),(0,0,1)) = (1,0,0)`, `y =
(0,1,0)`; viewer RH (`Matrix4x4.CreateLookAt`, `zaxis = normalize(eye − target)`) `z = (0,0,−1)`, `x = (−1,0,0)`, `y =
(0,1,0)`. One sign on X → horizontal mirror (positive `M11` in both keeps it into clip space); `M34 = −1` vs `+1` is the
same fact on the projection side. Nothing else could mirror: vertex path axis-preserving (§1.4), up matches (§1.3), yaw
rotates. Switching RH → LH with fixed eye/target/up **is** the mirror flip — seeing it was the confirmation. The
remaining layout difference is azimuth, elevation and FOV; the shipped preset now supplies elevation, FOV and distance,
leaving only the unshipped azimuth (§C C1).

### 1.7 What the viewer does now (`src\IslandEditor.Viewer\Window\Camera.cs:216-239`)

View (`Camera.cs:225-232`, `// 0x141fb18e0 — D3DXMatrixLookAtLH, translation in the fourth row.`):

```csharp
Vector3 zaxis = Vector3.Normalize(Target - Position);
Vector3 xaxis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, zaxis));
Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
Matrix4x4 view = new(
    xaxis.X, yaxis.X, zaxis.X, 0f,
    xaxis.Y, yaxis.Y, zaxis.Y, 0f,
    xaxis.Z, yaxis.Z, zaxis.Z, 0f,
    -Vector3.Dot(Position, xaxis), -Vector3.Dot(Position, yaxis), -Vector3.Dot(Position, zaxis), 1f);
```

Projection (`Camera.cs:233-238`, `0x141c6d430`; `dmin = 0`, `dmax = 1`, `M34 = +1` `0x141c6d67f`, `M44 = 0`):

```csharp
float h = 1f / MathF.Tan(FieldOfView * 0.5f);      // 141c6d628: cos/sin
Matrix4x4 projection = new(
    h / aspect, 0f, 0f, 0f,
    0f, h, 0f, 0f,
    0f, 0f, far / (far - near), 1f,
    0f, 0f, -near * far / (far - near), 0f);
```

`near`/`far` are viewer depth-precision rules (`Camera.cs:201,210`); engine defaults `near = 0.5`, `far = 1000.0` (far
replaced by the tier `ViewDistance`).

Camera numbers: `EngineCameraPreset.Load` reads `data/config/game/camera.xml` `<Normal><Settings>` and `<Presets>`;
`ViewerApp.Run` applies (`ViewerApp.cs:19-46`) the default preset's `Height`, `Pitch`, `Fov` (preset 9: `Height=60`,
`Pitch=0.875`, `Fov=0.55`), its `MinPitch`/`MaxPitch` as orbit limits (`-0.375 .. 1.40`), and the zoom range
`MinZoomPreset..MaxZoomPreset` (`-1..20` → `Height 10..275`) with each step's own `Fov` (`0.675 .. 0.46`) — no
viewer-tuned start distance, pitch or zoom limit remains. `Height` → orbit radius via `Height / cos(Pitch)`; the run
prints `camera height` and `RenderOmission camera pitch sign`. `Yaw` not shipped → yaw 0 + `RenderOmission`; a
runtime/session camera state is needed for the reference azimuth. `MinFromHeight` (5.0) and `MinTerrainDistance` (2.0)
are shipped but their consumer was not located; the viewer does not clamp the eye against the terrain and says so.

Orbit basis: `OrbitCamera.Right` (`Camera.cs:182-189`) = `Vector3.Cross(UnitY, Forward)`, `Up` (`Camera.cs:192`) =
`cross(Right, Forward)` — the LH pair. Frustum planes (`Dx12Viewer.cs:4877` `ExtractFrustum`) are convention-agnostic.

### 1.8 Scans run

Corpus first: `corpus\named.c`, `corpus\renderer.c`, `*.index.tsv`, `cache\strings.ghproj_renderers.tsv` (67,506 defined
strings) for `Camera|Projection|View|LookAt|Pitch|Fov|Matrix`, and `rd3d_strings.txt`. Shaders read: `fx\terrain.fx`,
`include\terrain.fxh` (VS 538, structs 482-518, mirroring 158-180), `include\functions_terrain.fxh` (605-628),
`include\functions_terrain_internal.fxh` (8-10), `include\constants.fxh` (212-236), `include\constants_terrain.fxh`,
`include\defines.fxh` (321). Config: `camera.xml` (all 71 lines). Decompiled (`ghidra.ps1 decomp` or the `corpus\renderer.c`
dump): `0x141fb18e0`, `0x141c6d430`, `0x141c79ff0`, `0x141c78f00`, `0x141c79520` (set view), `0x140b502e0`, `0x1413e4fd0`
/ `0x1413e57d0`, `0x141603880` / `0x141603960` (`cameraFOV`), `0x1402ad140`, `0x1415d8680`, `0x1415d8920`, `0x140361240`,
`0x141c612b0`. Disassembled `141c7a110-141c7a210`, `141c6d430-141c6d680`. Hexdumped `0x1462da270` (zero globals),
`0x14550d6f8` (`0.5f`), `0x14550d860` (`1.0f`), `0x14550f8c0`, `0x14550d678` (`0.375f`), `0x145108560`
(`"Presets\0Fov"`), `0x1452b5380` (camera config key names), `0x1454d19c0` (input action names). Not found: a name or
log string for the renderer camera class (`funcs --regex Camera` = 13 hits, all `rdgs`/`rdui` sequence code); the
writer of `cTrnIslandMatrix0/1`; the yaw update (§O).

## 2. Sequences — camera `.a6cam`, object animation, scenario scripts, `flow`

Source: `CAMERA-SEQUENCES.md` (2026-11-06). File states and the `.a6cam` decode CONFIRMED by data; camera channel order
NOT FOUND. "Sequence" names four things — three code, one document format; only one is a timeline the editor can play.

### 2.1 Camera sequence — engine object, `.a6cam`

From `data\script\benchmark\bench.lua`, `data\script\benchmark\benchmark.lua` (Python only as
`benchmark\__pycache__\bench.cpython-35.pyc`) and `Anno1800.exe`:

| binding | where | signature |
|---|---|---|
| `session.startSequence(id)` | Lua, `bench.lua`, `benchmark.lua` | play camera sequence by numeric id |
| `Anno6.GameEvents.onCameraSequenceEnd` | Python, compiled `bench.cpython-35.pyc` | event list, `.append(fn)` |
| `event.OnCameraSequenceEnd` | Lua | event table, `table.insert` |
| `startSequenceByAsset` / `startIslandSequence` / `recordCameraSequence` / `forceSequenceCamera` | exe strings | by asset GUID / island-scoped / editor records / camera override |

Event payload `CameraSequenceEventIdentifier` with `cameraSequenceID` (next to `MyCameraSequenceID`). Benchmark ids
(`benchmark.lua` comments): 7 `benchmark_postcard` (flight over a built-up island), 8 `benchmark_medium` (old), 9
`benchmark_far` (old), 10 `benchmark_close` (old), 11 `benchmark_zoomout` (near → far), 12 `benchmark_close_v2`, 13
`benchmark_medium_v2`, 14 `benchmark_far_v2`.

`camera_sequences.bin` exists in `file.db` under `_editordata` / `_mapdata` (8 paths), **all 8 tombstones** (`Flags & 8`,
`RdaFileSystem` → `NOT FOUND`) — a decoy. The shipped format is `.a6cam`: `data/config/game/meta_background_camera.a6cam`
**live**, 6,764 B; tombstones `data/sessions/meta/strategic_view/strategic_view_01.a6cam`,
`.../strategic_view_far_to_middle_01.a6cam`, `.../strategic_view_middle_to_far_01.a6cam`,
`.../strategic_view_middle_to_near_01.a6cam`, `.../strategic_view_near_01.a6cam`,
`.../strategic_view_near_to_middle_01.a6cam`. Exactly **one** camera sequence ships: the meta-menu background, id 2.

`.a6cam` is **FileDB version 1** (`tools\FileDbDiff\filedb_layout_probe.py`; `GameProfiles.Anno1800` accepts `{ 1, 2, 3 }`,
so `FileDbDocument.Read` reads it as-is; container: `ANNO1800-01-CONTAINERS-FILEDB.md`):

```
content:  u16 id;  id == 0 -> close tag;  id >= 0x8000 -> attribute: 7-bit varint length, payload;  else open tag id
tail:     last 4 bytes = i32 offset of the tag dictionary
dictionary: 7-bit count, then (name '\0' u16 id) per entry; the attribute dictionary follows the tag dictionary
```

Vocabulary of the live file — tags (9): `CameraSequence`, `CamerasAtTime`, `Cam`, `AllKeyframes`, `Asset`,
`SequenceAction`, `Action`, `animationStarts`; attributes (19): `Name`, `SequenceID`, `Length`, `AnchorPos`, `CamCount`,
`AssetCount`, `ActionCount`, `ID`, `Time`, `Value`, `TangentIn`, `TangentOut`, `Interpolation`, `ManualTangentMode`,
`GUID`, `id`, `variation`, `ActionType`, `TimeTick`, `Begin`, `TextureFilename`.

```
<CameraSequence>  Name = "Sequence 2" (UTF-16, 10 chars)  SequenceID = 2  Length = 725 (ms)
  <CamerasAtTime>  two unnamed u32 = 178, 5     AnchorPos = 12 bytes, all zero (3 floats)
  CamCount = 1  AssetCount = 2  ActionCount = 6
  <Cam>  ID = 5, Length = 725
      <AllKeyframes>  6 channels: Time (u32 ms), Value (f32), TangentIn (2×f32), TangentOut (2×f32),
                      Interpolation (u8), ManualTangentMode (u8)
  <Asset>  Length = 742, id = 4, GUID = 1000290, variation = 0, 7 channels
  <Asset>  Length = 747, id = 5, GUID = 1000291, variation = 0, 7 channels  + <animationStarts> u32 0, 0, 725, 3000
  <SequenceAction> × 6, ActionType = 2
      <Action>  ID, TimeTick, Begin, Length, 4 channels, TextureFilename = data\graphics\ui\vignette\*.png
```

Overlays: `lensflare09_small.png`, `colorizer15_small.png`, `black.png`, `colorizer16_small.png`, `blast01.png`,
`vignette02.png`; two keyframes still point at `F:\Projekte\ANNO6\Game\...`. **Channel order NOT FOUND**: `AllKeyframes`
children are anonymous tags (id 1, name `None`). The first `Cam`'s six channels at t=6..719 look like three position
components (67.05, −29.06, 59.44 → 35.09 …) and three rotation components (0.785 = π/4, 26.9, −441.2) — INFERRED only;
the editor must not animate from it.

### 2.2 Object animation sequence — `.cfg` `<Sequences>` + `.ifo` `<Sequence>`

The timeline the renderer needs for animated props. `.ifo` declares clips (`<Sequence><Id>1000</Id><Duration>8229</Duration>
<Looped>1</Looped><Speed>1</Speed></Sequence>`); `.cfg` declares tracks:

```xml
<Sequences><Config><ConfigType>SEQUENCE</ConfigType>
  <SequenceID>1000</SequenceID><Looped>1</Looped><Speed>1.000000</Speed><DisableEffects>0</DisableEffects>
  <Track><TrackID>1</TrackID><TrackElement><Type>2</Type>
      <StartTime>0</StartTime><EndTime>1000</EndTime><Condition>0</Condition></TrackElement></Track>
  <Track><TrackID>2</TrackID><TrackElement><Type>3</Type><StartTime>0</StartTime><EndTime>0</EndTime>
      <GUID>9818723</GUID><Looped>1</Looped><ModelID>77</ModelID><SkeletonID>5</SkeletonID><BoneID>106</BoneID>
  </TrackElement></Track>
</Config></Sequences>
```

`TrackElement` types observed: 0 animation (`ModelID`, `AnimationID`), 1 particle (`ParticleID`), 2 timed span, 3 bone
attach (`GUID`, `ModelID`, `SkeletonID`, `BoneID`, `Looped`). Every `.cfg` `SequenceID` has a matching `.ifo` `<Id>`;
`Duration` is the clip length. Format detail: `ANNO1800-03-CFG-OBJECT-CONFIG.md`, `ANNO1800-04-RDM-MESH-SKELETON.md`.

### 2.3 Scenario sequence scripts — 27 live Lua files

`data/dlc10/scenario02/sessions/maps/scenario_02_colony_01` 3 intro; `data/dlc11/scenario03/sessions/maps/scenario_03_colony_01`
4 intro, 2 outro, 1 start; `data/dlc12/scenario04/sessions/maps/scenario_04_colony_01` 5 intro, 2 outro-rotation, 4 outro;
`data/eoy21/sessions/maps/green_game_jam/ggj_colony01_01` 4 intro, 2 outro. 27 files, 7,748 B, all live — cutscene
scripts, not timelines: `session.daytime`, `game.createLerpFX(fn, from, to, seconds)`, `game.stopAllFx()`,
`ts.Weather.ForcePreset`, `ts.Season.SetEnabled`, `ts.HideUndiscoverVisuals`,
`render.setRenderEnableFlag(RenderEnableFlagType.EFT_UNDISCOVERED, …)`, `game.ConditionManager.registerTrigger(id)`. The
Python copies (`intro_sequence_*.py`) are tombstones.

### 2.4 `flow` — a script-side sequencer, template only

`data\script\flow`: `level` owns `triggers`, `tick()` ticks each; `trigger` collects `action\d*` methods (sorted), runs
one per tick; `@condition` gates the action list; `@delay(ms)` raises `DelayException`, the trigger sleeps 0.5 s. No
shipped `level`/`trigger` subclass exists — a framework the game does not use.

### 2.5 What the editor should read

| need | source | status |
|---|---|---|
| animated props/buildings | `.cfg` `<Sequences>` + `.ifo` `<Sequence>` | format proven, 244 models / 3,459 instances on one island |
| animation clips | `.rdm` | 23,790 files, 32-byte key layout proven |
| camera cinematics | `.a6cam` (FileDB v1) | one live file, decoded, channel order **NOT FOUND** |
| scenario cutscenes | 27 Lua scripts | drive simulation state, not render tracks |
| script scheduling | `flow` | template only |

`camera_sequences.bin` is not a source: every copy is a tombstone.

## 3. Window subsystem — `COutputWindow`, message pump, WndProc, input plumbing

Source: `ENGINE-WINDOW.md` (2026-11-07; first pass `ghproj_anim`, second pass `ghproj_targets`). Each claim is an address
plus the instruction or decompiled line (CONFIRMED). The second pass (old §19) is merged into the section it corrects;
the first-pass errors it fixed are in §C (C6–C13).

### 3.0 Short answer

The game owns exactly **two windows** and **no message-only window** (`HWND_MESSAGE` is never used):

| window | class | created by | purpose |
|---|---|---|---|
| main | `L"Anno 1800"` (wide, `RegisterClassExW`) | `rd3d::COutputWindow::Create` @ `0x141d0d6b0` | visible window; the swapchain's `hWnd` |
| hidden helper | `"Invisible"` (ANSI, `RegisterClassExA`) | `rd3d::COutputWindow` ctor @ `0x141d0c540` | 128×128 never-shown window: size source when the client rect collapses, and the "no real window" sentinel |

Singleton `DAT_1462d7758` (`141d0c5dc: MOV qword ptr [0x1462d7758],RDI`); visible HWND `*(HWND*)(singleton + 0x10)`
(`141d0dbd4: MOV qword ptr [RBX + 0x10],RAX`). Fullscreen is borderless except one state that calls
`SetFullscreenState(TRUE)` (§4.2); DPI-unaware (§3.11); keyboard is not `WM_KEYDOWN` in the WndProc but the input
manager's VK table (§3.10); back buffer `R8G8B8A8_UNORM` (§4.1); resize is driven per frame by `IsCurrent()`/`Reset()`,
not `WM_SIZE` (§4.4).

### 3.1 Where the code lives

| address | name | role |
|---|---|---|
| `0x141d0c540` / `0x141d0c820` | `rd3d::COutputWindow` ctor / dtor | ctor: registers `"Invisible"`, creates the helper, snapshots desktop/monitor size; dtor §3.7 |
| `0x141d0d6b0` | **`rd3d::COutputWindow::Create`** | registers `L"Anno 1800"`, creates + shows the main window |
| `0x141d0d630` | `SetOutputWindow(HWND)` | adopt an external HWND, install our WndProc via `SetWindowLongPtrA(GWLP_WNDPROC)` |
| `0x141d0ec70` → `0x141d0e410` | static class WndProc → **the real WndProc** | §3.7 |
| `0x141d0e0c0` | **message pump** | §3.6 |
| `0x141d0e2b0` | `ApplyStyle()` | `SetWindowLongA(hwnd, GWL_STYLE, ComputeStyle())` |
| `0x141d0e2f0` → `0x14f931440` | `UpdateRenderSize()` | vtable slot 3; `GetClientRect` → `+0x64/+0x68` |
| `0x141d0dfe0` / `0x141d0e050` → `0x14f92f8c0` | save / restore `WINDOWPLACEMENT` | |
| `0x141d0df60` | leave maximized state | |
| `0x141d0d5a0` | `SetCursorForClient()` | §3.9 |
| `0x140ad5e50` | `SetRawMouse(bool)` | §3.8 |
| `0x14f92e160` | mode switch | §3.12 |
| `0x14f930d60` | `ComputeStyle()` | §3.5 |
| `0x14f932200` | `UpdateClipCursor(bool)` | §3.9 |
| `0x1400e2860` / `0x1400e2820` | window bootstrap / per-frame pump | ctor + `Create` + `WM_SETICON` / calls the pump, sets the quit flag |
| `0x141d461d0` | `rd3d::CDevice3D12::SetupSwapChain` | §4 |
| `0x141d44ef0` / `0x141cd0f40` | `rd3d::CDevice3D12::Reset` / `rd3d::CDevice3D::Reset` | vtable offset **0x20** (§4.4) |

Log-tag source paths: `0x1451f62e0` = `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Utilities\Window\OutputWindow.cpp`
(loaded at `141d0d76d` / `141d0d925`, lines `0x33e` / `0x346`, method `rd3d::COutputWindow::Create`); `0x1451f7a30` =
`…\DirectX12\Device3D\Device3D12.cpp` (`141d44fa8` Reset, `141d4637c` SetupSwapChain, `141d459b2` CreateFrameBuffers,
`141d45f8d` CreateDevice); `0x1451ec020` = `…\Common\Device3D\Device3D.cpp` (`141cd0fd7` Reset, `141cd11b0`
OnPresentFailed).

### 3.2 `COutputWindow` object layout

`0x1a0` bytes, built in `0x1400e2860` (lines 23-24: `FUN_1443d5968(0x1a0)` then `FUN_141d0c540(that)`); vtable
`0x1451f5690` (`141d0c55e: LEA RAX,[0x1451f5690]` / `141d0c565: MOV qword ptr [RCX],RAX`).

| offset | type | meaning | proving instruction |
|---|---|---|---|
| `+0x00` | vptr | slots `[0]`=`0x141d0c7e0`, `[1]`=`0x1400ea3b0` (get command queue), `[2]`=`0x141d0d630`, `[3]`=`0x141d0e2f0`, `[4]`=`0x14566c4f0` | `141d0c565` |
| `+0x08` | `HWND` | **current size source**: main HWND when its client rect is valid, the helper when degenerate (§3.3) | `141d0dbfe: MOV qword ptr [RBX + 0x8],RAX`; `14f931474` / `14f93148d` |
| `+0x10` | `HWND` | **main HWND** — every Win32 call uses it | `141d0dbd4` |
| `+0x18` | `HWND` | hidden `"Invisible"` helper | `141d0c7c2: MOV qword ptr [RDI + 0x18],RAX` |
| `+0x20` | `WNDPROC` | previous proc | `141d0d69b: CALL SetWindowLongPtrA(hwnd,-4,FUN_141d0ec70)` / `141d0d6a1: MOV [RBX+0x20],RAX` |
| `+0x28`..`+0x4c` | `WINDOWPLACEMENT` | `flags, showCmd, ptMin, ptMax, rcNormal` | `141d0dfe0`, `14f92f8c0` |
| `+0x50` / `+0x51` | `u8` | use built-in WndProc / let `WM_ERASEBKGND` fall through | `141d0c5f3: MOV word ptr [RDI + 0x50],0x101`; `+0x51` cleared `141cd0f74: MOV byte ptr [RDX + 0x51],0x0` |
| `+0x54`,`+0x58` | `int` | primary monitor w/h (`EnumDisplayMonitors`) | `141d0c722/725` |
| `+0x5c`,`+0x60` | `int` | desktop client w/h (`GetDesktopWindow`+`GetClientRect`) | `141d0c6e2/6eb` |
| `+0x64`,`+0x68` | `int` | live client w/h | `141d0dc2e/37`, refreshed `14f9314df` + `14f9314ed` / `14f9314f8` |
| `+0x6c` | `u32` | window-style flag word (§3.5) | `141d0db38: MOV EAX,dword ptr [RBX + 0x6c]` |
| `+0x70` | `u32` | last `GWL_STYLE` written | `141d0dbe5: MOV dword ptr [RBX + 0x70],EAX` |
| `+0x78` | `HICON` | icon from `data/graphics/ui/appicons/anno7.png` | `1400e2965: MOV qword ptr [RDI + 0x78],RAX` |
| `+0x80` | ptr | cursor animation frame array | `FUN_140ad5c90`: `*(u64*)(DAT_1462d7758+0x80) = plVar4` |
| `+0x88`,`+0x8c` / `+0x90`,`+0x94` | `int` | window rect left/top / w/h for `SetWindowPos` | `141d0dc4b/54` / `14f92e34a/353` |
| `+0xa8` | `u8` | **adopted external window** (host owns the loop); written only by `SetOutputWindow`, `0` in the standalone game | `141d0d681: MOV byte ptr [RBX + 0xa8],0x1`; read `141d0e0d0`, `141d0eca0` |
| `+0xa9` / `+0xaa` | `u8` | suppress `SetFocus` in `WM_MOUSEMOVE` / focused | `141d0e9ab: CMP byte ptr [RSI + 0xa9],0x0` / `141d0e5b2`, `141d0e5be` |
| `+0xab`/`+0xac` | `u8` | minimized / maximized | `141d0e645` / `141d0e637` (`MOV word ptr [RSI+0xab],…`) |
| `+0xad` | `u8` | close requested | `141d0e529: MOV byte ptr [RSI + 0xad],0x1` |
| `+0xe8` / `+0x128` / `+0x168` | listener | sink #1 (every message) / close sink / per-frame sink `(clientW, clientH)` | `141d0e410` prologue / case `0x10` / `141d0e0c0` |
| `+0x180` / `+0x184` | `u32` | cursor animation start tick / index | `FUN_140ad5c90` (`*(u32*)(win+0x184) = 0`) |
| `+0x188` | `u8` | mouse-move seen since focus | `WM_MOUSEMOVE` / `WM_MOUSELEAVE` |
| `+0x189` | `u8` | raw mouse enabled | `140ad5e50`: `*(char*)(DAT_1462d7758+0x189) = param_2` |
| `+0x18c`,`+0x190` | `int` | raw-mouse x / y accumulator | `140ad5ea1` / `140ad5eae`, `141d0e775` / `141d0e781` |
| `+0x194` | `u32` | mouse button mask | `WM_LBUTTONDOWN`…`WM_XBUTTONUP` |
| `+0x198` | `u8` | `TrackMouseEvent` armed | `141d0dc63` / `141d0dc8a` |

### 3.3 The hidden helper window — class `"Invisible"`, the 0×0 guard and the sentinel

Ctor `0x141d0c540`:

```
141d0c728: MOV qword ptr [RBP + -0x29],0x50      ; cbSize = 0x50, style = 0
141d0c730: LEA RAX,[0x141d0ece0]                 ; lpfnWndProc = 0x141d0ece0
141d0c747: MOV ECX,0x4 / 141d0c74c: CALL qword ptr [0x144ec90e0]   ; GetStockObject(BLACK_BRUSH = 4)
141d0c75a: LEA RBX,[0x145135ab0]                 ; "Invisible"
141d0c767: CALL qword ptr [0x144ec9660]          ; GetModuleHandleA(0)
141d0c779: CALL qword ptr [0x144ec9c78]          ; RegisterClassExA(&wcx)
141d0c797: MOV dword ptr [RSP + 0x38],0x80       ; nHeight = 128
141d0c79f: MOV dword ptr [RSP + 0x30],0x80       ; nWidth  = 128
141d0c7b1: XOR R9D,R9D  / 141d0c7b4: MOV R8,RBX / 141d0c7b7: MOV RDX,RBX / 141d0c7ba: XOR ECX,ECX
141d0c7bc: CALL qword ptr [0x144ec9c80]          ; CreateWindowExA
141d0c7c2: MOV qword ptr [RDI + 0x18],RAX        ; -> +0x18
```

`WNDCLASSEX`: `cbSize 0x50`, `style 0`, `lpfnWndProc 0x141d0ece0`, extras 0, `hInstance = GetModuleHandleA(NULL)`, no
icon / small icon / cursor / menu, `hbrBackground = GetStockObject(4)` = `BLACK_BRUSH`, class `"Invisible"`
(`0x145135ab0`, hexdump). `CreateWindowExA(0, "Invisible", "Invisible", 0, 0, 0, 128, 128, NULL, NULL, hInstance, NULL)`.

`UpdateRenderSize` (`0x14f931440`, vtable slot 3 of `0x1451f5690`):

```
14f93144e: MOV RCX,qword ptr [RCX + 0x10]      ; main HWND
14f931452: CALL GetClientRect                  ; rc
14f931458: MOV EAX,[RSP+0x48] / SUB EAX,[RSP+0x40]   ; w = right-left
14f931460: TEST EAX,EAX / JLE 0x14f931485      ; w <= 0  -> fallback
14f93146e: JLE 0x14f931485                     ; h <= 0  -> fallback
14f931474: MOV qword ptr [RBX + 0x8],RCX       ; +0x8 = MAIN hwnd  (valid client rect)
14f931478: JMP 0x14f931496
14f931485: MOV RAX,qword ptr [RBX + 0x18]      ; helper HWND
14f93148d: MOV qword ptr [RBX + 0x8],RAX       ; +0x8 = HELPER hwnd (degenerate client rect)
14f931491: CMP RAX,RCX / JNZ 0x14f9314d7       ; helper != main -> skip the SetWindowPos
14f931496: LEA RDX,[RSP+0x50] / CALL GetClientRect(main)
14f9314b9: MOV dword ptr [RSP + 0x30],0x14     ; SWP_NOZORDER|SWP_NOACTIVATE
14f9314cd: CALL SetWindowPos(helper, 0, 0,0, w, h, 0x14)   ; keep the helper the same size
14f9314df: CALL GetClientRect(<+0x8>)          ; the chosen size source
14f9314ed: MOV dword ptr [RBX + 0x64],EAX      ; +0x64 = client width
14f9314f8: MOV dword ptr [RBX + 0x68],EAX      ; +0x68 = client height
```

The helper exists because **a minimized window has a 0×0 client rect** and the device must never get a 0×0 back buffer;
the helper keeps the last good size (`14f9314cd`). `+0x8` is "whichever window supplies the client size", which makes
`+0x8 == +0x18` the "rendering at the dummy's size" sentinel used by `SetupSwapChain` before exclusive fullscreen
(`141d46507`–`141d4650f`, §4.2). Viewer change: same 128×128 / `BLACK_BRUSH` / style-0 helper, mirror the client size with
`SetWindowPos(helper, 0, 0,0, w, h, SWP_NOZORDER|SWP_NOACTIVATE)`, use it as the size source when the main rect is empty,
gate `SetFullscreenState(TRUE)` on "size source is not the helper".

### 3.4 The main window — class `L"Anno 1800"`

`rd3d::COutputWindow::Create(longlong *this, std::string *name, uint styleFlags, int rendererMode, uint *requestedSize)`
— `0x141d0d6b0`, called at `1400e28d2: CALL 0x141d0d6b0` in `0x1400e2860`.

**Class registration:** `141d0dab8` `GetModuleHandleA(NULL)`; `141d0daac: CALL 0x140057310` (narrow → wide name at
`[RBP-0x50]`); `141d0dac1` `cbSize = 0x50`; `141d0dacc: MOV dword ptr [RBP + 0x44],0x8` `style = CS_DBLCLKS`;
`141d0dad3: LEA RAX,[0x141d0ec70]` / `141d0dada` `lpfnWndProc`; `141d0dac8` hInstance; `141d0dade` / `141d0dae2` extras,
`hIcon`, menu, `hIconSm` = 0 (icon set later via `WM_SETICON`); `141d0dae6: MOV EDX,0x7f00` / `141d0daed: CALL qword ptr
[0x144ec9c48]` `LoadCursorA(NULL, 0x7F00)` = `IDC_ARROW`; `141d0daf7` / `141d0dafc` `GetStockObject(4)` = `BLACK_BRUSH`;
`141d0db26` / `141d0db2a: CALL qword ptr [0x144ec9c50]` `RegisterClassExW`.

**Class name = window title = `L"Anno 1800"`**: narrow literal `0x145054f78` (hexdump `41 6e 6e 6f 20 31 38 30 30 00`),
copied into a stack `std::string` in the bootstrap (`1400e23dc: MOV qword ptr [RSP + 0x48],0x9`, `1400e23e5: MOVSD
XMM0,qword ptr [0x145054f78]` "Anno 180", `1400e23f3: MOVZX EAX,byte ptr [0x145054f80]` '0', `1400e23fe: MOV byte ptr
[RSP + 0x41],0x0`, `1400e2467: CALL 0x1400e2860`); `141d0db9d` / `141d0db93` load the same buffer as class and title.

**Size clamping** (`141d0d6b0` lines 130-139): `*(uint*)(this+0x64) = min(desktopClientW, requestedW)`, same for H
(`uVar = (this[0x5c] < requested[0x10]) ? this[0x5c] : requested[0x10]`); logs `"Display 0: {} x {} resolution\n"`
(`0x1451f62a0`) and `"Clamped resolution: {} x {}\n"` (`0x1451f6360`). Requested size from settings `DAT_1462bc270`
(`+0x74` and `+0xec`) via `requestedSize+0x10` / `+0x14` (`0x1400e2320` lines 50-53).

**`CreateWindowExW`:**

```
141d0db65: AND R9D,0x7f30ffff            ; mask of the existing style (0 when no HWND yet)
141d0db6c: TEST EAX,0x10008              ; flag word & (0x10000 | 0x8)
141d0db71: JNZ 0x141d0db87               ;   -> borderless
141d0db73: OR R9,0xcf0000                ;   WS_OVERLAPPEDWINDOW
141d0db7a: TEST AL,0x1 / 141d0db7c: JNZ 0x141d0db8f
141d0db7e: AND R9,-0x50001               ;   clear WS_THICKFRAME|WS_MAXIMIZEBOX -> 0xCA0000
141d0db87: MOV EAX,0x80080000            ;   WS_POPUP|WS_SYSMENU
141d0dbce: CALL qword ptr [0x144ec9c58]  ; CreateWindowExW
```

`dwExStyle` **0** (`141d0dbcc: XOR ECX,ECX`); class/title `L"Anno 1800"`; `dwStyle` `0xCF0000` / `0xCA0000` /
`0x80080000`; `X`,`Y` = `0x80000000` `CW_USEDEFAULT`, or 0 when flag `0x10000` (`141d0db3b: BT EAX,0x10` / `141d0db44:
CMOVC ESI,R13D`); `nWidth`,`nHeight` = `+0x64`,`+0x68` (`141d0dbba/bbf`); parent, menu, `lpParam` NULL.

**Post-create** (in `0x141d0d6b0`): `141d0dbd4` store HWND; `141d0dbe0: CALL 0x141d0e250` (ComputeStyle thunk to
`14f930d60`); `141d0dbf4` `SetWindowLongA(hwnd,-16,style)`; `141d0dbfe` `+0x8`; `141d0dc0a` `ShowWindow(hwnd,1)` =
`SW_SHOWNORMAL`; `141d0dc14` `UpdateWindow`; `141d0dc22` `GetClientRect` → `+0x64,+0x68`; `141d0dc42` `GetWindowRect` →
`+0x88,+0x8c`; `141d0dc60: CALL [vtable+0x18]` → UpdateRenderSize; `141d0dc8a` `TrackMouseEvent` `{cbSize=0x18,
dwFlags=3, hwndTrack}`. **No `AdjustWindowRectEx`** anywhere (not imported; 804-entry import table enumerated): the engine
asks for a client size and never corrects for the frame.

Icon (bootstrap): `1400e2931: CALL 0x141fa7710` (decode `anno7.png`), `1400e2960: CALL 0x141d0ca70` (→ HICON,
`CreateIconIndirect`), `1400e2965` → `win+0x78`, `1400e296f: MOV EDX,0x80` `WM_SETICON`, `1400e2978` /
`1400e298f` `SendMessageA` with `ICON_SMALL=0` and `ICON_BIG=1`.

### 3.5 The style flag word at `+0x6C`

`ComputeStyle()` `0x14f930d60` (inlined into `Create` at `141d0db65`): `14f930d6b uVar1 = GetWindowLongPtrA(hwnd,
GWL_STYLE=-16)`, `14f930d73 uVar1 &= 0x7f30ffff`, `14f930d7a if ((flags & 0x10008) == 0)` → `14f930d81` `(flags & 1) ?
0xcf0000 : 0xca0000`, else `0x80080000`.

| bit | meaning | where read |
|---|---|---|
| `0x00001` | allow resize (`0xCF0000` vs `0xCA0000`) | `14f930d81` |
| `0x00002` | maximized (saved/restored around borderless) | `141d0da75`-`141d0da80` (`TEST CL,0x2` / `AND EAX,ECX`), `141d0d6b0` lines 193/277 |
| `0x00004` | alternate borderless state | `14f92e160` mode 1/2 |
| `0x00008` | borderless (`WS_POPUP|WS_SYSMENU`) | `14f930d7a` |
| `0x10000` | covers the monitor exactly; forces `X=Y=0` | `141d0db3b`, `14f92e160` |
| `0x20000` | set unconditionally by `Create` | `0x141d0d6b0` line 70 (`param_3 | 0x20000`) |
| `0x80000` | was maximized, restore on activate | `141d0df60`, `WM_ACTIVATE` |
| `0x100000` | "maximized + borderless" test bit (`0x10002`) | `141d0e58e`, `141d0e238` |

The word also drives `SetThreadExecutionState` (§3.6) and `SetFullscreenState` (§4.2).

### 3.6 Message loop

`FUN_141d0e0c0`, called at `1400e282d: CALL 0x141d0e0c0` (per-frame app pump `0x1400e2820`) and from `141c40982`
(`rd3d::CRenderEngine::TestDevice`):

```
141d0e0c6: CMP byte ptr [RCX + 0xa8],0x0     ; adopted external window?
141d0e0d0: JNZ 0x141d0e246                   ;   -> XOR AL,AL / RET  (return 0 = quit)
141d0e0d6: CMP byte ptr [RCX + 0xad],0x0     ; close requested?
141d0e0dd: JNZ 0x141d0e246                   ;   -> return 0
141d0e0e3: MOV RCX,qword ptr [RCX + 0x168]   ; per-frame sink
141d0e0fd: MOV EAX,dword ptr [RBX + 0x68]    ;   arg = client height
141d0e10e: MOV EAX,dword ptr [RBX + 0x64]    ;   arg = client width
141d0e118: CALL qword ptr [RAX + 0x10]       ; sink->vtable[0x10](sink, &w, &h)
141d0e130: CALL qword ptr [0x144ec9af0]      ; PeekMessageA(&msg, 0, 0, 0, PM_REMOVE=1)
141d0e145: CALL qword ptr [0x144ec9ae8]      ; TranslateMessage(&msg)
141d0e150: CALL qword ptr [0x144ec9c40]      ; DispatchMessageA(&msg)
141d0e16b: CALL qword ptr [0x144ec9af0]      ; PeekMessageA again -> loop while non-zero
141d0e1ab: CALL qword ptr [0x144ec9418]      ; GetTickCount  (cursor animation)
141d0e20f: CALL 0x141d0d5a0                  ; SetCursorForClient(frame)
141d0e227: AND EAX,0x10002 / 141d0e22c: CMP EAX,0x10002
141d0e233: MOV ECX,0x2                       ; ES_DISPLAY_REQUIRED
141d0e238: CALL qword ptr [0x144ec9308]      ; SetThreadExecutionState(2)
141d0e23e: MOV AL,0x1 / ADD RSP,0x60 / POP RBX / RET   ; return 1
```

Non-blocking `PeekMessageA`; `GetMessage*` and `PostQuitMessage` are not imported (`w_imports.txt`: `PeekMessageA` and
`SendMessageA` are the only message APIs). Returns 1 = keep running, 0 = quit, only via `+0xa8 != 0` (adopted window —
host owns the loop) or `+0xad != 0`; no `WM_QUIT` check. On 0, `FUN_1400e2820` sets the shutdown flag (`1400e284x`: `if
(pump(...) == 0) *(u8*)(DAT_1462bc250 + 0x340) = 1`). `SetThreadExecutionState(2)` only while `(flags & 0x10002) ==
0x10002`. Cursor animation every iteration: `this+0x80` = array of 16-byte `{startTick, duration, HCURSOR}`, `this+0x184`
index (`141d0e17x…141d0e20f`).

`+0xa8` (second pass): `SetOutputWindow` is the only writer — `141d0d679: MOV qword ptr [RBX + 0x8],RDI`, `141d0d67d:
MOV qword ptr [RBX + 0x10],RDI`, `141d0d681: MOV byte ptr [RBX + 0xa8],0x1`, `141d0d688: CALL qword ptr [RAX + 0x18]`,
`141d0d68f: LEA R8,[0x141d0ec70]`, `141d0d69b` `SetWindowLongPtrA(hwnd, GWLP_WNDPROC=-4, 0x141d0ec70)`, `141d0d6a1` save
the host proc. Writer scan `MOV byte ptr [reg+0xa8],imm` over `0x1400d0000–0x140100000` and `0x141d00000–0x141d20000`:
`141d0d681` and an unrelated `1400fbaf9`. `SetOutputWindow` is reachable only through vtable slot 2 (`0x1451f56a0`;
`ghidra.ps1 xref 141d0d630` = 2 data refs, 0 calls). Viewer change: return 0 from the pump for a host-owned HWND.

### 3.7 The window procedure

**Dispatch.** `0x141d0ec70` (installed by `RegisterClassExW`): `141d0ec8f: CALL 0x141d0e410` when `*(u8*)(DAT_1462d7758+0x50)
!= 0`; else `141d0ec99: CMP byte ptr [RAX + 0xa8],0x0`, `141d0eca2: CMP qword ptr [RAX + 0x10],RCX`, `141d0ecc2: CALL
qword ptr [0x144ec9a68]` `CallWindowProcA(prevProc, …)` or `141d0ecd1: JMP qword ptr [0x144ec9b48]` `DefWindowProcW`.
`+0x50 = 1` (`141d0c5f3`), so in the shipped game every message reaches `0x141d0e410`; the chaining branch is for the
adopted-window path. `0x141d0e410` first hands every message to the `+0xe8` sink (`141d0e448: MOV RCX,qword ptr [RSI +
0xe8]`, `141d0e454: CMP byte ptr [RSI + 0x189],0x0`, `141d0e45d: CMP R8D,0x200`, `141d0e492: CALL qword ptr [RAX +
0x10]`) — except `WM_MOUSEMOVE` while raw mouse is enabled (the sink gets the synthesised move, §3.8). Two jump tables:
`0x141d0e4be` (`msg-5`, 0..0xFA) and `0x141d0e8b2` (`msg-0x200`, 0..0xA3).

| msg | value | case | behaviour |
|---|---|---|---|
| `WM_SIZE` | `5` | `141d0e61f` | `wParam` 0 → `141d0e661: MOV word ptr [RSI+0xab],0x0`; 1 → `141d0e645: MOV word ptr [RSI+0xab],0x1` + `141d0e64e: CALL 0x141d0df60`; 2 → `141d0e637: MOV word ptr [RSI+0xab],0x100`; if `(flags&0x80002)==0x80002`: `141d0e67b: BTR ECX,0x13`, `141d0e67f: BTS ECX,0x10`, `141d0e6a6` `SetWindowLongA`, `141d0e6b0` `SetFocus`, `141d0e6d4: CALL SetWindowPos(hwnd,0,0,0,0,0,0x67)`; then virtual `+0x18` (`141d0e6e0`) |
| `WM_ACTIVATE` | `6` | `141d0e54e` | below |
| `WM_SETFOCUS` / `WM_KILLFOCUS` | `7` / `8` | `141d0e5b2` / `141d0e5be` | `+0xaa` = 1 / 0; kill also `141d0e5c5: XOR EAX,EAX` / `141d0e5c7: MOV [RSI+0x194],EAX` |
| `WM_CLOSE` | `0x10` | `141d0e504` | below |
| `WM_ERASEBKGND` | `0x14` | `141d0e5d2` | `CMP byte ptr [RSI+0x51],0` / `141d0e5dc: MOV EAX,1` — return 1 when `+0x51 == 0` |
| `WM_SHOWWINDOW` | `0x18` | `141d0e537` | non-zero `wParam` → `141d0e546: CALL [vtable+0x18]` |
| `WM_SETCURSOR` | `0x20` | `141d0e5e6` | `CMP R15W,0x1` (`HTCLIENT`); cursor array non-empty → `141d0e615: MOV EAX,1` |
| `WM_GETMINMAXINFO` | `0x24` | `141d0e6e8` | `MOV [R15+0x18],0x280` / `141d0e6f0: MOV [R15+0x1c],0x1e0` = **640 × 480** |
| `WM_NCCREATE` | `0x81` | `141d0e4d2` | `GetModuleHandleA("user32.dll")` (`0x1451f63a0`), `GetProcAddress(…, "SetThreadCursorCreationScaling")` (`0x1451f6340`) at `141d0e4e9`, `141d0e4f8: MOV ECX,1` / `141d0e4fd: CALL RAX` |
| `WM_INPUT` | `0xFF` | `141d0e6fd` | §3.8 |
| `WM_SYSCOMMAND` | `0x112` | `141d0e876` | `CMP R14,0xf100` (`SC_KEYMENU`), `141d0e886: SHR RAX,0x10` / `141d0e88c: JG`; key 0 → `141d0e892: XOR EAX,EAX` (Alt alone opens no menu) |
| `WM_MOUSEMOVE` | `0x200` | `141d0e99b` | `141d0e9a2: MOV byte ptr [RSI+0x198],0`; first move `141d0e9b2: MOV byte ptr [RSI+0x188],1`; unless `+0xa9` `141d0e9bf: CALL SetFocus(hwnd)`; re-arm `TrackMouseEvent` (`141d0e9ed`, `{cbSize=0x18 @141d0e9df, dwFlags=3 @141d0e9e6, hwndTrack}`), `141d0e9f7: MOV byte ptr [RSI+0x198],1` |
| `WM_LBUTTONDOWN`/`UP` | `0x201`/`0x202` | `141d0e8d9` / `141d0e8ef` | `OR dword ptr [RSI+0x194],0x1` + `141d0e8e4: CALL SetCapture(hwnd)` / `AND dword ptr [RSI+0x194],0xfffffffe` + `141d0e8fc: CALL ReleaseCapture()` |
| `WM_RBUTTONDOWN`/`UP` | `0x204`/`0x205` | `141d0e907` / `141d0e91d` | `OR … ,0x2`, `141d0e912` SetCapture / `AND …,0xfffffffd`, `141d0e92a` ReleaseCapture |
| `WM_MBUTTONDOWN`/`UP` | `0x207`/`0x208` | `141d0e935` / `141d0e94b` | `OR …,0x10`, `141d0e940` / `AND …,0xffffffef`, `141d0e958` |
| `WM_XBUTTONDOWN`/`UP` | `0x20B`/`0x20C` | `141d0e963` / `141d0e97f` | `141d0e96a: SHR RAX,0x10` → `OR [RSI+0x194], HIWORD(wParam)`, `141d0e977` / `NOT ECX` → `AND [RSI+0x194]`, `141d0e993` |
| `WM_CAPTURECHANGED` | `0x215` | `141d0e5c5` | `WM_KILLFOCUS` tail: `MOV [RSI+0x194],0` |
| `WM_MOUSELEAVE` | `0x2A3` | `141d0e8c6` | `MOV byte ptr [RSI+0x198],0` / `MOV byte ptr [RSI+0x188],0` |
| else | — | `141d0e9fe` | `if (+0xa8 && hwnd==+0x10 && +0x20) 141d0ea24: CALL CallWindowProcA(prevProc,…)` else `141d0ea38: CALL DefWindowProcW(hwnd,msg,w,l)` |

Mixed ANSI/Unicode: main class `RegisterClassExW` + `DefWindowProcW`; helper all `A`. `SetWindowTextA`,
`SetWindowLongPtrA`, `EnumChildWindows`, `PostThreadMessageA` belong to the CEF/UI layer (`0x14404b650`).

**`WM_ACTIVATE` — the engine's own alt-tab:**

```
141d0e54e: MOVZX ECX,R14W                 ; wParam & 0xffff
141d0e552: TEST ECX,ECX / JZ 0x141d0e58b   ; WA_INACTIVE -> 0x141d0e58b
141d0e556: SUB ECX,0x1 / JZ 0x141d0e564    ; WA_ACTIVE
141d0e55b: CMP ECX,0x1 / JNZ 0x141d0e9fe   ; WA_CLICKACTIVE -> fall through
141d0e564: MOV EAX,dword ptr [RSI + 0x6c] / 141d0e567: AND EAX,0x80002 / 141d0e56c: CMP EAX,0x80002 / 141d0e571: JNZ 0x141d0e9fe
141d0e57b: MOV EDX,0x9 / 141d0e580: CALL ShowWindow       ; SW_RESTORE
141d0e58b: MOV EAX,dword ptr [RSI + 0x6c] / 141d0e58e: AND EAX,0x10002 / 141d0e593: CMP EAX,0x10002 / 141d0e598: JNZ 0x141d0e9fe
141d0e5a2: MOV EDX,0x6 / 141d0e5a7: CALL ShowWindow       ; SW_MINIMIZE
```

Losing focus in the maximized+borderless state **minimizes the game itself**; regaining it in the `0x80002` state
restores it. DXGI's own handling is off (`MakeWindowAssociation(hwnd, 7)`, §4.2).

**`WM_CLOSE` and quit** — one byte, `win+0xad`:

```
141d0e504: MOV RCX,qword ptr [RSI + 0x128]  ; close listener
141d0e50b: TEST RCX,RCX / JZ 0x141d0e529     ; no listener -> quit
141d0e510: CMP R14,0x3e9757                  ; forced-close wParam
141d0e517: JZ 0x141d0e529                    ;   -> quit anyway
141d0e51c: CALL qword ptr [RAX + 0x10]       ; listener handles it; return 1 (window survives)
141d0e529: MOV byte ptr [RSI + 0xad],0x1     ; quit
141d0e530: XOR EAX,EAX                       ; return 0
```

`0x3e9757` is produced by `game_init` on shutdown: `1400df074: MOV RCX,qword ptr [0x1462d7758]`, `1400df080: XOR
R9D,R9D`, `1400df083: LEA EDX,[R9 + 0x10]` (`WM_CLOSE`), `1400df087: MOV R8D,0x3e9757`, `1400df08d: MOV RCX,qword ptr
[RCX + 0x10]`, `1400df091: CALL qword ptr [0x144ec9b80]` `SendMessageA(hwnd, WM_CLOSE, 0x3e9757, 0)`.

**Destructor `0x141d0c820`:** `141d0c834` `ClipCursor(0)` (`141d0c844: CALL qword ptr [0x144ec9b08]`); `141d0c86a`
`SetWindowLongPtrA(hwnd, GWLP_WNDPROC=-4, …)` (adopted windows only); `141d0c889` / `141d0c89f` `SendMessageA(hwnd,
WM_SETICON=0x80, 0/1, 0)`; `141d0c8a9` `DestroyIcon(win+0xf)`; `141d0c9a2` `DestroyWindow(win+0x18)`; `141d0c9b5`
`DestroyWindow(win+0x10)`; `141d0c9bf: MOV qword ptr [0x1462d7758],RBP` (RBP = 0).

### 3.8 Raw mouse input (`WM_INPUT`)

Registration — `SetRawMouse(bool)` `0x140ad5e50`:

```
140ad5e6e: CMP byte ptr [RBX + 0x189],DL          ; already in that state?
140ad5e7b: MOV byte ptr [RBX + 0x189],DL          ; win+0x189 = enable
140ad5e81: CALL qword ptr [0x144ec9bb0]           ; GetCursorPos(&pt)
140ad5e90: CALL qword ptr [0x144ec9b28]           ; ScreenToClient(hwnd, &pt)
140ad5ea1: MOV dword ptr [RBX + 0x18c],EAX        ; accumulator x = pt.x
140ad5eae: MOV dword ptr [RBX + 0x190],EAX        ; accumulator y = pt.y
140ad5eb8: CMOVZ ECX,EDX                          ; dwFlags = enable ? 0 : RIDEV_REMOVE(1)
140ad5ec8: MOV dword ptr [RSP + 0x20],0x20001     ; usUsagePage=1, usUsage=2 (HID_USAGE_GENERIC_MOUSE)
140ad5ed0: MOV qword ptr [RSP + 0x28],RAX         ; hwndTarget = *(HWND*)(win+0x10)
140ad5ebf: LEA R8D,[RDX + 0xf]                    ; cbSize = 0x10
140ad5ed5: CALL qword ptr [0x144ec9bd0]           ; RegisterRawInputDevices(&rid, 1, 0x10)
```

`dwFlags = 0` (no `RIDEV_INPUTSINK`) — `WM_INPUT` arrives only with focus. Handler `141d0e6fd`:

```
141d0e6fd: CMP byte ptr [RSI + 0x189],0x0      ; raw mouse enabled
141d0e70a: CMP byte ptr [RSI + 0xaa],0x0       ; window focused
141d0e717: CMP qword ptr [RSI + 0xe8],0x0      ; sink present
141d0e728: MOV dword ptr [RBP + 0x5f],0x30     ; pcbSize = 0x30 (sizeof RAWINPUT for a mouse)
141d0e733: MOV dword ptr [RSP + 0x20],0x18     ; cbSizeHeader = 0x18
141d0e73f: MOV EDX,0x10000003                  ; RID_INPUT
141d0e753: CALL qword ptr [0x144ec9a78]        ; GetRawInputData(lParam, RID_INPUT, &raw, &size, 0x18)
141d0e762: CMP dword ptr [RBP - 0x9],0x0       ; raw.header.dwType != RIM_TYPEMOUSE -> drop
141d0e76c: MOVZX EAX,word ptr [RBP + 0xf]      ; raw.mouse.usFlags
141d0e770: TEST AX,AX / JNZ 0x141d0e798        ; relative vs absolute
141d0e775: MOV EAX,dword ptr [RBP + 0x1b]      ; lLastX
141d0e778: ADD dword ptr [RSI + 0x18c],EAX     ; x += lLastX        (accumulate)
141d0e77e: MOV EAX,dword ptr [RBP + 0x1f]      ; lLastY
141d0e781: ADD dword ptr [RSI + 0x190],EAX     ; y += lLastY
141d0e787: MOV EAX,dword ptr [RSI + 0x190] / 141d0e78d: MOV EBX,dword ptr [RSI + 0x18c] / 141d0e793: JMP 0x141d0e820
141d0e798: AND AL,0x3 / CMP AL,0x3             ; MOUSE_MOVE_ABSOLUTE|MOUSE_VIRTUAL_DESKTOP
141d0e7a2: MOV ECX,0x4e / CALL GetSystemMetrics   ; SM_CXVIRTUALSCREEN = 78 (call at 141d0e7af)
141d0e7b5: MOV ECX,0x4f / CALL GetSystemMetrics   ; SM_CYVIRTUALSCREEN = 79 (141d0e7bc, [0x144ec9a70])
141d0e7d0: DIVSS XMM0,dword ptr [0x14550dfd0]     ; / 65535.0f  (0x477FFF00)
141d0e7db: MULSS XMM0,XMM1                        ; * virtual-screen width
141d0e7df: CALL 0x14499c6a4                       ; roundf
141d0e7f0: MOV dword ptr [RSI + 0x18c],EBX        ; x = scaled      (OVERWRITE)
141d0e81a: MOV dword ptr [RSI + 0x190],EAX        ; y = scaled
141d0e820: MOVZX ECX,AX / SHL RCX,0x10            ; HIWORD = y
141d0e827: MOVZX EAX,BX / OR RCX,RAX              ; LOWORD = x  -> lParam = MAKELPARAM(x,y)
141d0e82d: MOV dword ptr [RBP - 0x21],0x200       ; msg    = WM_MOUSEMOVE
141d0e834: MOV EAX,dword ptr [RSI + 0x194]        ; wParam = button mask
141d0e83a: MOV qword ptr [RBP - 0x11],RCX / 141d0e845: MOV qword ptr [RBP - 0x19],RAX / 141d0e849: MOV qword ptr [RBP + 0x27],R12
141d0e86e: CALL qword ptr [RAX + 0x10]            ; sink->vtable[0x10](sink,&hwnd,&msg,&wParam,&lParam)
```

Block `0x141d0e820`-`0x141d0e86e`: raw motion becomes an **absolute client position** re-emitted as a synthetic `WM_MOUSEMOVE` (the UI never sees
`WM_INPUT`): relative devices **accumulate**, absolute devices **overwrite** (0..65535 → virtual-screen pixels, rounded),
and **nothing clamps** — the accumulator can leave the client rect or go negative; only cursor confinement (§3.9) keeps
the pointer inside. Viewer change: one signed 32-bit accumulator; `+= lLastX/lLastY` or `= round(v / 65535 *
SM_CX|CYVIRTUALSCREEN)`; re-emit with `wParam = +0x194`, `lParam = MAKELPARAM(x,y)`; seed from
`GetCursorPos`+`ScreenToClient`.

### 3.9 Cursor and cursor confinement

`SetCursorForClient(HCURSOR)` `0x141d0d5a0`: cursor 0 → `ShowCursor(0)` (`141d0d600 CALL [0x144ec9c10]`); else
`141d0d5ba` `GetCursorPos`, `141d0d5c9` `ScreenToClient`, `141d0d5d8` `GetClientRect`, `141d0d5e8` `if (PtInRect(&rc,
pt)) SetCursor(cursor)` (`141d0d5f5`), `141d0d613` `ShowCursor(1)` — the engine manages the display counter; the OS cursor
is visible exactly inside the client rect. Cursor assets are data: `0x141d0ccf0` tries `VFS_Open` on `<name>.cur` /
`<name>.ani` (`0x1451f62c0` = `L".cur"`, `0x1451f62d0` = `L".ani"`), else a PNG sequence `"%ls_%04d.png"` (`140052fe0`
format); frames → `HICON` by `0x141d0ca70` (`CreateDIBSection` `144ec9100` → `CreateBitmap` mask `144ec90e8` →
`CreateIconIndirect` `144ec9ba0`). `0x140ad5c90` binds a named cursor (`win+0x80`, `+0x180`, `+0x184`) and calls
`SetCursorForClient`; the pump animates it (§3.6).

`UpdateClipCursor(bool clip)` `0x14f932200`: `14f93220x: if (win[1] == win[2] && clip)` → `14f93221c` `GetClientRect` +
two `ClientToScreen`, `14f932245: ClipCursor(&rc)`; else `ClipCursor(0)`. Called from `SetupSwapChain` (`141d4655e: CALL
0x141d0e3b0` thunk) with `clip = ((flags & 0x10002) != 0x10002)`; released by the destructor.

### 3.10 Keyboard — a 256-entry VK → key-id table, 31 bindable keys

The WndProc has **no `WM_KEYDOWN`/`WM_KEYUP`/`WM_CHAR` case** (they fall to `DefWindowProcW`); keys arrive through the
`+0xe8` sink at the input manager's handler `FUN_1423b7850` (a virtual in tables `0x1452fb1c0`, `0x145bade48`,
`0x145bade70`, `0x145baddec`; `ghidra.ps1 xref 1423b7850`), which consumes `(msg, wParam)` (`param_3` / `param_4`):

```
1423b7858: switch (msg) { 8 -> vtable[0x28]  (release all)
                          0x51 -> vtable[0x48] + FUN_1423b7be0
                          0x100/0x101/0x104/0x105 -> continue; default -> return }
1423b78c3: state = (msg == 0x100 || msg == 0x104) ? 0 : 1     ; 0 for *KEYDOWN, 1 for *KEYUP
1423b78xx: uVar1 = (&DAT_1452fb250)[wParam & 0xff]     ; VK -> engine key id
1423b78xx: if (uVar1 == -1 || (u8)uVar1 == 0) return   ; unmapped key
1423b78f4: GetAsyncKeyState(0x10)  ; VK_SHIFT   -> bit pair 0x003
1423b7911: GetAsyncKeyState(0x11)  ; VK_CONTROL -> bit pair 0x0C0
1423b7931: GetAsyncKeyState(0x12)  ; VK_MENU    -> bit pair 0x300
1423b7a62: CALL 0x1423b72c0(param_1, state, keyId, modifierBits)
```

`0x1452fb250` = 256 dwords, index = **virtual-key code** (not a scan code), `-1` = not bindable (hexdump `1452fb250`, first
64 dwords; the rest all `-1`):

| id | VK | key | | id | VK | key |
|---|---|---|---|---|---|---|
| 1 | `0x08` | `VK_BACK` | | 17 | `0x27` | `VK_RIGHT` |
| 2 | `0x09` | `VK_TAB` | | 18 | `0x28` | `VK_DOWN` |
| 3 | `0x0D` | `VK_RETURN` | | 19 | `0x2C` | `VK_SNAPSHOT` |
| 4 | `0x10` | `VK_SHIFT` | | 20 | `0x2D` | `VK_INSERT` |
| 5 | `0x11` | `VK_CONTROL` | | 21 | `0x2E` | `VK_DELETE` |
| 6 | `0x12` | `VK_MENU` | | 22–31 | `0x30`–`0x39` | `'0'`–`'9'` |
| 7 | `0x13` | `VK_PAUSE` | | 11 / 12 | `0x21` / `0x22` | `VK_PRIOR` / `VK_NEXT` |
| 8 | `0x14` | `VK_CAPITAL` | | 13 / 14 | `0x23` / `0x24` | `VK_END` / `VK_HOME` |
| 9 | `0x1B` | `VK_ESCAPE` | | 15 / 16 | `0x25` / `0x26` | `VK_LEFT` / `VK_UP` |
| 10 | `0x20` | `VK_SPACE` | | — | everything else | `-1` |

Absent: `A`–`Z`, `F1`–`F12`, `VK_OEM_*`, numpad — letters reach the game as characters through the sink, not as bindable
actions. Special cases: `VK_SNAPSHOT` on key-up builds a 0x20-byte event (`vptr = 0x1451f56b8`, `+0x14 = keyId`, `+0x16 =
modifierBits`) pushed into the ring at `param_1[0xb]` (mask `param_1[0xc]-1`, count `+0xe`) and sets
`param_1[(id>>6)+1] |= 1 << (id & 0x3f)`; `VK_LWIN`/`VK_RWIN` (`0x5B`/`0x5C`) call release-all first. Other keyboard APIs,
all in the same cluster: `GetAsyncKeyState` only at `1423b78f4/911/931`; `MapVirtualKeyW` (`1423b7cd0`),
`GetKeyNameTextW` (`1423b7cf7`), `GetKeyboardLayout` (`1423b7e54`); gamepad `XInputSetState` (`1423b7741`). No
DirectInput (`dinput8.dll` not imported), no `SetWindowsHookExA` call site. Viewer change: same 31-key table and
modifier bits (shift `0x003`, ctrl `0x0C0`, alt `0x300`), keys from `WM_KEYDOWN/UP` via the sink, never `WM_CHAR`; no
invented `A`–`Z` bindings. The bindable *action* ids above this layer: §5.

### 3.11 DPI

Embedded manifest (`0x19812369` in the file, `RT_MANIFEST`): `requestedExecutionLevel level='asInvoker'` and the
`Microsoft.Windows.Common-Controls` 6.0 dependency only — no `<application>`, `dpiAware`, `dpiAwareness`, `gdiScaling`.
`SetProcessDpiAwarenessContext`, `SetProcessDpiAwareness`, `SetProcessDPIAware` are not imported and their names are not
in the binary (full-file byte scan) → **DPI-unaware**, virtualised at system DPI. Only DPI work: `141d0e4e9:
GetProcAddress(GetModuleHandleA("user32.dll"), "SetThreadCursorCreationScaling")`, `141d0e50x: if (proc) proc(1);`
(`WM_NCCREATE`). `cef_enable_highdpi_support` (`EXTERNAL:0x15e`) belongs to the embedded Chromium.

### 3.12 Mode switching (windowed ↔ borderless ↔ fullscreen)

`FUN_14f92e160(this, int *size)` (`size[0..2]` = w, h, mode), via `0x141d0dd30` (`thunk_FUN_14f92e160`) and indirect
jumps `14f82d710`, `158bc3fa5`:

| mode | actions |
|---|---|
| 0 windowed | minimized/maximized → `ShowWindow(hwnd, 9)`; if `!(flags & 0x10000)` `GetWindowRect` → `+0x88/+0x8c`; clear `0x10000`; `+0x90/+0x94` = w/h; `ApplyStyle()` (`14f92e359: CALL 0x141d0e2b0`); `SetWindowPos(hwnd, NULL, +0x88, +0x8c, +0x90, +0x94, 0x24)` (`14f92e38e`) |
| 1 borderless | same restore; snapshot rect; flags `&= ~4 | 0x10002`; `+0x64/+0x68` = w/h; `ApplyStyle`; `SetWindowPos(hwnd, NULL, 0, 0, +0x64, +0x68, 0x24)` |
| 2 fullscreen-ish | `ShowWindow(hwnd, DAT_1526aa0b4 ^ 0xf594196)`; flags `&= ~2 | 0x10004`; `ApplyStyle`; `SetWindowPos(hwnd, NULL, 0, 0, w, h, 0x24)` |

`0x24` = `SWP_NOZORDER | SWP_FRAMECHANGED`. Obfuscated constants (`hex`): `0x1526aa0b4` raw `0x0f59419f` xor `0x0f594196`
= `9` `SW_RESTORE`; `0x1526aa0b8` raw `0x0005b18c` xor `0x0005b1a8` = `0x24` (mode-1 flag word `DAT_1526aa0b8 ^ 0x5b1a8`).
Helpers: `0x141d0df60` leave maximized (`flags & ~0x10000 | 0x80000`, `ApplyStyle`, `SetWindowPos(hwnd, 0, 0,0,0,0,
0x27)`, `0x27` = `NOSIZE|NOMOVE|NOZORDER|FRAMECHANGED`); `0x141d0dfe0` `GetWindowPlacement` (`wp.length = 0x2c`) →
`win+0x28..+0x4c`, called from `SetupSwapChain` (`141d462b3`); `0x14f92f8c0` the inverse, `SetWindowPlacement`
(`14f92f922`).

The renderer mode (0/1/2) `Create` validates is the **graphics backend**, decoded in `0x1400e2b00`: `1400e2b4e: LEA
R15,[0x145055380]` `"DX12"` → 1; `1400e2bc6: LEA RDI,[0x14504fec4]` `"Fusion"` → 2; else 0; `if (FUN_141d07980(settings.adapter)
== 0) mode = 0;`. `FUN_141d07980` `LoadLibraryA("d3d12.dll")`, skips `DXGI_ADAPTER_FLAG_SOFTWARE` (`141d07a2a` `LEA
R8,[0x1451f5840]` / `141d07a31: MOV EDX,0xc000`), returns 1 only if `D3D12CreateDevice(adapter, 0xc000,
IID_ID3D12Device)` succeeds.

### 3.13 Appendix — the engine's Win32 function-pointer table

A static initialiser in `.debug$P` copies every IAT slot into an array at `0x144ec9000` (`159a3c2a7: MOV RAX,qword ptr
[0x159a45570]` IAT slot of PeekMessageA, `159a3c2ae: MOV qword ptr [0x144ec9af0],RAX`), so `CALL qword ptr
[0x144ec9af0]` is `PeekMessageA`. Subset (full map: 804 entries):

| global | API | global | API |
|---|---|---|---|
| `0x144ec9660` | `GetModuleHandleA` | `0x144ec9c50` | `RegisterClassExW` |
| `0x144ec9c78` | `RegisterClassExA` | `0x144ec9c58` | `CreateWindowExW` |
| `0x144ec9c80` | `CreateWindowExA` | `0x144ec9c60` | `ShowWindow` |
| `0x144ec9c68` | `UpdateWindow` | `0x144ec9b90` | `DestroyWindow` |
| `0x144ec9af0` | `PeekMessageA` | `0x144ec9ae8` | `TranslateMessage` |
| `0x144ec9c40` | `DispatchMessageA` | `0x144ec9b48` | `DefWindowProcW` |
| `0x144ec9a68` | `CallWindowProcA` | `0x144ec9a48` | `SetWindowLongA` |
| `0x144ec9c88` | `SetWindowLongPtrA` | `0x144ec9ab8` | `GetWindowLongPtrA` |
| `0x144ec9ae0` | `SetWindowPos` | `0x144ec9a50` | `GetClientRect` |
| `0x144ec9b10` | `GetWindowRect` | `0x144ec9b00` | `GetWindowPlacement` |
| `0x144ec9af8` | `SetWindowPlacement` | `0x144ec9a58` | `GetDesktopWindow` |
| `0x144ec9c70` | `EnumDisplayMonitors` | `0x144ec9a70` | `GetSystemMetrics` |
| `0x144ec9c48` | `LoadCursorA` | `0x144ec9bc0` | `SetCursor` |
| `0x144ec9c10` | `ShowCursor` | `0x144ec9b08` | `ClipCursor` |
| `0x144ec9bb0` | `GetCursorPos` | `0x144ec9b28` | `ScreenToClient` |
| `0x144ec9bb8` | `PtInRect` | `0x144ec9bd0` | `RegisterRawInputDevices` |
| `0x144ec9a78` | `GetRawInputData` | `0x144ec9a88` | `SetCapture` |
| `0x144ec9a80` | `ReleaseCapture` | `0x144ec9c30` | `TrackMouseEvent` |
| `0x144ec9ad0` | `GetAsyncKeyState` | `0x144ec9418` | `GetTickCount` |
| `0x144ec9308` | `SetThreadExecutionState` | `0x144ec90e0` | `GetStockObject` |
| `0x144ec9b80` | `SendMessageA` | `0x144ec9a60` | `SetWindowTextA` |
| `0x144ec9ac8` | `MessageBoxA` | `0x144ec9ac0` | `MessageBoxW` |
| `0x144ec9ba0` | `CreateIconIndirect` | `0x144ec9ba8` | `CreateIconFromResourceEx` |
| `0x144ec97a8` | `GetProcAddress` | `0x144ec93e8` | `LoadLibraryA` |

IAT base `.impdata` at `0x159a44000` (`PeekMessageA` slot `0x159a45570`, `CreateWindowExW` `0x159a45460`, `ShowWindow`
`0x159a45638`, …).

### 3.14 What the viewer has to reproduce

1. Two windows: hidden 128×128 `"Invisible"` (class/window style 0, `BLACK_BRUSH`, no class cursor/icon) + visible
   `L"Anno 1800"`.
2. `CreateWindowExW(0, L"Anno 1800", L"Anno 1800", style, CW_USEDEFAULT or 0, …, w, h, NULL, NULL, hInstance, NULL)`,
   `CS_DBLCLKS`, `BLACK_BRUSH`, `IDC_ARROW`, `ShowWindow(SW_SHOWNORMAL)`, then `SetWindowLongA(GWL_STYLE, ComputeStyle())`.
3. Style `0xCF0000` / `0xCA0000` / `0x80080000`; **no `WS_EX_*`**. 4. `WM_GETMINMAXINFO` minimum `640×480`.
5. Non-blocking `PeekMessageA(...,PM_REMOVE)` pump; quit only via the `WM_CLOSE` flag `+0xad` (`wParam == 0x3e9757`
   bypasses the close listener); no `WM_QUIT`.
6. Swapchain and Present per §4 (`R8G8B8A8_UNORM`, `FLIP_DISCARD` ×2, `SampleDesc{1,0}`, `MakeWindowAssociation(hwnd, 7)`,
   `Present(settings+0x70 ∈ {0,1}, 0)`, no frame-latency waitable).
7. Fullscreen = borderless `SetWindowPos(0,0,w,h, SWP_NOZORDER|SWP_FRAMECHANGED)`; exclusive only in maximized+borderless
   **and** while `win+0x8 != win+0x18`.
8. Resize = re-create the swapchain + `ResizeBuffers(2,w,h,fmt,0)`, driven by `IsCurrent()` (`0x18`) → `Reset` (`0x20`);
   never `AdjustWindowRectEx`.
9. DPI-unaware (no `dpiAware` manifest entry, for pixel parity).
10. Raw mouse per §3.8 (accumulate / overwrite / never clamp / synthesise `WM_MOUSEMOVE` with the button mask).
11. Cursor: engine-managed `ShowCursor`, `SetCursor` inside the client rect, `ClipCursor` windowed, `ClipCursor(NULL)` else.
12. Keyboard: the 31-key table at `0x1452fb250` with modifier bits; no `A`–`Z` / `F1`–`F12` bindings.
13. `WM_ACTIVATE` self-minimize / restore; `SetThreadExecutionState(2)` only in maximized+borderless.

### 3.15 Reproducing the analysis

```powershell
$env:ANNO_LOCK_WAIT='180'
.\tools\annore\ghidra.ps1 --project ghproj_anim decomp 141d0c540 141d0d6b0 141d0e410 141d0e0c0 14f92e160   # window module
.\tools\annore\ghidra.ps1 --project ghproj_anim decomp 141d461d0 141d44ef0 141cd0f40                       # swapchain
.\tools\annore\ghidra.ps1 --project ghproj_anim hex 159a3c2a7 32                                           # IAT -> engine table
# --- second pass (§19) ---
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d445f0 141d44620      # vtable base: the dtor's LEA
.\tools\annore\ghidra.ps1 --project ghproj_targets decomp 141c40ce0 141c40930 141c40b60   # BeginFrame -> TestDevice -> ResetDevice
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141c40c30 141c40c50
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141cd0d80 141cd0e30      # device+0x10 = 6
.\tools\annore\ghidra.ps1 --project ghproj_targets hex 1451f5920 32
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 14f931440 14f931510      # size source / helper sentinel
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d464e0 141d46530
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d0e760 141d0e880      # raw input
.\tools\annore\ghidra.ps1 --project ghproj_targets hex 1452fb250 100               # keyboard
.\tools\annore\ghidra.ps1 --project ghproj_targets decomp 1423b7850
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d0e540 141d0e5b0      # activate
```

Whole-program scans (the `[reg+0x18]`/`[reg+0x20]` indirect-call census, the reference census on `DAT_1462bc5e0`, the
`MOV byte ptr [reg+0xa8]` writer scan) ran via `ghidra.ps1 py-query`; scripts in `%TEMP%\opencode\annore\w2_*.py`.

## 4. Swapchain, Present, Reset

Device class detail beyond what the window needs lives in `ANNO1800-16-RENDERER-CORE.md`; the graphics-settings object in
`ANNO1800-17-GRAPHICS-SETTINGS.md`. `rd3d::CDevice3D12::SetupSwapChain` `0x141d461d0`: factory `[device+0xb0]`
(`IDXGIFactory2`), `hWnd` `[device+0x208]`, swapchain `[device+0x258]`.

### 4.1 `DXGI_SWAP_CHAIN_DESC1` (`device+0x210`) and the shipped format

```
141d4621f: MOV dword ptr [RBX + 0x210],EAX        ; Width  = device+0x18
141d46228: MOV dword ptr [RBX + 0x214],EAX        ; Height = device+0x1c
141d4622e: MOVSXD RAX,dword ptr [RBX + 0x10]      ; index = *(int*)(device+0x10)
141d46232: LEA RDX,[0x1451f5920]
141d46239: MOV EAX,dword ptr [RDX + RAX*0x4]      ; Format = table[index]
141d4623c: MOV dword ptr [RBX + 0x218],EAX
141d46242: MOV dword ptr [RBX + 0x21c],EDI        ; Stereo = 0
141d46248: MOV R14D,0x1
141d4624e: MOV qword ptr [RBX + 0x220],R14        ; SampleDesc = {1, 0}  -> MSAA off
141d46255: MOV dword ptr [RBX + 0x228],0x20       ; DXGI_USAGE_RENDER_TARGET_OUTPUT
141d4625f: MOV qword ptr [RBX + 0x22c],0x2        ; BufferCount = 2, Scaling = STRETCH (0)
141d4626a: MOV dword ptr [RBX + 0x234],0x4        ; DXGI_SWAP_EFFECT_FLIP_DISCARD
141d46274: MOV dword ptr [RBX + 0x238],0x3        ; DXGI_ALPHA_MODE_IGNORE
141d4627e: MOV dword ptr [RBX + 0x23c],0x2        ; DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH
```

`0x1451f5920` is the engine `EFormat` → `DXGI_FORMAT` table (full table: `ANNO1800-05-TEXTURES-DDS-PNG.md` §2.4); hexdump
`00 00 00 00 | 37 00 00 00 | 2d | 14 | 28 | 58 | 1c | 1f` = indices 0..7: 0 `UNKNOWN`, 55 `D16_UNORM`, 45
`D24_UNORM_S8_UINT`, 20 `D32_FLOAT_S8X24_UINT`, 40 `D32_FLOAT`, 88 `B8G8R8X8_UNORM`, 28 **`R8G8B8A8_UNORM`**, 31
`R8G8B8A8_SNORM` (§C C7). **The shipped index is 6 → `DXGI_FORMAT_R8G8B8A8_UNORM` (28):**

```
141cd0daa: MOV dword ptr [RCX + 0x10],0x6      ; CDevice3D ctor: colour format index = 6
141cd0db1: MOV dword ptr [RCX + 0x14],0x3      ; CDevice3D ctor: depth  format index = 3 (D32_FLOAT_S8X24_UINT)
```

`0x141cd0d80` is the `rd3d::CDevice3D` base ctor (`141cd0d85: LEA RAX,[0x1451ec688]` / `141cd0d8c: MOV qword ptr
[RCX],RAX`, `141cd0e16: MOV qword ptr [0x1462bc5e0],RCX` — also installs the device singleton) and the only writer of
`device+0x10`/`+0x14`: a scan for `MOV dword ptr [reg+0x10],` over `0x141d1f000–0x141d47000` finds two other `MOV dword
ptr [RDX+0x10],EAX` sites (`141d222b1`, `141d45d91`), both copying adapter/desc fields into a different struct
(`[RDX+0x04..0x20]`, source `[RCX+0x23c..]` / `[RCX+0x1cc..]`). Back buffer = **linear 8-bit RGBA, no `_SRGB` view, no
MSAA**, `FLIP_DISCARD`, 2 buffers; depth default `D32_FLOAT_S8X24_UINT`, not `D32_FLOAT`. A viewer using `B8G8R8A8_UNORM`
or `_SRGB` changes the scan-out value for identical shader output.

`DXGI_SWAP_CHAIN_FULLSCREEN_DESC` (`device+0x240`): `141d4628f/92: MOV [RBX+0x240],EAX` RefreshRate.Numerator =
`device+0x20`; `141d46296: MOV qword ptr [RBX + 0x244],R14` Denominator 1, Scaling 0; `141d4629d: MOV dword ptr [RBX +
0x24c],EDI` ScanlineOrdering UNSPECIFIED; `141d462a3: MOV dword ptr [RBX + 0x250],R14D` "Windowed" = 1 (overwritten at
`141d46501`).

### 4.2 Calls, and the one exclusive-fullscreen case

```
141d462b3: CALL 0x141d0dfe0              ; GetWindowPlacement -> win+0x28.. (only if win+0xa8 == 0)
141d462c2: CALL qword ptr [RAX + 0x8]    ; win->vtable[1] = 0x1400ea3b0 -> ID3D12CommandQueue
141d462d7: RDX = [swapchain]; R10 = [RDX + 0x50]
141d462e3: CALL R10                      ; SetFullscreenState(FALSE, NULL)   (only if an old one exists)
141d462ec: CALL qword ptr [RDX + 0x10]   ; Release
141d4631c: CALL qword ptr [RAX + 0x78]   ; IDXGIFactory2::CreateSwapChainForHwnd(queue, [device+0x208],
                                         ;    &desc1 [device+0x210], &fsdesc [device+0x240], NULL, &[device+0x258])
141d464c4: MOV dword ptr [RBX + 0x324],EDI   ; present index = 0
141d464dd: CALL qword ptr [RAX + 0x40]   ; IDXGIFactory::MakeWindowAssociation(hwnd, 7)
141d464e4: MOV RCX,qword ptr [0x1462d7758]
141d464eb: MOV R8D,dword ptr [RCX + 0x6c] / 141d464ef: AND R8D,0x10002 / 141d464f6: CMP R8D,0x10002
141d464fd: SETNZ DIL
141d46501: MOV dword ptr [RBX + 0x250],EDI     ; "Windowed" = (flags & 0x10002) != 0x10002
141d46507: MOV RAX,qword ptr [RCX + 0x18]      ; helper HWND
141d4650b: CMP qword ptr [RCX + 0x8],RAX       ; size source == helper ?
141d4650f: JZ 0x141d46530                      ;   -> no real window: skip
141d46511: CMP R8D,0x10002 / 141d46518: JNZ 0x141d46530
141d46520: XOR R8D,R8D / 141d46523: MOV EDX,R14D   ; R14D = 1
141d46526: CALL qword ptr [RAX + 0x50]         ; IDXGISwapChain::SetFullscreenState(TRUE, NULL)
141d46539: CALL 0x141d0e050              ; SetWindowPlacement(restore) if win+0xa8 == 0
141d46548: MOV dword ptr [RBX + 0x260],EAX   ; device+0x260 = win+0x70 (last GWL_STYLE)
141d4655e: CALL 0x141d0e3b0              ; UpdateClipCursor (thunk 14f932200)
```

`MakeWindowAssociation(hwnd, 7)` = `DXGI_MWA_NO_WINDOW_CHANGES | DXGI_MWA_NO_ALT_ENTER | DXGI_MWA_NO_PRINT_SCREEN` — the
engine handles the window itself. **Exclusive fullscreen only when the flag word has both `0x10000` and `0x2`** (the
maximized+borderless state of `FUN_14f92e160` mode 1) and a real window supplies the size; every other path is borderless
windowed. `SetFullscreenState(FALSE, NULL)` always precedes the release.

### 4.3 `Present` — call site and arguments

Wrapper **`FUN_141d453d0`**, `CDevice3D12` vtable `0x1451f3b70` slot 6 (`+0x30`), the only caller of the swapchain's
`Present`. Enumeration: a byte scan of `.text` for `<REX.W> 8B/89/8D <mod=10,rm≠4> 58 02 00 00` in
`0x141cd0000–0x141d50000` finds 8 functions touching `+0x258` — `141d37730`, `141d378e0`, `141d445f0`, `141d44d10`,
`141d44e30`, `141d44ef0`, `141d453d0`, `141d461d0` — only `141d453d0` calls `[swapchain+0x40]` (the others: two
destructors, `Reset`, the `GetHwnd`/size-change test, `SetupSwapChain`).

```
141d453d6: MOV EAX,dword ptr [RCX + 0x74]      ; frame counter
141d453db: INC EAX
141d453e0: DIV dword ptr [RCX + 0x70]          ; / device+0x70 — back-buffer count (INFERRED: 2)
141d453e3: MOV dword ptr [RCX + 0x74],EDX      ;   counter = (counter+1) % 2
141d453e6: MOV RCX,qword ptr [RCX + 0x258]     ; swapchain
141d453ed: TEST RCX,RCX / 141d453f0: JZ 0x141d4547a   ; no swapchain -> return
141d453fc: XOR R8D,R8D                         ; ** PresentFlags = 0 **
141d4541b: MOV RAX,qword ptr [RCX]             ; swapchain vtable
141d4541e: MOV R9,qword ptr [RAX + 0x40]       ; IDXGISwapChain::Present
141d45422: MOV RAX,qword ptr [0x1462bc5e8]     ; graphics-settings singleton
141d45429: MOV EDX,dword ptr [RAX + 0x70]      ; ** SyncInterval = settings+0x70 **
141d4542c: CALL R9                             ; Present(this, SyncInterval, 0)
141d4542f: TEST EAX,EAX / 141d45431: JNS 0x141d4543c
141d45439: CALL qword ptr [RAX + 0x38]         ; device->vtable[0x38] on a failed present
```

- `SyncInterval` = `[0x1462bc5e8] + 0x70` (graphics settings), **not** `DAT_1462d7758 + 0x6c` (the window flag word, read
  only for fullscreen/resize at `141d44e9a`, `141d464eb`). Set by `FUN_141c35770`
  (`rd3d__CGraphicsSettings__ApplyAndClamp`): clamps a 13-dword request against `UNK_1451e3780` and adapter caps, `if
  (*(int *)(param_2 + 6) < 2) iVar6 = *(int *)(param_2 + 6);` → `*(int *)(lVar3 + 0x70) = iVar6;` → **0 or 1**. Settings
  ctor `FUN_141c34cd0` leaves `+0x6c/+0x70/+0x74` at `0x7fffffff` until applied; a change sets bit `0x400` in the mask at
  `settings+0x1b0`. Detail: `ANNO1800-17-GRAPHICS-SETTINGS.md`.
- `PresentFlags` = constant 0 (`141d453fc`).
- **No frame-latency waitable**: `Flags = 0x2` (`141d4627e`, the only store to `device+0x23c`), not
  `DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT` (`0x4`); no 16-byte IID of `IDXGISwapChain2`/`IDXGISwapChain3` in
  the image (raw scan of all 430,808,600 bytes: 0 hits; controls `IDXGIFactory2`, `IDXGIAdapter1`, `ID3D12Device` 1 hit
  each). On `IDXGISwapChain2` `SetMaximumFrameLatency` / `GetFrameLatencyWaitableObject` would be `+0xF8` / `+0x108`;
  `+0xC0`/`+0xD0` are `GetRestrictToOutput` / `GetBackgroundColor` of `IDXGISwapChain1`; `141d44e5f: CALL qword ptr [RAX +
  0xa0]` = `IDXGISwapChain1::GetHwnd` confirms the base layout.

Present failure: `rd3d::CDevice3D__OnPresentFailed` (`0x141cd1130`) writes `"Present failed.\n"`, emits a crash report /
Aftermath dump, shows `L"DirectX Error"` / `L"An unexpected DirectX error occurred."` (`141cd128d: CALL 0x1400d42e0`) and
terminates (`0x141cd1130` lines 103-105: `FUN_1443d81d4(&0x2a, …)`).

### 4.4 Resize — `IsCurrent()` / `Reset()` on the `CDevice3D12` vtable

Vtable base **`0x1451f3b70`** (§C C6): `141d44602: LEA RAX,[0x1451f3b70]` / `141d44609: MOV qword ptr [RCX],RAX` in the
destructor `FUN_141d445f0` (then `141d44731: LEA RAX,[0x1451ec688]` / `141d44738: MOV qword ptr [RBX],RAX` for the base);
ctor `0x141d37730` `141d37767: MOV qword ptr [RCX],RAX` after `LEA RAX,[0x1451f3b70]`. The word before it,
`0x1451f3b68` = `0x14566beb0`, is the RTTI locator slot.

| offset | `CDevice3D12` (`0x1451f3b70`) | `CDevice3D` (`0x1451ec688`) |
|---|---|---|
| `0x00` | `0x141d445b0` scalar deleting dtor | `0x141cd0e30` |
| `0x08` | `0x141d44780` `Create` | `0x141cd0ef0` |
| `0x10` | `0x141d44d10` release device objects | `0x14004ee00` guard stub |
| `0x18` | `0x141d44e30` **`IsCurrent()` → 1 current / 2 no swapchain-window / 3 stale** | `0x1443d7da0` stub |
| `0x20` | `0x141d44ef0` **`Reset()`** | `0x141cd0f40` **`Reset()`** |
| `0x28` | `0x14004ee00` guard stub | `0x1443d7da0` stub |
| `0x88` / `0x90` | `0x141d45900` `CreateFrameBuffers` / `0x141d45b10` release the 2 frame buffers | — |

Dispatch (no direct call to `0x141d44ef0`; its only data ref is the slot `0x1451f3b90`):

```
rd3d::CRenderEngine::BeginFrame  0x141c40ce0
 141c40d17: CALL 0x141c40930                  ; rd3d::CRenderEngine::TestDevice
   TestDevice: iVar = DAT_1462bc5e0->vtable[0x18]()      ; 141c40952
               if (iVar == 2) { do { Sleep(1000); pump(); } while (!ResetDevice()); }
               if (iVar == 3) { ResetDevice(); }
   FUN_141c40b60 (ResetDevice):
     141c40c37: MOV RCX,qword ptr [0x1462bc5e0]           ; the CDevice3D* singleton
     141c40c41: CALL qword ptr [RAX + 0x20]               ; -> 0x141d44ef0  CDevice3D12::Reset
```

`DAT_1462bc5e0` is written by the base ctor (`141cd0e16`) and cleared by both destructors (`141cd0e4e`, `141cd0eb7`).
Resize is "predicate != 1 → Reset". Code against the old `0x28` numbering calls the CFG stub `0x14004ee00`.

Base `CDevice3D::Reset` `0x141cd0f40`: `141cd0f74: MOV byte ptr [RDX + 0x51],0x0` (allow `WM_ERASEBKGND`), `141cd0f78` /
`141cd0f7b` width `win+0x64` → `device+0x18`, `141cd0f7e` / `141cd0f81` height `win+0x68` → `device+0x1c`; logs
`0x1451ebff8` = `"BackBuffer size {}x{}\n"`. `CDevice3D12::Reset` `0x141d44ef0`:

```
141d44f1a: CALL 0x141cd0f40                       ; base Reset -> new W/H; AL = ok
141d44f1f: TEST AL,AL / JZ 0x141d450a4            ;   -> return 0
141d44f27: MOV RCX,qword ptr [RBX + 0x80]         ; device+0x80 (descriptor/allocator object)
141d44f36: CALL qword ptr [RAX + 0x30]            ;   ->vtable[0x30]  release it
141d44f3f: CALL qword ptr [RAX + 0x90]            ; device->vtable[0x90] = 0x141d45b10 (frame buffers at device+0x2a8, stride 0x38)
141d44f48: CALL 0x141d461d0                       ; SetupSwapChain  (full re-create)
141d44f4d: TEST AL,AL / JNZ 0x141d450c3           ;   failure: "SetupSwapChain() failed!\n"; swapchain null: "m_pSwapChain is null!\n"
141d4521a:   MOVSXD RAX,dword ptr [RBX + 0x10]
141d4521e:   LEA RDX,[0x1451f5920]
141d45225:   MOV EDX,dword ptr [RDX + RAX*0x4]    ; NewFormat = table[device+0x10] = 28
141d4522b:   MOV dword ptr [RSP + 0x28],R15D      ; SwapChainFlags = 0
141d45230:   MOV dword ptr [RSP + 0x20],EDX      ; NewFormat
141d45234:   MOV R9D,dword ptr [RBX + 0x1c]      ; Height
141d45238:   MOV R8D,dword ptr [RBX + 0x18]      ; Width
141d4523c:   MOV EDX,0x2                        ; BufferCount
141d45241:   CALL qword ptr [RAX + 0x68]          ; IDXGISwapChain::ResizeBuffers(2,w,h,fmt,0)
141d45244:   TEST EAX,EAX / JZ 0x141d4538c        ;   failure: "ResizeBuffers() failed!\n"
141d45392:   CALL qword ptr [RAX + 0x88]          ; device->vtable[0x88] = 0x141d45900 CreateFrameBuffers
141d453a7:   CALL qword ptr [RAX + 0x28]          ; [device+0x80]->vtable[0x28]; return 1
```

Strings `0x1451f69d8` / `0x1451f69f8` / `0x1451f6ac0`, logged with `Device3D12.cpp` lines `0x1bf` / `0x1c5` / `0x1cd`.
Reset never changes format, sample count or buffer count; because `SetupSwapChain` re-creates the swapchain, the
following `ResizeBuffers` is effectively redundant but is what ships. `CreateFrameBuffers` `0x141d45900` loops `i = 0..1`
calling `(**[device + 0x2a8 + i*0x38] + 8)(frameBuffer, i)` (`141d45945: CALL qword ptr [RAX + 0x8]`).

### 4.5 Device / swapchain creation order

```
1400e2320  app init
  1400e23a1: CALL 0x1400dce70                       ; zero-init the renderer settings struct
  1400e23ae: CALL 0x1400e2b00                       ; fill it from DAT_1462bc270 (DX12/Fusion/…)
  1400e2467: FUN_1400e2860(app, "Anno 1800", settings.mode, &sizeStruct)
        (0x1400e2860 lines 23-24) FUN_1443d5968(0x1a0) + FUN_141d0c540   ; ctor / "Invisible" window
    (0x1400e2860) CALL [app->vtable+0x30]          ; style flag word
    1400e28d2: FUN_141d0d6b0                       ; COutputWindow::Create
    1400e2960/1400e2978/1400e298f: CreateIconIndirect + WM_SETICON
  1400e2518: CALL 0x141c43a10                       ; rd3d::CRenderEngine::Create
    141d44780: rd3d::CDevice3D12::Create
      141d44967: rd3d::CDevice3D12::CreateDevice
        141d45eab: CALL [adapter->vtable+0x50]        ; IDXGIAdapter1::GetDesc1(&device+0xc0)
        141d45ecf: CALL qword ptr [0x1462944d0]      ; D3D12CreateDevice(adapter, 0xc000, IID, &dev)
      141d45f0e: CALL qword ptr [R9]                    ; adapter->QueryInterface(IID @ 0x1451f38a8, device+0xb8)
      → rd3d::CDevice3D12::SetupSwapChain (0x141d461d0)
```

`FUN_141c43a10` failure prints one of a fixed table and aborts the boot (`0x1400e2320` lines 95-161: `"Failed to setup the
swap chain."`, `"Failed to create the Direct3D device."`, `"The first display adapter must be the DirectX12 GPU."`, …).
Frame/pass detail: `ANNO1800-16-RENDERER-CORE.md`.

## 5. Input-action ids — the engine's id → name → ordinal table

Source: `ENGINE-INPUT-ACTIONS.md` (2026-11-08). Generated table [`engine/engine-input-actions.tsv`](engine/engine-input-actions.tsv)
— linked, not pasted; **still the truncated 222-row prefix** (§5.7). Shape and the 299 count CONFIRMED (call counts in the
`.pdata` body); id derivation UNKNOWN; Binary Ninja xref lists are leads. Viewer impact: none (§5.6). Reproduce without
Ghidra (Capstone): `python -I tools\annore\re\input_actions.py "<game>\Bin\Win64\Anno1800.exe" engine-input-actions.tsv`.

### 5.1 The two structures

`0x144257690` builds the JSON option list `  [<id>, "<Name>"], [<id>, "<Name>"], …`; `0x14247ADC0`–`0x14247C071` is a
compare ladder `cmp ecx, <id>` / `je` (or `jne` with the zero case falling through) → `mov eax, <ordinal>` / `ret`. Read
from the file's bytes independently and joined only where they agree.

### 5.2 `0x144257690` — the option-list builder

`144257690  48894110 mov [rcx+0x10], rax` (size 0), `1442576a7  48c741180f000000 mov qword [rcx+0x18], 0xf` (capacity
15), `1442576af  8801 mov byte [rcx], al` — an MSVC `std::string` (buffer `+0`, size `+0x10`, capacity `+0x18`), append
only. Callees: `0x14004F460` = `std::string::append(const char*, size_t)` (reads `[rcx+0x18]` / `[rcx+0x10]`, grows,
copies `rdx[0..r8]`); `0x140051040` = `this->append(std::to_string(u32))` (`edx` → `0x14004D620`, loop `mul 0xcccccccd /
shr edx,3 / digit = v-10*q`). Literals: `0x1454beae0` `'  ['` (r8d = 3 at `0x1442576b9`), `0x1454beb08` `', ['` (r8d = 3
at `0x1442576eb`), `0x1454be9a0` `', "Invalid"]'` (r8d = 0xc at `0x1442576d6`). Ids are decimal: `0x5044C610` is emitted
as `1346684432`.

**299 entries**, counted from the body: 299 `call 0x140051040` (one per entry) and 598 `call 0x14004f460` (1 prefix +
299 names + 298 separators). Body `0x144257690`-`0x14425B6FA`, **16,491 B** (`0x4069`) per `.pdata` (and `engine-functions.tsv`) —
not the `0x3000`-byte window an earlier parser used, which cut at `AdvancedDifficultyRemoveCharacter` (222 rows, §C C14).
TSV columns: `ordinal`, `resolved`, `id_hex`, `id_dec`, `name`, `json_site`, `name_literal`.

### 5.3 Who calls it, and what the JSON is

Five call sites (every `E8 rel32` scanned): `0x1429F50B5` (`[obj+0x14]`, 1,310 B), `0x142A86341` (`[obj+0x38]`, 2,902 B),
`0x142CEA55B` (`[obj+0xF4]`, 1,331 B), `0x142CEC533` (`[obj+0x30]`, 1,254 B), `0x142CEE0C0` (—, 2,381 B). The `+0xF4`
caller `0x142CEA2A0`:

```
142cea4f7  lea rdx, [rip+0x239287e]  ; 0x14507cd7c  '{'
142cea50c  lea rdx, [rip+0x265a7e5]  ; 0x145344cf8  '"selection" : "'
142cea51b  mov edx, [r15+0xf4]
142cea525  call 0x140051040                            ; append decimal selection
142cea533  lea rdx, [rip+0x265a7ce]  ; 0x145344d08  '",'
142cea548  lea rdx, [rip+0x265a539]  ; 0x145344a88  '"options" : ['
142cea55b  call 0x144257690                            ; <- the option list (299 entries)
142cea58e  lea rdx, [rip+0x2362dff]  ; 0x14504d394  ']'
142cea5ad  lea rdx, [rip+0x265a4e4]  ; 0x145344a98  '}}'
```

→ `{ "selection" : "<n>", "options" : [ [id, "Name"], … ] }}`; the other four append the same literals. It is a property
serialiser (siblings: `{ "name": "IsVisible", "value": <bool>, "type": "phoenix::Bool" }`, `{ "name": "Marker_Rotation",
"value": <i32>, "type": "phoenix::Int32" }`). The id is a **stored value**: `1441f96b9  cmp dword [rax+0x10], 0x58dec725`
(AnyKey), `1441f96e1  cmp dword [rdx+0x60], 0x5044c610` (Invalid), `1441f96e8  jne 0x1441f970a`, `1441f96ea  mov dword
[rdx+0x60], 0x58dec725`, `1441f96f1  mov byte [rdx+0x11], 1` — `Invalid` (`0x5044C610`) = nothing bound, `AnyKey`
(`0x58DEC725`) a real id.

### 5.4 The compare ladder `0x14247ADC0`, and the binding registrar

`sub_14247ADC0`: **299 ids, 299 ordinal blocks, 1,259 instructions**, body `0x14247ADC0`-`0x14247C070`:

```
14247b7b4  cmp ecx, 0x5889e143      ; "ShipMenuJumpToShip"
14247b7ba  je  0x14247b7ea          ;   target: mov eax,0x81 / retn
14247bce6  cmp ecx, 0x5de3a0f6      ; "Blocked"
14247bcec  je  0x14247bd0e          ;   target: xor eax,eax / retn   -> ordinal 0
14247b7cc  cmp ecx, 0x58dec725      ; "AnyKey"
14247b7d2  jne 0x14247ae4a          ;   default
14247b7d8  mov eax, 0xd             ;   zero case is the fall-through
14247b7dd  retn
14247ae34  cmp ecx, 0x5044c610      ; "Invalid"
14247ae3a  je  0x14247ae4a          ;   same block as the jne default
14247ae4a  mov eax, 0xffffffff
```

Measured: injective (299/299); the 222-row prefix resolves to ordinals `0 … 220` (221 values) + `0xFFFFFFFF`; ordinals
are not ordered by id (`0x5FB503D5` → 52 sits after `0x5FB1A3B3` → 206). Tail pairs (`0x14247BF69`-`0x14247C070`, Binary
Ninja listing): `0x5FED91CF` `ChangeTabLeft` 1, `0x5F8E3CB7` `CameraPitch` 39, `0x5FB503D5` `TradeChangeAmount` 52,
`0x5FC34D0C` `QuickNavigationOpenState` 62, `0x5FFCA35B` `StrategicMapClearAllFilters` 74, `0x5FE5C1F6`
`StrategicMapResetZoom` 75, `0x5FA39CC8` `ObjectMenuItemSocketing` 87, `0x5FE17A64` `TradeRouteRemoveGood` 101,
`0x5FA37033` `SystemPopupAccept` 114, `0x5FF8F43C` `ShipOMActivateItem` 132, `0x5F8C06F4` `MonumentTogglePhase` 148,
`0x5F7BECA9` `StatisticsCancelCompareItem` 175, `0x5FEB5299` `OpenIslandList` 186, `0x5FB1A3B3` `RouteOverviewDelete` 206
(all in the prefix); **new** (tail): `0x5FAC8398` `StaticHelpSelectTagList` 242, `0x5FFEC0D3` `DLCPromotionAddKey` 243,
`0x5FF86AB5` `TitleSceneSwitchProfile` 249. `Blocked` → 0, `Invalid` → −1, `AnyKey` → 13, `Quicksave` → 163,
`ScreenCaptureTakePhoto` → 191; highest seen **296** (`0x502AAF47`).

Callers of the ladder (Binary Ninja xref view, ≥ 15, all `E8`; leads): `0x1423C1200`@`0x1423C1253`,
`0x1423C2F10`@`0x1423C2F18`, `0x1423C2F70`@`0x1423C2F8C`, `0x1423C31A0`@`0x1423C31A8`, `0x1423C32A0`@`0x1423C32A6`,
`0x1423C4110`@`0x1423C4146`, `0x142472D20`@`0x142472EDB`, `0x14249C670`@`0x14249C6D2`, `0x1424F39D0`@`0x1424F3A17`,
`0x1424F3A90`@`0x1424F3AD7`, `0x1424F7180`@`0x1424F71BF`, `0x142592610`@`0x1425926F8`, `0x142593D30`@`0x142593E2E`,
`0x142737210`@`0x142737424`, `0x1427AB6E0`@`0x1427AB6E8`; plus **787 variable references** (not investigated). The
spread (`0x1423C…`, `0x1424F…`/`0x1425926…`, `0x1427AB…`) makes it an engine-wide id→ordinal converter.

**`0x1423C1200` — the binding registrar** (`sub_1423C1200(container, id, valueOverride, byte)` + one stack u32).
`0x14255C803` calls it with `edx = 0x556D1754` (`ScreenCaptureTakePhoto`), `0x14255C829` with `edx = 0x5184E4D6`
(`Quicksave`):

```
1423c1217  mov r14d, edx            ; keep the id
1423c1229  mov rcx, [0x1462da330]   ; global
1423c1230  mov rax, [rcx]
1423c1233  mov edx, 0x162
1423c1238  call qword [rax+0x18]    ; virtual call with 0x162
1423c1243  call 0x142033590         ; -> rdi; the scan walks rdi+0x10 .. rdi+0x18
1423c1250  mov ecx, r14d
1423c1253  call 0x14247adc0         ; -> eax = the ordinal
1423c1258  mov rcx, [rdi+0x10]      ; table begin
1423c125c  mov rdx, [rdi+0x18]      ; table end
1423c1263  sar rdx, 3               ; 8-byte entries
1423c1270  cmp word [rcx+0x4], ax   ; entry.ordinal (u16) == ordinal
1423c1274  je  0x1423c1282
1423c1276  inc ebx                  ; linear scan
1423c1278  add rcx, 8
1423c1282  mov [rsp+0x80], ebx      ; matched index, -1 when absent
1423c1289  mov eax, [rcx]           ; entry.value (u32)
```

Lookup entry `[owner+0x10]`-`[owner+0x18]`, 8 B: `+0x00` u32 value, `+0x04` u16 ordinal. Appended binding
`[container+0x08]`-`[container+0x10]`, `0x38` B: `+0x00` u32 **id**, `+0x04` u32 value, `+0x08`…`+0x27` object from
`0x14004E7F0`, `+0x28` matched index (−1), `+0x2C` u8 flag, `+0x30` stack u32. `cmovne ecx, esi` at `0x1423C129B` = a
non-zero `arg3` overrides the value. The id is the storage key (`[r14] = id`), never formatted; the ordinal is a u16 handle.
371 references to `0x1423C1200` (callers `0x14246E5F4`-`0x1426E5F01`). Other globals: `0x1462BC140` (rdx into the grow path
`0x1423C8CF0`).

**`0x1462DA330`** — 999+ references (`mov rcx, qword [rel 0x1462DA330]`, across `0x140B5…`, `0x14283…`, `0x14285…`,
`0x14288…`), a process-wide singleton, **`0x0` in the shipped image** (`data_1462DA330 = 0x0`): `.rdata`
`0x145E55000`-`0x1464D4000`, vsize `0x67F000`, rawsize `0x43F600` → file-backed to `0x146294600`; `0x146294600`-`0x1464D4000`
is a zero-filled tail with no file bytes. Contradiction (§C C17): the header says `MEM_WRITE` (`0x200000C0` = `MEM_WRITE |
INITIALIZED_DATA`), Binary Ninja maps the tail `r--` `unbound_origin` (file-backed `0x145E55000`-`0x146294600` (0x43F600)
`rw-`; tail `0x146294600`-`0x14644D4000` `r--` — end typo for `0x1464D4000`, §C C16). The slot is dereferenced
unconditionally (`mov rcx, [0x1462DA330] / mov rax, [rcx] / call [rax+0x18]`), so it is filled before first use; target
needs a live read. "Get subsystem `0x162`" is an interpretation. `0x142033590`'s head does a u16-keyed lookup (`0x393`) at
`arg1+8` through `0x14209EF50`; its tail was not listed — not established as the table's owner. Static analysis cannot go
further down this path.

### 5.5 What the id means — UNKNOWN

Not a standard 32-bit string hash of the name: 0 matches on 9 pairs (`Invalid`, `Blocked`, `ChangeTabLeft`,
`ChangeTabRight`, `AnyKey`, `CameraReset`, `Quicksave`, `CloseCancel`, `ScreenCaptureTakePhoto`) for CRC-32 (zlib
`0xEDB88320` reflected; bit-wise polynomials `0x04C11DB7`, `0x1EDC6F41`, `0x741B8CD7`, `0x814141AB`, `0x000000AF` × init
`0`/`0xFFFFFFFF` × ref-in × ref-out × xorout `0`/`0xFFFFFFFF`); FNV-1a 32, FNV-1 32, FNV-1a 64 (low, high, folded);
djb2, djb2a, sdbm, BKDR with seeds 31, 33, 37, 39, 41, 131, 1313, 13131, 65599, 16777619; one-at-a-time, PJW, rotate-5
add, MurmurHash3 x86-32 seed 0; encodings UTF-8, upper, lower, UTF-16LE, UTF-16BE; prefixes `Action`, `action`,
`EAction`, `E_`, `Input`, `InputAction`, `rdgs::`, `rdgs::EAction::`, `eAction`, `ACTION_`, none. Treat the id as opaque
and use the table.

### 5.6 Viewer impact

None — no island, terrain, material, water, prop or camera path reads it. `0x5044C610` (Invalid) and `0x58DEC725`
(AnyKey) appearing all over `.text` are binding code, not renderer switches.

### 5.7 Reproduction status

`tools/annore/re/input_actions.py` had two defects (both recorded in the source, §C C14/C15): it disassembled `d[o:o +
0x3000]` (12,288 B) of a 16,491-B function, cutting at `AdvancedDifficultyRemoveCharacter` so the 77 remaining entries
looked like a second table — it now takes `.pdata` bounds and falls back to the `ret`+`int3` rule only where no entry
exists (`0x14247ADC0` has none), printing which; and Capstone prints immediates < 10 in decimal (`mov eax, 1`), so
`startswith("eax, 0x")` dropped ordinals 0-9 — now `int(tok, 0)`. The 299 count does not depend on the parser. The TSV is
still the 222-row prefix with a misleading `resolved` column; regenerate with `python -I tools\annore\re\input_actions.py`
(reads `%TEMP%\opencode\annore\Anno1800.exe`, seeks instead of loading, never touches `.text1`; run alone — the image is
411 MiB and `.text1` 320 MiB of protector payload).

## 6. Loading screen — shipped `LoadingScene` asset and the viewer's splash

Source: `ENGINE-LOADING-SCREEN.md` (2026-11-14). Field values, counts and sizes CONFIRMED from `maindata` (2026-11-14,
`data/config/export/main/asset/assets.xml` 289,292,488 B, `data/config/gui/texts_english.xml` 8,527,337 B); layout, fonts,
progress weights are **viewer rules** (§6.6); painting rule and PHXSC layout NOT FOUND / NOT RECOVERED.

### 6.0 Short answer

| element | where the game keeps it | value |
|---|---|---|
| the asset | `assets.xml` `<ID>LoadingScene</ID>` (GUID 501477, lines 2403933–2404590) | one asset, fields §6.1 |
| paintings | `BackgroundImageFolderMain` / `BackgroundImageFolderDLCs` | 13 (main) + 4 (DLC), 4 mips each |
| tips | `LoadingTips` | 140 tips, ids `14364…` |
| tip rotation | `LoadingTipInterval` | `20000` ms |
| loading message | `DefaultLoadingMessageText` | text `145005` = "Loading..." |
| strings | `data/config/gui/texts_<language>.xml` | by text GUID |
| layout | `data/ui/studio/generated/loadingscene` (PHXSC, 12,630 B) | element names only; positions NOT RECOVERED |

The viewer shows the shipped painting with the shipped brush-stroke bands, a shipped tip on the shipped interval, the
shipped message, and a **measured percentage** of its own load.

### 6.1 The shipped asset (reader `src/IslandEditor.Sequence/LoadingSceneData.cs`)

`<Template>` / `<Name>` / `<ID>` `LoadingScene`; `<GUID>` `501477` (printed); `<BackgroundImageFolderMain>`
`data/ui/2kimages/main/assets16/loadingmoodmain` (drawn); `<BackgroundImageFolderDLCs>`
`data/ui/2kimages/main/assets16/loadingmooddlcs` (counted, not drawn); `<LoadingTipInterval>` `20000`; `<LoadingTips>` 140
`<Item><Texts><Item><Text>NNNNN</Text><RelevantGameMode>Regular</RelevantGameMode>`; `<LoadingMessageTexts>` 1 item
`<Text>0</Text><TextGroup>1446699558</TextGroup>` (unused, §6.4); `<DefaultLoadingMessageText>` `145005`;
`<GamepadActionButtonPrompts>` `8929` / `8930` (cycle previous / next; gamepad only, unused).

### 6.2 The paintings

`loadingmoodmain/*_0.dds`: 13, four mips each (`_0` 1920×1080, `_1` 960×540, `_2` 480×270, `_3` 240×135), BC7_UNorm —
`asset_mood_painting_01, _02, _03, _05, _06, _10, _12, _14` and `bgr_loading_mood01, 02, 03, 04, 05`. DLC folder:
`asset_mood_painting_04`, `_15`, `_16`, `sunken_treasures_final`. `bgr_` is full-bleed 16:9, `asset_mood_painting_` is
letterboxed in the 1920×1080 page (decoded: painting 03 has bars, 14 does not). The selection rule is **NOT FOUND**; the
viewer picks one per run and prints the path.

### 6.3 The tips

140 text ids resolved by `<GUID>` (biographies and tips, e.g. `14364` = "Bente is the young heir to the Jorgensen
Trust…", `17443` = "Residences don't need to be located close to factories…"); some carry `<UnlockRequirement>`.
`<br/>` (`&lt;br/&gt;` in the XML) → newline. 12 shipped `texts_<language>.xml`; the game's language is user state (not in
`maindata`), so the viewer picks by UI culture, prints the choice, English fallback.

### 6.4 The loading message

`145005` → `texts_english.xml:146489–146490` **"Loading..."**; nothing in the viewer types it. `LoadingMessageTexts`
(`Text` 0, `TextGroup` 1446699558) names no state and one island load has no participant list — printed as unread.

### 6.5 The scene document

`data/ui/studio/generated/loadingscene` (12,630 B; `loadingsceneconsole` 11,572 B), magic `PHXSC` (format:
`ANNO1800-21-PHX-UI.md`). 46 ASCII strings name the elements: `LoadingScene, LoadingImage, LoadingAnimation3,
PreloadingImage, LoadingTips_Centre, Text_Loading2, MPPeerLoadingList, Txt_LoadingPlayers, Txt_ParticipantHeadline,
ShowParticipant, brush_stroke_top.png, brush_stroke_bottom.png, bg_gradient_1side.png, bg_morale_gradient_holder.png,
color_white_base.png, ui_mask, Headline_Divider, Constant, Constant_01..Constant_12, FinishedLoadingSound_fx,
fx_Multiplayer_02`. The property stream is not decoded — same conclusion as `docs/anno117/NOTIFICATIONS.md` §7 (Anno 117:
the scene stores no text-layout value). Bands drawn: `data/ui/2kimages/main/assets16/brush_stroke_top_0.dds` 1920×56 BC7
(dark band ≈196, torn white edge) and `brush_stroke_bottom_0.dds` 1920×56 BC7 (≈156, edge ≈1–184).

### 6.6 What the viewer does (viewer rules)

Order: `Program.RunViewer` opens the archives (`ViewerSession.OpenArchives`), starts the loading window, resolves the island
(`ViewerSession.Resolve`), builds terrain/tint/placements/props/waterfalls, then the D3D12 device — the window covers the
island load. Progress (`src/IslandEditor.Viewer/App/LoadProgress.cs`, printed by `LoadProgress.Describe()`):
`index 12%, catalog 16%, island 8%, terrain 30%, tint 8%, scene 6%, props 14%, waterfalls 2%, device 4%`; `Fraction()` gives
measured sub-progress (terrain 11 sub-steps — header, finest level, page grid, mesh pages, coverage, ambient, materials,
height sources, near path, colourise, finish, `src/IslandEditor.Viewer/Terrain/Terrain.cs`; props one unit per prop file,
`PropModels.cs`); on screen `completed share + current share × fraction`. Composition: painting scaled to cover; bands
stretched to width, alpha-blended top/bottom; tip centred on a 165/255 plate at 62 % width; message bottom-left,
percentage bottom-right, bar and stage label below; sizes scale with `height / 1080`; fonts `data/fonts/kelvinch.ttf` and
`data/fonts/roboto-light.ttf` via `PrivateFontCollection` (printed). No flicker: no class background brush and
`WM_ERASEBKGND` returns 1; created hidden, one frame composed into a 32-bit DIB, then `ShowWindow` + `UpdateWindow`; each
paint is one `BitBlt` (gdi32, §C C18); the 120 ms timer invalidates only on change; paint failures log `NOT FOUND
loading screen paint: …`.

### 6.7 Diagnostics

`ISLAND_LOADING_CAPTURE=<path.png>` saves the composed screen once. The log prints the asset and counts, the text document
and why, the painting and the NOT FOUND rule, each band and its size, the fonts, the progress table and the
layout/typeface omission.

### 6.8 Launch flow and the windows it creates

| before | now |
|---|---|
| bare launch went straight to Anno 1800 (or a message box) | the **game picker** (§7) |
| engine-log console window for every interactive run | off by default: `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\` + in-scene panel (F1); `--log-window` restores it |
| splash only after the island was resolved | after the archive index opens |
| island chooser hidden behind the splash; at x=3610 on a 3840-wide screen at 150 % (WPF `CenterScreen`) | `Topmost`, centred with `SetWindowPos` in physical pixels (measured 2026-11-14: 690×960 at 1575,564 in work area 0,0..3840,2088) |
| viewer window shown before its device existed (white client) | created hidden, shown after the device, brought to front |

Full launch: **game picker → loading screen → island chooser → viewer**.

### 6.9 Remaining unknowns

In §O (O5.1–O5.3): painting rule; PHXSC positions/sizes/typefaces; engine load-progress weights; `LoadingMessageTexts`
state; `LoadingAnimation3` texture (no `loadinganimation*` path) — the viewer draws no independent animation.

## 7. Viewer — the launch game picker (viewer code; names Anno 117)

Source: `VIEWER-GAME-PICKER.md` (2026-11-14). **Viewer behaviour, not engine behaviour.** Anno 117 facts are labelled and
their detail lives under `docs/anno117/`. Logo paths and sizes CONFIRMED by decoding both installs (2026-11-14):

```
Anno 1800              C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
Anno 117 - Pax Romana  C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana
```

### 7.0 Short answer

| question | answer |
|---|---|
| which games? | `GameProfiles.All`: Anno 1800 (first; `EngineIni.DefaultPath` relies on that) and Anno 117 |
| install found by | `GameInstallLocator`: per-game env var, saved choice, Steam libraries, Ubisoft Connect records, Epic manifests; each must pass `GameInstall.TryDetect` |
| game identified by | its archives — 1800 `data0.rda`, Anno 117 `provinces_roman.rda` + `provinces_celtic.rda` (`GameInstallEvidence.ConfirmingArchivePatterns`) |
| card | shipped wordmark (decoded from the install), `GameProfile.DisplayName`, install path, Open / Locate… |
| remembered in | `%LOCALAPPDATA%\IslandEditor\game-folder.txt` (written by the picker and File &gt; Open Game Folder) |
| skip | `--game 1800`, `--game 117` or a folder as the first argument |

### 7.1 The shipped wordmarks (`src/IslandEditor.Core/Games/GameBranding.cs`)

Read from the selected install's `maindata`, decoded by the viewer's DDS path (`DdsTexture`, then `GpuTextureDecode` for
BC7; `ANNO1800-05-TEXTURES-DDS-PNG.md` §6): Anno 1800 `data/ui/2kimages/main/assets16/logo_large_nomention_0.dds`
1948×656 (silver "ANNO 1800", no publisher mention), fallbacks in order `logo_large_bigshine_0.dds`,
`logo_large_blur_shine_0.dds`, `logo_large_mention_0.dds`; Anno 117
`data/ui/4k/base/features/mainmenu/logo_anno117paxromana_880x328_0.dds` 1792×704 (bronze "ANNO 117: PAX ROMANA"), fallback
`data/ui/2kimages/main/assets/logo/logo_anno117paxromana_880x328_0.dds`. A missing page is NOT FOUND (`NOT FOUND  branding
<game>: none of the N shipped logo page(s) ...`) and the card shows the name only. Indices are read on a worker thread.

### 7.2 Names

Card title = `GameProfile.DisplayName` (`Anno 1800`, `Anno 117 - Pax Romana`); nothing typed into the picker.

### 7.3 Detection

`GameInstallLocator.Installed()` (in `GameProfiles.All` order): `ANNO1800_DIR` / `ANNO117_DIR`; `game-folder.txt`; Steam
(`SteamLibraryGames`), Ubisoft Connect, Epic. Accepted only when `GameInstall.TryDetect` sees the confirming archives
**and** no other game's executable is in the folder ("this folder contains several games"). `--list-games`:

```
games  2 in this build, 2 installed on this machine
  Anno 1800                  ...\Anno 1800\maindata  executable ...\Anno 1800\Bin\Win64\Anno1800.exe
  Anno 117 - Pax Romana      ...\Anno 117 - Pax Romana\maindata  executable ...\Anno 117 - Pax Romana\Bin\Win64\Anno117.exe
```

### 7.4 The card actions

**Open** (click, or `1`/`2` + `Enter`) remembers the root and launches the viewer for that game; **Locate…** validates with
`GameInstallLocator.IsInstallOf(folder, profile)` (the Anno 117 card refuses an Anno 1800 folder) and reads the wordmark
at once; **Esc** cancels (exit 0).

### 7.5 CLI

```
IslandViewer                                   # bare launch: the game picker
IslandViewer --list-games                      # what is installed, no window
IslandViewer --game 117                        # skip the picker
IslandViewer --game 1800 moderate_l_01         # skip the picker, open one island
IslandViewer "D:\Games\Anno 117 - Pax Romana"  # a folder still works as the first argument
```

`--game` accepts `1800`, `117`, `anno1800`, `anno117`, `pax-romana`; a named game not installed is an error (`NOT FOUND
--game 117: no Anno 117 - Pax Romana install was found...`), never a silent fallback.

### 7.6 Where the picker sits

`bare launch → game picker → viewer for the chosen game → loading screen (§6) → island chooser (that game's .a7minfo index)
→ terrain / tint / placements / props / waterfalls → D3D12 device, viewer window shown`.

### 7.7 Limits

An install no launcher or env var records needs Locate; logos drawn at shipped aspect, not the main-menu layout (a scene
document, `docs/anno117/NOTIFICATIONS.md` §7); Anno 117 opens with its profiles and readers but the **renderer is the Anno
1800 forward path** — `RenderOmission game.renderer117` on every 117 island (`docs/anno117/16-PORT-ENGINE.md` §6.10).

## C. Corrections

Older claim → newer claim, with the evidence that decided it. Body sections carry the newer claim. (§ pointers updated
to the condensed layout.)

| # | older claim | newer claim (in the body) | evidence that decided | dates |
|---|---|---|---|---|
| C1 | Camera: the viewer's image is mirrored relative to the game; switching the viewer to left-handed "did not reproduce the game's layout", read as a refutation of the handedness hypothesis | The engine is LH end to end; switching to LH *did* remove the mirror (expected), and the remaining layout difference is azimuth/elevation/FOV, now partly from `camera.xml` (§1.0, §1.6) | `0x141fb18e0` uses `target − eye`; projection `0x141c6d67f` writes `M34 = +1.0`; `camera.xml:25` default preset | earlier rev → 2026-11-07 |
| C2 | Viewer camera numbers typed in (elevation 0.45 rad = 25.8°, a viewer FOV, viewer zoom limits) | Elevation, FOV, distance and zoom range read from `data/config/game/camera.xml` (§1.5, §1.7); only the azimuth is not shipped (`RenderOmission`) | `0x140b502e0` reads `Height`/`Pitch`/`Fov`; no yaw key in the 71-line file | earlier rev → 2026-11-07 |
| C3 | `terrain.fxh:574-576` comment: an "infinite z-plane" projection | The projection is the finite `far/(far−near)` formula; `far` = 1000 (ctor) overwritten by the tier `ViewDistance`; with `far → ∞` it degenerates to the infinite form, `M34 = +1` either way (§1.2) | `141c7a126 MOV ECX,[RAX+0x90]; 141c7a12c MOV [RSI+0x13c],ECX` | 2026-11-07 |
| C4 | **Unresolved inside the source** — `camera.xml` quoted as `<Preset ID="-1..14">`, `MaxZoomPreset="14"` (`camera.xml:33-45`, §1.5) | §1.7 says the viewer applies the zoom range `-1..20` → `Height 10..275`, `Fov 0.675 .. 0.46` | Not decided by either passage; both kept in the body; re-read the shipped file (see §O O1.6) | 2026-11-07, both in the same source |
| C5 | Sequences: searching for `camera_sequences.bin` "produced nothing", implying no shipped camera sequences | All 8 `.bin` copies are tombstones (`Flags & 8`); the shipped format is `.a6cam` (FileDB v1), one live file, `meta_background_camera.a6cam`, 6,764 B (§2.1) | `RdaFileSystem` reports `NOT FOUND` on the tombstones; FileDB v1 decode | 2026-11-06 |
| C6 | Window first pass: `CDevice3D12` vtable base `0x1451f3b68`, so `Reset` is slot 5 / offset `0x28` | Base is `0x1451f3b70`; `IsCurrent()` is `0x18`, `Reset` is `0x20` (slot 4); `0x28` is the CFG guard stub `0x14004ee00` (§4.4) | `141d44602: LEA RAX,[0x1451f3b70]` / `141d44609: MOV [RCX],RAX` (dtor); `141c40c41: CALL [RAX+0x20]` in `FUN_141c40b60` | first pass → second pass, 2026-11-07 |
| C7 | Window first pass: DXGI format table at `0x1451f5920` decoded with wrong values for indices 1, 2, 3, 5 (55/45/20/88 read as other formats); shipped index unknown | Table is the `EFormat` → `DXGI_FORMAT` enum (`dxgiformat.h` values: 55 `D16_UNORM`, 45 `D24_UNORM_S8_UINT`, 20 `D32_FLOAT_S8X24_UINT`, 88 `B8G8R8X8_UNORM`); shipped colour index is 6 = `R8G8B8A8_UNORM` (28), depth index 3 (§4.1) | `141cd0daa: MOV dword ptr [RCX+0x10],0x6`, `141cd0db1: MOV dword ptr [RCX+0x14],0x3`; only writer in the device range | first pass → second pass |
| C8 | Window first pass: "Who calls `CDevice3D12::Reset`" UNKNOWN | `BeginFrame 0x141c40ce0` → `TestDevice 0x141c40930` → `FUN_141c40b60` → `device->vtable[0x20]` (§4.4) | `141c40d17`, `141c40952`, `141c40c41` | first pass → second pass |
| C9 | Window first pass: the `Present` call site searched by an unaligned byte scan, "2,501 hits of `CALL [reg+0x40]`" | The Present wrapper is `FUN_141d453d0`, `CDevice3D12` slot 6 (`+0x30`): `Present` is loaded into R9 first; `CALL [reg+0x40]` in this image is `IDXGIFactory::MakeWindowAssociation` (§4.3) | `141d4541e: MOV R9,[RAX+0x40]`, `141d45429: MOV EDX,[[0x1462bc5e8]+0x70]`, `141d453fc: XOR R8D,R8D`, `141d4542c: CALL R9` | first pass → §11.5 |
| C10 | Window old §19.8: "Unchanged from §17: the `Present` call site … still not established" | Resolved — the §17 table and §11.5 of the same source name `FUN_141d453d0`. §19.8's list is stale on that one item; the other three items stay open (§O) | §4.3 instruction block | inside the same source |
| C11 | Window old §6 wording: the pump's first test `+0xa8` read as "no window" / "we have a window" | `+0xa8` = **adopted external window** (host owns the message loop), written only by `SetOutputWindow` at `141d0d681`; pump returns 0 in that case (§3.6) | writer scan: `141d0d681` and an unrelated `1400fbaf9`; `ghidra.ps1 xref 141d0d630` = 2 data refs, 0 calls | first pass → second pass |
| C12 | Window first pass: `+0x08` = "a copy of the main HWND" | `+0x08` = the current **size source** — the main HWND, or the 128×128 helper when the client rect is degenerate; `+0x8 == +0x18` is the "no real window" sentinel (§3.2, §3.3) | `14f931474` / `14f93148d` stores; `141d4650b: CMP [RCX+0x8],RAX` | first pass → second pass |
| C13 | Window: "`wParam == 0x3e9757` meaning" UNKNOWN | It is the app's own forced-close `WM_CLOSE` wParam from `game_init` (§3.7) | `1400df087: MOV R8D,0x3e9757` / `1400df091: CALL SendMessageA` | first pass → second pass |
| C14 | Input actions: "222/222, ordinals 0…220 contiguous" — the full table | Withdrawn: the table has **299** entries; the 222 rows were a prefix cut by a `0x3000`-byte window on a 16,491-byte function; the checked-in TSV is still that prefix (§5.2, §5.4, §5.7) | 299 `call 0x140051040` + 598 `call 0x14004f460` inside `0x144257690`–`0x14425B6FA` (`.pdata`) | 2026-11-08 |
| C15 | Input actions extractor: ordinals 0–9 missing | Capstone prints immediates < 10 in decimal; `startswith("eax, 0x")` dropped them; parse with `int(tok, 0)` (§5.7) | tool defect, recorded in the source | 2026-11-08 |
| C16 | Input actions §4.4 segment table prints the zero-fill tail end as `0x14644D4000` | Typo for `0x1464D4000` — the `.rdata` end the same paragraph states (`0x145E55000` + vsize `0x67F000`); the body keeps the source text verbatim | arithmetic in the same paragraph | merge note, 2026-11-27 |
| C17 | Input actions: `.rdata` tail `MEM_WRITE` (header `0x200000C0`) vs Binary Ninja `r--` / `unbound_origin` | **Not resolved** — one of the two descriptions is wrong; needs a live read (§5.4, §O O4.3) | — | 2026-11-08 |
| C18 | Loading screen (viewer): splash painted text straight onto the window DC (flicker); `BitBlt` imported from `user32.dll` (threw inside `WM_PAINT`, frozen black window) | Hidden window, compose into a 32-bit DIB, one `BitBlt` from `gdi32.dll`, `WM_ERASEBKGND` returns 1 (§6.6) | viewer code change | 2026-11-14 |
| C19 | Viewer launch flow: bare launch went straight to Anno 1800; console window always allocated; splash only after resolve; chooser off-screen at x=3610 at 150 % | Game picker first; console off by default (`--log-window`); splash after the archive index; chooser `Topmost`, centred in physical pixels (§6.8, §7) | measured 2026-11-14: 690×960 at 1575,564 in work area 0,0..3840,2088 | 2026-11-14 |

Count: 19 rows (17 decided, 2 recorded as unresolved: C4, C17).

## O. Open

| id | item | status | what was tried / what would settle it |
|---|---|---|---|
| O1.1 | Yaw sign of the engine's orbit camera | UNKNOWN | `MouseRotSpeed` reached only through a struct pointer (`0x140b502e0` loads it into settings `+0x24`); `camera.rotateLeft()` / `camera.rotateRight()` (`0x14030cf20`) share a handler. Settle: decompile the `CCameraControlFree` update of `state+0x30..0x38` — no log string (`strings` scan: 0 `rd3d::` camera classes); reach it from the state's consumers (`0x1413e4fd0` → `0x1413e57d0` is the preset path, already read) |
| O1.2 | `Pitch` from the horizon (50.1°) or from the vertical (39.9°) | OPEN (horizon INFERRED from the Min/Max range) | the same update, or the clamp of `preset+0x2c` / `+0x28` |
| O1.3 | Writer of `cTrnIslandMatrix0/1` (cbTerrainRenderParams `+32`/`+48`; `(rotA,rotB,transX)` / `(rotC,rotD,transZ)`, `constants_terrain.fxh:34-35`); determinant +1 is INFERRED | NOT FOUND | CPU builder not located; viewer ignores the island rotation (`Terrain.cs:831` uses `nugget.Position`) — a placed rotation would rotate, not mirror. Settle: find the writer and whether it is built from one angle |
| O1.4 | Last hop `camera+0x2d0` → `cbCamera.cMtxViewProj` | INFERRED by elimination | bind record in `0x141d327f0` (`*(longlong *)(lVar14 + 0x2d0)`); member from `constants.fxh:212-236` layout (`cMtxViewProj` at `constants.fxh:226`) |
| O1.5 | Consumers of `MinFromHeight` (5.0) / `MinTerrainDistance` (2.0); writer of projection flag bit2 (ortho) | NOT FOUND / not searched | (§1.2, §1.7) |
| O1.6 | Zoom preset range: `MaxZoomPreset` 14 vs the viewer's `-1..20` | OPEN — contradiction inside the source (§C C4) | re-read `camera.xml` `<Settings>` and count `<Preset>` rows |
| O1.7 | Eye elevation mapping of `Height` and the focus field in `0x1413e57d0` | OPEN — viewer uses `Height / cos(Pitch)` and prints `RenderOmission camera pitch sign` | (§1.5, §1.7) |
| O2.1 | `.a6cam` channel order (`AllKeyframes` children are anonymous tag id 1) | NOT FOUND | value ranges suggest 3 position + 3 rotation (INFERRED); needs the exe reader (§2.1) |
| O3.1 | Whether `+0x51` is ever set back to 1 | UNKNOWN | named corpus has only the `= 0` write in `CDevice3D::Reset` (`141cd0f74`) |
| O3.2 | The IID at `DAT_1451f38a8` (`QueryInterface` in `CreateDevice`, result at `device+0xb8`) | UNKNOWN | GUID not decoded; `device+0xb0` is `IDXGIFactory2` (slot `0x78` = `CreateSwapChainForHwnd`) |
| O3.3 | The object at `device+0x80` | UNKNOWN | Reset calls `[device+0x80]->vtable[0x30]` before and `->vtable[0x28]` after the rebuild (`141d44f36` / `141d453a7`); class not named |
| O3.4 | `FUN_1423b7850` case `msg == 0x51` (calls `vtable[0x48]` and `FUN_1423b7be0`) | UNKNOWN | not a documented `WM_*` message; only the call sequence is known |
| O3.5 | Back-buffer count at `device+0x70` in the Present wrapper | INFERRED: 2 | (§4.3) |
| O4.1 | How the 32-bit action id is derived | UNKNOWN | 0 matches on 9 pairs for every hash family in §5.5 |
| O4.2 | The rest of the ladder id → ordinal pairs; top of the ordinal space (≥ 296) and contiguity | OPEN | 17 tail pairs read (§5.4) |
| O4.3 | Target of the singleton `0x1462DA330`; `.rdata` tail protection | OPEN — needs a live read | slot is 0 in the file (§5.4) |
| O4.4 | What `0x142033590` returns; the 787 BN variable references to the ladder | OPEN | head only read (§5.4) |
| O4.5 | Regenerate `engine-input-actions.tsv` to 299 rows | OPEN (tool fixed, table not regenerated) | `python -I tools\annore\re\input_actions.py` (§5.7) |
| O5.1 | Painting selection rule (and DLC paintings for DLC sessions) | NOT FOUND | (§6.2) |
| O5.2 | PHXSC element positions, sizes, typefaces | NOT RECOVERED | property stream not decoded (§6.5) |
| O5.3 | Engine's own load-progress weights; `LoadingMessageTexts` state binding; `LoadingAnimation3` texture | NOT FOUND | no `loadinganimation*` path in `maindata` (§6.9) |
| O6.1 | Installs no launcher records (picker) | viewer limit | user must Locate (§7.7) |

## N. Not carried

Tokens the coverage gate flags that are deliberately not repeated as facts, each with a reason.

| token(s) | reason |
|---|---|
| `camera+0x28` `eye−target` `(flags&0x10002)==0x10002` `BufferCount=2` `cbClsExtra` `cbWndExtra` `DAT_1462bc5e0->vtable[0x20]()` `dwFlags=0` `DXGI_SWAP_CHAIN_DESC1.Flags` `flags/showCmd/ptMin/ptMax/rcNormal` `GetMessageA/W` `GetTickCount()` `hMenu` `hWndParent` `IDXGISwapChain::SetFullscreenState(TRUE)` `lpClassName` `lpszClassName` `lpszMenuName` `lpWindowName` `nCmdShow` `rd3d::COutputWindow::UpdateRenderSize` `SetProcessDpiAwareness*` `SetThreadExecutionState(ES_DISPLAY_REQUIRED)` `size[0]=width` `size[1]=height` `size[2]=mode` `WM_KEY*` `WM_LBUTTONUP` `WM_MBUTTONUP` `WM_RBUTTONUP` `WNDCLASSEXW` `wParam==0` `WS_*` `[obj+0x18]` `append(to_string(id))` `data/ui/2kimages/main/assets16/brush_stroke_bottom_0.dds` `data/ui/studio/generated/loadingsceneconsole` | spelling variants (field names of `WNDCLASSEXW` / `CreateWindowExW` args, message names, call spellings, paths) whose fact is carried under a shorter spelling in §3–§6 (e.g. the `WNDCLASSEX` field list in §3.3/§3.4, button-up messages in the §3.7 table, `size[0..2]` in §3.12, `brush_stroke_bottom_0.dds` / `loadingsceneconsole` in §6.5) |
| `docs/anno1800/engine/VIEWER-GAME-PICKER.md`, `docs/anno1800/engine/ENGINE-LOADING-SCREEN.md` | cross-links between two superseded sources; they now point to §7 / §6 of this document |
| 5,121 (log-string names in `ghproj_anim`) | project-state detail of the window source's intro; tooling fact owned by `ANNO1800-20-EXE-MAP-TOOLING.md` |
| 0.25 s (corpus grep time, window second-pass intro) | tooling timing, no engine fact |
| 2,501 (`CALL [reg+0x40]` hits) | wrong search method, corrected in §C C9 |
| `[device+0x80]->vtable[0x30]`, `DAT_1451f38a8`, `device->vtable[0x20]`, `WM_*` | carried in §O (O3.2–O3.4) and §C C8 — listed here because the gate matches the exact backtick spelling of the old §17/§19.8 rows |

## Z. Proposed ledger rows

Rows `audit/ANNO1800-GAP-LEDGER.md` does not have yet. Owner: DS = readers/data/tools/docs agent, VW = viewer.

| item | state | evidence | owner |
|---|---|---|---|
| Camera view/projection LH, depth `[0,1]`, Y-up | have (viewer ported) | `0x141fb18e0`, `0x141c6d430`, `Camera.cs:216-239` | VW |
| `camera.xml` preset → camera (Height/Pitch/Fov, zoom presets) | have (viewer), mapping of `Height`/pitch sign INFERRED | `0x140b502e0`, `0x1413e57d0` | VW |
| Default camera azimuth | NOT FOUND forever in data (runtime state) — needs a session camera state | §1.5 | VW |
| Island transform `cTrnIslandMatrix0/1` writer | missing | §O O1.3 | DS |
| `MaxZoomPreset` 14 vs `-1..20` check | missing | §C C4 | DS |
| `.a6cam` channel order | missing (NOT FOUND) | §2.1 | DS |
| Swapchain parity: `R8G8B8A8_UNORM`, FLIP_DISCARD ×2, no MSAA, `Present(settings+0x70, 0)` | check viewer | §4, §3.14 | VW |
| Hidden `"Invisible"` size-source window, `WM_GETMINMAXINFO` 640×480, DPI-unaware | check viewer | §3.3, §3.7, §3.11 | VW |
| Input-action TSV at 299 rows | missing (prefix only) | §5.7 | DS |
| Loading screen painting rule / PHXSC layout | missing (NOT FOUND / NOT RECOVERED) | §6.9 | DS |
