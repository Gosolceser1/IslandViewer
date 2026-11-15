# Engine sequence: how Anno 1800 loads a session and its islands

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Evidence base: static analysis of `Anno1800.exe` (image base `0x140000000`) in the
private Ghidra project `…\Temp\opencode\annore\ghproj_isl`, plus the shipped game
log quoted in the task. The game folder was opened read-only; nothing was written
to it.

All addresses are **virtual addresses in the mapped image** (`0x140xxxxxx`), not
file offsets.

---

## 0. Why the addresses below had to be recovered by hand

A plain xref pass (`ghidra.ps1 xref`) returns **no reference** for every string in this chain:

```
== Starting island loading          (not found as UTF-16)
== rd3d.data        STR 1450763e0   (no xref)
== .a7minfo         STR 145150d28   (no xref)
== .a7m             STR 145150d18   (no xref)
== .tmc             STR 145201d50   (no xref)
== .ctt             STR 1452018d8   (no xref)
== CSessionLoaderJob STR 1450c5f4e  (no xref)
```

Two independent reasons:

1. the **log format strings** are ASCII, not UTF-16 — a UTF-16LE string search misses
   them entirely;
2. the UTF-16 **file-extension literals** (`rd3d.data`, `.a7m`, `.a7minfo`, `.tmc`,
   `.ctt`) do live in `.xtext` at `0x144ec9000..0x145e54fff`, but the whole
   `rd3d`/`rdgs` code region (`0x14072xxxx`, `0x141cxxxx`, `0x141dbxxx`,
   `0x14f9xxxx`) contains **1-byte placeholder functions**: the auto-analysis
   created the function *starts* but never disassembled the bodies, so no
   references were ever recorded.

Everything below was therefore found by scanning the raw bytes for RIP-relative
operands (`48/4C/8D|8B|89 … mod=00 rm=101`) and `E8/E9 rel32`, then forcing a
linear sweep and creating the functions over the target window in the private
project copy (`ghidra.ps1 py-query` runs the scan against the open PyGhidra
session; `ghidra.ps1 decomp` reads the body back).

---

## 1. The object model (as observed)

`rd3d::CSession` is the render-side session. Offsets seen in this build:

| offset | observed use | confidence |
|---|---|---|
| `+0x80` | island manager; `+0x10..+0x18` is its `island*` vector (first island = `**(mgr+0x10)`) | high — used identically in `LoadIsland`, `FUN_141DBEEB0`, `DoFinalizeLoading` |
| `+0x88` | object with a byte at `+0x23c` (grid/flag container) | medium |
| `+0x90` | terrain object (`FUN_141d193b0/FUN_141d19620/FUN_141d19b80` in `DoFinalizeLoading`) | medium |
| `+0xe0/+0xe8/+0xf0` | vector of in-flight `CSessionLoadIslandJob` objects | high |

The object that `FUN_14072F5C0`/`FUN_140288470` stores the container path into
(`+0x90`, a `std::string`) is returned by `FUN_1402877A0`; **it is not proven to be
the same object** as `LoadIsland`'s `this`, so the two `+0x90` uses above are
listed separately rather than merged.

A **session load job** (`rdgs::CSessionLoaderJob`) drives the game side. It
creates the session, reads the session container, and hands the render side a
list of island paths. Each island then gets its own `CSessionLoadIslandJob`
(0x118 bytes, vtable `0x1451fa770`, deleting destructor `0x141DBEAD0`), which is
pushed into the rd3d job scheduler and processed asynchronously — that is why the
log shows `LoadIsland` for dozens of islands and only later `ProcessResource`.

---

## 2. Ordered call chain

### 2.1 Render command dispatch (per message)

The render interface consumes queued commands in one giant switch:

```
rd3d::CRenderInterface::ProcessCommands       0x141c46150
  ├─ 0x141c4b566  → rd3d::CRenderInterface::ProcessSessionCreate        0x141c63200
  ├─ 0x141c4b5b6  → rd3d::CRenderInterface::ProcessSessionDelete        0x141c63400
  ├─ 0x141c4b674  → rd3d::CRenderInterface::ProcessSessionCreateTerrain 0x141c63620
  ├─ 0x141c4b6c4  → rd3d::CRenderInterface::ProcessSessionDeleteTerrain 0x141c63880
  ├─ 0x141c4b7f3  → rd3d::CRenderInterface::ProcessSessionCreateIsland  0x141c63b60
  └─ 0x141c63e76 (CreateEmptyIsland → CreateTerrain) / 0x141c63ed7 (DoFinalizeLoading) / 0x141c64019 (island resource writer)
```

`ProcessSessionCreate` (0x141c63200), decompiled:

```c
*(undefined **)(lVar + 0xa8) = &UNK_1451e5050;  // "…\RenderEngine\Common\RenderInterface.cpp"
*(undefined **)(lVar + 0xa0) = &UNK_1451e5160;  // "rd3d::CRenderInterface::ProcessSessionCreate"
"Creating session '{}'"                          // UNK_1451e5190
FUN_141e96c20(...);                              // allocate session-side object (0x118 B, vtable 0x1452a4d98)
FUN_141c54a60(...);
```

`ProcessSessionCreateTerrain` (0x141c63620):

```c
"rd3d::CRenderInterface::ProcessSessionCreateTerrain"   // 0x1451e51f0
"Creating terrain for session '{}'"                     // 0x1451e5228
FUN_141dbe800(...)                                      // CSession::CreateTerrain
```

`ProcessSessionCreateIsland` (0x141c63b60) is only four instructions of interest:

```c
FUN_140051850(&name, <island path>);
FUN_141dbeb20(session, islandId, &name, arg4, arg5);   // CSession::LoadIsland
```

This matches the log order exactly: `ProcessSessionCreate` →
`ProcessSessionCreateTerrain` → `CSession::LoadIsland` (×N).

### 2.2 The game-side session job

```
rdgs::CSessionLoaderJob::Execute        0x140731c40   (body 4897 bytes)
rdgs::CSessionLoaderJob::PrepareLoading 0x140730950
rdgs::CSessionLoaderJob::FinishLoading  0x140731270
rdgs::CSessionLoaderJob::StartSession   0x140731980
rdgs::CSessionLoaderJob::LoadTemplate   0x14072f8c0
rdgs::CSessionLoaderJob::PublishSession 0x14072cb60
```

`Execute` is a straight line of log sites and calls (address = call site):

```
0x14073204d  "Executing loading job..."                     (SessionLoaderJob.cpp)
0x140732256  "Loading saved game"          → FUN_14072d920, FUN_14072dc00
0x14073249f  "Finished loading saved game state with result {}"
0x140732671  "Creating new session {}"     → FUN_141189e70
0x14073282c  LoadTemplate                  → 0x14072f8c0
0x1407328a9  FUN_14072f620
0x1407328be  FUN_1411707a0                 (island-pool helper)
0x1407328ce  FUN_1411710e0                 (session template reader, see 2.5)
0x1407328f3  FUN_1400ea2a0                 (render interface singleton)
0x140732915  CALL R10                      (virtual: register session with renderer)
0x140732960  FUN_14072f230                 → opens  gamedata.data
0x140732983  FUN_14072f5c0                 → opens  rd3d.data  (tail-jmp 0x140288470)
0x14073299c  FUN_1411708d0
0x140732a46  "New session created with result {}"
0x140732b74  CALL [RDX+0xb0]               (virtual: post-create hook)
0x140732bbf  FUN_140732f70
0x140732c79  "Finished creating new session from {}"
0x140732e5d  "Finished executing loading job..."
```

### 2.3 Which container is opened first — `gamedata.data`

`FUN_14072f230` (0x14072f230), the call made at `0x140732960`:

```c
0x14072f29a  LEA RDX,[0x1450dda78]   ; "gamedata.data"   (ASCII, GameSessionManager.cpp block)
0x14072f2a6  FUN_140057310            ; build path
0x14072f2b0  FUN_1400982f0            ; FileDB document init
0x14072f3fc  CFileIO_LoadAndHash      ; read the bytes
0x14072f47a  FileDb_ParseFooter       ; parse the FileDB container
0x14072f496  FUN_14088f4e0
```

