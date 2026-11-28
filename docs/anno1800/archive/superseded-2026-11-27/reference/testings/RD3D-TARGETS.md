# `rd3d` render-target manager — complete dossier

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `Anno1800.exe`, MD5 `0b7edc7a7b1e1ce32ead3745c2cac177`, PE x86-64, image base `0x140000000`
Ghidra project: `ghproj_targets` / `Anno1800` (read-only, `-noanalysis`), Ghidra 12.2
Companion file: `RD3D-TARGETS-DECOMPILED.txt` (verbatim decompilations)

This closes the wall recorded in `RD3D-RENDER-MAP.md` §12: *"`DefineRenderPassIO` stores
render-target indices, not names … the name→index table lives in the render-target manager and was
not recovered."*

---

## 0. The answer in one paragraph

There are **two independent target name-spaces**, and the earlier attempts failed because they
were conflated:

1. **`RTT_*` — 29 predefined *technique* targets.** The name→index table is a plain static
   `char*[29]` at **`0x145f04be0`** in `.rdata`; the index is the array position (0…28). It is read
   by exactly four functions, all of them technique (effect-file) parsing / serialisation / debug
   code. The `RTT_*` literals themselves have **no RIP-relative code reference at all** — they are
   only reachable through that pointer table, which is why a string-xref sweep found nothing.
2. **The 149 `DefineRenderPassIO` records** do **not** contain a target index. They identify a
   resource by **name string** (`+0x20`) plus a 16-byte dedup key, and the name is resolved to a
   runtime target id through the manager's **FNV-1a `unordered_map`** (`name → u32 id`). 149 records
   reference **75 distinct resource names** — those are the "75 global render targets".

The manager is `rd3d::CRenderTargetManager`, **0x128 bytes**, vtable **`0x1454ca290`** (one virtual
slot), ctor **`0x1442200f0`**, singleton **`DAT_1462daf30`** (lazy getter `0x14253ade0`). It is
**not** one of `CRenderEngine`'s 40 manager slots — it is a process-global owned by the render
subsystem init (`FUN_144233a90`), not by the engine object.

---

## 1. The manager object

### 1.1 Identity

| item | value |
|---|---|
| class | `rd3d::CRenderTargetManager` (name from the ImGui window title literal `"RenderTargetManager"` @ `0x1454c5328`, used by its debug dump `0x144220320`) |
| ctor | `0x1442200f0` (`FUN_1442200f0`) |
| size | **`0x128`** (`operator new(0x128)` in `FUN_14253ade0`) |
| vtable | **`0x1454ca290`** — one slot: `[0] = 0x144220230` (deleting dtor). All other methods are non-virtual free functions taking the manager as arg 1. |
| singleton | **`DAT_1462daf30`** |
| getter | **`0x14253ade0`** (`FUN_14253ade0`) — lazy create; also `DAT_1462daf38` = "already constructed" flag, `DAT_1462daf28` = thread-safe-init token |
| created by | `FUN_144233a90` @ `0x144233f88`–`0x144233f9a` (render subsystem global init, called once at engine start) |
| destroyed / reset | `FUN_144233a90` sets `DAT_1462daf30` unconditionally; there is no `Release` path in the manager itself |
| stored in `CRenderEngine`? | **No.** `CRenderEngine` (0x410, ctor `0x141c376e0`) has no field pointing at it. The manager is a process global; `CRenderEngine` reaches it only through the getter `0x14253ade0`. |

RIP-relative references to the singleton (`RipRefTo 0x1462daf30`): only 4 —
`0x14253ae03`, `0x14253ae2f` (in the getter itself), `0x144233f91` (init), `0x14426789d`.

### 1.2 Layout (proved by the ctor and by every user function)

| offset | type | meaning | evidence |
|---:|---|---|---|
| `+0x000` | `void*` | vptr = `0x1454ca290` | ctor |
| `+0x008` | `u32` | `0x100` — size-bucket count (target sizes are bucketed by `size % 0x100`) | ctor; `FUN_144221a60` divides/mods by it |
| `+0x010` | map | **resize cache**: key = frame-in-flight index, node `{+0x10 id, +0x14 realW, +0x18 realH, +0x1c logicalW, +0x20 logicalH, +0x24 bucket}` | `FUN_144221a60` writes it, `FUN_14422e910` inserts |
| `+0x050` | map | **texture descriptor map** keyed by `u32 id`; node `{+0x10 id, +0x14 w, +0x18 h, +0x1c logicalW, +0x20 logicalH, +0x24 flags}`; node stride `0x38` | `FUN_144221e50` (`FUN_14422e910(+0x50,…)`), `FUN_1442227b0` (reads `+0x1c`/`+0x20`) |
| `+0x058` | `void*` | that map's end sentinel (read by `FUN_1442227b0`) | `FUN_1442227b0` |
| `+0x068` | `void*` | bucket array of the `+0x50` map | `FUN_1442227b0` |
| `+0x080` | `u64` | bucket mask of the `+0x50` map | `FUN_1442227b0` |
| `+0x090` | map `0x40` | **`name → u32 id`**; node `{string key @ +0x10, u32 id @ +0x30}`, node size `0x38`. Map header: `+0x00` load factor `1.0f`, `+0x08` list head, `+0x18` bucket vector, `+0x30` mask `7`, `+0x38` max index `8` | ctor asm `0x144220124`–`0x14422017b`; `FUN_144221850`, `FUN_144227b60`, `FUN_144221e50` (`FUN_14422e600(+0x90,…)`) |
| `+0x098` | `void*` | list-head sentinel of the name map (= map+0x08) | `FUN_144221850` |
| `+0x0D0` | map `0x40` | **in-use / enabled flags**; same map header shape, node size `0x30`, node `+0x18` = bool | `FUN_144222c50` (`FUN_14422e330(+0xd0,…)`), ctor asm `0x144220181`–`0x1442201db` |
| `+0x0D8` | list | intrusive list of **target behaviours** (head sentinel, `0x30`-byte nodes) | ctor, `FUN_144234330` iterates it |
| `+0x110` | list | intrusive list of **target objects** (`0x50`-byte nodes, `+0x48` = refcount) | `FUN_144221a60` |
| `+0x120` | `u32` | **frames in flight** (copied from `FUN_142754b00()+0x64`, which init sets to `4`) | ctor; used as the frame index in create/resize |

