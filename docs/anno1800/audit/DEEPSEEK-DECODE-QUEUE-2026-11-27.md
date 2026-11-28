# Anno 1800 — DeepSeek decode queue (2026-11-27)

Docs and catalogue only; Claude implements code. Report: address + proving instruction + shipped-data cross-check,
into `docs/anno1800/readers/ENGINE-READERS-CATALOG.md`. No edits under `src/`, `tests/`, `tools/`.
First: list the files your uncommitted grass patch touches (see `AGENT-WORK-LEDGER-2026-11-27.md`).

1. **DECAL-2** — `cbDecal` instance producer: row 0 colour/alpha/clamp/fade, rows 1–3 world matrix (y scale).
   `DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md`.
2. **`.fxo` variant hash (§53)** — preimages of the three 128-bit hashes; define set from material switches →
   serialisation → hash. Leads `0x141e9b580`, `0x141e9b5c2`, `0x141e9c81b`, `0x141e9d021`.
3. **Vegetation fade (§50)** — the writers of `settings+0x9c` and `settings+0xbc` used by `0x141da6d90`; confirm the
   cell-size function `FUN_141eba140` (`GetTerrainLodRadius = 32·count / (2·FUN_141de3b60·tan(½fov))`,
   ANNO1800-11:561). Already closed, do not redo: `0x141de3b60` = LOD pixel scale `K` (CORRECTIONS-2026-11-13:329);
   `0x144b9b450` = `tanf(fov/2)` (CORRECTIONS:361, confirm only).
4. **`ANIMATION_TRANSFORM` apply** — the part node that integrates RotationSpeed/Oscillation/Spring* per frame:
   units, clock (dt or `cTimer`), order with the part matrix. Test: harbour crane (`Rotation.y 0.087266`,
   `Oscillation 90`, no gate).
5. **Streets** (`DEEPSEEK-DECODE-JOBS-STREETS-2026-11-27.md`, S1 proven from data): **S4** tile id → texture region
   and geometry, vertex builder, cell size, height source (blocks drawing); **S2** neighbour / `AdaptToNeighbors`
   rule; **S3** `*_var.txt` columns; then S5–S6.
6. **Condition mask** (motion job 4) — runtime test of the object state word vs `Conditions`; states setting bits
   32, 64, 65536, 33554432.
7. **SEQUENCE Track/TrackElement reader** + Type enum (motion job 2).
8. **Skeletal clips** — `metaAnim` payload, sampler `0x142398f80` (motion job 3).
9. **Feedback walk-timeline compiler** `0x144032270` (motion job 5).
10. **DECAL-1, 3, 4, 5** — technique/order, vertex +0x2c age, Terrain-Baked bake path (`cTrnDecal*`), Vehicle/Projected.
11. **Ocean patch cascade** `FUN_141ec76d0` — only the remainder not already in catalogue §43 (seam packing is found).
12. **Prop-visibility map producer** `cPropBlurredVisibilityTex`, `FUN_141e93760`.
13. **Viewer consumers missing (not engine absences)** — `cNightGlowMap` (model_common.fxh:470-512, `NIGHT_GLOW_ENABLED`),
    `TEXTURE_ATLAS_ENABLED` (model_decal.fx, 619 rows), `cClothRippleTex` (cloth path): document the engine inputs
    each needs so the viewer can wire them.
