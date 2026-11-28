# Anno 117 water passes in one Celtic frame — f12088

Game: 117        Topic: tools
Region: **Celtic** (Celtic Britannia, session `Province Celtic Britannia (6627)`) — Latium and Egypt NOT FOUND
Status: current
Last verified: 2026-11-15
Supersedes: -    Superseded by: -

The water pass sheet of capture `ingame_all_waters_a_frame12088.rdc`, measured in one replay that walked
every draw/dispatch of the frame and then dumped every water event's constant blocks: **2,552 water
events of 4,662**, 42 pipelines, 53 inland draws. The frame is the "Unsettled Island" waterfall and
marsh overview (`final.png`, 3840×2160).

## 0. Region scope — the rule this sheet is written under

| what | Celtic | Latium (Roman) | Egypt |
|---|---|---|---|
| capture set | 13 frames, 2026-11-15 (`celtic_island_*`) | **NOT FOUND** | **NOT FOUND** |
| preset water values (the `<Water>` block of the island's own `amb_*` document) | game data for **every** region — read per island, 1:1 from the file, never from a capture | same | same |
| capture-only values (`cbWater`, `cbInlandWater` as bound in a frame) | measured, frame 12088 | **NOT FOUND** | **NOT FOUND** |
| frame pass order / render states / formats | measured, frame 12088 | **NOT FOUND** | **NOT FOUND** |
| mesh builders (river strip, foam, spray) | measured on Celtic captures (§7) | **NOT FOUND** | **NOT FOUND** |
| exe-derived code (pass registry, constant tables) | region-independent *code* | same code, unconfirmed in a frame | same code, unconfirmed in a frame |

Every **capture-derived** number below is Celtic. The preset is not a capture value: the editor reads
each island's own ambient document, so a Roman island loads `amb_roman_*` and an Egyptian island loads
`amb_egypt_*` in every build, with or without a capture. What stays region-bound is what only a frame
shows — and no Celtic capture number may stand in for it.

## 1. What the replay covered

One `qrenderdoc` replay, phase 1 over all 4,662 draw/dispatch actions, phase 2 over the 2,552 that
match a water constant block, a `cParticle*`/SSR/reflection resource, the FFT dispatch range, or a
water-pass marker. Outputs live in the **Claude session's** `%TEMP%\anno117-water\f12088\` folder, which
is still in use (lake index buffers, `cSpectrumParams`); that session deletes it after recording and
nothing else may delete it. The `.rdc` is untouched.

| file | content |
|---|---|
| `events.jsonl` (5.41 MB) | every draw/dispatch: pass path, shaders, cb names, SRV/UAV names+ids, RTs |
| `water.jsonl` (38.50 MB) | the 2,552 water events with every constant-block value and resource names |
| `pipelines.json` | 42 pipeline states: topology, blend, depth, RT formats |
| `vbs/` | 53 `cbInlandWater` draws: vertex bytes + `inland_draws.json` |
| `final.png` | the presented frame |
| `water-pass-sheet.csv` | this table, one row per pass, with a `region` column |

Path: `%TEMP%\anno117-water\f12088\`. Reproduce in §6. **One replay at a time** — two concurrent
replays of these 5–7 GB captures crash with DEVICE_HUNG or exit silently.

## 2. Ordered pass sheet (frame 12088, Celtic)

`eid` is the RenderDoc event id; `draws / disp` are the actions in that pass; `RT` is the render-target
format from `pipelines.json` (`none` = dispatch, or no bound target).

| eid | pass | draws / disp | pipelines | RT |
|---|---|---:|---|---|
| 7638 | `PRERENDER: MT_SESSION / UpdateWetness` | 0 / 1 | 5203 | none |
| 11555–11595 | `MT_INLANDWATER (Render Inland Wetness Mask)` | 12 / 0 | 4272;4275 | 1986:`R8_UNORM` |
| 11616 | `MT_WATER (Render Ocean Wetness Mask)` | 1 / 0 | 3926 | 1986:`R8_UNORM` |
| 11630 | `MT_INLANDWATER (Apply Wetness Deferred)` | 0 / 1 | 4265 | none |
| 11658–11697 | `MT_INLANDWATER (Inland Water Reflection mask)` | 12 / 0 | 4248;4257 | 1992:`R16G16B16A16_FLOAT`, 1658:`R16G16_FLOAT` |
| 11965 | `MT_WATER (Water FFT simulation) / Waves Init` | 0 / 1 | 3815 | none |
| 11972 | `MT_WATER (Water FFT simulation) / Waves Update` | 0 / 1 | 3818 | none |
| 11979–11986 | `MT_WATER (Water FFT simulation) / Waves IFFT Vertical` | 0 / 3 | 3847 | none |
| 11993–12000 | `MT_WATER (Water FFT simulation) / Waves IFFT Horizontal` | 0 / 3 | 3851 | none |
| 12008–12279 | `MT_WATER (Water FFT simulation) / GenerateMips` | 0 / 120 | 1638 | none |
| 12286 | `MT_WATER (Water FFT simulation) / Waves Generate Gradient` | 0 / 1 | 3822 | none |
| 12293–12379 | `MT_WATER (Water FFT simulation) / Waves Generate Gradient / GenerateMips` | 0 / 40 | 1638 | none |
| 12385 | `MT_WATER (Water FFT simulation)` | 0 / 1 | 3825 | none |
| 12394 | `MT_INLANDWATER (Compute River Waves Gradient)` | 0 / 1 | 4262 | none |
| 12402 | `MT_WATER (Physical Waves Simulation)` | 0 / 1 | 3777 | none |
| 16738–16950 | `MT_WATER (Ocean reflection mask)` | 106 / 0 | 3911;3914 | 1992:`R16G16B16A16_FLOAT`, 1658:`R16G16_FLOAT` |
| 17230–17442 | `MT_WATER (Ocean water rendering) / Ocean Render Nodes` | 106 / 0 | 3897;3900 | 2003:`R11G11B10_FLOAT`, 2004:`R8_UNORM`, 1658:`R16G16_FLOAT` |
| 17487–17500 | `MT_INLANDWATER (Render Inland Waters) / InlandWater Cutout (River)` | 5 / 0 | 4033 | 2003, 2004 |
| 17508–17530 | `MT_INLANDWATER (Render Inland Waters) / InlandWater Cutout (Lake)` | 7 / 0 | 3992 | 2003, 2004 |
| 17539–17597 | `MT_INLANDWATER (Render Inland Waters)` | 17 / 0 | 4030;4071;4074 | 2003, 2004 |
| 17619–17625 | `MT_WATER (Update Water Effects)` | 0 / 2 | 3969;3975 | none |
| 17656–25812 | `MT_WATER (Render Water Effects) / ExecuteIndirect(maxCount 1, count <1>)` | 2040 / 0 | 3987 | 2003, 2004 |
| 25946–26058 | `MT_PARTICLE (Particles After Transparent)` | 57 / 0 | 1017 | 1994:`R16G16B16A16_FLOAT` |
| 26083 | `MT_PARTICLE (Particles Composite)` | 1 / 0 | 1045 | 2003, 2004 |

The scanner also returns 11 non-water passes; they are in the CSV with their `why` column (the REBLUR
reflection chain, and a `Transparent Environment` compute that only *reads* `cParticleColor` /
`cParticleViewZ`). Do not read them as water passes.

Key render states: the scene colour target is **2003 `R11G11B10_FLOAT`** with **2004 `R8_UNORM`**
alongside and depth **1662**; the wetness mask is its own **`R8_UNORM` (1986)**; the reflection mask is
**`R16G16B16A16_FLOAT` (1992) + `R16G16_FLOAT` (1658)**; the particle RT is **1994
`R16G16B16A16_FLOAT`**.

## 2.1 All 13 captures — the same order, different content

The 13 `verify\*.txt` reports carry each frame's water markers with event ids, so the *order* can be
compared across the set without replaying anything. Result: **every in-game frame's marker sequence is
a subsequence of 12088's** — the water pass order is the set's, not one frame's. What varies is which
water bodies exist in view. The matrix, with the event id of every marker in every capture and the
action count per capture, is `docs/anno117/audit/capture-marker-matrix-2026-11-15.csv`.

| capture | markers | vs 12088 | missing markers | extra markers |
|---|---:|---|---:|---:|
| 12088 | 31 | — | 0 | 0 |
| 12805, 14905, 16228, 25558 | 31 | subsequence | 0 | 0 |
| 21767, 25932, 14138 | 30 | subsequence | 1 (`InlandWater Cutout (Lake)`) | 0 |
| 13313 | 30 | subsequence | 1 (`InlandWater Cutout (River)`) | 0 |
| 14436 (sky only) | 27 | subsequence | 3 (ocean rendering, ocean nodes, lake cutout) | 0 |
| 18050 | 35 | subsequence after filtering | 0 | **4** — see below |
| f190 (menu) | 2 | subsequence | 29 | 0 |
| 5780 (menu) | 26 | subsequence | 4 | 0 |

The 18050 exception is one contiguous segment, **eids 10096–10120**, before the main water rendering:
`SET_MRT: RT_PHYSICAL_WAVES` (10096), `MT_PARTICLE (Wave Particles)` (10101), `SET_MRT:
RT_OCEAN_FOAM` (10115), `SET_MRT: RT_PHYSICAL_WAVES` (10120, second target set). Its pass tree shows
the segment holds exactly **one draw**: `MT_PARTICLE (Wave Particles)` at eid 10112, 6 indices ×
3 instances; the three `SET_MRT` entries are target-set markers with no actions of their own. It is
the only in-game frame with the wave-particle and ocean-foam segment; the other ten run the same
31-marker order without it. So the order is set-wide for Celtic, the *draw counts and formats* below
are still 12088's, and the wave-particle segment is measured in **1 of 11** frames — do not read it
as "every Celtic frame has wave particles".

**Draw counts** (same pass sheet run on the 12805, 21767 and 25932 dumps, CPU only; the 12805 dump
is the Claude session's, built into a pass sheet on 2026-11-15). The sheets are checked in as
`capture-12805-water-passes-2026-11-15.csv`, `capture-21767-water-passes-2026-11-15.csv` and
`capture-25932-water-passes-2026-11-15.csv` in `docs/anno117/audit/`; content drives the counts
everywhere except the spray pair.

| pass | 12088 | 12805 | 21767 | 25932 |
|---|---:|---:|---:|---:|
| `Render Inland Wetness Mask` | 12 | 3 | 2 | 4 |
| `Inland Water Reflection mask` | 12 | 3 | 2 | 4 |
| `Ocean reflection mask` | 106 | 4 | 35 | 14 |
| `Ocean Render Nodes` | 106 | 4 | 35 | 14 |
| `InlandWater Cutout (River)` | 5 | 2 | 2 | 4 |
| `Render Inland Waters` | 17 | 5 | 4 | 8 |
| `Update Water Effects` (dispatches) | 2 | 2 | 2 | 2 |
| `Render Water Effects` (`ExecuteIndirect` calls) | **2,040** | **2,040** | **2,040** | **2,040** |
| `Particles After Transparent` | 57 | 55 | 26 | 43 |
| `Particles Composite` | 1 | 1 | 1 | 1 |

`Update Water Effects` (2) and `Render Water Effects` (2,040 calls) are fixed in all four frames in
*call count*; the spray's instance count is zero in these four but not in 16228 (§4). Everything else
scales with what is in view, and the particle pass
varies the most (57 / 55 / 26 / 43). 21767 and 25932 also classify `MT_MODEL (CutOut (G-Buffer))` and
`MT_MODEL (CutOut Shadow)` as water (and 21767 `Transparent object Reflection mask`) where 12088 does
not — those draws bind a water block in those frames, so the classifier pulls them in; they are not
extra water passes.

**All 13 captures.** Five have a dump pass sheet (12088, 12805, 16228, 21767, 25932) and eight were
measured with the action-list-only `pass_tree.py` (f190, 5780, 13313, 14138, 14436, 14905, 18050,
25558; one replay each, ~15 s). Across all **11 in-game frames** the two fixed passes hold —
`Update Water Effects` = 2 dispatches and `Render Water Effects` = **2,040 `ExecuteIndirect` calls** —
and every other pass scales with content: wetness mask 1–43 draws, inland reflection mask 1–43, ocean
reflection mask 4–245, ocean nodes 4–245, river cutout 1–19 (absent in 13313), inland surfaces 1–62,
particles 7–136 (absent in 16228, 13313, 14138 and 14905). The two menu frames contain none of these
ten passes: 5780 pushes the water markers but its only water actions are the ocean-wetness mask,
`Apply Wetness Deferred` and the FFT; f190 has a single dispatch. The per-capture numbers are
`docs/anno117/audit/capture-pass-counts-2026-11-15.csv`.

## 3. The water constants are the Celtic ambient document (verified)

`cbWater` in frame 12088 against `data/base/config/engine/ambientsettings/amb_celtic_01.xml`, `<Water>`:

| element | document | captured `cbWater` | rule |
|---|---|---|---|
| `WaterColorDeep` | 0.09, 0.17, 0.25 | 0.005004, 0.020276, 0.047366 | `pow(x, 2.2)` |
| `WaterColorShallow` | 0.047059, 0.537255, 0.458824 | 0.0012017, 0.2549160, 0.1801447 | `pow(x, 2.2)` |
| `ScatterColor` | 0.45, 0.59, 0.63 | 0.1726106, 0.3132379, 0.3618672 | `pow(x, 2.2)` |
| `ScatterStrength` | 0.15 | 0.15 | unchanged |
| `AbsorptionShallow` | 0.3 | 0.3 | unchanged |
| `ShallowWaterDepth` | 0.999 | 0.999 | unchanged |
| `ViewDepth` | 4.6 | 4.6 | unchanged |

Maximum delta over the nine colour components: **5.3e-8** (float32 round-trip), so the transform is
`pow(x, 2.2)` — not the sRGB curve. **The frame's ambient is `amb_celtic_01` (INFERRED from the value
match):** of the Celtic documents that islands actually use — `amb_celtic_01` ×53, `amb_celtic_03` ×4
(`12-GAMEDATA.md`:462) — `amb_celtic_03` carries `ScatterStrength` 0.1, and the capture has 0.15.
`amb_celtic_05` and `amb_celtic_06_test` share the block but are assigned to no island. The `.rdc`
stores no island and no ambient name, so this is a value match, not a read of the session.

For contrast, the Roman and Egyptian blocks (`amb_roman_01`, `amb_egypt_01` — **identical to each
other** in every `<Water>` field) are: deep 0.058824/0.188235/0.286274, shallow 0.756863/0.94902/1.0,
scatter 0.129412/0.337255/0.4, `ScatterStrength` 0.18, `AbsorptionShallow` 0.6,
`ShallowWaterDepth` 0.31, `ViewDepth` 9. **Not one of those numbers was captured, and none may stand in
for the Celtic values.** They are not "missing", though: the editor must load them for a Roman or
Egyptian island from that island's own document. What is `NOT FOUND` is a *captured frame* of those
regions — the values a preset does not carry (pass order, render states, formats, builder behaviour).

## 4. Waterfall — the river strip, plus a spray system

Frame diff on scene RT 2003 (`R11G11B10_FLOAT`), same replay, same camera:

| eid | what happened | fall in the crop |
|---|---|---|
| 17530 | after the lake cutout, before the inland-water surface draws | **absent** |
| 17600 | after the 17 `MT_INLANDWATER (Render Inland Waters)` draws | **present** |
| 25812 | after all 2,040 `Render Water Effects` calls | unchanged (mean luma 22.4 → 22.4) |
| 26070 | after the atmosphere/volumetrics steps, **before** the particle composite (26083) | ribbon unchanged; +2.2 luma from a **non-water** composite in that window |

Between 17530 and 17600 there are exactly 17 actions, all `MT_INLANDWATER (Render Inland Waters)`
(pipelines 4030 / 4071 / 4074). So the falling water is the **inland-water geometry** — the river
strip going over the cliff — not a particle and not a dedicated waterfall pass.

**In 21767 the fall also has model-water meshes.** Two `MT_MODEL (Transparent Models)` draws (eids
8445, 8450) of a 312-index mesh with 18 instances each, RT 2003/2004, VS `15d26f83`, PS `afde1cbc`,
`cbMaterialIndex`/`cbModel` bound. The Claude session's data match names the mesh
`waterfall_thin_02.rdm`: asset GUID 51204, variation 1, **9 placements** on
`celtic_island_3rdparty_trader_02` (the island carries 13 waterfall assets in total — those 9 plus
4 × 51202 `waterfall_01`, a different mesh). The draw counts here are read from the dump; the asset
names and placement counts are that session's, and its material and the baked particles are in §7.
12088 has no such draw (its only 312-index draws are `MT_DISTANCECLUSTER` shadows), so there the fall
is the river strip alone.

**The 2,040 spray calls draw only where the spray spawns.** `MT_WATER (Render Water Effects)` issues
**2,040 `ExecuteIndirect` calls with `numIndices` 4** — a fixed-size loop, not 2,040 effects.
Instance counts from the five dumps: **all 0** in 12088, 12805, 21767 and 25932, but **4 calls with 8
instances each** in the coast frame **16228** (`{0: 2036, 8: 4}`; eids 21172, 21176, 21180, 24168).
RenderDoc therefore does resolve the GPU-written args and the zeros elsewhere are real — nothing
spawns in those frames, while 16228 draws the spray at breaking waves. In 12088 the fall area does not
change across the pass (crop mean |Δ| 0.02, 0.06 % of crop pixels above 2/255 — sparse replay
speckle, no geometry), which is what zero instances predict. The spray *system* is `Update Water
Effects` (2 dispatches, 8×5×1) writing UAVs `cSprayParticles` + `cSprayDrawArgs`.

**The +2.2 luma at 26070 is not the particles.** The 57 water-classified `Particles After Transparent`
draws (58 actions: the pass opens with a 4-vertex `DrawInstanced`, pipeline 1053, no constant block,
RT 1994, which the water classifier does not tag) write RT **1994** only (UAV `cTextureFeedback`);
between 25812 and 26070 the only event that writes RT 2003
is **`UpsampleScatteringVolumeBuffer` at eid 25918** (RT 2003/2004) — the scattering-volume composite,
a non-water pass. The `Transparent Environment` / `ComputeAtmosphereEnd` dispatches write
`cScatteringTarget` (2039/2040), not the scene colour. The **particle composite at 26083 (which does
write RT 2003/2004) was not snapshotted**, so the particles' visible contribution in *this* frame is
unmeasured. An earlier version of this page said the composite added the veil; that was wrong.

**The composite is the visible mist, and it was measured on frame 21767.** The composite is the same
pass in both frames — pipeline 1045, VS `97679d7f`, PS `bfc3093c`, the same blend, RT 2003/2004 from
RT 1994 — so the 21767 measurement applies to the pass at 26083 here even though 12088's own output
was not saved. The step was isolated
in one replay of 21767 (RT 2003 saved at 16779, 16839, 16864; crop from 21767's own `final.png`,
rect `2262,967,2531,1890`): the 26 `Particles After Transparent` draws (16780–16839) leave the scene
colour alone — no draw/dispatch writes RT 2003 in that interval, crop mean |Δ| 0.059 and 0.18 % of
crop pixels above 8/255 — while the composite at **16864** raises the fall crop's mean luma
**37.2 → 154.8** (mean |Δ| 117.6, 92 % of crop pixels changed, 654,502 pixels = 7.9 % of the whole
frame). So the particles are the white spray/mist of the fall; in 12088 the same composite sits at
26083 but was not saved. **Celtic evidence only** — a Roman or Egyptian waterfall is NOT FOUND until
captured.

## 5. What this sheet does not establish

- **Latium (Roman) and Egypt:** everything — capture set, water values, pass order, formats, builders.
- **The island.** The `.rdc` has no island name; the ambient match pins the document, not the island.
- **Per-quad attribution.** The 2,040 spray quads carry one `cInstanceOffset` per draw; the instance
  data lives in a buffer, so which effect each quad is was not attributed — only that they do not
  paint the fall in this frame.
- **The particle veil.** Measured on 21767, not on this frame: the particle draws write RT 1994 and
  leave RT 2003 unchanged, and the composite at 16864 adds the white mist (crop luma 37.2 → 154.8).
  In 12088 the composite at 26083 (RT 2003/2004) was not snapshotted, and the +2.2 in the fall crop
  belongs to `UpsampleScatteringVolumeBuffer` (25918), so 12088's own particle contribution is
  unmeasured.
- **Draw counts and formats** are 12088's. The *order* is set-wide (§2.1 — all 11 in-game frames are
  subsequences of this one), but another frame's per-pass draw counts, pipeline states and formats can
  differ with content, and only 18050 runs the wave-particle/foam segment.

## 6. Reproduce

```powershell
# <anno-editor-trunk> = the other project's root (Claude's; this tree reads its tools, never edits them)
$TRUNK = '<anno-editor-trunk>'
$env:RD_CAPTURE = 'C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures\ingame_all_waters_a_frame12088.rdc'
$env:RD_OUT     = "$env:TEMP\anno117-water\f12088"

# permanent extractor (resumable, marker-based; writes ib_<event>.bin for lakes), the one that
# produced the f12088 and f25932 dumps:
#   <anno-editor-trunk>\tools\capture\rd_water_117.py
# helpers kept next to it: rd_stencil8.py (the stencil-bit-8 cutout check), rd_buffer.py
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python "$TRUNK\tools\capture\rd_water_117.py"

# the pass sheet (CSV + console) from the dump, no replay — needs only the two JSONL files
python tools\rdc\anno117\pass_sheet.py "$env:RD_OUT" --region celtic --csv "$env:RD_OUT\water-pass-sheet.csv"

# 21767: the particle composite's pixel contribution (scene colour 2003, never the swapchain; ~25 s)
$env:RD_CAPTURE = 'C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures\ingame_water_f21767.rdc'
$env:RD_RT = '2003'
$env:RD_EIDS = '8360,8408,8424,16657,16779,16839,16864'
$env:RD_OUT = "$env:TEMP\anno117-water\ingame_water_f21767\checkpoints"
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python "$TRUNK\tools\capture\rd_rt_checkpoints.py"
# then crop 2262,967,2531,1890 (the fall: the largest near-white blob in 21767's own final.png,
# padded 8 %) from rt2003_*.png and compare mean luma and per-pixel |delta| between the events.

# structural pass: action list only, one replay per capture (~15 s), then the pass x capture matrix
$env:RD_CAPTURE = '<capture>.rdc'; $env:RD_OUT = "$env:TEMP\anno117-pass-tree\<capture>"; $env:RD_REGION = 'celtic'
& 'C:\Program Files\RenderDoc\qrenderdoc.exe' --python tools\rdc\anno117\pass_tree.py
python tools\rdc\anno117\pass_matrix.py "$env:TEMP\anno117-pass-tree" --csv passes.csv
```

The sheet's inputs are `events.jsonl` (one object per draw/dispatch: `event`, `pass`, `shaders`, `cbs`,
`srv`, `uav`, `rt`, `depth`) and `water.jsonl` (the same plus `why`, `blocks`, `resourceNames`); any
extractor emitting that schema reproduces it. One replay at a time; the extractor is resumable
(`events.jsonl` / `water.jsonl` are appended per action and already-written events are skipped).

A stale 202-line copy of `rd_water_117.py` used to sit in this tree's `tools/rdc/anno117/`; it was
removed on 2026-11-15 because it does not write that schema. The permanent copy is the
`<anno-editor-trunk>` one above.

`%TEMP%\anno117-water\f12088` is the Claude session's folder and is still in use (lake index buffers,
`cSpectrumParams`); that session deletes it after recording. Keep the `.rdc`.

## 7. Other measured facts from the Celtic captures

Measured in the Claude session (`<anno-editor-trunk>`, `docs/anno117/WATER.md`) on these same Celtic
captures, not re-measured here; recorded with the same region scope.

| fact | value | evidence |
|---|---|---|
| `cIWHeightOffset` | 0 in every inland draw (frames 12088, 21767) — inland water height is the stored path `y` | capture values |
| river strip rule | 2 vertices per stored path point, offset ±w/2 along the horizontal perpendicular of the **XZ bisector** of the unit segment directions (`n = normalize(t.z, −t.x)` with `t = normalize_xz(p[k]−p[k−1]) + normalize_xz(p[k+1]−p[k])`, one segment at the ends) — the same offset rule as Anno 1800; the per-game difference is the frame tangent **T** = the normalised **central chord** `p[k+1]−p[k−1]` (3D, single segment at the ends) for 117 against 1800s 3D bisector; `B` = horizontal across, `N` = normalize(`T × B`), `u` = cumulative 3D distance, `v` = 0 / w, `FlowSpeed` = `u0`, flags start 2/3, middle 0/1, end 4/5 | byte-exact on **294 vertices, 11 rivers, 5 islands** (frames 12088, 25932 and 21767; 21767 is `celtic_island_3rdparty_trader_02`); differs from the 1800 generator only in `T`/`N` (1800 uses the 3D bisector) |
| `cIWFlags` | the stored `River/RenderFlags` (default 3): 1 blend at start, 2 blend at end, 4 lava, 8 reverse, 0x10 ends in ocean, 0x20 global shading | capture values + stored data |
| ocean band patch dims | 2521 / 1201 / 211 / 31 | exe table |
| ocean patches | finest LOD N = 128 (32,768 indices at scale 0.125), halving per LOD | capture |
| FFT | 8 slices of 256²; physical waves map 1440² | capture |
| inland cutout | depth test ALWAYS on pixels with stencil bit 8 (set by the ocean) — inland water is drawn over the ocean, not through the terrain | capture |
| crannog pond (capture 25932) | ocean in a below-sea-level basin; that island has no `Lake` path | capture + island data |
| waterfall | river strip down the cliff (+ `waterfall_thin_02.rdm` model-water meshes in 21767) + 2,040 `ExecuteIndirect` spray calls (zero instances in 12088/12805/21767/25932; **4 × 8 in 16228**) + 57 / 55 / 26 / 43 particle draws in 12088 / 12805 / 21767 / 25932 | §4, §2.1 |
| shader provenance | 41 of 49 water shaders match `data/shaders/cache/windx12/*.fxo` byte for byte; the other 8 are the NRD REBLUR denoiser, not game `.fx` | byte compare |

### Cross-session additions — Claude session, 2026-11-15 13:55

Measured there and pasted here with that provenance; ✓ marks what was re-read from the dumps in this
tree.

- **Lake and marsh surfaces are the stored `Lake` path (GUID 1001607):** one vertex per point at its
  own y, ear-clipped into n−2 triangles. Anno 1800's lake generator (`FUN_141e3f440`,
  `inland_mesh::lake_mesh`) reproduces it **byte-exact** — identical index sequences and all vertex
  bytes — on **14 lakes, 9 islands, 2 frames** (e.g. 12805: `celtic_island_large_04`'s 56-point marsh;
  16228: 13 lakes on `large_02/03/06/08`, `medium_02/04`, `deco_05`), 335 vertices. The rule appears
  shared with 1800; the river strip may not be (different tangent).
- **The 21767 waterfall is three parts** (✓ the two model draws: eids 8445/8450, 312 indices × 18
  instances, RT 2003/2004, VS `15d26f83` / PS `afde1cbc`):
  1. the **river strip** — crop luma 10.2 → 35.7 between 8408 and 8424;
  2. **model-water meshes** — `waterfall_thin_02.rdm` (312 indices) at `MT_MODEL (Transparent
     Models)` 8445/8450, asset GUID 51204 variation 1, **9 placements** on
     `celtic_island_3rdparty_trader_02` (the island has 13 waterfall assets in total: those 9 plus
     4 × 51202 `waterfall_01`, a different mesh); material `Common [ModelWater]`, ShaderID 7,
     flip-book 16×5 = 80 frames at 0.025 s/frame (2 s loop), absorption 8, scattering 1. The
     18 instance slots per draw are not mapped to the 9 placements here — open: neighbouring
     islands in view, or two instances per placement;
  3. **baked particles** — 20 emitters (`PerConfig.EmitterMtxWorld`, row-major, translation in the
     last column) at the fall's steps, 0.3–1.5 units from the river; `cParticleEmitterPosWSRotY` is
     **not** the emitter positions. The particle data are baked textures (colour/position/rotation/
     scale/born), 51–102 frames; struct sizes from the cache `GlobalDefines`
     (`PARTICLE_MAX_MATERIAL_COUNT 8`, `PARTICLE_MAX_FRAME_COUNT_BY_128 2`): `DrawCallData` 128 B,
     `PerConfig` 144 B, `PerConfigData` 336 B.
- **Egyptian rivers use a different pixel shader.** The inland effect has one local define,
  `EGYPT_INLAND_WATER`; the Celtic `psRiver` exists only without it, so Egypt gets beach-damped
  waves, wind-gust roughness, fixed refraction 0.15 and no speed/border foam. `psLake` and the
  vertex shaders are unchanged by it.
- **Ocean.** `cWaterInfoCoord` is exactly **1/2016** (float `0x3A020821`), not 1/2000. Comparing
  12088 with 25932: the preset values, the band table and `cSettings1` (1/1440) are fixed;
  `cWaveTime` and `cWaterCausticsOffset` change (caustics `.z` = `.x` ± 0.5, `.w` 0.4, and its clock
  is not `cWaveTime`); the physical-wave origin `cSettings0.xy` follows the camera on a 1/8 grid. The
  1440 map side is confirmed two ways (180×180 groups × 8, and `cSettings1` = 1/1440). Frame **16228
  has no separate shore/foam pass** — the breakers come from `psOcean` (FFT + physical waves + foam
  RT); that is the same frame whose spray calls draw 4 × 8 instances (§4).