> `FUN_142754b00()` is the render-interface/device-manager global. `FUN_144233a90` sets
> `+0x58` = device, `+0x60` = 2, `+0x64` = 4 on it, so `manager+0x120 == 4`.

### 1.3 Manager API (all non-virtual, manager is arg 1)

| addr | signature | role |
|---|---|---|
| `0x144221850` | `u32 FindIdByName(mgr, std::string* name)` | **name → target id**, `0xffffffff` if absent. FNV-1a hash of the string, lookup in the `+0x90` map, returns node`+0x30`. If the name starts with `"tex_"` (`0x1454c4f64`) it parses the decimal suffix and validates the id in the `+0x50` map instead. |
| `0x144221e50` | `u32 CreateDynamic(mgr, int w, int h, u32 format, int overrideW, int overrideH)` | creates a target with **explicit `EFormat` index**, auto-names it `"tex_%d"`, inserts `name→id`, calls the device create `thunk_FUN_14f8e34c0(device, frame, id, w, h, format)` |
| `0x144221a60` | `u32 Resize(mgr, u32 w, u32 h, u32 flags, ...)` | clamps to max, rounds to the `+0x008` bucket, stores real+logical size, issues the device create command |
| `0x1442227b0` | `bool GetLogicalSize(mgr, u32 id, u32* w, u32* h)` | reads node `+0x1c` / `+0x20` |
| `0x144222c50` | `void SetInUse(mgr, u32 id, bool on)` | writes node`+0x18` in the `+0xd0` map (the `In Use` column of the debug dump) |
| `0x144220320` | `void DebugWindow(mgr, ImGuiCtx*)` | the `"RenderTargetManager"` ImGui window: `Render ID / Name / In Use / Real Size / Logical Size`, `rtt_%d`, `tex_%d`, `Textures of size: {} x {}`, `Memory in use: {:.2f} MB` |
| `0x144234330` | `void TickBehaviours(mgr, ...)` | per-frame: iterates the `+0xd8` behaviour list, accumulates `dt` into node`+0x28` |
| `0x14422f850` | `void SortAndReport(...)` | helper for the debug dump |
| `0x14422d7f0` | `void*` | insert helper for the `+0x110` list |
| `0x14422e910` / `0x14422e600` / `0x14422e330` | `void*` | `unordered_map::try_emplace`-style inserters for `+0x50` / `+0x90` / `+0xd0` |

---

## 2. The `RTT_*` name → index table (complete)

`char*[29]` at **`0x145f04be0`**, ends at `0x145f04cc8`. Index = array position.
Every entry's string address is given; these are the only addresses that hold the names.

| idx | name | string address |
|---:|---|---|
| 0 | `RTT_BACKBUFFER` | `0x1451e4828` |
| 1 | `RTT_DEFAULT` | `0x1451e4818` |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | `0x1451e4848` |
| 3 | `RTT_NORMALS` | `0x1451e4838` |
| 4 | `RTT_SHADOW` | `0x1451e4d58` |
| 5 | `RTT_REFLECTION` | `0x1451e4d48` |
| 6 | `RTT_SSR` | `0x1451e4d78` |
| 7 | `RTT_OVERDRAW` | `0x1451e4d68` |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | `0x1451e4d98` |
| 9 | `RTT_POST_INTERMEDIATE` | `0x1451e4d80` |
| 10 | `RTT_SSR_BLUR` | `0x1451e4dc0` |
| 11 | `RTT_SKY_CUBEMAP` | `0x1451e4db0` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | `0x1451e4df0` |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | `0x1451e4dd0` |
| 14 | `RTT_WATER_REFLECTION` | `0x1451e4e28` |
| 15 | `RTT_WATER_PARTICLES` | `0x1451e4e10` |
| 16 | `RTT_FOAM_PARTICLES` | `0x1451e4e58` |
| 17 | `RTT_TERRAIN_BAKE` | `0x1451e4e40` |
| 18 | `RTT_TERRAIN_GRIT_BAKE` | `0x1451e4e90` |
| 19 | `RTT_TERRAIN_BAKE_COMPRESS` | `0x1451e4e70` |
| 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | `0x1451e4ec0` |
| 21 | `RTT_PROP_DENSITY_MAP` | `0x1451e4ea8` |
| 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | `0x1451e4ef8` |
| 23 | `RTT_SCATTERING_VOLUMES` | `0x1451e4ee0` |
| 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | `0x1451e4f30` |
| 25 | `RTT_UNDERWATER_BUILDER` | `0x1451e4f18` |
| 26 | `RTT_EQUIRECTANGULAR_COLOR` | `0x1451e4f60` |
| 27 | `RTT_GI_SAMPLE` | `0x1451e4f50` |
| 28 | `RTT_UNKNOWN` | `0x1451e4f90` |

Note the **non-obvious order**: it is not the string order and not the order of the `RTT_` literals
in the string pool (`DEFAULT`, `BACKBUFFER`, `NORMALS`, `DEFAULT_WITHOUT_DEPTH` sit contiguously at
`0x1451e4818`… but map to indices 1, 0, 3, 2). This is why index→name could not be guessed.

### 2.1 Who reads it (complete xref set)

`RipRefTo 0x145f04be0` → **4 sites in 4 functions**:

| function | sites | role |
|---|---|---|
| `0x141ce8a10` | `0x141ce8b6b` | **technique attribute parser** (below) |
| `0x141f31e80` | `0x141f31e9b`, `0x141f31ec4` | `RenderTargetsN` FileDB read/write |
| `0x141eb39b0` | `0x141eb3ba6` | `"RENDERER INFOS"` debug overlay: prints `"%hs: %d"` per RTT for all 26 renderers |
| (table end `0x145f04cc8` read at `0x141eb3a67`) | | loop bound |

No creation code, no engine method and no device method references this table. The 29 `RTT_*`
globals therefore get their **format from the effect-file data**, keyed by this same index — see §4.3.

### 2.2 The adjacent format name table

`char*[46]` at **`0x145f04a70`** … `0x145f04be0` (immediately before the RTT table), engine
`EFormat` → name, used with count `0x2e` (=46). `EFormat` is therefore **0…45**.

