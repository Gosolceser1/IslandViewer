"""Final inventory of the shipped water features, per kind and per region.

Reads the three files the export writes plus the region table, and prints the numbers the report
quotes. No interpretation: counts, sums and per-kind islands only.
"""
import collections
import csv
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SPLINES = os.path.join(HERE, "water-splines-1800.csv")
FALLS = SPLINES + ".waterfalls.csv"
REGIONS = os.path.join(HERE, "water-regions-1800.csv")


def load(path):
    return list(csv.DictReader(open(path, encoding="utf-8")))


splines = load(SPLINES)
knots = load(SPLINES + ".knots.csv")
falls = load(FALLS) if os.path.exists(FALLS) else []
regions = load(REGIONS)

by_kind = collections.defaultdict(lambda: {"splines": 0, "knots": 0, "islands": set(), "colour": 0})
for r in splines:
    b = by_kind[r["kind"] or "(no water child)"]
    b["splines"] += 1
    b["islands"].add(r["island"])
    if r["waterColorArgb"]:
        b["colour"] += 1
for r in knots:
    by_kind[r["kind"] or "(no water child)"]["knots"] += 1

print("== shipped water features (all islands)")
for kind, b in sorted(by_kind.items(), key=lambda kv: -kv[1]["splines"]):
    print("%-18s splines %5d  knots %6d  islands %4d  withColour %4d"
          % (kind, b["splines"], b["knots"], len(b["islands"]), b["colour"]))
print("%-18s placements %6d  islands %4d  asset records %d"
      % ("Waterfall", len(falls), len({f["island"] for f in falls}), len({f["asset"] for f in falls})))
print()

print("== per region")
print("%-12s %5s %6s %6s %5s %7s %9s" % ("region", "isl", "river", "lake", "coast", "knots", "waterfall"))
reg_rivers = collections.Counter(r["region"] for r in splines if r["kind"] == "River")
reg_lakes = collections.Counter(r["region"] for r in splines if r["kind"] == "Lake")
reg_coast = collections.Counter(r["region"] for r in splines if r["kind"] == "CoastLine")
reg_falls = collections.Counter(f["region"] for f in falls)
for r in regions:
    name = r["region"]
    print("%-12s %5d %6d %6d %5d %7d %9d"
          % (name, int(r["islands"]), reg_rivers[name], reg_lakes[name], reg_coast[name],
             int(r["knots"]), reg_falls[name]))
print("%-12s %5d %6d %6d %5d %7d %9d"
      % ("total", sum(int(r["islands"]) for r in regions), sum(reg_rivers.values()),
         sum(reg_lakes.values()), sum(reg_coast.values()), len(knots), sum(reg_falls.values())))
print()

print("== waterfall assets, top 12 of %d" % len({f["asset"] for f in falls}))
for asset, n in collections.Counter(f["asset"] for f in falls).most_common(12):
    print("  %5d  %s" % (n, asset))
