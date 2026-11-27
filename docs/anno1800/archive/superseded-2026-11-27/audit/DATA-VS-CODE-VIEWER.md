# Data vs code — the viewer's remaining literals

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (doc)
Supersedes: -        Superseded by: -

Audit of every numeric literal under `src/` that is still **unproven for a game or render value**, and
of the unproven literals in the largest view files. Investigation only: **no file under `src/`, no
`docs/anno1800/engine/INDEX.md` and no `docs/anno1800/engine/ENGINE-DATA-VS-CODE.md` was modified.**
The companion table is [data-vs-code-viewer.tsv](data-vs-code-viewer.tsv).

Date: 2026-11-08. Game: Anno 1800 (`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`), exe
image base `0x140000000`.

---

## 1. Sample

| what | how | size |
|---|---|---|
| `*.cs` under `src/` | `tools\PredefinedTrace` rerun over the current tree | **445 files**, 517 numeric literals |
| the committed report | `docs/anno1800/audit/PREDEFINED-VALUES.md`, generated 2026-11-07 12:20 | 74 files with a literal, 360 literals, 3 "unproven game/render" |
| named large files | read in full (line counts below) | 21 files, 11,795 lines |
| `HARDCODE-AUDIT.md`, `HARDCODE-CORE.md`, `HARDCODE-VIEWER-REST.md`, `HARDCODE-AUDIT-TABLES.md` (P0–P3), `INVENTED-AUDIT.md` | read | 5 documents |
| exe evidence | `python tools\annore\re\exe_bytes.py … --disasm/--f32` | **16 addresses** in 12 checks, all at an instruction boundary |

Files read in full for this audit: `Dx12Viewer.cs` (1,282), `Dx12Viewer.Frame.cs`, `Dx12Viewer.Textures.cs`,
`Dx12Viewer.Terrain.cs` (1,442), `Dx12Viewer.Props.cs`, `Dx12Viewer.Input.cs`, `Dx12Viewer.Diagnostics.cs`,
`Dx12Viewer.PostEffects.cs`, `SkyPass.cs` (665), `SkySphereMesh.cs`, `ShadowPass.cs` (579),
`TerrainHeightPages.cs` (172), `TerrainHeightPages.Sampling.cs` (131), `TerrainGritMap.cs` (331),
`AmbientSettings.cs` (406), `Win32Window.cs` (302), `Win32Window.Menus.cs` (407), `TerrainBakeTargets.cs` (306),
plus the three files the brief flags (`IslandEditor.Dds\Program.cs`, `RdaFileSystemIndexFile.cs`,
`IslandPlacementAssets.cs`) and the line-level context of every other row in the TSV.

**Limits of the sample, stated.** The tools classify *named* values (`const`, `static readonly`,
`name = literal`). Inline literals inside expressions are only covered where they sit in a file that was
read in full, or where an existing audit already recorded them. The TSV therefore contains **every
trace-reported unproven value** plus **every literal in the 18 named files that is not plainly device,
format or UI state**; it is not a claim that no other inline literal exists elsewhere in `src/`.

---

## 2. The committed report is stale, and its three "game values" are code shape

`docs/anno1800/audit/PREDEFINED-VALUES.md` was generated on 2026-11-07 12:20. The tree has changed since:
`src/` now holds **445** `*.cs` files, and the report's "files" row counted the 74 files that contain a
literal at all. `Dx12Viewer.cs` has been split into partials (`Dx12Viewer.Frame.cs`, `.Textures.cs`,
`.Terrain.cs`, `.Props.cs`, `.Input.cs`, `.Diagnostics.cs`, `.PostEffects.cs`, `.Overlay.cs`,
`.Pipelines.cs`) on 2026-11-08 13:43. Several citations inside the sources still point at line numbers
from the pre-split file (e.g. `ShadowPass.cs:97,100` cite `Dx12Viewer.cs:1646-1652` / `:1780-1789`, but
the file is 1,282 lines long and the prop layout lives in `Dx12Viewer.Props.cs`).

Rerunning the same tool over the current tree gives:

| | committed 2026-11-07 | rerun 2026-11-08 |
|---|---:|---:|
| numeric literals | 360 | 517 |
| cited | 181 | 245 |
| code shape | 176 | 233 |
| UNPROVEN game/render value | 3 | 39 |
| files with a literal | 74 | 121 |