`RD3D-SHADERS.md` §7 lists this as `char*[48]` with rows 46/47 = `RTT_BACKBUFFER` / `RTT_DEFAULT`.
That is a misread of the *next* table: rows 46/47 of `0x145f04a70` are literally the first two
entries of `0x145f04be0`. The format enum is 46 values, not 48. The DXGI mapping in §7 is correct
for 0…45 and is reused here.

| idx | name | DXGI | idx | name | DXGI |
|---:|---|---:|---:|---|---:|
| 0 | UNKNOWN | 0 | 23 | R32G32F | 16 |
| 1 | D16 | 55 | 24 | R32G32_UINT | 17 |
| 2 | D24S8 | 45 | 25 | R32G32B32F | 6 |
| 3 | D32FS8 | 20 | 26 | R32G32B32_UINT | 7 |
| 4 | D32F | 40 | 27 | R16G16B16A16F | 10 |
| 5 | R8G8B8X8 | 88 | 28 | R16G16B16A16_UINT | 12 |
| 6 | R8G8B8A8 | 28 | 29 | R32G32B32A32F | 2 |
| 7 | RF_R8G8B8A8_SNORM | 31 | 30 | R32G32B32A32_UINT | 3 |
| 8 | R8G8B8A8_SRGB | 29 | 31 | R10G10B10A2 | 24 |
| 9 | B8G8R8A8 | 87 | 32 | R11G11B10F | 26 |
| 10 | A8 | 65 | 33 | BC1 | 71 |
| 11 | R8 | 61 | 34 | BC1_SRGB | 72 |
| 12 | R8G8 | 49 | 35 | BC2 | 74 |
| 13 | R8G8B8 | 88 | 36 | BC2_SRGB | 75 |
| 14 | R5G6B5 | 85 | 37 | BC3 | 77 |
| 15 | R24X8 | 46 | 38 | BC3_SRGB | 78 |
| 16 | R8_UINT | 62 | 39 | BC4 | 80 |
| 17 | R16 | 56 | 40 | BC5 | 83 |
| 18 | R16F | 54 | 41 | BC6H_UNSIGNED | 95 |
| 19 | R16_UINT | 57 | 42 | BC6H_SIGNED | 96 |
| 20 | R32F | 41 | 43 | BC7 | 98 |
| 21 | R32_UINT | 42 | 44 | BC7_SRGB | 99 |
| 22 | R16G16F | 34 | 45 | NULL | 0 |

---

## 3. How a name becomes an id (the lookup mechanism)

Not a switch, not a hash table baked into `.rdata` — a **runtime `std::unordered_map<std::string,u32>`
hashed with FNV-1a-64**, exactly as the engine does elsewhere:

```
h = 0xcbf29ce484222325
for b in name: h = (h ^ b) * 0x100000001b3
```

* `FUN_144221850` — `FindIdByName`: `FUN_1400b2ac0(mgr+0x90, &name, h)`; hit → `*(u32*)(node+0x30)`.
* `FUN_144221e50` — inserts `"tex_%d"` → id (`FUN_14004f180` builds the name with `FUN_1400514d0`).
* `FUN_144227b60` — a target *behaviour* ctor: if the requested name starts with `"rtt_"` it parses
  the decimal id; otherwise `FindIdByName`; if that fails it creates a new target via
  `FUN_14421f370` + `FUN_141c58040`.
* `FUN_141e30890` — the technique parser resolves a **`RTT_*` name string** to its **table index**
  by a linear `strcmp` over the 29 entries, then looks that index up in the *effect file's own*
  `u16`-keyed target list (`FUN_14009c2d0`). This is the only place a `RTT_` string is turned into
  a number.

So: `RTT_* → 0..28` (static, technique side) and `resource name → u32 id` (runtime hash map,
pass side) are **different maps**. `DefineRenderPassIO` uses the second one only.

---

## 4. Per-target creation

### 4.1 The `RenderTargets0..7` slot — 0x28 bytes, per technique

Parsed by **`0x141ce8a10`** (`FUN_141ce8a10`), reached from the FileDB tag reader `FUN_141f11720`
for each of the eight attributes `"RenderTargets0"`…`"RenderTargets7"` (slots at
`technique+0x68 + i*0x28`).

| off | field | values |
|---:|---|---|
| `+0x00` | `type` | `0` = unset, `1` = **Predefined**, `2` = **Dynamic** |
| `+0x04` | `predefined` (type 1) **or** `DynamicColor0` (type 2) | type 1: index `0…28` into the RTT table. type 2: `EFormat` index `0…45` |
| `+0x08` | `DynamicColor1` | `EFormat` |
| `+0x0c` | `DynamicColor2` | `EFormat` |
| `+0x10` | `DynamicColor3` | `EFormat` |
| `+0x14` | `DynamicColor4` | `EFormat` |
| `+0x18` | `DynamicColor5` | `EFormat` |
| `+0x1c` | `DynamicColor6` | `EFormat` |
| `+0x20` | `DynamicColor7` | `EFormat` |
| `+0x24` | `DynamicDepth` | `EFormat`; only `1,2,3,4` (= `D16`, `D24S8`, `D32FS8`, `D32F`) are accepted into this slot, everything else is treated as a colour format |

Field names are not guessed: they are the FileDB attribute names written by
**`0x141f31e80`**, which serialises the slot as
`Type`, `Predefined`, `DynamicColor0..7`, `DynamicDepth`, with
`FUN_141c43310(..., &RTT_table, 0x1d)` for the RTT-valued attributes and
`FUN_141c43310(..., &format_table, 0x2e)` for the format-valued ones. That is direct proof of
both the layout and the 29/46 counts.

Parser rules (verbatim from `FUN_141ce8a10`):
* a **predefined** name must be the only entry in the comma list — otherwise
  `"Pre-defined render targets are not allowed in comma-separated lists (must have exactly one pre-defined RT)!"`;
* a **dynamic** list may hold at most 8 colour formats — otherwise `"Too many RT formats specified!"`;
* mixing predefined and dynamic → `"Wrong render target type mixture! Expected TTT_DYNAMIC type!"`;
* an unknown name → `"Unknown render target type '%s'!"`;
* an empty list → `"RenderTarget must have at least one assignment value!"`.

