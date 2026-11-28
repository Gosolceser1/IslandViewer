#!/usr/bin/env python3
"""Phase P2 of the documentation migration: split the tree by lifecycle.

Every living document gets exactly one kind, and each kind has one folder (see
`docs/process/DOC-SYSTEM.md` §3). This script performs the moves and keeps the links working:

    python -I tools/docs/p2_lifecycle.py            # dry run, prints every action
    python -I tools/docs/p2_lifecycle.py --apply     # move, rewrite links, append the journal

Rules it follows:
 - a move is `os.rename`, so `git` records it as a rename and history survives;
 - every inbound relative link to a moved file is rewritten to the new location, anchors kept;
 - a session note is **appended** to `docs/journal/YYYY-MM.md` under a dated heading, then deleted —
   the journal is the only place ephemeral work is allowed to accumulate;
 - `docs/MOVED.tsv` gains one row per move, so the map stays the single source of truth;
 - nothing is deleted except a journal source that has been appended, and that is checked first.

Refuses (exit 1) if a source is missing, a destination already exists, or a journal append fails.
"""
from __future__ import annotations

import argparse
import os
import re
import sys
from datetime import date

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RE_LINK = re.compile(r"(!?\[[^\]]*\]\(\s*)(<[^>]*>|[^)\s]+)(\s*\))")
RE_FENCE = re.compile(r"```.*?```", re.S)

EVENT = "2026-11-27-lifecycle-split"

# ---------------------------------------------------------------- the map
# Generated output: produced by a tool, never hand-edited.
GENERATED = [
    "docs/INDEX.md",
    "docs/INVENTORY.md",
    "docs/anno1800/engine/ENGINE-TREE.md",
    "docs/anno1800/engine/ENGINE-FUNCTION-INVENTORY.md",
    "docs/anno1800/audit/HARDCODE-AUDIT.md",
    "docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md",
    "docs/anno1800/audit/PREDEFINED-VALUES.md",
    "docs/anno1800/audit/RDA-DATA-00-11.md",
    "docs/anno1800/audit/RDA-DATA-12-22.md",
    "docs/anno1800/audit/RDA-DATA-23-33.md",
    "docs/anno1800/audit/file-survey-2026-11-07/file-survey.md",
    "docs/anno1800/audit/islands/moderate_3rdparty06_01.md",
    "docs/anno1800/readers/SOUND-INVENTORY.md",
]

# Dated run output: immutable evidence, cite it by date.
EVIDENCE = [
    "docs/audit/INDEX.md",
    "docs/audit/ALL-ISLAND-RENDER-2026-11-08.md",
    "docs/audit/ISLAND-AUDIT-2026-11-08.md",
    "docs/audit/SIZE-CLASS-RENDER-2026-11-08.md",
    "docs/audit/PLACEMENT-SCAN-2026-11-08.md",
    "docs/audit/RENDER-GAPS-2026-11-10.md",
    "docs/audit/PERF-BASELINE-2026-11-14.md",
    "docs/audit/STENCIL-FORMAT-2026-11-14.md",
    "docs/audit/EXE-DATA-CROSSREF-2026-11-12.md",
    "docs/audit/ISLAND-DRESSING-AND-WATER-GAPS-2026-11-12.md",
    "docs/audit/OCEAN117-GPU-2026-11-14.md",
    "docs/anno1800/audit/ANNO1800-VIEWER-COMPLETE-AUDIT-2026-11-27.md",
    "docs/anno1800/audit/ANNO1800-ALIVE-AUDIT-2026-11-27.md",
    "docs/anno1800/audit/ANNO1800-LITERALS-SWEEP-2026-11-27.md",
    "docs/anno1800/audit/ANNO1800-PLACEMENT-COVERAGE-2026-11-27.md",
    "docs/anno1800/audit/ANNO1800-ISLAND-CONTENT-GAPS-2026-11-26.md",
    "docs/anno1800/audit/SCALE-CROSSREF-2026-11-07.md",
    "docs/anno1800/audit/ISSUES-AND-FIXES.md",
    "docs/anno1800/water/ANNO1800-WATER-COMPLETE-AUDIT-2026-11-27.md",
    "docs/anno1800/engine/DEVICE-REMOVED-2026-11-27.md",
    "docs/anno1800/readers/MAINDATA-CENSUS-2026-11-27.md",
    "docs/anno1800/readers/WATER-ASSETS-CENSUS-2026-11-27.md",
    "docs/anno1800/readers/AMBIENT-CENSUS-2026-11-27.md",
    "docs/anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md",
    "docs/anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md",
    "docs/anno1800/reference/testings/COVERAGE.md",
    "docs/anno1800/reference/testings/RUNTIME-LOG.md",
    "docs/anno1800/reference/testings/VISUAL-TEST.md",
    "docs/process/CLEAN-CODE-AUDIT-2026-11-15.md",
]

