# Anno 1800 — `Anno1800.exe.bndb` full coverage analysis: what the project has and what it is missing (2026-11-29)

Game: **Anno 1800** only. Scope: the analysed `tools/Anno1800.exe.bndb` and the project tree of
2026-11-29 13:00. This is evidence: it records what one session measured, and it is not edited later.

Evidence classes used below:

- **DB** — measured in this session through Binary Ninja's MCP (`tools/annore/bn_step.py`, `view_1`).
- **EXE** — measured from the installed `Anno1800.exe` bytes (`tools/annore/re/exe_bytes.py`,
  `Get-FileHash`).
- **SRC** — read in this tree (file:line).
- **DOC** — quoted from `docs/anno1800/**`; the quoted document's own label (CONFIRMED / INFERRED)
  is named where it matters.
- **RUN** — the 300-island render gate of 2026-11-29 (`%TEMP%\lead-cloth-gate\gate.csv` and its 300
  per-island logs) or the reader gate of the same day.

---

## 0. Verdict

1. **The database is complete and is the shipped build.** 349,785 functions, 443,421 symbols,
   6,079,659 strings, 1,317,345 data variables, analysis `IdleState`. Its bytes and the installed
   executable agree (same SHA-256; the first 16 bytes at `0x141dcb800` are identical in BN and in the
   file).
2. **The function census is closed.** All 279,568 `.pdata` entries are covered, plus 135,310 functions
   with no unwind entry. The 1,000-function engine partition is exhausted: **42 opcode-labelled +
   958 identified (271 `confirmed`, 687 `structure`) + 0 unlabelled**.
3. **What the project is missing is therefore not functions.** It is **renderer features and data
   consumers**. The engine registers 26 renderers and 70 pass sites; the viewer has **no pass at all
   for 4 of them** (streets, SSAO, light volumes/lens flares, environment/weather) and a **partial one
   for 7 more** (decals, cloth, water, particles, post, SDSM/cascades, distance cluster). Outside the
   renderer, §3.4 lists the open port/validator/UI/format items the living ledger already tracks.
4. **The largest missing feature that the gap ledger does not list is streets.** 32 of the 300
   rendered islands carry 10,687 non-zero `StreetMap/StreetID` cells (79 street ids). The engine
   draws them in two passes (`Streets (Z Pre-Pass)` and `Streets`) through `sub_141dcb800`, with
   `data/shaders/fx/street.fx` (96 compiled variants shipped; 18 in the runtime cache). The chain is
   **partly decoded** (`ANNO1800-23-READERS-CATALOG.md` §49): the map block storage, the `Street`
   asset reader, the `*.txt.bin` autotile layout (15/15 byte-exact) and the cell/neighbour graph are
   known. What is still missing is the **tile→vertex/UV builder** and the viewer pass; the viewer
   reads the grid only for the placement ledger and prints `PL-STREET`.
5. Also absent from the living ledger as rows: the engine's **transparent-model / prop / cloth
   passes**, **light volumes and lens flares**, the **environment / cloud / rain / snow pass**, and
   **`model_frame_cycle`**. The **camera-bound sun** has a ledger row but the code contradicts it:
   `UpdateCameraBoundLight()` is empty (`Dx12Viewer.Frame.cs:64-66`) while the ledger records the
   producer as HAVE.
6. **The working-tree gap ledger is stale in six places** — four rows had regressed to `MISSING`
   although the code contradicts them (`cPropTintTex`, `LocalDefines`, the `.rdp` reader, the
   wind/noise paths), and two features delivered after the last ledger pass are still marked missing
   (`model_glass`, `prop_decal_detail`). The rows are corrected in §6, together with the new rows.

---

## 1. Database identity and census (**DB**, **EXE**)

