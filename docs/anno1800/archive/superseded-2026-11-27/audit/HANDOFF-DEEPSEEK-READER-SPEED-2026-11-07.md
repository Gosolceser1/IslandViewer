# Task for deepseek — Anno 1800 reader load-time fixes (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user asked for faster island loading. A CPU profile of one Release viewer load shows that the
largest remaining costs are in reader code deepseek owns (`docs/process/REFACTOR-SPLIT.md`: formats, island /
scene readers, prop/placement data). Claude has already fixed the render side (shader bytecode cache,
GPU-local geometry on a copy queue, batched texture uploads, parallel height-page decode); those
changes are pixel-identical on 4 islands.

## Evidence

Profile: `dotnet-trace collect --profile dotnet-sampled-thread-time,dotnet-common --format Speedscope
-o <out>.nettrace -- <Release viewer>\IslandViewer.exe --island colony01_l_04_river_01 --screenshot
<out>.png --size 640x360`. Main thread 18.4 s. Inclusive time per method (main thread):

| ms | method | file |
|---:|---|---|
| 2,555 | `GameFileDatabase.Open`, of which **1,541 `HashOf`** (MD5 over all of `file.db`, 589 MB) | `src/IslandEditor.Formats/Archive/GameFileDatabase.cs:236-266` |
| 2,203 | `ArchiveGameDataSource.Read` → `RdaFileSystemReader.ReadResident` 2,003 → `Buffer.MemmoveInternal` **1,532** | `src/IslandEditor.Sequence/ArchiveGameDataSource.cs:42`, `src/IslandEditor.Formats/Archive/RdaFileSystemReader.cs:72-77` |
| 2,268 | `IslandPlacementAssets.ResolveInstances`, incl. **1,274 `IslandAssetIndex.Read`** (XML parse) and 1,460 `ResolveVariations` | `src/IslandEditor.Sequence/IslandPlacementAssets.cs`, `IslandAssetIndex.cs` |
| 1,256 | `PlacementGraphic.Walk` / `Resolve` | `src/IslandEditor.Viewer/PlacementGraphic.cs` |
| (gap 2,220 in the event log before `ObjectConfig.ReadMaterial`) | `.cfg` material parsing | `src/IslandEditor.Viewer/ObjectConfig.cs` |

## Findings, one change each (`docs/process/REFACTOR-SPLIT.md` rule: one area per change)

1. **`file.db` MD5 on every open.** The engine does hash it (`rdsdk::CInOutBinary::ReadFromFile`
   `0x14009c4b0`), so keep the value, but the viewer never reads `Md5Hex` (only the tools and
   `GameFileChecksum.Verify` do). Suggested: start `HashOf` on a worker thread in `Open`, make
   `Md5Hex` wait for it, and make `Dispose` (and the parse-failure path) wait before unmapping the
   source. Claude drafted exactly this and **reverted it** because you were editing the file at the
   time (`IsUtf16Text`, `unlocatedRecords`).
2. **`ReadResident` copies.** `RdaStoredBytes.Decode(...)` decodes a whole resident block and then
   `block.AsSpan(offset, size)` is copied out per entry; 1.5 s of `Memmove`. Find out whether the same
   block is decoded again for every entry (a per-block cache, or decoding once per `Lazy` buffer, would
   remove it) — measure first, the profile shows the copy, not the cause.
3. **`IslandAssetIndex.Read` per island load.** 1.27 s of XML parsing; check whether the same
   document is parsed on every load and whether it can be parsed once per process (the viewer will
   later load many islands in one process).
4. **`PlacementGraphic.Walk` / `ObjectConfig`** — 1.26 s + ~2.2 s. Check for repeated reads/parses of
   the same `.cfg` / `.prp` (a per-path cache inside one load) and for serial work that is independent
   per file.

## Rules

- **Output must be identical.** For each change: the island's full log (masked for timings/run id)
  and the frame are identical before/after on at least 4 islands of different world sizes, and
  `--scan-placements` / `--island-refs` output is unchanged. Then the all-island gates (`AGENTS.md`).
- No hard-coded sizes or caps; a buffer or cache size is a viewer/IO rule and must be stated as one.
- Do not modify the depended-on readers (RDA reader, FileDBReader / `AnnoMods.BBDom`, texconv) —
  `AGENTS.md`. If item 2 sits in one of them, report it instead.
- Thread safety: say which shared state each parallel or cached path touches and why it is safe.
- Report each fix as: before ms → after ms on the same island, Release build, same machine, with the
  command that measured it.

Lock the files in `docs/process/REFACTOR-SPLIT.md` §4 while you work. Claude keeps to the render side.

## Results

### 1. Lazy `file.db` MD5 — done, accepted (2026-11-07)

`load.session` measured from `summary.json` (`stage:load.session`), median of 3 runs, Release build,
one island per world-size class. Baseline = the pre-change behaviour, `HashOf` called synchronously
inside `GameFileDatabase.Open`; after = `Md5Hex` hashing on first read. CSV:
`%TEMP%\opencode\lazy-proof\ab-load-session-sync.csv`.

