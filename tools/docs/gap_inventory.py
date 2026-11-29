#!/usr/bin/env python3
"""Inventory every documented code gap in the live markdown tree.

    python -I tools/docs/gap_inventory.py [--include-archive] [--out docs/generated/CODE-GAP-INVENTORY.tsv]

Walks `docs/**/*.md` (archive excluded by default, because superseded pages keep old wording), reads
markdown table rows, and records the rows whose state is MISSING / PARTIAL / OPEN / NOT BUILT /
NOT READ / NOT IMPLEMENTED / DEAD / FAIL. Each row is classified as a **code target** when it names a
source file (`src/...`, `Rendering/...`, `.cs`, `.hlsl`) and tagged with its owner column (`VW`, `DS`,
`both`, `—`) so exe-decode jobs are not mixed with viewer work.

The result is a review queue, not a truth claim: a row can be stale (the code implements it) and the
script only reports what the documents currently say. The summary prints counts by state and owner
plus the code-target rows, which is the fix order.
"""
import argparse
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
DOCS = os.path.join(ROOT, "docs")
OUT = os.path.join(ROOT, "docs", "generated", "CODE-GAP-INVENTORY.tsv")

STATES = ("NOT IMPLEMENTED", "NOT BUILT", "NOT READ", "MISSING", "PARTIAL", "OPEN", "DEAD", "FAIL")
STATE_RE = re.compile(r"\b(" + "|".join(re.escape(s) for s in STATES) + r")\b")
SKIP_RE = re.compile(r"NOT A GAP|NOT NEEDED|OUT OF (RUNTIME )?SCOPE|NOT APPLICABLE|FIXED|DELIVERED|"
                     r"CLOSED|SUPERSEDED|NO CONTENT|NO GAP|NOT A DEFECT|WITHDRAWN|NOT REPRODUCED", re.I)
CODE_RE = re.compile(r"(src[/\\]|\bIslandEditor\.|Rendering/|Passes/|Environment/|Terrain/|Water/|"
                     r"Window/|\.cs\b|\.hlsl\b|IslandViewer|SequenceCore)")
OWNER_RE = re.compile(r"^(VW|DS|both|—|-|VW/DS|DS/VW)\b")


def cells(line):
    return [c.strip() for c in line.strip().strip("|").split("|")]


def owner_of(cell_list):
    """The row's owner, normalised to VW / DS / VW/DS / both / (none).

    The exact owner cell wins (the documented convention is a bare ``VW`` or ``DS`` in the last
    column); a row whose owner column carries prose is still attributed when that prose names one or
    both owners, instead of falling into the unclassified bucket and hiding viewer work.
    """
    for cell in reversed(cell_list):
        value = cell.strip()
        if value in ("VW", "DS", "both"):
            return value
        if value in ("VW/DS", "DS/VW", "VW / DS", "DS / VW"):
            return "VW/DS"
    for cell in reversed(cell_list):
        has_vw = re.search(r"\bVW\b", cell) is not None
        has_ds = re.search(r"\bDS\b", cell) is not None
        if has_vw and has_ds:
            return "VW/DS"
        if has_vw:
            return "VW"
        if has_ds:
            return "DS"
    return "(none)"


def classify(cell_list, line):
    """(state, owner, text) for one table row, or None when the row is not a gap."""
    state = None
    for cell in cell_list:
        upper = cell.upper()
        if SKIP_RE.search(cell):
            return None
        m = STATE_RE.search(upper)
        if m and (state is None or STATES.index(m.group(1)) < STATES.index(state)):
            state = m.group(1)
    if state is None:
        return None
    owner = owner_of(cell_list)
    text = " | ".join(cell_list)
    return state, owner, text


def main(argv):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--include-archive", action="store_true")
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--limit", type=int, default=0, help="stop after N rows (0 = all)")
    args = ap.parse_args(argv)

    rows = []
    files = 0
    for base, dirs, names in os.walk(DOCS):
        if not args.include_archive and "archive" in base.split(os.sep):
            continue
        for name in sorted(names):
            if not name.endswith(".md"):
                continue
            path = os.path.join(base, name)
            rel = os.path.relpath(path, ROOT).replace("\\", "/")
            files += 1
            try:
                with open(path, "r", encoding="utf-8", errors="replace") as fh:
                    for lineno, line in enumerate(fh, 1):
                        if not line.lstrip().startswith("|"):
                            continue
                        cl = cells(line)
                        if len(cl) < 2:
                            continue
                        got = classify(cl, line)
                        if got is None:
                            continue
                        state, owner, text = got
                        code = "code" if CODE_RE.search(" ".join(cl)) else ""
                        rows.append((rel, lineno, state, owner, code, text[:600]))
                        if args.limit and len(rows) >= args.limit:
                            break
            except OSError:
                continue
            if args.limit and len(rows) >= args.limit:
                break
        if args.limit and len(rows) >= args.limit:
            break

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("# Generated by tools/docs/gap_inventory.py: documented gaps in the live md tree\n")
        fh.write("doc\tline\tstate\towner\tcode_target\ttext\n")
        for rel, lineno, state, owner, code, text in rows:
            fh.write("%s\t%d\t%s\t%s\t%s\t%s\n" % (rel, lineno, state, owner, code,
                                                   text.replace("\t", " ").replace("\n", " ")))

    from collections import Counter
    print("files=%d rows=%d -> %s" % (files, len(rows), os.path.relpath(args.out, ROOT)))
    print("by state:", dict(Counter(r[2] for r in rows)))
    print("by owner:", dict(Counter((r[3] or "(none)") for r in rows)))
    code_rows = [r for r in rows if r[4] == "code"]
    print("code-target rows:", len(code_rows))
    for rel, lineno, state, owner, _code, text in code_rows[:40]:
        print("  %-6s %-6s %s:%d  %s" % (state, owner or "-", rel, lineno, text[:130]))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
