# Working rules for this project

These apply to every agent and every session. They exist so the method does not have to be
re-stated each time.

The technical rules come first. The `Work discipline rules` section at the end is about execution,
not evidence: it does not relax any rule above.

## Read `docs/process/ENGINEERING-STANDARDS.md` first

That document is binding for every change: evidence before claims, no silent fallback, no false
success, smallest change, warning-free build, tests and baselines. Where it and this file differ,
the stricter rule wins. This file keeps the project-specific rules the standards document does not
repeat (game data as the only source, the all-island gates, the reader/writer discipline).

## No hardcoded content. Read the shipped data.

This is the first rule, and it overrides convenience. A value that describes the island, its
textures, its materials, its geometry, its objects or its look **must be read from the game data at
run time**. Typing a plausible number is a defect even when the frame happens to look acceptable.

### What must come from the data

- texture dimensions, array edges, mip counts, DDS formats and channel meanings;
- material IDs, material set, `Repetition`, `AlphaSharpness`, grit/cliff parameters, every
  `*FileName` slot;
- material-map width/height/block size, `MaterialIDs2` / `MaterialAlphas2`, grid size, unit scale,
  node/page/cluster sizes, LOD ladders;
- heights and their scale, tint levels and page spans, water colours and `ViewDepth`, map images;
- object groups, placements, rotations, scales, `.cfg`/`.prp`/`.rdm` references, terrain-height
  adaptation;
- camera presets, FOV, pitch, distance, ambient graphs, light direction, exposure, tone mapping,
  cube paths, shader defines.

### What is allowed to be a literal

Only these three cases:

1. **A binary-format constant** (a 5-bit field width, a bit shift, a magic, a struct stride). It
   must cite the shipped reader/shader line that defines it, e.g.
   `functions_terrain_internal.fxh:62-68` for the 5-bit material IDs.
2. **A neutral identity for missing data** (0, 1, identity matrix, `(128,128,255)` flat normal).
   It must be printed as `RenderOmission`/`NOT FOUND`, never silently used as content.
3. **A viewer rendering rule** (a screenshot fit margin, a far-plane-derived water extent, a
   back-buffer size). It must be derived from the frame/camera/device, labelled as a viewer rule,
   and never stand in for a shipped value.

### What is forbidden

- Caps such as `Math.Min(512, edge)`, `Math.Min(1024, edge)`, `16384`, `4096` on game assets.
  The one exception is the D3D12 maximum 2D texture edge: it may only **reject** a shipped level
  whose whole-island atlas cannot exist as one texture (the engine streams that level per node),
  and the rejection must be printed. It may never resample, crop or downscale a shipped asset.
- A fixed material list, texture list, material-ID list, LOD level, tint level, page count or
  resolution chosen "because it is enough".
- Default `Repetition`/`AlphaSharpness`/colour/scale values for a material or object that does not
  declare them. The reference preview's defaults are the reference's behaviour, not game data; if
  they are used, they are labelled as the reference's default and reported.
- A camera distance, water extent, island size, height divisor, light intensity or exposure typed
  into the viewer.
- "It looked right in one screenshot" as justification.

### Required check before any commit

1. List every new literal in the diff.
2. For each one, name the shipped file+field or shipped shader line, or say "viewer rendering rule"
   and show the frame/device input it is derived from.
3. If a literal has no source, remove it or replace it with `NOT FOUND` + `RenderOmission`.
4. Re-run against the real `<game>\maindata` and confirm the log prints where each value came from.

A run that passes a reader test but renders the wrong island is a failed run. The reference for the
data pull is the decompiled `Anno1800IslandEditorPreview` (`docs/anno1800/preview/ANNO1800-PREVIEW-DECOMPILED.md`,
`docs/anno1800/preview/PREVIEW-*.md`); the reference for the look is the game and that tool's preview, not a
viewer constant.

## Anno 117 values are region-scoped

Anno 117 ships one ambient document per region (`data/base/config/engine/ambientsettings/amb_celtic_*`,
`amb_roman_*`, `amb_egypt_*`), and every island names its own via
`SessionSettings/GlobalAmbientName`. That makes the **preset** ordinary game data: a Roman island loads
`amb_roman_*`, an Egyptian island loads `amb_egypt_*`, with or without a capture. What is region-bound
is everything a preset does not carry and only a frame can show — constant values the preset does not
hold, pass order, render states, texture formats, builder behaviour.

- **Presets are read, not borrowed.** Load each island's own ambient document. Never refuse or
  override a Roman/Egyptian preset because no capture of that region exists — that would block correct
  data, since the `<Water>` block is 1:1 from the file.
- **A capture's values belong to that capture's region and to no other.** The 2026-11-15 set of 13
  captures is **Celtic** (Celtic Britannia, session `6627`, islands `celtic_island_*`); frame 12088's
  `cbWater` matches `amb_celtic_01`. Never use a Celtic capture value for Latium or Egypt — the
  blocks differ materially (`ViewDepth` 4.6 vs 9, `ShallowWaterDepth` 0.999 vs 0.31), so
  substitution is a wrong frame, not a rounding error.
- **A capture-only value or code rule** (pass order, render state, texture format, builder behaviour)
  is **confirmed only for the regions actually captured**. Everything else stays `NOT FOUND` with a
  `RenderOmission`, not "probably the same".

## End-to-End Native Data-to-Rendering Pipeline Tracing

This is the required method for any question of the form "why does the editor not show X". It is not
enough that a resource is in the archive, extracted, or parsed: **follow the actual data until it
reaches its final consumer.**

```
Game Files -> Native Reader -> Decoder -> Runtime Construction -> GPU Upload
           -> Resource Binding -> Shader -> Render Pass -> Final Output
```

Rules:

- **Never stop at the first successful stage.** A parse is not a render. A GPU upload is not a bind.
  A bind is not a consumption. Only a frame diff proves the last one.
