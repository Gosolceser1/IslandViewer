# Sequence-first architecture

Game: 1800        Topic: process
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Decision: the editor reads game data only through the engine's own sequence. Nothing that
describes Anno 1800 may be pre-declared in code; it comes from `file.db`, the config documents,
the island bundle, or the shipped shaders.

## The rule

| Kind of value | Where it may come from |
|---|---|
| path, archive, offset, size, flags | `maindata\file.db` record |
| config document content | the document itself, read in engine order |
| island geometry, materials, water, props | `gamedata.data` / `rd3d.data` / `.tmc` / `.ctt` |
| shader constants | the shipped `.fx` / `.fxh`, cited `file:line` |
| engine constants that ship in the exe | the exe literal, cited `exe 0x…` |
| algorithm constants (loop bounds, strides, enum values) | code, unchanged |
| editor budgets (frame targets, pool sizes) | code, declared through `RenderProvenance` |

A value that fits none of these is `NOT FOUND` and produces a `RenderOmission`. It is never
invented and never tuned.

## Target pipeline

```
GameBootSequence        engine.ini -> file.db -> checksum.db -> assets -> properties -> templates
GameSession             session -> island pool -> per-island jobs
GameIsland              gamedata.data -> rd3d.data -> .tmc pages -> .ctt mips
GameScene               materials, water, props, animations, particles
Renderer                consumes GameScene, no data of its own
```

## What is kept, and why

The readers are already sequence-first and proven against the shipped bytes; rewriting them
would throw away verified work:

- `GameFileDatabase` / `GameFileChecksum` — the index and its verification.
- `RdaFileSystem` / `RdaFileSystemReader` — path → bytes, lazy archive open, flag dispatch.
- `FileDbDocument` (`AnnoMods.BBDom`) — island documents, byte-exact round-trip.
- The terrain / object / water readers — each proven against a real island.

What gets rebuilt is the layer **above** them: scene assembly and rendering, where the
pre-declarations live.

## Migration order

1. **Island open without a persistent decode** — read `gamedata.data` / `rd3d.data` through
   the index into memory, build `GameIsland`, and let the page pipeline read `.tmc` / `.ctt`
   from the archives on demand instead of from `native-islands\…\decoded`.
2. **Scene from `GameIsland` only** — no defaults, no per-region branches; every material,
   water field, prop and animation resolved from the island and its ambient.
3. **Renderer consumes `GameScene`** — remove the remaining derived tables; a missing value is
   an omission, not a fallback.
4. **Streaming budget** — residency set with priorities and eviction, like the engine's
   `LoadIsland` job queue.
5. **Gate** — `tools\HardcodeAudit` and `tools\PredefinedTrace` produce `docs/anno1800/audit/HARDCODE-AUDIT.md`,
   `docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md` and `docs/anno1800/audit/PREDEFINED-VALUES.md` over every `src/**.cs`. No CI
   runs, so the rule is enforced by review plus those audits.

## Current position

- Step 0 (boot sequence) — **done and proven**: `file.db` → `checksum.db` → `assets` →
  `properties` → `templates`, with per-step archive/offset/size.
- Step 1 (island open without a persistent decode) — **streaming core done and measured**:
  `SequenceCore --stream` walks index → boot documents → nested bundle → 89 pages through an
  **8 MiB test budget** with 48 evictions and zero writes. The engine's own residency budget is
  **80 MiB** (`0x14f9937f0`, `0x5000000`). See `docs/anno1800/island/STREAMING.md`.
- Steps 2–4 — not started. Step 5 has the two audit tools but no CI gate, so the rule above stays
  review-enforced.

## Findings carried from the old tree (code discarded, facts kept)