| field | value |
|---|---|
| database | `tools\Anno1800.exe.bndb`, 1,400,221,696 B, saved 2026-11-28 23:41 |
| analysed image | PE, x86-64, `windows-x86_64`, start `0x140000000`, end `0x15a056920`, entry `0x159a40020` |
| sections / segments | 20 / 36 |
| functions | **349,785** |
| symbols | **443,421** |
| strings | **6,079,659** |
| data variables | **1,317,345** |
| analysis state | `IdleState` (complete), `analysisModified: false` |
| installed `Anno1800.exe` | 430,808,600 B, SHA-256 `C323FD6BE31BEF2CFD30A80CC6585818BA01E99799DC48E47862AB5A150DA1E7` |
| `tools\Anno1800.exe` | same size and same SHA-256 |
| byte agreement | BN `0x141dcb800` = `89 54 24 10 4c 8b dc 55 56 57 41 56 49 8d 6b a1`; the installed file has the same 16 bytes at the same VA |

The database was produced from the same build the project reads; the `analysis/README.md` hash
(`c323fd6b…`) is the installed file's, and the copy in `tools\` matches it. No cross-build caveat
applies.

### 1.1 Function coverage

`docs/evidence/ENGINE-FUNCTION-INVENTORY.md` §13 records the join against the repo's
279,568-entry `.pdata` inventory: BN covers **all 279,568**, and adds **135,310** functions with no
unwind entry — 118,839 leaf/1-block, 9,961 thunks, 6,417 multi-block, 93 exported. 1,432 BN
functions have absurd extents and are listed separately as BN defects.

### 1.2 The engine partition

From `tools/annore/bn_queue_modules.py` (run 2026-11-29, same DB):

| bucket | count | share |
|---|---:|---:|
| engine survivors (`Components/*`) | **1,000** | 24.5 % |
| third-party survivors (`ExternalComponents/*`) | 471 | 11.5 % |
| unattributed | 2,609 | 63.9 % |
| **total survivors** | **4,080** | |

The 1,000 engine survivors are fully accounted for:

| bucket | count |
|---|---:|
| render-message opcode work functions (dispatcher-labelled) | 42 |
| identified in `docs/generated/anno1800-functions-identified.tsv` | **958** |
| unlabelled (`anno1800-functions-engine-unknown.tsv`) | **0** |

Of the 958 identified rows, **271 are `confirmed`** (the body fixes the behaviour) and **687 are
`structure`** (shape and constants proven, purpose inferred). The ledger is a map of the engine's
runtime object graph, not a specification: the address pass in
`docs/evidence/ANNO1800-ENGINE-LEDGER-CROSSREF-2026-11-29.md` found **1 of 958** addressed in `src/`
(`0x141d12120`), and no identified row names a shipped value, shader line or pass the viewer lacks.
That conclusion still stands: the 958 rows are helpers, not features.

### 1.3 Module attribution

The binary embeds **861** `D:\Projects\AnnoEngine\Source\…` / `C:\Projects\Anno7\Source\…` source
paths (the `anno1800-module-paths.tsv` rows); **264** 64-KiB windows map to a dominant module. By
embedded path count:

| module | paths |
|---|---:|
| `externalcomponents/ubiservices` (includes OpenSSL, harbourcommon) | 303 |
| `components/GameSession` | 285 |
| `ExternalComponents/ChromiumEmbedded` | 99 |
| `ExternalComponents/Storm` | 68 |
| **`Components/RenderEngine`** | **60** |
| `Components/RDSdk` | 16 |
| `Components/RDNet` | 8 |
| `Components/PlatformServices` | 6 |
| `Components/GameUI` / `GameClient` | 3 / 3 |
| `Components/ParserEngine` / `LocalFeedback` / `SoundEngine` | 2 / 2 / 2 |
| `RDBloomberg` / `Halo` / `TextEngine` / `ToolOneDefinitions` | 1 each |

