# IslandEditor project rules (Anno 1800 and Anno 117)

Every agent (Claude, DeepSeek or any other) reads this file before touching code or docs in this repository. It is the
**only** rules file: do not create other rule or policy md files, in the repo or anywhere else. Add a rule here instead.
Decode findings go into the existing per-subsystem engine docs (`docs/anno1800/engine/ANNO1800-*-MAP.md`), not here.

## 1. Goal

The viewer is a 1:1 reconstruction of the Anno 1800 and Anno 117 engines (data processing, resources, runtime, world,
materials, environment, lighting, rendering, output), rebuilt as a data-driven engine: it discovers and reads the
original game files and reproduces the engine's behaviour from the executable. Every island ships its own data, so the
viewer must read each island's files and apply the engine's rules to them; values copied from one island or one frame
are wrong everywhere else. Old viewer code is replaced by engine-traced code, not kept beside it.

## 2. Where values come from (the hard rule)

- **No hardcode, no hand-written code, no viewer rules.** No typed numbers, paths, lists, caps, filters, extensions,
  thresholds, defaults, switch tables or formulas, even when labelled. Every value is read at run time from
  Anno1800.exe (`EngineConstant.Float/Immediate/WideString/LeaString`, `GameExecutable.Anno1800.Read`, at the decoded
  address, with the instruction bytes checked) or from the game data. Unreadable = report NOT FOUND; never substitute a
  number.
- **No GPU captures as a source.** RenderDoc/PIX captures and "measured" or "live read" values show results, not the
  engine code; that is how this project became hard-coded. Existing captured values in code and docs are suspects to
  replace, not evidence.
- **Method:** game data -> exe. A tag in a shipped file leads to its reader in the exe (`tools/re-scan/tagxref.py`), the
  reader gives the field offset, the code that reads that field is the rule (`tools/re-scan/lgroup.py`,
  `tools/re-scan/fgroup.py`). Shipped shader constant names lead the same way from the GPU side. Check every value
  against the shipped files with the archive tools (`tools/re-scan/rda_index.py`, `rda_files.py`,
  `rda_tag_census.py`).
- The engine's own fallback is used and reported. Don't call anything "like the engine" unless that part is decoded.
- Anything skipped or not drawn is counted and printed; no silent gaps.

## 3. Evidence labels

- Findings: **PROVEN** (exe code, binary or game data, with address, offsets, inputs, outputs, consumers), **INFERRED**
  (say what suggests it), **UNKNOWN**, **NOT FOUND**, **NOT PRESENT** (needs evidence of absence).
- Viewer features: **EXACT** (verified behaviour and calculation, never from looks alone), **CLOSE**, **APPROXIMATE**,
  **MISSING**, **UNKNOWN**.
- Older docs and notes from any agent are leads, not proof: confirm in the exe and the shipped files. Confirm decompiler
  output against the raw disassembly.
- Reconstruct the real execution graph first; never create classes or behaviour because a checklist names them.

## 4. Data path

Trace every resource through: Reader -> Container -> Decompressor -> Decoder -> Parser -> Validator -> Resolver ->
Relocator -> Allocator -> Loader -> Initializer -> Registrar -> Resource Manager -> Runtime -> Renderer -> GPU -> Output,
and name the exact stage where data breaks. A file that was read is not proof it was parsed, uploaded or used.

Per decoded responsibility record: location (function, address, structures), inputs, outputs, callers and consumers,
activation conditions, CPU/GPU placement, evidence, viewer impact.

## 5. Rendering

- Bind the game's compiled `.fxo` shaders (defines, root signature, states from the `.fxo`); no hand-written HLSL.
- Follow the engine's passes, order and CPU/GPU placement; render inputs the engine renders with the shipped effect,
  before the pass that samples them. Cbuffer matrices are column-major (`defines.fxh:321`): upload transposed.
- No third-party library stands in for engine behaviour.
- Every neutral resource goes through the placeholder registry (`Rendering/Placeholders.cs`, `RO-PLACEHOLDER-BOUND`), is
  labelled in code and log each time it is bound, and is replaced when the real resource exists.
- Diagnostics are opt-in, off by default, named as diagnostic, and never change the default frame.

## 6. Who does what

- **Claude: Anno 1800.** **DeepSeek: Anno 117** (Anno117.exe, `docs/anno117/engine/ANNO117-*.md`). Never carry 1800
  offsets or behaviour into 117 without checking Anno117.exe. Share only proven-compatible infrastructure.
- Jobs and reviews between agents are md files in `work/engine/` (`JOB-DEEPSEEK-*.md`). Every handoff gives decoded
  results as exe addresses to read at run time, never as values to type in.
- Don't edit an area another agent is implementing. Check `git status` and authors before committing shared files.
  DeepSeek commits as author `DeepSeek`.

## 7. Running and building

- Run every viewer, build, test, Ghidra or long Python job as `python -I tools/run_limited.py -- <command>` (paused
  while all programs together use > 30 GB).
- One viewer at a time on the machine; no builds or tests beside a viewer run; never Ghidra beside a render.
- While DeepSeek is also working on the binaries, launch a viewer only with >= 12 GB free.
- Don't build into `bin\Release`/`bin\Debug` while something runs from it: build to a scratch folder
  (`-o work/engine/viewer-buildNN`).
- Ask before all-island runs (about 2 h).

## 8. Verification

- Verify a change with one viewer run and read its log and run folder
  (`%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`: report.md, events.jsonl, trace.tsv, placements.jsonl). Measure
  numbers (readback diagnostics, pixel stats), not looks. A good-looking frame is not proof the engine path ran.
- Proof screenshots at 3840x2400 PNG; crops cut from the 4K frame.
- A "fixed" claim says how many islands it was tested on.

## 9. Docs

- New docs name their game: `ANNO1800-<TOPIC>.md` or the `docs/anno117/` folder, and the game in the title.
- One map per subsystem (`docs/anno1800/engine/ANNO1800-*-MAP.md`); add findings to the existing map.
- Keep code organised: one responsibility per file.
