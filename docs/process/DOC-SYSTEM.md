# Documentation system — rules, gate and migration plan

Game: both        Topic: process
Status: active
Last verified: 2026-11-27
Supersedes: `LAYOUT-PLAN.md`, `process/REFACTOR-PLAN-2026-11-14.md`, `process/ANNO1800-DOCS-CONSOLIDATION-PLAN-2026-11-27.md` (as the statement of intended layout)
Superseded by: -

This document replaces three earlier layout plans. It is deliberately short: a plan that cannot be
executed is the problem, not the solution. Every number below was measured on 2026-11-27 with the
command printed next to it, and every rule has a gate code that fails when it is broken.

Read this before creating, moving, renaming or deleting any Markdown file.

## 1. What the numbers say

Measured with `python -I tools/docs/doc_gate.py census` over `docs/`, **before P1** (so it counts the
stubs the plan was written to remove). "Survivor" means a living document that is not a pointer stub —
the corpus this plan has to keep. Current state after P1: 471 files, 316 violations (§6).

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

### P3 — Canonicalise the names

1. Water becomes `ANNO1800-13-WATER.md` (currently `water/ANNO1800-WATER.md`, 10,917 lines — the index
   already calls it 13); performance becomes `ANNO1800-19-PERFORMANCE.md` (currently
   `engine/PERFORMANCE.md`). Number 23 is unused; leave it unused rather than renumbering.
2. Anno 117 gets the same scheme: `docs/anno117/NN-TOPIC.md` → `ANNO117-NN-TOPIC.md`, `06-ATMOSPHERE`
   and `06-SHADERS` are **both 06** (a real collision, one must become 09), and 09 is missing.
   Flatten `tools/`, `islands/`, `decompiled/`, `cheat-notifications/` into the same series.
3. The 117 documents currently parked in `docs/audit/` (`ANNO117-MODEL-AND-STREAMING`,
   `ANNO117-JOLT-LIFECYCLE`, `ANNO117-FRAME-AND-LOD`, `OCEAN117-GPU-*`) move to `docs/anno117/`.
4. `ANNO1800-02-PSEUDOXML.md` and `readers/ENGINE-READERS-CATALOG.md` (208 KB) are waiting on each
   other. Decide: catalogue becomes a numbered document, or its §6.5/§10 fold into 02. The index says
   "fold in once its owner agrees" — that agreement is a decision for P4, not a standing exemption.

*Expected: `DG-NAME` 377 → 0; no empty directories.*

### P4 — Fold the loose documents in

The 16 documents that belong to no numbered subsystem get one disposition each (appendix §A). This is
content work and the only phase that needs reading, so it is done one area per commit: merge into the
numbered document, or archive with a line in `MOVED.tsv` saying why. Zero unexplained misses — the
consolidation plan's own gate, kept.

*Expected: 169 living → ~120; each merged document gains a §0 section map row.*

### P5 — Rebuild the index layer

1. Fix `tools/docs_index.py`: its `FIELD_RE` is line-anchored, so `Game: both        Topic: audit`
   yields a Game value that normalises to garbage. Parse fields as tokens (the gate already does).
2. Fix `tools/docs_headers.py`: it treats "has a `Game:` line" as done, which is why 40 surviving
   documents are missing `Topic`, `Status` or `Last verified`. Add a mode that fills *missing* fields.
3. Fix the 7 prose `Status` values — the prose belongs in the body, the field holds one vocabulary word.
4. Regenerate `generated/INVENTORY.md` then `generated/INDEX.md`; delete `INVENTORY.md`'s claims
   (it says 390 documents against 766 now) by deleting the file and its stale copies.

*Expected: `DG-HEADER` 309 → 0, `DG-STATUS` → 0, `DG-DUP` 3 → 0, 12 listing files → 2 (README + ANNO1800-00-INDEX).*

### P6 — Close the loop

1. Add the gate to the required checks in `AGENTS.md` (§7) next to the all-island gates.
2. `doc_gate.py build` one final time; the baseline must be **empty** or contain only `DG-SIZE`
   entries with a reason.
3. Delete this document's §6, leaving §3–§5 as the standing rules.

*Exit criterion: `check` passes with an empty baseline; 1,167 violations → 0.*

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
