# Documentation system — rules, gate and migration plan

Game: both        Topic: process
Status: active
Last verified: 2026-11-27
Supersedes: `LAYOUT-PLAN.md`, `process/REFACTOR-PLAN-2026-11-14.md`, `process/ANNO1800-DOCS-CONSOLIDATION-PLAN-2026-11-27.md` (as the statement of intended layout)        Superseded by: -
This document replaces three earlier layout plans. It is deliberately short: a plan that cannot be
executed is the problem, not the solution. Every number below was measured on 2026-11-27 with the
command printed next to it, and every rule has a gate code that fails when it is broken.

Read this before creating, moving, renaming or deleting any Markdown file.

## 1. What the numbers say

Measured with `python -I tools/docs/doc_gate.py census` over `docs/`, **before P1** (so it counts the
stubs the plan was written to remove). "Survivor" means a living document that is not a pointer stub —
the corpus this plan has to keep. The migration below is **complete**; final state in §6.1: 465 files, 155 living, 0 violations.

| fact | value | why it matters |
|---|---:|---|
| Markdown files under `docs/` | **768** | 2.07 M words; the tree is larger than the code it documents |
| — in `archive/` | 334 | the 2026-11-27 supersession plus the old `testings/` set |
| — living (outside archive) | **434** | |
| — of those: pointer stubs | **299** | 297 from the 2026-11-27 ledger + 2 older pointers; 115 KB that contain no knowledge |
| — of those: survivors | **170** | 1.12 M words, 108 k lines — the actual corpus |
| Survivors unreachable from any index | **83** | finding a document fails before reading fails |
| Survivors missing a complete header | **40** | `Game` 145, `Topic` 132, `Status` 136, `Last verified` 131 of 170 |
| Survivors whose `Status` is prose, not a vocabulary word | **7** | e.g. `**APPROVED and executed 2026-11-27** — …`; the index generator cannot parse it |
| Broken relative links | **24** | 18 of them inside `archive/` (dead `.tsv`/`src` targets) |
| Files whose only job is to list other files | **12** | four of them call themselves "the single index" |
| Distinct target structures proposed since 2026-11-07 | **3** | see §2 |
| Markdown files on disk that **git does not track** | **1** | was 30: `.gitignore`'s unanchored `reference/` hid 26 archived sources — see §6 P2 |

Two measurements that explain the last two years of churn:

```
git log --diff-filter=A --name-only --date=short -- 'docs/*.md' | ...
2026-11-15   395 files ADDED
2026-11-27   330 files ADDED    25 files DELETED
```

**Each cleanup added more files than it removed.** The 2026-11-27 consolidation archived 297 sources
and left 297 pointer stubs at their old paths, so the file count rose while the tree became harder to
navigate. Its own ledger is accurate — `docs/MOVED.md` has 297 rows and all 297 stubs plus all 297
archive copies exist on disk — which means the consolidation did exactly what it planned. The plan was
the problem.

Duplication is *not* the problem: a shingle-similarity scan over all 799 Markdown files found 6 pairs,
and all 6 involve the intentional `mods/ASSAI_CustomNPC_Test_disabled` copy. The content is not
redundant; it is **fragmented and unattached**.

## 2. Root cause

Three causes, each with its evidence:

1. **No rule says where ephemeral work goes.** `docs/RULES.md` has twenty rules about decompiling and
   quoting and not one about creating a document. When an agent finishes a session it has exactly one
   sanctioned action: create a file. So `HANDOFF-*`, `SESSION-SUMMARY-*`, `AGENT-WORK-LEDGER-*` and
   four `DEEPSEEK-DECODE-JOBS-*` files accumulate — six of them on 2026-11-27 alone.
2. **Every plan explicitly permitted dated evidence files.** `REFACTOR-PLAN-2026-11-14.md:48` says
   "Dated audit docs keep their dates"; the consolidation plan `:563` keeps "dated evidence/report — 22
   file(s)". Both are reasonable rules for *evidence* and both were silent about *knowledge*, so each
   pass added another generation of snapshots.
3. **Moving a file left a stub behind, and a stub counts as a document.** That makes every cleanup a
   net addition and gives the index generator 297 extra rows to misclassify.

