# Verification — archive scan + prop data-path work (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Second-pass verification of `docs/anno1800/audit/ARCHIVE-SCAN-2026-11-07.md`, `src/IslandEditor.Sequence/IslandFileAudit.cs`
and the four prop tasks of `docs/anno1800/audit/HANDOFF-DEEPSEEK-2026-11-07.md`. Every number below was reproduced
from `<game>\maindata` in this session; outputs in `%TEMP%\opencode\verify\`.

Format: `FILE:LINE  finding — evidence`. Severity in brackets.

## 1. Numbers — reproduced

| claim | result | evidence |
|---|---|---|
| 442,067 files, 80,587,678,611 B | **REPRODUCED** | `--archive-files` sum of CSV rows; `RdaConsole gameindex`: `live=442,067 … duplicated 0` |
| 39 archives | **REPRODUCED, MISLABELLED** | 38 `.rda` + a pseudo-row `archive -1` with 5,278 files = file.db `resident=5,278` (flag 4, stored inside file.db). See finding A1 |
| 117 extension families, `(none)` one row | **REPRODUCED** | 117 distinct `extension`; `(none)` present (14 archive rows, 1 global row) |
| READ 15 / NOT RENDER 101 / UNKNOWN 1 | **REPRODUCED** | `--island-files` headline line |
| 0 shadowed paths | **REPRODUCED** | census `paths shipped in more than one archive: 0`; independently `gameindex: distinct 442,067, duplicated 0` |
| 301 `.a7minfo` in 258 folders | **REPRODUCED** | `RdaConsole list .a7minfo`, grouped by directory |
| members: `gamedata.data` 394 (301 + 93), `rd3d.data` 301, no third name | **REPRODUCED independently** | new `RdaConsole members`: opened all 394 `.a7m`/`.a7t` with the RDA reader, 0 failed, exactly two member names |

## 2. `IslandFileAudit.cs` — code review

- **A1 [misleading claim]** `IslandFileAudit.cs:288-290` — a file.db-resident entry has `Archive == -1` and
  is printed as `archive -1`, so the headline says "39 archives" when 38 ship. — reproduce:
  `--archive-files`, rows `archive -1 .ifo 2910 / .cfg 1866 / .fc 497 / .bfg 5` (= 5,278 = file.db
  `resident`). Fix: label it `file.db resident` and print `38 archives + 5,278 resident files`.
- **A2 [bug, reporting]** `IslandFileAudit.cs:408,435` — `Run` keys the global census on the extension
  alone and keeps the **first** sample path, so `(none)` (6,439 files) gets one reason for the whole
  bucket. This run's sample is `data/config/defaultstamp/…`, so all 6,439 are labelled "default stamp
  document"; true for 16. Measured split: `data/ui/studio` 6,357, `data/script/lib` 56,
  `data/config/defaultstamp` 16, `data/sound/stt` 7, `data/config/http` 3. Which reason is printed
  depends on index order. Fix: for suffix-less files key the family on the matched directory prefix
  (one row per prefix), as the write-up already claims it does.
- **A3 [logic gap]** `IslandFileAudit.cs:351,513` — both `RunByArchive` and `Run` `return 0`
  unconditionally; `--island-files` exited **0** with `UNKNOWN 1`. A census that cannot fail is not a
  gate. Fix: return 1 when `unknown > 0` (and in `RunByArchive` when any archive lists an UNKNOWN).
- **A4 [risk, classification]** `IslandFileAudit.cs:237-259` — the directory-prefix rules only apply to
  extensions in neither table, so they cannot override a READ extension (checked: `Readers` is consulted
  first, `:229`). But they are applied per extension bucket from one sample: an unknown extension that
  appears both under `data/ui/` and under an island folder would be classified NOT RENDER for both.
  Today no such extension exists (0 UNKNOWN families inside island folders). Same fix as A2.
- **OK** `IslandOwner` `:44-58`: `.a7minfo` owns its folder (filename stripped before the first test);
  a file directly under `pool/` is unowned unless `pool/` itself holds an `.a7minfo` (the
  `dlc11/scenario03` layout — then the deepest ancestor still wins, so sibling islands resolve to their
  own folders); `x.a7m|rd3d.data` → `x.a7m` → island folder; no `/` → null.
- **OK** member census `:398-404` reads the raw `|` before `Normalise`, extension `:405` uses the same
  fold; the census total 695 = the 695 `.data` entries in the index.
- **OK** cost: two linear passes over 442,067 entries + an ancestor walk bounded by path depth; full
  `--island-files` run completed in the expected minutes.
- **A5 [minor]** CSV headers differ between the two commands (`…,reader,status,…` vs
  `…,status,reader,…`); quoted fields escape `"` correctly; `archive`/`extension` are unquoted (safe
  for the values that exist).
