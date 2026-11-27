# Audit evidence index

Dated run evidence for the gates in `AGENTS.md`. The reports are the evidence; a gate is a pass
only when its own report says so.

## Gates — 2026-11-08 (game restored)

| gate | report | data | result |
|---|---|---|---|
| 1. reader audit (all `.a7minfo`) | `ISLAND-AUDIT-2026-11-08.md` | `ISLAND-AUDIT-2026-11-08.csv` | **301/301 audited, 0 failed**, 1 documented benchmark finding |
| 2. scene / material / placement load | `PLACEMENT-SCAN-2026-11-08.md` | `PLACEMENT-SCAN-2026-11-08.csv` | **301 clean, 0 need a look, 0 failed, 0 unshipped** |
| 3. render smoke (one frame per island) | `ALL-ISLAND-RENDER-2026-11-08.md` | `ALL-ISLAND-RENDER-2026-11-08.csv` | **301/301 PASS, 0 FAIL, 0 failed invariants** |
| 4. size classes (one render per world size) | `SIZE-CLASS-RENDER-2026-11-08.md` | `size-renders/ws-*.png` | **7/7, exit 0, 0 failed invariants** |

World sizes covered: 64, 128, 192, 256, 320, 384, 768 WS.

**All four gates pass (2026-11-08):** reader **301/301**, placement **301 clean**, render
**301/301**, size classes **7/7**. The reports above are the evidence; no gate is inferred from
another.

## Gates — 2026-11-11 (terrain frame + water work)

| gate | report / data | result |
|---|---|---|
| 1. reader audit (all `.a7minfo`) | `%TEMP%\opencode\terr\island-audit-gate1.csv` | **301/301 audited, 300 PASS, 1 FINDING** — the single non-PASS is `data/sessions/_benchmark/islands/benchmark_island` with its own report. 0 unexplained failures. |
| 3. render smoke | `%TEMP%\opencode\grass\gate\gate.csv` + `result.txt` | **301/301, 0 failed, slush coverage read on 301** — exit 0, DX12 available, no crash and a screenshot on every island; run `--no-props --size 320x180 --scene-time 100`, so **props are not covered by this gate** |
| 4. size classes | — | **not run for the 2026-11-11 change set**; the last size-class evidence is the 2026-11-08 table above |

## Specs produced on 2026-11-11 (evidence, not gates)

