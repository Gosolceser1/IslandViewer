"""Which module in a folder contains given ASCII/UTF-16 strings?

    python -I tools\\annore\\bin_scan.py <folder> <term> [<term> ...] [--max-mb N]

Scans every file in <folder> (mmap, no load) for the ASCII and UTF-16LE forms of each term and
prints one row per (file, term) with the first offsets.  Used to decide which binary owns a symbol
before importing anything into Ghidra - the games' Bin\\Win64 folders are mostly third-party
modules, so this answers "is the engine code here at all?" in seconds.

Exit 0 when at least one hit is found, 1 when none.
"""
import mmap
import os
import sys

args = [a for a in sys.argv[1:] if not a.startswith("--")]
max_mb = 4096
for a in sys.argv[1:]:
    if a.startswith("--max-mb"):
        max_mb = int(a.split("=", 1)[1]) if "=" in a else max_mb
folder, terms = args[0], args[1:]

rows = []
skipped = []
for name in sorted(os.listdir(folder)):
    path = os.path.join(folder, name)
    if not os.path.isfile(path):
        continue
    size = os.path.getsize(path)
    if size > max_mb * 1024 * 1024:
        skipped.append((name, size))
        continue
    if size == 0:
        continue
    with open(path, "rb") as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as mm:
        for term in terms:
            hits = []
            for blob, kind in ((term.encode("ascii"), "ascii"), (term.encode("utf-16-le"), "utf16")):
                i = mm.find(blob)
                if i >= 0:
                    hits.append(f"{kind}@0x{i:x}")
                    j = mm.find(blob, i + 1)
                    if j >= 0:
                        hits.append(f"(+{kind}@0x{j:x})")
            if hits:
                rows.append((name, term, " ".join(hits)))

for name, term, where in rows:
    print(f"{name:<44} {term:<28} {where}")
print(f"HITS={len(rows)}  files-with-hits={len(set(r[0] for r in rows))}  skipped(>{max_mb}MB)={len(skipped)}")
for name, size in skipped:
    print(f"  skipped {name} ({size/1048576:.0f} MB)")
raise SystemExit(0 if rows else 1)