The 60 renderer paths are the binary's own table of contents: terrain (`SessionTerrain`,
`TerrainIsland`, `StreamedTexture`), model/prop render contexts, cloth (`ClothEdgeTessellator`),
particles, distance cluster (`LowPolyData`), ghost, post-sequence compiler/lexer/parser, `MessageQueue`,
`RenderEngine`, `RenderInterface`, `Session`, `ConfigOptimizer`, `GPUInfo`, `NuggetsAPIImpl`,
`OutputWindow`, `BinkMovie`, `Aftermath`, `StatisticsManager`, `ShaderManager`, `SessionManager`,
`UndiscoveredManager`, `MiscRenderer`, and the DX12 resource/command layer.

---

## 2. Renderer coverage: 26 renderers, 70 pass registrations

The pass table is `ANNO1800-16-RENDERER-CORE.md` §5 (`70 sites / 91 records`; the document labels the
registration map **INFERRED** from decompilation). Three entries were re-read in BN this session and
are **CONFIRMED** here:

| callback | bytes | effect |
|---|---|---|
| `0x141c39330` | `BA 01 00 00 00 E9 …` | `mov edx,1; jmp sub_141dcb800` — `Streets (Z Pre-Pass)` |
| `0x141c395a0` | `BA 02 00 00 00 E9 …` | `mov edx,2; jmp sub_141dcb800` — `Streets` |
| `0x141c393f0` | `E9 …` | `jmp sub_141dc28d0` — `SSAO` |

`sub_141dcb800` is a real 1,592-byte, 85-block function (**DB**); `sub_141dc28d0` is 1,804 bytes
(**DB**). The two street thunks prove that the street renderer is a first-class engine pass, not a
decoded speculation.

### 2.1 The 26 renderers against the viewer (2026-11-29)

Status: **FXO/PORT** = drawn; **PARTIAL** = some content drawn, some missing; **MISSING** = no pass;
**NC** = no consumer in a loaded, fully discovered island (gameplay/editor/UI state) — an INFERRED
scope judgement, named as such.

| # | renderer (`ANNO1800-16` §5) | engine evidence (`ANNO1800-16` §8.E1 unless stated) | viewer status |
|---:|---|---|---|
| 0 | Models | `CMiscRenderer` `0x1451fcbe0` child `0x145206438` | FXO: `model_pbr`, `model_water`, `model_glass`, `model_decal`, cut-outs |
| 1 | Terrain | `0x01`, `141da4c90`, pass `141c39550` → `141de4c10` | FXO `terrain*`; PORT fallback remains |
| 2 | Props | `0x02`, `141d82980`, `prop_culler.fx` | FXO plant/simple-PBR/terrain/decal-detail; PORT for the rest |
| 3 | **Streets** | `0x03`, `141da4230`, `street.fx`, 6 material buckets, passes `0x141c39330` / `0x141c395a0` → `sub_141dcb800` | **MISSING** |
| 4 | Decals | `0x04`, `141d89970`, `141cf1f60(m,1/2,…)` | PARTIAL: terrain decal FXO; baked/vehicle/projected missing; before/after-street split missing |
| 5 | Cloth | `0x05`, `CClothRenderer`, `ClothEdgeTessellator` | PARTIAL: compiled draw at rest pose; no simulation, no edge tessellation |
| 6 | — | unused | — |
| 7 | **SSAO** | `0x07`, `141dc28d0`, 6-dispatch compute, `ambient_ssao.fx` | **MISSING** |
| 8 | Water / ocean | water manager; `water_ocean.fx` | PARTIAL: surface + shipped FFT chain; `cUnderwaterHeightMap` build OPEN |
| 9 | Inland water | `141e42270` / `141e42360`, `water_inland_water.fx` | FXO shipped pass + river flow map |
| 10 | Particles | `0x0a`, `CParticleRenderer`, `particle.fx` | PARTIAL: waterfalls/volume lines only; no general `.rdp` pass |
| 11 | Sky | `0x0b`, `141da2400`, `sky.fx` | FXO sky cube + PORT dome |
| 12 | Copy / post | `0x0c`, `141c396e0`/`141ee6030` | PARTIAL: fixed bloom/tone/LUT chain; optional effects not switched |
| 13 | GUI / ImGui / Phoenix | `0x0d` ImGui, `0x11` `CPhoenixRenderer` | NC: the viewer's overlay is its own tool, not the shipped UI |
| 14 | **Light volumes / flares** | `0x0e`, `0x1451fc890`, object `0x145208c28`, passes #51/#62 | **MISSING** |
| 15 | Debug | pass #32/#59 | NC |
| 16 | Ghost | `0x10`, `CGhostObject` (`0x145209bc0`), `ghost.fx` | NC: blueprint/hologram placement |
| 17 | Phoenix | `0x11` | NC: UI |
| 18 | Physics | `0x12`, `141ee2ff0`, "physics debug geometry (3 modes)" | NC: debug geometry only |
| 19 | Border lines | `0x13`, `0x141c74a10`, `BorderLineVtx` | NC: session border |
| 20 | Misc (arrows/build grid) | `0x14`, `0x141d90530` | NC: gameplay markers |
| 21 | **Environment / weather** | `0x15`, `141e33860`/`141e33e60`/`141e34290`/`141e34820` (cloud layer, rain, snow), fog/scattering volumes | **MISSING** (precipitation/cloud pass); scattering is PORT |
| 22 | Underwater | `0x16`, `141def770`; `underwater.xml` objects | NC: object positions are generated (class 9); viewer prints the omission (`WaterSettings.cs:138`) |
| 23 | Undiscovered | `0x17`, `CUndiscoveredManager` | NC: fog of war on a fully discovered island |
| 24 | SDSM / depth copy | shadow manager, `shadow.fx` | PARTIAL: one 2048² map, no partitions |
| 25 | Distance cluster | `0x19`, `LowPolyData`, `distance_cluster*.fx` | PARTIAL: geometry + PORT shader; shipped atlas tiles not uploaded |