- Every finding names **the stage where the data dies**, in exactly one class:
  1. reader never reads the resource; 2. reads only part of it; 3. decoder does not understand the
  format; 4. references are not resolved; 5. runtime objects are never constructed; 6. GPU resources
  are never created/uploaded; 7. uploaded but never bound; 8. the pass does not implement the feature;
  9. the engine generates it rather than storing it; 10. it genuinely is not in the installation.
- Classes 1-8 are work items. **Class 9 must not be read from a file** (FFT waves, shadow cascades,
  reflection targets, SSAO, bake slices). **Class 10 is `NOT FOUND` forever** — never substitute a
  plausible value.
- A resource is "delivered" only when a pass binds it and a shader reads it, evidenced by a frame diff
  or a printed bind line plus the changed pixels.
- Do the audit **per game**. Anno 1800 is forward-shaded; Anno 117 is deferred (`psTerrainDeferred`),
  so a 1800 finding is not a 117 finding.

Current state of this trace: `docs/anno1800/audit/RUNTIME-DELIVERY.md` (master), with per-area detail in
`docs/audit/DELIVERY-TERRAIN|WATER|PROPS|LIGHTING-2026-11-10.md` (merged 2026-11-27 into
`docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`, `docs/anno1800/ANNO1800-13-WATER.md` part E,
`ANNO1800-12-PROPS-RENDER.md`, `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`) and per-reader field coverage in
`docs/audit/READER-*-2026-11-10.md` (merged into the matching `docs/anno1800/ANNO1800-NN-*.md`; index
`docs/anno1800/ANNO1800-00-INDEX.md`).

## Test the whole population, never one island

One island is a smoke check, not a test. A change to the island reader, material path, terrain
builder, props, tint, water or camera is accepted only after it has run against **every shipped
island**, not `moderate_l_01` and not a "representative sample".

Required all-island gates:

1. **Reader audit** — `SequenceCore --island-audit "<game>" <csv>` with no island filter.
   Every `.a7minfo` is read; the only allowed non-PASS is the `data/sessions/_benchmark/...`
   fixture, which is audited and reported, not hidden.
2. **Scene/material/placement load** — `IslandViewer --dump-props` over the full island list;
   the CSV must show `0 unresolved reference(s)` or the reason must be classified as a
   `RenderOmission` (dev/test placeholder, CLOTH, DECAL, LIGHT, runtime marker).
3. **Render smoke** — one headless frame per island (tiny size is fine) covering terrain build,
   material map/textures, props, tint, water, camera and DX12. The report must list every FAIL
   with its first failing line.
4. **Size classes** — at least one render per distinct world size (64/128/192/256/384/768 WS)
   to catch a near-grid, camera or tint level tuned for one size.

A claim of "fixed" must state the count tested and the report path, e.g.
`300/300 islands PASS — %TEMP%\opencode\island-render-all.csv`. "It looks right on
moderate_l_01" is not evidence. If a full run is still in progress, say so; do not call it
passed.

## Reverse engineering: the binary is the only source of truth

Ghidra can answer the question. A plausible explanation is not an answer.

### Mandatory loop for every claim

1. **Locate the owning function** — `xrefaddr <addr>`, `xref <string>`, or a vtable slot you dumped
   with `vtable <addr>`. Never start from a guess about which function "must" do it.
2. **Decompile it.** If `decomp` reports `NO FUNCTION`, the address is simply not defined in that
   project. Rerun the project copy **without `-readOnly`** (the copies are disposable), create the
   function, then decompile it. Do **not** report UNKNOWN before doing this.
3. **Confirm the field or offset with the instruction that touches it** (`disasm` around the line).
   Never infer a struct layout from a neighbouring struct or from "it looks like".
4. **Resolve every indirect call.** Dump the vtable, map the slot offset to a function address, and
   say so. A slot labelled by guesswork is a defect.
5. **Name the shipped file and field** when a value comes from data, and show the code that reads it.

### Always use Ghidra's full power

These are tools, not a checklist. Pick whichever reaches the answer fastest, in any order, and
combine them freely. Prefer cheap ones (corpus, inventory, one batched PyGhidra session) over a
headless restart per question:

1. **Grep the corpus first** (`ghidra.ps1 grep`, or `rg` over `corpus\named.c` / `renderer.c`).
2. **PyGhidra session** (`tools\annore\*.py`) — open the project once and run many queries. Never pay
   a 1–3 minute headless restart per question.
3. **Apply types before reading.** Every structure we know must be *applied* in the project, not
   transcribed into markdown. A struct applied once fixes every decompiled line and call site.
4. **Use every xref kind**: code, data, and vtable slots (`xrefaddr` on the slot address, then
   `vtable` on the base). Call trees and data-flow are there; use them.
5. **BSim / Function ID** to separate library code and cluster sibling functions (the 26 renderers and
   19 pass classes are the obvious candidates).
6. **Emulator** (P-code, Z3 symbolic) to evaluate a function instead of running the game.
7. **Decompiler options tuned for obfuscated code** — e.g. disable "eliminate unreachable code",
   which otherwise lets the decompiler make bad assumptions on `.text1`.
8. **Live values** come from `ReadProcessMemory` or the Ghidra debugger **GUI**. Never attach a
   debugger and break inside the render loop — that crashed the game once.

"I ran decomp and it said X" is still not a finding by itself — confirm it on the instructions or the
data before recording it (see "Reverse-engineering methods").

### Reporting format

```
0x141c42170 — ExecutePassList: iterates ctx+0x10..+0x18 and calls pass->vtable[0x28]
```

An address plus the line that proves it. A claim without both is not a finding.

### Things that are leads, not evidence

- Strings (`strings`) — they tell you where to look, never what the code does.
- Symbol names from Ghidra (many are ICF-folded or wrong, e.g. `?Bytes@WriteBytesCount@AK@@…` on a
  3-byte `ret`).
- A struct offset seen in a different class.
- "This is probably how a game would do it."

### Absence claims

Only say "does not exist" after an exhaustive scan, and state the scan: which blocks, which byte
patterns, how many bytes. Otherwise say "not found in the code paths examined".

### Correctness over completeness

UNKNOWN with the list of what was tried is a valid result. Invented detail is not. Every inferred
statement must be marked as inferred, and every omission the viewer prints must stay labelled
`RenderOmission`.