The three still listed as UNPROVEN game/render values in the committed report are **all code shape**,
not game values. Verdict, with the code that proves it:

| file:line | literal | verdict | why (quoted code) |
|---|---|---|---|
| `src/IslandEditor.Dds/Program.cs:255` | `50` | **code-shape** — report sample cap | `private const int FailureSampleLimit = 50;` under `// Report cap: a tool output rule, not a game value. The count of failures is always printed; / only the per-file lines are sampled.` (`:253-254`). Nothing reads it as a value: it bounds a `foreach` over failure lines in the tool's Markdown report. |
| `src/IslandEditor.Formats/Archive/RdaFileSystemIndexFile.cs:15` | `1` | **code-shape** — this tool's own cache-file version | `private const int Version = 1; // layout of the cache file written by Write`, with `Magic = "RDAFSIDX"` (`:13`). Written at `:21`, compared at `:59`; a mismatch makes `Read` `return null` (`:61`) and the index is rebuilt from `file.db`. No shipped file carries this number. |
| `src/IslandEditor.Sequence/IslandPlacementAssets.cs:44` | `64` | **code-shape** — reference-walk guard | `private const int MaxChainFiles = 64;` under `/// <summary>Bounds the reference walk so a malformed document cannot loop.</summary>` (`:43`), used once: `while (pending.Count > 0 && files.Count < MaxChainFiles)` (`:659`). Not a game value. One defect: when the cap trips, the remaining references are dropped **without a line** (see §6). The committed report and the brief say `:43`; the constant is on `:44` in the current file. |

The rerun's 39 rows are the same phenomenon at scale: the tool's `Shape` regex does not know the words
`Version`, `Sample`, `Buckets`, `Slot`, `Meta`, `Storage`, `Click`… **38** of the 39 are layout, format,
log-cap or UI state and **one** is an engine constant (`DecalPropType = 5`, verified in §4). The one
live invented render value the rerun does *not* list is `Dx12Viewer.Frame.cs:183` (§6), because the
line is an assignment and the tool treats assignments as state. The classification work is in
[data-vs-code-viewer.tsv](data-vs-code-viewer.tsv), row by row.

---

## 3. Categories

Exactly the six the brief defines (plus `open`, which is not a category but a §7 entry):

| category | means | required evidence in the `source` column |
|---|---|---|
| `data` | the value is a field/value of a shipped file or shader | `<file>\<member>` + field, or `<shader>:<line>` |
| `engine-default` | the exe uses it **only when the data omits the field** | `0x… <instruction>` that applies the default |
| `engine-constant` | an immediate/global the data never overrides | `0x… <instruction>` + the value, or the table address + slot |
| `viewer-rule` | derived from the frame or the device, never a shipped value | the derivation (viewport, device mode, format, …) |
| `code-shape` | buffer, stride, capacity, timeout, state, log cap, format offset, UI/process constant | the comment/consumer that makes it shape |
| `missing-data` | a shipped field the viewer should read and does not | file + field, and the shipped consumer line |

A *neutral identity* (0 / 1 / identity matrix) is not a seventh category: it is recorded under whichever
category the value it stands in for has, and the run must print `RenderOmission` / `NOT FOUND` before it
is used. Field initialisers that are always overwritten from data before first use are `code-shape`
(state), and are noted as such.

---

## 4. Exe evidence (every address checked at an instruction boundary)

`python tools\annore\re\exe_bytes.py "<exe>" <va> --disasm N` (or `--f32`). Every address below decodes to a
well-formed instruction or a float; none is mid-instruction.