| doc | what it settles |
|---|---|
| `docs/anno1800/water/ANNO1800-WATER.md` | the shipped ocean FFT mapped pass-by-pass to its GPU resources: per-technique root ranges → HLSL resource, the target list with formats/sizes, dispatch counts, the transition rule, and the constant-block sizes |
| `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` | which ambient occlusion the shipped terrain applies (SSAO **and** LSAO, into IBL ambient and sun diffuse only), the exact math to port, the free resources (`t25`/heap 26, ten `cbScattering` dwords, `s6`), and the ranked first step |
| `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` | the engine's four node-texture families measured from the RenderDoc dump (388/388 attributed: height 58×528² R8 4 mips, granularity 58×66² R8, normal 123×512² BC1, tint 149×512² BC1); `cNodeGranularityMap` proven **class 9** by 0 occurrences in an 11 MB `rd3d.data` that carries every other per-island map; every page mapped 1:1 to a `cbTerrainNode` triple; the height diff **run** and it falsified the shipped grid *and* the absolute height (byte-equal 0/58, dynamic range 84 vs 4 values per page), so the producer pass is the next step |
| `docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md` | how to use RenderDoc 1.47 on Anno: capture routes and options, which window answers what, the **"tessellation shaders are not debuggable"** limit that rules out the Domain shader, the python calls (`GetUsage` → writer, `DebugThread`, `GetBufferData`, `GetCBufferVariableContents`, `SaveTexture`), and the step-by-step procedure for the height-page producer |
| `docs/anno1800/water/ANNO1800-WATER.md` (old WATER-POPULATION-2026-11-11) | every shipped water feature of all **301/301 islands** (536 rivers / 8,357 river knots on 114 islands, 6 lakes, 369 coastlines, **4,765 waterfall placements**, 0 malformed) and the real water of all **9 regions / 8 documents / 5 profiles**; runtime water read from a capture (`cbWater`, `cbOceanFFT`, `cbWaterEffects`; 10 of 403 actions), which showed the shader's colour is **sRGB→linear(document)** within 0.0042 and identified the capture's region; the 505 water assets are extracted to `anno-editor-trunk\work\water-assets` |
| `docs/anno1800/water/ANNO1800-WATER.md` (old WATER-ASSETS-2026-11-11) | every water-named asset in the install, one row per file: **13 shaders, 184 effect documents, 286 textures, 22 effect meshes**, plus the 41,276 island-data paths that only matched by island name |
| `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` | the non-water renderer inventoried the same way: **17,076 paths** over 18 keywords — vegetation 9,028 / decals 5,995 / lighting 1,606 / particles 831 / post 766 / sky 751 / shadow 267 / ambient 218 / fog 91 — one row per path in `data/rendering-assets-1800.csv` |
| `docs/anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md` | which of those subsystems are actually delivered, with the audit and its numbers per subsystem; names the three audit holes — **decals** and **fog** have no delivery trace at all, and **particles (`.rdp`) are unread**, so the 4,765 waterfall placements' effects have no consumer |
| `docs/anno1800/water/ANNO1800-WATER.md` (old WATER-ANIMATION-SPEC-2026-11-12) | everything the engine animates in water, with the shipped `water_ocean.fx` line and the measured constant for each term: small-wave displacement from two **512×512×48 R8 volumes** sampled at `cWaveTime`, gradient/normal detail, coast+beach wave progress (`frac(cTimer.x*0.07)`), river flow (`sin(cTimer.x*0.5)`), the FFT heights, inland-water colour = the spline's own `WaterColor`, and the waterfall flow maps. Also records the measured defect: **frames at scene-time 0/1/2 are byte-identical**, so water consumes no clock today, while the props path does |
| `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` | `--scene-capture`, the island captured as a graph instead of tables: **114/114 river islands, 0 failed** (291.6 MB), 536 rivers / 271 coastlines / 4 lakes / 1,663 unclassified paths, **24,482 knots with 0 malformed**, 72,367 placements, **3,105 visual + 1,646 audio waterfalls**, 2,677 repeated GUIDs. States the identity rule the CSVs got wrong — a GUID is the owning object, a spline is `(guid, sub-path)` — and the closure/interpolation UNKNOWN with its evidence (no such attribute exists under `BezierPath`) |
| `docs/audit/CORRECTIONS-2026-11-13.md` | the live corrections ledger: each of the eight corrected claims with its **instruction/data evidence**, its label (CONFIRMED / INFERRED / NOT FOUND / CONTRADICTED) and the documents it changed — `+0xbc` = `PropFadeDistanceMultiplier` (not `ClusterViewDistance`), the LOD ladder's squared units (10,000 m² = 100 m), `0x141daa5b0` (vtable slot 9, **no `.pdata` record**, not inside `FUN_141daa270`), `0x14a5ad7dc` **inside** the unnamed `.pdata` function `0xa5ad720..0xa5ad91d`, and the 117 texture-budget term whose memory source is unverified. Every failed search is written down |
| `docs/audit/ANNO117-JOLT-LIFECYCLE.md` | Anno 117's Jolt physics scheduler end to end, from the engine's own project split: world construction at `FUN_14242af80` (helper at `owner+0x70`: TempAllocator `+0x70`, PhysicsSystem `+0x78`, **JobSystemThreadPool `+0x80`**, three filters `+0x88/+0x90/+0x98`), the shipped constructor arguments `(2048 jobs, 8 barriers, 2 workers)`, the real worker path `StartThreads → _beginthreadex(…,0x180007150,…)` with the start routine's `ThreadMain` loop (thread names `Worker 1/2`, shared 1024-slot job ring, per-worker cursors, semaphore idle wait), `_Thrd_join` shutdown, `GetMaxConcurrency = size+1 = 3`, a forwarding vftable at `0x1455e7390` (no engine override), and the proof that **no engine code calls the job API directly** — physics is the only Jolt consumer |
| `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` | where the active quality tier reaches `CEngineSettings+0x90`: the copy is `0x14f8db090` (`.pdata`, `0x105` B) — `MOVSXD R10,[RCX+0x78]`, `LEA R9,[RCX+0x90]`, `[RCX+0x198]`/`[RCX+0x1a0]` with `count = (end−begin)/0x58` (magic `0x2e8ba2e8ba2e8ba3`, stored XOR-masked at `0x1526a9f20`), six `MOVUPS` + one `MOVSD`, guarded by an **unsigned** `CMP R10,RDX / JNC`, then a `0x58`-byte `memcmp` (`0x1443d8d00`) setting `+0x1b0` bit `0x2000`. Three call sites (`0x141c3599a` in `CGraphicsSettings_ApplyAndClamp`, `0x141c351f7` in `FUN_141c35170`, `0x141c3502c` in the ctor — a **no-op**, `+0x78 = 0x7fffffff`), the verified graph up to `CRenderEngine_Create`/`ProcessRenderMessage`, and two tool defects: `callers`' byte scan mis-attributes five call sites (all really `0x141c42600`) and `cooccur.py`'s `(modrm & 0xC7) == 0x80` predicate can never match an `rcx`-based access |