- Literals in the diff: `Magic` bytes are public format magics (DDS, PNG, RIFX, KB2/BIK, PK, MZ, zlib
  `78 01/9C/DA`, `<?`/`<!`); the FileDB sniff `version 1..4, tags < 0x10000` is labelled `FileDB?` (a
  heuristic, correctly marked). The prefix table classifies and never supplies a value. No game value,
  TODO or placeholder found in this file.

## 3. Identifications — checked against bytes

| family | verdict | bytes |
|---|---|---|
| `.rdp` | **CONFIRMED** 307/307 | all 307 begin `<FrameCount>` (survey head tally, read in memory); the 3 `factory_11` files are among them |
| `.bin` | **CONFIRMED** 17 = 15 + 1 + 1 | `quay.txt.bin` 512 B `00 03 00 03 01 00…`; `infotips/export.bin` `04 00 00 00 01 80 00 00…`; `lang.lm.bin` `Trie Language Mo…` |
| `.a6cam` | **CONFIRMED** | one file `data/config/game/meta_background_camera.a6cam`, bytes `02 00 01 80 0A "Sequence 2"…` |
| `.g` | **CONFIRMED** | `tcd.g` begins `grammar TCD;` |
| `.sp` | **unidentified, as claimed** | `8D 01 00 00 00 00 2F 73…`; u32 397 = 409 − 12 (a length prefix, labelled as such in the doc); no `.sp`/`2052503` among 110,261 raw-scanned exe strings |

## 4. Write-up — overreach

- **D1 [misleading claim]** `ARCHIVE-SCAN-2026-11-07.md:20` — "extensions 117 families 121 … NOT RENDER
  105". The code prints 117 / 101; no "121" exists in any output. Describes code that was not written.
- **D2 [misleading claim]** `:30-32` — "Both commands now exit 1 while an UNKNOWN family exists (printed as
  `FAIL …`)". Measured: exit 0, no `FAIL` line (finding A3).
- **D3 [misleading claim]** `:68-69` — "the census groups them by that directory — one row per
  directory". The CSV has one `(none)` row (finding A2). The **counts** in the table at `:71-77` are
  right (reproduced above); the claim about the tool is not.
