# The water-info map: what a single-island viewer may legitimately do

Game: **Anno 1800** (`Anno1800.exe`, base `0x140000000`). Date: 2026-11-14.
Scope: `WaterInfos` / `WaterFlow` → `cWaterInfoMap` / `cWaterFlowMap` / `cWaterInfoCoord`, and the
question "the engine's map is session-wide — may the viewer load one island and still be correct?".

Authoritative for the engine behaviour: `docs/anno1800/engine/ENGINE-WATER.md` **§0.0** (the
2026-11-14 capture re-measurement; #9/#10 are the rows this note rests on). Per `docs/RULES.md`, the
three labels are CONFIRMED / INFERRED / NOT FOUND; anything else is a hypothesis.

**Nothing in `src/` was changed. No build, no frame, no Ghidra run was made for this note:** every
claim below is a citation of an existing measurement or an arithmetic identity.

---

## 0. Verdict in one paragraph

**A single-island viewer is correct with an island-local map, and no session data is needed to be
correct.** The engine's grid is session-wide at 2 WS/cell (`ENGINE-WATER §0.0 #9`), but the mapping
it samples with is `positionWS.xz * cWaterInfoCoord` where `cWaterInfoCoord = 1/sessionSize` and the
texture is `sessionSize/2` cells — i.e. **texel coordinate = world/2**, independent of the session
size. The island's block is placed on that same lattice by
`cell = floor(world)/2` (`0x141d1917d`), so the island's cells land 1:1 (**CONFIRMED**, capture +
`0x141d19000`/`0x141d1917d`). Re-indexing the map to the island origin is therefore a **pure
integer translation of the texel lattice**, not a resampling: `uv = worldXZ / GridWorld` and
`uv = (worldXZ − origin) / GridWorld` + a constant offset produce the *same texel* for the same world
point. What the viewer loses is only the neighbouring islands' blocks, and those are exactly the
session filler `(1,1,0,0)`/`(127,127,1,0)` that the shader already returns outside the footprint.
So:

| question | answer |
|---|---|
| is the session size derivable from shipped data the viewer reads? | **yes** — `.a7tinfo` `MapTemplate/Size` (already parsed, field not read) |
| is the island's cell offset derivable? | **yes, for the 176 islands a session template places** — `MapTemplate/TemplateElement/Element/Position`, cells; **NOT FOUND for pool-only islands** (67 shape-B templates carry no `MapFilePath`) |
| is either needed to render one island correctly? | **no** — §3 is an identity, not a fallback |
| what does `cWaterInfoCoord` become? | **(1/GridWorldX, 1/GridWorldZ)**, i.e. `1/768` on a 768 WS island; identical sampling to the engine inside the block |
| is the local map exact on the whole population? | **301/301** islands have `WaterInfos = worldWater/2` and 4 B/cell (§3.2) |

The real defect the session question exposes is **not** the extent — it is the **layer mask**
(`0x141dd9610`), which the viewer does not read at all (§4). Building a session-sized texture before
that mask is read would only move the same wrong cells into a bigger texture.

---

## 1. The corrected engine fact (quoted, with its evidence)

`ENGINE-WATER.md:33-34`:

> **#9** "The grid is world/2 m per island (64×64 only for a 128 m island). The GPU map is a
> **session-wide** RGBA8 texture at 2 m (1184² for a 2368 m session) with every island's block placed
> at its session cell, and `cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048)." — ocean vs
> t8/t9 = 178038/178037; `cbWater.cWaterInfoCoord` captured.
>
> **#10** "It is a byte reinterpretation. Each cell is 4 bytes = RGBA8: b0 depth, b1 coast, b2
> beach/cliff, b3 static foam. `-1 0` over open sea is bytes (255, 255, 0, 0) … WaterFlow: b0/b1 =
> flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0." — 100367 texture 178037 vs
> `colony01_c_01` `WaterInfos`; 300-island corpus decode.

Supporting instruction-level evidence already in the repo (`docs/anno1800/water/WATER-COAST-BLOCKINESS.md`
§3, §7; consistent with §0.0, not superseding it):

| fact | evidence | class |
|---|---|---|
| grid dims = terrain/2 | `0x141d18d70`, `MOV EAX,[RDX+8]` / `SAR EAX,0x1` at `0x141d18dab-0x141d18db1` (height at `:dbe-:dc1`) | CONFIRMED |
| texture is single-mip `R8G8B8A8_UNorm` (format id 6) | `0x141d193b0`, `MOV dword [RSP+0x58],0x6` at `0x141d19444` | CONFIRMED |
| info fill dword `0x0000ffff` = `(1,1,0,0)` | `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`, fill at `0x141d18e2e` | CONFIRMED |
| flow fill dword `0x00ff7f7f` = `(127,127,255,0)` | `0x141d18ed3`, fill at `0x141d18f29` | CONFIRMED |
| island cell → session cell: `world = (i+0.5)·m00 + t`, `cell = floor(world)/2` | `0x141d19000`; `CVTTSS2SI` at `0x141d19171`, `SAR EAX,0x1` at `0x141d1917d` | CONFIRMED |
| per-cell layer-mask gate before the store | `CALL 0x141dd9610` / `TEST AL,AL` / `JZ` at `0x141d19126-0x141d1912d` | CONFIRMED |
| sampling is `SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0)` | shipped `include/functions_water.fxh:45-52` (sample `:51`), `defines.fxh:150`, `constants.fxh:353` | CONFIRMED |
| `cWaterInfoCoord` is a `float2` in `cbWater` | shipped `include/constants_water.fxh:16-24` | CONFIRMED |
| `cWaterInfoCoord = 1/cbPerFrame.cTerrainSize.zw` in 9/9 captures | `docs/audit/CAPTURE-WATER-EVIDENCE.md:282,303`; `docs/audit/CAPTURE-CROSSREF-1800.md:97,122` | CONFIRMED |

---

## 2. (a) Are the session size and the island's cell offset in the data the viewer reads?

**Yes for both, with one scope limit.** The document is the session **map template**, `.a7tinfo`,
which the viewer **already parses** (`src/IslandEditor.Viewer/Environment/SessionDayTime.cs:109-158`
parses every `.a7tinfo` in the index and keeps `MapTemplate/TemplateElement/Element/MapFilePath` →
`_mapsOfIsland`). It reads `MapFilePath` only; `Size` and `Position` are in the same document and are
not read.

### 2.1 Session size — `MapTemplate/Size`

| item | value | evidence | class |
|---|---|---|---|
| field | `MapTemplate/Size`, `Int32`, list (8 B = 2 ints) | repo schema `src/IslandEditor.Formats/…Schemas.Anno1800Island.MapTemplate.xml:10`; field list `docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md:209` | CONFIRMED (schema + data) |
| shipped values | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` on 71/71 templates | `docs/anno1800/island/SESSION-AUDIT-maps.md:133` | CONFIRMED |
| agrees with two independent documents | `.a7te` `Dimensions` and `TerrainManager/WorldSize` (e.g. `2048` for `moderate_ll_01`) | `SESSION-MAP-ARCHIVES-2026-11-07.md:103-109` | CONFIRMED |
| agrees with the capture | m01 (Old World) `cWaterInfoCoord = 1/2048`, and a template of that session is `Size = 2048` | `ENGINE-WATER.md:33`; `SESSION-AUDIT-maps.md:133` | CONFIRMED |
| the 2368 case | caribic session `1/2368` (`ENGINE-WATER.md:33`). **No `Size = 2368` template appears in the 71-template sample**, so the 2368 → `Size` pairing is **INFERRED** from the 2048 pairing | — | INFERRED |

So `sessionWorldSize = MapTemplate/Size` in world units (the map's cells are 1 WS: height field edge
= `2·Size+1` samples, `SESSION-AUDIT-maps.md:655`). The water-info grid is then `Size/2` cells.

### 2.2 Island cell offset — `MapTemplate/TemplateElement/Element/Position`

