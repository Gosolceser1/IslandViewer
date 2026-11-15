# Documentation audit - verified facts (2026-11-06)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-06 (doc)
Supersedes: -        Superseded by: -

This file is the evidence base for the project-wide Markdown audit. Every statement below was
measured or read from the current source in this session. Use it to correct documentation; do
not copy numbers out of it into a doc without checking the doc's own scope (one island vs the
population).

Classification used in the audit: **VERIFIED**, **UNVERIFIED**, **OBSOLETE**, **INCORRECT**.

## 1. Data source (VERIFIED)

- The viewer reads **only** `<game>\maindata`: `GameFileDatabase.Open` -> `RdaFileSystem` ->
  `ArchiveGameDataSource`. There is no package source and no filesystem source.
- `IslandViewer --package` exists only to **refuse** the option: it throws
  `--package is not supported: the viewer reads only from <game>\maindata`
  (`src/IslandEditor.Viewer/App/Program.cs`, case `--package`).
- `PackageGameDataSource` does not exist anywhere in `src`. `IslandPacker` still compiles but has
  **no call site** (dead code).
- Removed CLI flags (verified absent from `src`): `--package-scene`, `--bake-package`,
  `--package-compare`, `--bake`, `--bake-all`, `--pack-island`.
- Current `SequenceCore` flags: `--archive`, `--archive-audit`, `--boot`, `--corpus`, `--db-info`,
  `--doc`, `--doc-attrs`, `--doc-save`, `--doc-save-all`, `--doc-text`, `--doc-tree`,
  `--dump-island`, `--engine-ini`, `--extract`, `--find`, `--height-field`, `--height-mesh`,
  `--height-page`, `--island-audit`, `--island-data-audit`, `--island-origin`, `--latest-audit`, `--linkage`,
  `--managers`, `--mesh-stats`, `--names`, `--save`, `--sessions`, `--stream`, `--verify-all`, `--water-audit`.
  The bare `SequenceCore <game> [island]` form runs the 10-step chain verification.
- Current `IslandViewer` flags: `--bake-edge`, `--cfg-audit`, `--distance`, `--dump-lut`, `--dump-props`,
  `--dump-tint`, `--eye-adaptation`, `--failure-markers`, `--game`, `--island`, `--level`,
  `--no-props`, `--no-tint`, `--no-water`, `--package` (refused), `--pitch`, `--probe`,
  `--screenshot`, `--size`, `--software`, `--stream-budget`, `--stream-shots`, `--stream-walk`,
  `--target`, `--trace-reader`, `--yaw`.

## 2. Population (VERIFIED)

- `file.db` v3: **442,067 live records**, 606,849 deleted, **38 archives** (`data0..data33` +
  `de_de0`, `en_us0`, `fr_fr0`, `ru_ru0`).
- **301** `.a7minfo` island bundles exist. `IslandViewer --list-islands` returns **300 playable
  islands**; the 301st is the fixture `data/sessions/_benchmark/islands/benchmark_island/`.
- World sizes (300 playable): 64 WS x28, 128 x105, 192 x41, 256 x13, 320 x81, 384 x29, 768 x3.
- Every one of the 301 island folders ships at least one tint page and at least one mesh page.
  Shipped tint ladders: 111 islands `0/1/2/3/4/5`, 105 `0/1/2/3`, 54 `0/1/2/3/4`, 28 `0/1/2`,
  3 `0/1/2/3/4/5/6`. Every island ships tint level 0.
- Reader audit (`SequenceCore --island-audit`, no filter): **300 PASS, 1 FINDING**. The finding is
  the benchmark fixture, whose document omits `Terrain/MinMeshLevel` and
  `Terrain/Levels/None/HasMeshArray` (the reader reports the substitution).

## 3. Textures (VERIFIED)

- `DdsAudit` over the whole install: **160,374 `.dds`, 0 unreadable headers**.
  Formats: 87,564 `DX10 BC7_UNORM`, 69,658 `DXT1` 512x512 one-mip (tint pages), 2,562 `DXT1`
  with mips, 423 `BC4U`, 62 `DXT5`, 30 `DX10 BC7_UNORM` one-mip, 22 uncompressed 32-bpp one-mip,
  17 `DXT5` one-mip, 6 `q` + 5 `q` one-mip, 5 + 3 uncompressed 8-bpp, 4 + 2 `t`,
  3 uncompressed 32-bpp, 2 `BC7_UNORM_SRGB`, 2 `R8G8_UNORM`, 2 `BC6H_SF16`, 1 `DX10 #34`
  (R16G16_FLOAT, the BRDF LUT), 1 `R8G8B8A8_UNORM`.