- **D4 [misleading claim]** `:3,19` — "39 shipped archives": 38 + file.db-resident (A1).
- **D5 [broken citation]** `:130` — `docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md:339` does not exist in the
  repository. The second citation, `PREVIEW-ISLAND-DATA.md:1074`, does say what the doc says
  (`WorldManager/Water` bit = land; preview does not use it; no C# reader).
- **CONFIRMED** `:141-142` `.brp` 3,424 / 3,398 / 26 and `.bfg` 7,885 / 7,848 / 37 (same-stem sibling
  count over the index).
- **CONFIRMED** `:156-157` `rock_coast` omission: 39 events (13 × `_01/_02/_03`) in 13 logs, islands
  `colony01_m_06` (7 logs) and `colony01_m_06_river_01` (6).
- **CONFIRMED** manager table "no" rows: `WorldManager`, `SessionCameraManager`, `AnimalManager`,
  `IrrigationManager`, `SessionSoundManager` have 0 references in `src`. `SpawnAreaPoints` appears only
  in the island-validation list (`GameProfiles.cs:20`, presence check) — "no" is correct for content.
  "yes" rows have readers (`GameDataTree.cs`, `IslandAmbient.cs`).
- `:163-167` is labelled INFERRED — correct.

## 5. Prop data-path tasks (HANDOFF-DEEPSEEK)

- **P1 [partial]** SimplePBR normal: PropGrid path done — `PropModels.cs:209-221` binds the map only when
  the `.prp` sets `NORMAL_ENABLED` (`PropDescriptor.cs:133`, absent = off) and logs
  `PropModels.cs:243`; glow gated on `GLOW_ENABLED` absent = off (`PropDescriptor.cs:127`,
  `Dx12Viewer.cs:4656-4664`). **Not done** for placement-chain `.prp`: `PlacementGraphic.cs:214` still
  `NormalEnabled: false`. **Logic gap**: `PropDescriptor.cs:128` defaults `cEmissiveColor` to `0`, while
  the effect declares `2.0` (`model_materials.fxh:277-286`) — a `.prp` with `GLOW_ENABLED 1` and no colour
  would get no glow. **Stale omission**: `PropDescriptor.cs:182` still prints "no engine reader found" for
  GLOW/emissive, which the brief told him to replace. No render was run to check for white glow.
- **P2 [not done]** PropGrid `models.Add` (`PropModels.cs:223-236`) still sets no `MetallicPath`;
  `PropModels.cs:577` is the placement loop, which already had it.
- **P3 [not done]** `PropUnresolved` is still read only by `IslandPacker`/`IslandReferenceAudit`; no
  viewer line, no code.
- **P4 [not done]** no per-island `prop_sets` line; only the older flowers omission
  (`TerrainMaterialColors.cs:795`).

## 6. Gates

- Build: `IslandEditor.Sequence` and `IslandEditor.Viewer` warning-free (0/0).
- `--scan-placements` (before the PropModels change; placements only): 301 islands, 0 failed, 0 need a
  look — `%TEMP%\opencode\placements-scan\report.md`.
- Render gate: last full run 299/300 PASS on the dye-fix build (the one FAIL is a misattributed crash
  log, gate script fixed) — **not re-run** on deepseek's PropModels change.
- Omission baseline compare: **not run** — no accepted baseline file exists yet.
- **S1 [stale binary]** `src/IslandEditor.Viewer/bin/Debug/net10.0/SequenceCore.dll` is 09:06, older than
  `IslandFileAudit.cs` (09:43); a Debug viewer run uses the old reader. `bin/Release` is current
  (09:57). Rebuild Debug before any Debug-viewer result is trusted.

## Verdict

Numbers: reproduced (with A1's label fix). Identifications: confirmed by bytes. Code: three real defects
(A1 label, A2 one-sample bucket reason, A3 gate that cannot fail). Write-up: four statements describe
behaviour the code does not have (D1-D4) and one citation points at a missing file (D5). Prop tasks: 1 of 4
partially done, 3 not started. Nothing was changed in the audit code or the write-up by this verification;
the only code added is the read-only `RdaConsole members` command and a head-byte tally in `survey`.

## Resolution (same day)

| finding | state | evidence |
|---|---|---|
| A1 `archive -1` | **fixed** — `IslandFileAudit.cs` labels it `file.db (resident)`; headline prints `archives 38 .rda + 5,278 file(s) resident in file.db` | `--archive-files` rerun |
| A2 one-sample `(none)` reason | **fixed by deepseek** — families keyed on `(extension, pathClass)`: `(none):ui` 6,357, `:script` 56, `:defaultstamp` 16, `:sound` 7, `:http` 3, each with its own reason | `--island-files` rerun |
| A3 gate cannot fail | **fixed by deepseek** — both commands print `PASS`/`FAIL` and exit 1 on an UNKNOWN; today `FAIL 1` (the `.sp`), exit 1, as intended | both reruns, exit 1 |
| A5 CSV column order | open, minor | — |
| D1-D3 | **now true**: the code prints 117 extensions / 121 families / READ 15 / NOT RENDER 105 / UNKNOWN 1, exits 1, one row per directory | `--island-files` rerun |
| D4 "39 archives" | **fixed in the write-up** (38 `.rda` + 5,278 resident) | — |
| D5 citation | **fixed**: the file is `docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md` (not `docs/audit/`); line 339 does say `WorldManager/Water` is not read and the reference uses it only for checks | read in place |
| P1-P4 prop tasks | open — deepseek's prop-review agent is still running; the `cEmissiveColor` default (`PropDescriptor.cs`, `Vector3.Zero` vs the declared 2.0) is confirmed and held until it returns | — |
