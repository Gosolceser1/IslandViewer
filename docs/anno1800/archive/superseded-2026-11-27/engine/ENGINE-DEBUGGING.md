# Engine debugging, logging and failure highlighting

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Everything here comes from one of two sources: the shipped/engine-written `engine.ini`, or a
decompiled address in `Anno1800.exe`. Anything not found is marked **NOT FOUND** or **UNKNOWN** —
nothing is filled in from plausibility.

---

## 1. `engine.ini` — the engine's own debug switches

File: `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini` (4,699 B, engine-written).

The whole `Debugging` block, verbatim:

```json
"Debugging": {
    "EnableFailureHighlighting": false,
    "FailureConfigFileName": "data/graphics/effects/failure/failure_config.cfg",
    "FailureTextureFileName": "data/graphics/effects/failure/failure_texture.png",
    "EnableTestDataHighlighting": false,
    "TestDataTextureFileName": "data/graphics/effects/failure/test_data_texture.png",
    "TestDataConfigFileName": "data/graphics/effects/failure/test_data_config.cfg",
    "TestDataConfigColor": 4278255615,
    "EnableFindHardcodedStringMode": false,
    "GetTextsFromToolOne": false,
    "DebugInfoServerPort": 1800,
    "DebugInfoServerName": "Anno 7",
    "PauseCallInThreadDuringLoading": true,
    "DisableInputWhenClientIsNotFocused": false
}
```

Two blocks that matter for the viewer's window/capture work, also verbatim:

```json
"Window": {
    "ScreenXSize": 3840, "ScreenYSize": 2160, "RefreshRate": 0,
    "FullscreenType": 2, "NoWindowFrame": false, "Resizeable": true, "Gamma": 1.0
},
"Capture": {
    "Autostart": false, "FixedFPS": 30, "Prefix": "Frame_",
    "Format": "bmp", "VideoCompression": 100, "ScreenshotFormat": "jpg"
}
```

`TestDataConfigColor` `4278255615` = `0xFF00FFFF` — packed `0xAARRGGBB`, opaque cyan.

### What each switch means

| key | meaning | engine reader |
|---|---|---|
| `EnableFailureHighlighting` | draw the shipped failure object where an asset failed to load | **UNKNOWN** — not yet located in the exe |
| `EnableTestDataHighlighting` | tint test/unbaked data with `TestDataConfigColor` | **UNKNOWN** |
| `EnableFindHardcodedStringMode` | find-hardcoded-string mode | **UNKNOWN** |
| `DebugInfoServerPort` / `Name` | live debug-info server (`1800`, `"Anno 7"`) | **UNKNOWN** — no `DebugInfoServer` string found in the exe yet |
| `PauseCallInThreadDuringLoading` | pause the loading thread | **UNKNOWN** |
| `DisableInputWhenClientIsNotFocused` | drop input on focus loss | relates to the `WM_ACTIVATE` path in `docs/anno1800/engine/ENGINE-WINDOW.md` |

The strings above are the *only* evidence for these readers. Do not implement them as if the
behaviour were known.

---

## 2. Failure highlighting — the assets are shipped

`data/graphics/effects/failure/` exists in `maindata\file.db` (verified by
`tools\FileDbDiff\filedb_path_lookup.py --grep effects/failure`, 1,048,916 records walked):

```
failure_config.bfg / .cfg / .ifo
failure_mesh.rdm
failure_texture_0.dds … failure_texture_4.dds
test_data_config.bfg / .cfg / .ifo
test_data_mesh.rdm
test_data_texture_0.dds … test_data_texture_4.dds
```

Note the ini names `failure_texture.png` but the shipped data is `failure_texture_0..4.dds`
(five slices — a texture array or mip chain; **UNKNOWN** which, not yet proven from bytes).

### `failure_config.cfg` (read with `RdaConsole read`)

It is an ordinary `.cfg` object config, i.e. the failure marker is a real renderable object:

```
ConfigType          MAIN
RenderPropertyFlags 131968
Center / MeshCenter (0, 0.75, 0)
Extent / MeshExtent 0.75 each  -> a 1.5 x 1.5 x 1.5 box
Radius / MeshRadius 1.299038   (= 0.75 * sqrt(3), the box's circumradius)
Mass 1.0  Drag 1.0
Models > Materials:
  ShaderID            8
  VertexFormat        P4h_N4b_G4b_B4b_T2h
  DIFFUSE_ENABLED     1
  cModelDiffTex       data/graphics/effects/failure/failure_texture.png
  cDiffuseColor       1,1,1
  cGlossinessFactor   0.5
  cAlphaRef           0.5
  cOpacity            1.0
  SCAO_ENABLED        1
  cUseLocalEnvironmentBox 1   cEnvironmentBoundingBox.w 4.0
  NORMAL_ENABLED 0   METALLIC_TEX_ENABLED 0   cMetallic 0   cAmbientOcclusion 1
```

So the engine's "missing asset" visual is: **the shipped `failure_mesh.rdm` box, textured with
`failure_texture`, alpha-tested at `cAlphaRef 0.5`**. Nothing needs to be invented to reproduce it.

`test_data_config.cfg` mirrors it with `test_data_mesh.rdm` / `test_data_texture.png`.

---

## 3. Logging — `rdsdk::CLogger`

| item | address | evidence |
|---|---|---|
| constructor | `0x14006c010` | `FUN_1443f16a0(..., "CLogger")`, `L"Logs"`, `L"LOGFILE"` |
| vtable | `0x14504e700` | slot 0 = `0x14006c2c0` (destructor), slot 3 = `0x14006c410` (flag setter) |
| **line formatter** | `0x14006c490` | reads the severity table 4x, calls `"%H:%M:%S"` |
| `TraceLastError` | `0x14006d710` | string `rdsdk::CLogger::TraceLastError` |

### Line format (proven literals)

```
0x14504e2c8  "[{}][{}][{}] {}: {}"    length 0x13 = 19   <- the file line
0x14504e2e0  "[{}][{}][{}] {}"        length 0x0f = 15   <- no-source variant, +0xb0 < 0
0x144f4b08  "%H:%M:%S"                                   <- time field (in FUN_14006c490)
```

**Dump trap:** `0x14504e2c8` and `0x14504e2e0` overlap if you start reading at `0x14504e2d0`.
From there the 19-byte literal looks like an 11-byte `"[{}] {}: {}"`, which is not a separate
string. Always dump from `0x14504e2c0` or earlier.

In `FUN_14006c490` the format object is `puStack_238 = &DAT_14504e2e0` with `uStack_230 = 0xf` on the
`+0xb0 < 0` path; the normal path uses the 19-byte literal, so the file line is literally
`[time][threadId][level] <source>: <message>` where `source` is `module::Class::Method`
(`logger+0xa0`) and `message` is the caller's text. The engine appends no newline of its own —
the message carries it.

### Severity ladder (8 levels, right-aligned in 9 characters)

Pointer table `0x145e64870`, stride 8; strings:

| index | string | address | field width |
|---|---|---|---|
| 0 | `EMERGENCY` | `0x14504e208` | 9 |
| 1 | `    ALERT` | `0x14504e218` | 9 |
| 2 | ` CRITICAL` | `0x14504e228` | 9 |
| 3 | `    ERROR` | `0x14504e238` | 9 |
| 4 | `  WARNING` | `0x14504e248` | 9 |
| 5 | `   NOTICE` | `0x14504e258` | 9 |
| 6 | `     INFO` | `0x14504e268` | 9 |
| 7 | `    DEBUG` | `0x14504e278` | 9 |

Selected by `(&PTR_s_EMERGENCY_145e64870)[*(int *)(logger + 0x98)]`.

**Level field width is 9, not 8.** A `.{8}` pattern silently matches nothing — that mistake cost
one debugging round; every level string above is exactly 9 characters including the leading spaces.

### Gate