# Living ledgers: appended to, never frozen. They stay in the game tree they describe.
LEDGER = {
    "docs/audit/CORRECTIONS-2026-11-13.md": "docs/anno1800/audit/CORRECTIONS-2026-11-13.md",
    "docs/audit/DOC-CORRECTIONS-2026-11-13B.md": "docs/anno1800/audit/DOC-CORRECTIONS-2026-11-13B.md",
    "docs/audit/RUNTIME-DELIVERY.md": "docs/anno1800/audit/RUNTIME-DELIVERY.md",
}

# Anno 117 research parked in the wrong tree. Numbering is P3's job, so the names are kept.
TO_117 = {f"docs/audit/{n}": f"docs/anno117/{n}" for n in (
    "ANNO117-FRAME-AND-LOD.md",
    "ANNO117-JOLT-LIFECYCLE.md",
    "ANNO117-MODEL-AND-STREAMING.md",
    "ANNO117-NAME-HYGIENE-2026-11-14.md",
    "ANNO117-SCHEMA-2026-11-14.md",
)}

# Plan history: superseded statements of intent, kept for the record.
ARCHIVE = [
    "docs/LAYOUT-PLAN.md",
    "docs/REPO-LAYOUT.md",
    "docs/BUILD-COUPLING.md",
    "docs/PAYLOAD-AUDIT.md",
    "docs/REFACTOR-NOTES.md",
    "docs/MOVED.md",
    "docs/process/ANNO1800-DOCS-CONSOLIDATION-PLAN-2026-11-27.md",
    "docs/anno1800/engine/INDEX.md",          # stale 2026-11-08 listing, superseded by ANNO1800-00-INDEX
]

# Session chatter: appended to the journal, then deleted.
JOURNAL = [
    "docs/anno1800/audit/AGENT-WORK-LEDGER-2026-11-27.md",
    "docs/anno1800/audit/SESSION-SUMMARY-2026-11-27-AFTERNOON.md",
    "docs/anno1800/audit/DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md",
    "docs/anno1800/audit/DEEPSEEK-DECODE-JOBS-MOTION-2026-11-27.md",
    "docs/anno1800/audit/DEEPSEEK-DECODE-JOBS-STREETS-2026-11-27.md",
    "docs/anno1800/audit/DEEPSEEK-DECODE-QUEUE-2026-11-27.md",
]

# Loose documents that belong in the game tree until P4 folds them into a numbered document.
LOOSE = {"docs/shaders/SHADER-CORPUS.md": "docs/anno1800/SHADER-CORPUS.md"}


def build_map() -> dict[str, str]:
    m = {}
    for p in GENERATED:
        m[p] = "docs/generated/" + os.path.basename(p)
    for p in EVIDENCE:
        m[p] = "docs/evidence/" + os.path.basename(p)
    for p in ARCHIVE:
        m[p] = f"docs/archive/{EVENT}/" + os.path.basename(p)
    m.update(LEDGER)
    m.update(TO_117)
    m.update(LOOSE)
    return m


def read(p: str) -> str:
    with open(os.path.join(ROOT, p), encoding="utf-8", errors="replace") as fh:
        return fh.read()