### 4.2 Where the actual `ID3D12Resource` is created

`Resize` (`0x144221a60`) issues one of two device calls with a fixed constant pair:

```c
FUN_141c54e10(device, id, name, w, h, 6, 3);            // immediate path
/* or, when a command list is recording: */
cmd->vt[0x30](cmd, 0x1a);                                // command id 0x1a
cmd->vt[0x38](cmd, 4, &id);
cmd->vt[0x38](cmd, strlen(name)+1, name);
cmd->vt[0x38](cmd, 4, &w);
cmd->vt[0x38](cmd, 4, &h);
cmd->vt[0x38](cmd, 4, &six);      // 6
cmd->vt[0x38](cmd, 4, &three);    // 3
cmd->vt[0x40](cmd, 1);            // submit
```

`CreateDynamic` (`0x144221e50`) instead passes an explicit `EFormat`:
`thunk_FUN_14f8e34c0(device, framesInFlightIdx, id, w, h, format)`.

So the **format for a dynamic target is supplied by the caller** (for the WebView UI it is
`9 = B8G8R8A8`, `FUN_144206470`), while for a *predefined* target it is not passed at all.

### 4.3 Why the 29 `RTT_*` formats are not in the EXE

Exhaustive check: only 4 functions reference the RTT table and only 4 reference the format table
(`0x141ce8a10`, `0x141f31e80`, `0x141eb39b0`, plus `0x141eb23b0` for the 26-entry `RT_*` renderer
name table at `0x145f04900`). None of them creates a resource. There is no 29-entry descriptor
array adjacent to the name table — `0x145f04cc8` onward is another `char*[]` name pool (vertex
layouts / `MT_*` / renderer names) and a small unrelated `{6,6,0,6,0x00100006,1}` constant block at
`0x145f048d0`.

The effect file itself owns the per-index descriptors: `FUN_141e30890` resolves the `RTT_` string to
an index and then calls `FUN_14009c2d0(effectFile, (u16)index)`, which linearly scans a list of
entries matching `*(u16*)(entry+4) == index` and returns the entry's inline name string. That list
is populated from the compiled `.fx` data, i.e. from the RDA — **not** from `Anno1800.exe`.

⇒ Per-target **format / mips / samples / clear** for indices 0…28 are **NOT FOUND in the binary**
(they are declared in the shader/effect data). What *is* proven is the index, the name, and the
name-string address for all 29 (table in §2).

### 4.4 The 75 named global targets (the `DefineRenderPassIO` set)

149 records, **75 distinct names**. Sizes for these are also data-driven: `FUN_14421f370` derives
`(w, h, sizeClass)` from a name→descriptor registry (`DAT_1462d8218`, 0x80-byte object, created
lazily; lookup `FUN_141fcdc60`), unpacking `w = v>>4 & 0x3fff`, `h = v>>0x12`, `class = byte[8]`,
with `0x1c → 0`, `0x41 → 2`, `0x58 → 1`.

Full record list (in registration order; `a`,`b`,`c` = the 4th/5th/6th argument of
`DefineRenderPassIO`, see §5):