| address | instruction / value | proves |
|---|---|---|
| `0x141e9dbce` | `mov dword ptr [rbx + 0x1e8], 0x800` (and `0x141e9dbc4` for `+0x1e4`) | `ShadowPass.MapSize = 2048` is the engine's final constructor value |
| `0x141e9dac0` / `0x141e9daca` | `mov dword ptr [rbx + 0x1e4], 0x600` / `[rbx + 0x1e8], 0x600` | the **same** constructor writes 0x600 first and 0x800 260 B later — the citation in `ShadowPass.cs:39` names the function head, not the writing instruction |
| `0x141ea0604` / `0x141ea060e` | `mov eax, dword ptr [r14 + 0x1e4]` / `[r14 + 0x1e8]` → stored into the descriptor | the shadow descriptor copies exactly those two fields (`ShadowPass.cs:41-42` confirmed) |
| `0x14f993842` | `cmp dword ptr [rdi + 0x24], 0x5000000` (+ `jle 0x14f99394f`) | `Dx12Viewer.EngineResidencyBudget` 80 MiB = `0x5000000` |
| `0x14550da78` | `f32 2.200000047683716` (`0x400ccccd`) | `AmbientSettings.Gamma = 2.2f` |
| `0x14550d700` | `f32 0.5` | `CoarseHeightSampler.TexelsPerWorldUnit` 2 texels/WS (0.5 WS/texel) |
| `0x14550de70` | `f32 256.0` | the `256` normalisation in the shipped `cNormalScale` |
| `0x14550f3d0` | `f32 0, 1, 0, 1` | the single-partition shadow division `{0,1,0,1}` (`ShadowPass.cs:23`) |
| `0x141da64db` | `mov eax, 0x270f` (+ `cmovne edx, eax` at `0x141da64e0`) | `Dx12Viewer.Terrain.cs EngineBakeLimitBypass = 9999` |
| `0x1451f17f0` + 8·5 | 9-entry pointer table: `[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal [6] Terrain [7] Decal Detail [8] Impostor`; slot 5 → `0x1451e8d14 "Decal"` | `Dx12Viewer.Props.cs DecalPropType = 5` is an index into the engine's own table |
| `0x141d4627e` | `mov dword ptr [rbx + 0x23c], 2` (inside `CDevice3D12::SetupSwapChain` `0x141d461d0`) | `Dx12Viewer.FrameCount = 2` matches the engine's swap-chain buffer count |
| `0x141d60fda` | `movss xmm0, dword ptr [rip + 0x37ac886]` | instruction boundary confirmed; the value it loads was **not** established, so it is not used as evidence here |

Not verified, and therefore not used as evidence below: `0x141e98a02` (the code calls it
`MSAA_ENABLED / AA_SAMPLES`; the six instructions read `[rax+0x60]` and branch, which is a *lead*, not
proof), `0x141e59b0` (`RENDERENGINE_SET_CLEARCOLOR`; the bytes at that address are a `push`/`pop`
thunk in `.xtext`), `0x141ee6030` and `0x141e678a0` (the `cDarkeningFactor` / `cGammaAdjust` = 1.0
claims made in-file and in `Dx12Viewer.PostEffects.cs:43-53`), `0x141ebc8b0` (425,984 B slice set) and
`0x141dd…` (`FUN_141dd4610`, `CHeightPage`).

---

## 5. Per-file result

`n` = literals examined in that file for this audit. "Game value" = `data` / `engine-default` /
`engine-constant` / `viewer-rule` / `missing-data`.