def write(p: str, text: str) -> None:
    full = os.path.join(ROOT, p)
    os.makedirs(os.path.dirname(full) or ROOT, exist_ok=True)
    with open(full, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(text)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--apply", action="store_true")
    args = ap.parse_args()

    mapping = build_map()
    journal_path = f"docs/journal/{date.today():%Y-%m}.md"

    problems = []
    for src, dst in mapping.items():
        if not os.path.exists(os.path.join(ROOT, src)):
            problems.append(f"missing source: {src}")
        if os.path.exists(os.path.join(ROOT, dst)):
            problems.append(f"destination exists: {dst}")
    for src in JOURNAL:
        if not os.path.exists(os.path.join(ROOT, src)):
            problems.append(f"missing journal source: {src}")
    if problems:
        print(f"FAIL: {len(problems)} problem(s):")
        for p in problems[:25]:
            print("  " + p)
        return 1

    print(f"moves: {len(mapping)}   journal appends: {len(JOURNAL)}   -> {journal_path}")

    # ---- rewrite links before anything moves ----------------------------------
    # Two cases, and the second is the one that is easy to forget:
    #  1. a living document links *to* a file that is moving — point it at the new location;
    #  2. a document that is *itself* moving — every one of its own relative links must be
    #     rebased from its old directory to its new one, or it arrives broken.
    rewrites = []
    redirect = dict(mapping)
    for src in JOURNAL:
        redirect[src] = f"docs/journal/{date.today():%Y-%m}.md"

    def final(p: str) -> str:
        return redirect.get(p, p)

    for dirpath, dirnames, filenames in os.walk(os.path.join(ROOT, "docs")):
        dirnames[:] = [d for d in dirnames if d not in (".git", "node_modules")]
        for fn in filenames:
            if not fn.endswith(".md"):
                continue
            p = os.path.relpath(os.path.join(dirpath, fn), ROOT).replace(os.sep, "/")
            if "/archive/" in p:
                continue
            new_p = final(p)
            old_dir = os.path.dirname(p)
            new_dir = os.path.dirname(new_p)
            text = read(p)

            def fix(m: re.Match) -> str:
                prefix, raw, suffix = m.group(1), m.group(2), m.group(3)
                t = raw.strip("<>").strip()
                if not t or t.startswith(("http://", "https://", "mailto:", "#")):
                    return m.group(0)
                target_part, _, anchor = t.partition("#")
                if not target_part:
                    return m.group(0)
                low = target_part.lower()
                if not (
                    low.endswith((".md", ".png", ".jpg", ".json", ".csv", ".tsv", ".py", ".ps1",
                                  ".cs", ".txt", ".fx", ".fxh", ".hlsl"))
                    or "/" in target_part
                ):
                    return m.group(0)                      # prose bracket, not a link
                resolved = os.path.normpath(
                    os.path.join(old_dir, target_part.replace("\\", "/"))
                ).replace(os.sep, "/")
                if not os.path.exists(os.path.join(ROOT, resolved)):
                    # Already broken before this phase. Rebasing it would only change the text
                    # of a link that resolves nowhere, and the gate keys violations on that text.
                    return m.group(0)
                new_abs = final(resolved)
                new_rel = os.path.relpath(os.path.join(ROOT, new_abs), os.path.join(ROOT, new_dir))
                new_rel = new_rel.replace(os.sep, "/")
                if anchor:
                    new_rel += "#" + anchor
                if new_rel == t:
                    return m.group(0)
                rewrites.append((p, t, new_p, new_rel))
                return f"{prefix}{new_rel}{suffix}"

            new_text = RE_LINK.sub(fix, text)
            if new_text != text and args.apply:
                write(p, new_text)
    print(f"links to rewrite: {len(rewrites)} in {len({r[0] for r in rewrites})} files")
    for src, old, new_f, new in rewrites[:10]:
        note = "  (rebased)" if src != new_f else ""
        print(f"  {src}: {old} -> {new}{note}")

    if not args.apply:
        for src, dst in sorted(mapping.items())[:6]:
            print(f"  MOVE {src} -> {dst}")
        print("DRY RUN — nothing changed")
        return 0

    # ---- journal append --------------------------------------------------------
    existing = read(journal_path) if os.path.exists(os.path.join(ROOT, journal_path)) else (
        "# Session log — 2026-11\n\n"
        "Game: both        Topic: journal\n"
        "Status: current\n"
        "Last verified: 2026-11-27\n"
        "Supersedes: -        Superseded by: -\n\n"
        "Append-only. One entry per session block, newest last. Ephemeral notes (handoffs, session\n"
        "summaries, work ledgers, decode queues) live here instead of becoming their own document.\n"
    )
    parts = [existing.rstrip("\n"), ""]
    for src in JOURNAL:
        body = read(src).strip("\n")
        body = re.sub(r"^#\s+.*\n", "", body, count=1)          # drop the H1, the heading carries it
        parts.append(f"## 2026-11-27 — {os.path.basename(src)[:-3]}\n\n{body}\n")
    write(journal_path, "\n".join(parts))
    print(f"journal: appended {len(JOURNAL)} entries to {journal_path}")

    # ---- move ------------------------------------------------------------------
    for src, dst in mapping.items():
        full_dst = os.path.join(ROOT, dst)
        os.makedirs(os.path.dirname(full_dst), exist_ok=True)
        os.rename(os.path.join(ROOT, src), full_dst)
    print(f"moved {len(mapping)} files")

    # ---- journal sources are now redundant --------------------------------------
    for src in JOURNAL:
        os.remove(os.path.join(ROOT, src))
    print(f"removed {len(JOURNAL)} journal sources (appended above)")

    # ---- redirect map ----------------------------------------------------------
    tsv = read("docs/MOVED.tsv").rstrip("\n").split("\n")
    for src, dst in sorted(mapping.items()):
        tsv.append(f"{src}\t{dst}\tlifecycle\t{EVENT}")
    for src in JOURNAL:
        tsv.append(f"{src}\t{journal_path}\tjournal\t{EVENT}")
    write("docs/MOVED.tsv", "\n".join(tsv) + "\n")
    print(f"MOVED.tsv: {len(tsv) - 1} rows")

    # ---- empty directories -----------------------------------------------------
    removed = 0
    for dirpath, _dirs, _files in os.walk(os.path.join(ROOT, "docs"), topdown=False):
        rel_dir = os.path.relpath(dirpath, ROOT).replace(os.sep, "/")
        if rel_dir in ("docs",) or rel_dir.endswith("/archive") or "/archive/" in rel_dir + "/":
            continue
        try:
            if not os.listdir(dirpath):
                os.rmdir(dirpath)
                removed += 1
        except OSError:
            pass
    print(f"removed {removed} empty directories")
    return 0


if __name__ == "__main__":
    sys.exit(main())
