#!/usr/bin/env python3
"""Move documents and keep every link correct.

The generic version of the phase scripts: give it a map and it does the mechanical part.

    python -I tools/docs/doc_move.py --map changes.tsv                 # dry run
    python -I tools/docs/doc_move.py --map changes.tsv --apply --event 2026-11-27-rename

`changes.tsv` is `old<TAB>new`, both repo-relative (`docs/...`); blank lines and `#` comments are
ignored. For every entry it:

 1. refuses if the source is missing or the destination exists;
 2. rewrites every relative link in the living tree that points at a moved file;
 3. rebases every relative link *inside* a moved file — a document that changes directory keeps its
    own links working, which is the step that is easy to forget and hard to notice;
 4. leaves already-broken links alone, because rewriting the text of a link that resolves nowhere
    only makes the gate report it differently;
 5. renames the file, appends a row per move to `docs/MOVED.tsv`, and removes empty directories.

Read-only without `--apply`. Exit 0 clean, 1 refuse.
"""
from __future__ import annotations

import argparse
import os
import re
import sys
from datetime import date

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RE_LINK = re.compile(r"(!?\[[^\]]*\]\(\s*)(<[^>]*>|[^)\s]+)(\s*\))")
LINK_EXTS = (".md", ".png", ".jpg", ".jpeg", ".json", ".csv", ".tsv", ".py", ".ps1",
             ".cs", ".txt", ".fx", ".fxh", ".hlsl", ".svg")


def read(p: str) -> str:
    with open(os.path.join(ROOT, p), encoding="utf-8", errors="replace") as fh:
        return fh.read()


def write(p: str, text: str) -> None:
    full = os.path.join(ROOT, p)
    os.makedirs(os.path.dirname(full) or ROOT, exist_ok=True)
    with open(full, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(text)


def load_map(path: str) -> dict[str, str]:
    out = {}
    with open(path, encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.rstrip("\n")
            if not line.strip() or line.lstrip().startswith("#"):
                continue
            cells = line.split("\t")
            if len(cells) < 2:
                sys.exit(f"FAIL: bad row (need old<TAB>new): {line!r}")
            out[cells[0].strip()] = cells[1].strip()
    return out


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--map", required=True)
    ap.add_argument("--event", default=f"{date.today():%Y-%m-%d}-move")
    ap.add_argument("--apply", action="store_true")
    args = ap.parse_args()

    mapping = load_map(args.map)
    problems = []
    for src, dst in mapping.items():
        if not os.path.exists(os.path.join(ROOT, src)):
            problems.append(f"missing source: {src}")
        if os.path.exists(os.path.join(ROOT, dst)):
            problems.append(f"destination exists: {dst}")
    if problems:
        print(f"FAIL: {len(problems)} problem(s):")
        for p in problems[:25]:
            print("  " + p)
        return 1
    print(f"moves: {len(mapping)}")

    rewrites = []
    for dirpath, dirnames, filenames in os.walk(os.path.join(ROOT, "docs")):
        dirnames[:] = [d for d in dirnames if d not in (".git", "node_modules")]
        for fn in filenames:
            if not fn.endswith(".md"):
                continue
            p = os.path.relpath(os.path.join(dirpath, fn), ROOT).replace(os.sep, "/")
            new_p = mapping.get(p, p)
            old_dir, new_dir = os.path.dirname(p), os.path.dirname(new_p)
            text = read(p)

            def fix(m: re.Match) -> str:
                prefix, raw, suffix = m.group(1), m.group(2), m.group(3)
                t = raw.strip("<>").strip()
                if not t or t.startswith(("http://", "https://", "mailto:", "#")):
                    return m.group(0)
                target, _, anchor = t.partition("#")
                if not target:
                    return m.group(0)
                if not (target.lower().endswith(LINK_EXTS) or "/" in target):
                    return m.group(0)
                resolved = os.path.normpath(os.path.join(old_dir, target.replace("\\", "/"))).replace(os.sep, "/")
                if not os.path.exists(os.path.join(ROOT, resolved)):
                    return m.group(0)                      # already broken; leave the text alone
                new_abs = mapping.get(resolved, resolved)
                new_rel = os.path.relpath(os.path.join(ROOT, new_abs), os.path.join(ROOT, new_dir)).replace(os.sep, "/")
                if anchor:
                    new_rel += "#" + anchor
                if new_rel == t:
                    return m.group(0)
                rewrites.append((p, t, new_rel))
                return f"{prefix}{new_rel}{suffix}"

            new_text = RE_LINK.sub(fix, text)
            if new_text != text and args.apply:
                write(p, new_text)

    print(f"links to rewrite: {len(rewrites)} in {len({r[0] for r in rewrites})} files")
    for src, old, new in rewrites[:15]:
        print(f"  {src}: {old} -> {new}")

    if not args.apply:
        print("DRY RUN — nothing changed")
        return 0

    for src, dst in mapping.items():
        os.makedirs(os.path.dirname(os.path.join(ROOT, dst)), exist_ok=True)
        os.rename(os.path.join(ROOT, src), os.path.join(ROOT, dst))
    print(f"moved {len(mapping)} files")

    tsv_path = "docs/MOVED.tsv"
    rows = read(tsv_path).rstrip("\n").split("\n") if os.path.exists(os.path.join(ROOT, tsv_path)) else ["old\tnew\tkind\tevent"]
    for src, dst in sorted(mapping.items()):
        rows.append(f"{src}\t{dst}\tmove\t{args.event}")
    write(tsv_path, "\n".join(rows) + "\n")
    print(f"MOVED.tsv: {len(rows) - 1} rows")

    removed = 0
    for dirpath, _dirs, _files in os.walk(os.path.join(ROOT, "docs"), topdown=False):
        rel_dir = os.path.relpath(dirpath, ROOT).replace(os.sep, "/")
        if rel_dir == "docs" or "/archive/" in rel_dir + "/":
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