| item | value | evidence | class |
|---|---|---|---|
| meaning | **lower-left corner of the island square, in cells** | `docs/anno1800/island/SESSION-AUDIT-maps.md:146` — 71/71 templates, 1,400 values (`104`, `1112`, `112`, `1152`, `1160`, `136`, `408`, `608`), "PROVEN" | CONFIRMED (data) |
| width | 8 B | same; `MapTemplate.xml:18` declares `Int32` list | CONFIRMED |
| the island it belongs to | the sibling `MapFilePath` attribute of the **same** `Element` node | `docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md` §4 (shape A); `SessionAudit.cs:189-218` | CONFIRMED |

**Defect found while reading this (blocks any implementation):** `SessionAudit.cs:206-213` decodes
`Position` as **two `float32`**
(`BinaryPrimitives.ReadSingleLittleEndian`), while the schema says `Int32` list and the measured value
set is small integers. The byte pattern of `104.0f`-as-integer (`68 00 00 00`) read as a float is
`1.4e-43`. So the reader and the data disagree; **the `--sessions` report's position column is
therefore not usable as-is**, and an implementation must read two `int32` cells (and then divide by 2
for the water-info cell). Verify with `SequenceCore --sessions …` (print one row against the
template's bytes) before using it — that check was **not run** here.

### 2.3 Scope limit — not every island has a placement

`SESSION-MAP-ARCHIVES-2026-11-07.md:154-182`:

| shape | `Element` attributes | who ships it | island paths |
|---|---|---|---|
| **A** | `Position`, `MapFilePath` (UTF-16), `Rotation90`, `IslandLabel`, `FertilityGuids`, … | campaign / scenario / DLC / `_benchmark` — **26 templates**, **176 island elements, 176 resolved** | **yes** |
| **B** | `Position`, `Size` + random-island config | the whole `maps/pool/moderate` and `maps/pool/colony01` random generator — **67 templates** | **none** |
| **C** | `Position`, `Locked`, `Size` | mixed into the `_dlc12enlarged` pool templates | none |

So `Position` exists for the islands a **shipped session places**, and is **NOT FOUND** for an island
that only a random-map pool places (its position is chosen at run time). An island can also be placed
by more than one template at different positions — the mapping island → position is **one to many**,
so a viewer would have to choose a session, not just an island. That is the honest limit of (a).

---

## 3. (b) What `cWaterInfoCoord` becomes when only one island is loaded

**`cWaterInfoCoord = (1/GridWorldX, 1/GridWorldZ)` — the island's own extent — and that is exact, not
a fallback.**

### 3.1 The identity (texel lattice is translation-invariant)

Engine, per pixel: `texel = positionWS.xz · cWaterInfoCoord · (sessionSize/2)` where
`cWaterInfoCoord = 1/sessionSize` ⟹ **`texel = positionWS.xz / 2`**.
Island-local: `texel' = (positionWS.xz − origin) · (1/GridWorld) · (GridWorld/2)` ⟹
**`texel' = (positionWS.xz − origin) / 2`**.

They differ by the constant `origin/2` texels. For the same world point, the *value* read is the same
because the island's block was written to the session grid by
`cell = floor((i + 0.5)·m00 + t)/2` (`0x141d1917d`). With the island's `m00 = 2` WS
(`WATER-COAST-BLOCKINESS.md` §3) and the shipped cell of a 2 WS grid this is
`cell = i + floor((t+1)/2)` — a **pure integer shift of the same lattice for every integer `t`**, so
the island block is a translated copy, never rotated, scaled or phase-shifted. **INFERRED** as an
algebraic consequence of the two CONFIRMED formulas (engine sampling and engine blit); the runtime
value of the affine's `m00`/`t` was not read (§7).

Consequence: with one island the two formulations are **texel-identical inside the island's block**,
and outside it the engine has the session fill, which the viewer already returns:

* `Water.hlsl:345-348` returns `(1,1,0,0)` outside the footprint — **the shipped fill dword**
  (`0x141d18dd4`), not an invention;
* `Water.hlsl:364-367` returns `(127/255,127/255,1,0)` outside it — the shipped flow fill
  (`0x141d18ed3`).

The sampling **inside** the block is already the engine's: `SampleLevel` with a linear+clamp sampler
(`Water.hlsl:352`, `s1` = `MinMagMipLinear`/`Clamp` at `WaterPass.cs:551`), i.e. the same
`cLinearClampSampler` and the same `SAMPLETEXTURE2D_LOD` the shipped function uses. At the footprint
edge the viewer **switches to the fill in one step** (`Water.hlsl:345-348`) instead of letting the
sampler blend the border cell with the neighbouring session cell. With a session-wide texture that
blend is one texel wide (2 m); the viewer's step is therefore a **2 m-wide viewer rule at the island
boundary**, already labelled in the code comments, and it is the one place where "island-local" is
not bit-identical to the engine. It is unaffected by the extent question: a session-sized map would
still have to decide what sits in the cell next to the island's last one (in a single-island session:
the fill), so the step is the same either way.

