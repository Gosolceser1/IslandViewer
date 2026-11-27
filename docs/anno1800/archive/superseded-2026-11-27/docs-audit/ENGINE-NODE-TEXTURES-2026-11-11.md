# Engine node textures vs the viewer — what is generated, what is shipped

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-11 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-11. Game: Anno 1800 (`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`).
Source of the engine side: the RenderDoc capture `anno1800_frame100367.rdc` and the 388 `.dds`
files dumped out of it by `named_dump.py` (both paths in §6).

This note settles two things and defers a third:

1. `cNodeGranularityMap` has **no shipped counterpart** — class 9 in the delivery trace
   (`AGENTS.md`, "End-to-End Native Data-to-Rendering"), proven by absence, not by a code path.
2. The engine's four node-texture families are now inventoried by name, size, format and mip
   count, so a per-texel comparison is a diff and not an experiment.
3. Height / normal / tint **per-texel diffs are not run**. The height diff is unblocked except
   for one mapping (§5).

## 1. Verdict

| node texture | engine (measured) | in `rd3d.data`? | class |
|---|---|---|---|
| `cNodeHeightMap` | 58 × 528² `R8_UNORM`, 4 mips | yes — `.ctt` height pages, but the page's **content is not** those grids (§5) | undetermined — producer not yet identified |
| `cNodeNormalMap` | 123 × 512² `BC1_UNORM`, 1 mip | derived — `csComputeNormalMap` input is the height page | diff not run (§5.1 gives the pairing) |
| `cNodeTintMap` | 149 × 512² `BC1_UNORM`, 1 mip | partly — tint atlas pages | diff not run; 14 nodes carry 2–4 tint pages |
| `cNodeGranularityMap` | 58 × 66² `R8_UNORM`, 1 mip | **no — 0 occurrences** | **9, engine-generated** |

## 2. The absence proof for the granularity map

`moderate_l_01`'s `rd3d.data`, 11,044,512 bytes, scanned as Latin-1 substrings:

```
Granular           0
GritMap2           1
SlushMap           1
TintsMap           1
CoarseHeightMap    1
NodeHeightMap      0
```

The four positive hits are the negative control: the document that carries every other per-island
map carries **no** granularity block. Re-measured in this session with a byte scan, independently
of the earlier report — same numbers.

Consequence, and it is the whole point of this note: there is **no reader to write**. The 66×66
`R8_UNORM` texture the engine binds at `CTerrainNodeMaterial +0xc8`
(`docs/anno1800/reference/testings/RD3D-TERRAIN.md:671`) is produced at run time. Implementing it
in the viewer means reconstructing the generator from `Anno1800.exe`, which is where its consumer
also lives (`USE_GRANULARITY_MAP` in `terrain.fxh`). Fabricating a density formula and calling it
"the granularity map" would be the same defect as the invented constants already recorded in
`AGENTS.md`.

Structural note, measured: the granularity page is **66×66**, the same grid as a shipped `.ctt`
height page (the `.ctt` work checked all 584 shipped pages at 66×66). So it is one value per
height-grid point, not an independent LOD. That does **not** identify the formula.

## 3. What the dumped pages physically contain

Read straight from the `.dds` payload (nothing rescaled, no viewer constant involved):

| family | pages | grid | format | mips |
|---|---|---|---|---|
| `cNodeHeightMap` | 58 | 528×528 | `R8_UNORM` | 4 |
| `cNodeGranularityMap` | 58 | 66×66 | `R8_UNORM` | 1 |
| `cNodeNormalMap` | 123 | 512×512 | `BC1_UNORM` | 1 |
| `cNodeTintMap` | 149 | 512×512 | `BC1_UNORM` | 1 |

Height pages, mip 0, all 58:

- per-page mean is **0.483 … 0.490** of 255 (median 0.485) — every page sits at mid-grey;
- per-page min byte is 0 on every page; per-page max runs 138 … 255;
- the union over all pages is the full 0…255 with 3.0 % of samples at 0.

Granularity pages, all 58:

- the union over all pages holds only **33 distinct byte values**, a monotone ladder
  `0, 3, 5, 9, 13, 18, 23, 29, 35, 41, 48, 55, 62, 69, 77, 85, 94, 102, 111, 121, 130, 140, 149,
  159, 170, 180, 191, 202, 213, 224, 236, 248, 255`;
- page means differ wildly (5.85 … 174.0), i.e. the map carries real per-node information;
- 37.4 % of samples are 0.

**Both observations are measurements, not an encoding.** The flat mid-grey mean of the height pages
is consistent with either an island-wide 0…1 normalisation or a 0.5-centred local offset; the
33-step ladder means a continuous density is quantised before storage. Neither tells us the
formula, and neither is used anywhere in the viewer.