---

## 3. The missing list, ranked by what a frame shows

### 3.1 P0 — visible in an ordinary island frame

| # | missing feature | engine evidence | data / count | viewer today |
|---:|---|---|---|---|
| 1 | **Streets / paths** | renderer `0x03`; `Streets (Z Pre-Pass)` `0x141c39330` mode 1, `Streets` `0x141c395a0` mode 2 → `sub_141dcb800`; `street.fx` (36,455 B; 96 compiled variants shipped, 18 in the runtime cache); `CStreetMap::BuildCursor 0x140c5fc00` scans the 16×16 block grid, and `ANNO1800-23-READERS-CATALOG.md` §49 decodes the map storage, the `Street` asset reader and the `*.txt.bin` autotile layout (15/15 byte-exact) | `WorldManager/StreetMap/StreetID` present 301/301; non-zero on **32/300** gate islands, **79** street ids, **10,687** cells (RUN) | no street generator, no street pass; `PL-STREET` prints each id as not drawn (`PlacementLedgerLog.cs:75,102`). The remaining decode piece is the **tile→vertex/UV builder** (the writer of the per-node vertex buffer at `node+0x70`); the segment group records and their bounds rebuild are `sub_141d0fa20`/`sub_141d0fc40` |
| 2 | **Cloth simulation** | `CClothRenderer 0x05`, `CClothEdgeTessellator 0x141c7c330`; `cloth.fx` | ShaderID 0 parts on **163/300** islands | compiled `cloth.fx` draw at the authored rest pose; `RO-CLOTH cloth.simulation`, no wind/gravity/collision |
| 3 | **Clustered point/spot lights** | `light` family; cluster buffer `cLightClusterBuffer`; 1,917 LIGHT blocks in `.cfg` | the viewer prints `RO-SHIPPED-CLUSTERS` on **168/300** islands | empty cluster buffer; night/interior lights absent |
| 4 | **SSAO + scene normals** | renderer `0x07`, `sub_141dc28d0`, `ambient_ssao.fx`, `cSSAOTex` | every island | no pass; `RenderQualityOptions.cs:135` says the Lighting tier is the SSAO preset and nothing reads it; plants/models run their normals pre-pass with colour masked and discard it (`Dx12Viewer.ShippedPlants.cs:148`, `ShippedModelPbr.cs:425`) |
| 5 | **Shadow cascades / partitions** | `141ea82a0` 3-partition builder, `shadow.fx` split rule; `RT_SHADOW_DEPTH` 2048² atlas | every island | one AABB-fitted 2048² map; `CascadeOverlapFactor` is carried but unused; Arctic SSS blocked (`terrain.arcticSss`) |
| 6 | **General particle pass** (smoke, fire, dust) | `CParticleRenderer 0x0a`, `particle.fx`, reader `FUN_141edac80` | 307 `.rdp` files | waterfalls/volume lines only; general `.rdp` pass missing |
| 7 | **Transparent passes and sort** | #41 `Transparent Models before Water`, #47 `Transparent Models`, #48 `Transparent Props`, #49 `Transparent Cloth`, #51 `Transparent Light Volumes` | every island with blended props | blended parts draw through their own variants but outside the engine's transparent stage; `RO-MODEL-GLASS modelglass.order` |
| 8 | **Environment / weather** | renderer `0x15`; #54 `Transparent Environment`, #63 `CloudLayer, Rain & Snow etc.`; `environment.fx` | ambient `<Rain>/<Snow>/<CloudBox…>` | only the scattering clamp reads precipitation; no cloud/rain/snow/fog-volume pass (`NF-ATMOSPHERE ambient.precipitation`) |