| file | n | game value | code-shape | verdict |
|---|---:|---:|---:|---|
| `Rendering/Dx12Viewer.cs` | 12 | 2 | 10 | `EngineResidencyBudget` is the engine's 80 MiB (`0x14f993842`); `ClearColor` is a labelled viewer rule. `_cliffSlope = 2f` (`:390`) is a **dead invented initialiser** — always overwritten from `<CliffSlope>` (`Dx12Viewer.Terrain.cs:1182,1191`); the shipped value is `0.150000` in `terra_01.xml:10` (as recorded in `INVENTED-AUDIT.md` §P1-1; not re-extracted here). |
| `Rendering/Dx12Viewer.Frame.cs` | 3 | 2 | 1 | `Vector3.One` / `Vector3.Zero` at `:183-184` are a live invented ambient/diffuse pair (see §6). `1e-8f` at `:93` is a frustum-plane epsilon. |
| `Rendering/Dx12Viewer.Terrain.cs` | 5 | 3 | 2 | `425984` (slice set) and `0x270f` (bake-limit bypass) are engine constants; `256f` in `BakedTexSize / 256f` is the shipped shader's own divisor (`terrain.fxh:907-916`). |
| `Rendering/Dx12Viewer.Textures.cs` | 0 rows | — | — | read in full; every literal is a DDS header offset/magic, DXGI format id, block size or CBV/SRV slot. `_irradianceLerp ?? 0f` and `_environmentRotation ?? 0f` are neutral identities reported by the caller. |
| `Rendering/Dx12Viewer.Props.cs` | 1 | 1 | 0 | `DecalPropType = 5` is engine-constant (`0x1451f17f0` slot 5). |
| `Rendering/Dx12Viewer.Input.cs` | 1 | 0 | 1 | `ClickSlopPixels = 3` is a labelled viewer input rule (`:191`). |
| `Rendering/Dx12Viewer.Diagnostics.cs` | 1 | 0 | 1 | `GpuMarks = 9` = the 8 named spans + the closing mark (`:101`). |
| `Rendering/Dx12Viewer.PostEffects.cs` | 0 rows | — | — | read in full; the post constants are the neutral 1 or the shipped `<Exposure>` chain, and each unrecovered producer prints `RenderOmission` (`:56-59`). |
| `Passes/SkyPass.cs` | 5 | 1 | 4 | `ScatteringRegisterCount = 28` is `constants_scattering.fxh:18-33` (0x70 B). `FrameCount = 3` **contradicts** its own comment (`= Dx12Viewer.FrameCount`, which is 2). |
| `Passes/SkySphereMesh.cs` | 2 | 2 | 0 | `48 × 24` is a labelled viewer tessellation choice, printed as `RenderOmission` at `SkyPass.cs:492`. |
| `Passes/ShadowPass.cs` | 11 | 8 | 3 | `MapSize 2048` engine constant (`0x141e9dbce`); six values are shipped `shadow.fx` / `functions_shadow.fxh` lines; `MapFormat` is an acknowledged UNKNOWN printed as an omission; the two strides and `RootConstantDwords` are viewer layout. |
| `Passes/TerrainBakeTargets.cs` | 3 | 1 | 2 | `EngineBakeMips = 3` is the engine's descriptor value (`ENGINE-TERRAIN-BAKE-ARRAYS.md §1.3`); the rest are D3D12 alignment and byte sizes. |
| `Terrain/TerrainHeightPages.cs` | 0 | — | — | pure documentation; every page number comes from `rd3d.data`. |
| `Terrain/TerrainHeightPages.Sampling.cs` | 4 | 2 | 2 | `* 256f - 128f` is the shipped `UnpackTerrainHeightSample`; `255f` and `0.5f` are UNORM and texel-centre arithmetic. |
| `Terrain/TerrainGritMap.cs` | 3 | 0 | 3 | BC5 block edge 4 / 16 B and the embedded 128-byte DDS header are format constants; the island's ratio is derived from `Terrain/GritMapWidth` vs `GritMap2/width` and *rejected* when it is not 4. |
| `Environment/AmbientSettings.cs` | 5 | 4 | 1 | `Gamma 2.2` is `0x14550da78`; `Sunrise 0.25` / `Sundown 0.75` / `1/13` are `functions_pbr_lighting.fxh:21-36`; `0.5f` at `:345` is a neutral identity for a non-finite time. |
| `Window/Win32Window.cs` | 6 | 0 | 6 | initial window position, min track size, mouse button ids, Win32 word masks — all UI/API. |
| `Window/Win32Window.Menus.cs` | 2 of 23 | 0 | 2 | menu command ids `1000…2000+`, allocated by this tool (the range is listed by its endpoints; the trace reports 23 literals). |
| `IslandEditor.Dds/Program.cs` | 1 | 0 | 1 | report sample cap (see §2). |
| `Formats/Archive/RdaFileSystemIndexFile.cs` | 1 | 0 | 1 | own cache version (see §2). |
| `Sequence/IslandPlacementAssets.cs` | 1 | 0 | 1 | walk guard (see §2). |
| 12 further files in the rerun's unproven list | 32 | 0 | 32 | `.rdm` descriptor/meta offsets (`RdmMesh.*`, `RdmBounds`), the prop cbuffer slot table (`PropConstantLayout`), log caps (`Log`), exit codes (`ViewerApp`), audit caps (`IslandDataAudit`, `IslandScaleAudit`), `180/π` (`PlacementCsv`, `ObjectInspector`), `WaterPass` cbuffer size. |