**Water — the blocky patches are the water-info mask, not the terrain.** Measured in the old
renderer at distance 137.2, fov 0.873 (≈8.7 px/unit at the island, 24 px/unit in the near water
at distance 35): the stair-steps are **1–2 world units**, which rules out material texel
(0.5 u), material block (1 u), bake slice/page and terrain node (16 u) and matches the
**`WaterInfos` cell: 64×64 over the 128×128 island = 2 world units**. The baked albedo and the
material-ID debug views are clean, `GetMaterialCoverage`/`…Bicubic` do sample the 256×256 alpha
map correctly, the patches are absent from every terrain-only view and **vanish with
`ISLANDEDITOR_WATER_FFT=0`**. So the rewrite must treat the coarse water-info mask/depth and its
binary `waterCell <= 0` discard as the block-edge source, not the terrain material blend.

**Water — the brown/tan streaks are the sky reflection, not the sea.** A/B in the old renderer:
forcing `refractionLerpFac = 1` and `transparency = 1` changed 0.27/255, killing foam changed
17.5/255, but forcing `fresnelFactor = 0` removed the streaks entirely. Cause: the stand-in
`SampleSkyReflection` samples the ambient **specular panorama** at the blurriest mip
(`roughness = 1.0 + roughnessNoise * 1.25`, `maxMipMapLevels = 4.0`, `water_ocean.fx:352-353`),
while the engine samples a **scattering-only `cSkyRenderTarget`** (`water_ocean.fx:366`).
The new renderer needs that render target, not a panorama sample.

Shipped water colour path, for the rewrite:

- base = `cWaterColorDeep` at day (`water_ocean.fx:443-450`);
- opacity `pow(viewDepth, 0.2)` with `viewDepthRange = cWaterViewDepth * (1 - 0.85 * r)`
  (`water_ocean.fx:454`, `:501-504`);
- cyan tint from the absorption exponent `max(0.01, 2 - 2 * shallow) * baseAbsorption`
  (`water_ocean.fx:517`);
- foam = `GetWaterFakeLightingColor`, i.e. warm sun-lit light, not white paint
  (`functions_water.fxh:199-207`);
- coast/beach trains exist only inside the never-compiled `PHYSICAL_WAVES_ENABLED` block
  (`water_ocean.fx:709-747`, `water_physical_waves.fx:206-253`), and **no shipped shader names**
  `coast_waves.dds` / `beach_foam_0.dds` — the old tiling values were invented.

**DDS — the converter is texconv.** Header facts proven with it: legacy `dwFourCC` can carry a
**D3DFORMAT number** (`0x71` = 113 = `A16B16G16R16F`, `0x74` = 116 = `A32B32G32R32F`), DX10
headers carry DXGI numbers (`34` = `R16G16_FLOAT`), and `anno_panorama.dds` is a **cube**.
Shipped mix: BC7 87,564 files / 28.65 GB, DXT1 72,220 / 10.14 GB.

**Animations — the converter is rdm4.** `.rdm` ⇄ glTF with skeleton and animation; its animation
unit is **32 bytes = 4×4 rotation + 3×4 translation + 1×4 time**, the same layout our decoder
uses.

**Audio — Wwise**, statically linked (no `AkSoundEngine64.dll`): 59 `.bnk` / 568 MB, 70,997
`.wem` / 4.4 GB, per language. Decode with wwiser (banks) + vgmstream (audio).

**Shaders — `.fxo`**, 56,832 compiled shaders / 9.2 GB under `data/shaders/cache/`, not only the
33 files in `Documents\Anno 1800\shaders`.

**Gameplay — Python 3.5 ships as source**: 2,187 `.py` (plus 2,151 `.pyc`) under `data/script/`,
so session/economy logic can be read instead of decompiled. But 2,078 of those `.py` are the
CPython 3.5 stdlib and 191 files are the PyCharm debugger; only **27 files** are Anno code
(`flow`, `benchmark`, `system`, `support`, `predefs`). Lua 5.3 is embedded in the exe. See
`docs/anno1800/island/CONTENT-LAYERS.md`.