### 3.2 Population check (all islands, not one)

`docs/anno1800/water/data/water-islands-1800.csv`, aggregated over every row:

```
islands: 301
worldWater width / WaterInfos width = 2 on 301/301 rows
WaterInfos bytes per cell = 4 on 301/301 rows (max 4)
WaterInfos sizes: 32x32 (28) · 64x64 (105) · 96x96 (41) · 128x128 (13) · 160x160 (82) · 192x192 (29) · 384x384 (3)
```

`worldWater` is `GameSessionManager/WorldManager/Water` (`x`×`y` cells, 1 per WS —
`SESSION-AUDIT-maps.md:703`), so **every installed island is 2 WS/cell**, including the 64 WS and the
768 WS classes. That is what makes `1/GridWorld` exact on the whole population rather than on
`moderate_l_01`. **CONFIRMED** (data, 301/301).

### 3.3 Why this is *not* the labelled "fallback" the brief anticipated

The brief allowed "if the session origin is NOT derivable, propose island-local `1/gridExtent`,
reported as a viewer rule". The origin **is** derivable (§2), and the island-local form **does not
need** it. The distinction matters for the report wording:

* not `RenderOmission` — no shipped value is missing and no engine step is skipped;
* not a "viewer rule" in the sense of a substituted number — it is the same lattice, re-indexed;
* it **is** worth an INFO line stating the two extents ("engine: session 2048², `1/2048`; viewer:
  island 768², `1/768`, same 2 WS cell, block at cell `floor((t+1)/2)`").

---

## 4. The gap the session question actually exposes: the layer mask

Independent of extent, and **not fixed by a session-sized texture**: the engine writes a cell only
when the island's layer mask keeps it (`0x141dd9610`, called at `0x141d19126`). Cells the mask rejects
keep the fill `(1,1,0,0)`. The viewer uploads **every** cell of the island's grid (147,456 cells on
`colony01_c_01`, 384×384) and reads them unconditionally, so a payload cell of `00 00 00 00` reads as
**`(r,g,b,a) = (0,0,0,0)`** instead of `(1,1,0,0)`: `r = 0` selects the *small*-wave set and `b = 0`
selects beach treatment on open sea.

| item | state | evidence |
|---|---|---|
| the predicate is a 1-bit-per-cell grid on the layer object (`+0x2a0` w, `+0x2a4` h, `+0x2a8` row stride in dwords, `+0x2b0` bits; `/8`, `BT`/`SETC`; "1 when a dimension is 0") | CONFIRMED | `0x141dd9610-0x141dd969c` |
| the rd3d/gamedata attribute that carries that bit grid | **NOT FOUND** — searched for a sibling of `WaterInfos` whose payload is `w·h/8` bytes; nothing named (scan recorded in `WATER-COAST-BLOCKINESS.md` §6.3) | — |
| would a session-wide map fix it? | **no** — the same unmasked cells would be zero in the session map too | consequence of the two rows above |

So the order of work is: mask first, extent second (and the extent is cosmetic for one island).

---

## 5. (c) Exact change list, file by file

Legend: **R** = required for the note's claim to be stated correctly; **O** = optional, only if a
session composition is ever wanted; **X** = do not do.

### 5.1 Required — make the run *say* what is true (no visual change)