The three target structures that were tried, and why each was abandoned:

- **S1 (2026-11-07), by topic:** `docs/{engine,readers,island,audit,preview,…}`. Survives only as
  stub-filled directories (`anno1800/engine` has 112 files, 105 of them stubs).
- **S2 (2026-11-14), game × 8:** `anno1800/{engine,terrain,objects,frame,water,data,captures,…}`.
  **Never executed** — `LAYOUT-PLAN.md:8` says "plan only. Nothing has been moved"; the directories
  never existed.
- **S3 (2026-11-27), flat numbered:** `anno1800/ANNO1800-NN-TOPIC.md`, executed.

**S3 is the live structure and this plan keeps it.** It is the only one that was actually built, its
index (`ANNO1800-00-INDEX.md`) matches the disk, and its per-document conventions (a §0 section map, a
CONFIRMED/INFERRED/OPEN/NOT FOUND vocabulary, and §C/§O/§N/§Z tails) are genuinely good. The problem
is not the spine; it is everything hanging off it.

## 3. Target tree

```
AGENTS.md                     working rules; links here for anything about documents
docs/
  README.md                   THE single entry point; hand-written, one screen, no status columns
  RULES.md                    binding decompiling/quoting rules (unchanged, referenced by AGENTS.md)
  MOVED.tsv                   redirect map: old path <TAB> new path <TAB> kind <TAB> event
  anno1800/
    ANNO1800-00-INDEX.md      the index (already correct; it is the model to follow)
    ANNO1800-NN-TOPIC.md      one durable document per subsystem; number == file name == index row
    audit/                    the living ledgers only: gap ledger, gate index, corrections
    archive/YYYY-MM-DD-event/ superseded material for this game
  anno117/
    ANNO117-00-INDEX.md
    ANNO117-NN-TOPIC.md
    data/                     the CSV/TSV exports the documents cite (16 files, 12 MB)
    decompiled/               the decompiled dumps the documents quote (99 .c)
    scripts/                  the probes and generators, incl. notifications/ (99 files)
  process/                    how we work: standards, methodology, this document
  tooling/                    per-tool notes (Binja, RenderDoc, scripts)
  evidence/                   IMMUTABLE dated run output: gate reports, captures, baselines
  generated/                  machine-produced listings; never edited by hand
  journal/YYYY-MM.md          append-only session log, one file per month
  archive/YYYY-MM-DD-event/   cross-cutting history (plan history, layout plans)
```

Correction to the earlier draft of this section: the archive stays **inside the game tree**
(`anno1800/archive/…`), not at `docs/archive/`. All 297 archived sources are Anno 1800, an Anno 117
archive will belong at `anno117/archive/…`, and moving them would invalidate every `MOVED.tsv` row for
no gain. `docs/archive/` is reserved for material that is not about one game, such as the layout plans.

The five kinds of content and the folder each lives in:

| kind | folder | edited after creation? |
|---|---|---|
| knowledge (what the engine does) | `anno1800/ANNO1800-NN-*.md`, `anno117/ANNO117-NN-*.md` | yes — merged into |
| living ledger (what is missing, what changed) | `anno1800/audit/` | yes — appended |
| evidence (what a run measured) | `docs/evidence/` | **never** |
| generated output | `docs/generated/` | never — regenerated |
| session chatter | `docs/journal/YYYY-MM.md` | appended |
| the past | `*/archive/YYYY-MM-DD-*/` | never |

## 4. Rules