## Decompiling rules

The ten decompiling rules are binding and now live in one place: **`docs/RULES.md`**. Read it before
making any claim. `AGENTS.md` keeps only the project-specific rules that `ENGINEERING-STANDARDS.md`
and `docs/RULES.md` do not repeat.

The live ledger of applied corrections is `docs/anno1800/audit/CORRECTIONS-2026-11-13.md`.


## Ghidra projects

- Install: `tools\Ghidra_12.3-DEV_2026-11-24` — the official `NationalSecurityAgency/ghidra` master
  build (`application.version=12.3`, `release.name=DEV`, build 2026-11-24 20:55 CST, native
  `decompile.exe` rebuilt). `ANNO_GHIDRA_INSTALL_DIR` / `GHIDRA_INSTALL_DIR` and the wrapper default
  point at it. `tools\` holds exactly one Ghidra install and one PyGhidra interpreter; the 12.2 copy
  was deleted on 2026-11-24. `tools\ANNO_GHIDRA_UPDATE.md` records how the build was made.
- Python: the wrapper runs PyGhidra from `%LOCALAPPDATA%\IslandEditor\ghidra-py315` (Python 3.15.2 +
  PyGhidra 3.3.0, installed offline from the install's `Ghidra/Features/PyGhidra/pypkg/dist`);
  `ANNO_GHIDRA_PYTHON` overrides that. PyPI's `pyghidra` lags at 3.2.0 — do not `pip install
  pyghidra` over the pinned venv.
- Project root: `C:\Users\vadim\AppData\Local\Temp\opencode\annore` — a temp folder, not part of the
  repository. Run `ghidra.ps1 info` first; it prints the project it actually opened.
- Authoritative: `<root>\ghproj` — never write to it.
- **Symbol-annotated: `ghproj_anim`** — 5,121 functions renamed from the engine's own log strings
  (`namescan`). Prefer this for new work; it is a disposable copy and may be opened without
  `-readOnly` when a function has to be created.
- Parallel copies: `ghproj_*` — one per agent, disposable.
- Tool: `tools\annore\ghidra.ps1` (PowerShell wrapper over `ghidra_cli.py`; one PyGhidra session).
  Subcommands: `help`, `info`, `py`, `py-query`, `decomp`, `xref`, `disasm`, `vtable`, `funcs`,
  `grep`, `hex`, `const`, `role`, `callees`, `callers`, `fields`, `verify`, `ptrstr`, `corpus`,
  `dumpall`, `namescan`, `tool`, `clone <src> <dst>` (a private, unlocked, correctly renamed copy
  of a project for when another agent holds the lock). Do not edit the tool without a reason.
  No-JVM lookups, safe to run beside heavy jobs: `entry <addr>` (real function start from `.pdata`;
  `decomp` redirects a mid-body address to it), `whereis <name>` (data name → exe string, the `LEA`
  sites that load it and the call after each, from `ANNO1800-DATA-EXE-INDEX.tsv`), `pe`.
  The Java `AnnoTool` described in older notes is not present; use `grep`, `funcs` and `const`
  instead of `strings`, `xrefaddr`, `find`, `findbytes` and `nameapply`.
- **Deeper commands** (`tools\annore\ghidra_power.py`; walls, tests and roadmap in
  `tools/annore/POWER.md`). Use these before writing any ad-hoc scanner:
  - `inventory [dir]` — writes `<root>\inventory\` (sections, PE data directories, imports,
    every function with a `stub` flag, named functions, raw-scanned ASCII/UTF-16 strings). **Grep
    `strings.tsv` / `named.tsv` first.** Defined strings in a project are only what analysis
    typed: `ghproj_claude` defines 1,157, and the raw scan finds the rest.
  - `find <term> [--regex] [--in strings,named,imports,functions,sections]` — instant search over
    the inventory (no JVM, no project lock). Use this before any Ghidra query.
  - `inventory` also writes `tree.txt` (sections, PE dirs, the engine class tree from its
    `namespace::Class::Method` log strings, `data/...` paths, imports by DLL) and `explorer.html`
    (the same tree, collapsible, plus a search box). To view it: the `exe-explorer` entry in
    `.claude\launch.json` serves the inventory folder at http://localhost:8765/explorer.html.
    `python tools\annore\inventory_view.py build` rebuilds both from the TSVs.
  - `refs <addr>` — every reference in one pass: Ghidra refs + rel32/RIP/imm encodings + qword
    slots in every block (vtables live in executable `.xtext`). `.pdata` hits are flagged.
  - `recover <func>` — a `stub` (1-byte body) has no references because it was never
    disassembled. This disassembles it by flow, rebuilds the body and lists every call, data and
    string target (P-code constants, so `LEA reg,[string]` loads are included).
  - `callargs <func> [callee]` — call-site arguments, including the raw RCX/RDX/R8/R9/XMM0-3
    writes the C view drops when the callee has no prototype.
  - `stores <func>` — every store as `[base+off] <- expression`: a packer's field map.
  - `emu <func> REG=val` — run a function in the P-code emulator. It evaluates a formula instead
    of reading it: `emu 0x144999cf0 XMM0=0.085f` returns 0.99639, the live sun cosine.
  - `fsearch <value>` — aligned float constants in initialized memory.
  - `searchbytes "48 8B 98 ?? 4D 00 00"` — byte patterns with `??` wildcards (`--start/--end/--limit`).
  - `dossier <func>` — one call: recover, callers by bytes (`.pdata` excluded), callees,
    string/data targets, decompiled C.
  - `path <from> <to> [--depth N] [--budget N]` — bounded call path over recovered direct calls.
    Indirect/vtable calls are not followed.
  - `rename <addr> <name> "<evidence>"` — **persistent names**. Sessions are transient, so names
    live in `<root>\names.json` and are re-applied when every session opens. Evidence is required:
    an address plus the line that proves it. `rename --list`, `rename --remove <addr>`.
  - `diff <a> <b>` — compare two functions' instructions and C, with addresses and generated names
    normalised.
  - `pe [exe] [--json]` — PE facts without Ghidra: hardening flags, load config / CFG, the
    Authenticode certificate directory (not verified), imports and imphash. Anno1800.exe: entry
    `0x159a40020` lies in `.xtls` (a protection stub); CFG is instrumented (`GuardFlags 0x100`) but
    not enabled in DllCharacteristics `0x8160`; ASLR, high-entropy VA and DEP are on.
  - Run heavy commands one at a time with the game closed. The JVM heap is capped by
    `ANNO_JVM_MAX` (default 8g). Memory reads are chunked; never `np.array(<java array>)`.
  - **Measured 2026-11-07 (`inventory` on a clone of `ghproj_claude`):** all 213,148 functions
    are 1-byte stubs and only 295 carry names. In that project an empty `xref`/`callers` result
    says nothing about the code. `recover` the function first, or use `refs`, which reads bytes.
    110,261 strings by raw scan, against 1,157 defined.

### Symbol sources, in order of usefulness

1. **Log strings** — `namespace::Class::Method`. 9,415 of them name 5,121 functions. This is the
   only automatic source that works on this binary.
2. **Shipped data** — XML/JSON names, schema field names.
3. **RTTI — do not bother.** 28,122 descriptors exist but every name is obfuscated to a four-letter
   code (`.?AVCAA` … `.?AVBTDO`); none contains `@@`. There is no PDB (two CodeView records, no file).

### Search the corpus before running Ghidra

`ghidra.ps1 dumpall <out.c> named` writes every named function to one grepable file with
`// ==== 0xADDR name` headers plus a `.index.tsv`; `ghidra.ps1 corpus` greps the corpus directory.
The corpus is generated, not shipped: `corpus\named.c` / `corpus\renderer.c` exist only after a
dump. Grep that first; a headless run costs 1–3 minutes, a corpus grep costs a second. Re-dump
after the project changes.