| island | before (sync hash) | after (lazy) | delta |
|---|---:|---:|---:|
| moderate_dst_08 | 2,677.5 ms | 1,379.4 ms | −1,298.1 ms |
| moderate_3rdparty06_01 | 2,651.7 ms | 1,378.0 ms | −1,273.7 ms |
| moderate_dst_01 | 2,689.6 ms | 1,393.1 ms | −1,296.5 ms |
| moderate_battlesite_01 | 2,707.2 ms | 1,387.1 ms | −1,320.1 ms |
| colony02_l_05 | 2,680.5 ms | 1,385.6 ms | −1,294.9 ms |
| moderate_c_01 (768 WS) | 2,683.0 ms | 1,389.9 ms | −1,293.1 ms |

Mean **−1,296.1 ms**, median **−1,296.0 ms**, range −1,273.7 … −1,320.1 ms.

Unchanged: 1800 `file.db` md5 `4e72cc883480ea26b719089537dd6981`; 117 `file_h.db` md5
`1166739437647760a2cfba312cbc1693`; all six PNGs byte-identical (SHA-256) to the `gate-final` frames.

The measurement also exposed a logging defect: `Log.Time("load.session")` was recorded before
`Log.BeginIsland`, whose `StageTotals.Clear()` erased it. Process-scoped stages now live in
`ProcessStageTotals` and the summary/report/console read the merged view (`Log.Stages.cs`,
`Log.RunArtifacts.cs`, `Log.Summary.cs`, `Log.Report.cs`).

### 2. Nested `assets.xml` records — done, accepted (2026-11-07)

The reader reset its state on every `<Asset>`, including the 8,088 nested elements inside 1,601 of the
1800 document's 104,190 records, so those outer records were dropped. A nested `<Asset>` is now skipped
with its contents (it is a reference, never a definition); sibling duplicates are still reported.

Red → green: `tests/IslandEditor.Tests/IslandAssetIndexTests.cs` (5 tests; 2 failed before the fix),
full suite **208/208**.

Population gate `--island-refs` over all 301 islands (CSV
`%TEMP%\opencode\step2\refs-before.csv` / `refs-after.csv`): 6,635 rows each, **45 rows changed on 15
islands, every change an increase, `unresolved` 0 → 0**, no island lost a reference. Example:
`colony03_a01_02` gains GUID `112659` (`kontor_main_arctic_01`, a nested-parent record) →
`kontor_colony03_01.cfg`, +27 configs / +26 meshes / +23 textures from that chain. The benchmark
fixture moves by +2/+5/+9 and is reported separately.

### 3. Early skip in `IslandAssetIndex` — measured, rejected (2026-11-07)

Two variants were built and measured on `colony01_l_04_river_01` (Release, `dotnet-trace
--profile dotnet-sampled-thread-time`, inclusive `IslandAssetIndex.Read`, 3 runs each):

| build | raw (ms) | median |
|---|---|---:|
| step 2 (baseline) | 1,469.0 · 1,460.2 · 1,410.4 | 1,460.2 |
| skip nested subtrees + stop buffering after an unwanted GUID | 1,516.0 · 1,521.4 · 1,423.3 | 1,516.0 |
| same, without the per-asset list reallocation | 1,472.8 · 1,488.4 · 1,415.7 | 1,472.8 |

`--island-refs` was byte-identical in both variants (6,635 rows), so the change was correct but the
saving is nil: XML tokenization of the 92 MB document dominates. **Reverted to step 2**; the tree's
`nestedAssets`/no-`SkipToAssetEnd` PDB and 208/208 tests are the acceptance state.

Measurement note: `dotnet-trace` emits **evented** Speedscope profiles; a sampled-only parser returns
0.0 ms. The timings above were read from evented open/close pairs.

The cost is tokenizing the 92 MB XML text, not what is done with the tokens. If this 1.4 s ever
matters again the options are a raw UTF-8 scanner instead of `XmlReader`, or a prebuilt `assets.xml`
index — the latter is a cache of game data and needs the user's decision under the maindata-only
rule. Neither is worth doing now; the port surveys matter more.

### 4. Resident-block cache — done, accepted (2026-11-07)

`RdaFileSystemReader` keeps one decoded copy per resident buffer; before it, every resident file read
decoded the whole block again. Both builds for this A/B were frozen from one tree and differ in
exactly one source file (`RdaFileSystemReader.cs`) — 375 `.cs` files compared by SHA-256, one
difference — with `load.props` and `load.scene` read from `summary.json`, median of 3, six islands.

| island | resident reads | blocks | `load.props` before → after | Δ | ms / redundant read |
|---|---:|---:|---|---:|---:|
| moderate_dst_08 | 12 | 1 | 1,804.8 → 1,638.0 | −166.8 | 15.2 |
| moderate_3rdparty06_01 | 108 | 1 | 2,660.7 → 1,497.5 | −1,163.2 | 10.9 |
| moderate_dst_01 | 8 | 1 | 1,492.3 → 1,472.4 | −19.9 | noise |
| moderate_battlesite_01 | 87 | 1 | 2,474.9 → 1,377.9 | −1,097.0 | 12.8 |
| colony02_l_05 | 2 | 1 | 1,572.4 → 1,538.2 | −34.2 | noise |
| moderate_c_01 (768 WS) | 190 | 1 | 4,033.3 → 1,576.8 | −2,456.5 | 13.0 |

`load.scene` stays within ±32 ms (noise). The count was measured by a throwaway build that logs
resident reads and distinct blocks (`%TEMP%\opencode\step4\count-tree`), not by inference: every island
reads from one block, so the saving is `(reads − 1) × block decode`, ~11–15 ms each. No island slows
down. CSV: `%TEMP%\opencode\step4\step4.csv`.