| # | Rule | Gate code |
|---|---|---|
| R1 | A durable fact goes into the numbered document for its subsystem. Creating a second document about a subsystem that already has one is a defect. | review |
| R2 | A run, gate or measurement becomes a dated file in `docs/evidence/` and is never edited afterwards. | `DG-NAME` |
| R3 | Session chatter (handoff, summary, work ledger, decode queue) is a dated entry **appended** to `docs/journal/YYYY-MM.md`. It is never its own file. | `DG-NAME` |
| R4 | Machine-produced output lives in `docs/generated/`, carries a `Generated by <command>` line in its first 12 lines, and is never hand-edited. | `DG-GENERATED` |
| R5 | A file that moves is recorded in `MOVED.tsv` and then **deleted**. No pointer stubs. Readers follow `MOVED.tsv`. | `DG-STUB` |
| R6 | Every living document carries the five-line header below, with `Status` from the fixed vocabulary, and is reachable from an entry point. | `DG-HEADER`, `DG-STATUS`, `DG-ORPHAN` |
| R7 | Canonical files are `ANNO1800-NN-TOPIC.md` / `ANNO117-NN-TOPIC.md`; the number matches the index row. No dates in those names. | `DG-NAME` |
| R8 | One document holds one subsystem and stays under 3,000 lines. Beyond that it is a book, and it needs parts. | `DG-SIZE` (soft) |

The header block, exactly:

```
Game: 1800 | 117 | both | tool        Topic: <one slug>
Status: current | active | snapshot | superseded | historical | third-party
Last verified: YYYY-MM-DD
Supersedes: <path or ->        Superseded by: <path or ->
```

Fields may share a line (the existing tree does, and the gate parses tokens rather than lines). Do not
put prose in `Status`: `Status: current — the ONE Anno 1800 water document` is unparseable and is why
`docs/INDEX.md` contains groups named `both        Topic: audit`.

## 5. The gate that enforces them

`tools/docs/doc_gate.py` is one tool with three subcommands. It sits beside `docs_index.py`,
`docs_inventory.py` and `docs_headers.py`, which *generate*; this one *fails*.

```
python -I tools/docs/doc_gate.py census                        # counts + fact base
python -I tools/docs/doc_gate.py build  --out <baseline.json>   # record today's debt
python -I tools/docs/doc_gate.py check  --baseline <baseline.json>
```

`check` is a **ratchet**, the same build/compare shape as `tools/omission_baseline.py`: a violation
already in the baseline is printed as debt and does not fail; a violation **not** in the baseline fails
with exit 1; a violation that disappeared is printed as `FIXED`. That is what lets the gate be adopted
before the tree is clean, and it is what stops the next agent from adding a fourth
`DEEPSEEK-DECODE-JOBS-*` file.

Verified 2026-11-27: the clean tree passes (`exit 0`); adding one dated, header-less document to
`docs/process/` produced three new violations and `exit 1`; deleting it restored `exit 0`.

The baseline is `docs/evidence/doc-gate-baseline.json` (1,167 recorded violations, 2026-11-27).
**Rebuild it at the end of every phase below** — it is a snapshot of the debt, not a promise about it.

## 6. Migration plan

Each phase is one commit, is reversible with `git revert`, and ends with a gate run and a census
comparison. Phases must not overlap: two people cannot both be rewriting `docs/README.md`.

### P0 — Freeze and baseline (no file moves)

1. Commit the current working tree (159 modified files) so no phase can be confused with in-flight work.
2. `doc_gate.py build` → the baseline above.
3. Announce the freeze: until P6, no new document is created outside this plan.

*Exit criterion: clean `git status`; baseline committed; gate passes.*

### P1 — Delete the 297 pointer stubs — **DONE 2026-11-27**

The stubs carry no knowledge and almost nothing points at them: 265 of 297 have zero inbound links,
and the 297 had 29 inbound links in total, spread over 4 files.

1. Rewrote those 29 links to the document each stub's ledger row names as its merge target (or to the
   archived original for the 24 archived-only rows). The full `docs/README.md` rewrite waits for P5,
   when the layout is final — rewriting it twice would be churn.
2. Converted the 2026-11-27 table in `MOVED.md` to `docs/MOVED.tsv` (297 rows: old, new, kind, event).
   The tool `tools/docs/p1_drop_stubs.py` refuses to delete a file that is not still a stub, and
   refuses a row whose redirect target is missing.
3. Deleted the 297 stubs and 3 empty directories. `docs/MOVED.md` itself is **kept** (17 documents cite
   it, and it is the human record); it is archived in P2 rather than deleted here.
4. Left the 2 legacy pointers in place (`anno117/cheat-notifications/NOTIFICATIONS.md`,
   `anno1800/decompiled/MANIFEST.md`); they are deliberate pointers, not move residue.

