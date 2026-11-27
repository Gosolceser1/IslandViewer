"""Aggregate pass_tree.csv files into a pass x capture matrix.

  python pass_matrix.py <dir-with-per-capture-subdirs> [--csv out.csv]

Each subdirectory is one capture and holds `pass_tree.csv` (from pass_tree.py):
region,event,kind,indices,instances,dispatch_x,dispatch_y,dispatch_z,pass.

Prints, for every pass path seen in any capture, how many draw/dispatch actions it has in
each capture (`.` = pass absent). The pass order is the first capture's; the counts show what
is content-dependent.
"""
import csv
import glob
import os
import sys
from collections import OrderedDict

root = sys.argv[1]
csv_out = None
if "--csv" in sys.argv:
    csv_out = sys.argv[sys.argv.index("--csv") + 1]

PREFIXES = [
    "END_FRAME [BackBuffer] ('Default Scene') / EXECUTE_ALL_COMMAND_CONTEXTS / EXECUTE_COMMAND_CONTEXTS / ",
    "END_FRAME [BackBuffer] ('Default Scene') / ",
]

def short(p):
    for pre in PREFIXES:
        if p.startswith(pre):
            return p[len(pre):]
    return p

caps = OrderedDict()
for d in sorted(glob.glob(os.path.join(root, "*"))):
    f = os.path.join(d, "pass_tree.csv")
    if not os.path.isfile(f):
        continue
    counts = OrderedDict()
    with open(f, encoding="utf-8", errors="replace") as fh:
        for row in csv.DictReader(fh):
            key = short(row["pass"])
            counts[key] = counts.get(key, 0) + 1
    caps[os.path.basename(d)] = counts

if not caps:
    print("no pass_tree.csv under", root)
    sys.exit(1)

names = list(caps)
passes = []
seen = set()
for n in names:
    for p in caps[n]:
        if p not in seen:
            seen.add(p)
            passes.append(p)

w = max(len(p) for p in passes) + 2
print("%-*s %s" % (w, "pass", "  ".join("%4d" % (i + 1) for i in range(len(names)))))
for i, n in enumerate(names):
    print("  %2d  %s" % (i + 1, n))
print()
for p in passes:
    cells = []
    for n in names:
        c = caps[n].get(p)
        cells.append("%4s" % (c if c is not None else "."))
    print("%-*s %s" % (w, p[:w - 2], "  ".join(cells)))

if csv_out:
    with open(csv_out, "w", newline="", encoding="utf-8") as fh:
        wr = csv.writer(fh)
        wr.writerow(["pass"] + names)
        for p in passes:
            wr.writerow([p] + [caps[n].get(p, "") for n in names])
    print("\nwrote", csv_out)