| # | file | change | risk |
|---|---|---|---|
| R1 | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:95-96` | Replace the `Log.Info("water.open-ocean", …)` text. It currently asserts an engine fact that is false: *"outside the WaterInfos footprint … there is no cWaterInfoMap cell, so … WaterInfo returns the deep end of the r channel (1) with 0 for the coastal terms"*. The engine has no such case: the grid is session-wide and pre-filled `(1,1,0,0)` (`0x141d18dd4`), islands write only masked cells (`0x141d19126`). This was already ordered in `WATER-COAST-BLOCKINESS.md` §2.3 step 2 and is still in the code. | **none** — `Log.Info` carries no omission code, so the baseline diff is unaffected. Wording only. |
| R2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs:495-496` (`UploadWaterInfos`) | Print the derivation instead of a bare size: `uv scale = (1/GridWorldX, 1/GridWorldZ)`, `cell = GridWorldX/width` WS, `session fill (1,1,0,0) outside`, and the population rule ("2 WS/cell on 301/301 shipped islands", with the evidence path). | **none** — a `Console.WriteLine`. |
| R3 | `src/IslandEditor.Viewer/Shaders/Water.hlsl:331-334`, `:341-352` | The comment block already says the viewer's coord is "the island footprint"; add the two facts that make it defensible: (a) engine texel = world/2 because `cWaterInfoCoord = 1/sessionSize` and the map is `sessionSize/2` cells; (b) the block is a translated copy of the same lattice (`0x141d1917d`), so `1/GridWorld` is an identity, not an approximation. **No arithmetic change.** | **none** — comments. Do **not** change the sampling math; it is already the engine's. |
| R4 | `src/IslandEditor.Viewer/Passes/WaterPass.cs:181-184` | Either use `WaterPlane.MinX..MaxZ` (already computed in `WaterSettings.cs:54-69` from `mesh.Min/Max` + `GridWorld`) or delete those fields. Two definitions of the same footprint is how one of them drifts. | **low** — the two agree today because the island sits at the origin with `min ≥ 0`; a mesh whose `Min` went negative would diverge. Pick one and say which. |
| R5 | `src/IslandEditor.Sequence/SessionAudit.cs:206-213` | Decode `Position` as two `int32` cells (schema `MapTemplate.xml:18`; values `104`, `1112`…), not two `float32`. Print both bytes and the value with `ReaderTrace` so the decode is checkable. | **low** — `--sessions` report only; the viewer does not consume it today. Required before O1, because O1 would otherwise place every island at `1.4e-43`. |

### 5.2 Optional — only when (and if) a session-sized map is wanted

