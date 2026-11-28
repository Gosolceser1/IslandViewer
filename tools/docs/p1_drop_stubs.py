#!/usr/bin/env python3
"""Phase P1 of the documentation migration: remove the 2026-11-27 pointer stubs.

A pointer stub is a file left at the old path of a moved document, whose body is a
one-line redirect. The knowledge is in the canonical document and the original text is in
`archive/superseded-2026-11-27/`; the stub adds a hop and a file count, nothing else.

    python -I tools/docs/p1_drop_stubs.py            # dry run: report every change
    python -I tools/docs/p1_drop_stubs.py --apply     # rewrite links, write MOVED.tsv, delete stubs

Steps, in this order (the order matters: rewrite before delete, or the links 404):
 1. read the 297 rows of the 2026-11-27 table in `docs/MOVED.md`;
 2. verify every old path still exists and is still a pointer stub (refuse otherwise);
 3. rewrite every relative link that points at one of those paths so it points at the
    document the stub's row says it was merged into (falling back to the archived original);
 4. write `docs/MOVED.tsv` — the machine redirect map that survives the stubs;
 5. delete the stubs.

`docs/MOVED.md` itself is kept: 17 documents cite it and it is the human record of the move.
It is archived in P2, not deleted here.

Read-only without `--apply`. Exit 0 on success, 1 on a refuse-to-proceed condition.
"""
from __future__ import annotations

import argparse
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LEDGER = "docs/MOVED.md"
TABLE_HEADING = "## Anno 1800 consolidation"
OUT_TSV = "docs/MOVED.tsv"

RE_LINK = re.compile(r"(!?\[[^\]]*\]\(\s*)(<[^>]*>|[^)\s]+)(\s*\))")
RE_FENCE = re.compile(r"```.*?```", re.S)


def rel(p: str) -> str:
    return os.path.relpath(p, ROOT).replace(os.sep, "/")


def read(p: str) -> str:
    with open(os.path.join(ROOT, p), encoding="utf-8", errors="replace") as fh:
        return fh.read()


def cell(value: str) -> str:
    """A ledger cell as a repo path, or '' for the em-dash placeholder.

    24 of the 297 rows are archived-only and carry `—` in the "merged into" column. Treating
    that as a path produced `docs/—`; treating it as empty makes the row fall back to the
    archived original, which is where the text actually is.
    """
    v = value.strip().strip("`").strip()
    if v in ("", "—", "-", "–"):
        return ""
    return "docs/" + v.replace("\\", "/")


def load_ledger() -> list[dict]:
    """Rows of the 2026-11-27 table: old (stub) | archived original | merged into."""
    lines = read(LEDGER).split("\n")
    try:
        start = next(i for i, l in enumerate(lines) if l.startswith(TABLE_HEADING))
    except StopIteration:
        sys.exit(f"FAIL: no '{TABLE_HEADING}' section in {LEDGER}")
    rows = []
    for line in lines[start:]:
        if not line.startswith("| `"):
            continue
        cells = line.strip().strip("|").split("|")
        if len(cells) < 2:
            continue
        old = cell(cells[0])
        archived = cell(cells[1]) if len(cells) > 1 else ""
        merged = cell(cells[2]) if len(cells) > 2 else ""
        if not old:
            continue
        rows.append({"old": old, "archived": archived, "merged": merged})
    return rows