## Vegetation shading — 2026-11-12 (evidence, not a gate)

| doc | what it settles |
|---|---|
| `docs/anno1800/ANNO1800-11-VEGETATION.md` | why vegetation rendered over-bright near-white: every prop on a **shipped effect** had its sun **tripled** because `cbShadow::cCloudShadows`/`cInvertCloudShadows` were never written (`functions_shadow.fxh:184` gives `1 + 1·(1−0)·(2+0) = 3`); they are now read from the ambient document's `<CloudShadowParams>`/`<InvertCloudShadows>` (89/89 documents). Also: the vegetation wind ran off the **wall clock** (frames were not reproducible), and `cEmissiveColor`'s model-effect default `2,2,2` was stored in the material record (a viewer default shown as game data). Frame evidence: `--no-props` hash bit-identical, the props frame reproducible after the fix, and an `ISLAND_CLOUD_SHADOW_OFF=1` control that reproduces the pre-fix frame |
| `work/veg-diagnostics/veg-inventory.csv`, `.models.csv` | **all 335** vegetation material configurations over **334** descriptors and **2,082,706** placements on **301/301** islands, 0 mesh and 0 diffuse NOT FOUND; `README.md` in that folder describes every image |

## Vegetation scatter — 2026-11-12 (evidence, not a gate)

| doc | what it settles |
|---|---|
| `docs/anno1800/ANNO1800-11-VEGETATION.md` | `prop_sets.xml` read with the engine's own element order (`CPropSet::Load` 0x141e03c50, sections `Large`/`Medium`/`Small` at 0x1451fa138, section reader 0x141e03a00, prop reader 0x141e03950) and wired into the island report; the `<GroundType>` → terrain-material link proven by the material set's own `<Material><GroundType>` and 0x141eff7d0 (message `0x7d` `PROPGRID_ASSIGN_PROPSET` → 0x141c62d70 → 0x141eff7d0); the scatter itself is the **compute shader** `data/shaders/fx/prop_generate.fx` (hexagon lattice, density MRT from static prop objects, ThresholdMin/Max band, water/slope rejection, dominant-material pick), whose CPU parameter block (`cbPropGenerate`) was **not recovered**, so no scatter is shipped; and `<Colors>` proven to be the per-instance packed colour `data3.x` (`UnpackPropColor`) from capture `cPropInstanceData`, with the per-instance palette index shown not to be a function of position or index. All-island evidence: `--corpus` **301/301, 6/6 sets parsed, 0 ground types without a material**; 9/9 region frames bit-identical |

## Engine performance — 2026-11-13 (evidence, not a gate)

| doc | what it settles |
|---|---|
| `docs/anno1800/engine/PERFORMANCE.md` | how `Anno1800.exe` stays smooth, with the instruction for each claim: the job pool sized from `GetSystemInfo().dwNumberOfProcessors` (`0x1400c909d`), 8 slots with fixed counts and `THREAD_PRIORITY_TIME_CRITICAL` for the frame slot (`0x1400c90dc..0x1400c9182`), work stealing over a heap keyed by `job->vtable[0x20]`, the 10 ms `SleepConditionVariableSRW` wait (`0x1400d2100`), the **80 MiB residency budget counted over compressed `.tmc` payload** with LOD-aware eviction (`0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`), the three streaming throttles, the quadtree LOD split on projected size (`0x141de2cb7 COMISS 1.0,P`), the five-entry distance ladder, the per-frame chunk cap (`settings+0x170`), GPU prop/model culling into `ExecuteIndirect`, and the benchmark writer that measures but **never** auto-tunes. Ends with the gap table (W1 build-on-load, W2 residency unit, W3 draw submission, W4 LOD after the fact, W5 no command stream, W6 no timing) ordered by expected win, and every open question with what was tried |