| # | pass | name | a | b | c |
|---:|---:|---|---:|---:|---:|
| 1 | 0xb | modelMatrices | 0 | 0x15 | 1 |
| 2 | 0xb | clothSimVertexSB | 0 | 0x15 | 1 |
| 3 | 0xb | defaultDepth | 3 | 4 | 0 |
| 4 | 0xb | defaultNormals | 3 | 4 | 0 |
| 5 | 0xd | defaultDepth | 0 | 0x15 | 0 |
| 6 | 0xd | depthAfterTransparent | 0 | 0x15 | 2 |
| 7 | 0xd | shadowInfoLastFrame | 0 | 0x15 | 2 |
| 8 | 0xd | shadowInfoTemp | 4 | 5 | 0 |
| 9 | 0xd | shadowInfo | 3 | 5 | 0 |
| 10 | 9 | particlePerConfigData | 0 | 0x15 | 1 |
| 11 | 9 | particlePerConfig | 0 | 0x15 | 1 |
| 12 | 9 | particlePerDrawCall | 0 | 0x15 | 1 |
| 13 | 9 | physWavesCur | 2 | 4 | 2 |
| 14 | 9 | physWavesNorm | 2 | 4 | 2 |
| 15 | 10 | modelMatrices | 0 | 0x15 | 1 |
| 16 | 10 | clothSimVertexSB | 0 | 0x15 | 1 |
| 17 | 10 | ssrBlurLastFrame | 0 | 0x15 | 2 |
| 18 | 10 | ssrCopy | 0 | 0x15 | 2 |
| 19 | 10 | ssrBlur0 | 4 | 4 | 0 |
| 20 | 10 | ssrMain | 3 | 4 | 0 |
| 21 | 10 | ssrBlurCurFrame | 3 | 4 | 4 |
| 22 | 0x12 | fftH0 | 2 | 8 | 6 |
| 23 | 0x12 | fftOmega | 2 | 8 | 6 |
| 24 | 0x12 | fftHt | 2 | 5 | 6 |
| 25 | 0x12 | fftTemp | 2 | 5 | 6 |
| 26 | 0x12 | fftDxyz | 2 | 5 | 6 |
| 27 | 0x12 | fftLargeWaveDisplCompute | 3 | 5 | 0 |
| 28 | 0x12 | fftGradients0 | 3 | 5 | 0 |
| 29 | 0x12 | fftGradients1 | 3 | 5 | 0 |
| 30 | 0x12 | fftLargeWaveDisplRead | 0 | 0x15 | 2 |
| 31 | 0x12 | physWavesCur | 0 | 0x15 | 2 |
| 32 | 0x12 | physWavesNext | 3 | 5 | 4 |
| 33 | 0x12 | physWavesNorm | 3 | 5 | 4 |
| 34 | 0x12 | defaultDepth | 0 | 0x15 | 0 |
| 35 | 0x12 | defaultNormals | 0 | 0x15 | 0 |
| 36 | 0x12 | ssaoViewDepth | 4 | 5 | 0 |
| 37 | 0x12 | ssaoQuarterViewDepth | 4 | 5 | 0 |
| 38 | 0x12 | ssaoQuarterAO | 4 | 5 | 0 |
| 39 | 0x12 | ssaoZTex0 | 4 | 5 | 0 |
| 40 | 0x12 | ssaoZTex1 | 3 | 5 | 0 |
| 41 | 4 | modelMatrices | 0 | 0x15 | 1 |
| 42 | 4 | clothSimVertexSB | 0 | 0x15 | 1 |
| 43 | 4 | shadowInfo | 0 | 0x15 | 0 |
| 44 | 4 | shadowMapDepth | 3 | 4 | 0 |
| 45 | 5 | modelMatrices | 0 | 0x15 | 1 |
| 46 | 5 | clothSimVertexSB | 0 | 0x15 | 1 |
| 47 | 5 | shadowInfo | 0 | 0x15 | 0 |
| 48 | 5 | shadowMapDepth | 2 | 4 | 0 |
| 49 | 6 | modelMatrices | 0 | 0x15 | 1 |
| 50 | 6 | clothSimVertexSB | 0 | 0x15 | 1 |
| 51 | 6 | shadowInfo | 0 | 0x15 | 0 |
| 52 | 6 | shadowMapDepth | 2 | 4 | 0 |
| 53 | 7 | modelMatrices | 0 | 0x15 | 1 |
| 54 | 7 | clothSimVertexSB | 0 | 0x15 | 1 |
| 55 | 7 | shadowInfo | 0 | 0x15 | 0 |
| 56 | 7 | shadowMapDepth | 2 | 4 | 0 |
| 57 | 4..7 | modelGpuCullInput[i] | 4 | 0x16 | 0 |
| 58 | 4..7 | modelGpuCullInputDrawArgs[i] | 4 | 0x16 | 0 |
| 59 | 4..7 | modelGpuCullOutput[i] | 4 | 5 | 0 |
| 60 | 4..7 | modelGpuCullDrawArgs[i] | 4 | 5 | 0 |
| 61 | 4..7 | propGpuCullInput[i] | 4 | 0x16 | 0 |
| 62 | 4..7 | propGpuCullInputDrawArgs[i] | 4 | 0x16 | 0 |
| 63 | 4..7 | propGpuCullOutput[i] | 4 | 5 | 0 |
| 64 | 4..7 | propGpuCullDrawArgs[i] | 4 | 5 | 0 |
| 65 | 0xb..0xe | modelMatrices | 0 | 0x15 | 1 |
| 66 | 0xb..0xe | clothSimVertexSB | 0 | 0x15 | 1 |
| 67 | 0xb..0xe | particlePerConfigData | 0 | 0x15 | 1 |
| 68 | 0xb..0xe | particlePerConfig | 0 | 0x15 | 1 |
| 69 | 0xb..0xe | particlePerDrawCall | 0 | 0x15 | 1 |
| 70 | 0xb..0xe | shadowMapDepth | 0 | 0x15 | 0 |
| 71 | 8 | shadowInfo | 0 | 0x15 | 0 |
| 72 | 8 | tmpWaterReflect | 4 | 4 | 0 |
| 73 | 8 | waterReflect | 3 | 4 | 0 |
| 74 | 2 | modelMatrices | 0 | 0x15 | 1 |
| 75 | 2 | clothSimVertexSB | 0 | 0x15 | 1 |
| 76 | 2 | ssaoZTex1 | 0 | 0x15 | 0 |
| 77 | 2 | shadowMapDepth | 0 | 0x15 | 0 |
| 78 | 2 | shadowInfo | 0 | 0x15 | 0 |
| 79 | 2 | fftLargeWaveDisplRead | 0 | 0x15 | 2 |
| 80 | 2 | defaultDepth | 2 | 4 | 0 |
| 81 | 2 | defaultColor | 3 | 4 | 0 |
| 82 | 2 | defaultColorCopy | 3 | 0x16 | 0 |
| 83 | 2 | defaultDepthCopy | 3 | 0x16 | 0 |
| 84 | 0x10 | defaultColorCopy | 0 | 0x15 | 0 |
| 85 | 0x10 | defaultDepthCopy | 0 | 0x15 | 0 |
| 86 | 0x10 | shadowMapDepth | 0 | 0x15 | 0 |
| 87 | 0x10 | shadowInfo | 0 | 0x15 | 0 |
| 88 | 0x10 | fftLargeWaveDisplRead | 0 | 0x15 | 0 |
| 89 | 0x10 | fftLargeWaveDisplCompute | 0 | 0x15 | 0 |
| 90 | 0x10 | fftGradients0 | 0 | 0x15 | 0 |
| 91 | 0x10 | fftGradients1 | 0 | 0x15 | 0 |
| 92 | 0x10 | physWavesNext | 0 | 0x15 | 0 |
| 93 | 0x10 | physWavesNorm | 0 | 0x15 | 0 |
| 94 | 0x10 | waterReflect | 0 | 0x15 | 0 |
| 95 | 0x10 | skyCubeMap | 0 | 0x15 | 1 |
| 96 | 0x10 | waveHeights0 | 4 | 4 | 0 |
| 97 | 0x10 | waveHeights1 | 4 | 4 | 0 |
| 98 | 0x10 | defaultColor | 2 | 4 | 0 |
| 99 | 0x10 | defaultDepth | 2 | 4 | 0 |
| 100 | 0x10 | waveHeightsStaging | 3 | 0x16 | 0 |
| 101 | 3 | modelMatrices | 0 | 0x15 | 1 |
| 102 | 3 | clothSimVertexSB | 0 | 0x15 | 1 |
| 103 | 3 | ssaoZTex1 | 0 | 0x15 | 0 |
| 104 | 3 | shadowMapDepth | 0 | 0x15 | 0 |
| 105 | 3 | shadowInfo | 0 | 0x15 | 0 |
| 106 | 3 | fftLargeWaveDisplRead | 0 | 0x15 | 2 |
| 107 | 3 | fftGradients0 | 0 | 0x15 | 0 |
| 108 | 3 | fftGradients1 | 0 | 0x15 | 0 |
| 109 | 3 | physWavesNext | 0 | 0x15 | 0 |
| 110 | 3 | physWavesNorm | 0 | 0x15 | 0 |
| 111 | 3 | particlePerConfigData | 0 | 0x15 | 1 |
| 112 | 3 | particlePerConfig | 0 | 0x15 | 1 |
| 113 | 3 | particlePerDrawCall | 0 | 0x15 | 1 |
| 114 | 3 | defaultColorCopy | 0 | 0x15 | 0 |
| 115 | 3 | defaultDepthCopy | 0 | 0x15 | 0 |
| 116 | 3 | ssrMain | 0 | 0x15 | 0 |
| 117 | 3 | ssrBlurCurFrame | 0 | 0x15 | 0 |
| 118 | 3 | skyCubeMap | 0 | 0x15 | 1 |
| 119 | 3 | prevSpray | 0 | 0x15 | 2 |
| 120 | 3 | rainLastParticlePos | 0 | 0x15 | 2 |
| 121 | 3 | rainLastParticleVel | 0 | 0x15 | 2 |
| 122 | 3 | defaultNormals | 0 | 0x15 | 0 |
| 123 | 3 | scattVolumeDownsampleColor | 4 | 4 | 0 |
| 124 | 3 | scattVolumeDownsampleDepth | 4 | 4 | 0 |
| 125 | 3 | scattVolume | 4 | 4 | 0 |
| 126 | 3 | defaultColor | 2 | 4 | 0 |
| 127 | 3 | defaultDepth | 2 | 4 | 0 |
| 128 | 3 | rainCurrParticlePos | 3 | 4 | 0 |
| 129 | 3 | rainCurrParticleVel | 3 | 4 | 0 |
| 130 | 3 | curSpray | 3 | 4 | 4 |
| 131 | 1 | defaultColor | 0 | 0x15 | 0 |
| 132 | 1 | defaultDepth | 0 | 0x15 | 0 |
| 133 | 1 | imGuiSelectedTextureInUI | 0 | 0x15 | 2 |
| 134 | 1 | intermediate0 | 4 | 4 | 0 |
| 135 | 1 | intermediate1 | 4 | 4 | 0 |
| 136 | 1 | postCASScaledTex | 4 | 5 | 0 |
| 137 | 1 | postCASResultTex | 4 | 5 | 0 |
| 138 | 1 | postSeqMRT0 | 4 | 4 | 0 |
| 139 | 1 | postSeqMRT1 | 4 | 4 | 0 |
| 140 | 1 | postSeqMRT2 | 4 | 4 | 0 |
| 141 | 1 | postSeqMRT3 | 4 | 4 | 0 |
| 142 | 1 | postSeqMRT4 | 4 | 4 | 0 |
| 143 | 1 | postSeqMRT5 | 4 | 4 | 0 |
| 144 | 1 | postSeqMRT6 | 4 | 4 | 0 |
| 145 | 1 | postSeqMRT7 | 4 | 4 | 0 |
| 146 | 1 | postSeqMRT8 | 4 | 4 | 0 |
| 147 | 1 | ssrCopy | 3 | 0x15 | 4 |
| 148 | 1 | depthAfterTransparent | 3 | 0x15 | 4 |
| 149 | 1 | finalMRT | 3 | 0x16 | 0 |