| # | file | change | cost | risk |
|---|---|---|---|---|
| O1 | `src/IslandEditor.Viewer/Environment/SessionDayTime.cs` | Add a small reader for `MapTemplate/Size` and `Element/Position` next to `ReadSessionMap` (`:145-158`), keyed by `MapFilePath`, exposed as e.g. `internal (float SessionSize, float CellX, float CellZ)? PlacementOf(string islandBundlePath)`. **One parse of a document that is already parsed**, plus two attribute reads per element. | ~0 (0 B GPU) | **medium.** The mapping is one-to-many (an island can be placed by several templates at different positions); shape-B pool islands have **no** placement at all. A wrong choice shifts the whole coast band by 2 m per cell, which is *worse* than today's exact local map. Must be reported, never silently defaulted. |
| O2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs` (`UploadWaterInfos`, `UploadFoamAndFlow`) | Allocate `(Size/2)²` RGBA8 (1184² = 5.6 MB at a 2368 session), blit the island's block at `floor((t+1)/2)` cells, pre-fill with the two shipped dwords, and set `cWaterInfoCoord = 1/Size` + a block origin. | 5.6 MB VRAM (2368²) / 4.2 MB (2048²); one extra upload | **medium.** Only worth it with O3; without the mask it reproduces §4 in a bigger texture. Resize dependency on `--size`? No — on the session, not the window. |
| O3 | the layer-mask reader (**NOT FOUND** attribute) | Read the per-cell bit grid and skip rejected cells, so the fill survives. | 0 | **blocked** — attribute name not found. Do not invent one; search rd3d/gamedata for a `w·h/8` sibling of `WaterInfos` first. |

### 5.3 Do not

* **X1** Do not resample, crop, box-filter or pad a `WaterInfos` grid. The engine copies cells 1:1
  (`0x141d191a3`/`0x141d191ae`) and the sampler is bilinear over the same 2 m lattice.
* **X2** Do not add a new constant (e.g. `0.0004223` for `1/2368`) as a `cbWater` field to "match the
  capture": `1/2368` is only meaningful with a 1184² map, and `1/2048` is the Old World. The viewer's
  `1/GridWorld` is the same ratio exactly.
* **X3** Do not treat a missing `Position` as `(0,0)` — that is a silent default of a shipped value;
  report `NOT FOUND` and keep the local map.

---

## 6. Acceptance, gates

1. **Reader:** `SequenceCore --sessions "<game>" <out.md>` prints `Position` as two integer cells, and
   for three templates (one `Size = 2048`) the value is checked against the raw 8 bytes. (Not run in
   this session.)
2. **Data gate (already satisfiable):** re-run the CSV aggregate on all 301 islands and print
   `2 WS/cell` with the count; a non-2 ratio is a `FAIL`, not a warning.
3. **Render smoke:** all 301 islands, one headless frame each, plus one render per world size class
   (`AGENTS.md`, "Test the whole population"); no new omission code
   (`python -I tools/omission_baseline.py compare …`). R1 changes no code path, so the expected diff
   is **0**.
4. **Frame diff (only if O2 is taken):** same camera, same `--scene-time`, before/after; the island's
   own cells must be byte-identical to today's (the identity of §3.1 predicts **no** visible change
   at all). A visible change means the placement or the fill is wrong.

---

## 7. Not established (so the next agent does not re-derive it)

1. **The runtime affine `m00` and `t` of the blit** (`0x141d19000`). The 2 WS cell follows from the
   shipped grid (384 cells / 768 WS) and the `SAR 1`; the actual `m00` value was not read. §3.1
   depends only on `m00 = 2` and `t` integer, both INFERRED from that.
2. **The `.a7tinfo` attribute that carries the layer mask** — NOT FOUND (search recorded in
   `WATER-COAST-BLOCKINESS.md` §6.3: sibling of `WaterInfos` with a `w·h/8` payload).
3. **A `Size = 2368` template in this install** — the 2368 value is from the capture, not from the
   71-template sample (`1408…2560`). The `Size`→WS rule is CONFIRMED at 2048 only.
4. **`Position`'s provenance for `_dlc12enlarged` shape C** (no island path) — untested.
5. **No frame was rendered** for this note: the "no visible change" statements are algebraic, from
   CONFIRMED formulas, not measured.

---

## 8. Evidence ledger

| claim | source |
|---|---|
| session-wide RGBA8 at 2 m, `cWaterInfoCoord = 1/session`; byte channels; flow encoding | `docs/anno1800/engine/ENGINE-WATER.md` §0.0 #9/#10 (lines 33-34) |
| grid = terrain/2, format 6, fills, blit cell, mask gate | `docs/anno1800/water/WATER-COAST-BLOCKINESS.md` §3, §7 (addresses quoted there) |
| sampling formula and sampler | shipped `functions_water.fxh:45-52`, `defines.fxh:150`, `constants.fxh:353`, `constants_water.fxh:16-24` |
| `MapTemplate/Size` type and values | `Schemas.Anno1800Island.MapTemplate.xml:10`; `docs/anno1800/island/SESSION-AUDIT-maps.md:133`; `docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md:103-109` |
| `Element/Position` = lower-left, cells, 71/71 | `docs/anno1800/island/SESSION-AUDIT-maps.md:146`; schema `:18` |
| shape A/B/C and the 176 / 67 split | `SESSION-MAP-ARCHIVES-2026-11-07.md:154-182` |
| the viewer already parses `.a7tinfo` | `src/IslandEditor.Viewer/Environment/SessionDayTime.cs:109-158` |
| `Position` decoded as float32 (defect) | `src/IslandEditor.Sequence/SessionAudit.cs:206-213` |
| footprint, upload, sampling, fills | `src/IslandEditor.Viewer/Passes/WaterPass.cs:181-184`, `:327-330`; `Shaders/Water.hlsl:331-370` |
| false open-sea claim | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:95-96` |
| 301/301 islands at 2 WS/cell, 4 B/cell | `docs/anno1800/water/data/water-islands-1800.csv` (aggregate in §3.2) |
