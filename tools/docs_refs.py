#!/usr/bin/env python
"""docs_refs.py - reference census for docs/ before a layout move.

Counts how often a doc basename (or path fragment) is referenced from the code
and doc trees, so a layout change can be planned and its link rewrite measured.

Scanned roots (default): docs, src, tools, tests
Scanned extensions : .md .cs .ps1 .py .json .csv .tsv

Usage
  python tools/docs_refs.py ENGINE-WATER            # hits for one fragment
  python tools/docs_refs.py ENGINE-WATER.md --count # count only
  python tools/docs_refs.py --top 25                # 25 most-referenced doc basenames
  python tools/docs_refs.py --referrers 10          # files that reference docs most
  python tools/docs_refs.py --top 25 --json out.json

Exit code: 0 when the fragment is found at least once, 1 when not found,
2 when the fragment is ambiguous (matches more than one doc basename).

A basename reference is any occurrence of the exact token, e.g. `ENGINE-WATER.md`.
A path reference is a token preceded by a directory, e.g.
`docs/anno1800/engine/ENGINE-WATER.md`; both count as one reference to the doc.
Generic basenames shared by several docs (README.md, INDEX.md, MANIFEST.md,
BEZIERPATH.md, RE-NAMES.md, dummy.md) are reported as ambiguous and are left out
of --top / --referrers rankings, because a basename hit cannot be attributed.
"""

from __future__ import annotations

import argparse
import collections
import json
import os
import re
import sys

ROOTS = ("docs", "src", "tools", "tests")
EXTS = (".md", ".cs", ".ps1", ".py", ".json", ".csv", ".tsv")
# Vendored trees: their text is not ours to rewrite, and it dwarfs the real hits.
SKIP_DIRS = {
    "__pycache__", "bin", "obj", ".git", ".vs", "node_modules", "dist",
    "Ghidra_12.3-DEV_2026-11-24", "third_party", "Ghidra",
}
# A doc name token: a path of name characters ending in .md, e.g. `ENGINE-WATER.md`
# or `docs/anno1800/water/ANNO1800-WATER.md` (the last component is the basename).
# Anything not ending in .md, or followed by more name characters, is not a token.
TOKEN = re.compile(r"[A-Za-z0-9_.\-/]*\.md(?![A-Za-z0-9_])")


def norm(p: str) -> str:
    return p.replace(os.sep, "/")


def iter_files(roots, exts, repo="."):
    for root in roots:
        base = os.path.join(repo, root)
        if not os.path.isdir(base):
            continue
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
            for name in filenames:
                if os.path.splitext(name)[1].lower() not in exts:
                    continue
                full = os.path.join(dirpath, name)
                if os.path.getsize(full) > 64 * 1024 * 1024:
                    continue
                yield norm(os.path.relpath(full, repo))


def read_text(path):
    try:
        with open(path, "r", encoding="utf-8", errors="replace") as fh:
            return fh.read()
    except OSError:
        return ""


def doc_inventory(files):
    """basename -> [docs-relative path] for every .md under docs/."""
    inv = collections.defaultdict(list)
    for f in files:
        if f.startswith("docs/") and f.lower().endswith(".md"):
            inv[os.path.basename(f)].append(f)
    return inv


def count_tokens(text):
    """basename -> occurrences, for every `X.md` token in the text."""
    out = collections.Counter()
    for m in TOKEN.finditer(text):
        tok = m.group(0)
        # keep only the final path component, so a path-qualified reference
        # (`docs/.../ENGINE-WATER.md`) counts as a reference to the doc
        if "/" in tok:
            tok = tok.rsplit("/", 1)[1]
        out[tok] += 1
    return out