| `docs/anno1800/engine/PERFORMANCE.md` | the same thing as a locator: one row per subsystem with the entry function and its address in **Anno 1800** (job pool `0x1400c8fb0`, frame slot `0x1400c929a`, pass list `0x141c42170`, residency `0x14f9937f0` + `0x14f993842`, streaming requests `0x141dcfb40`/`0x141dde030`, LOD `0x141de21d0`, chunk cap `0x141da64b0`, merge `0x141df4470`, timing `0x141eb3db0`), and for **Anno 117** the honest status: no map yet, project `ghproj_117` (208,560 functions, no analysed listing), the log-string search terms that produced the 1800 map, and the exact command sequence (`--game 117 inventory`, `find`, `verify`, `diff`). States the rule that no 1800 address or constant is carried into 117 |

## Reproduce

```
# gate 1
dotnet SequenceCore.dll --island-audit "<game>" island-audit.csv

# gate 2 — one process, opens the index once
IslandViewer --scan-placements

# gate 4 — one island per size, 160x90 or 320x180
IslandViewer "<game>" <stem> --screenshot ws-<size>.png --size 320x180
```

The viewer flags that take a command (`--scan-placements`, `--list-islands`, `--cfg-audit`) must
be the **first** argument; a game folder before them is parsed as an island.

## Reader audits (2026-11-10)

| reader | report | data | scope |
|---|---|---|---|
| `.prp` / `.cfg` material reader | `READER-PRP-2026-11-10.md` | `READER-PRP-2026-11-10-census.tsv` | **3,405 `.prp` + 7,927 `.cfg`** (whole population): 493 element names, per-key evidence, three reader defects and one grammar defect |
| terrain runtime delivery (A/B/C/D) | `DELIVERY-TERRAIN-2026-11-10.md` | — | 1800 pages/LOD, 9 `rd3d` blocks, tint atlas, material set, the bake; 117 = no profile. 12 ranked fixes, tint-mask defect measured on 3 islands |
| `.rdm` mesh reader | `READER-RDM-2026-11-10.md` | — | **23,790 `.rdm`**: block coverage, vertex semantics, LOD reachability, the 255-divisor status |

## Delivery audits (2026-11-10)

Where each resource stops between the archive and the shader term — not what parsed.

| path | report | scope |
|---|---|---|
| props / vegetation / animation | `DELIVERY-PROPS-2026-11-10.md` | 10 material keys never read, 5 `.rdm` decode gaps, `prop_sets.xml` never consumed, `_fusedprop` proven absent, `.brp` LSAO partial, `.rdp` unread; measured on `moderate_3rdparty06_01` (`c8ee3e46`) with 279 meshes / 4,162 instances / 197 textures |

## Chain audits (2026-11-10)

Data → reader → decoded → GPU → binding → pass, with a four-class stop code per row
(`A` data-exists-not-read, `B` read-not-fully-decoded, `C` decoded-not-uploaded/bound,
`D` generated at runtime / not in files).

| chain | report | population | headline |
|---|---|---|---|
| lighting / shadows / reflections / post | `DELIVERY-LIGHTING-2026-11-10.md` | 89 ambient documents; 3,405 `.prp` + 7,927 `.cfg` | 62 of 125 ambient tags unread; **1,917 LIGHT blocks (726 `.cfg`) unread**; 1 of 1–4 shadow partitions, 1 PCF tap; reflection 1 of 5 passes; `cbPerFrame` 30 of 91 fields written |

## Historical reports (2026-11-07 and earlier)

These are earlier audit/refactor records, kept as written:

- `CLEANUP-DEEPSEEK-2026-11-07.md`
- `DOC-AUDIT-FACTS.md`, `DOC-AUDIT-REPORT.md`
- `DOCS-BY-GAME-MOVES-2026-11-07.txt`, `DOCS-BY-GAME-REPORT-2026-11-07.md`
- `DOCS-REFACTOR-REPORT-2026-11-07.md`
- `HANDOFF-DEEPSEEK-ANNO117-2026-11-07.md`, `HANDOFF-DEEPSEEK-DOCS-2026-11-07.md`,
  `HANDOFF-DEEPSEEK-DOCS-BY-GAME-2026-11-07.md`
- `SRC-DOC-PATHS-FOR-CLAUDE-2026-11-07.tsv`
- `file-survey-2026-11-07/`, `islands/`