### 3.2 P1 — visible on many islands, or blocks a P0

| # | missing feature | engine evidence | viewer today |
|---:|---|---|---|
| 9 | **Camera-bound sun** (`LightBoundToCamera`, default on) | producer `0x141e43a90` branch `0x141e44568` (ledger §4a #4) | `Dx12Viewer.Frame.cs:64-66` is an **empty** function whose comment says the rule is user state; the ledger records the producer as HAVE. A doc/code disagreement: decide it from the producer, not from the comment |
| 10 | **`model_frame_cycle`** (ShaderID 9) | effect table `0x145f246d0`; `model_frame_cycle.fx` family | 0 references in `src/`; drawn static where placed. Small population: **2 materials in 2 files** (`engine-cfg-shaderid.tsv`), two inhabitant props |
| 11 | **Planar reflection content** | #23-#27 model/prop/terrain/cloth/particle reflection | terrain only; the 2026-11-28 prop attempt was reverted (ledger §3) |
| 12 | **Terrain LOD and node bounds cull** | `SelectTerrainLodByDistance 0x141e50380`, node MinY/MaxY `0x141de0c00`, `LODDistances` | every node at full detail; `RawChunks` LOD missing |
| 13 | **Terrain bake: grit splat, decal bake, 4-array spec** | `FUN_141de8470`/`141de7e60`/`141de8100`; `terrain_baking.fx` | `RO-SHIPPED-BAKE-LIVE` reports grit/decal bake not run; 2 arrays instead of 4; blocks Arctic ice/SSS and Enbesa vegetate |
| 14 | **Distance-cluster atlas** | `distance_cluster_atlas_packer.fx`, `LowPolyData` atlas | geometry and shader are ported, but the shipped atlas tiles are not uploaded (`RO-CLUSTER-ATLAS`) |
| 15 | **`cUnderwaterHeightMap` build** | `underwater_builder.fx` (`csUnderwaterInit/Dilate/Blur/Noise`), `FUN_141ded750` | effect not run; fallback to `WaterInfos.r` (ledger §2) |
| 16 | **Post chain as data + optional effects** | `CPostSequenceCompiler/Lexer/Parser`, `default.pfx`; eye adaptation | fixed bloom + tone map + LUT; tier effects not switched (`RenderQualityOptions.cs:146`); eye adaptation gated off; exposure producer NOT FOUND; AA/CAS/DOF/god rays/vignette absent |

### 3.3 P2 — data and formats

| # | missing reader / consumer | state |
|---:|---|---|
| 17 | `.sp` container (`2052503.sp`, 409 B) | **NOT FOUND**; zlib/raw deflate/LZMA/bzip2/LZ4 all failed (ledger §1) |
| 18 | `.bfg`/`.brp` irradiance / SH / VoxelVolume | occlusion only; plants only (ledger §4a #2) |
| 19 | `.phx` UI property grammar after `0x64`/`0x65` | header + class descriptors HAVE; grammar OPEN (ledger §1) |
| 20 | `.rmp` `exportInfo` profile classifier | MISSING (ledger §8) |
| 21 | `.a7t` session `HeightMap` consumer | MISSING (ledger §3) |
| 22 | `.ifo` dummies/blockers for the editor | MISSING (ledger §8) |
| 23 | Prop/model `LocalDefines` | PARTIAL: producer/rule HAVE, 46,368 containers unmatched (ledger §9) |

### 3.4 Outside the renderer (already tracked in the living ledger)

These are not renderer passes, but they are part of "what the project is missing" and are listed here
so the answer is not read as renderer-only. Source: `ANNO1800-GAP-LEDGER.md` §14 unless stated.

| # | item | state |
|---:|---|---|
| 24 | `SequenceCore --validate-island` (rules 0–12) | MISSING (ledger §14) |
| 25 | 1800 → 117 port converter (transform spec §2–§7) | MISSING (ledger §14) |
| 26 | material-ID and GUID mapping tables 117 ↔ 1800 | MISSING (ledger §14) |
| 27 | Wwise `HIRC` decode | MISSING, no render use (ledger §14) |
| 28 | PHX family naming in `formats.tsv` | MISSING (ledger §14) |
| 29 | `ActiveMapRect` read + framing | MISSING (ledger §3; 252/301 islands have a smaller rect) |
| 30 | mod overlay in the viewer VFS | MISSING (ledger §12) |
| 31 | `cDayNight` producer (island `TimeOfDay` / NIGHT_GLOW) | MISSING (ledger §5) |

---

## 4. What the project already covers, so it is not reported as missing

This list exists because several documents are older than the code. Verified in `src/` today:

| feature | code |
|---|---|
| `model_glass` (ShaderID 2) | `Rendering/Dx12Viewer.ShippedModelGlass.cs`; drawn `Rendering/Dx12Viewer.Frame.cs:1002` |
| `prop_decal_detail` | `Rendering/Dx12Viewer.ShippedSimplePbr.cs:113` (`DecalDetailNormalsDepth` + `sbDecalDetail`) |
| skinned animation | `Rendering/ShippedModelAnimation.cs`; palette uploaded in `Dx12Viewer.ShippedModelPbr.cs` |
| cloth draw (rest pose) | `Rendering/Dx12Viewer.ShippedCloth.cs` |
| `cPropTintTex` | `Rendering/Dx12Viewer.ShippedPlants.cs:324` |
| `prop_generate` GPU scatter | `Rendering/Dx12Viewer.ShippedPropGenerate.cs` |
| CutOutShadow | `Rendering/Dx12Viewer.Cutout.cs:60-65` |
| terrain decals (`decal_pbr` Terrain) | `Rendering/Dx12Viewer.ShippedDecals.cs` |
| `WaterFlow` bind | `Passes/WaterPass.cs:85` (`FlowSrvSlot = 166`) |
| MODEL terrain adaption (all three arms) | `model_base.fxh:485-501`, delivered 2026-11-29 |
| `.rdp` waterfall reader | `Sequence/WaterfallEffect.cs`, `Sequence/PlacedParticleEffect.cs` (general pass still missing) |

---

## 5. The run baseline this analysis is measured against (**RUN**)

- Render gate 2026-11-29: **300/300** islands, all exit 0, 0 failed invariants, one PNG per island;
  **897** `NOT FOUND` lines and **48,259** `RenderOmission` lines over the population (1–18 and
  60–324 per island). CSV `%TEMP%\lead-cloth-gate\gate.csv`.
- Reader gate 2026-11-29 (journal entry and `docs/evidence/ANNO1800-READER-GATE-2026-11-29.md`):
  **301/301** islands read, 300 PASS, 1 FINDING (the `_benchmark` fixture, allowed), 0 failed.
- The `RO-CLOTH` / `RO-SHIPPED-CLUSTERS` lines are printed on **163** and **168** islands
  respectively; streets are outside the omission system entirely (`PL-STREET` in the placement
  ledger only).

---

## 6. Ledger corrections applied

The working tree had six stale rows: four had regressed to `MISSING` (`cPropTintTex`, `LocalDefines`,
the `.rdp` reader, wind/noise) and two features delivered after the last ledger pass were still marked
missing (`model_glass`, `prop_decal_detail`). They are restored/corrected in
`docs/anno1800/audit/ANNO1800-GAP-LEDGER.md`:

| row | corrected to | evidence |
|---|---|---|
| `ShaderID` 2 = `model_glass` | **DELIVERED** (compiled pass, drawn `Frame.cs:1002`; order/sort still RO) | SRC |
| `prop_decal_detail` | **DELIVERED** (wired family) | SRC |
| `cPropTintTex` | **HAVE** (4th material SRV) | SRC |
| `LocalDefines` vector | **PARTIAL** (rule HAVE, 46,368 unmatched) | SRC + ledger |
| `.rdp` reader + `ParticlePass` | **READER HAVE / GENERAL PARTICLE PASS MISSING** | SRC |
| wind constants + `cNoiseTex2` | **PARTIAL** (noise paths HAVE, wind constants still MISSING) | HEAD row |

New rows added: streets, transparent passes, `model_frame_cycle`, light volumes/lens flares,
environment/weather, and the NC row for physics/ghost/border/undiscovered.

---

## 7. Where to start (bounded)

1. **Streets** — the chain is decoded through the autotile tables (§49): map block storage, the
   `Street` asset, the `*.txt.bin` layout and the cell/neighbour graph. Finish the **tile→vertex/UV
   builder**: the per-node vertex buffer (`node+0x70`, drawn as `6` vertices per unit with
   `StreetVertex` 36 B / `StreetTangentVertex` 24 B) and the writer that fills it from a cell's
   segment group are not identified; the group records/bounds path is
   `sub_141d0fa20`/`sub_141d0fc40`. Then run `street.fx` through the existing FXO machinery. This is
   the only P0 feature with no ledger row and no viewer code.
2. **Transparent stage** — one sorted pass for the blended parts that already draw individually;
   removes `RO-MODEL-GLASS modelglass.order` and gives cloth/glass/props the engine's order.
3. **Camera-bound sun** — `UpdateCameraBoundLight()` is empty while the producer is decoded; the
   smallest visible shading fix in the list.
4. **Cloth simulation** — the draw and constants are delivered; only the CPU integrator is missing.
5. **SSAO / lights / cascades** — the three largest renderer features; each needs its engine pass,
   not a viewer stand-in.

## 8. Reproduce

```powershell
python -I tools\annore\bn_step.py triage
python -I tools\annore\bn_step.py disasm 0x141c39330 --no-sync
python -I tools\annore\bn_step.py disasm 0x141c395a0 --no-sync
python -I tools\annore\bn_step.py at 0x141dcb800 --no-sync
python -I tools\annore\bn_step.py info 0x141dcb800 --no-sync
python -I tools\annore\re\exe_bytes.py "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe" 0x141dcb800
python -I tools\annore\bn_queue_modules.py
```

The 300-island street count comes from the gate logs:

```powershell
$dir="$env:TEMP\lead-cloth-gate"
Get-ChildItem $dir -Filter *.log | Where-Object Name -notlike '*.png.log' | ForEach-Object {
  Select-String -Path $_.FullName -Pattern 'PL-STREET' }
```