- `q` and `t` are Anno's own fourCCs for the sky panorama pair; the viewer's sky is `sky.fx`
  scattering and samples no panorama.
- Material texture slots name `.psd`/`.png`; the shipped art is `<stem>_{diff,norm,height}_{0,1,2}.dds`.
  `_0` is the full-resolution file (1024x1024, 11 mips for a 1024 material), `_1` 512, `_2` 256.
  **Which level the engine selects is not established** (RDA-DATA-00-11 §6.3). The viewer resolves
  `_0` and prints the resolved path.
- Water wave pages are uncompressed 8-bpp and BC6H; the viewer does not sample them (flat
  deep-colour water, `docs/anno1800/engine/ENGINE-WATER.md`).

## 4. Renderer behaviour (VERIFIED)

### Material ID packing (VERIFIED, shipped shader)

`include/functions_terrain_internal.fxh:54-83` (`SampleMaterialIDs` / `SampleMaterialAlphas`)
divides the texel position by `matIDBlockSize`, fetches one `RF_R32_UINT` texel and unpacks
**six 5-bit fields** at shifts 0/5/10/15/20/25 (bits 30-31 unused), alphas divided by 31. A
`MaterialIDBlockSize` of 2 means one word covers a 2x2 block; the shader taps four texels with
bilerp weights. "4 ids per word" is INCORRECT.

- Terrain is a **per-pixel material path**: `MaterialIDs2`/`MaterialAlphas2` plus the shipped
  material diffuse/normal arrays sampled in the shader (`terrain_baking.fx` splat order). There is
  no CPU whole-island albedo atlas.
- Near grid: spacing is derived from the island span and a printed **600,000-vertex budget**.
  Measured: **602,176 vertices / 1,201,250 triangles** at 0.083 WS (64 WS island), 0.165 (128),
  0.248 (192), 0.33 (256), 0.496 (384), 0.991 (768). A fixed `0.5 WS` spacing is **OBSOLETE**.
- Tint: one whole-island atlas at the finest shipped level whose atlas edge fits the D3D12
  **16384** max 2D texture edge. Level-0 atlas edge = 32 x world WS: 2048 (64 WS), 4096 (128),
  6144 (192), 8192 (256), 10240 (320), 12288 (384), 24576 (768 -> uses level 1, 12288).
- `IslandViewer --dump-props` loads the island scene and the prop scene and returns **before**
  the terrain build, material arrays, tint atlas, water and the D3D12 device. It is a
  scene/placement gate, not a material-texture gate.
- Placement resolution: the all-island `--dump-props` run is **in progress**; do not report it as
  finished. A partial run found three islands (`colony02_settlement_01`, `colony02_storyisland_01`,
  `colony02_storyisland_02`) that named paths the install does not carry; those are now a separate
  `RenderOmission  placement named-file not shipped` with the path printed (verified examples:
  `bushes_africa/...` stale path, `fortress_square_01_02_lod0.rdm` where only `lod1..lod4` ship),
  and those three islands now report 0 unresolved. The final count comes from
  `%TEMP%\opencode\island-material-all.csv`.
- `--verify-all` is the archive/index integrity audit (reads every member); `SequenceCore <game>
  <island>` is the 10-step per-island chain; `--island-audit` is the whole-population reader audit.

## 5. Current acceptance gates (VERIFIED, `AGENTS.md`)

1. `SequenceCore --island-audit "<game>" <csv>` with no island filter.
2. `IslandViewer --dump-props` over the full island list; `0 unresolved reference(s)` or a
   classified `RenderOmission`.
3. One headless frame per island (terrain, materials, props, tint, water, camera, DX12).
4. At least one render per world size.
5. Reports: `%TEMP%\opencode\island-audit-all.csv`, `island-material-all.csv`,
   `island-render-all-tint.csv`, `island-chain-all.csv`.

## 6. Evidence files produced by this audit

- `docs/anno1800/audit/ALL-ISLAND-TESTS.md` - the gate table and the population failures fixed.
- `docs/anno1800/audit/DDS-INVENTORY.md` - every shipped DDS format and its decoder.
- `docs/anno1800/audit/RDA-DATA-00-11.md`, `../anno1800/audit/RDA-DATA-12-22.md`, `../anno1800/audit/RDA-DATA-23-33.md` - archive inventory.