## 4. The dump is reproducible

`named_dump.py` opens the capture with RenderDoc's Python API, walks every texture, keeps the four
names above and saves each as DDS:

```
renderdoccmd replay ... named_dump.py      ; RD_CAPTURE=<.rdc> RD_OUT=<dir>
```

`inventory388.py` rebuilds the id → name attribution by joining `dump.log` against the capture's
`draws.jsonl` (`stages.<stage>.resources`), and writes `node-textures-388.csv`.
Re-run in this session: **388/388 files attributed**, 58 / 58 / 123 / 149, formats and mip counts
as in §3 — the same numbers as the earlier report, from a second independent run of the join.

## 5. The height diff, run: the engine page is not the shipped grid and not the absolute height

The viewer side is now dumpable — `IslandViewer <game> <island> --dump-height-pages <dir>`
(`src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Dump.cs`, added this session). It writes, per
page:

| file | content |
|---|---|
| `<level>_<x>x<y>.r8` | 528² bytes, `round(clamp01(csSynthesize height) · 255)` — the absolute normalised height at the engine page's own size |
| `<level>_<x>x<y>.band<n>` | the three stored `Deltas` bands verbatim (528², 264², 132²) |
| `<level>_<x>x<y>.base.u16` | the `Downsampled` word grid verbatim (66² × u16) |
| `pages.csv` | placement, spacing, per-page min/max/mean, out-of-range count |