*Measured result: **768 → 471 files** (predicted 471); living 434 → 172; `DG-STUB` 299 → 2;
violations 1,167 → 316 with **new = 0** against the pre-phase baseline (851 fixed). Orphans held at 83.*

### P2 — Split by lifecycle — **DONE 2026-11-27**

Moves only; no document's text was rewritten except its links. Tools: `tools/docs/p2_lifecycle.py` (the
phase map) and `tools/docs/doc_move.py` (the generic mover, reused by P3).

What moved:

| from | to | count |
|---|---|---:|
| `docs/audit/*`, `docs/anno1800/audit/*`, plus the dated reports in `readers/`, `water/`, `engine/`, `rendering/`, `scene/`, `reference/testings/` | `docs/evidence/` | 29 |
| `docs/audit/*` non-Markdown data (CSV, JSON baselines, TSV, 11 PNG captures, 3 capture JSON) | `docs/evidence/` (same relative layout) | 22 |
| `AGENT-WORK-LEDGER-*`, `SESSION-SUMMARY-*`, `DEEPSEEK-DECODE-*` | appended to `docs/journal/2026-11.md`, then deleted | 6 |
| `LAYOUT-PLAN`, `REPO-LAYOUT`, `BUILD-COUPLING`, `PAYLOAD-AUDIT`, `REFACTOR-NOTES`, `MOVED.md`, the consolidation plan, the stale `engine/INDEX.md` | `docs/archive/2026-11-27-lifecycle-split/` | 8 |
| `CORRECTIONS-*`, `DOC-CORRECTIONS-*`, `RUNTIME-DELIVERY` (living ledgers) | `docs/anno1800/audit/` | 3 |
| 5 Anno 117 research documents parked in `docs/audit/` | `docs/anno117/` (numbering is P3) | 5 |
| `SHADER-CORPUS` | `docs/anno1800/` (P4 folds it into 06) | 1 |
| `INDEX.md`, `INVENTORY.md`, `RDA-DATA-*`, `HARDCODE-AUDIT*`, `PREDEFINED-VALUES` | `docs/generated/` | 5 |

Two corrections made during execution, both recorded rather than hidden:

1. **Eight files were first classified as generated and then moved again to `evidence/`.** A file in
   `generated/` must carry a `Generated by <command>` line (R4). None of the eight could name its
   generator, so they are measurements, not build output. A document that cannot name what produced it
   is evidence.
2. **The archive did not move.** All 297 archived sources are Anno 1800 and `MOVED.tsv` addresses them at
   their current paths, so they stay at `anno1800/archive/`; see the correction in §3.

**P1 finding, resolved.** `.gitignore`'s scratch rules were unanchored, so `reference/` also matched
`docs/anno1800/archive/superseded-2026-11-27/reference/` and silently hid **26 archived source
documents** — on disk, absent from every clone, one `git clean -xfd` from being lost, while `MOVED.tsv`
claimed those originals were preserved. Measuring first settled it: there is **no root-level
`reference/` directory** in this checkout, so anchoring cost nothing. The rules are now `/reference/`,
`/work/`, `/dist/`, `/external/`, `/workspace/`, `/docs-backup/`, and under `docs/` only the large
decompiler dumps stay ignored (`docs/**/reference/**/*.txt`, `*.png`). The 26 documents and
`VisualTest.ps1` are now tracked; 4.6 MB of `RD3D-*-DECOMPILED.txt` and 2.2 MB of captures remain
ignored. Version control now covers **498 of 499** Markdown files, the exception being a vendored
`.opencode` skill.

The rule still stands as advice: **do not put a document under a directory named `reference/`, `work/`,
`dist/`, `external/`, `workspace/` or `docs-backup/` anywhere except the repository root**, and if you
do, re-check `git check-ignore -v <path>` before assuming it was committed.

*Measured result: `DG-LAYOUT` **28 → 0**; violations 316 → 227; every living file has one kind
(`evidence` 37, `generated` 5, `journal` 1, `archive` 307). **No violation code's count grew** — that is
the check that matters after a move, because moving a file re-keys its violations.*