def survey(repo):
    files = list(iter_files(ROOTS, EXTS, repo))
    inv = doc_inventory(files)
    ambiguous = {k for k, v in inv.items() if len(v) > 1}
    counts = collections.Counter()          # basename -> refs
    referrers = collections.defaultdict(set)  # basename -> {file}
    per_file = collections.Counter()        # file -> refs to docs (docs included:
    #                                         an index file that lists 200 docs is
    #                                         exactly what a move breaks)
    for f in files:
        text = read_text(os.path.join(repo, f))
        toks = count_tokens(text)
        for tok, n in toks.items():
            if tok not in inv:
                continue
            if f in inv.get(tok, ()):
                continue                     # self-reference
            counts[tok] += n
            referrers[tok].add(f)
        per_file[f] = sum(n for tok, n in toks.items() if tok in inv)
    return {
        "files": files,
        "inventory": inv,
        "ambiguous": ambiguous,
        "counts": counts,
        "referrers": referrers,
        "per_file": per_file,
    }


def cmd_search(args, data):
    frag = args.fragment.replace("\\", "/")
    inv = data["inventory"]
    base = os.path.basename(frag)
    if "/" not in frag and base in inv and len(inv[base]) > 1:
        print("ambiguous: %d docs share the basename %r" % (len(inv[base]), base))
        for p in inv[base]:
            print("  ", p)
        print("pass a longer path fragment (e.g. docs/anno1800/water) to disambiguate")
        return 2
    # a fragment names a doc when it appears as a path fragment and, where the
    # fragment ends at a name boundary, is terminated (or continues) as a path
    pat = re.compile(re.escape(frag) + r"(?![A-Za-z0-9_\-])")
    hits = 0
    hit_files = 0
    for f in data["files"]:
        text = read_text(os.path.join(args.repo, f))
        got = [(i, line) for i, line in enumerate(text.splitlines(), 1) if pat.search(line)]
        if not got:
            continue
        hit_files += 1
        hits += len(got)
        if args.count:
            continue
        print("%s:%d hits" % (f, len(got)))
        for lineno, line in got:
            print("  %s:%d: %s" % (f, lineno, line.strip()[:200]))
    print("--- %s: %d reference(s) in %d file(s)" % (frag, hits, hit_files))
    return 0 if hits else 1


def cmd_top(args, data):
    counts = data["counts"]
    rows = []
    for base, n in counts.most_common():
        if base in data["ambiguous"]:
            continue
        rows.append((base, n, len(data["referrers"][base]), data["inventory"][base][0]))
        if len(rows) >= args.top:
            break
    width = max((len(r[0]) for r in rows), default=4)
    print("%-*s %6s %6s  %s" % (width, "doc basename", "refs", "files", "current path"))
    for base, n, nf, path in rows:
        print("%-*s %6d %6d  %s" % (width, base, n, nf, path))
    if args.json:
        with open(args.json, "w", encoding="utf-8") as fh:
            json.dump([{"basename": b, "refs": n, "files": nf, "path": p}
                       for b, n, nf, p in rows], fh, indent=2)
        print("wrote", args.json)
    return 0


def cmd_referrers(args, data):
    rows = data["per_file"].most_common(args.referrers)
    width = max((len(r[0]) for r in rows), default=4)
    print("%-*s %6s" % (width, "file", "refs"))
    for f, n in rows:
        print("%-*s %6d" % (width, f, n))
    return 0


def main(argv):
    ap = argparse.ArgumentParser(description="docs/ reference census")
    ap.add_argument("fragment", nargs="?", help="basename or path fragment, e.g. ENGINE-WATER")
    ap.add_argument("--top", type=int, default=0, help="rank the N most-referenced doc basenames")
    ap.add_argument("--referrers", type=int, default=0, help="top N files that reference docs")
    ap.add_argument("--count", action="store_true", help="print counts only, no file:line hits")
    ap.add_argument("--json", default=None, help="write the ranking to this JSON file")
    ap.add_argument("--repo", default=".", help="repository root (default: cwd)")
    args = ap.parse_args(argv)
    if not args.fragment and not args.top and not args.referrers:
        ap.error("give a fragment, or --top N, or --referrers N")
    data = survey(args.repo)
    if args.top:
        cmd_top(args, data)
    if args.referrers:
        cmd_referrers(args, data)
    if args.fragment:
        return cmd_search(args, data)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
