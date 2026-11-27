# Strategy for deepseek-v4.1-flash-1017 — island porting between Anno 117 and Anno 1800 (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user's goal: decide, island by island and with evidence, whether islands can be ported
**117 → 1800** and **1800 → 117** (including across regions), and what each port would need. This is
a **measurement** project first; no island is converted until the surveys say what is possible.

## 0. Principles (non-negotiable)

1. **Measure before building.** Every claim has a file+field, an exe address, or a count with the
   command that produced it. "Probably", "should work", "likely the same" are not results.
2. **One change at a time, each with its own proof.** A bug fix and an optimisation never land
   together.
3. **One heavy job at a time** (this PC crashed once): JVM capped `ANNO_JVM_MAX=6g`, stop below 6 GB
   free RAM, no Ghidra analysis while a gate or survey runs.
4. **Read-only on both installs.** No extraction to disk unless a step needs a folder, no mod created,
   nothing published (personal use; Anno 117 content stays on this machine).
5. **Ownership** (`docs/process/REFACTOR-SPLIT.md`): you own Formats, Sequence, the prop/placement data files,
   tools, docs, `docs/anno117/`. Claude owns the renderer and the render-side rules. Each reviews the
   other.

## 1. Order of work

| phase | owner | what | done when |
|---|---|---|---|
| A | you | finish the 4 reader steps (lazy hash → nested-asset fix → early skip → resident-cache number), then rebuild `ghproj_anim` (clone + symbolise) | each reported with its proof; `info` shows 1 program, ~213k functions, ~5,121 named |
| B | you | build the port validator (`ANNO1800-PORT-VALIDATOR-DESIGN.md`, rules 0–12) with `--from-index` and folder sources | 301/301 shipped 1800 islands PASS; 6 calibration islands identical folder vs index |
| C | Claude | render-side rules: exact definitions for rules 7 (material set + IDs), 8 (tint), 10 (water); the material-block rule (`ANNO1800-MATERIAL-BLOCK-RULES.md`): measure the > 6-materials case on shipped islands; Ghidra proof that the engine **reads** `MaterialIDs2`/`MaterialAlphas2` contents (allocation + copy) | each rule has its source line or address; open points stay NOT FOUND |
| D | you | **117 target** rule set (`--target 117`): every rule with a 117 exe address or 117 data field; calibration: all 145 shipped 117 islands PASS it | 145/145 PASS |
| E | you | **Survey 117 → 1800**: all 145 islands, all rules → `docs/anno117/PORT-SURVEY-117-TO-1800.csv/.md` | every island has a row; totals per rule |
| F | you | **Survey 1800 → 117**: all 301 islands → `PORT-SURVEY-1800-TO-117.csv/.md` | same |
| G | both | **Verdict** `docs/anno117/PORT-VERDICT.md`: both directions side by side; Claude reviews the render rows | numbers with commands |

Phases C and D can run in parallel with B/E only when they are light work; anything heavy is
scheduled one at a time — say in a message before you start a heavy job.

## 2. What each survey must answer (per island)

- **Enforced** blockers (the engine refuses): today only `Terrain/Version == 2` is proven for 1800.
- **Transform** work: material map resample (117 `GridWidth/4` ↔ 1800 `GridWidth/16`, categories,
  ≤ 6 IDs per block, splat order from the material set), material-set and ID remapping, tint absent in
  117, field renames.
- **Missing content**: prop/building GUIDs with no equivalent in the target game — list the distinct
  GUIDs and how many islands use each (that is the size of the mapping table someone would have to
  build).
- **Registration**: a `RandomIsland` record with `IslandRegion`/`IslandDifficulty`/`IslandType`
  matching a target template, a GUID from the personal range 2,001,000,000–2,001,009,999 (10,000 IDs,
  budget them).
- **Cannot decide from data** (stated once, at the top of every report): the session's ambient, light,
  sky, colour grading and water colours (session fields, `ENGINE-SEQUENCE-ISLANDS.md` §5), and the
  engine's behaviour where a reader falls back (missing material set, missing tint) until traced.

## 3. Classes for the verdict

| class | meaning | what it would take |
|---|---|---|
| **portable** | no enforced failure; only mechanical transforms | a converter, no new content |
| **portable with mapping** | needs the GUID / material-set mapping tables | the tables, then the converter |
| **blocked** | an enforced rule fails, or required content has no equivalent | new content or engine work |

## 4. How we work together

- Before a heavy job: one line to the user ("starting X, ~N min, heavy"). After: the result with the
  command and the report path.
- Every report states what was **not** checked.
- Claude reviews: the validator code (B), the 117 rule evidence for render-relevant fields (D), and the
  render rows of both surveys (E/F). You review Claude's render rules (C) for anything touching your
  readers.
- Disagreement is settled by evidence (address, file:line, count), never by who said it.