## Engine code vs game data — the line that must not be crossed

The viewer is the engine. It owns rules, not content.

| layer | may contain | must never contain |
|---|---|---|
| engine code (viewer) | matrix/projection math, camera, input, culling, streaming, DX12 pipeline, format parsers, the same libraries the engine uses (stb_image, shipped `.fx`/`.fxh`) | a game value typed in "because it looks right" |
| game data | values read from `file.db`, config XML, the island bundle, shipped `.fx`/`.fxh`, or a decompiled `exe 0x…` literal | — |

Before adding any line that touches a game value, answer:
1. Which shipped file field, shipped shader `file:line`, or decompiled `address + line` produced it?
2. If none: it is `NOT FOUND`. Print `RenderOmission` and use the engine's neutral default
   (0 / 1 / identity), never a plausible number.

Before writing a parser or decoder, check whether the engine already ships the source or uses a
known library (stb_image for PNG, the `.fx`/`.fxh` sources, the FileDB readers). Use that. A
hand-written decoder is a defect unless the engine's is unavailable and the format is proven by bytes.

Examples of this failure, recorded so they are not repeated:
- fog at `140/360`; ambient `0.4507…`; `1/max(ambient+diffuse)` light scale;
- a cliff mask of `saturate((slope − 0.15) · 5)`;
- a hand-written PNG decoder when the engine links stb_image.

### No viewer rule stands in for engine behaviour

The target is **1:1 with the game engine**: the same shader, the same data field, the same instruction.
Every behaviour is one of two things, never a third: the **engine's own** (a shipped shader, a shipped
data field, or an exe address plus the instruction that proves it), or **`NOT FOUND`**, printed as a
`RenderOmission` with the engine's neutral default (0 / 1 / identity). A hand-written shader, an
invented threshold, a guessed timing or a "looks right" constant is not a third option; it is a
divergence from the engine and therefore a defect.

A viewer-side convenience may exist only as a **tool**: the windows, the inspector, the log panel, the
game picker, headless screenshots, the frame-rate cap. A tool is not a rule: it does not change the
frame, it is off on the default path, it is logged as `viewer-tool <name>` when active, and fps gates
refuse it. Anything else is replaced by the engine's behaviour or removed.

## One GPU job at a time — the machine is shared

The 24 GB card is shared by both Anno projects (this checkout and `anno-editor-trunk`) and the user.
Two RenderDoc replays of a 5–7 GB Anno capture at once exhaust it and crash (DEVICE_HUNG or a silent
exit). Every GPU job — a replay, a game capture session under RenderDoc, a GPU test — runs inside one
lock:

1. **One heavy GPU job at a time.** A RenderDoc replay, a game capture session, or anything expected to need
   more than ~4 GB of VRAM holds `%TEMP%\gpu-replay.lock` exclusively; nothing else that creates a D3D12 device
   starts while it is held.
   **Exception, approved by the user 2026-11-27: small viewer runs** (headless IslandViewer screenshots, frame
   sequences, `--debug-device` checks, ~1-2 GB each) may run up to **3 at once**. Each takes one of
   `%TEMP%\gpu-viewer-slot-1.lock` .. `-3.lock` (same CreateNew + JSON rule) instead of the replay lock; it must
   not start while `gpu-replay.lock` is held, and must check free dedicated VRAM first and wait while less than
   8 GB is free. A heavy job waits until all viewer slots are free.
2. **Take the lock first**: `%TEMP%\gpu-replay.lock`, created with `CreateNew` (atomic; fails if it
   exists), holding JSON `{"owner","pid","started","what"}`. Delete it when the job ends.
3. **A lock whose `pid` no longer runs is stale and may be removed**; a lock whose pid is alive is
   held — poll about every 15 s, never break it.
4. **A capture session holds the lock from game start until `restore-game.ps1` finishes.**
5. **Never stop the other session's replay or game process.** Ask the user.
6. **Keep extractors resumable** (`events.jsonl` / `water.jsonl` appended per action, already-written
   events skipped), because a crashed replay must not cost the whole run.