---

## 5. The `IORecord` — 0x40 bytes

### 5.1 Layout (proved at the call site by disassembly)

`DefineRenderPassIO` (`0x141c3db80`) is called with **9 arguments**, all visible at
`0x141c3a244` / `0x141c3a290`:

```
RCX = engine           EDX = passId          R8  = io (16 bytes on the caller's stack)
R9D = a                [rsp+0x20] = b        [rsp+0x28] = c
[rsp+0x30] = name      [rsp+0x38] = __FILE__ [rsp+0x40] = __LINE__
```

e.g. the second record is literally
`MOV dword ptr [RSP+0x40],0x27f` / `MOV qword ptr [RSP+0x30],R14` / `MOV dword ptr [RSP+0x28],0x1`
/ `MOV dword ptr [RSP+0x20],0x15` → `(pass 0xb, a=0, b=0x15, c=1, name, line 0x27f)`.

| off | size | field | source | meaning / status |
|---:|---:|---|---|---|
| `+0x00` | 4 | `io[0]` | caller | dedup key part 1. Values seen: `0,1,2,3,4`. Dedup only fires when this is in `0..4` **and** `+0x08` matches. |
| `+0x04` | 4 | `io[1]` | caller | dedup key part 2 (copied, not compared) |
| `+0x08` | 8 | `io[2..3]` | caller | dedup key part 3 — compared as one `u64`. Non-zero in every record inspected. |
| `+0x10` | 4 | `a` | arg 4 | enum `{0,2,3,4}` — **NOT FOUND** (see §5.3) |
| `+0x14` | 4 | `b` | arg 5 | enum `{4,5,8,0x15,0x16}` — **NOT FOUND** (see §5.3) |
| `+0x18` | 4 | `c` | arg 6 | enum `{0,1,2,4,6}` — **NOT FOUND** (see §5.3) |
| `+0x1c` | 4 | — | uninitialised | never written by the ctor (decompiler reads dead stack) |
| `+0x20` | 8 | **`const char* name`** | arg 7 | **the resource name** — `"defaultDepth"`, `"ssrMain"`, `"modelMatrices"`, … This is the field that identifies the target. |
| `+0x28` | 8 | `const char* debugName` | hard-coded | always `"rd3d::CRenderEngine::DefineRenderPassIO"` (`0x1451e3d70`) — this is why per-pass names looked unrecoverable |
| `+0x30` | 4 | `__LINE__` | arg 9 | source line in `RenderEngine.cpp` (e.g. `0x27f`) |
| `+0x34` | 4 | — | uninitialised | |
| `+0x38` | 4 | `3` | constant | sentinel |
| `+0x3c` | 4 | `3` | constant | sentinel |

The record vector lives at `passRenderer->+0xd8` (begin) / `+0xe0` (end) / `+0xe8` (cap) and is
appended in 0x40-byte steps (`*(u64*)(lVar2+0xe0) += 0x40`), grown through `FUN_140c29410`.

### 5.2 Which field indexes the target table — the answer

**None of them.** The record carries a **name**, not an index. At bind time the pass renderer
(`FUN_141edfa10`, `CEffectFilePass12` range) walks the array in 0x40 steps
(`puVar21 = puVar21 + 8` qwords) and:

* reads `(char)record[0]` as a validity/enable flag,
* reads `qword@+0x10` as a **resolved texture pointer** — i.e. the engine **patches `+0x10`** after
  the record is created (this is why `+0x10` holds `a|b` at creation and a pointer at bind time),
* tests bit `0x40000000000` of `qword@+0x08` (= byte `+0x0d`, bit 2),
* reads byte `+0x0e` (top byte of `qword@+0x08`) as a 1/2/3 selector that picks the bound slot
  (`+0xb0` / `+0xb8` / `+0xc0` of the device state block),
* looks the record up in the manager's `+0x110` target list and compares against the currently
  bound target `pass+0x30d8` plus its `(state, subresource)` cache at `+0x30e0` / `+0x30e4`.

The name→id resolution (`FindIdByName`, `0x144221850`) is what turns `+0x20` into a target. Two
earlier agents failed because they looked for an index where the engine stores a string.

### 5.3 What `a`, `b`, `c` are — evidence and what remains open

Observed value space over all 149 records:

| `a` | distinct `b` | distinct `c` |
|---:|---|---|
| 0 | **`0x15` only** | 0, 1, 2 |
| 2 | 4, 5, 8 | 0, 2, 6 |
| 3 | 4, 5, 0x15, 0x16 | 0, 4 |
| 4 | 4, 5 | 0 |

Facts:
* `a=0` **always** pairs with `b=0x15` (21) — a correlation that rules out "`b` is a per-resource
  format": the same resource appears as `(0,0x15,0)` *and* `(2,4,0)` / `(3,4,0)` (e.g.
  `defaultColor`, `defaultDepth`, `shadowMapDepth`), so `b` cannot be the resource's format.
* `a=0` records are the "producer/declaration" of a global target, `a=2` a read, `a=3` a
  read-write/render-target use, `a=4` a UAV use — consistent with the four bind categories in the
  consumer, but the numeric mapping is **not** proven.
* `b=0x15`/`0x16` are **not** usable as `EFormat` here (`0x15 = R32_UINT`, `0x16 = R16G16F`); they
  behave like a *size/usage class*, and `4`/`5`/`8` behave like a *subresource or slot* class.
* `c` behaves like a *subresource / array-slice / mip* selector (`0`…`6`).

⇒ **`a`, `b`, `c` semantics: NOT FOUND.** They are written verbatim, are not consumed by any code
path I could reach without decompiling `CEffectFilePass12` (out of scope), and no enum table in
`.rdata` covers their value ranges. The one thing that is certain is that they are **not** target
indices (the value ranges are far too small and inconsistent with the 75/29 name sets).

---

## 6. Resize behaviour

Entry points, in order of the call graph:

1. **Per-target resize — `0x144221a60`**
   ```
   if (w && h) {
     m = max(w,h);
     bucket = (m-1) / mgr->0x100;                    // 0x100 = 256 size buckets
     maxForBucket = FUN_1423c7790(mgr, (m-1) % 0x100);   // per-bucket max w/h
     realW = realH = (bucket+1) * mgr->0x100;        // rounded up
     if (realW > maxW || realW > maxH) {             // clamp to device max
        realW = min(w, maxW); realH = min(h, maxH);  // with aspect-preserving float math
     }
     node = insert(mgr->0x10 map, frameIdx);
     node->+0x14 = realW; node->+0x18 = realH;
     node->+0x1c = w;     node->+0x20 = h;           // logical size kept
     node->+0x24 = bucket;
     deviceCreate(device, id, name, realW, realH, 6, 3);
   }
   ```
   The old texture is **not** destroyed here; the id is stable and the device create replaces the
   resource in place (command id `0x1a`).

2. **Behaviour-driven update — `0x1442014f0`** (`CRenderTargetBehaviour::Update`)
   ```
   enabled = FUN_144217270();                       // global enable
   if (enabled != beh->+0x18) {                     // visibility changed
       SetInUse(mgr, beh->+0x14, enabled);
       if (!enabled || !beh->+0x08 || !beh->+0x0c)
            Release(mgr, beh->+0x10), beh->+0x10 = -1;
       else beh->+0x10 = Resize(mgr, beh->+0x08, beh->+0x0c);   // 0x144221a60
   }
   ```
   `beh` layout: `+0x08` logical w, `+0x0c` logical h, `+0x10` target id (`-1` = none),
   `+0x14` behaviour id, `+0x18` enabled.

3. **Frame tick — `0x144234330`**: iterates `mgr->0xd8` (behaviour list) and accumulates the frame
   delta into node`+0x28` (a decay/dirty timer), then updates the global target-size cache.
   The accumulator uses the magic divide `0x624dd2f1a9fbe77` (÷1000) — milliseconds.