Full row-level detail, with the exact `file:line` and literal text, is in
[data-vs-code-viewer.tsv](data-vs-code-viewer.tsv) (**100 rows**: 74 `code-shape`, 13 `data`,
7 `engine-constant`, 4 `viewer-rule`, 2 `missing-data`). No `engine-default` row exists on the inspected
paths: every default the viewer applies either comes from `maindata` or is a neutral identity, and both
cases print before use.

---

## 6. What must change

Ordered by what can change a pixel first. None of these were changed by this audit.

**Status 2026-11-08, re-checked against `src/`:** items 1, 2, 3, 5 and 6 are done (`_ambientShare`/`_diffuseShare`
upload unconditionally, `_cliffSlope` has no initialiser, `SkyPass.FrameCount` derives from `Dx12Viewer.FrameCount`,
the citations point at the split files, `ShadowPass.MapSize` names `141e9dbc4`/`141e9dbce`). Item 4 is done:
`ReadGraphic` prints `NOT FOUND` and returns `UnreadReferences`. Item 7 is done: the words are in
`tools/PredefinedTrace` and `PREDEFINED-VALUES.md` is regenerated. The tool still files assignments as state.

1. **`Dx12Viewer.Frame.cs:183` — `Vector3 ambient = _hasLight ? _ambientShare : Vector3.One;` is an
   invented white ambient, and it contradicts the line the run prints.**
   `TerrainBuilder.Ambient.cs:55` prints `RenderOmission  light colours: the global ambient graph did
   not resolve; using the proven structure with ambient 0 / diffuse 1`, and the field defaults are
   `_ambientShare = Vector3.Zero` / `_diffuseShare = Vector3.One` (`Dx12Viewer.cs:386-387`). When only
   `<LightDirection>` is missing the shader instead receives ambient `(1,1,1)` and diffuse `(0,0,0)`.
   The shipped shading takes the two colours independently of the direction
   (`functions_pbr_lighting.fxh:54` `diffuse = EnvIrradiance(...)·diffuseColor·cLgtAmbient`, direction
   only in `functions_lighting_base.fxh:1006`), so the `_hasLight` coupling is not needed: upload
   `_ambientShare` / `_diffuseShare` unconditionally. This is the same defect `INVENTED-AUDIT.md`
   §P1-3 recorded, and it is live again after the partial split.
2. **`Dx12Viewer.cs:390` — `private float _cliffSlope = 2f;`** is a plausible invented number (13× the
   shipped `<CliffSlope>0.150000</>`, `terra_01.xml:10`, per `INVENTED-AUDIT.md` §P1-1) that survives
   as an initialiser. Both branches of `CreateCliffTexture` overwrite it (`Dx12Viewer.Terrain.cs:1182`
   `0f`, `:1191` `cliff.Slope`, which `TerrainMaterialColors.LoadSlopeLayer` reads from
   `FloatLeaf(..., "CliffSlope")`), so it paints nothing today; delete the initialiser (or set `0f`) so
   a future early read cannot pick it up.
3. **`SkyPass.cs:53` — `private const int FrameCount = 3;`** directly above a comment that says "The
   value must stay equal to `Dx12Viewer.FrameCount`", which is `2` (`Dx12Viewer.cs:30`). Either derive it
   from `Dx12Viewer.FrameCount` or fix the comment; a false invariant in a comment is how a slot tear
   gets introduced later.
4. **`IslandPlacementAssets.cs:44` — the walk guard drops references silently.** When `files.Count`
   reaches `MaxChainFiles` the loop ends (`:659`) and the unresolved children are neither reported as
   `Missing` nor as `NotDrawable`; the placement simply loses assets. Print one line (or add to
   `graphic.Missing`) when the cap trips. Code shape, but a silent truncation on the data path.
5. **Stale citations after the 2026-11-08 split.** `ShadowPass.cs:97,100` cite
   `Dx12Viewer.cs:1646-1652` / `:1780-1789`; the file is 1,282 lines and the layouts are now in
   `Dx12Viewer.Frame.cs` / `Dx12Viewer.Props.cs`. `Dx12Viewer.cs:398-400` says the two post constants
   "are UNKNOWN", while `Dx12Viewer.PostEffects.cs:43-53` says they are verified `1.0` at
   `0x141ee6030` / `0x141e678a0`. Re-point both.