Both sessions use the same helper, `<anno-editor-trunk>\tools\capture\gpu-lock.ps1`
(`Invoke-WithGpuLock -Owner ... -What ... -Script { ... }`); this project's capture passes run under
it. The other project's rule: `docs/tooling/CAPTURE.md` §"Sharing the GPU".

## Performance — read before adding any feature

Every new feature must keep the viewer at game speed. The rules, how to measure, the measured cost map and
the open performance work are in **`docs/process/ENGINE-ARCHITECTURE.md`** §6-§9; what the engine
itself does for performance is `docs/anno1800/ANNO1800-19-PERFORMANCE.md`. A feature lands with a
before/after stage table; add its row to that document's cost map.

## Do not modify depended-on tools

RDA reader, FileDBReader / `AnnoMods.BBDom`, texconv. Use them or replace them with engine-derived
implementations, but never patch them.

## Rendering work

- Every visual constant must trace to an address or a shipped file, or it is printed as
  `RenderOmission` on every run.
- After any renderer or loader change, re-run the **whole population** gates below (reader audit,
  `--dump-props`, one frame per island, one render per world size) and compare frames. A single
  island is a smoke check, not acceptance.
  **The viewer reads only `<game>\maindata`.** There is no package mode, no extracted-folder source
  and no settings file: `GameFileDatabase.Open(<game>\maindata)` → `RdaFileSystem` →
  `ArchiveGameDataSource`, which has no filesystem access at all. The former
  `--package-scene` / `--bake-package` / `--package-compare` gates and `PackageGameDataSource` were
  removed with the package path; do not reintroduce a second data source.
- A decode is finished only when the output is **structurally validated**, not when a file exists.
  FileDBReader writes a 0-byte file on failure, so counting files reported 49,747 "decoded" `.ctt`
  pages that were all empty.

## Logging and diagnostics

The log is an interface, not debug output. Inside `IslandEditor.Viewer`, `Console.WriteLine` goes
through the namespace shim to `DebugLog` and to `events.jsonl`; the prefixes `RenderOmission`,
`NOT FOUND` and `PASS` are how severity and kind are classified, so do not rename one without
updating `DebugLog.Classify`/`Attribute`.

- New code uses `Log.Omission(key, text)`, `Log.NotFound(key, text)` or `Log.Info(key, text)`.
- Time any stage that can exceed ~100 ms with `using (Log.Time("stage.name")) { ... }`.
- Every run writes `events.jsonl` and `run.json` under
  `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`; `--no-event-log` keeps only the text log. The
  population gate diffs the omission/not-found **codes** (`summary.json` `codes`, assigned by
  `Log.OmissionCode`/`NotFoundCode`, not the wording-sensitive `key`) against the checked-in
  baseline: `python -I tools/omission_baseline.py build --since <run start> --out
  docs/evidence/OMISSION-BASELINE-<date>.json` after an accepted run, `compare --since <run start>
  --baseline <file>` after a change. A new code on an island fails (exit 1), so does an uncoded
  `RO-OTHER`/`NF-OTHER`; count changes are printed as deltas. Each run also writes `report.md`
  (needs attention, load timeline, omissions by subsystem) next to `summary.json`.
- `--debug-device` enables the D3D12 debug layer and drains `ID3D12InfoQueue` as
  `d3d12:<MessageID>` lines. If the environment cannot create a device with the layer, the run
  exits 2 and says no validation ran. **Never report a validation gate as passed when the layer
  was not active.**
- A crash writes `crash-<session>.log` (exception, CLI, last entries) next to the log.

## Reader vs writer — check before naming anything a reader

A format string xref does **not** identify a reader. In one session, four functions were reported as
readers purely because a format string pointed at them, and every one was a **writer** or plumbing:

| function | claimed | actual |
|---|---|---|
| `FUN_141ddcf40` | `.tmc` mesh reader | **serializer** — `0x141ddd787 CALL 0x14009c9a0` = `rdsdk::CInOutBinary::WriteToFile` |
| `FUN_141dbeeb0` | per-page loader | **page serializer** — ends in `WriteToFile` |
| `FUN_141dd00d0` | `.ctt` reader | **writer** — calls `rdsdk__WriteBC1ImageToDDS`; never calls `FUN_141dd11e0` |
| `FUN_1411763e0` | `rd3d.data` header reader | document-list walker; hands the blob to a render job |

Before calling a function a reader, run `ghidra.ps1 role <addr>` and confirm the call tree reaches a
read/parse/decode API and not `WriteToFile`/`Serialize`/`Encode`. The real readers were
`rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890` (header) and the chain
`0x141ddcbe0 → 0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0` (mesh).

Correction (2026-11-27, evidence from `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md` §6.3/§7.1, recorded
2026-11-08, not re-run in Ghidra since): the chain was written here as `… → 0x141e238b0 → …`, but
`0x141e238b0` is the **write-side** cluster iterator — `141e238f7 CALL 0x140098f20` (`FileDb_WriteTag`), and its
only call site is the STORE arm of `0x141e14700`: `141e14a44 CALL 0x141e238b0`. The read arm of `0x141e14700`
(`141e14767 CMP byte ptr [R14+0x40],DIL` selects the direction) hashes `"map"`, then `141e149f1 CALL 0x141e12730`
and per entry `141e14a09 CALL 0x141e280e0`; `0x141e280e0` reaches `141e2810c CALL 0x141ddecd0`. `ghidra.ps1 role`
returns WRITER for `0x141ddbe80`, `0x141e14700` and `0x141e238b0` alike (every write arm names the pure write
primitives), so it cannot decide here; the direction comes from the call-site evidence above. Only other reference
to `0x141e238b0`: `0x159b3d5e4`, inside the PE exception table.

### Correction: some serializers appear direction-polymorphic (INFERRED, needs the branch)

`0x141dd6890` may not be purely a reader. Its callee set contains both directions:

```
141dd6ba5 -> 140098f20  FileDb_WriteTag
141dd6ba5 -> 14009c350  FileDb_SelectChunk
141dd7020 -> 14009da60  FileDb_ReadStringField
141dd70d2 -> 140098ec0  FileDb_WriteEnd
```

**This is INFERRED, not proven.** A mixed callee set is equally consistent with:

- a direction-polymorphic serializer that branches on a mode,
- a function that reads one section and writes a different one,
- a dispatcher.

What settles it is the **predicate branch with opposite effects on the two arms** — one arm loading
from the object, the other storing to it. Until that branch is found, do not describe such a function
as "polymorphic"; describe it as "reaches both read and write primitives, direction not established".

`FUN_141c72190` is the one case where the branch *was* read: its `+0x91` flag selects "format the float
as text" (serialise) versus "`strtod` into the target" (deserialise).

Practical consequences:

- `role` returning MIXED or UNKNOWN means *go and find the mode predicate*; it does not mean the
  function has no direction.
- Where the evidence is unambiguous, `role`'s label stands. Reader-vs-writer is only a false
  dichotomy for the branch-on-mode case, not in general.
- A field table derived from one branch describes that direction only. State which direction was read.
- "This function is polymorphic" does not say which direction a given call path runs. That depends on
  whether the archive object was constructed as a reader or a writer — trace the mode flag from the
  caller side.

## Sampling discipline — never generalise from one file

A claim that "the meshes are empty" was made after reading **one** of 26 mesh files. The truth was
level-dependent: L0/L1 ship 1,024 empty `<Vertices>` blocks (placeholders, consistent with
`MinMeshLevel = 2`) while L2 has **852 of 1,024 filled** — which is exactly the `852 touched by
level 2 chunk bounds` the viewer reports.

State the sample size with every structural claim. "Every page is 66×66" is only valid after
checking all 584 shipped pages, which is what the `.ctt` work did.

## The decompiler is an interpretation, not source

Decompiled C comes from P-code and inferred types. Verify any claim that a value means something
against the actual instruction:

- `ghidra.ps1 verify <addr>` disassembles a whole function for this purpose.
- `ghidra.ps1 const <addr...>` decodes literals — do not hand-read hex. `0x14550d68c` was quoted as
  `0.39347` by eye; it is `0.39363`.
- `ghidra.ps1 fields <addr>` turns `*(type*)(base + 0xNN)` into a table instead of manual reading.

A worked example of why this matters: `+0x91` in `FUN_141c72190` was documented as a
"binary vs XML" switch, and the derived "stale-square quirk" was written into
`docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` (now `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` §C2). At instruction level it is a **read-vs-write** flag
(`FUN_140090960` either formats the float as text or runs `strtod`), so the squares are recomputed on
every load. The doc has been corrected.

## Identify a table by its structure, not its look

Before describing any table (vtable, registration array, jump table), establish what it is.

- A table's **shape** is not evidence. Three u32 RVAs at a 12-byte stride is `.pdata`
  (`RUNTIME_FUNCTION`), not a registration array; a DATA ref from it says nothing, because every
  function has one.
- Exception table = PE data directory 3 (RVA at `e_lfanew+0xA0`, size at `+0xA4`). Exclude refs whose
  source lies inside it from every xref analysis.
- A **block name** is not evidence. Ghidra labels this binary's exception table `.data`.
- Check one entry structurally. For `.pdata`: `{Begin, End, UnwindInfo}`, End sits just below the next
  function's Begin, and the first byte of `UNWIND_INFO` has version 1 in its low 3 bits.
- Check the **stride phase**. A dump that starts one field off turns `{A,B,C}` into `{C,A,B}`.

Worked example: `0x159b2c7d4` (entry 74,578 of 279,568; table RVA `0x19a52000`) was read first as a
vtable, then as a message registration array. One byte, `0x11 & 7 == 1`, falsified both. The
entry-count-vs-function-count comparison is NOT a usable check (279,568 entries against 272,473
functions, because funclets and chained entries give one function several entries).

## Island load order — what is proven, and three dead ends

**Proven order** (direct call edges, inside one straight-line section, `FUN_1411762d0` — 53 lines,
no loop, no switch, no work list):

```
FUN_1402877a0                                    get object
FUN_140288620(obj, ?, param_1+8, param_1+0xc)    terrain create
FUN_1411763e0(param_1)                           document list -> render-job hand-off
thunk_FUN_14f8ed6a0(...)                         submit
```

So a session's terrain is **create → document hand-off → submit**. That is the only ordered fact
established, and it is a partial order, not a full sequencer.

**The mechanism is a per-thread command stream, not a table.** Commands are posted to a per-thread
object at `*(*(DAT_1462d6d58+0x70) + tid*8)` through a uniform three-slot protocol:

```c
(**(code **)(*obj + 0x30))(obj, <opcode>);      // begin — the opcode is an ARGUMENT
(**(code **)(*obj + 0x38))(obj, 4, &word);      // append payload words
(**(code **)(*obj + 0x40))(obj, 0 or 1);        // submit
// fallback when the per-thread slot is null:
FUN_141c626a0(DAT_1462d6d58, id, 0x10);
```

`0x30`/`0x38`/`0x40` are **vtable slot offsets, not opcodes** — an earlier doc read them as opcodes.

Known opcodes so far: **`0x81` = `SESSION_CREATE_TERRAIN`** (name `0x1451e5e70`; `FUN_140288620`, **3 × u32** payload:
`WorldSizeX`, `WorldSizeY`, `sessionObjectId`, submit arg 1; the three reads are
`141c4b66f`/`141c4b665`/`141c4b65b`, `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`; original §7 in
`docs/anno1800/archive/superseded-2026-11-27/readers/READER-COMMAND-STREAM.md`) and **`0x76` = `PROP_SET_FLAGS`**
(name table `0x1451f0d10[0x76]` → `0x1451e5db0`, dispatcher case `0x141c4ae50` per `engine/ANNO1800-RENDER-MESSAGES.tsv`;
posted by `rdgs::CRegrowManager::CutTree` `0x1408d59c0`, i.e. cutting a tree flags the prop —
`docs/anno1800/ANNO1800-23-READERS-CATALOG.md` §19.1). The same
protocol appears in gameplay code, so it is engine-wide, not terrain-specific.