4. **Scale**: the resolution scale is a *global*, not a manager field — `FUN_144234330` reads it from
   `FUN_1423c7920()+0x14` and multiplies the logical size by it before the bucketed resize.
   Dynamic-resolution changes therefore resize targets on the next tick. (The `1.0f` written at
   `mgr+0x90` is the name map's *load factor*, not a scale — confirmed by the ctor asm.)

**Not found:** a single "recreate everything" pass tied to swapchain resize. `CRenderTargetManager`
has no such method and no code references the singleton from `CDevice3D12::Reset` /
`SetupSwapChain` (the only singleton users are listed in §1.1). Targets are re-sized lazily from
the behaviour layer; the swapchain itself is `CFrameBuffer12` and is owned by the device.

---

## 7. MSAA

* MSAA is a **global engine setting**, not a per-target property:
  `FUN_141e98260` builds the shader define block and emits
  `RD_FX_VERSION`, `SHADER_QUALITY`, **`SHADER_AA_SAMPLES`**, **`MSAA_ENABLED`**,
  `DISABLE_EYE_ADAPTATION`, `SHADER_LEAN`, `ENABLE_TOOL_DEBUG_SHADERS`.
* The device enumerates supported sample counts once at create
  (`0x141d45b80`: `CheckFeatureSupport(4 = MULTISAMPLE_QUALITY_LEVELS)` for counts `0..0x20`,
  colour + depth format, results into `device+0x40`) — see `RD3D-DEVICE12.md`.
* Neither the 29-entry RTT table, the 46-entry format table, the 0x28-byte `RenderTargetsN` slot,
  nor the manager's descriptor nodes contain a sample-count field. `Resize` passes the constant
  pair `(6, 3)` which cannot be a D3D12 sample count (legal counts are 1/2/4/8/16).
* **`ResolveSubresource` does not exist in the binary** (no string, and no `ID3D12GraphicsCommandList`
  slot-`0x16`-style call reachable from the target code).
⇒ Per-target MSAA and any explicit resolve step: **NOT FOUND**. The evidence points at MSAA being
implemented entirely in shader code (the `MSAA_ENABLED` / `SHADER_AA_SAMPLES` defines) on
non-multisampled targets, i.e. a post-process AA, not hardware MSAA.

---

## 8. Barrier / state tracking

Barriers are **not** issued by the device layer and **not** by the target manager — they are issued
by the **pass renderer**, through a small state-cache API in the `0x141cdd…` range:

```
pass+0x30d8 : currently bound texture   (init 0)
pass+0x30e0 : current abstract state    (init -1)
pass+0x30e4 : current subresource       (init 0)
```

From `FUN_141edfa10` (bind loop):

```c
if (tex != pass->0x30d8 || state != pass->0x30e0 || sub != pass->0x30e4) {
    if (pass->0x30d8) { FUN_141cdd310(); FUN_141cdd200(); }   // end previous / flush
    pass->0x30d8 = tex; pass->0x30e0 = state; pass->0x30e4 = sub;
    if (FUN_141cdd150(tex, state)) {                          // begin transition
        if (!FUN_141cdd240(..., sub)) FUN_141cdd200();
    }
}
...
if (pass->0x30d8) { FUN_141cdd310(); pass->0x30d8 = 0; pass->0x30e0 = -1; }
```

* `state` is an **abstract engine enum** (`0,1,2,3` observed), not a raw `D3D12_RESOURCE_STATES`;
  `FUN_141cdd150` is the translator (same design as the render-state remapper `DAT_1451f39a0`
  documented in `RD3D-SHADERS.md` §8).
* So: **yes, there is per-target state tracking**, but it lives in the *pass* object (last-bound
  target + state + subresource), not in `CRenderTargetManager` and not per target. A target bound
  by two different passes is re-transitioned by each pass.
* `ResourceBarrier` never appears as a literal; the actual `ID3D12GraphicsCommandList` call is
  inside `0x141cdd…`, which is outside this dossier's scope (`CDevice3D` core).

---

## 9. Pass → target wiring (what this unlocks)

`RegisterPasses` (`0x141c389b0`, 70 registrations) and `DefineAllRenderPassIO`
(`0x141c398e0`, 149 records) are now fully interpretable:

* a pass id (`0xb` Z-prepass, `2` opaque, `3` transparent, `4..7` shadow cascades, `8` reflection,
  `9` wave particles, `0xa` SSR, `0xd` SDSM, `0xe` vegetation, `0x10` ocean, `0x12` compute,
  `1` post) owns a 0x40-byte-record vector at `passRenderer+0xd8`;
* each record names one resource (`+0x20`) that the pass reads/writes, with a usage triple;
* the 75 distinct names are the engine's global named targets, resolved through the FNV-1a map;
* the 29 `RTT_*` names are the technique-facing aliases of a subset of those (e.g.
  `RTT_DEFAULT ↔ defaultColor`, `RTT_NORMALS ↔ defaultNormals`, `RTT_SHADOW ↔ shadowMapDepth`,
  `RTT_SSR ↔ ssrMain`, `RTT_SSR_BLUR ↔ ssrBlur0`, `RTT_SKY_CUBEMAP ↔ skyCubeMap`,
  `RTT_WATER_REFLECTION ↔ waterReflect`, `RTT_DEFAULT_DEPTH_COPY ↔ defaultDepthCopy`,
  `RTT_PHYSICAL_WAVES_COLOR_0/1 ↔ physWavesCur/Next`, `RTT_WATER_PARTICLES ↔ curSpray/prevSpray`,
  `RTT_SCATTERING_VOLUMES ↔ scattVolume`). Those pairings are **inferred from semantics + the
  format/usage triples**, not from a table — see NOT FOUND.

---

## 10. NOT FOUND

| item | why / evidence |
|---|---|
| per-target `DXGI_FORMAT` for the 29 `RTT_*` indices | No 29-entry descriptor table exists. The only 4 readers of the RTT table are the technique parser/serialiser/debug overlay. The format lives in the effect-file data (RDA), keyed by the same 0..28 index (`FUN_141e30890` → `FUN_14009c2d0`). |
| size rule / divisor for the 29 `RTT_*` indices | Same reason: size comes from the name→descriptor registry (`FUN_14421f370`, `DAT_1462d8218`) which is populated from data. |
| mip count / array size / sample count per target | No field for any of these exists in the 0x28-byte `RenderTargetsN` slot, the 0x40-byte `IORecord`, or the manager's descriptor node. `Resize` passes the unexplained constant pair `(6, 3)` to the device create. |
| clear values | No clear-value constant, colour, or `ClearRenderTargetView`/`ClearDepthStencilView` call is reachable from the target manager, the RTT table, or the IORecord builder. |
| exact meaning of `IORecord` `a`/`b`/`c` (`+0x10/+0x14/+0x18`) | Value ranges tabulated (§5.3); they are provably *not* target indices, and no consumer in scope decodes them. The consumer is `CEffectFilePass12` (other agent's scope). |
| exact `RTT_* ↔ resource-name` alias table | Only semantically inferred pairings (§9). No table in the binary maps index 0..28 to an `IORecord` name. |
| swapchain-resize → target-recreate hook | No reference from `CDevice3D12::Reset`/`SetupSwapChain` to `DAT_1462daf30`; resize is behaviour-driven. |
| hardware MSAA / `ResolveSubresource` | No string, no reachable resolve call; MSAA is a shader define. |
| `rd3d` symbol for the manager class | Only the ImGui title `"RenderTargetManager"` and the unrelated script-registry strings `"RenderTargetContainer"` / `"CRenderTargetBehaviour"` exist. The C++ class name is not logged, so `CRenderTargetManager` is a *descriptive* name. |