6. **Make the citation for `ShadowPass.MapSize` exact.** `:39` names `141e9da70` (the constructor head).
   The writing instructions are `0x141e9dbc4` / `0x141e9dbce`; the same constructor writes `0x600` at
   `0x141e9dac0` / `0x141e9daca` first. Naming the instruction is what makes the value auditable.
7. **Regenerate `docs/anno1800/audit/PREDEFINED-VALUES.md`** and teach `tools/PredefinedTrace` the words
   `Version`, `Sample`, `Buckets`, `Slot`, `Meta`, `Storage`, `Pixel`, `Click`, `Mips`, `Bypass` (all
   already `code-shape` in the TSV). Until then the committed report's headline "3 UNPROVEN game/render
   values" is wrong in both directions: it lists three code-shape values and misses the one real defect
   (`Dx12Viewer.Frame.cs:183`), which its heuristic files as shape because the line is an assignment.
8. **Nothing needs to change for the two other flagged values.** `IslandEditor.Dds\Program.cs:255` and
   `RdaFileSystemIndexFile.cs:15` are already documented in-file as tool rules; the fix is the report,
   not the code.

---

## 7. Open — not decided here

| question | what was examined | state |
|---|---|---|
| Is `ShadowPass.MapFormat = D32_Float` the engine's `RT_SHADOW_DEPTH` format? | `ShadowPass.cs:46-53`; the descriptor build at `0x141ea05d0` leaves both candidate slots self-consistent and the create call is an indirect virtual. | **UNKNOWN**, printed as a `RenderOmission`. Not a data value either way: the format is a device/engine choice, not a field of `maindata`. |
| Do `CDarkeningFactor` / `CGammaAdjust` equal 1.0 in the engine? | In-file claims `0x141ee6030`, `0x141e678a0` and `PostEffects.cs:43-53`; this audit did not disassemble either address. | **UNVERIFIED here**; the neutral 1 is uploaded and reported. |
| What does `0x141e98a02` read? | 6 instructions (`mov esi,[rax+0x60]`, `test`, `je`, then a size computation). Called `MSAA_ENABLED / AA_SAMPLES` in `ChooseMsaaSamples`. | **LEAD only** — the read is real, the meaning is not established by these instructions. The viewer's choice (1×, neutral, omission printed) does not depend on it. |
| Is there a shipped field the viewer should read but does not (`missing-data`)? | Checked the two candidates. Slush: `SlushDiffuseTexture`/`SlushNormalTexture`/`SlushHeightTexture`/`SlushTiling` are shipped and parsed by the engine, but `BlendTerrainSlush` has no caller and `cSlush*` are `[unused]` in `06_psTerrain.asm:126-128` (`ENGINE-TERRAIN-SURFACE.md` §7) — a viewer that drew slush would be drawing a sibling permutation, so **not** a gap. `<TerrainCacheSizeFactor>`: already read (`Dx12Viewer.Terrain.cs:195-204,1292`). AA / VSync: user settings, not `maindata`; the code prints that. | **none found** on the inspected render path. The one `missing-data` row in the TSV is `Dx12Viewer.Frame.cs:183`, where the shipped ambient/diffuse graphs are read and then discarded when `<LightDirection>` is absent. |
| Is the `2f` in `_cliffSlope` ever observable? | All writes: `Dx12Viewer.Terrain.cs:1182/1191`, read at `Dx12Viewer.Frame.cs:208` (frame constants). `CreateCliffTexture` runs in `Initialize` before the first frame. | **No** on the current call order; kept in §6 as a latent value, not a live one. |
| `EngineSliceSetBytes = 425984` | Cited to `FUN_141ebc8b0`; `ENGINE-TERRAIN-BAKE-ARRAYS.md` §1.3 gives the four-array table that sums to it: Diffuse 512² × 3 mips and Normal 512² × 3 mips at 0.5 B/texel = 172,032 B each, Height 256² × 2 mips and Spec 256² × 2 mips = 40,960 B each. | **Consistent with that table; not disassembled or recomputed from the exe here.** |