Run on the six islands that declare 58 height pages: **58 pages each, exit 0, 0 samples outside
[0,1]**. Dumps kept in `node-dump-388\viewer-pages\` (one 128-WS island and `hub_island_03`; the
other 128-WS islands' `pages.csv` too), so nothing has to be re-generated to re-read this.

**Everything the diff could test, it falsified.** Engine mip ↔ viewer grid, over all 58 pages:

| test | result |
|---|---|
| bytes equal, mip0 ↔ band0 / mip1 ↔ band1 / mip2 ↔ band2 / mip3 ↔ `base` high byte | **0 of 58** on every level (a sampled Hamming shows essentially every byte differs) |
| shape (66² cosine), best pair per level | mip0↔band0 **+0.44**, mip1↔band1 **+0.33**, mip2↔band2 **+0.16**, mip3↔base.hi **+0.84** |
| engine's own mips are a filtered pyramid? cos(mip3, box₈(mip0)) | **mean +0.22** (0.11…0.30) — they are not one height at four resolutions |
| dynamic range, absolute 8-bit (viewer) | **1…16 distinct byte values per page, median 4**; byte span 0…15, median 3 |
| dynamic range, engine page | **25…256 distinct values, median 84**; min byte 0 on all 58, max 138…255, mean 0.483…0.490 of 255 |

The last two rows are the decisive pair, and they are population measurements, not samples: a
16-world-unit page of this island has only a handful of LSBs of relief in the island's absolute
height, while the engine's page fills 84 values (median) inside the same box. So
`cNodeHeightMap` is **not** the island's absolute height quantised to `R8_UNORM`, and it is not the
stored band bytes either. Its mips are four *different* levels (528/264/132/66 = the band and
`Downsampled` grid sizes), not a `GenerateMips` chain.

Two facts also fell out of the run and are worth keeping:

- The five 128-WS islands (`scenario03_d_02`, `scenario03_d_02_aa`, `scenario03_storyisland_02`,
  `colony01_dggj_08`, `colony01_d_02`) ship **byte-identical** height pages (`.r8`, `.band0` and
  `.base` MD5s equal across all five), while their `.ctt` containers differ (10,211 vs 10,132 B,
  different decompressed payloads). The identity was checked the only way that settles it: the
  decoded `band0` bytes were found **verbatim inside** the decompressed `.ctt` payload, so the
  shared content is shipped data, not a loader that read one island five times. `hub_island_03`
  (192 WS) differs, as it must.
- Therefore "which of the five" is unanswerable from page content — and irrelevant to the encoding,
  because the engine pages match none of them. What is *not* excluded: the capture is a **loaded
  session**, so its pages may be runtime state rather than the shipped pool island's.

**Next step is on the producer, not the consumer**: find the event that writes `cNodeHeightMap`
(`GetUsage`), then `DebugThread` in it and read the store. Procedure and API calls:
`docs/anno1800/tools/RENDERDOC-PLAYBOOK.md` §6. This is also why the Domain shader is not the way in
— RenderDoc does not debug tessellation shaders (same page, §4).


### 5.1 How each page was identified

The dump keys pages by D3D resource id only, so the pairing had to come from the capture, and it does.
That is not a guess: `blocks.jsonl` holds each draw's `cbTerrainNode` values, but the constant buffer
is a ring — one resource id and one offset recur across events — so a value set is identified by
`(key, event)`, never by key alone (keying by the key alone produces 159 pages with "several"
nodes, which is the ring, not the scene). With the event included, every one of the 388 pages binds
with **exactly one** `cTrnNormalPageParams` triple `(x, y, size)` across every pass that binds it:

| family | pages | distinct (x,y,size) | pages with >1 triple | triples shared by >1 page |
|---|---|---|---|---|
| `cNodeHeightMap` | 58 | 58 | **0** | **0** |
| `cNodeGranularityMap` | 58 | 58 | **0** | **0** |
| `cNodeNormalMap` | 123 | 123 | **0** | **0** |
| `cNodeTintMap` | 149 | 123 | **0** | 14 (2–4 pages each) |

So height, granularity and normal pages are 1:1 with a node triple. Tint is not: 14 nodes carry
2–4 tint textures, which is the same shape as the "missing" tint pages already recorded for the
viewer's atlas — a lead for the tint diff, not a conclusion.

Repeatable with `nodecheck2.py` (in the dump folder). The earlier `cTrnChunkLevelParams` field is
**not** usable for identity: it flips between passes for the same page (17/18/19/20), so it is not
read here at all.

What is still open, and it is not a formula:

1. **What `(x, y, size)` means in world units.** The observed ranges do not scale uniformly with
   `size` (`size` 6 → x 0…5, y 2…4; 12 → x 1…8, y 7…11; 24 → x 6…11, y 16…23; 48 → x 17…23,
   y 29…39), so no world rect is claimed here. The viewer already owns the mapping from its own
   page key to a world rect (`TerrainHeader.HeightPageTexelWorld`); the triples only have to be
   matched to those keys, not decoded.
2. **Whether the capture's pages are shipped state or session state.** The capture is a loaded
   session; a played island can differ from its pool document, and the five 128-WS islands ship
   identical pages anyway, so page content cannot name the island.

Stated limitation, so the result is not over-read: the engine page is 8-bit, so any difference
below 1/255 is unresolvable — but the falsification above does not rest on a fine difference. It
rests on the *dynamic range*: 4 values (median) against 84, and a page whose minimum byte is 0 on
all 58 pages.

**The diagnostic added for this did not touch rendering**, and that was checked rather than assumed:
`dotnet build` 0 warnings 0 errors, `dotnet test` **408/408**, and one headless frame after the
change (`moderate_l_01`, `--size 320x180 --scene-time 100 --no-props`) is **byte-identical** to the
gate artefact captured before it — both PNGs MD5 `04ED8A9A81A5B897A0455A0EAEFC61F6`. The flag returns
before any device is created.



Normal and tint diffs are cheap to add afterwards (both 512² `BC1`), but both depend on the same
node mapping, so they come after it.

## 6. Artifacts

| what | path |
|---|---|
| capture | `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\anno1800_frame100367.rdc` (2.48 GB) |
| draw list | `...\anno1800_frame100367.rdc.draws.jsonl` |
| 388 `.dds` + `dump.log` + scripts + CSV | `...\work\captures\node-dump-388\` (54.8 MB) |
| original dump location | `%TEMP%\claude\e48cb0228cc931aa\...\scratchpad\node\` — **temporary**, copied out this session |
| inventory | `node-dump-388\node-textures-388.csv` (`rid,name,w,h,array,mips,format,bytes,dds,stages`) |
| node map | `node-dump-388\node-map.csv` (`rid,name,events,distinct_node_sigs,node`) — one row per page, `node` = the binding draws' `cbTerrainNode` fields |
| scripts | `named_dump.py` (RenderDoc replay → DDS), `join.py`, `inventory388.py` (id → name), `nodemap.py` (id → cbTerrainNode), `nodecheck.py` / `nodecheck2.py` (is the mapping 1:1), `nodestats.py` / `hstats.py` (page histograms) |

## 7. Carried forward from this session (unchanged, not re-verified here)

- gate 3 (render smoke), 2026-11-11: `TOTAL=301 FAILED=0 SLUSH_READ=301`
  (`%TEMP%\opencode\grass\gate\result.txt`); exit 0, DX12 available, no crash and a screenshot on
  all 301, run with `--no-props --size 320x180 --scene-time 100`, so props are **not** covered by
  that gate.
- tests 408/408; BC4 reader fixed; the pale-foliage factor is measured at 3.0× and **not** fixed.
- class-9 list now has one more entry: `cNodeGranularityMap`.