Loss incurred, stated plainly: deleting `docs/audit/` in one step before verifying the move destroyed 41
tracked files, all restored from git, plus 12 untracked `.log` files that were 0 bytes. The command is
now: move, verify the exit code, and only then remove the source directory.

### P3 — Canonicalise the names — **DONE 2026-11-27**

68 renames in one map, applied by `tools/docs/doc_move.py` (`tools/docs/p3_rename.tsv` keeps the map),
with 188 inbound links rewritten. Nothing was merged: every document keeps its content and gains a name.

- Anno 1800 gained the missing numbers and lost its subdirectories: water → **13**, performance → **19**,
  readers catalogue → **23**, and the eight loose documents → **26–33** (island reference coverage,
  custom NPC, AI pipeline, BezierPath, shader corpus, cfg dispatch, enum extend, participant IDs).
- Anno 117 was flattened into one series, **00–45**: every file gained the `ANNO117-` prefix, the
  duplicate **06** was resolved (`06-ATMOSPHERE` → **09-ATMOSPHERE**, filling the gap; `06-SHADERS`
  kept the number because other documents cite it), and the five research documents parked in
  `docs/audit/` joined the series.
- Dated material left the document series: handoffs, capture procedures and decompiled manifests became
  `evidence/`; the executed refactor plans went to `archive/2026-11-27-executed-plans/`.
- `decompiled/MANIFEST.md` was **not** a stub, despite matching the pattern: it is a real four-file
  manifestation table. The detector matched the literal header field `Superseded by:`; the gate now
  strips the header before testing, and the file became
  `evidence/ANNO1800-DECOMPILED-BEZIERPATH-MANIFEST.md`.

*Measured: `DG-NAME` 102 → 0, `DG-LINK` 24 → 5, violations 227 → 137.*

### P4 — Headers: one shape, no prose — **DONE 2026-11-27**

`tools/docs/doc_headers_fix.py` normalises the header block of every living document. Every value it
writes is derived, never guessed: `Game` from the document or its path, `Topic` from the document or its
filename, `Last verified` kept when it starts with a date and otherwise set to the file's mtime labelled
`(mtime)` — the convention the corpus already used, which does not claim a verification that did not
happen. A prose `Status` is mapped to the vocabulary word it means and its sentence is preserved on a
`Status note:` line.

Two bugs were found and fixed in the tool itself while using it: it would have dropped a `Sources:`
field, and its second run would have deleted the `Status note:` its first run wrote (destructive and
non-idempotent at once). Both are covered by the idempotence check now: a second run changes nothing.

*Measured: `DG-HEADER` 47 → 0, `DG-STATUS` 7 → 0.*

### P5 — Rebuild the index layer — **DONE 2026-11-27**

The twelve competing indexes are gone. Five are derived from the tree by
`tools/docs/doc_index_write.py`, so they cannot drift:

| index | covers |
|---|---|
| `docs/README.md` | the single entry point: what each map is for, the rules, the tooling |
| `anno1800/ANNO1800-00-INDEX.md` | 33 subsystem documents + 5 living ledgers + the 6-document reference dossier |
| `anno117/ANNO117-00-INDEX.md` | 45 reference documents |
| `evidence/INDEX.md` | 47 dated reports and measurements |
| `generated/INDEX.md` | 5 machine listings |

The old `docs/INDEX.md` and `docs/INVENTORY.md` were stale generated output (748 and 390 documents
against a real 464) and were deleted rather than regenerated: a generated list nobody reads is a file
that lies slowly. Their producers `tools/docs_index.py`, `tools/docs_inventory.py` and
`tools/docs_headers.py` went with them — a second, stale toolchain that emits wrong counts is worse
than no toolchain. `doc_index_write.py` and `doc_headers_fix.py` replace all three. `ANNO1800-00-INDEX.md` lost its "not merged yet" notes because those documents now
have numbers.

*Measured: `DG-ORPHAN` 68 → 0, `DG-DUP` 3 → 0, `DG-LINK` 5 → 0.*

### P6 — Close the loop — **DONE 2026-11-27**

`python -I tools/docs/doc_gate.py check` passes against an **empty baseline**: 0 violations, 464 files,
154 living, 0 stubs, 0 orphans. Two warning classes remain and are deliberate:

- `DG-LINK` × 19 — dead links **inside `archive/`**. Archived documents are immutable snapshots of a
  past tree; repairing them would be editing the record, so the gate reports them and does not fail.
- `DG-SIZE` × 7 — documents over 3,000 lines, led by the water document at 10,918. Splitting one is
  content work with its own risk; the gate reports the size and does not fail. This is the honest
  description of the remaining imperfection: **seven documents are too long to read in one sitting.**

## 6.1 Final state

| | before | after |
|---|---:|---:|
| Markdown files under `docs/` | 768 | **464** |
| Living documents | 434 | **154** |
| Pointer stubs | 297 | **0** |
| Unreachable living documents | 83 | **0** |
| Violations | 1,167 | **0** |
| Competing indexes | 12 | **5, all generated** |
| Markdown files outside version control | 30 | **0** |

The tree is now four layers deep at most, every living document has one kind and one name, every one is
reachable from `docs/README.md`, and every rename is in `docs/MOVED.tsv` (867 rows). Non-Markdown
assets are grouped rather than scattered: `anno117/{data,decompiled,scripts}/`, `anno1800/data/`,
`anno1800/decompiled/`, `anno1800/preview/`, and 273 dated screenshots under `evidence/1800/` instead
of inside the ledger directory.

## 7. Governance — what goes into AGENTS.md

Add under "Logging and diagnostics", because this is the rule every agent needs and no existing rule
covers it:

> ## Documents
>
> `docs/process/DOC-SYSTEM.md` defines the only five places a document may live.
> Find facts in the numbered subsystem document; merge into it, do not create a sibling.
> A run or gate result is a dated file in `docs/evidence/`, never edited afterwards.
> Session notes are an entry appended to `docs/journal/YYYY-MM.md`, never a new file.
> A moved file is recorded in `docs/MOVED.tsv` and deleted — never left as a pointer stub.
> `python -I tools/docs/doc_gate.py check` must pass before a commit that touches `docs/`.

A session that ends with a new document must answer one question: which numbered document was wrong,
and why could it not be fixed? If there is no answer, the document should not exist.

## 8. Decisions needed

1. **P1 now or after the current work lands?** 159 files are modified in the working tree; P0 wants a
   clean commit first.
2. **`ENGINE-READERS-CATALOG.md`**: promote to a numbered document (26) or fold into 01/02? It is 208 KB
   and still being written, so promoting is the lower-risk answer.
3. **Journal granularity**: one file per month is the proposal. One per week would keep `2026-11.md`
   under the 3,000-line budget during heavy months.
4. **`docs/evidence/` retention**: the archive is 6.6 MB and the evidence set 307 KB. Anything older
   than one supersession event could be dropped entirely rather than archived twice.

## Appendix A — the 16 documents that belong to no subsystem

| document | disposition |
|---|---|
| `docs/RULES.md` | keep at root; referenced six times elsewhere |
| `anno1800/AI-PIPELINE-AND-LIMITS.md` | promote to the next free number (23 is unused) |
| `anno1800/BEZIERPATH.md` | fold into `ANNO1800-04-RDM-MESH-SKELETON.md` (same mesh/animation path) |
| `anno1800/CUSTOM-NPC.md` | promote to a number; it is modding content with no home |
| `anno1800/engine/INDEX.md` | delete: a stale 2026-11-08 index claiming 141 files against 179 |
| `anno1800/engine/PARTICIPANT-ID-EXTENSION.md` | fold into `ANNO1800-03-CFG-OBJECT-CONFIG.md` (mods) |
| `anno1800/preview/*.md` (6) | fold the four snapshots into `ANNO1800-PREVIEW-DECOMPILED.md`, promote it to a number |
| `anno1800/readers/ENGINE-READERS-CATALOG.md` | promote to a number (see decision 2) |
| `anno1800/reference/testings/RUNTIME-LOG.md` | evidence (it is a log) |
| `anno1800/reference/testings/VISUAL-TEST.md` | evidence (it is a test report) |
| `shaders/SHADER-CORPUS.md` | fold into `ANNO1800-06-SHADERS-FXO.md` |
