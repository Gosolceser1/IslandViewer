# Port surveys — the plan (queued)

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Two full-population surveys the user asked for. **Nothing here is a port**: both measure, write no
mod, and leave both installs untouched.

Order: after the four reader steps, the `ghproj_anim` rebuild, and the port validator
(`docs/anno1800/engine/ANNO1800-PORT-VALIDATOR-DESIGN.md`, calibrated 301/301 shipped 1800 islands
PASS and the 6 folder-vs-`--from-index` islands identical).

## Survey 1 — every shipped Anno 117 island → Anno 1800

| | |
|---|---|
| population | **all 145** 117 `.a7m` (139 registered through `RandomIsland` / `.a7tinfo` / `MapTemplate`, 6 not — all 145 go in) |
| source | the 117 index, read-only, no extraction |
| target | references resolved against the **1800** install, the way a real port would |
| rules | the validator's 13 (0–12), each PASS / FAIL / NOT CHECKED with the field, the reader and the label enforced / consumed / ours |
| deliverables | `PORT-SURVEY-117-TO-1800.csv` (one row per island), `PORT-SURVEY-117-TO-1800.md` |

The `.md` must carry: totals per rule; islands grouped as **only transform rules** / **missing
content** / **enforced failure** (rule 0); the distinct 117 GUIDs with no 1800 record and how many
islands use each — the size of the mapping table someone would have to build; the "cannot decide"
list (session ambient, light, LUT, water colour, engine fallback behaviour); and at least one island
per 117 world size by name.

## Survey 2 — every shipped Anno 1800 island → Anno 117

The validator's rules come from **1800's** engine, so this direction needs a `--target 117` rule set
first. **A rule without 117 evidence is NOT CHECKED, never inherited from 1800.** Each 117 rule must
cite either a `ghproj_117` address or a 117 data field, exactly as rule 0 cites `0x141dd6f79` for
1800.

Known differences to turn into rules, each still needing its 117 proof:

- header gate: **117 enforces `Terrain/Version == 2`** on the keyed path — `0x1423e1ce9 CMP dword
  [RBP+0x7f],0x2 / 0x1423e1ced JNZ 0x1423e218f` (returns 0); an absent field defaults to 2 and is
  accepted (`0x1423e1c59`). Proven on `Anno117.exe` (`22-SPLAT-ORDER-117.md` §3), so the 117 rule 0
  is not inherited from 1800's `0x141dd6f79`;
- fields 117 requires and 1800 lacks (`CoarseDisplacementMap`, `MaxMeshLevel`) and 1800 fields 117
  ignores (`MaterialSetFileName`, `TintMapWidth`/`TintMapHeight`, `TintsMap`, `SlushMap`);
- material map: **the packed values are binary-compatible** (both games: six 5-bit IDs per u32, six
  5-bit alphas /31; 117 stores the same 32 bits as `R16G16_UINT` and its shader accepts the old
  `R32_UINT` form), so IDs/alphas are **DIRECT bits + TRANSFORM raster + TRANSFORM material set/order**
  — never a re-quantisation. The raster is 2× coarser per axis in 117 (array lengths, §below), so
  1800 → 117 **merges** 2×2 near-full blocks into one (up to 24 IDs for 6 slots) and downsamples the
  alphas 2×2 → 1, summed per material. **Never** derive the density from 117's `MaterialMapWidth`
  (2,560 in the field against a 320² array). Which material wins a merged cell is `NOT FOUND` until
  the 117 splat-order rule is traced;
- **material set**: 117 islands carry no `MaterialSetFileName`; the field's **default value** is
  `data/base/graphics/library/environment/material_sets/default_materialset.xml` (4 materials: IDs 1,
  26, 7, 10, with the 117-only displacement fields), applied by a get-with-default when the document
  lacks the field (`0x1423e1e57`–`0x1423e1ed8`, `0x14820dc93`–`0x14820dca7`). So a 117 island renders
  with that set, and a 117 → 1800 port must write the set it actually renders with — never assume
  1800's `terra_01.xml`;
- **splat order**: both games composite sequentially in a CPU-decided order. 1800's is known
  (`0x141de6f50`, grit-free materials first); 117's is now proven too: material-set **file order**,
  `Type==0 && GritEnabled==0` first, then `Type==0 && GritEnabled==1`, `Type!=0` drawn in neither
  pass (`FUN_1423f2e60`, `0x1423f3214`–`0x1423f33a3`, `22-SPLAT-ORDER-117.md` §1). A port keeps the
  order of the set it writes;
