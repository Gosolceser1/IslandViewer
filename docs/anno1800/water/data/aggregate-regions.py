"""Aggregate the shipped water data per region.

Input: SequenceCore --water-audit CSV (one row per island). Region is the island path's second
segment, the same rule IslandWaterSplines uses (data/dlc01/... -> dlc01; data/sessions/... -> data).

Output: water-regions-1800.csv, one row per region, with the distinct water documents and every
water field the audit read — no averaging, so a region with two documents shows both.
"""
import collections
import csv
import json
import os
import sys

SRC = sys.argv[1]
OUT = sys.argv[2]


def region(path):
    """Segment immediately before 'sessions' — the same rule IslandGeometryAudit.Region uses."""
    parts = path.split("/")
    for i, part in enumerate(parts[:-1]):
        if part.lower() == "sessions":
            return parts[i - 1] if i > 0 else "sessions"
    return parts[-2] if len(parts) > 1 else "(no region)"


rows = list(csv.DictReader(open(SRC, encoding="utf-8")))
by = collections.defaultdict(list)
for r in rows:
    by[region(r["island"])].append(r)

FIELDS = ("waterDeep", "waterShallow", "viewDepth", "absorption", "waveSize", "waveAmplitude",
          "waveChoppiness", "windDamping", "windStrength", "waveSeed")
INT = ("rivers", "lakes", "coastLines", "otherPaths", "knots", "malformedKnots")


def waterfallCount(row):
    text = row["waterfalls"].strip()
    return 0 if not text else len([part for part in text.split("; ") if part])

out = []
for name in sorted(by):
    group = by[name]
    rec = {"region": name, "islands": len(group)}
    docs = sorted({(r["ambientName"], r["ambientPath"]) for r in group})
    rec["ambientDocuments"] = len(docs)
    rec["ambientNames"] = "|".join(sorted({d[0] for d in docs}))
    rec["ambientPaths"] = "|".join(sorted({d[1] for d in docs}))
    for f in FIELDS:
        vals = sorted({r[f] for r in group if r[f]})
        rec[f] = "|".join(vals)
        rec[f + " distinct"] = len(vals)
    for f in INT:
        rec[f] = sum(int(r[f]) for r in group if r[f].lstrip("-").isdigit())
    rec["waterfalls"] = sum(waterfallCount(r) for r in group)
    rec["islandsWithRivers"] = sum(1 for r in group if int(r["rivers"] or 0) > 0)
    rec["islandsWithWaterfalls"] = sum(1 for r in group if waterfallCount(r) > 0)
    rec["waterColors"] = "|".join(sorted({c for r in group for c in r["waterColors"].split() if c}))
    out.append(rec)

keys = list(out[0].keys())
with open(OUT, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=keys)
    w.writeheader()
    w.writerows(out)

print("%-12s %4s %4s %6s %6s %6s %6s  %-34s %s" % (
    "region", "isl", "doc", "rivers", "lakes", "coast", "knots", "ambient name(s)", "deep colour(s)"))
for r in out:
    print("%-12s %4d %4d %6d %6d %6d %6d  %-34s %s" % (
        r["region"], r["islands"], r["ambientDocuments"], r["rivers"], r["lakes"], r["coastLines"],
        r["knots"], r["ambientNames"][:34], r["waterDeep"][:60]))

print()
print("totals: islands %d  rivers %d  lakes %d  coastLines %d  other %d  knots %d  waterfalls %d" % (
    sum(r["islands"] for r in out),
    sum(r["rivers"] for r in out),
    sum(r["lakes"] for r in out),
    sum(r["coastLines"] for r in out),
    sum(r["otherPaths"] for r in out),
    sum(r["knots"] for r in out),
    sum(r["waterfalls"] for r in out)))
print("csv ->", OUT)