**Why no dispatch table exists:** the opcode is carried as an argument on a per-thread stream. Every
table-shaped hypothesis (vtable, registration array, state machine) was therefore doomed — see the
three dead ends below.

### The command object: `rd3d::CMessageQueue`

`*(*(DAT_1462d6d58+0x70) + tid*8)` is a per-thread **`rd3d::CMessageQueue`** object
(`RenderEngine/Common/MessageQueue.cpp`), **`0x88` bytes**, vtable `0x1451f1a60` (11 slots),
created by `FUN_141c36140` and allocated `FUN_1443d5968(0x88)` from `FUN_141c43ef0`:

- `vtable+0x30` begin(opcode) = `0x141c36620`
- `vtable+0x38` append(size, data) = `0x141c36680`
- `vtable+0x40` submit = `0x141c366e0`

`submit` does **not** submit to D3D12: it rewrites one header word in a plain memory buffer. The
frame thread (slot 0) drains the buffer in `FUN_141c45f30` and dispatches through the jump table
`0x141c53648` (opcodes `0..0x152`) to `rd3d::CRenderInterface::Process*`; the island loader posts
from slot 9. Drain order is FIFO inside one queue; queues are indexed by thread slot, not by
insertion order.

The `0x68`-byte pool at `FUN_141d2c9c0` is **not** the command-object pool; an earlier reading of
it as one is wrong. Full evidence: `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` (original §0-§7 in
`docs/anno1800/archive/superseded-2026-11-27/readers/READER-COMMAND-STREAM.md`).

**Do not re-try these — all three were tested and falsified:**