- per-material displacement (`DisplacementFloor`/`Ceil`, "displacement add", `TSF_DISPLACEMENT_ADD`)
  exists only in 117 and has no 1800 field: a **117 → 1800** port drops it and must report it, never
  approximate it; a **1800 → 117** port has **no source for it at all** — report it as `NOT FOUND` per
  island and never fill it with a guessed default (0 is not "no displacement", it is a value the
  shipped data did not state);
- registration: a `RandomIsland` record in `data/base/config/export/assets.xml`, selectors matching a
  117 province template, GUID inside the personal range (10,000 IDs);
- props: every 1800 GUID checked against 117's `assets.xml`.

Calibration before judging: **all 145 shipped 117 islands PASS the 117 rule set** (`--from-index` on
117), so the rules cannot invent failures.

Then: all **301** shipped 1800 islands (benchmark fixture reported separately), read via the 1800
index, references resolved against the 117 install; `PORT-SURVEY-1800-TO-117.csv` and `.md` with the
same sections.

## Final deliverable

`docs/anno117/PORT-VERDICT.md` — a short side-by-side: how many islands per direction are blocked by
an **enforced** rule, only by **transforms**, or by **missing content**, and what each class needs.
Numbers with the commands that produced them.

## Per-island ratios, from array counts — never from `MaterialMapWidth`

The material map has **two rasters** and they must be counted separately, per island:

| raster | 1800 | 117 | consequence |
|---|---|---|---|
| IDs (`MaterialIDs2`, 6 slots/word) | `GridWidth/32` per axis (1 block/WS at 0.03125) | `GridWidth/64` (0.5 block/WS) | **117 is 2× coarser per axis** |
| alphas (`MaterialAlphas2`, one per texel) | `GridWidth/16` (2/WS) | `GridWidth/32` (1/WS) | **117 is 2× coarser per axis** |

The `GridWidth/32`, `/64`, `/16`, `/32` columns are **observed on 3 islands, all `UnitScale`
0.03125 and `MaterialIDBlockSize` 2** — they are a measurement, not a rule. The survey derives the
density from the **array lengths** on every island and reports each island whose length disagrees
with the formula; the formula then becomes a population fact or gets corrected.

Measured: 1800 `3rdparty06_01` 16,384 IDs and 65,536 alphas over 128 WS; 117 `celtic_…pirate_01`
25,600 IDs and 102,400 alphas over 320 WS.

**Do not derive the density from `MaterialMapWidth` in 117**: the field says 2,560 there while the
alpha array is 320², so it does not describe the raster (`14-PORT-SCHEMA.md` §8). Use the array
lengths.

Direction, with both rasters 2× per axis:

- **117 → 1800**: IDs 1 block → 2×2 (no overflow, ≤6 inherited); alphas 1 texel → 2×2 (**upsample**).
- **1800 → 117**: IDs 2×2 = 4 near-full blocks → 1 (up to **24** materials for 6 slots); alphas 2×2 → 1
  (**downsample**, summed per material).

## What is already known and must not be re-derived

- **Geometry travels; the look does not.** 100 % of an island's own pages travel with it (tint,
  height, mesh, map images, `.a7me`), but only **~3 %** of a 117 island's external references exist in
  1800 (median 2.5 %) and **~8 %** the other way (median 8.0 %), and only ~1 % / ~6 % of those also
  agree on the folder — the rest are name-only coincidences (`15-PORT-ASSETS.md`).
- **The document is the easy half.** A drop-only transform re-encodes byte-identically and a ported
  117 island loads through the 1800 reader with a summary identical to its baseline — but over the
  1800 install it finds **0 pages and 0 materials**, because those are 117 files
  (`19-PORT-PROTOTYPE.md`).
- **Registration is a record, not a folder** (`16-PORT-ENGINE.md` §1).
- **`Terrain/Version == 2` is the one enforced gate measured in 1800** (`0x141dd6f79`); whether 117
  has an equivalent is Survey 2's first rule.

## Rules for the run

- Read-only on both installs; no extraction; no mod created; personal use only.
- One heavy job at a time, `ANNO_JVM_MAX=6g`, stop if free RAM drops below 6 GB.
- Every FAIL names the field and the file; every NOT FOUND stays NOT FOUND. "Probably fixable" is not
  a result.
- Report counts with the command that produced them, e.g. `145/145 surveyed, N with no enforced
  failure, M blocked only by transform rules`.