def is_stub(path: str) -> bool:
    """Same test the gate uses: tiny, no content, redirect wording."""
    text = read(path)
    return (
        len(text) < 1500
        and text.count("\n") + 1 <= 20
        and bool(re.search(r"(moved to|merged into|superseded by|original text)", text, re.I))
    )


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--apply", action="store_true")
    args = ap.parse_args()

    rows = load_ledger()
    stubs = {}
    refusals = []
    for r in rows:
        if not os.path.exists(os.path.join(ROOT, r["old"])):
            refusals.append(f"{r['old']}: missing (ledger says it exists)")
            continue
        if not is_stub(r["old"]):
            refusals.append(f"{r['old']}: not a pointer stub any more — refusing to delete")
            continue
        target = r["merged"] or r["archived"]
        if not target or not os.path.exists(os.path.join(ROOT, target)):
            refusals.append(f"{r['old']}: redirect target does not exist ({target or 'none'})")
            continue
        stubs[r["old"]] = target

    if refusals:
        print(f"FAIL: {len(refusals)} ledger rows cannot be honoured:")
        for x in refusals[:20]:
            print("  " + x)
        return 1
    print(f"ledger rows: {len(rows)}  verified stubs with a live target: {len(stubs)}")

    # ---- rewrite inbound links -------------------------------------------------
    rewrites = []
    for dirpath, dirnames, filenames in os.walk(os.path.join(ROOT, "docs")):
        dirnames[:] = [d for d in dirnames if d not in (".git", "node_modules")]
        for fn in filenames:
            if not fn.endswith(".md"):
                continue
            p = rel(os.path.join(dirpath, fn))
            if "/archive/" in p:
                continue                       # archived documents keep their historical links
            text = read(p)
            if not any(os.path.basename(s) in text for s in stubs):
                continue
            fenced = RE_FENCE.sub("", text)

            def fix(m: re.Match) -> str:
                prefix, raw, suffix = m.group(1), m.group(2), m.group(3)
                t = raw.strip("<>").strip()
                if not t or t.startswith(("http://", "https://", "mailto:", "#")):
                    return m.group(0)
                target_part, _, anchor = t.partition("#")
                if not target_part:
                    return m.group(0)
                resolved = os.path.normpath(
                    os.path.join(os.path.dirname(p), target_part.replace("\\", "/"))
                ).replace(os.sep, "/")
                if resolved not in stubs:
                    return m.group(0)
                new = os.path.relpath(os.path.join(ROOT, stubs[resolved]), os.path.dirname(os.path.join(ROOT, p)))
                new = new.replace(os.sep, "/")
                if anchor:
                    new += "#" + anchor
                rewrites.append((p, resolved, new))
                return f"{prefix}{new}{suffix}"

            new_text = RE_LINK.sub(fix, text)
            if new_text != text and args.apply:
                with open(os.path.join(ROOT, p), "w", encoding="utf-8", newline="\n") as fh:
                    fh.write(new_text)

    print(f"links to rewrite: {len(rewrites)} in {len({r[0] for r in rewrites})} files")
    for src, old, new in rewrites[:12]:
        print(f"  {src}: {old.split('/')[-1]} -> {new}")

    # ---- MOVED.tsv -------------------------------------------------------------
    tsv = ["old\tnew\tkind\tevent"]
    for old, target in sorted(stubs.items()):
        kind = "merged" if any(r["old"] == old and r["merged"] for r in rows) else "archived"
        tsv.append(f"{old}\t{target}\t{kind}\t2026-11-27")
    if args.apply:
        with open(os.path.join(ROOT, OUT_TSV), "w", encoding="utf-8", newline="\n") as fh:
            fh.write("\n".join(tsv) + "\n")
        print(f"wrote {OUT_TSV} ({len(tsv) - 1} rows)")

    # ---- delete ----------------------------------------------------------------
    if args.apply:
        for old in stubs:
            os.remove(os.path.join(ROOT, old))
        print(f"deleted {len(stubs)} pointer stubs")
        # an empty directory left behind is still clutter
        removed_dirs = 0
        for dirpath, dirnames, filenames in os.walk(os.path.join(ROOT, "docs"), topdown=False):
            if dirpath.replace(os.sep, "/").endswith("/archive") or dirpath.endswith("docs"):
                continue
            try:
                if not os.listdir(dirpath):
                    os.rmdir(dirpath)
                    removed_dirs += 1
            except OSError:
                pass
        print(f"removed {removed_dirs} empty directories")
    else:
        print("DRY RUN — no file was changed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
