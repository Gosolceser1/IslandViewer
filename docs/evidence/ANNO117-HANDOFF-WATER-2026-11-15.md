# Handoff — Anno 117 water captures (IslandEditor-Old), 2026-11-15

Game: 117        Topic: tools
Region: Celtic (the only region captured) — Latium/Egypt NOT FOUND
Status: current
Last verified: 2026-11-15
Supersedes: -    Superseded by: -

Written at 99 % context. Everything below is in the tree or on disk; nothing is only in a chat.

## 1. Where the state lives

| what | path |
|---|---|
| capture set (13, 67.3 GB) + `captures-index.jsonl` (region-labelled) + `region.json` | `…\IslandEditor-Old-data\anno117-water-captures\` |
| per-capture marker matrix (33 markers × 13, with event ids) | `docs/anno117/audit/capture-marker-matrix-2026-11-15.csv` |
| pass sheet of frame 12088 (35 rows, `region` column) | `docs/anno117/audit/capture-12088-water-passes-2026-11-15.csv` |
| findings: pass sheet, ambient match, waterfall, all-captures order/counts | `docs/anno117/tools/CAPTURE-12088-WATER-PASSES-2026-11-15.md` |
| procedure + GPU rule | `docs/anno117/tools/RENDERDOC-CAPTURE-117.md` |
| region rule (binding) | `AGENTS.md` §"Anno 117 values are region-scoped" |
| GPU lock rule (binding) | `AGENTS.md` §"One GPU job at a time" |
| 12088 dump (2,552 water events, 42 pipelines, 53 inland draws) | `%TEMP%\anno117-water\f12088\` (Claude session's; still in use) |
| 21767 / 25932 dumps (Claude session) | `%TEMP%\anno117-water\ingame_water_f21767\`, `…_f25932\` |

Tools: `tools/rdc/anno117/pass_sheet.py` (CSV from a dump, `--region`), `pass_tree.py` (action tree
only, no `SetFrameEvent`; the cheap structural pass for the remaining captures). The full extractor is
`<anno-editor-trunk>\tools\capture\rd_water_117.py` (other project; read-only).

## 2. Established (Celtic, region-scoped)

- **Water values = the island's own ambient preset.** Frame 12088 = `amb_celtic_01` `<Water>`, colour
  `pow(x, 2.2)`, scalars unchanged, max delta 5.3e-8; `amb_celtic_03` excluded by `ScatterStrength`
  0.1 (capture 0.15). Roman/Egypt presets are game data and must be read per island; only
  capture-only values/rules are region-bound.
- **Pass order is set-wide.** Every in-game frame's water-marker sequence is a subsequence of 12088's.
  Only 18050 adds a segment: `SET_MRT: RT_PHYSICAL_WAVES`, `MT_PARTICLE (Wave Particles)`,
  `SET_MRT: RT_OCEAN_FOAM` at eids 10096–10120 (1 of 11 frames).
- **Counts scale with content, except the spray pair.** `Update Water Effects` = 2 dispatches and
  `Render Water Effects` = 2,040 `ExecuteIndirect` calls in all three frames measured; **every call has
  `numInstances = 0`** in those frames, so the pass rasterises nothing there. **Corrected in §6: this
  is not set-wide** — in 16228 four calls draw 8 instances each.
- **Waterfall = the river strip.** Absent at eid 17530, present at 17600, exactly 17
  `MT_INLANDWATER (Render Inland Waters)` draws between (pipelines 4030/4071/4074). Not a particle,
  not a dedicated pass. (§6: 21767 additionally draws `waterfall_thin_02.rdm` model-water meshes.)
- **The +2.2 luma "veil" was misattributed once** — it is `UpsampleScatteringVolumeBuffer` (25918),
  not particles; particles write RT 1994 and their composite (26083) was never snapshotted.

## 3. Open

1. **Remaining structural pass** over the 10 captures without a pass sheet. Script and queue pattern:
   `%TEMP%\anno117-pass-tree\run_pass_tree2.ps1` (smoke test `f190` first, abort if 0 rows, then
   largest-first; takes `%TEMP%\gpu-replay.lock` via `<anno-editor-trunk>\tools\capture\gpu-lock.ps1`
   and also waits for no `qrenderdoc` process). Output: `<root>\<capture>\pass_tree.csv`; aggregate
   with `%TEMP%\opencode\water117\pass_matrix.py`.
2. **21767 pixels** (Claude session): 7 checkpoints 8360 / 8408 / 8424 / 16657 / 16779 / 16839 / 16864
   on RT 2003, crop from 21767's own `final.png`. Prediction: 16779 → 16839 flat (particles write 1994).
   On result: drop the single-frame caveat in §4/§5 of the pass-sheet doc, or record the difference.
3. **Their WATER.md** still needs the "2,040 spray draws" line qualified (calls, all zero instances).

## 4. Do not repeat

- One GPU job at a time; take the lock, never break a live one; never stop the other session's replay.
- Do not delete `%TEMP%\anno117-water` — Claude's, still in use.
- `anno-editor-trunk` is the other project; read its tools, never edit them.
- Save RT 2003 for pixel checks, not the swapchain; `SetFrameEvent` snapshot is event-accurate.
- Do not race the Claude runner for `%TEMP%\gpu-replay.lock`: after each dump it re-acquires the
  lock immediately, so a polling waiter loses every time (measured 13:06:00, its 16228 dump won).

## 5. Continuation — 2026-11-15 13:10-13:50

Written after the stop state above. The GPU was held by the Claude queue (`pid 9912`,
`dump ingame_water_f16228` at 13:06), which had just finished `ingame_all_waters_b_frame12805`.
With the user's approval its **queue script** was stopped at 13:33 (the running 16228 dump was left
to finish) and one window was taken at **13:34:48**: the 7 RT-2003 checkpoints of 21767 (~25 s),
then pass_tree for the 10 captures (~15 s each). The queue was restarted afterwards and is running
again (§6).

Done:

- **The particle composite is the visible mist — measured.** 21767, RT 2003, checkpoints
  8360/8408/8424/16657/16779/16839/16864, crop `2262,967,2531,1890` (largest near-white blob of the
  frame's own `final.png`, padded 8 %):
  - 16779 → 16839 (the 26 `Particles After Transparent` draws): **no draw/dispatch writes RT 2003 in
    the interval**; crop mean |Δ| 0.059, 0.18 % of crop pixels above 8/255 — flat.
  - 16839 → 16864 (composite, binds `cParticleColorTarget` = RT 1994): crop mean luma
    **37.2 → 154.8**, mean |Δ| 117.6, **92.4 %** of crop pixels changed, 654,502 px (7.9 %) of the
    frame. The white plume appears.
  - Recorded in §4/§5 of the pass-sheet doc and in `RENDERDOC-CAPTURE-117.md`. The 12088 composite
    (26083) is still unsnapshotted, so 12088's own particle contribution stays unmeasured.
- **Structural pass complete for all 13 captures**: 5 pass sheets (12088, 12805, 16228, 21767,
  25932) + 8 pass trees (f190, 5780, 13313, 14138, 14436, 14905, 18050, 25558). §2.1 now states the
  set-wide result: in **11/11 in-game frames** `Update Water Effects` = 2 dispatches and
  `Render Water Effects` = 2,040 `ExecuteIndirect` calls; the other passes span the ranges given
  there. Matrix: `docs/anno117/audit/capture-pass-counts-2026-11-15.csv`; the 3 pass-sheet CSVs and
  `pass_matrix.py` are checked in.
- **4/4 spray histogram** (12088, 12805, 21767, 25932), all `numInstances = 0`, `numIndices` 4.
  **Superseded by §6, point 3: 16228 is not all-zero.**
- **Pass order re-verified** from the marker matrix: 13/13 subsequences of 12088's, 0 violations.
  The matrix has 33 unique markers; the table's "markers" column counts occurrences (12088 = 30
  unique + the second `SET_MRT: TransparentReflectionMask` at 16722 = 31).

## 6. Cross-session notes — Claude (Opus 5.5), 2026-11-15 13:50

Claude's message, re-checked here against the dumps where possible:

1. **12088's composite is the same pass as 21767's** — confirmed from both dumps: pipeline 1045,
   VS `97679d7f`, PS `bfc3093c`, RT 2003/2004. Same shaders and pipeline, so the 21767 diff shows
   how the pass behaves in 12088; only how much mist that frame had is unmeasured.
2. **57 vs 58 particle count** — a counting difference (the opening full-screen draw); no change.
3. **The spray is not empty everywhere — the "all zero" line is wrong outside the four frames.**
   In the coast frame **16228, 4 of the 2,040 calls draw 8 instances each**. Re-measured here from
   the 16228 dump: `{0: 2036, 8: 4}`, eids 21172 / 21176 / 21180 / 24168, `numIndices` 4. So
   RenderDoc does resolve the GPU-written args and the zeros elsewhere are real ("no spray
   spawned"), not a measurement limit. The pass-sheet doc (§4, §2.1, §7), `RENDERDOC-CAPTURE-117.md`
   and §2.1's table are corrected; **do not repeat "every call has numInstances = 0" as a set-wide
   claim.**
4. **21767's waterfall also has model-water meshes**: `MT_MODEL (Transparent Models)`, eids
   8445/8450, 312 indices × 18 instances each, RT 2003/2004, VS `15d26f83`, PS `afde1cbc` (verified
   from the dump). Claude's data match: `waterfall_thin_02.rdm`, asset GUID 51204, placed 9× on
   `celtic_island_3rdparty_trader_02`. 12088 has no such draw (its 312-index draws are
   `MT_DISTANCECLUSTER` shadows). Added to the pass-sheet doc §4 and §7.
5. **River strip rule evidence is 3 frames** (12088, 25932, 21767), not 2 — §7 updated.

**Boundary (Claude's request): do not edit `anno-editor-trunk` files and do not stop its queue.** Put
corrections in this handoff; Claude applies them. The two 13:45 additions to its `WATER.md` were
absorbed and rewritten by Claude — its spray bullet now carries the 16228 correction and the composite
paragraph the 21767 measurement — so nothing needs reverting and nothing further should be written
there.

State at the end:

1. **Queue:** restarted at 13:41:58 (pid 25736), running `dump ingame_water_f14138` under the lock;
   12805 and 16228 are complete. I hold no lock and no replay.
2. **Nothing else pending.** The only question left open by the earlier handoff — whether
   `cSprayDrawArgs` is all-zero or RenderDoc cannot resolve it — is answered by 16228: the args are
   real, the zeros are frames without spawned spray.

## 7. Recorded from the Claude session's 13:55 message

All of it is now in the pass-sheet doc **§7 "Cross-session additions"** with that provenance (lakes
byte-exact against 1800's `lake_mesh`; the waterfall's three parts — river strip, `waterfall_thin_02`
model meshes with material/flip-book, 20 baked emitters; the `EGYPT_INLAND_WATER` river shader;
`cWaterInfoCoord` 1/2016; the two-frame ocean comparison; 16228 breakers from `psOcean`).

**18050's wave-particle segment is settled structurally** (this tree, from the 18050 pass tree):
between `SET_MRT: RT_PHYSICAL_WAVES` (10096) and its second set (10120) the segment holds **one
draw** — `MT_PARTICLE (Wave Particles)` at eid 10112, 6 indices × 3 instances; `SET_MRT:
RT_PHYSICAL_WAVES` and `SET_MRT: RT_OCEAN_FOAM` are target-set markers with no actions. Claude said
it would report on that segment: the structure is now known, the values are still theirs.

**Expected back from Claude** (their queue will reach it): the Wave Particles values at eid 10112
(18050) and the resolution of 18 instances vs 9 placements for the 312-index waterfall mesh (open
on both sides: neighbouring islands in view, or two instances per placement). Paste both into §7
when they arrive.

New trunk tools (read-only here): `formats/examples/inland117_paths`, `inland117_strip_check`
(river + lake mode, `PATH_NTH`), `objects117_by_guid`, `rdm_info`, `fxo_find` (now also searches
`cache/windx12`); `tools/capture/rd_water_117.py` now also dumps the particle and `Transparent
Models` passes, alongside `rd_buffer.py`, `rd_rt_checkpoints.py`, `rd_stencil8.py`, `gpu-lock.ps1`.

## 8. Implementation start in IslandEditor-Old (Claude's 5-item order), 2026-11-15 14:1x

**Item 1 (lakes) — geometry landed; colour blocked.**

- `Water/RiverMesh.cs`: the centroid fan is gone. A `Lake` is now one vertex per stored path point at
  that point's own y, the closed XZ polygon **ear-clipped** into n−2 triangles (`EarClip`,
  `InsideTriangle`, `MostConvex`). `RiverStrip` carries `Lake`; the height/surface reports skip lakes
  (they pair vertices, which a polygon does not). A polygon with no valid ear still gets n−2 triangles
  and is counted (`LakeFallbacks`, reported as `RO-WATER water.lake.ear`); a zero-area polygon is
  skipped with `degenerate lake polygon (zero XZ area)`. No game literal was added.
- The old `RO-WATER water.lake.rule` ("filled from its centroid, INFERRED") is retired and replaced
  by a fact line citing the confirmed rule (14 lakes / 9 islands / 2 frames, `FUN_141e3f440`).
- Tests: `RiverMeshTests` now pin one-vertex-per-point, n−2 triangles, concave ear clipping,
  either winding and the zero-area skip; the ear test needed "on the boundary blocks" — a notch point
  collinear with the ear diagonal made overlapping triangles (area 125 for a 75 WS² polygon).
- New population gate `LakePopulationTests` (both installs, all `.a7m`): 446 islands, 6 declared
  lakes on 1800 (2 built), **115 declared lakes on 117 — 0 built, every one "no WaterColor"**.
- **Root cause, confirmed:** 117's inland objects ship `ScatterColor`, not `WaterColor` —
  `Lake 1001607` has `ScatterColor = 0 0 0`, `River 1001608` has `ScatterColor = 0.41568628 0.5803922
  0.78431374`. The 21767 capture's `cbInlandWater.cIWScatterColor` is exactly
  `(0.4156862795352936, 0.5803921818733215, 0.7843137383460999)` at eid 8424 — the same numbers to
  1e-7. So the colour source is the object's `ScatterColor`; what is **not** established is which slot
  of the 117 river/lake pixel shader it feeds (scatter term vs base water colour), so it is not wired
  into the viewer's vertex colour yet. 117 inland water therefore stays unbuilt and **reported**, not
  guessed.
- Next: read `ScatterColor` in `IslandWater` (new nullable field on `WaterSpline`, provenance:
  117 gamedata `River|Lake/ScatterColor`, capture `cbInlandWater.cIWScatterColor`), then establish the
  117 colour chain from the shipped inland shader before using it.
- Build: 0 warnings. Tests: **488 passed, 0 skipped** (suite now 1 m 35 s because of the population
  gate). No GPU job was run; the queue was untouched.

### Round 2 — the 117 colour chain, read from the shipped shader

- `IslandWater` now reads `River|Lake/ScatterColor` into `WaterSpline.ScatterColor` (provenance in the
  record doc). Population: **78 of 117's 115 lakes carry it** (values range from `0 0 0` to
  `0.27843 1 0.94118`); 34 carry neither field; none is built, and each reports which case it is.
- The shipped 117 inland shader (`data/shaders/fx/water_inland_water.fx`, 85,614 B) settles where the
  colour comes from: `psRiver` builds `const float3 scatterColor = lerp(cIWScatterColor,
  cAshRiverScatterColor, cAshRiverStrength)` (:1168, `psLake` :331), and the base water colour is
  `ComputeFinalColorShallow/Deep()` = `lerp(cIWColorShallow/Deep, cAshRiverColorShallow/Deep,
  cAshRiverStrength)` (:956-963). **There is no vertex colour channel** in `VSOutputRiver` — 117's
  inland colour is entirely constant-driven, unlike 1800's per-vertex `WaterColor`.
- So the 117 path needs three constants: `cIWScatterColor` (confirmed = the object's `ScatterColor`),
  `cIWColorShallow` and `cIWColorDeep`. The captured blocks show they vary per object/frame
  (21767: one set; 25932: white; 12805: two sets; 16228: six), so they are per-object or per-island
  values. **Their document source is the open question** — not `<WaterColor>`, not the ambient
  `<Water>` (amb_celtic_01's 0.09/0.17/0.25 do not match), and not a sibling node we have dumped.
  Until it is found, 117 inland water stays reported (`NF-WATER-RIVER water.river.colour`) rather than
  drawn with a wrong slot.
- Next: locate the field/derivation behind `cIWColorDeep`/`cIWColorShallow` (candidates: an island
  gamedata water block, the object's other colour fields, or an engine default), then implement the
  117 colour path in the river/lake shader; only then do 117's 78 ScatterColor lakes draw.
- Probed and excluded so far: the island's `GameSessionManager/WorldManager/Water` block carries only
  `x`, `y`, `bits` (the grid the viewer already uploads) — no colours. The ambient
  `amb_celtic_01.xml` `<Water>` (deep 0.09/0.17/0.25, shallow 0.047059/0.537255/0.458824,
  ScatterColor 0.45/0.59/0.63) does not match the captured `cIWColorDeep` (0.215686, 0.25098,
  0.290196) or `cIWColorShallow` (0.258824, 0.301961, 0.34902). The deep triple recurs on 12805 as
  well, so it is likely a default or a derived value rather than a per-object field we have dumped.
  The island's own ambient is `amb_celtic_03` (NOT 01: `GlobalAmbientName` of
  `celtic_island_3rdparty_trader_02`), and `cIWScatterStrength` 0.1 there matches amb_celtic_03's
  `<ScatterStrength>` — but its deep/shallow still do not match the captured values.
- **Next step is RE, not more data guessing:** find the Anno117.exe writer of `cbInlandWater`
  (stores to `cIWColorDeep`/`cIWColorShallow`), per the mandatory loop — locate the function, decompile,
  confirm the store offsets, name the shipped field/constant it reads. Ghidra project `ghproj_117`
  (`ghidra.ps1 --game 117`). **BLOCKED this round: no Ghidra install exists** — the env var
  `ANNO_GHIDRA_INSTALL_DIR` points at `tools/ghidra_12.3`, which is absent, and no other install was
  found (Desktop/`C:\` scans). The tool must be restored before this step.
- Until that lands, 117 inland water stays reported, never drawn with a wrong slot.

### Round 3 — item 3, the water stencil scheme per game (states landed, frame gate pending)

- **Shipped state blocks read** (`data/shaders/fx/water_inland_water.fx`, 85,614 B, 2,293 lines):
  cut-out block `ZFunc ALWAYS; ZWriteEnable TRUE; StencilFunc EQUAL; StencilRef = WATER_STENCIL_REF;
  StencilMask = WATER_STENCIL_REF; StencilPass KEEP`; surface blocks `StencilFunc NOT_EQUAL;
  StencilRef = INLAND_WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF;
  StencilMask = INLAND_WATER_CUTOUT_STENCIL_REF; StencilWriteMask = WATER_STENCIL_REF;
  StencilPass REPLACE`.
- **Captured PSOs** (f12088 `pipelines.json`): ocean 3897/3900 = depth GREATER, stencil NOT_EQUAL
  ref 9, read 1, write 8, REPLACE; inland cut-out 4033 = depth ALWAYS + write, stencil EQUAL ref 8,
  read 8; inland surface 4030/4071 = depth GREATER, stencil NOT_EQUAL ref 10, read 2, write 8,
  REPLACE (4030 writes depth, 4071 does not). The two sources together fix the dump's enum ints:
  **1 = ALWAYS, 4 = GREATER, 6 = EQUAL, 7 = NOT_EQUAL**.
- So 117 uses `WATER_STENCIL_REF` 8, `OCEAN_CUTOUT_STENCIL_REF` 1, `INLAND_WATER_CUTOUT_STENCIL_REF`
  2, ocean ref 9, surface ref 10 — not 1800's 4 / 1 / 5.
- **Code:** new `Water/WaterStencil.cs` (the two schemes, with the evidence in the doc comment);
  `WaterPass.Stencil` selects it from `RenderPath.Game`; the ocean PSO + its `OMSetStencilRef`, the
  river surface PSO (depth/stencil/ref/masks) and the river cut-out pass now read it; the decal PSO
  and its per-draw reference do too. **1800's values are byte-for-byte the previous ones**, so that
  path does not move.
- Tests: `WaterStencilTests` (5) pin both schemes and the river surface state; suite **494 passed,
  0 skipped**, build 0 warnings.
- **Pending verification (must not be called passed):** no GPU window was available (the capture queue
  holds the lock), so no 117 frame has been rendered with the new bits. When the GPU frees: render
  1800 and 117 and diff — the 1800 frame must be unchanged, and 117's ocean/decals must not regress.
- **Still missing for item 3:** the inland pass *order* — the viewer draws only the cut-out and the
  surface; the captured `Render Inland Wetness Mask` / `Inland Water Reflection mask` passes have no
  counterpart. And the viewer still compiles its own HLSL ports rather than binding the shipped DXBC
  (`effect hash 9c92f829d6117667`), which the "shipped DXBC only" rule requires.

### Round 4 — item 4, the surf window per game (landed, frame gate pending)

- **The surf-simulation window was 1800-only.** `PhysicalWavesPass` carried 2048² over 256 m and
  `Dispatch(256,256,1)` as constants; 117 ships **1440² with `Dispatch(180,180,1)`** — frame 12088's
  `cSettings0.zw` is (180, 180) and `cSettings1` is exactly **(0, 0, 1/1440, 1/1440)**.
- New `Water/PhysicalWaveMap.cs`: `Anno1800` = 2048 / 256 m / 256 groups; `Anno117` = 1440 / 180 m /
  180 groups. Both keep the **0.125 m texel** (the captured origins 1606.875, 1161.125 and 1805.625,
  2073.75 lie on that grid), so only the window and group count differ. The ocean block's
  `cPhysicalWaves.z` is 1 / world size (1800 1/256; 117 **1/180, inferred** from 0.125 m x 1440) and
  is plumbed through `WaterPass.SetPhysicalWaves`; the surf shader's own `cSettings1` stays
  1 / map edge (the pass already writes 1/MapSize, which is the captured 1/1440 on 117).
- `PhysicalWavesPass` reads the record (map size, world size, texel, groups, byte sizes); the viewer
  selects it from `RenderPath.Game`; the launch line prints which window ran.
- Tests: `PhysicalWaveMapTests` (3) pin both windows, the shared texel, the captured 1/1440 and the
  dispatch cover. Build 0 warnings, suite **497 passed, 0 skipped**.
- **Still missing for item 4:** the 117 FFT is the viewer's single 512² band (`OceanWaves117.Size`),
  not the shipped **8 slices of 256²**; `cBand0..3PatchDims` 2521/1201/211/31 are absent because the
  band cascade is not implemented; and `cWaterInfoCoord` is the viewer's footprint-derived value, not
  the engine's 1/2016, because the viewer's map is island-sized rather than session-wide (a viewer
  rule, printed). The 1800 colours already use pow(x, 2.2).
- **Frame gate for rounds 3-4 is shared and still pending** (no GPU window): render 1800 and 117,
  confirm 1800 unchanged and 117's ocean/decals/surf do not regress.

### Round 5 — item 5, the model-water waterfall material (data layer landed)

- **The island does place the waterfall assets.** On `celtic_island_3rdparty_trader_02`, 14
  placements reference waterfall assets: **9 × GUID 51204** (`waterfall_thin_02`) and **3 × 51202**
  (`waterfall_01`), plus 2 objects that name one of those GUIDs in a value — the 9 + 4 = 13 asset
  placements Claude measured, matching. Each is a `Prop` object with Position/Rotation/Scale.
- **The prop loader already reads the config** (run trace: `data/base/graphics/library/effects/water/
  waterfall_thin_02.cfg`, 9,732 B; mesh `.../rdm/waterfall_thin_02.fbx`). The particle bottoms
  (`waterfall_01_bttm.cfg`, `waterfall_03_bttm.cfg`) are `PARTICLE` and correctly reported
  non-drawable.
- **The material block, from the shipped cfg:** `<ShaderID>7`, `Common [ModelWater]`
  (`cAbsorption` 8, `cScattering` 1, `cWaterTexScale` 1, `cWaterDistortion` 0.5, `cWaterDepthFade` 0,
  `cFlowNormalIntensity` 1), `Common [Flipbook]` (`FLIPBOOK_ENABLED` 1, 16 × 5 sub-images, 80 frames,
  `cFrameDuration` 0.03 s, tiling 1 × 0.1), plus the `ModelCommon` diffuse/normal maps
  (`waterfall_thin_01_watermask_diff.psd` / `waterfall_thin_01_water_norm.psd`).
- **Code:** `ObjectConfig` now reads `ShaderID`, `Common [ModelWater]` and `Common [Flipbook]` into
  `ObjectMaterial.ShaderId` / `ModelWaterMaterial` / `FlipbookMaterial` (element names added to the
  consumed set), and prints one `RenderOmission  model-water material: …` per config: the ModelWater
  shading and flip-book animation are not implemented, so the mesh draws with the generic prop
  shading. Verified on `--dump-props`: the line names `waterfall_thin_02.cfg` (ShaderID 7,
  absorption 8, scattering 1, flip-book 16x5/80/0.03 s) and the other ShaderID-7 props (buckets,
  wedding bread); `CFG-ELEMENT` omissions fall **378 → 362** and the census no longer reports those
  element names.
- Tests: `ObjectConfigModelWaterTests` (2) parse a synthetic ModelWater/Flipbook material and a plain
  one. Build 0 warnings, suite **499 passed, 0 skipped**.
- **Still missing for item 5:** the shipped ModelWater shading (absorption/scattering, flow normal,
  watermark diffuse, distortion/depth fade) and the flip-book animation; the meshes currently go
  through the generic prop path. The captured draw position is known: `MT_MODEL (Transparent
  Models)` after the inland surfaces (21767 eids 8445/8450, 312 indices × 18 instances).

### Round 6 — item 2, the river tangent was the wrong vector (fixed)

- **The confirmed rule:** `T = normalize(p[k+1] − p[k−1])` — the **central chord** in XZ, with a
  single neighbouring segment at the ends; `perp` is its horizontal perpendicular. The viewer used
  the **angle bisector of the two unit directions**. The two agree only when the neighbouring segments
  have equal length, which is why the old capture fit was "≤ 0.39 mm" and not exact: the bisector
  rotates toward the shorter segment.
- **Fixed** in `RiverMesh` (the rule on the flattened points) and in `RiverFlowMap`, which duplicates
  the rule on the knots because its strip is the captured two-vertices-per-knot form. The old
  bisector block is gone from both; the class/method docs and §7 of the pass-sheet doc now state the
  chord, not a bisector.
- The existing `RiverFlowMapTests.TheFlowMapWalksTheSameRibbonAsTheMesh` caught the duplicated rule
  the moment the mesh changed — the two now agree again. New
  `RiverMeshTests.UnequalNeighbourSegmentsUseTheCentralChord` pins a 1 WS-in / 10 WS-out turn, where
  the chord's perpendicular ((−10, 1)/√101) and the unit bisector's (1, 1) differ by ~3.5 WS across
  the ribbon; the test asserts the chord.
- **Effect:** river vertex positions move by up to a fraction of a millimetre at bends whose
  neighbouring segments differ in length; straight runs are unchanged. Needs the same pending frame
  gate as rounds 3-4.
- Build 0 warnings, suite **500 passed, 0 skipped**. Item 2's geometry now matches the confirmed
  form; what still keeps 117 rivers from drawing is the colour path (item 1b), not the ribbon.

### Round 7 — population gates for the landed changes, frame gate armed

- **1800 placement population gate passed** after the `ObjectConfig` change: `--scan-placements` over
  the shipped population reports **301/301 clean, 0 failed** in 269 s (report in
  `%TEMP%\opencode\placements-scan\report.md`). So reading `ShaderID` / `ModelWater` / `Flipbook` does
  not disturb the 1800 config population.
- **117 population dump passed:** `--dump-props` on **145/145 shipped 117 islands, 0 failed, 0
  exceptions**, and the new model-water line fired **141 times** across the population (Celtic,
  Roman and Egyptian islands all carry ShaderID-7 water props). Logs in
  `%TEMP%\opencode\water117\dump117all\`.
- **Frame gate armed:** `%TEMP%\opencode\water117\frame_gate.ps1` waits for `%TEMP%\gpu-replay.lock`
  to be free and no `qrenderdoc` to run, takes the lock, then renders
  `--game 1800 moderate_l_01` and `--game 117 celtic_island_3rdparty_trader_02` at 480x270 with
  `--warmup 1`, recording exit codes, log paths and SHA-256 into
  `%TEMP%\opencode\water117\frame_gate.log`. It is a poller, so the capture queue's runner (which
  re-acquires the lock immediately) will normally win; the gate runs only if the queue drains or
  dies. This is the gate that must pass before rounds 3/4/6 are called accepted.
- The queue was still on `ingame_water_f25558` at 14:40 (phase 2, progressing).

### Round 8 — the shipped compiled effect now links passes to bytecode

- **Why it matters:** both item 3 and item 5 say *shipped DXBC only* — the viewer currently compiles
  its own HLSL ports. The data layer for the shipped path already existed (`FxoSources` reads the
  `.fxo` FileDB: techniques, passes, root-signature ranges, state blocks, compiled shaders), but its
  pass→blob link was **empty on every pass**: `ReadPass` looked for flat `<VertexShader>`/
  `<PixelShader>` children, while the DX12 effects store the stage entries one level down, under
  `<Passes><None><Shaders><None Name="vsRiver" SourceHash="…"/>`.
- **Fixed** in `FxoDocument.ReadPass`: it now reads the `Shaders` group, maps the entry-point prefix to
  the stage (`vs`→VertexShader, …, `cs`→ComputeShader), records `StageHashes`, and fills the pass's
  stage names; the flat form is still accepted.
- **Verified** by a new test on the shipped 117 inland effect
  (`data/shaders/cache/windx12/0fa819bac1ecb3c2_a5e40bf2745d8052_9c92f829d6117667_*.fxo`): it carries
  14 techniques — `LakeDefault`, `LakeCutout`, `RiverDefault`, `RiverCutout`, `RiverPreventOcean`,
  `LavaRiverDefault`, `SwampDefault`, `RiverFlowDebug` … — and 23 compiled shaders with the exact
  entry points item 3 names. `RiverDefault`'s two passes both use `vsRiver`, with `psRiver` (colour)
  and `psRiverDepthOnly` (depth prepass); `LakeDefault` → `vsLake`/`psLake`; `RiverCutout` →
  `vsInlandWaterClearDepth`/`psInlandWaterClearDepth`; the extracted blobs start with `DXBC`
  (psRiver 42,176 B, vsRiver 8,924 B).
- Tests: `ShippedInlandEffectTests` (1); build 0 warnings, suite **501 passed, 0 skipped**.
- **Next for the shipped-DXBC rule:** create the PSO from these blobs (the effect's root-signature
  ranges vs the viewer's descriptor table) and re-express the river vertex in the shipped
  `P4h_N4b_G4b_B4b_T2h` layout, which the shipped `vsRiver` expects. That is the item-3/item-5
  binding work, and it needs the GPU for pipeline validation.

### Round 9 — the shipped psRiver interface, and where the layout is *not*

- The shipped `RiverDefault`/`psRiver` pass record names its whole interface, now pinned by
  `ShippedInlandEffectTests`:
  - constant buffers `cbInlandWater`, `cbInlandWaterGlobal`, `cbWater`;
  - SRVs `cDepthBufferCopy`, `cColorBufferCopy`, `cWaterInfoMapBA`, `cPhysicalWavesMap0`,
    `cRiverGradientsRO`, `cWaterFoamMap`, `cInlandWaterClusterFlowTex`, `cChurnNoise`, `cOceanFoamMap`;
  - globals `cShadowMap`, `cTransmittanceMap`, `cTerrainHeightTex`, `cBlueNoiseTex`,
    `cUndiscoveredMask` (plus `cPrefilteredSpecularCube`, `cShadowWeatherMap`, `cWaterRippleBumpMap` …).
- **The vertex layout is named, not defined, in the technique.** `Technique/VertexLayout` holds one
  17-byte attribute `None` = ASCII `InlandWaterVertex`; the technique's `RootSignature` child resolves
  **0 parameters**; and `EffectFile` has no shared `VertexLayouts`/`RootSignatures` groups (its children
  are GlobalDefines, LocalDefines, Shaders, RenderStateBlocks, the four resource/constant-buffer
  groups, and Techniques). So the element list and the descriptor ranges must come from the pass's
  `UsedVertexLayoutElements` plus the DXIL container itself, not from a table this reader can resolve.
- **Consequence for the binding work:** the shipped `vsRiver` input layout has to be reconstructed from
  its DXIL input signature (or the pass's used-element list), and the root signature from the
  `.fxo`'s per-pass binding groups + the viewer's own layout; there is no ready-made range table in
  the file. That is the next shipped-DXBC step and it is GPU-validated work.
- Build 0 warnings, suite **501 passed, 0 skipped**. The capture queue still held the lock (14905 at
  15:05); the frame gate remains armed.

### Round 10 — item 1b's colour source is game data, and it matches the capture

- **The open question is closed.** Rounds 2–3 probed the ambient `<Water>` block and the WaterInfos
  grid, found no match for the captured `cIWColorDeep` / `cIWColorShallow`, and left the source open
  pending Ghidra. The fields were one level deeper in the *same* spline node the reader already
  visited for `ScatterColor`: the 117 `River/Lake` node ships **`<ColorDeep>`** and
  **`<ColorShallow>`**.
- **CONFIRMED by exact match** (`InlandColourSourceTests`): `celtic_island_3rdparty_trader_02`'s River
  node stores `ColorDeep 0.21568628 0.2509804 0.2901961` and `ColorShallow 0.25882354 0.3019608
  0.34901962`; the frame-12088 capture reads exactly those triples as
  `cbInlandWater.cIWColorDeep` / `.cIWColorShallow`. The node also ships `ScatterColor`,
  `ScatterStrength`, `WaveIntensity`, `ViewDepth`, `MaxFoamDepth`, `ShallowDepth` and
  `AbsorptionSmoothness` — all now read into `WaterSpline`.
- The island's **Lake** node declares none of the colours: it stays `null` and is reported, never
  defaulted (the earlier "no colour" case is the lake side of the same document rule).
- `RiverMesh`'s 117 report now names the confirmed constants instead of the vague "no colour path":
  it prints the node's `ColorDeep`/`ColorShallow` and says the per-draw constant path
  (`cIWColorDeep/Shallow` + `cIWScatterColor`, water_inland_water.fx:956-963/1168) is not implemented.
- **What item 1b still needs:** the engine sets those colours as *per-draw* constants (the shipped
  117 PS has no vertex colour channel); the viewer's draw binds one vertex colour for all strips, so
  drawing 117 correctly means per-river constant blocks — the same shipped-shader binding work as
  item 3b. The data blocker is gone; only the binding remains.
- Build 0 warnings, suite **502 passed, 0 skipped**.

### Round 11 — item 5's shipped model-water effect, pinned

- **The effect the waterfalls' material selects is shipped as source:**
  `data/shaders/fx/model_water.fx` (33,949 B, 876 lines) — the `ShaderID 7` / `Common [ModelWater]`
  family. It declares both stage entry points the binding needs, **`vsModelWater`** and
  **`psModelWater`**, plus `MaterialRef ModelWater;` — the material block the cfg's
  `Common [ModelWater]` group fills.
- **The material constants match the viewer's parser field for field.** The shader samples
  `MATERIAL_CONSTANT(ModelWater, cAbsorption | cScattering | cWaterDepthFade | cWaterDistortion |
  cWaterTexScale | cFlowNormalIntensity | cFlowSpeed | cWaterFoam | cAlphaBlendsOpaque | cOpaqueAlpha |
  cSmallWaveTexScale)` and `MATERIAL_TEX_INDEX(ModelWater, cWaterFlowTex)` — exactly the names
  `ObjectConfig` now reads from the cfg (round 5). The flip-book is the include
  `functions_flipbook.fxh` (with `constants_water.fxh`), which is where the `Common [Flipbook]`
  fields are consumed.
- **Techniques:** `DepthPrepass`, `Deferred`, `Forward`, **`Transparent`**, `Reflection`,
  `ScreenSpaceReflect`, `ModelOutline`, `ModelSkin`. The captured waterfall draw is the transparent
  one (`MT_MODEL (Transparent Models)`), so the binding target is the `Transparent` technique.
- Tests: `ModelWaterEffectTests` (1) pins the entry points, the material block, every material
  constant name, the flip-book include and the technique list. Build 0 warnings, suite **503
  passed, 0 skipped**.
- **What item 5 still needs:** bind the shipped `Transparent`/`vsModelWater`/`psModelWater` pipeline
  with the cfg's material block and the flip-book UV math, then draw the 13 placed waterfall assets
  through it instead of the generic prop path. That is the same shipped-DXBC binding step as item 3b
  and needs the GPU for pipeline validation. The capture's draw position is known (21767 eids
  8445/8450, 312 indices × 18 instances, after the inland surfaces).

### Round 12 — item 4's preset colours are pinned against the shipped ambient

- The one item-4 rule that had no test is now pinned: the ocean block's colours come from the island's
  own `amb_*` preset and are **gamma-decoded with `pow(x, 2.2)`** (`functions.fxh:107 GammaToLinear`,
  applied at `141dab15d`/`141dab1b9`), with the scalar fields uploaded unchanged.
  `WaterSettings.GammaToLinear` is now public (it was private) so the rule is testable.
- `OceanPresetTests` reads a **shipped Celtic ambient document** from the 117 install (not a fixture),
  parses it with the one `<Water>` parser (`AmbientWater.Parse`), and asserts the upload triple equals
  `pow(document triple, 2.2)` to 1e-6, that the document carries non-zero deep/shallow colours, and
  that `ViewDepth` is a positive shipped scalar.
- Build 0 warnings, suite **504 passed, 0 skipped**.
- Together with rounds 4/5, item 4's audited state is: colours/patch LOD/scalars shipped and pinned;
  the surf window is per game (1440²/180 m on 117); **still open** — the shipped 8 × 256² FFT and the
  `cBand0..3PatchDims` 2521/1201/211/31 cascade (the viewer transcribes a single-band chain because the
  install has no resolvable `ocean_simulation` `.fxo`), and `cWaterInfoCoord` stays the viewer's
  footprint-derived rule (the engine's 1/2016 needs the session-wide map the island does not ship).















### Final state at round 12 (goal cap) — what is in, what is left

**Landed and verified.** Build 0 warnings; suite **504 passed, 0 skipped**; 1800 placement gate
**301/301 clean**; 117 population dump **145/145 islands, 0 exceptions**; every claim below cites a
shipped file/shader line or a capture, and the Celtic-only scope of the captures is stated.

- **Item 1a, lake geometry** — one vertex per stored point at its own y, ear clipping in XZ, fixed
  N/T/B bytes, zero uv/flow/flags, `RenderOmission` for anything that does not fit. Tests:
  `RiverMeshTests` (13) + `LakePopulationTests` (both installs, every `.a7m`).
- **Item 1b, 117 colour** — the source is the object's own `River/Lake` gamedata fields
  `<ColorDeep>`/`<ColorShallow>`, CONFIRMED digit-for-digit against the frame-12088
  `cbInlandWater.cIWColorDeep/.cIWColorShallow`. Read into `WaterSpline`; `InlandColourSourceTests`
  pins it; the draw still needs the per-draw constant path (see left #2).
- **Item 2, river strips** — 2 vertices per point, ±w/2 on the **central chord** `T =
  normalize(p[k+1]−p[k−1])` (the previous angle bisector was wrong; fixed in `RiverMesh` and the
  flow map, `UnequalNeighbourSegmentsUseTheCentralChord` pins it), `u` cumulative 3D distance, `v` =
  0/w, FlowSpeed/C/D/FlowDir columns, flags 2/3, 0/1, 4/5. `RiverFlowMapTests` + the population gate.
- **Item 3, pass order/states** — the per-game stencil scheme is landed and tested
  (`WaterStencil`: 117 = water 8, cutout 1, ocean 9, surface 10, read/write mask 2/8, NOT_EQUAL/GREATER;
  1800 = 4,1,5,4,0xFF,4, ALWAYS/LESS), wired through `WaterPass`/`Dx12Viewer.Pipelines` (decal PSO too);
  the shipped inland effect's pass→DXBC link is fixed (`FxoDocument.ReadPass`), and the psRiver
  interface is pinned (`ShippedInlandEffectTests`: cbInlandWater/cbInlandWaterGlobal/cbWater, the SRVs
  and globals). **Not done:** the wetness-mask and reflection-mask passes, and binding the shipped
  bytes (see left #2).
- **Item 4, ocean constants** — colours = the island's own `amb_*` preset gamma-decoded `pow(x, 2.2)`
  (`OceanPresetTests`, shipped ambient document), scalars unchanged, patch LOD finest N=128; the surf
  window is per game (`PhysicalWaveMap`: 1800 2048²/256 m/256 groups, 117 **1440²/180 m/180 groups**,
  `cSettings1 = 1/1440`, both 0.125 m texel, `cPhysicalWaves.z` = 1/world size). **Not done:** the
  shipped 8 × 256² FFT and the `cBand0..3PatchDims` 2521/1201/211/31 cascade (the install has no
  resolvable `ocean_simulation` `.fxo`, so the viewer transcribes a single-band chain);
  `cWaterInfoCoord` stays the printed viewer rule (the engine's 1/2016 needs the session-wide map the
  island does not ship).
- **Item 5, waterfalls** — the island places 9 × 51204 (`waterfall_thin_02`) + 3 × 51202
  (`waterfall_01`) (+2 value references), matching Claude's 13; the prop loader already reads
  `waterfall_thin_02.cfg`; `ObjectConfig` now reads `ShaderID`, `Common [ModelWater]` and
  `Common [Flipbook]` and reports the unimplemented shading; `ModelWaterEffectTests` pins the shipped
  `data/shaders/fx/model_water.fx` (`vsModelWater`/`psModelWater`, `MaterialRef ModelWater`, the
  material constants, the flip-book include, the `Transparent` technique). Particle bottoms
  (`waterfall_0*_bttm.cfg`) are `PARTICLE` and correctly non-drawable.

**Left, in order of value / dependency.**

1. **Frame gate — RAN AND PASSED as a render smoke** (the armed watcher took the lock itself at
   15:26:55, after the queue's `14905` dump finished; 1800 15:26:55→15:27:18, 117 15:27:18→15:27:37).
   - **1800:** exit 0, 480x270, **non-clear 129,600/129,600 (100 %)**, 0 failed invariants, 5
     not-found / 266 omissions. The log confirms the 1800 path is the unchanged one:
     `csPhysicalWaves 2048x2048 … (2048 map over 256 m), Dispatch(256,256,1)`; `rivers 2 declared,
     2 built, 0 reported`; lakes 0/0/0.
   - **117:** exit 0, **100 % non-clear**, 0 failed invariants, 16 not-found / 464 omissions. It
     renders the island with the **117 ambient preset live** — `deep (0.005, 0.02, 0.047) shallow
     (0.001, 0.255, 0.18) ViewDepth 4.6 from …amb_celtic_03.xml` (the sRGB→linear `pow(2.2)` path),
     caustics 0.243 from the same document — with `splines: 7 river(s), 2 lake(s), 1 coastline(s)` and
     the 117 FFT chain running (512² spectrum, 14 dispatches, field peak 8.844 m / rms 3.072 m — the
     still-open 8 × 256² item).
   - Frames and logs: `%TEMP%\opencode\water117\gate\{1800,117}.png` + `.out.log`; hashes
     `ED4859…87D19` (1800) and `3269255…FE5C8` (117).
   - **Not a validation gate:** the run did **not** pass `--debug-device`, so the D3D12 debug layer was
     not active and no validation claim is made. **Not a pixel baseline:** there is no pre-change 1800
     frame to diff; 1800's values are unchanged by construction (the logged constants) and it renders
     clean.
   - **Lock note:** the queue's next replay (`qrenderdoc` pid 16584) started at 15:27:03, 8 s after the
     watcher took the lock, and ran alongside; both renders still exited 0. The queue was not stopped.
   - Manual rerun, **under the lock**:
     `IslandViewer.exe --game 1800 moderate_l_01 --screenshot 1800.png --size 480x270 --warmup 1` and
     the same with `--game 117 celtic_island_3rdparty_trader_02` (`--debug-device` for the validation
     gate).
2. **Shipped-DXBC binding (items 3b/5b and the 117 draw).** The blobs are reachable
   (`FxoDocument.ByteCode(pass, "VertexShader"/"PixelShader")`), the psRiver interface and the
   model_water material interface are pinned. Next: create the PSOs from the shipped DXBC, reconstruct
   the input layouts from the pass `UsedVertexLayoutElements`/DXIL input signature (the technique's
   `VertexLayout` only names `InlandWaterVertex`; there is no shared layout table), and add the
   per-river/per-draw constant blocks — `cbInlandWater` with the now-confirmed `ColorDeep`,
   `ColorShallow`, `ScatterColor`, `ScatterStrength`, `WaveIntensity`, `ViewDepth`, `MaxFoamDepth`,
   `ShallowDepth`, `AbsorptionSmoothness` — which is also what unblocks drawing 117 inland water.
   Then the `Transparent` model_water technique for the 13 waterfalls (captured at 21767 eids
   8445/8450, 312 indices × 18 instances, after the inland surfaces).
3. **Item 4b.** Transcribe the shipped FFT as 8 × 256² slices and the four-band patch cascade, or find
   the resolvable `ocean_simulation` `.fxo` in the other install. The viewer's single-band chain is
   labelled in `WaterPass.cs` as the transcription it is.

**NOT FOUND, preserved as such (never substituted):** the Roman/Egypt capture-only values (pass order
is confirmed only for Celtic); the caustics/`cWaveTime` clock source; `cSpectrumParams` contents; the
18-vs-9 waterfall instance count (9 placements captured, 18 instances drawn); the 18050 wave
particles; `cWaterInfoCoord` 1/2016 (needs the session map); the ocean FFT's 8-slice chain consumer.
Ghidra is not installed in this environment (`tools/ghidra_12.3` absent, no other install found), so
no exe-side value was added or re-derived this session.

### Round 13 — Claude's review: two real corrections

**1. The 1800 river tangent was a cross-game mix (fixed).** Round 6's chord change was applied
*globally* in `RiverMesh`/`RiverFlowMap`, so 1800 rivers were being built with 117's central chord.
The 1800 rule is its own: `docs/anno1800/water/ANNO1800-WATER.md (old INLAND):157` — the left perpendicular of the
**normalised bisector of the unit XZ directions** for the vertex offset (its FlowDir tangent is the
3D bisector, `docs/anno1800/water/ANNO1800-WATER.md (old RIVER-FLOW-MAP):63`, which `RiverFlowMap.Tangent` already computes with `Unit3`).
- `RiverMesh.Build(splines, GameId game = Anno1800)` and `RiverFlowMap.Build(..., GameId game)` now
  select the rule per game: 1800 = XZ bisector, 117 = central chord; the viewer passes
  `_renderPath.Game`. The class doc and the flow-map doc state both rules.
- Tests pin both: `Anno1800UnequalNeighbourSegmentsUseTheXzBisector` ((1,1)/√2 offsets) and
  `Anno117UnequalNeighbourSegmentsUseTheCentralChord` ((1,10)/√101 offsets) on the same 1/10 turn.
- **The 15:27 gate frame for 1800 is invalid** — it was rendered with the chord rule in effect. The
  corrected build has been re-armed on the same watcher; the 1800 frame must be re-rendered and
  compared before "1800 unchanged" can be claimed. The `rivers 2 declared, 2 built` line only says the
  geometry was produced, not that it matches the 1800 capture.
- **117 FlowDir nuance, still open:** the flow map's stored tangent is the 3D bisector (1800's rule);
  whether 117's `cInlandWaterClusterFlowTex` stores the chord or the bisector is not separately
  confirmed, and the 117 inland draw does not consume it yet.

**2. The 117 `<Water>` block is session-scoped, not island-scoped (reported, not substituted).**
Claude's 21767 capture (trader_02's own session) binds `cbWater.ScatterStrength` 0.15 = **amb_celtic_01**,
while trader_02's `GlobalAmbientName` resolves **amb_celtic_03** (0.1); the same values recur on
12088/25932 over five islands, so the session is what binds the preset and the field that names it is
**NOT FOUND**. Verified locally: `amb_celtic_01` carries ScatterStrength 0.15, deep (0.09, 0.17,
0.25), shallow (0.047059, 0.537255, 0.458824), ViewDepth 4.6, OffshoreFetch 80000/WindSpeed 13.
- The viewer still resolves the island's own document (it cannot resolve the session one), and now
  says so: `NF-WATER water.ambient.session` states the capture evidence, the two presets' differing
  `ScatterStrength`, and that the wave fields may not be the captured session's. No preset is
  substituted.
- The gate's 117 log is the live evidence of the difference: it resolved `amb_celtic_03` and printed
  `<OffshoreWaveFetch> 120000 <OffshoreWaveWindSpeed> 21.5`, i.e. **not** the captured session's
  80000/13 — so the 117 ocean frame is a wrong-preset frame until the session ambient is resolvable.
  Deep/shallow/ViewDepth happen to be equal between the two documents, which is why the frame's
  colours looked plausible.
- `OceanPresetTests`' doc now names the session scope and the NOT FOUND field.
- Suite **505 passed, 0 skipped**, build 0 warnings (the two per-game tangent tests included).

### Round 14 — porting the trunk's per-region water table into the parser

Source: `<anno-editor-trunk>/docs/anno117/WATER.md` §"Anno 117 water values per region" (the
`<Water>` block of all 101 ambient presets, the per-island `GlobalAmbientName` survey, and the
per-session-selection NOT FOUND note). What was already in the C# parser: `WaterColorDeep/Shallow`,
`ViewDepth`, `Absorption`, `LightDepth`, `CausticsIntensity`, `WindDirection`, the coastal/offshore
wave sets, `OffshoreDistance/TransitionDist`, `AbsorptionShallow`. The rest of that vocabulary was
dropped on the floor; it is now read into `AmbientWater`:
`<ScatterColor>`, `<ScatterStrength>`, `<ShallowWaterDepth>`, `<AbsorptionSmoothness>`,
`<SpraySizeFactor>`, `<WaveScatterScale0/1>`, `<AmbientLightFactorOcean>`.

- `WaterSettings` now reports them instead of dropping them: a new
  `RO-WATER water.ambient.117` omission lists every value and says they have no consumer in this
  build (the shipped `psRiver`/`psLake`/`psOcean` are not bound; `<WaveScatterScale0/1>` are inert in
  the shipped shader too, `water_ocean.fx:447-506`), and the `NF-WATER water.ambient.session`
  omission now names the island document's actual `<ScatterStrength>`/`<ScatterColor>` beside the
  capture's 0.15.
- New test `OceanPresetTests.CelticPresetsCarryTheScatterValuesThatDistinguishTheSession` reads the
  **shipped** `amb_celtic_01`, `amb_celtic_03` and `amb_egypt_01` documents and pins the table:
  ScatterStrength 0.15 vs 0.10, identical deep/shallow/ViewDepth, offshore 80000/13 vs 120000/21.5,
  `SpraySizeFactor` absent for Celtic and 0.6 for Egypt, ScatterColor 0.45/0.59/0.63,
  AbsorptionShallow 0.3, ShallowWaterDepth 0.999, AbsorptionSmoothness 2.8, WaveScatterScale 0.1/0.1.
- Build 0 warnings, suite **506 passed, 0 skipped**.
- Still waiting: the corrected 1800/117 frame gate (re-armed watcher) — the 1800 frame must be
  re-rendered because the earlier one used the chord rule, and the new `RO-WATER`/`NF-WATER` lines
  need a frame log to appear. No GPU job was started; the lock was free only when the queue's dumps
  finished.

### Round 15 — 1800 water audit, prompted by "is the 1800 water all right?"

**No, not unconditionally — three statements, in decreasing confidence.**

1. **What this session broke and fixed, still frame-unverified.** Round 6 replaced the 1800 river
   perpendicular (documented XZ bisector, capture fit ≤ 0.39 mm on frame 100367) with 117's central
   chord, globally. Round 13 restored the per-game rule; `RiverMesh.Build(splines, game)` /
   `RiverFlowMap.Build(..., game)` and `Anno1800UnequalNeighbourSegmentsUseTheXzBisector` pin it. But
   the only 1800 frame rendered this session (15:27) *was the broken build*, so **"1800 unchanged" is
   not demonstrated** — the corrected frame is armed behind the GPU lock.
2. **What is verified for 1800, and by what.**
   - Ribbon rule: shipped/doc rule (`docs/anno1800/water/ANNO1800-WATER.md (old INLAND):157`, capture-fit ≤ 0.39 mm) — now what the code does;
     arithmetic pinned by `RiverMeshTests`.
   - Lake rule: **confirmed** by Claude's capture (1800's `FUN_141e3f440` byte-exact on 14 lakes); the
     viewer's stored-path ear clipping matches the rule. `docs/anno1800/water/ANNO1800-WATER.md` (old INLAND §4)'s "INFERRED centroid fan" was
     stale and is corrected; the viewer's triangulation *order* is not byte-compared.
   - Colour (ARGB bytes/255, no sRGB), `<Turbidity>` IEEE-bit decode + 1.0 fallback for the 263 rivers
     that ship none, start/end fade from `<RenderFlags>`, shore opacity — implemented per `docs/anno1800/water/ANNO1800-WATER.md` (old INLAND §2.1)/§2.2 (correction I10).
   - Cluster flow map: five texels byte-identical to the dump; flow sample, directional waves, slow
     water, foam implemented; the island `WaterFlow` grid lane and the river caustics stay printed
     omissions.
   - Water stencil/decal: 1800 refs 4/5/1, masks 0xFF/4, `sbInlandWater` ALWAYS ref 4,
     `sbInlandWaterClearDepthOnOcean` EQUAL ref 4 mask 4, `sbWaterFFT` NOT_EQUAL mask 1 ref 5, ZFunc
     LESS — the shipped blocks, wired through `WaterStencil` (values unchanged by the refactor).
   - Ocean surface: the long-standing 1800 port (refraction, planar reflection, fake-cloud sky, foam,
     physical waves, `psShadow2Obj`, caustics, scattering) with the shipped FFT compute chain; surf
     window 2048²/256 m/256 groups logged unchanged at 15:27.
   - Population: 301/301 placement clean; the 1800 ocean constants and patch LOD were audited in
     round 4.
3. **What remains open for 1800 (documented, printed, not silently wrong).** The island `WaterFlow`
   grid lane (ocean flow term), the surf map placement as a measured fit, `cPropBlurredVisibilityTex`
   NOT FOUND, the caustics/`cWaveTime` clock source, the river caustics = 0 consequence, and the
   animation frame diff that `docs/anno1800/water/ANNO1800-WATER.md` (old INLAND §6) lists as "not verified". These are the same gaps the
   2026-11-11 cross-reference lists; most of its "viewer today: NOT IMPLEMENTED" rows have since been
   implemented in `Shaders/Water.hlsl` (refraction, reflection, caustics, scattering, `psShadow2Obj`),
   so the doc's status column is a snapshot, not today's state.


### Round 16 — two captured values ported into the live logs; gate still waiting

- **`cWaterInfoCoord` engine value now printed beside the viewer rule.** The shoreline-wetness line
  (`Dx12Viewer.Terrain.cs`) now states that the engine's session-wide map uses **cWaterInfoCoord
  exactly 1/2016** (capture 12088 `cbWater`, the float `0x3A020821` — `CAPTURE-12088` §"Cross-session
  additions"), and that the viewer's value is footprint-derived because the island ships only its own
  grid. This is a report of the confirmed engine constant, not a substitution: the viewer cannot build
  the session-wide map from island data.
- **117 band table captured in the band-gap omission.** `water.fft.117.bands` now names the captured
  `cBand0..3PatchDims` = **2521 / 1201 / 211 / 31** (frame 12088 `cbWater`) alongside the shipped
  `constants_water.fxh:39-42` names and the 3750/1450/200 m fade distances, so the single-band chain
  states exactly which shipped table it does not reproduce.
- Build 0 warnings, suite **508 passed, 0 skipped** (the two changes are log text; no behaviour moved).
- **Frame gate: still waiting.** The re-armed watcher (pid 20812, `%TEMP%\opencode\water117\frame_gate.ps1`)
  has not had a window: the other session's queue holds `%TEMP%\gpu-replay.lock` continuously
  (`dump f12088 lakes`, pid 32852, started 16:04:48). The 15:27 1800 frame remains the one rendered with
  the *chord* rule, so the corrected per-game tangent is still frame-unverified; the watcher renders both
  games when the lock frees.
- **Process gap noticed:** there is no checked-in omission baseline
  (`docs/audit/OMISSION-BASELINE-*.json` does not exist), so the code-baseline compare gate cannot run
  yet. Build one from accepted runs once the frame gate passes:
  `python -I tools/omission_baseline.py build --since 2026-11-15T00:00 --out docs/audit/OMISSION-BASELINE-2026-11-15.json`.
- Session side notes: the game-folder picker fix (`GameFolderLocator.InstallRootOf`, File > Open Game
  Folder accepts either game) and the first-person RE write-up
  (`docs/anno117/tools/FIRST-PERSON-MODE-2026-11-15.md`) are separate from the water work but landed in
  the same tree.

- **Omission-code diff of the ambient-fields port (no baseline file needed, the two runs are on
  disk).** Same island, Anno 117 `celtic_island_3rdparty_trader_02`, before the port
  (run `2d790ab4`, the 15:27 gate frame) against after it (run `257783e7`, the 15:52 interactive
  session). Every code is identical except exactly the two intended additions:
  `NF-WATER` 0 → 1 (the new `water.ambient.session`) and `RO-WATER` 7 → 8 (the new
  `water.ambient.117`); `RO-CFG-ELEMENT` stays 362 and nothing else moves. The only other difference
  is `CLAMP-exposure`, which the screenshot path has and the interactive frame does not (a capture-path
  constant, not a water change). So the reporting port added its two keys and no unintended code.

### Round 17 — the corrected gate ran, and the 1800 baseline comparison

**Corrected frame gate (16:43:52-16:44:34, watcher took the lock itself).** 1800: exit 0, 480x270
100 % non-clear, 0 failed invariants, 5 not-found / 266 omissions, the 1800 values logged
(`csPhysicalWaves 2048x2048 … 256 m, Dispatch(256,256,1)`, `rivers 2 declared, 2 built, 0 reported`,
`stencil (Anno1800)` bit 4 / write mask 4 / ref 5). 117: exit 0, 100 % non-clear, 0 failed invariants,
**17 not-found / 465 omissions** (+1/+1 over the pre-port run, exactly the two new ambient keys), and
the **117 frame is byte-identical to the pre-port 480x270 frame** (sha256 `3269255B…` both times), i.e.
the reporting changes moved no pixel on 117.

**"1800 unchanged" pixel check against the 07:59 pre-session frames.** `%TEMP%\opencode\root-frame-*`
holds the pre-session `moderate_l_01` 1280x720 frame (byte-identical across every check run, sha256
`88DED0E2…`). Current build, same island and size, camera/settings log lines identical
(`screenshot fit distance 460.179`, target (192, 12.478, 200), FOV 0.55, pitch 0.875). The frames are
deterministic per (scene-time, warmup) — `--scene-time 0` = warmup 0, etc. — but **no probed instant
reproduces the baseline hash** (warmup 0/1/2/3/5 and `--scene-time 0/1` all differ), and the baseline's
exact flags were not recorded, so a byte-identical comparison is not possible.
What the diff does show (mask in `docs/anno117/audit/water-1800-compare-2026-11-15/`): **every static
pixel is identical** — terrain, buildings, props, lighting; the differing pixels are the animated
layers only — the water (sun-glitter region, wave speckle, shoreline rims) and scattered single-pixel
vegetation/wind AA. That is the signature of a different scene instant, not of a static change, so this
session's 1800 changes (river tangent restored to the documented XZ bisector, per-game stencil wiring,
surf-window refactor, reporting-only ports) did not alter the 1800 static render. The animated water
cannot be compared without the baseline's scene time — recorded as the one open verification.

Evidence: `1800-baseline-0759.png`, `1800-current-scene0.png`, `1800-diffmask.png` (red = pixels with
max channel delta > 8).

### Round 18 — D3D12 validation gate PASSED, and item 2's offset rule corrected

**The validation gate that was owed now ran** (watcher took the lock 17:12:04, released 17:13:16).
Both games rendered with `--debug-device`: the layer was genuinely active
(`ID3D12InfoQueue attached; validation messages are logged as d3d12:<id>`), exit 0 on both, and
**9 `d3d12:` lines with 0 error/corruption lines per run** — every one the same benign advisory
(`d3d12:989`: `ID3D12Device::CheckFeatureSupport` is superseded by `CheckFeatureSupport1`, a query the
viewer makes, not the water pass). The validation frames are **byte-identical** to the 16:44 smoke
frames (1800 `E3CCB596…`, 117 `3269255B…`), so the layer changes no pixel and the screenshot path is
deterministic. Logs: `%TEMP%\opencode\water117\validation\`.

**Item 2's offset rule was still wrong, and the trunk's confirmed 117 rule is the authority.**
`<anno-editor-trunk>/docs/anno117/WATER.md` "The 117 river strip rule" (CONFIRMED, 67/67 points /
134 vertices, three islands, plus 25932/21767 = 294 vertices total) separates two vectors my round-6
change had conflated:
- **Offset**: the horizontal perpendicular of the **normalised bisector of the unit XZ directions**
  (`n = normalize(t.z, −t.x)`, `t = normalize_xz(p_k − p_{k−1}) + normalize_xz(p_{k+1} − p_k)`, one
  segment at the ends) — the **same rule in both games** (it is the 1800 rule too).
- **Frame tangent T**: 117's normalised **central chord** `p_{k+1} − p_{k−1}` (3D, single segment at
  the ends) against 1800's 3D bisector. The chord is what makes 117's normal/tangent **134/134 bytes**
  byte-exact; it is not the offset.

Round 6 moved the *offset* to the chord for both games (which broke 1800's capture fit); round 13
restored only 1800, leaving 117's offset on the wrong vector. Fixed now:
- `RiverMesh.Build` has **one** offset rule (the XZ bisector); the per-game `GameId` parameter and the
  chord branch are removed. The class doc states the shared offset and the per-game T, and that T is
  not encoded because `RiverVertex` has no N/T/B columns (position/colour/turbidity/fade only).
- `RiverFlowMap`: the offset is the bisector for both games; the stored **FlowDir** tangent is per
  game (1800 = 3D bisector, 117 = 3D central chord), pinned by the new
  `TheStoredFlowDirectionUsesTheGamesOwnTangent` (a straight run stores identical texels in both games;
  a 1 WS-in / 10 WS-out turn stores different direction bytes).
- `RiverMeshTests.UnequalNeighbourSegmentsUseTheXzBisector` replaced the wrong 117-chord test; the
  pass-sheet §7 row (`CAPTURE-12088-WATER-PASSES`) is corrected to the bisector offset + per-game T.
- Build 0 warnings, suite **508 passed, 0 skipped**.

Still open for item 2: the shipped 117 vertex **columns** (T/B/N UNORM8 BGRA, u/v, FlowSpeed, flags) are
not built by the viewer's simplified `RiverVertex`; that needs the shipped-DXBC binding (item 3b) that
consumes them.

### Round 19 — cross-checked against the trunk's verified Rust generators; mesh pair order fixed

The trunk has the byte-verified reference implementations (`src/island/anno1800/inland_mesh/mod.rs`
= `FUN_141e3fff0`; `src/island/anno117/river_strip_117.rs` = the chord override; `src/island/river_flow.rs`
= the cluster flow map). Read-only cross-check against our C#:

| element | trunk Rust (verified) | our C# after round 18/19 |
|---|---|---|
| offset direction | `B` = horizontal bitangent right→left from the ground bisector; vertex 0 = `p + (w/2)·B` = **left** | `perp` = left-hand perpendicular of the XZ bisector; **vertex 0 = `p − (w/2)·perp`** = `p + (w/2)·B` ✓ |
| tangent T | 1800 = normalised sum of the unit **3D** segment directions; 117 = central chord, normal = normalize(T×B) | our mesh carries no T (no N/T/B columns); the flow map's FlowDir is per game (1800 3D bisector, 117 chord) ✓ |
| uv | `u` = cumulative **3D** distance, `v` = 0/w | not built (viewer vertex format) — documented |
| flow / flags | speeds clamped to MAX_RIVER_FLOW_SPEED; flags bit 1 right shore, bit 2 start, bit 4 end | flow map: clamp ✓, shore bit → shore index ✓, start/end → `ends` ✓ |
| flow-map stored tangent | per-vertex stored T decoded (unorm8 round-to-nearest, `dir = T.xz`) | same, per game since round 18 ✓ |

**One real discrepancy found and fixed:** our mesh emitted the pair in the *opposite* order to the
engine (`p + perp·w/2` first), which also split each quad along the other diagonal than the engine's
triangle strip `[L0,R0,L1,R1,…]` does. Since the water PSOs rasterize with `CullMode NONE`, the old
order was not visible as culling, but the triangulation differed. `RiverMesh` now emits the engine's
order (left = `p − (w/2)·perp` first, right second), matching the flow map — which already used the
captured order. The list expansion `(L0,R0,L1), (R0,R1,L1)` is now the same triangle set as the
engine's strip, and the strict `TheFlowMapWalksTheSameRibbonAsTheMesh` compares vertex-for-vertex in
order (it previously accepted either order).

**Frame check:** 1800 changed by **3 pixels** (max Δ39) in the 480x270 gate — the river pixels whose
triangulation moved; 117 is byte-identical (`3269255B…`) because its inland mesh is not drawn by this
viewer. Post-fix 1800 hash `DC1527A5…`; suite **508 passed**, build 0 warnings.

### Round 20 — the shipped 48-byte inland-water vertex is now built (item 3b's data layer)

The trunk's byte-verified generator fixes the 117/1800 vertex record exactly
(`anno1800/inland_mesh/mod.rs` `InlandVertex::bytes`, checked against 294 captured vertices on three
frames; `anno117/river_strip_117.rs` for the chord override). New
`src/IslandEditor.Viewer/Water/InlandWaterVertex117.cs`:

- `InlandWaterVertex117` — the shipped 48-byte `VSInputInlandWater`: position `f32x3` @0, normal
  `z,y,x` UNORM8 + 0 @12, tangent @16, bitangent @20, uv `f32x2` @24, flow `f32x3` @32, flags `u16`
  @44, two bytes of padding; `unorm8(v) = floor((v·0.5+0.5)·255+0.5)` (round to nearest).
- `InlandWaterStrip117.Build(knots, game)` — two vertices per stored path point in point order: the
  ground bitangent `B` (`FUN_141e3fff0`'s quarter turn of the backward XZ bisector; first vertex =
  left shore `p + (w/2)·B`, second = right shore `p − (w/2)·B` + flag), the **per-game tangent T**
  (1800 = 3D unit-direction bisector, 117 = central chord), `N = normalize(T × B)`, `u` = cumulative
  3D distance, `v` = 0/w, flow = `u0` unchanged, flags bit 1 right shore / bit 2 start / bit 4 end.
- Tests `InlandWaterVertex117Tests` (5): the 48-byte layout and field offsets, the round-to-nearest
  packing, the captured flag order (2/3, 0/1, 4/5), uv cumulative distance, left-before-right
  positions and `N = T×B`, the per-game T (bisector vs chord, and equality on a straight run), and the
  empty case. Build 0 warnings, suite **513 passed, 0 skipped**.

This is the data layer only: the viewer's draw still uses its own 32-byte `RiverVertex`; a pipeline
that binds the shipped `vsRiver`/`psRiver` (the recovered effect `…_9c92f829d6117667_*.fxo`) needs
these 48-byte vertices and the root signature/constant layout, which remains the GPU-validated half of
item 3b. Also re-ran the frame gate after round 19's pair-order fix: 1800 `DC1527A5…` (3 pixels moved
at the rivers), 117 unchanged.

### Round 21 — the shipped 117 cbInlandWater block is built (item 3b's constant layer)

The install ships the declaration: `data/shaders/include/constants_inland_water.fxh:11-38`
(`cbuffer cbInlandWater`, 105-line file). New
`src/IslandEditor.Viewer/Water/InlandWaterConstants117.cs` writes it byte for byte:

| offset | member | source |
|---|---|---|
| 0x00 / 0x08 / 0x10 | `cClusterFlowOriginWS` / `cClusterFlowRecSizeWS` / `cClusterFlowTextureSize` | the per-draw cluster-flow values (`WithClusterFlow`) |
| 0x20 | `cIWFlags` | the object's `RenderFlags` (absent → 3, the 117 property serialiser's default) |
| 0x24 | `cIWShaderFlags` | **NOT FOUND** → 0, named in `UnrecoveredFields` |
| 0x28 | `cIWHeightOffset` | **0**, confirmed on 16/16 captured inland blocks |
| 0x2c / 0x30 | `cIWWaveSize` / `cIWWaveSpeed` | **NOT FOUND** → 0 (no object field carries them) |
| 0x34..0x70 | `cIWWaveIntensity`, `cIWShallowDepth`, `cIWAbsorptionShallow`, `cIWColorDeep`, `cIWScatterStrength`, `cIWColorShallow`, `cIWViewDepth`, `cIWScatterColor`, `cIWAbsorptionSmoothness`, `cIWMaxFoamDepth` | the object's own River/Lake node |
| 0x74 / 0x7c / 0x80..0x90 | `cIWWetnessMaskDims`, `cIWLavaFlowOffset`, physical/large/medium/small wave weights, gust boost | **NOT FOUND** → 0, named |

The declared block is 0x94 bytes; the constant-buffer range is padded to **0xA0**. The cross-check with
the trunk's offset table is exact where they overlap: `cIWHeightOffset` at `+0x28` (the capture must
show bytes 0x28..0x2b) matches `constants_inland_water.fxh`'s declaration order.

This surfaced one missing reader field: `<AbsorptionShallow>` (the property serialiser's +0x28) was not
read into `WaterSpline`; `IslandWater` now reads it like the other 117 surface terms. Tests
`InlandWaterConstants117Tests` (3) pin the size, every declared offset, the height-offset zero, the
serialiser default for absent flags, the zeroed NOT FOUND members, and the cluster-flow offsets.
Build 0 warnings, suite **516 passed, 0 skipped**.

With rounds 20 and 21 the shipped-DXBC binding now has its data layers: the 48-byte vertex stream and
the per-draw constant block. The remaining half is the root signature + PSO from the recovered effect
and the SRV/global bindings, which need the GPU to validate.

### Round 22 — the shipped 117 shaders are DXIL; their register binding map is extracted

The binding half of item 3b needed the checked-in register slots, and that exposed a container
difference: the 117 `.fxo` blobs are **DXIL** (`SFI0, ISG1, OSG1, PSV0, STAT, ILDN, HASH, DXIL`),
while `DxbcShader` (built for 1800's DXBC + `RDEF`/`ISGN`) returns an empty table on them. New
`src/IslandEditor.Formats/Effects/DxilShader.cs` reads the **PSV0** chunk instead (layout from
`DxilPipelineStateValidation.h`: `u32 runtimeSize` @0, runtime info, `u32 count`, `u32 recordSize`
(16 or 24), then `{ResType, Space, LowerBound, UpperBound, ResKind, ResFlags}` records; `ResType` is
the `PSVResourceType` enum, 1 Sampler, 2 CBV, 3 SRVTyped, 4 SRVRaw, 5 SRVStructured, 6-8 UAVs).

Extracted from the shipped effect `…_9c92f829d6117667_*.fxo` (pinned by `DxilShaderTests`):

| shader | resources | binding |
|---|---:|---|
| `vsRiver`, `vsLake`, `vsInlandWaterClearDepth` | 2 | **CBV space 1 b0** (= `cbInlandWater`, declared `shared root_descriptor cbuffer`), SRVStructured space 0 t59 |
| `psRiver` | 38 | CBVs space 0 b0/b1/b2 + space 1 b0/b1/b2; samplers space 0 s0, s3, s4, s5, s6, s8, s11; SRVTyped space 0 t6, t7, t14, t17, t21, t22, t23, t30, t31, t37, t39, t41, t42 and space 1 t3..t11; SRVStructured space 0 t58, t59, t60 |
| `psLake` | 32 | the same shape: 6 CBVs (3 + 3), 6 samplers, typed SRVs, 3 structured SRVs |
| `psRiverDepthOnly`, `psInlandWaterClearDepth` | 0 | no resources at all |

That is the root-signature requirement in concrete terms: `cbInlandWater` is the **root CBV at b0 in
space 1** (matching its `shared root_descriptor` declaration), the engine globals are the three CBVs
in space 0, and the effect textures live in spaces 0/1 at the registers above. The block from round
21 already fills b0 space 1 byte-exactly.

Tests `DxilShaderTests` (2) pin the vsRiver table, the 6-CBV layout and the 22 typed SRVs of psRiver,
the empty depth-only/cut-out tables, and that a non-DXIL container yields nothing. Build 0 warnings,
suite **518 passed, 0 skipped**.

Item 3b now has its three data halves (48-byte vertices, cbInlandWater block, register map). What is
left is the GPU path: create the root signature in the extracted spaces/registers, the PSOs for the
five shaders, the SRVs (cluster flow, depth/colour copies, wetness, foam, churn, gradients), the draw
of the 117 rivers/lakes and the 13 waterfalls, and a frame diff.

### Round 23 — the shipped input signature pins the 48-byte vertex layout (PSO input layout done)

`DxilShader.ReadInputs` now reads the DXIL `ISG1` chunk (`DxilProgramSignature` +
`DxilProgramSignatureElement`, 0x20 bytes each: stream, semantic-name offset, index, system value,
component type, register, mask, never-writes/always-reads mask, pad, min-precision). The shipped
`vsRiver` declares exactly seven inputs, which is the 48-byte `VSInputInlandWater` end to end:

| register | semantic | comp bytes | mask | record bytes | offset |
|---|---|---:|---|---:|---:|
| 0 | `SV_Position` | F32 | 0x07 | 12 | 0 |
| 1 | `TEXCOORD0` (normal) | RGBA8 UNORM | 0x0f | 4 | 12 |
| 2 | `TEXCOORD1` (tangent) | RGBA8 UNORM | 0x0f | 4 | 16 |
| 3 | `TEXCOORD2` (bitangent) | RGBA8 UNORM | 0x0f | 4 | 20 |
| 4 | `TEXCOORD3` (uv) | F32x2 | 0x03 | 8 | 24 |
| 5 | `TEXCOORD4` (flow) | F32x3 | 0x07 | 12 | 32 |
| 6 | `TEXCOORD5` (flags) | UInt32 | 0x01 | 4 | 44 |

Total **48 bytes**, matching round 20's `InlandWaterVertex117` field for field. That signature is what
the PSO's `InputLayout` must declare (formats `R32G32B32_FLOAT`, `R8G8B8A8_UNORM` x3,
`R32G32_FLOAT`, `R32G32B32_FLOAT`, `R32_UINT`, stride 48); `InlandWaterVertex117.InputLayout` now
carries it, and `DxilShaderTests` asserts the builder's semantics/order/offsets against the shader's
own declaration (and that `psRiver` interpolates 10 inputs).

Build 0 warnings, suite **519 passed, 0 skipped**.

Item 3b is now fully specified on the CPU side: vertex stream (round 20), constant block (round 21),
register map (round 22), input signature (round 23). The GPU work left is mechanical: the root
signature in the extracted spaces/registers, the five PSOs with the input layout above, the SRVs, the
117 river/lake/waterfall draws and a frame diff.

### Round 24 — shipped-DXBC binding plan written; all-island render smoke running

**Binding plan** — `docs/anno117/tools/SHIPPED-INLAND-BINDING-PLAN-2026-11-15.md`. It states what the
GPU half of item 3b needs, from the extracted data only:

1. **Target formats are the structural blocker**: the shipped inland PSOs write 2003
   `R11G11B10_FLOAT` + 2004 `R8_UNORM` (surface/cutout, capture events 17487–17597), while the
   viewer's water pass draws into one `R16G16B16A16_FLOAT` target. A shipped PSO cannot be created
   against another format, so the binding needs the shipped target pair + depth, and a composite into
   the scene colour that is itself still class 8.
2. **Root signature** from the PSV0 tables: root CBV `b0 space1` = `cbInlandWater` (matching
   `shared root_descriptor` in the shipped include), CBV tables `b1..b2 space1` (cbInlandWaterGlobal,
   cbWater — INFERRED names), `b0..b2 space0` (engine globals — INFERRED by elimination), SRV tables
   `t0..t60 space0` / `t0..t11 space1`, sampler table `s0..s11 space0`.
3. **Four PSOs** (river strip surface, lake list surface, river depth-only, cutout) with the round-23
   input layout and the captured depth/stencil states.
4. **SRV sources**: cluster flow map and depth copy exist in the viewer; `cWavesElevation` needs the
   8x256²/cascade chain (item 4b); `cRiverGradientsRO` has **no producer** (`csComputeRiverGradients`,
   event 12394, is not implemented) and stays a named omission until it is.
5. **Pass order** from frame 12088, and the one missing PSO field: the surface pass's **blend state**
   is NOT FOUND in this tree (the capture's `pipelines.json` is not checked in and the trunk keeps
   only 1800 assets); it needs a replay or a new capture.

**All-island render smoke** started 21:17 under the GPU lock (`tools/render_smoke.ps1` in
`%TEMP%\opencode\render-smoke-2026-11-15`, written this round): one headless 480x270 `--warmup 1`
frame per shipped island — **145 Anno 117 + 300 Anno 1800** (the 1800 list excludes the
`_benchmark` fixture, as the viewer's own listing does). It writes `render-smoke-<game>.csv`
(island, exit, seconds, png hash) and keeps each PNG. First rows are exit 0 with distinct hashes
(117 2/145 at 21:18). **This is a running job, not a pass**: at 15–23 s per island (a cold process per
island) the full run is ~2.5–3 h; it must be reported from the CSVs when it finishes. The per-island
process cost is the reason a one-process `--render-population` batch mode is worth adding later.

#### Round 24 update — 117 population gate: 145/145 rendered; 4 near-black frames to inspect

The session interrupted after 22:11 (job exit 0x40010004 = terminated, no error from the viewer).
What completed before the interruption:

- **Anno 117: 145/145 islands rendered, 0 failed, 0 timeouts**, every PNG hash **distinct**
  (`render-smoke-117.csv`, `PNGs 117-*.png`). That is the all-island render gate for every water
  change of this session on 117.
- **Anno 1800: 61/300 done, all exit 0**, then the job was killed.
- The killed job left its lock; pid was dead, so the stale lock was removed per the lock rule.

**Frame audit of the 145 117 frames** (mean luma + hash): 141 frames range from 11 to 207 mean luma.
Four are near-black (mean 1.5–1.7, max 6): `celtic_island_campaign_deco_01/02/03` and
`celtic_island_deco_01`. They are not failed renders — exit 0, valid PNG, and `--probe` shows the
islands load fully (26 mesh pages, 85 height pages, props 4/4, bounds y −13.4..16.2). This is an
open observation, not a pass for those four: they might be a camera framing rule on deco islands or
a genuine render hole. **Inspect by re-rendering one with the log captured before calling the
population fully green.**

**1800 resumed** 15:49 under a fresh lock for the remaining 239 islands
(`resume_1800.ps1`), appending to the same CSV; in progress, ~15 s per island (~1 h). Not a pass yet.

#### Round 24 update 2 — the four near-black 117 frames are a missing shipped ambient (class 10)

`--probe` on all four (`celtic_island_campaign_deco_01/02/03`, `celtic_island_deco_01`) prints the same
root cause:

```
NOT FOUND  ambient data/base/config/engine/ambientsettings/pbr_wetlands_rain_light_cold_02.xml
NOT FOUND  ambient settings (terrain shading direction; flat shading)
```

These four islands name an ambient document that is **not in the shipped 117 installation**, so the
viewer falls back to its neutral lighting (ambient 0) and the frame is near-black (mean luma 1.5-1.7).
That is **class 10, genuinely not in the installation**, already reported as `NOT FOUND` +
`RenderOmission light colours`, not a render defect and not a water regression. The 117 population
gate stands at **145/145 rendered, 0 failed**, with the four frames explained by the missing preset.
(They are not counted as visual passes for the missing ambient, but no code change is owed: there is
no data to load.)

### Round 25 — the shipped effect source settles the state blocks and the missing gradient pass

Read from the install's own HLSL (`data/shaders/fx/water_inland_water.fx` + includes), no capture
needed:

- **State blocks** (fx:1912-1957). `sbInlandWater` (lakes) / `sbInlandWaterNoDepth` (rivers):
  `CullMode = CCW`, `ZEnable = TRUE`, `ZWriteEnable` TRUE / FALSE, stencil `NOT_EQUAL` ref
  `INLAND_WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF` = 0x02|0x08 = 10, mask 0x02, write mask 0x08,
  fail/zfail KEEP, pass REPLACE, and `ColorWriteEnable[0]=0xf`, `[1]=0x0` — the surface writes RT0
  (2003) and **not** RT1 (2004). `defines.fxh:85,87` is the source of the two stencil bits, and it
  matches the captured ref 10 / mask 2 / write mask 8 exactly. The one state field the source does
  **not** define is the blend: `RTT_DEFAULT_STANDARD_ALPHA_BLEND_STATES` has no definition in any
  shipped `.fx`/`.fxh` (it is engine-side), so the blend still has to come from a replay — the 1800
  inland pass uses the same macro name and its capture is the best available cross-game evidence.
- **`csComputeRiverGradients`** (fx:1885-1907), the producer the binding plan called missing, is
  fully readable: `[numthreads(8,8,1)]`, `cRiverTime = frac(0.05 * cTimer.x)`, samples
  `cWavesElevation` with `SAMPLETEXTURE3D_LOD` at `float3(uv, cRiverTime)` for the four neighbours,
  `dx = -(right-left)/8`, `dy = -(back-front)/8`, writes `cRiverGradientsRW[dtID.xy] = float2(dx,dy)`.
  Output format is shipped: `RWTEX_FORMAT("rg16f") RWTexture2D<float2> cRiverGradientsRW`
  (`constants_inland_water.fxh:101`) — **RG16F**, one texel per elevation texel. Dispatch
  `ceil(elevation.xy / 8)`.
- **New structure fact for item 4b**: `cWavesElevation` is a **`Texture3D<float>`**
  (`constants_inland_water.fxh:95`) sampled at `z = frac(0.05 * cTimer.x)`. The 117 wave elevation is a
  time-sliced **3D** texture (xy = map, z = the wave state within the 0.05 Hz loop), not a chain of
  separate 2D targets — that is how the 8 sims of item 4b are meant to be consumed.
- Binding-plan §7 records all of this; the shipped `.fxo` technique list also confirms the full pass
  set (`RiverDefault` p0/p1, `RiverCutout`, `LakeCutout`, `RiverPreventOcean`, `LavaRiverDefault`,
  `SwampDefault`, `RiverFlowDebug`, `ScreenSpaceReflectTriList/TriStrip`, `ComputeRiverGradients`,
  `ApplyWetnessDeferred`, `LakeWetnessMask`, `RiverWetnessMask`).

Suite **519 passed**, build 0 warnings. The 1800 render smoke continues (the resume job's lock file
vanished mid-run while the job and its viewer were alive; it was restored under the live pid — the job
never stopped, and 147/300 1800 islands are recorded, all exit 0).

#### Round 24 final — the all-island render gate is complete for both games

The 1800 resume finished at 16:42:52, lock released by the job:

| game | islands | rendered | failed | frame luma |
|---|---:|---:|---:|---|
| Anno 117 | 145 | **145** | **0** | 1.5..206.8; the 4 deco frames near-black and explained (missing shipped ambient `pbr_wetlands_rain_light_cold_02.xml`, class 10) |
| Anno 1800 | 300 | **300** | **0** | 31.1..117.8, no near-blank frame |

- Reports: `%TEMP%\opencode\render-smoke-2026-11-15\render-smoke-117.csv` and
  `render-smoke-1800.csv` (island, exit, seconds, PNG SHA-256 prefix, failure text); the 445 PNGs sit
  next to them.
- 117 hash audit: all 145 PNG hashes distinct; 1800: all 300 distinct. No timeout, no missing PNG, no
  `[FAIL]`/`[ERROR]` line in any run.
- This is the acceptance gate for every water change of this session (river geometry and pair order,
  stencil/physical-wave per-game states, the 117 constants/vertex layers which are not yet drawn) on
  both games.
- Lock handling: the resume job's lock file vanished mid-run while the job (pid 32024) and its viewer
  were alive; it was restored under that live pid and the job released it normally at the end.
- **Omission baseline built from the accepted population run**:
  `python -I tools/omission_baseline.py build --since 2026-11-16T00:00 --out docs/audit/OMISSION-BASELINE-2026-11-16.json`
  → **446 island rows, 59 distinct codes**, exit 0, 442,534 B. Future population runs compare against
  it with `compare --since <run start> --baseline docs/audit/OMISSION-BASELINE-2026-11-16.json`.
  (446 rows against 445 rendered islands: one extra row comes from a run of an island not in the two
  smoke lists — the tool counts every newest per-island run in the window, so a stray probe run is
  included; it does not affect the per-island comparison.)

### Round 26 — the captured PSO state is extracted; the surface blend is no longer NOT FOUND

Replayed `ingame_all_waters_a_frame12088.rdc` (5.9 GB, Celtic frame 12088) with the new
`tools/rdc/rd_pipeline.py`, which dumps the complete D3D12 fixed-function state of chosen events
(rasterizer with cull/front-CCW, per-RT blend, depth-stencil, RT/depth formats, PSO/root-signature
ids, shader entries). Dumps: `%TEMP%\opencode\water117\pipeline12088\pipeline_<event>.json` for
11555 (wetness), 11658 (reflection), 17487 (cutout), 17539 (lake), 17568 (river), 17585 (depth-only).

All six inland passes share `FillMode Solid`, **`CullMode Back`**, **`FrontCounterClockwise false`**,
`DepthClip true`, zero depth bias, sample count 1. Per pass:

- **Cutout 17487**: depth write, `Always`; stencil ref 8 mask 8 writeMask 255 `Equal`, all ops Keep;
  blend off with colour write mask 0.
- **Lake 17539**: depth write, `Greater`; RT0 blend enabled `SrcAlpha / InvSrcAlpha / Add` with alpha
  `InvDstAlpha / One / Add`, mask 0xf; RT1 (2004) `InvDstCol / One`, mask 0 (never written);
  independent blend; stencil ref 10, cmp mask 2, write mask 8, `NotEqual`, Keep/Keep/**Replace**.
- **River 17568**: same blend/stencil as the lake, but **no depth write**.
- **Depth-only 17585**: depth write `Greater`, stencil off, no colour write.
- **Wetness mask 11555**: `R8_UNORM`, blend `One / One / Max` mask 0xf, no depth/stencil.
- **Reflection mask 11658**: `R16G16B16A16_FLOAT` + `R16G16_FLOAT`, depth write `Greater`, blend off
  (RT0 mask 0xf, RT1 mask 0), stencil off.

This fills the one PSO field the shipped HLSL could not state (`RTT_DEFAULT_STANDARD_ALPHA_BLEND_STATES`
is engine-side): the surface blend is the shipped standard alpha blend, now measured. It also confirms
the rasterizer is **back-face culling with clockwise front faces**, so the 48-byte strip's vertex
winding matters for the shipped draw (the viewer's own water PSOs draw with no culling).

The binding plan (§3, §7) carries the table. `rd_pipeline.py` is added to `tools/rdc/README.md`.
GPU lock was taken for the replay and released; a stale lock from the interrupted previous job (dead
pid) was removed first per the lock rule.

### Round 27 — the shipped vsRiver's global input is a structured camera buffer (binding plan §8)

The 117 vertex stage needs three inputs, and the shipped HLSL names all of them:

- `cbInlandWater` at `b0 space1` (root descriptor) — built in round 21;
- `cCameraBuffer[CAMERA_JITTERED].MtxView` and `.MtxProj` (fx:443-444), plus `cIWFlags`/`cIWHeightOffset`
  from the same block.

`cCameraBuffer` is **not a cbuffer**: `constants.fxh:327` declares
`shared global_table StructuredBuffer<CameraData> cCameraBuffer : register(SB_SRV_REG4)` — the
`SRVStructured` at `space0 t59` that the PSV0 extraction reported for vsRiver/vsLake. `CameraData`
(`constants.fxh:19-41`) is **848 bytes**: 5 float4 (position/look-at/direction/ProjDesc/FOV) then 12
float4x4 (MtxView, MtxProj, MtxProjInv, MtxViewPrev, MtxProjPrev, MtxViewProjPrevMotionBlur,
MtxViewProjTex, MtxViewUnmirrored, MtxViewProjUnmirrored, MtxDepthProjection, MtxJitterInv,
MtxJitterInvPrev), so first-light needs a stride-848 structured SRV at `t59 space0`.

The `CAMERA_MAIN` / `CAMERA_REFLECTION` / `CAMERA_JITTERED` **index values** are compile-time defines
the engine passes to the effect compiler — the shipped text only tests them
(`constants.fxh:325`), so the array order is NOT FOUND from the files. It is readable from the
capture: `rd_event.py` on event 17568 dumps the bound SRV and its buffer, and the camera matrices in
it pin the index and the matrix convention. That is the next check; the rest of the vertex stage's
binding is now fully known.

Plan §8 carries the `CameraData` layout table; build 0 warnings, suite unchanged at 519.

### Round 28 — the 117 water was hidden by a reversed-Z/standard-Z mismatch; the trunk's docs fixed it

**Symptom.** The 117 viewer frames showed the island with no sea, no rivers and no sky effects; the
user asked where the game's water/waterfalls/rivers/sky were.

**Root cause of the missing sea.** The 117 captures' water PSOs use `ZFunc GREATER` because the 117
engine is **reversed-Z with an infinite far plane** (`depth = near / z_view`; trunk
`docs/anno117/ENGINE.md:591`, confirmed from the captured `cCameraBuffer`). This viewer's frame depth is
**standard-Z** (cleared to 1.0; the 1800 path uses LESS). Using the captured GREATER therefore inverted
the water depth test: the sea drew *over the island* (A/B diff of `--no-water` proved the water pass
tinted 62 % of the frame and never covered the water) and failed over the sky. The trunk's docs also
resolve the camera array: 3 × 848 B entries, 0 main / 1 reflection / 2 jittered, so
**`CAMERA_JITTERED` = 2**.

**Fix.** `WaterStencil.Anno117` now uses `OceanDepthFunc = Less` and `SurfaceDepthFunc = Less` (the
equivalent test in this viewer's standard-Z frame), with the translation documented and
`WaterStencilTests` updated. Frames: **117 `545D2EF1…`** (was `B0C6603A…`; the sea is now around the
island), **1800 `8A808DCE…` byte-identical** (no 1800 change). Suite 519 passed (5 stencil tests).

**What the trunk's `docs/anno117/WATER.md` says about the rest** (its "Editor against game" table and
ranked port list):

- **The water look is still 1800's.** For a 117 island the editors run Anno 1800's single 512² Phillips
  FFT with 1800's built-ins instead of 117's **2 sims × 4 bands × 256² (JONSWAP/TMA, coastal-to-
  offshore blend)**, 1800's eye-following grid instead of the 117 quadtree, and there are no band/depth
  fades, reflection (planar map + prefiltered cube), refraction blur, caustics, churn, foam RT, spray
  particles, local water areas or wetness mask yet. Ranked item 1 = port the 117 simulation
  (effect `90d40510352badbf`), item 2 = psOcean as shipped DXBC (`cb9263e71b682d6c`, needs the
  `cbWater` layout, `constants_water.fxh:26-51`).
- **Rivers/lakes do not draw at all in this viewer** (7 rivers + 2 lakes declared, **0 built**):
  the 117 per-draw colour/constant path (`cIWColorDeep`/`cIWColorShallow`/`cIWScatterColor` in
  `cbInlandWater`) is the shipped-DXBC inland binding this plan prepares. The trunk's record: rivers
  are byte-exact recovered, **lakes NOT FOUND** (mesh generation), and its ranked item 9 is exactly
  "Inland: with the data agent".
- **Waterfalls** are the separate shipped `model_water.fx` effect (`fad4fb276d59a16e`, 1220 variants);
  only the baked particle streams draw (16 here), the model-water sheets await item 5b.
- **Sky**: the 117 physical atmosphere *is* drawn, but cloud/cloud-shadow fields are unmapped (the
  session's omission list names them), so the sky is flat.
- Effects identified for the ocean work: FFT `90d40510352badbf`, physical waves
  `71ee1ef6d98504ce`, reflection `d97ac693610be8f9`, spray `bfaaee5722955fcc`, cluster flow
  `c7fe962bbe23d26e`, inland `9c92f829d6117667`, model water `fad4fb276d59a16e`.

### Round 29 — "the water is like broken glass": the 117 surface sampled its wave map 256x too densely

**Reproduced headlessly** (the viewer already supports a camera override, so no interactive session was
needed): `--game 117 celtic_island_3rdparty_trader_02 --target 96,1,150 --distance 40 --pitch 3` shows
the sea as light grey with large dark triangular shards — the user's "broken glass flowing", at a
shoreline camera.

A/B evidence, one factor at a time (all 1280x720, same camera):

| A/B | result |
|---|---|
| `--no-water` | shards gone (they are water pixels) |
| `ISLAND_NO_WATERFALLS=1` | **byte-identical** frame (not the particle streams) |
| `ISLAND_NO_WATER_FFT=1` | clean mirror-like surface (no shards) -> the FFT inputs |
| `ISLAND_OCEAN117_CPU=1` | **same shards** as the compute chain -> not a GPU-chain bug, the field itself |
| `ISLAND_WATER_NO_DISPLACEMENT=1` (neutral t48, 117 gradients) | **no shards** |
| `ISLAND_WATER_NO_GRADIENTS=1` (117 t48, neutral t49) | **shards persist** -> the displacement map |

**Cause.** The surface's `WaveCoords(world) = world * cUVScale` (`Water.hlsl`, water_ocean.fx:129) and
`cUVScale` came from the 1800 shipped formula `1/(patch x displacementScale)` — 0.125 for the 117
chain's 2048 m patch. The 1800 shipped chain writes its wrap-up map in displacement-scaled space, where
that formula is right; **the viewer's own 117 chain (`Shaders/Ocean117.hlsl`) writes its field in patch
space**, so the matching scale is `1/patch` (0.000488). With 0.125 every vertex read the 512^2 wave map
256x too densely, i.e. an unrelated wave at each vertex, and the sea tore into shards.

**Fix.** `OceanFftConstants.From117` now sets `UVScale = 1/patchLength` (comment cites the A/B and why
the 1800 formula does not transfer). Diagnostic switches `ISLAND_WATER_NO_DISPLACEMENT` /
`ISLAND_WATER_NO_GRADIENTS` were added to `CreateOceanFft` for the A/B and print their state.

**Started, not finished.** `OceanFftConstants` gained `BandMinK`/`BandMaxK` (viewer band-pass rule for
the shipped 2521/1201/211/31 m cascade) and `OceanSpectrum117.H0` now skips modes outside the band;
the second (band-2) chain and its `cSmallWaveGradientMap` (t50) binding are **not wired yet** — the
plan is to add them once the displacement fix is confirmed on a frame.

**Verification pending the GPU.** Claude's trunk session holds the GPU lock ("117 clock timers A/B",
pid 18692, qrenderdoc). A waiter (`%TEMP%\opencode\build-run-2026-11-16\lowcam\uvfix_gate.ps1`, armed)
renders the shoreline and default frames as soon as the lock frees and logs their hashes; nothing here
is called verified until those frames are read.

### Round 30 — Anno 117's CGameClock is implemented in the viewer (--game-speed / --paused)

The engine clock decoded in the trunk (`docs/anno117/ENGINE.md` §"Game clock, game tick and game
speed", 2026-11-16) is now transcribed in `src/IslandEditor.Viewer/Environment/GameClock117.cs`:
real time `clock+0x40`, speed-scaled step `+0x50` = delta × speed × catch-up, game step `+0x58` =
`clamp(step, 0, tickBoundary − game + 100)`, game time `+0x68`, unscaled time `+0x70`,
`CGameClock::NextGameTick` kinds 1/2/3 with the **100 ms** tick, speed set from shipped asset **GUID
140416** (`GameSpeedFeature`: Normal 1 / Fast 2 / Fastest 5, clamp 0.1..fastest, the 0.5 one-tick
factor), the unpause world-time re-base and `UnpauseForOneTick`. `catchUpFactor` (`clock+0xb4`) is the
one field the trunk marks NOT FOUND and stays 1 with that note.

**Wired**: a 117 session's `SceneSeconds` is now the clock's **game time** (speed-scaled, pausable);
1800 keeps the viewer wall clock. `--scene-time` still freezes the clock at the chosen instant
(deterministic screenshots), `--game-speed 2|3|4` sets the level and `--paused` starts paused. The one
line printed at clock creation and the `RO-CLOCK117` omission state that the **mapping of the
individual cbPerFrame members to game vs real time is NOT FOUND**, so one mapping (game time) is used
for every animated input until the normal-vs-paused capture A/B decides it.

Tests `GameClock117Tests` (8): the 100 ms tick cadence, speed scaling (1/2/5 and the clamps), the
pause stall at boundary + 100 ms, the huge-delta clamp, the unpause re-base and the one-tick factor.
Suite **527 passed** (was 519), build 0 warnings.

Not done, and why: the renderer's per-constant clock mapping — the capture that decides it is the
`cbPerFrame` normal-vs-paused A/B (trunk's decisive method); the GPU was held by the trunk session's
own clock replay for most of this round.

### Round 31 — all 13 captures catalogued (and re-mining after a write-race fix); 117 small-wave band chain wired

**Capture catalogue.** New `tools/rdc/rd_inventory.py` mines a capture in one pass: the marker/region
tree with event ranges and draw/dispatch counts, every draw inside the water markers, and for one
representative draw per water marker the full bound state (PSO, root signature, topology, draw args,
shader ids/entries, **every constant block with decoded values**, every SRV/UAV with register and
texture description, render targets, depth, input assembler with the shipped vertex/index bytes).
`docs/audit/captures117/` now receives one JSON + log per shipped 117 capture (13, 67.3 GB).

The first run catalogued all 13 in ~4 minutes but the runner killed qrenderdoc 1 s after the JSON
appeared, while `json.dump` was still serialising: 12 files were truncated (only `f190` and the menu
frame parsed). Fixed: the dump writes `<name>.json.tmp` + `fsync` + `os.replace` (atomic), vertex
blobs capped at 256 KB, and the runner waits for the final name and lets the process exit. The 12
truncated files were deleted and the re-mine is armed (resumable; it was queued behind the trunk
session's `117 full extract anno117_clock_frame11861.rdc` replay).

**What the catalogue already shows** (from the valid menu capture, event 1420, `MT_WATER Render Ocean
Wetness Mask`): `cbWater` → `cWaterColorDeep` (0.0001829, 0.0013732, 0.0038619), `cWaterColorShallow`
(0, 0.5627, 0.6462), `cScatterColor` 1, `cScatterStrength` 0.1, `cViewDepth` 0.1, `cWaterCausticsOffset`
(0.8239, 0, 0.3239, 0.4) — and `cbPerFrame` → `cTimer` (45.596, 0, 3645.597, 45.596), `cRealTimer`
(58.356, 1.876, 79789.961, 0), `cTimeOfDay` (0.5, 1, 0.5, 1), `cDayNight` (1, 0, 1, 0): the clock
values ARE in the capture, so the per-member clock mapping can be built from these dumps once all 13
are in.

**117 small-wave band chain.** The 117 ocean arm now creates a second `OceanWaves117` over the same
spectrum and chain geometry, band-limited to `k = 0.2 .. Nyquist` (the representable part of the
shipped band 2, patch 211 m, k 0.2..1.19; band 3 is beyond the 512²/2048 m map), and binds its gradient
map as `cSmallWaveGradientMap` (t50). Before this t50 was the neutral block, so the sea had no
small-wave normal detail and read as a smooth mirror; now the near-shore ripples come from the 117
spectrum itself. `ISLAND_WATER_117_NO_SMALL=1` disables it as a diagnostic.

Build 0 warnings; suite **527 passed**, plus a new `OptionsParseTests.GameClockOptionsParse` for
`--game-speed` / `--paused`.

### Round 32 — handover: the trunk session takes the 117 water fixes/gaps

The user has handed all 117 water bugs/gaps to the trunk (Claude) session. State of this checkout for
that handover, so nothing has to be rediscovered:

**Landed and verified here**
- **117 water depth test**: the capture states are reversed-Z (`ZFunc GREATER`); this viewer's frame
  depth is standard-Z, so the equivalent is `LESS`. `WaterStencil.Anno117` now uses `Less` for the
  ocean and the (viewer) inland surface — before this the sea drew over the island and never over the
  water (117 frame `545D2EF1…`, 1800 unchanged `8A808DCE…`).
- **117 wave-map UV scale**: the 117 chain writes its field in patch space, so `cUVScale` must be
  `1/patch` (0.000488), not the 1800 formula `1/(patch × displacementScale)` = 0.125 — with 0.125 every
  vertex sampled an unrelated wave and the sea shattered into "broken glass". Verified frame
  `shoreS-uvfix` `461C83C8…` (continuous wavy surface; before: shards).
- **Band-2 small-wave chain**: a second `OceanWaves117` over the same spectrum, band-limited to
  k = 0.2..Nyquist (representable part of the shipped band 2, patch 211 m), bound at
  `cSmallWaveGradientMap` t50. Wired and building; its verification frames were *not* rendered (the GPU
  was handed over) — `ISLAND_WATER_117_NO_SMALL=1` disables it for an A/B.
- **GameClock117** (`Environment/GameClock117.cs`): the decoded `rdgs::CGameClock` semantics (game vs
  real time, 100 ms tick kinds, speed from shipped asset GUID 140416 = Normal 1 / Fast 2 / Fastest 5,
  pause stall at boundary + 100 ms, unpause re-base, one-tick factor). 117 sessions render on game time;
  `--game-speed 2|3|4`, `--paused`, `--scene-time` freezes. The cbPerFrame member→clock mapping is the
  printed `RO-CLOCK117` omission (NOT FOUND).
- **Capture miner** `tools/rdc/rd_inventory.py`: per capture — marker tree with ranges/counts, water
  draws, representative pass state (PSO/root sig/shaders/args, **constant blocks with values**, SRV/UAV
  bindings with texture descriptions, RTs/depth, IA with shipped vertex/index bytes) → checked into
  `docs/audit/captures117/`. 2 of 13 valid (`ingame_water_f190`, `test_menu_frame5780`); the other 11
  are pre-atomic-write truncations and were removed. The resumable runner that finishes them is
  `%TEMP%\opencode\capture-inventory-117\inventory_resume.ps1` (cancelled for the handover; its GPU
  window also rendered the band-2 frames — re-add if wanted). 13 captures (67.3 GB) at
  `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures`.
- **Diagnostics for the trunk's A/Bs**: `ISLAND_WATER_NO_FFT`, `ISLAND_OCEAN117_CPU`,
  `ISLAND_OCEAN117_COMPARE`, `ISLAND_WATER_NO_DISPLACEMENT`, `ISLAND_WATER_NO_GRADIENTS`,
  `ISLAND_WATER_117_NO_SMALL`, `ISLAND_NO_WATERFALLS`, `ISLAND_NO_WATER_FFT`.

**Remaining gaps (unchanged, documented)**
- 117 ocean look: port the shipped `water_ocean.fx` `psOcean`/`vsOcean` (`cb9263e71b682d6c`) with the
  real `cbWater`, and the 117 2-sim × 4-band FFT (`90d40510352badbf`) — trunk `docs/anno117/WATER.md`
  ranked items 1–2; foam/reflection/caustics/churn/wetness/local water/spray follow.
- 117 inland water: the shipped-DXBC draw. All data layers are built and tested here
  (`InlandWaterVertex117`, `InlandWaterConstants117`, `DxilShader` register map, the ISG1 input
  signature, the captured fixed-function states); the binding plan is
  `docs/anno117/tools/SHIPPED-INLAND-BINDING-PLAN-2026-11-15.md` (target-format constraint, root
  signature, four PSOs, SRVs, pass order).
- Model-water waterfalls (shipped `model_water.fx`, `fad4fb276d59a16e`) and the 117 sky's clouds.
- `docs/anno117/tools/SHIPPED-INLAND-BINDING-PLAN-2026-11-15.md`, `CAPTURE-12088-WATER-PASSES-2026-11-15.md`
  and rounds 1–31 of this handoff are the full record.

Build 0 warnings, suite **528 passed**.

### Round 33 — 1800 lakes drawn from the serializer default; waterfall night/ColorBoost and the atlas identity

This session worked the 1800 side of "waves / lakes / waterfalls" plus the two test-side defects that
the current install exposes. Nothing here re-derives a captured value.

- **1800 colourless lakes are drawn.** `CPropertyLake FUN_14105e000` / `CPropertyRiver
  FUN_140da6080` default `WaterColor` to `0xff0a5596`, `RenderFlags` to 3 and a river's
  `Turbidity` to 1.0 (trunk `docs/anno1800/WATER.md` §"serializers"). `RiverMesh.DefaultWaterColorArgb`
  carries it; `RiverMesh.Build(splines, game)` applies it for 1800 only (117 has no `WaterColor`
  field) and counts `DefaultedWaterColor`; `RiverFlowMap.Build` uses the same per-game rule so the map
  still covers exactly the drawn strips. Lake population **6 declared / 6 built** (was 2), tests
  `RiverMeshTests`/`LakePopulationTests`/`RiverFlowMapTests` updated to the per-game rule, frame
  `moderate_s_05` = "lakes 1 declared, 1 built" with the lake visible at its stored y.
- **`WaterInfo` returns the shipped fill for a mask-rejected cell.** The engine's session grid is
  filled `0x0000ffff` = (1,1,0,0) and the island's populated strip is copied in through the per-cell
  mask (`0x141d9610` at `0x141d19126`); a copied cell is never all-zero. The viewer's island-only
  texture arrives as (0,0,0,0) for a rejected cell, which made the wave-set blend, normal scale and
  transparency ramp step at that edge; `Water.hlsl` `WaterInfo` now returns the fill there. This is
  the "waves stop at a hard band around the island" artifact.
- **Waterfall night darkening and `ColorBoost` applied.** `functions_particle.fxh:655-696` multiplies
  the particle colour by `1 - cDayNight.y * 0.65 * DarkenAtNight` and by the material's
  `pow(byte * 0.07, 2.1) + 1` (`FUN_141ede090`). Both keys were parsed and unused; they now travel in
  the emitter block (`emitterShading`, floats 36..38) and the PS applies them. Measured on the
  campaign islands: 61 of 69 (`campaign_moderate_player01_01`) and 32 of 32 (`moderate_l_01`)
  emitters set `DarkenAtNight`, so daytime frames are unchanged and the falls no longer stay
  full-bright at night. `ReceiveShadows` is still not applied (no shadow map in this pass) and prints
  `RO-WATERFALL waterfall.receiveshadows`.
- **Atlas identity fixed.** A stream material with no `cropUVWH` was given `(1,0,0,1)` as the
  (u0,v0,du,dv) identity, i.e. `du = 0`: every particle sampled the atlas's u = 1 column. It is
  `(0,0,1,1)`, the same tuple `UploadCropRow` writes for an empty row. No shipped waterfall on the
  campaign islands hits it (the `waterfall.crop` line does not fire), so it is a latent fix.
- **The shipped inland effect hash moved with the install.** `DxilShaderTests` and
  `ShippedInlandEffectTests` hardcoded `9c92f829d6117667`; the installed build carries
  `80af7762aacae708` (40 `.fxo` members, 14 techniques, `RiverDefault` present), which is the hash the
  trunk already recorded as current. Both tests now accept either hash and still identify the effect
  by its technique set, so the three tests pass again.
- Build 0 warnings; suite **528 passed, 0 skipped**. Render smoke (640x360, `--scene-time 100`):
  1800 `moderate_s_05`, `moderate_s_11`, `campaign_moderate_player01_01`, `moderate_l_01` and 117
  `celtic_island_3rdparty_trader_02` all exit 0, 100 % non-clear; the 117 hash is unchanged from the
  pre-session frame (`D5E74A8A…`), so the shared shader edit moved no 117 pixel.
- **Not done here:** the 117 inland draw (rivers 7 declared / 0 built, lakes 2 / 0 on the trader
  island — the shipped-DXBC binding is unchanged), the waterfall soft-particle depth fade (needs the
  depth copy bound as `t7`), and the omission baseline is now one code stale (`DEF-WATER-COLOUR`
  appears on 4 lakes) until the next accepted population run rebuilds it.
- **Open finding for "waves": a large oval surf artifact in the 1800 sea.** Reproduced at 1280x720
  `moderate_l_01` (crop `980,380..1280,680`): the open sea carries one huge oval patch of concentric
  wave normals. A/B with the diagnostic switches: `ISLAND_NO_WATER_SURF=1` removes it completely,
  while `ISLAND_NO_WATER_FFT=1` leaves it (same crop) and `ISLAND_WATER_NO_GRADIENTS=1` leaves it; it
  is unchanged after `--warmup 40`, so it is not the simulation's first-frame state. The owner is the
  surf path (`Passes/PhysicalWavesPass.cs` / `Shaders/PhysicalWaves.hlsl` and the
  `cPhysicalWavesMap0/1` sampling in `Shaders/WaterPatch.hlsl`). Not fixed here: the mapping and the
  per-frame wave-maker uniforms the engine feeds the sim were not established, so no value was changed.
  Frames: `%TEMP%\opencode\water-fix-2026-11-16\ab1800\{base,nosurf,nofft,nograd,warm40}*.png`.
- **Waterfall soft particles: attempted, reverted, reported.** The shipped fade is readable
  (`particle.fx:896-903` calls `GetSoftParticleFactor`, `functions_particle.fxh:654-696`, constant
  `SOFT_DELTA_THRESHOLD 0.2`) and every captured particle draw binds a depth copy
  (`cReadOnlyDepthBuffer`, resource 617). Implemented with the viewer's existing water depth copy as a
  `Texture2DMS` SRV at `t7` (the frame is MSAA, so a `Texture2D` view is rejected as d3d12:1023) plus
  the inverse view-projection and the camera forward axis in the particle camera block. The debug layer
  then reported no error, but the run **removed the device** (`DXGI_ERROR_DEVICE_REMOVED` in
  `WaterfallPass.WriteConstants`); the cause is not established, so the path was reverted and the key is
  reported instead: `RO-WATERFALL waterfall.softparticles` names the count (51 of 69 on
  `campaign_moderate_player01_01`) and the hard cut that remains where a fall meets the sea or rock.
  The pass is byte-for-byte the previous draw again, re-validated with `--debug-device`: exit 0, 100 %
  non-clear, no `d3d12:` error except the benign `d3d12:989`.
- **Additive night factor corrected** while doing that: the shipped additive branch uses
  `lerp(1.0, 0.3, cDayNight.y * DarkenAtNight)` (`particle.fx:930-940`), not the normal particle's
  `1 - 0.65 * ...`; the emitter block now carries `cDayNight.y * DarkenAtNight` and the additive flag,
  and the PS picks the right form.