```c
if (*(int *)(logger + 0x94) < *(int *)(logger + 0x98))   // 0x14006c4f0
```

`+0x94` = configured value, `+0x98` = message level index. Both index the same table. The initialiser
`0x1400e20d0` sets `+0x94 = 6`, i.e. **INFO**, so INFO and DEBUG pass the gate even though no shipped
code logs at those levels (the engine's own files contain only NOTICE and ERROR). The viewer uses
`Threshold = Info` for the same reason.

### Sinks and file naming

| item | address / value |
|---|---|
| `console:` | `0x144f45868` |
| `file:` | `0x144f45870` |
| ctor default folder | `L"Logs"` (`0x14504e290`) — pre-init only |
| config key | `"LOGFILE"` @ `0x14504e2a8` |
| **real folder** | `<Documents>\Anno 1800\log` |
| **real name** | `Anno1800_LOGFILE_<machine>_<yyyy-MM-dd-HH-mm-ss>.log` |

The engine's "console" sink is `OutputDebugStringA` (sink flag `0x2` at `logger+0x40`); stdout is
off by default. Live flag word `0x47`/`0x67` = file + OutputDebugStringA + no-flush + listener.

**Not CLogger:** `_%4d-%02d-%02d.log` (`0x144f45888`), `_%4d-%02d-%02d_%02dh-%02dm-%02ds-%04dms.log`
(`0x144f458a0`) and `-%07d.log` (`0x144f458d0`) belong to the **rdnet Storm logger** table at
`0x1447a0b60`, which also owns the `file:` / `console:` / `socket:` sink names. They are not the
`CLogger` file name — do not use them for this sink.

Likewise `data/console` is a **data mount path** (one of 23 content roots built by `0x142046a60`),
not console output.

### Channels

The strings immediately after the vtable are the log channels, not function pointers:
`Storm`, `Phoenix::Databinding`, `Phoenix::String`, `Phoenix::Rendering`, `Phoenix::Effect`,
`Phoenix::Widget`, `Phoenix::Animation`, `Phoenix::Graffiti`, `Phoenix::Scene`, `Phoenix::Tools`,
`Phoenix::Event`, `Phoenix::Profile`, `Phoenix::Pool`, `Phoenix::PoolManagement`, `Phoenix::Nest`,
`Phoenix::Atom`, `Phoenix::Libtess`.

### Real observed line (210-line session, 2026-11-03 18:30)

```
[18:30:27][18368][   NOTICE] rdgc::CGameClient::Run: BuildString: Developer build - for internal use only! ...
[18:30:31][18368][   NOTICE] rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution
[18:30:31][18368][   NOTICE] rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0 for adapter 'NVIDIA GeForce RTX 4090'
```

Level histogram of that file: NOTICE 191, ERROR 19. Modules: `rd3d` 164, `rdsdk` 15, `rdui` 15,
`rdgs` 11, `rdto` 3, `rdgc` 1, `rdnet` 1.

---

## 4. Reading the ini from code

`src\IslandEditor.Core\Games\EngineIni.cs` parses the file with `System.Text.Json` and exposes every
key above as a nullable property — absent means **NOT FOUND**, never a plausible default. Verify with:

```
SequenceCore.exe --engine-ini [path]
```

Output on this machine (default path is `Documents\Anno 1800\config\engine.ini`):

```
source ...\Documents\Anno 1800\config\engine.ini
ini      RenderEngine.QualitySetting = UltraHigh
ini      Window.ScreenXSize = 3840
ini      Window.ScreenYSize = 2160
ini      Window.FullscreenType = 2
ini      Window.NoWindowFrame = false
ini      Window.Resizeable = true
ini      Window.Gamma = 1
ini      Debugging.EnableFailureHighlighting = false
ini      Debugging.TestDataConfigColor = 0xFF00FFFF
ini      Debugging.DebugInfoServerPort = 1800
ini      Debugging.DebugInfoServerName = Anno 7
```

`TestDataConfigColor` is `4278255615`, which overflows `int`; it is read as `long` and printed as
`0xAARRGGBB`.

## 5. What the viewer does now

`src\IslandEditor.Viewer\Logging\DebugLog.cs`:

- all 8 severities with the exact 9-character strings above;
- line format `[HH:MM:SS][threadId][   LEVEL] module::Class::Method: message` — the 19-byte
  `"[{}][{}][{}] {}: {}"` literal at `0x14504e2c8`;
- console sink (`OutputDebugStringA`) + file sink at `%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<machine>_<stamp>.log`;
- `Threshold` gate, default `Info` (matching the engine initialiser `0x1400e20d0`);
- module/class attribution from the message prefix, using **viewer-owned** classes
  (`rd3d::CIslandViewer::Load/Render/Configure/CreateDevice/CreateShaders/LoadTexture/Capture/Input`).
  The engine module names are real; the class is ours. Attributing our terrain loader to
  `rd3d::CSession` would claim lines that class never emitted.

### Not implemented (reported, not hidden)

- **Test-data highlighting**: `EnableTestDataHighlighting`, `test_data_config.cfg`, `test_data_mesh.rdm`
  and `test_data_texture_*` are shipped and `TestDataConfigColor` parses as `0xFF00FFFF`, but nothing
  draws it.
- `DebugInfoServer` (`:1800`, `"Anno 7"`): **NOT FOUND** in the exe.
- `EnableFindHardcodedStringMode`, `GetTextsFromToolOne`, `PauseCallInThreadDuringLoading`: no
  reader located.
- Engine `Capture` block: the viewer's `--screenshot` is viewer-only and does not use
  `Prefix`/`Format`/`ScreenshotFormat`.

### Failure highlighting — implemented as a viewer debug mode

`src\IslandEditor.Viewer\Rendering\FailureMarkers.cs` renders the shipped failure object at assets the loader
already reports as missing. Enabled with `--failure-markers` or **F4**, default **off** to mirror
`"EnableFailureHighlighting": false`.

What is used, all shipped:

| input | source |
|---|---|
| `failure_config.cfg` | `Debugging/FailureConfigFileName` in engine.ini |
| `failure_mesh.rdm` | the cfg's `<FileName>` — 24 verts / 12 tris, `P4h_N4b_G4b_B4b_T2h` |
| `failure_texture_0.dds` | the cfg's `<cModelDiffTex>` names `.png` (not shipped) → the same `<stem>_0.dds` rule the prop loader uses |
| `MeshCenter (0,0.75,0)`, `MeshExtent 0.75`, `MeshRadius 1.299038` | cfg, cross-checked against the `.rdm` bounds (a mismatch prints `NOT FOUND`) |
| `cDiffuseColor (1,1,1)`, `cAlphaRef 0.5` | cfg → prop PS cutout |

`PropDescriptor` cannot read the cfg directly: the cfg closes containers with a **named** tag
(`</Config>`) where `.prp` uses a bare `</>`, and it has no `<MeshFileName>`. `FailureMarkers.cs`
therefore reuses the tokeniser with its own document-order leaf lookup; `PropDescriptor.cs` is
untouched.

Verified on `colony01_m_09`, the only island in the 301-island corpus whose prop loader reports a
missing asset: exactly **4 pixels** change (`x 715-719, y 573-575`, magenta `(204,1,231)`), the
console prints `failure  drew 1 marker(s) of 1`, and a same-binary control run with the flag off is
pixel-identical. On a clean island the flag draws nothing.

The one omission printed while the mode is active:

> `RenderOmission  failure markers: the shipped failure_config.cfg, failure_mesh.rdm and failure_texture_0.dds are used verbatim, but the engine's trigger semantics for EnableFailureHighlighting are UNKNOWN ... so this is a viewer-driven debug mode, not a claim about engine behaviour`

Still **UNKNOWN**: which pass renders `ShaderID 8`; which of `failure_texture_0..4.dds` the engine
binds; the transform the engine uses for the marker.