1. "`0x141c63620` is a vtable slot, so a dispatcher exists." Its DATA ref is the PE exception table
   (`RUNTIME_FUNCTION` #74,578 of 279,568). See the table-identification section above.
2. "`0x159b2c7d4` is a message registration array." Same table, `{Begin, End, UnwindInfo}`.
3. "`FUN_1411762d0` is a scheduler hub." It is a straight-line dispatcher.

**Callers of the `ProcessSessionCreate*` handlers are plumbing, not dispatch:** `FUN_140288620`
(250 B) is called from both the property setter `FUN_140288470` and `FUN_1411762d0`;
`FUN_1403664f0` (868 B) has one caller. A function's *name* describes what it does, not that anything
queues it.

**Open:** what drives `FUN_1411762d0` — its only caller `FUN_14072f8c0`, itself called from three
functions in the `0x14072xxxx` session/resource layer. Because `FUN_1411762d0` is eager and
unconditional once entered, eager-vs-streamed depends entirely on how often `FUN_14072f8c0` runs.

## Tooling: the Ghidra wrapper

`tools\annore\ghidra.ps1` keeps one PyGhidra session open (~8 s per query vs 1–3 min headless).

- Run `ghidra.ps1 info` first and confirm the program, image base and analysis are what you expect.
  A project can contain a 1-byte stub where the corpus records a 2,781-byte function — that is a
  project with missing analysis, not a finding.
- `ghproj_anim` is shared. If it is locked, use a private copy (`--project ghproj_<name>`) instead of
  waiting out the 40 s lock budget.
- Transient access (nothing written back to `.gpr`/`.rep`) is a **PyGhidra default**
  (`pyghidra/api.py:76` passes `isTransient=True`), not something this wrapper sets. Do not assume it
  survives a library change.
- `role` needs symbols to classify anything; on a bare project it returns UNKNOWN, which is a fact
  about the project, not about the function.

## Reverse-engineering methods — use several, on both games

**Explore freely; confirm before recording.** While investigating, follow any lead with any method
in any order — guesses and shortcuts are fine as working hypotheses. A value or a call path is only
written down as **confirmed** when **at least two independent methods agree** (for example the
instructions and the shipped data); until then it is recorded as a hypothesis. Every method below works on
`Anno1800.exe` and on Anno 117 (`ghidra.ps1 --game 117`, project `ghproj_117`, inventory `<root>\inventory-117`).
Name the game in every finding.

| # | method | how | proves | example (Anno 1800, 2026-11-07) |
|---|---|---|---|---|
| 1 | **Strings first** | `ghidra.ps1 find <term>` over the inventory (no JVM) | where to look — a lead only | `TERRAIN_SET_NODE_DATA` led to the 339-opcode render-message table |
| 2 | **Tables read as bytes** | read the table at its address; check one entry structurally | names, case addresses, slots | opcode names `0x1451f0d10` (8-byte `char*`), dispatcher `0x141c53648` (4-byte RVA) |
| 3 | **Backward trace (end → start)** | start at the function that writes the result; `refs` → `callargs` → caller → its data source, one step at a time | who calls, with what | `0x141dd9c60` ← `0x141c648c0` ← case `0x8f` ← queue payload |
| 4 | **Forward trace (start → end)** | start at the reader of a shipped file/field and follow the value until it is consumed | where data goes | `.tmc` reader `0x141ddcbe0` → vtable slot `0x1451fa488` |
| 5 | **Instruction-level confirmation** | `verify` / `disasm` the exact lines; decompiled C is an interpretation | the operation itself | `0x14499c1dc` is `ceilf`, not "round" as a doc said |
| 6 | **Function recovery** | `NO FUNCTION` → `.pdata` lookup (RUNTIME_FUNCTION covering the RVA) → `recover`/`dossier` | the function boundaries | handler `0x141c648c0` (`.pdata 1c648c0..1c6499b`) |
| 7 | **Emulation** | `emu <func> REG=val` | what a function returns for an input | sun cosine `0x144999cf0`; note: it cannot follow jumps into the CRT — read those instead |
| 8 | **Byte-pattern search** | `searchbytes` with `??`, then confirm each hit is on an instruction boundary | candidates only | `MOV EDX,0x8f` gave 28 hits, none a post; 4 "stack store" hits were mid-instruction false positives |
| 9 | **Cross-test with the shipped data** | extract the same island's files from `maindata` (`SequenceCore --dump-island`, `--doc-save`) and compare the exe's rule against them over many files | that the rule matches the real data | `MinY = trunc`, `MaxY = ceilf` matched the CoarseHeightMap on 372,736 nodes of 5 islands |
| 10 | **Live read (read-only)** | `ReadProcessMemory` / `tools/annore/live_read.py`, `live_state.py` on a running game | run-time values the code computes | `settings+0x164/+0x170` bake budget, `LightBoundToCamera` azimuth |

Rules for using them:

- **Never** attach a debugger and break in the render loop, and never write game memory (it crashed the
  game once). Runtime checks are method 10 only.
- A **write transaction** (needed to disassemble undefined bytes in a py-query) must be opened and then
  discarded: `tx = prog.startTransaction(...)` … `prog.endTransaction(tx, False)`.
- Batch queries: one `py-query` script for many addresses, not one JVM start per address.
- When a search for a constant fails (e.g. a computed opcode), switch to method 3 or 4 on the data,
  not to a wider byte search.
- Record each step as **confirmed** (address + instruction, or data counts) or **hypothesis**, in the
  game-named doc of the subsystem.

### Additional rules (full method: `docs/process/ANNO1800-ANNO117-RE-METHODOLOGY.md`)

- **No fixed order.** The sequence in the methodology document (game → project state → … → record) is a
  checklist for *what a finished investigation must answer*, not the order to work in. Start wherever the
  best lead is (end, start, strings, data, live values) and jump between methods as needed.
- **Never carry a finding between games.** An Anno 1800 address, offset or structure is re-established in
  the Anno 117 binary before it is used there, and vice versa.
- **Queues: trace both sides** — producer, begin/append/submit, drain, opcode dispatch, handler. A queue
  vtable slot is not an opcode, and a producer does not "call" a handler unless a direct call is shown.
- **A field's existence is not its meaning.** An access to `obj+0xNN` proves the offset; the meaning needs
  the producer, the consumers and the data. Until then: INFERRED or UNKNOWN.
- **Every arrow needs evidence.** A chain `source → reader → … → handler → consumer` is reported with one
  evidence line per arrow, using the report format in the methodology document.
- **An investigation is complete** only when it names boundaries, callers/dispatch, conditions, parameters,
  producers, original source, transformations, consumers, instruction evidence, an independent check and
  the remaining unknowns.

---

## Documents — where a finding goes

`docs/process/DOC-SYSTEM.md` defines the only five places a document may live, and the rules for each.
Read it before creating, moving, renaming or deleting anything under `docs/`. The short form:

| kind of content | where it goes | edited later? |
|---|---|---|
| knowledge — what the engine, data or renderer does | the numbered subsystem document (`docs/anno1800/ANNO1800-NN-*.md`, `docs/anno117/ANNO117-NN-*.md`) | yes, **merged into** |
| living ledger — what we have, what is missing, what changed | `docs/anno1800/audit/` | appended |
| evidence — what one run measured | `docs/evidence/`, dated | **never** |
| generated output | `docs/generated/`, with a `Generated by <command>` line | never, regenerated |
| session notes — handoff, summary, work ledger, decode queue | appended to `docs/journal/YYYY-MM.md` | appended |

Rules that follow from that table:

- **Find the document that already covers the subject and merge into it.** A second document about a
  subsystem that already has one is a defect, not a contribution. If the subject has no document, it
  gets a number and an index row, not a date.
- **A run result is not a document about the subject.** It is a dated evidence file. A report is never
  edited after the run: a corrected measurement is a new report.
- **A move is recorded in `docs/MOVED.tsv` and the old path is deleted.** Never leave a pointer stub —
  297 of them had to be removed once already because each one counted as a document.
- **Never type an index.** `README.md`, the two subsystem indexes and the evidence/generated indexes
  are written by `python -I tools/docs/doc_index_write.py --apply`; edit the tree, then regenerate.
- **`python -I tools/docs/doc_gate.py check` must pass before a commit that touches `docs/`.** It fails
  when a violation count grows, which is how a new unlinked, unheadered or misnamed document is caught
  before it lands.

A session that ends with a new document must answer one question: **which existing document was wrong,
and why could it not be fixed?** If there is no answer, the document should not exist.

---

## Work discipline rules

These are about how the work gets done, not about what is true. They never relax an evidence rule
above: a long session, a green build, a finished-looking page or "I worked hard" is not proof, and
it never turns an inference into a confirmed claim.

1. **Start before you feel ready.** The first action is usually a measurement, not a rewrite.
2. **Do the hardest task first.** Pick the gate or the unknown that can invalidate the most work.
3. **No scrolling, games or distractions before meaningful work is done.**
4. **Work in focused blocks; rest on purpose, not by drifting.**
5. **Replace "I don't feel like it" with "I'll do five minutes."** Starting is the hard part.
6. **Never miss twice.** One bad day is an exception; two become the habit.
7. **Finish what you start before chasing a new idea.** A half-run gate is not a pass.
8. **Make the next action obvious before you stop.** Leave the exact command, file and expected
   result, not "continue later".
9. **Track output, not intention.** Islands audited, frames rendered, claims verified, files shipped
   — not hours spent.
10. **Treat motivation as optional; discipline is the system.**
11. **No perfectionism disguised as preparation.** The smallest verifiable increment beats another
    plan.
12. **Ask for help when blocked, then return to the work immediately.** A blocked thread is not a
    reason to idle; start a parallel, non-overlapping task.
13. **Protect sleep, food, exercise and focus — they are work tools.**
14. **Compare yourself only to yesterday's standard.**
15. **Build proof daily: one completed, visible, verifiable thing.**
16. **An excuse explains a failure; it does not authorize repeating it.**
17. **When the day goes badly, shrink the task — do not abandon it.** One island, one function, one
    table is still a result.
18. **Keep promises made to yourself.**
19. **End every day knowing tomorrow's first task.**
20. **Consistency beats intensity. Show up again.**

Two project-specific corollaries:

- **A gate is a result; a plan is not.** "I started the all-island run" is an intention.
  "301/301, 0 failed, report path" is output.
- **A long job is not a reason to stop working.** Start the batch, then do the next bounded task
  while it runs. Do not poll it, and do not call it passed before it finishes.