**`gamedata.data` is read first**, with the same `CFileIO_LoadAndHash` +
`FileDb_ParseFooter` pair the editor already uses for FileDB.

### 2.4 Then `rd3d.data`

`FUN_14072f5c0` is a thin wrapper (it resolves the session-data object through
`FUN_1402877a0` and stores the container path at that object's `+0x90`) and
**tail-jumps** into the real loader:

```
0x14072f611  E9 5A 8E B5 FF      JMP 0x140288470
```

`rd3d::CSession::LoadRd3dData` — `FUN_140288470` (0x140288470):

```c
if (param_1 + 0x90 != param_2)                       // store the container path
    FUN_14004eec0(param_1 + 0x90, path, len);

FUN_140051850(&sep,  &UNK_14504cd5c);   // ""  (separator slot, empty for the session)
FUN_140051850(&sub,  &UNK_1450763e0);   // "rd3d.data"  (UTF-16 at 0x1450763e0)
FUN_1400927b0(&full, path, &sub, 0);    // "<path>|rd3d.data" → FUN_140093E50 (open/read)

func_0x000140288620(param_1, tls, 0x400);            // parse + hand to renderer
...
FUN_1400ea2a0();                                     // render interface
func_0x000141c59f70(ri, handle, -1, &full, 0, 0, x); // thunk → 0x14F8EBE50
func_0x000141c5a060(ri, handle, x);                  // thunk → 0x14F8ED6A0
```

Both `0x141c59f70` and `0x141c5a060` are 5-byte thunks into `.text1`:

| thunk | target | role |
|---|---|---|
| `0x141c59f70` | `0x14F8EBE50` | parse the rd3d FileDB island list, issue `ProcessSessionCreateIsland` |
| `0x141c5a060` | `0x14F8ED6A0` | second-stage upload/finish of the session data |

`FUN_140288620` (0x140288620) is the piece that bridges "data" to "terrain":

```c
FUN_14028ad10(...);                       // decode rd3d payload
FUN_1400ea2a0();                          // render interface
CALL [RAX+0x30]; CALL [RAX+0x38] ×3; CALL [RAX+0x40];   // RI virtuals
FUN_141c63620(...);                       // CRenderInterface::ProcessSessionCreateTerrain
CALL [RAX+0x198];
FUN_14116dda0(...); FUN_14499c6a4(...); FUN_14116fcf0(...);
```

### 2.5 Island list → one `LoadIsland` per island

`0x14F8EBE50` (`.text1`) is a FileDB accessor that reads fields by hashed key
constants (`MOV EDX,[…] XOR 0x140b48a7` etc.), then:

```
0x14F8EBF1F  CALL [RAX+0x40]
0x14F8EBF48  CALL 0x141C63B60     ; CRenderInterface::ProcessSessionCreateIsland(path)
```

That call site (`0x14F8EBF48`) is the *only* caller of
`ProcessSessionCreateIsland`, and `ProcessSessionCreateIsland` is the *only*
caller of `CSession::LoadIsland`. So the island fan-out is:
session `rd3d.data` → one `ProcessSessionCreateIsland` per island record.

### 2.6 `CSession::LoadIsland` — no file I/O, it builds a job

`FUN_141DBEB20` (0x141DBEB20), `…\RenderEngine\Common\Session\Session.cpp`:

```c
*(u64*)(log + 0xa8) = &UNK_145200f70;   // "D:\Projects\Anno7\...\Session\Session.cpp"
*(u32*)(log + 0xb0) = 0x2ae;            // line 686
*(u64*)(log + 0xa0) = &UNK_1452010a8;   // "rd3d::CSession::LoadIsland"
*(u32*)(log + 0x98) = 5;                // level
... "Starting island loading ('{}')"    // 0x145201008, argument = island path

job = FUN_1443d5968(0x118);             // CSessionLoadIslandJob
*job = &UNK_1451fa770;                  // vtable
FUN_1400982f0(job + 4);
job[1] = this;                          // back-pointer to the session
job[2] = 0;

island = FUN_1443d5968(0x6b8);          // CIsland
FUN_141dd5980(island, *(this + 0x80));  // ctor(session->islandManager)
job[0x1f] = island;
*(int*)island        = islandId;        // param_2
island+0x10          = islandPath;      // std::string copy of param_3
job[0x20] = alloc(0x28); job[0x21] = alloc(0x28);
job[0x22] = FUN_141efc6c0(alloc(0x2d8));

push_back(this+0xe0, job);              // session's in-flight list
FUN_141f78490(scheduler, &path, this, 0, job, 0x70, 0);   // enqueue, priority 0x70
```

So `LoadIsland` is **allocation and enqueue only**: the island path is copied
into `CIsland+0x10`, and the actual read happens on the job thread.

### 2.7 Island resource handling — `CSession::ProcessResource`

`FUN_141DBDEC0` (0x141DBDEC0), same `Session.cpp`:

```c
if (resource[0x38] == 0) return;             // no payload
if (resource[0x40] == 0) return;             // not valid
data = resource[0x38]; size = data[8];
FileDb_ParseFooter(resource + 0x20, data[0], size);   // 0x140099120
*(u32*)(log + 0xb0) = 0xe3;                  // line 227
"Serializing island file..."                 // 0x145200f28
...
"rd3d::CSession::ProcessResource"            // 0x145200fc0
... "...Finished island serialization"       // 0x145200fe0
```

This is the log line the user already sees. Note the name: it is **serialization**
(parse → FileDB object tree → re-emit), not the initial file read.

Immediately after `FileDb_ParseFooter` the function dispatches to the island
object and the resource writers:

```
0x141dbe0d1  FUN_141dd6890   (island lookup/validation)
0x141dbe0f2  FUN_141e0dae0
0x141dbe10b  FUN_141e0db60
0x141dbe160  FUN_141efce70
0x141dbe188  FUN_141efe3b0
0x141dbe199  FUN_1400993b0   (FileDB tag walk)
```

### 2.8 The island serializer that actually writes terrain/prop/water chunks

`FUN_141DBEEB0` (0x141DBEEB0, body `0x141DBEEB0..0x141DBF964`) is reached from the
render command queue at `0x141c64019`. It is the function that touches the
per-island sub-objects:

```c
islandMgr = *(this + 0x80);
island    = **(islandMgr + 0x10);            // first island
FUN_141dd6890(island, &ctx);                 // does this island belong to this call?

if (flagNormalMaps) {
    name = islandName + "/normalmaps/"       // 0x145201480
    FUN_141dd00d0(island + 0x4c0, &name);    // per-island normal-map set
}
if (flagTintMaps) {
    name = islandName + "/tintmaps/"         // 0x145201468
    FUN_141dd00d0(island + 0x5a0, &name);    // per-island tint-map set
}
if (flagX || FUN_141ddcf40(island + 0x148, islandName)) {
    ... FNV-1a hash lookup with key "WaterInfos"   // 0x145201038
    ...
    FileDb_SelectChunk(...);  FUN_141e259f0(...);
    FileDb_WriteEnd(...);
    "WaterFlow"                                 // 0x145201028
    FUN_14004f950(...); FileDb_SelectChunk(...); FUN_141e261a0(...);
    FileDb_WriteTag(...); FileDb_WriteEnd(...);
}
```

Concretely, this is where the **water description of an island** is chosen: the
`WaterInfos` block of the island FileDB is looked up (FNV-1a over the key, bucket
walk), and a `WaterFlow` chunk is emitted next to the normal-map and tint-map
sets.

### 2.9 Finalize — terrain chunks (`.ctt`) and water flow resolution

`FUN_141DBF970` (0x141DBF970), `rd3d::CSession::DoFinalizeLoading`, line 849:

```c
*(u32*)(log + 0xb0) = 0x351;                 // line 849
"rd3d::CSession::DoFinalizeLoading"          // 0x145201048
"Finalizing session..."                      // 0x145201090
FUN_141dcde40(session->islandManager);
FUN_141dcd420(session->islandManager, &name);        // &DAT_14550fb40
if (session->islandManager == global_default) {
    FUN_141dce6b0(...);
    for (island : islands) {
        FUN_141dcfb40(island + 0x5a0, &out, 0, 0, n-1);   // set A
        FUN_141dcfb40(island + 0x4c0, &out, 0, 0, n-1);   // set B
    }
}
... terrain manager rebuild (FUN_141d193b0 / FUN_141d19620 / FUN_141d19b80)
"Session finalization finished"              // 0x145201070
```

`FUN_141DCFB40` (0x141DCFB40) is the streamed terrain-chunk resolver:

```c
chunk = FUN_141dcfa70(this, mip, x, y);
if (chunk == 0) { out = {0,0,0,0}; }
else if (missing && this->+0x65 == 0) {
    out = FUN_141ebca50(allocator, …, mip, x, y, …);        // allocate in place
} else if (budget allows) {
    FUN_1400537f0(&path, "%ls%d/%d%s%d%s",      // 0x1452018a8
                  basePath, mip, x, suffix, y, ".ctt");    // 0x1452018d8
    FUN_141f78490(scheduler, &path, this, 0, chunk, 0x70, 1);
}
```

So `.ctt` is not loaded up-front: it is requested **per (mip, x, y) chunk** during
finalization, through the same `FUN_141f78490` job queue as the island loads.

---

## 3. Step table

| # | Step | Function @ entry | What it reads / does | Evidence |
|---|---|---|---|---|
| 0 | render command | `CRenderInterface::ProcessCommands` @ `0x141C46150` | dispatches queued session commands | calls at `0x141c4b566/674/7f3` |
| 1 | session create | `CRenderInterface::ProcessSessionCreate` @ `0x141C63200` | logs `Creating session '{}'`, allocates the session-side object (0x118 bytes, vtable `0x1452a4d98`) via `FUN_141e96c20` | `0x1451e5160`, `0x1451e5190`, `0x141e96c54` |
| 2 | session job | `rdgs::CSessionLoaderJob::Execute` @ `0x140731C40` | drives the whole load, logs `Executing loading job...` | `0x1450c6398`, `0x1450c6378` |
| 3 | template | `CSessionLoaderJob::LoadTemplate` @ `0x14072F8C0` | map template (`MapFilePath`, ambient names, `.a7m`/`.a7minfo`) | `0x1450c6230`, `0x1411710e0` |
| 4 | game data | `FUN_14072F230` @ `0x14072F230` | **`gamedata.data`** → `CFileIO_LoadAndHash` + `FileDb_ParseFooter` | `0x1450dda78`, `0x14072f3fc`, `0x14072f47a` |
| 5 | render data | `CSession::LoadRd3dData` @ `0x140288470` (entered via `FUN_14072F5C0`) | composes `<path>\|rd3d.data`, reads it, calls `FUN_140288620` | `0x1450763e0`, `0x14072f611` (E9) |
| 6 | terrain create | `CRenderInterface::ProcessSessionCreateTerrain` @ `0x141C63620` | logs `Creating terrain for session '{}'`, calls `CSession::CreateTerrain` | `0x1451e51f0`, call at `0x1402886fb` |
| 7 | CSession terrain | `CSession::CreateTerrain` @ `0x141DBE800` | builds terrain objects/texture sets for the session | calls `FUN_141eb9230`, `FUN_141d0ed00`, `FUN_141efc6c0`, … |
| 8 | island fan-out | `FUN_14F8EBE50` (`.text1`) | reads island records from session `rd3d.data`, one call per island | call at `0x14F8EBF48` |
| 9 | island command | `CRenderInterface::ProcessSessionCreateIsland` @ `0x141C63B60` | forwards the island path | `0x141c63bf4` |
| 10 | island job | `CSession::LoadIsland` @ `0x141DBEB20` | allocates `CIsland` (0x6b8) + job (0x118), copies path to `island+0x10`, enqueues at priority 0x70 | `0x1452010a8`, `0x145201008`, `0x141f78490` |
| 11 | island parse | `CSession::ProcessResource` @ `0x141DBDEC0` | `FileDb_ParseFooter` on the island payload, logs `Serializing island file...` | `0x145200f28`, `0x140099120` |
| 12 | island content | `FUN_141DBEEB0` @ `0x141DBEEB0` | `/normalmaps/`, `/tintmaps/`, `WaterInfos` → `WaterFlow` chunk | `0x145201480`, `0x145201468`, `0x145201038`, `0x145201028` |
| 13 | finalize | `CSession::DoFinalizeLoading` @ `0x141DBF970` | resolves island sets, rebuilds terrain, requests `.ctt` chunks | `0x145201048`, `0x145201090` |
| 14 | terrain chunks | `FUN_141DCFB40` @ `0x141DCFB40` | `"%ls%d/%d%s%d%s"` + `.ctt` per chunk, enqueued | `0x1452018a8`, `0x1452018d8` |
| 15 | ambient | `FUN_141171990` @ `0x141171990` | `HasWater`, `HasTerrain`, `GlobalAmbientName`, `NorthAmbientName`, `SouthAmbientName` | `0x145150cd8/cc8/dd0/db8/da0` |

---

## 4. Water / rivers / materials — what is actually selectable

| Concept | Where it comes from | Evidence |
|---|---|---|
| water presence per session | `HasWater` bool in the session template | `FileDb_Read*(..., "HasWater")` @ `0x1411719c2` |
| water body per island | `WaterInfos` block of the island `rd3d.data` | FNV-1a lookup on `0x145201038` in `FUN_141DBEEB0` |
| flow field per island | `WaterFlow` chunk written next to it | `FileDb_SelectChunk` / `FileDb_WriteTag` after `0x141dbf865` |
| ambient lighting | `GlobalAmbientName`, `NorthAmbientName`, `SouthAmbientName` on the **session template** | `0x145150dd0/db8/da0` @ `0x1411719ff/a31/a63` |
| normal maps / tint maps | `/normalmaps/`, `/tintmaps/` sub-paths under the island name | `0x145201480`, `0x145201468` |
| terrain height | `.ctt` chunks, requested per mip/tile | `0x1452018d8`, `0x1452018a8` |

The shader-side names that consume this (`cbWater`, `cbOceanFFT`,
`cWaterFlowMap`, `cbInlandWaterClusterFlow`, `InlandWaterFlowMRT`,
`PHYSICAL_WAVES_ENABLED`, `FFT_GRADIENTS_THREAD_GROUPS`) sit in the same
`.xtext` string block at `0x145200b30..0x14520acb6`; they are constant-buffer and
technique names, not file selectors.

---

## 5. What this means for the editor

1. **`gamedata.data` before `rd3d.data`** — the game session manager reads the
   gameplay document first, then the render document. Any importer that reads
   both should keep that order.
2. **`LoadIsland` is not a loader.** It only allocates `CIsland` and a job. The
   path is stored at `CIsland+0x10`, and every island goes through one shared job
   queue (`FUN_141f78490`) at priority `0x70`.
3. **Terrain is created before any island is parsed** (`ProcessSessionCreateTerrain`
   is reached from the session `rd3d.data` load, `0x1402886fb`), and `.ctt`
   height chunks are streamed **after** island serialization, during
   `DoFinalizeLoading`.
4. **Water is per island and keyed by name** (`WaterInfos` → `WaterFlow`), while
   **ambient is per session** (`*AmbientName` on the map template). That split
   explains why an island imported alone has terrain and water but no lighting.

---

## 6. NOT FOUND / not proven

Searched with a UTF-16 string search, an ASCII string search, a RIP-relative-operand scan and an
`E8/E9` call scan in `ghproj_isl`:

| Searched | Result |
|---|---|
| `"Starting island loading"` as UTF-16 | not found; only ASCII `0x145201008` `"Starting island loading ('{}')"` |
| `"gamedata.data"` as UTF-16 | not found; only ASCII `0x1450dda78` |
| `"|rd3d.data"` (literal with pipe) | not found as a single literal — the pipe is produced at runtime by `FUN_1400927b0`; only `"rd3d.data"` @ `0x1450763e0` exists |
| standalone `L".tmc"` | literal at `0x145201d50` has no reference, but this is not the path builder: the referenced format string `L"%ls%d/%d%s%d.tmc"` at `0x145201d38` builds page requests in `FUN_141dde030`; see `ENGINE-STREAMING.md` §1.6 for the verified FileDB page reader |
| `"VegetationPropSetName"` @ `0x145150d40` | two READ xrefs, both in `0x141171990` (`0x141171bc3`, `0x141171f67`): the 21-byte name is built into a `std::string` and used as a `CPropSets` lookup key; `0x141eff7d0` selects the set by name (`docs/anno1800/engine/ENGINE-VEGETATION.md` §1.3) |
| `"material_sets"` | **not found** at all (ASCII and UTF-16) |
| `"waves"` @ `0x1451e3ea9` | found only as part of a shader/technique block, no island-loading xref |
| `"AmbientArea"` @ `0x145071188`, `0x145071208`, `0x145181326` | strings exist (config XML), **no xref** from the loader; ambient resolution uses `*AmbientName` strings instead |
| `"WaterInfos"` | one xref only: `0x141dbf09d` in `FUN_141DBEEB0` (`.text`); the `.text1` hit `0x14f99d38e` is in an unanalysed region and could not be attributed to a function |
| exact command IDs of `FUN_141C46150` | not recovered — the dispatcher compares command payload fields, not a small enum; only the call sites are proven |
| `CIsland` virtual `Load` slot | not proven; `FUN_1411763E0` (also composes `rd3d.data`) has **no E8/E9 caller** and is therefore reached virtually, but the vtable slot was not identified |
| `0x1451FA770` vtable | entry `[0] = 0x141DBEAD0` is the deleting destructor of the 0x118-byte job; the remaining entries are shared with adjacent classes, so the Execute slot could not be named with certainty |

### Caveats

- The `rd3d`/`rdgs` code regions in this build were only partially analysed by
  Ghidra; function bodies in §2.6–2.9 were rebuilt by linear sweep. Argument
  counts are therefore approximate, but every **call target, string and order**
  quoted above is read directly from the instruction stream.
- `island+0x4c0` / `island+0x5a0` are proven to be the two per-island texture
  sets filled from `/normalmaps/` and `/tintmaps/`; that
  `FUN_141DCFB40` is called on exactly those two offsets during finalize is also
  proven, but which one owns the `.ctt` height chunks is inferred, not proven.

## 7. `AreaManagerData` → object creation: unresolved

The binary has a record dispatcher and a GameObject deserializer, but the bridge between them is
not established:

- `FUN_140b65050` selects the `AreaManagerData` FileDB chunk. `FUN_14088ec50` reaches the generic
  serializer through `FUN_140afc6d0(this + 0x50, ...)`; the latter calls `FUN_140afd9c0` for several
  serializer modes.
- `FUN_140afd9c0` builds a type key from the current record/session fields and looks it up with
  `FUN_140afe770` in a sorted table of 16-byte entries. It places the returned entry in TLS; then
  `FUN_1407b2f70` returns that entry's `+0x50` receiver, and `0x140afdcf4` invokes its vtable slot
  `+0xa8` with the record payload.
- One dumped table, `0x14510dde0`, maps slot `+0xa8` to `FUN_140c0bdd0` and slot 0 to
  `FUN_140c102a0`. That establishes the slots for that table only. The selected `AreaManagerData`
  entry's receiver/vtable was not resolved, so this does not prove either function is its callback.
- Separately, `FUN_140c102a0` reads `Variation`, `SkinGuid`, `ObjectFolderID`, and `Position`, then
  calls `FUN_140c0cfe0` (`CGameObject::Create` path). No direct call/xref connects it to
  `FUN_140afd9c0`; whether a registry row selects it for these records remains unknown.

The RDM path examined so far (`FUN_141edac80` and its callers) reads particle/effect fields and
creates buffers labelled `ParticleMeshVB` / `ParticleMeshIB`. It is not evidence for static
placement mesh upload or draw. **Do not treat the AreaManagerData-to-GameObject link or the
static-placement `.cfg`/`.prp` → RDM → draw path as solved.**
